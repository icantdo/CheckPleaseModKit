using System;
using System.Collections.Generic;
using System.Reflection;
using Il2CppCheckPlease;

namespace CheckPlease.ModKit
{
    /// <summary>
    /// Read and change <see cref="GameBalance"/> tuning values by field name (e.g. "tipHappiest").
    /// Changes live in memory only. Originals are remembered, so <see cref="Reset"/> always restores the game's value.
    /// Supports float, int and bool fields.
    /// </summary>
    /// <remarks>On IL2CPP the game's fields are exposed as read/write properties of the interop type.</remarks>
    public static class BalanceApi
    {
        private static readonly Dictionary<string, object> originals = new Dictionary<string, object>();
        private const BindingFlags Flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly;

        /// <summary>Names of all tunable fields.</summary>
        public static IEnumerable<string> Names()
        {
            foreach (var p in typeof(GameBalance).GetProperties(Flags))
                if (IsTunable(p)) yield return p.Name;
        }

        public static T Get<T>(string name) => (T)Convert.ChangeType(Prop(name).GetValue(RequireBalance()), typeof(T));

        public static void Set(string name, object value)
        {
            var p = Prop(name);
            var b = RequireBalance();
            if (!originals.ContainsKey(name)) originals[name] = p.GetValue(b);
            p.SetValue(b, Convert.ChangeType(value, p.PropertyType));
        }

        /// <summary>Multiplies the ORIGINAL value (not the current one), so calling it twice does not compound.</summary>
        public static void Scale(string name, float factor)
        {
            var p = Prop(name);
            if (p.PropertyType != typeof(float) && p.PropertyType != typeof(int))
                throw new ArgumentException($"'{name}' is not numeric.");
            var b = RequireBalance();
            if (!originals.ContainsKey(name)) originals[name] = p.GetValue(b);
            double orig = Convert.ToDouble(originals[name]);
            p.SetValue(b, Convert.ChangeType(orig * factor, p.PropertyType));
        }

        public static void Reset(string name)
        {
            if (!originals.TryGetValue(name, out var o)) return;
            Prop(name).SetValue(RequireBalance(), o);
            originals.Remove(name);
        }

        public static void ResetAll()
        {
            foreach (var n in new List<string>(originals.Keys)) Reset(n);
        }

        private static GameBalance RequireBalance() =>
            Game.Balance ?? throw new InvalidOperationException("Game is not ready yet (use Game.Ready).");

        private static bool IsTunable(PropertyInfo p) =>
            p.CanRead && p.CanWrite && p.GetIndexParameters().Length == 0 &&
            (p.PropertyType == typeof(float) || p.PropertyType == typeof(int) || p.PropertyType == typeof(bool));

        private static PropertyInfo Prop(string name)
        {
            var p = typeof(GameBalance).GetProperty(name, Flags);
            if (p == null || !IsTunable(p))
                throw new ArgumentException($"GameBalance has no float/int/bool field '{name}'.");
            return p;
        }
    }
}

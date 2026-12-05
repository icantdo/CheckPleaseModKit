using System;
using HarmonyLib;
using Il2CppCheckPlease;

namespace CheckPlease.ModKit
{
    /// <summary>
    /// Stable, mod-facing copy of the game's event bus. Subscribe from <see cref="Game.Ready"/> or later.
    /// These are ordinary C# events. Handler exceptions are caught and logged so one broken mod cannot break the game or other mods.
    /// </summary>
    /// <remarks>
    /// Fed by Harmony postfixes on the game's static raise methods (<c>GameEvents.DayStarted(int)</c> and so on),
    /// not by subscribing to the game's IL2CPP delegates: converting a C# delegate to IL2CPP needs class injection,
    /// which does not work on this Unity version. Each event is patched on its own; if one cannot be, only that event is lost.
    /// </remarks>
    public static class ModEvents
    {
        public static event Action<DayPhase> DayPhaseChanged;
        public static event Action<int> DayStarted;
        public static event Action<DayStats> DayEnded;
        public static event Action<int> GoldChanged;
        public static event Action<int> GoldEarned;
        public static event Action<CustomerGroup> CustomerSpawned;
        public static event Action<CustomerController> CustomerSeated;
        public static event Action<CustomerController> OrderTaken;
        public static event Action<FoodItem> FoodReady;
        public static event Action<CustomerController> FoodDelivered;
        public static event Action<CustomerController, LeaveReason> CustomerLeft;
        public static event Action<StatCounterId, int> StatCounterChanged;
        public static event Action<MissionDefinition> MissionCompleted;
        public static event Action<int> MedalEarned;
        public static event Action<int> StarEarned;
        public static event Action<UpgradeDefinition> UpgradePurchased;
        public static event Action<MapDefinition> MapCompleted;

        // ---- Full release only ----

        /// <summary>A mission's goal was reached and it can be claimed.</summary>
        public static event Action<MissionDefinition> MissionReady;
        /// <summary>A biome event (map hazard) is coming; the int is how many days until it starts.</summary>
        public static event Action<BiomeEventDefinition, int> BiomeEventWarning;
        public static event Action<BiomeEventDefinition> BiomeEventStarted;
        public static event Action<BiomeEventDefinition> BiomeEventAverted;
        public static event Action<BiomeEventDefinition> BiomeEventCancelled;
        public static event Action<ProficiencyDefinition, ProficiencyTier> ProficiencyTierUnlocked;
        /// <summary>The shop was opened (true) or closed (false).</summary>
        public static event Action<bool> ShopModeChanged;

        private static bool hooked;

        internal static void Hook()
        {
            if (hooked) return;
            hooked = true;
            int ok = 0, total = 0;
            void P(string target, string postfix) { total++; if (Patch(target, postfix)) ok++; }

            P(nameof(GameEvents.DayPhaseChanged), nameof(OnDayPhaseChanged));
            P(nameof(GameEvents.DayStarted), nameof(OnDayStarted));
            P(nameof(GameEvents.DayEnded), nameof(OnDayEnded));
            P(nameof(GameEvents.GoldChanged), nameof(OnGoldChanged));
            P(nameof(GameEvents.GoldEarned), nameof(OnGoldEarned));
            P(nameof(GameEvents.CustomerSpawned), nameof(OnCustomerSpawned));
            P(nameof(GameEvents.CustomerSeated), nameof(OnCustomerSeated));
            P(nameof(GameEvents.OrderTaken), nameof(OnOrderTaken));
            P(nameof(GameEvents.FoodReady), nameof(OnFoodReady));
            P(nameof(GameEvents.FoodDelivered), nameof(OnFoodDelivered));
            P(nameof(GameEvents.CustomerLeft), nameof(OnCustomerLeft));
            P(nameof(GameEvents.StatCounterChanged), nameof(OnStatCounterChanged));
            P(nameof(GameEvents.MissionCompleted), nameof(OnMissionCompleted));
            P(nameof(GameEvents.MedalEarned), nameof(OnMedalEarned));
            P(nameof(GameEvents.StarEarned), nameof(OnStarEarned));
            P(nameof(GameEvents.UpgradePurchased), nameof(OnUpgradePurchased));
            P(nameof(GameEvents.MapCompleted), nameof(OnMapCompleted));
            P(nameof(GameEvents.MissionReady), nameof(OnMissionReady));
            P(nameof(GameEvents.BiomeEventWarning), nameof(OnBiomeEventWarning));
            P(nameof(GameEvents.BiomeEventStarted), nameof(OnBiomeEventStarted));
            P(nameof(GameEvents.BiomeEventAverted), nameof(OnBiomeEventAverted));
            P(nameof(GameEvents.BiomeEventCancelled), nameof(OnBiomeEventCancelled));
            P(nameof(GameEvents.ProficiencyTierUnlocked), nameof(OnProficiencyTierUnlocked));
            P(nameof(GameEvents.ShopModeChanged), nameof(OnShopModeChanged));

            ModKitPlugin.Logger.LogInfo($"Hooked {ok}/{total} game events.");
        }

        private static bool Patch(string target, string postfix)
        {
            try
            {
                var original = AccessTools.Method(typeof(GameEvents), target)
                    ?? throw new MissingMethodException($"GameEvents.{target} not found");
                ModKitPlugin.Harmony.Patch(original, postfix: new HarmonyMethod(typeof(ModEvents), postfix));
                return true;
            }
            catch (Exception e)
            {
                ModKitPlugin.failedPatches.Add("GameEvents." + target);
                ModKitPlugin.Logger.LogError($"Event '{target}' could not be hooked; ModEvents.{target} will never fire. Reason: {e.Message}");
                return false;
            }
        }

        // ---- Postfixes. Parameter names must match the game's (Harmony binds by name). ----

        private static void OnDayPhaseChanged(DayPhase p) => Raise(nameof(DayPhaseChanged), DayPhaseChanged, p);
        private static void OnDayStarted(int day) => Raise(nameof(DayStarted), DayStarted, day);
        private static void OnDayEnded(DayStats stats) => Raise(nameof(DayEnded), DayEnded, stats);
        private static void OnGoldChanged(int total) => Raise(nameof(GoldChanged), GoldChanged, total);
        private static void OnGoldEarned(int amount) => Raise(nameof(GoldEarned), GoldEarned, amount);
        private static void OnCustomerSpawned(CustomerGroup g) => Raise(nameof(CustomerSpawned), CustomerSpawned, g);
        private static void OnCustomerSeated(CustomerController c) => Raise(nameof(CustomerSeated), CustomerSeated, c);
        private static void OnOrderTaken(CustomerController c) => Raise(nameof(OrderTaken), OrderTaken, c);
        private static void OnFoodReady(FoodItem f) => Raise(nameof(FoodReady), FoodReady, f);
        private static void OnFoodDelivered(CustomerController c) => Raise(nameof(FoodDelivered), FoodDelivered, c);
        private static void OnCustomerLeft(CustomerController c, LeaveReason r) => Raise(nameof(CustomerLeft), CustomerLeft, c, r);
        private static void OnStatCounterChanged(StatCounterId id, int value) => Raise(nameof(StatCounterChanged), StatCounterChanged, id, value);
        private static void OnMissionCompleted(MissionDefinition m) => Raise(nameof(MissionCompleted), MissionCompleted, m);
        private static void OnMedalEarned(int total) => Raise(nameof(MedalEarned), MedalEarned, total);
        private static void OnStarEarned(int star) => Raise(nameof(StarEarned), StarEarned, star);
        private static void OnUpgradePurchased(UpgradeDefinition u) => Raise(nameof(UpgradePurchased), UpgradePurchased, u);
        private static void OnMapCompleted(MapDefinition m) => Raise(nameof(MapCompleted), MapCompleted, m);
        private static void OnMissionReady(MissionDefinition m) => Raise(nameof(MissionReady), MissionReady, m);
        private static void OnBiomeEventWarning(BiomeEventDefinition d, int days) => Raise(nameof(BiomeEventWarning), BiomeEventWarning, d, days);
        private static void OnBiomeEventStarted(BiomeEventDefinition d) => Raise(nameof(BiomeEventStarted), BiomeEventStarted, d);
        private static void OnBiomeEventAverted(BiomeEventDefinition d) => Raise(nameof(BiomeEventAverted), BiomeEventAverted, d);
        private static void OnBiomeEventCancelled(BiomeEventDefinition d) => Raise(nameof(BiomeEventCancelled), BiomeEventCancelled, d);
        private static void OnProficiencyTierUnlocked(ProficiencyDefinition p, ProficiencyTier t) => Raise(nameof(ProficiencyTierUnlocked), ProficiencyTierUnlocked, p, t);
        private static void OnShopModeChanged(bool open) => Raise(nameof(ShopModeChanged), ShopModeChanged, open);

        private static void Raise<T>(string name, Action<T> h, T a)
        {
            SelfTest.Fired("event " + name);
            if (h == null) return;
            foreach (var d in h.GetInvocationList())
            {
                try { ((Action<T>)d)(a); }
                catch (Exception e) { LogError(d, e); }
            }
        }

        private static void Raise<T1, T2>(string name, Action<T1, T2> h, T1 a, T2 b)
        {
            SelfTest.Fired("event " + name);
            if (h == null) return;
            foreach (var d in h.GetInvocationList())
            {
                try { ((Action<T1, T2>)d)(a, b); }
                catch (Exception e) { LogError(d, e); }
            }
        }

        private static void LogError(Delegate d, Exception e) =>
            ModKitPlugin.Logger.LogError($"Mod event handler {d.Method.DeclaringType?.Name}.{d.Method.Name} threw: {e}");
    }
}

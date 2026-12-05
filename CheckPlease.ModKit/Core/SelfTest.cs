using System.Collections.Generic;

namespace CheckPlease.ModKit
{
    /// <summary>
    /// Logs the first time each hook and event really fires. On IL2CPP a small game method can be inlined into its callers,
    /// in which case its Harmony patch is applied without error but never runs; this log shows which ones are live.
    /// Turn off with <c>[Diagnostics] SelfTestLog = false</c> in BepInEx/config/com.checkplease.modkit.cfg.
    /// </summary>
    internal static class SelfTest
    {
        internal static bool Enabled = true;
        private static readonly HashSet<string> seen = new HashSet<string>();

        internal static void Fired(string name)
        {
            if (!Enabled || !seen.Add(name)) return;
            ModKitPlugin.Logger.LogInfo($"[SelfTest] {name} fired (works).");
        }
    }
}

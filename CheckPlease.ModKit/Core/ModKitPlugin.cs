using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Il2CppCheckPlease;
using UnityEngine;

namespace CheckPlease.ModKit
{
    /// <summary>BepInEx 6 (IL2CPP) entry point. A postfix on <c>GameManager.Update</c> polls until the game has booted, then raises <see cref="Game.Ready"/>.</summary>
    /// <remarks>
    /// Nothing game-related may run inside Load: the chainloader runs before the game's managers exist.
    /// ModKit never injects classes into IL2CPP (no custom MonoBehaviour, no managed-to-IL2CPP delegates):
    /// on Unity 6000.5 Il2CppInterop's ClassInjector cannot find Class::Init and crashes. Everything goes through Harmony instead.
    /// </remarks>
    [BepInPlugin(PluginInfo.Guid, PluginInfo.Name, PluginInfo.Version)]
    public class ModKitPlugin : BasePlugin
    {
        internal static ManualLogSource Logger;
        internal static Harmony Harmony;
        internal static readonly List<string> failedPatches = new List<string>();

        public override void Load()
        {
            Logger = Log;
            SelfTest.Enabled = Config.Bind("Diagnostics", "SelfTestLog", true,
                "Log the first time each ModKit hook and event fires, to confirm it works in this game version.").Value;
            Harmony = new Harmony(PluginInfo.Guid);
            try
            {
                var update = AccessTools.Method(typeof(GameManager), "Update")
                    ?? throw new MissingMethodException("GameManager.Update not found");
                Harmony.Patch(update, postfix: new HarmonyMethod(typeof(ModKitPlugin), nameof(GameManagerUpdatePostfix)));
                Logger.LogInfo($"{PluginInfo.Name} {PluginInfo.Version} loaded, waiting for game...");
            }
            catch (Exception e)
            {
                Logger.LogError($"ModKit cannot start: could not hook GameManager.Update. No mod that needs ModKit will work. Reason: {e}");
            }
        }

        private static bool started, pollFailed;

        // Runs every frame once GameManager exists; after startup it only watches the day phase (ModEvents.Poll).
        private static void GameManagerUpdatePostfix()
        {
            if (started)
            {
                try { ModEvents.Poll(); }
                catch (Exception e)
                {
                    if (!pollFailed) Logger.LogError($"ModEvents.Poll failed (logged once): {e}");
                    pollFailed = true;
                }
                return;
            }
            try
            {
                if (!WaitForGame()) return;
            }
            catch (Exception e)
            {
                Logger.LogError($"ModKit startup failed: {e}");
            }
            started = true;
        }

        private static bool WaitForGame()
        {
            if (!Game.IsReady) return false;
            Logger.LogInfo($"Game version {Application.version}; ModKit {PluginInfo.Version} targets the full release (IL2CPP).");
            ApplyPatches();
            Logger.LogInfo($"Game ready. Map='{GameManager.Instance.CurrentMap?.mapId}', day={GameManager.Instance.DayNumber}");
            ModEvents.Hook();
            Logger.LogInfo("Tunable balance values: " + string.Join(", ", BalanceApi.Names()));
            Logger.LogInfo("Maps: " + string.Join(", ", Game.Config.maps.Where(m => m != null).Select(m => m.mapId)));
            JsonModLoader.LoadAll();
            Game.RaiseReady();
            return true;
        }

        /// <summary>
        /// Applies each patch class on its own. If the game changes and one target method no longer exists,
        /// only that feature is lost (and reported); everything else keeps working.
        /// </summary>
        private static void ApplyPatches()
        {
            var patchClasses = AccessTools.GetTypesFromAssembly(typeof(ModKitPlugin).Assembly)
                .Where(t => t.GetCustomAttributes(typeof(HarmonyPatch), true).Length > 0)
                .OrderBy(t => t.Name)
                .ToList();

            int ok = 0;
            foreach (var type in patchClasses)
            {
                try
                {
                    Harmony.CreateClassProcessor(type).Patch();
                    ok++;
                }
                catch (Exception e)
                {
                    failedPatches.Add(type.Name);
                    Logger.LogError($"Patch '{type.Name}' could not be applied; the feature it powers will NOT work. " +
                                    $"The game was probably updated. Reason: {e.Message}");
                }
            }

            Logger.LogInfo($"Applied {ok}/{patchClasses.Count} patches: " +
                           string.Join(", ", Harmony.GetPatchedMethods().Select(m => m.DeclaringType.Name + "." + m.Name)));
            if (failedPatches.Count > 0)
                Logger.LogWarning("Failed patches: " + string.Join(", ", failedPatches));
        }
    }

    internal static class PluginInfo
    {
        public const string Guid = "com.checkplease.modkit";
        public const string Name = "CheckPlease ModKit";
        public const string Version = "0.2.1";
    }
}

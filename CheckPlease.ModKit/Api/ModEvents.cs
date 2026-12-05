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
    /// Not fed by the game's IL2CPP delegates: converting a C# delegate to IL2CPP needs class injection, which does not work on this Unity version.
    /// Most events use Harmony postfixes on the game's static raise methods (<c>GameEvents.GoldEarned(int)</c> ...).
    /// IL2CPP inlined some of those raise methods into their callers, so their patches never run. Those events come from elsewhere instead:
    /// day events from watching <c>DayCycleManager.Phase</c> every frame, customer events from patches on the
    /// <c>CustomerController</c> methods that raise them (<c>SitDown</c>, <c>ResolveOrder</c>, <c>ReceiveFood</c>, <c>Die</c>, <c>Leave</c>).
    /// Each source is patched on its own; if one cannot be, only that event is lost.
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

            P(nameof(GameEvents.GoldChanged), nameof(OnGoldChanged));
            P(nameof(GameEvents.GoldEarned), nameof(OnGoldEarned));
            P(nameof(GameEvents.CustomerSpawned), nameof(OnCustomerSpawned));
            P(nameof(GameEvents.FoodReady), nameof(OnFoodReady));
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

            // Inlined in the full release: raised from their callers instead.
            void C(string method, string prefix, string postfix, string events)
            {
                total++;
                if (PatchMethod(typeof(CustomerController), method, prefix, postfix, events)) ok++;
            }
            C("SitDown", null, nameof(SitDownPostfix), nameof(CustomerSeated));
            C(nameof(CustomerController.ResolveOrder), nameof(WasState), nameof(ResolveOrderPostfix), nameof(OrderTaken));
            C(nameof(CustomerController.ReceiveFood), nameof(WasState), nameof(ReceiveFoodPostfix), nameof(FoodDelivered));
            C(nameof(CustomerController.Die), nameof(WasState), nameof(DiePostfix), nameof(CustomerLeft) + " (Died)");
            C(nameof(CustomerController.Leave), nameof(WasState), nameof(LeavePostfix), nameof(CustomerLeft));
            total++; ok++; // day events: polled, see Poll()
            lastPhase = DayCycleManager.Instance != null ? DayCycleManager.Instance.Phase : (DayPhase?)null;

            ModKitPlugin.Logger.LogInfo($"Hooked {ok}/{total} game event sources.");
        }

        private static bool Patch(string target, string postfix) =>
            PatchMethod(typeof(GameEvents), target, null, postfix, target);

        private static bool PatchMethod(Type type, string method, string prefix, string postfix, string events)
        {
            try
            {
                var original = AccessTools.Method(type, method)
                    ?? throw new MissingMethodException($"{type.Name}.{method} not found");
                ModKitPlugin.Harmony.Patch(original,
                    prefix: prefix != null ? new HarmonyMethod(typeof(ModEvents), prefix) : null,
                    postfix: new HarmonyMethod(typeof(ModEvents), postfix));
                return true;
            }
            catch (Exception e)
            {
                ModKitPlugin.failedPatches.Add(type.Name + "." + method);
                ModKitPlugin.Logger.LogError($"Event source {type.Name}.{method} could not be hooked; ModEvents.{events} will never fire. Reason: {e.Message}");
                return false;
            }
        }

        // ---- Day events: watched every frame from ModKit's GameManager.Update postfix ----

        private static DayPhase? lastPhase;

        internal static void Poll()
        {
            var dcm = DayCycleManager.Instance;
            if (dcm == null) return;
            var phase = dcm.Phase;
            if (lastPhase == phase) return;
            var previous = lastPhase;
            lastPhase = phase;
            if (previous == null) return; // first sighting (e.g. after a scene change): nothing changed yet

            Raise(nameof(DayPhaseChanged), DayPhaseChanged, phase);
            if (phase == DayPhase.Service && previous == DayPhase.Prep)
                Raise(nameof(DayStarted), DayStarted, GameManager.Instance != null ? GameManager.Instance.DayNumber : 0);
            else if (phase == DayPhase.Summary)
                Raise(nameof(DayEnded), DayEnded, dcm.TodayStats);
        }

        // ---- Customer events: raised when the caller really changed the customer's state ----

        private static void WasState(CustomerController __instance, out CustomerState __state) => __state = __instance.State;

        private static void SitDownPostfix(CustomerController __instance)
        {
            // SitDown returns early (without the game's event) if the guest is no longer thinking.
            if (__instance.State == CustomerState.Thinking) Raise(nameof(CustomerSeated), CustomerSeated, __instance);
        }

        private static void ResolveOrderPostfix(CustomerController __instance, CustomerState __state)
        {
            if (__state == CustomerState.ReadyToOrder && __instance.State == CustomerState.WaitingForFood)
                Raise(nameof(OrderTaken), OrderTaken, __instance);
        }

        private static void ReceiveFoodPostfix(CustomerController __instance, CustomerState __state)
        {
            if (__state == CustomerState.WaitingForFood && __instance.State == CustomerState.Eating)
                Raise(nameof(FoodDelivered), FoodDelivered, __instance);
        }

        private static bool CanLeave(CustomerState s) =>
            s != CustomerState.Leaving && s != CustomerState.LeavingUnhappy && s != CustomerState.Dead;

        private static void DiePostfix(CustomerController __instance, CustomerState __state)
        {
            if (CanLeave(__state) && __instance.State == CustomerState.Dead)
                Raise(nameof(CustomerLeft), CustomerLeft, __instance, LeaveReason.Died);
        }

        private static void LeavePostfix(CustomerController __instance, LeaveReason reason, CustomerState __state)
        {
            if (CanLeave(__state) && !CanLeave(__instance.State))
                Raise(nameof(CustomerLeft), CustomerLeft, __instance, reason);
        }

        // ---- Postfixes on GameEvents raise methods. Parameter names must match the game's (Harmony binds by name). ----

        private static void OnGoldChanged(int total) => Raise(nameof(GoldChanged), GoldChanged, total);
        private static void OnGoldEarned(int amount) => Raise(nameof(GoldEarned), GoldEarned, amount);
        private static void OnCustomerSpawned(CustomerGroup g) => Raise(nameof(CustomerSpawned), CustomerSpawned, g);
        private static void OnFoodReady(FoodItem f) => Raise(nameof(FoodReady), FoodReady, f);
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

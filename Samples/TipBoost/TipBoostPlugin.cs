using BepInEx;
using BepInEx.Unity.IL2CPP;
using Il2CppCheckPlease;
using CheckPlease.ModKit;

namespace TipBoost
{
    /// <summary>Sample mod: doubles happy-guest tips, makes the waiter 25% faster, and logs gold earned.</summary>
    [BepInPlugin("com.example.tipboost", "Tip Boost", "1.0.0")]
    [BepInDependency("com.checkplease.modkit")]
    public class TipBoostPlugin : BasePlugin
    {
        public override void Load()
        {
            // Never touch game types here; wait for the game to be ready.
            Game.Ready += OnGameReady;
        }

        private void OnGameReady()
        {
            BalanceApi.Scale("tipHappiest", 2f);
            BalanceApi.Scale("tipHappy", 2f);
            StatApi.SetModifier("com.example.tipboost", StatId.MoveSpeed, mult: 1.25f);

            ModEvents.GoldEarned += amount => Log.LogInfo($"Earned {amount} gold");
            Log.LogInfo($"Tip Boost active. MoveSpeed is now {StatApi.Get(StatId.MoveSpeed):0.00}");
        }
    }
}

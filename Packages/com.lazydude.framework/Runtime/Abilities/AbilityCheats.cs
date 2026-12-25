using Unity.Scripting.LifecycleManagement;

namespace LazyDude.Abilities
{
    /// <summary>Cheats for testing abilities. They count for every character.</summary>
    [NoAutoStaticsCleanup]
    public static class AbilityCheats
    {
        /// <summary>Abilities cost nothing.</summary>
        [Cheat("No Cost", Category = "Abilities", Description = "Abilities cost nothing.")]
        public static bool NoCost { get; set; }
        /// <summary>Abilities can start again at once.</summary>
        [Cheat("No Cooldown", Category = "Abilities", Description = "Abilities can start again at once.")]
        public static bool NoCooldown { get; set; }
    }
}

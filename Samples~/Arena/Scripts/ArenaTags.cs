using LazyDude.Tags;
using Unity.Scripting.LifecycleManagement;

namespace LazyDude.Samples
{
    /// <summary>The gameplay tags of the sample. The attribute makes them appear in every tag picker.</summary>
    [GameplayTagSource, NoAutoStaticsCleanup]
    public static class ArenaTags
    {
        [TagComment("The player's side")] public static readonly GameplayTag TeamPlayer = new GameplayTag("Team.Player");
        [TagComment("The guards")] public static readonly GameplayTag TeamGuards = new GameplayTag("Team.Guards");

        [TagComment("Any ability; whoever has it is busy")] public static readonly GameplayTag Ability = new GameplayTag("Ability");
        [TagComment("Swings the sword")] public static readonly GameplayTag Attack = new GameplayTag("Ability.Attack");
        [TagComment("Stabs somebody from behind")] public static readonly GameplayTag Backstab = new GameplayTag("Ability.Backstab");
        [TagComment("Leaps out of the way")] public static readonly GameplayTag Dodge = new GameplayTag("Ability.Dodge");
        [TagComment("Drinks from the flask")] public static readonly GameplayTag Heal = new GameplayTag("Ability.Heal");

        [TagComment("The attack button")] public static readonly GameplayTag InputAttack = new GameplayTag("Input.Attack");
        [TagComment("The dodge button")] public static readonly GameplayTag InputDodge = new GameplayTag("Input.Dodge");
        [TagComment("The flask button")] public static readonly GameplayTag InputHeal = new GameplayTag("Input.Heal");

        [TagComment("Blades pass through")] public static readonly GameplayTag Invulnerable = new GameplayTag("State.Invulnerable");
        [TagComment("Lies on the ground or gets up")] public static readonly GameplayTag Down = new GameplayTag("State.Down");
        [TagComment("Has no health left")] public static readonly GameplayTag Dead = new GameplayTag("State.Dead");
        [TagComment("Is part of a paired animation")] public static readonly GameplayTag Held = new GameplayTag("State.Held");

        [TagComment("A guard waits before it attacks again")] public static readonly GameplayTag AttackPause = new GameplayTag("Cooldown.Attack");

        [TagComment("What a blow adds to the health, so a negative number")] public static readonly GameplayTag Damage = new GameplayTag("Data.Damage");

        [TagComment("The next action may start; the rest of the clip is only for show")] public static readonly GameplayTag Recover = new GameplayTag("Event.Recover");
        [TagComment("The moment an ability does what it is for: the stab, the sip")] public static readonly GameplayTag Act = new GameplayTag("Event.Act");
        [TagComment("A foot lands")] public static readonly GameplayTag Step = new GameplayTag("Event.Footstep");

        [TagComment("A blade hits something")] public static readonly GameplayTag CueHit = new GameplayTag("Cue.Hit");
        [TagComment("The blade cuts the air")] public static readonly GameplayTag CueSwing = new GameplayTag("Cue.Swing");
        [TagComment("Health comes back")] public static readonly GameplayTag CueHeal = new GameplayTag("Cue.Heal");
        [TagComment("A foot lands")] public static readonly GameplayTag CueStep = new GameplayTag("Cue.Footstep");

        [TagComment("Look at something here")] public static readonly GameplayTag Watch = new GameplayTag("Activity.Watch");
        [TagComment("Sit down here")] public static readonly GameplayTag Sit = new GameplayTag("Activity.Sit");

        [TagComment("Message: a Fighter died")] public static readonly GameplayTag FighterDied = new GameplayTag("Message.FighterDied");
        [TagComment("Message: a line of text for the player")] public static readonly GameplayTag Notice = new GameplayTag("Message.Notice");
    }
}

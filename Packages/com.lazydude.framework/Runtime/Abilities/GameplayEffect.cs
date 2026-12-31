using System;
using LazyDude.Tags;
using UnityEngine;

namespace LazyDude.Abilities
{
    /// <summary>How long an effect stays.</summary>
    public enum EffectDuration
    {
        /// <summary>Changes base values once and is gone.</summary>
        Instant,
        /// <summary>Stays for some seconds.</summary>
        HasDuration,
        /// <summary>Stays until it is removed.</summary>
        Infinite,
    }

    /// <summary>
    /// How a number is applied. All modifiers of an attribute are put together as
    /// ((base + Add) x Multiply / Divide) x MultiplyCompound + AddFinal. An Override replaces the result.
    /// </summary>
    public enum ModifierOperation
    {
        /// <summary>Added first.</summary>
        Add,
        /// <summary>Bonuses are summed before multiplying: 1.2 and 1.3 give 1.5.</summary>
        Multiply,
        /// <summary>Like Multiply, but divides.</summary>
        Divide,
        /// <summary>Each one multiplies the last result: 1.2 and 1.3 give 1.56.</summary>
        MultiplyCompound,
        /// <summary>Added after everything else.</summary>
        AddFinal,
        /// <summary>Replaces the value; the latest one counts.</summary>
        Override,
    }

    /// <summary>Changes one attribute.</summary>
    [Serializable] public class EffectModifier
    {
        /// <summary>The attribute.</summary>
        public GameplayAttribute attribute;
        /// <summary>How the number is applied.</summary>
        public ModifierOperation operation;
        /// <summary>The number.</summary>
        public EffectMagnitude magnitude = new EffectMagnitude();
        /// <summary>Counts only while the target's tags fulfil this.</summary>
        [Tooltip("Counts only while the target's tags fulfil this. Empty: always.")]
        public GameplayTagQuery targetTags = new GameplayTagQuery();
        /// <summary>Counts only when the tags of the one who applied it fulfilled this.</summary>
        [Tooltip("Counts only when the tags of the one who applied it fulfilled this. Empty: always.")]
        public GameplayTagQuery sourceTags = new GameplayTagQuery();
    }

    /// <summary>
    /// A calculation with several inputs and outputs, for example damage from attack power, armour and tags. Derive
    /// from it and mark the class [Serializable].
    /// </summary>
    [Serializable] public abstract class EffectCalculation
    {
        /// <summary>Reads what it needs and adds changes with <see cref="CalculationContext.Output"/>.</summary>
        public abstract void Execute(CalculationContext context);
    }

    /// <summary>How further applications of the same effect are counted.</summary>
    public enum EffectStacking
    {
        /// <summary>Every application is an effect of its own.</summary>
        None,
        /// <summary>One stack per character that applies it.</summary>
        BySource,
        /// <summary>One stack on the target, whoever applies it.</summary>
        ByTarget,
    }

    /// <summary>What happens to a stack when its time is over.</summary>
    public enum StackExpiration
    {
        /// <summary>All of it goes.</summary>
        RemoveAll,
        /// <summary>One goes and the time starts again.</summary>
        RemoveOneAndRefresh,
    }

    /// <summary>
    /// What happens to a character: numbers that change, tags it gets, for how long. Data only; make one with
    /// Create > LazyDude > Gameplay Effect and apply it through an <see cref="AbilitySystemComponent"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "LazyDude/Gameplay Effect")]
    public class GameplayEffect : ScriptableObject
    {
        /// <summary>How long it stays.</summary>
        public EffectDuration duration;
        /// <summary>Seconds, for <see cref="EffectDuration.HasDuration"/>.</summary>
        public EffectMagnitude seconds = new EffectMagnitude(5f);
        /// <summary>Seconds between executions; 0 for none. A periodic effect changes base values each time.</summary>
        [Min(0f), Tooltip("Changes the base values again and again, every so many seconds. 0: the values are modified as long as the effect stays.")]
        public float period;
        /// <summary>Whether a periodic effect also executes when it is applied.</summary>
        [Tooltip("Also executes at once when it is applied.")]
        public bool executeOnApply = true;

        /// <summary>The attributes it changes.</summary>
        public EffectModifier[] modifiers = Array.Empty<EffectModifier>();
        /// <summary>Calculations; only for instant and periodic effects.</summary>
        [SerializeReference, SubclassPicker] public EffectCalculation[] calculations = Array.Empty<EffectCalculation>();

        /// <summary>What the effect is, so that others can remove or block it.</summary>
        [Tooltip("What the effect is, so that others can remove it or be immune to it.")]
        public GameplayTagContainer assetTags = new GameplayTagContainer();
        /// <summary>Tags the target has while the effect is active.</summary>
        [Tooltip("Tags the target has while the effect is active.")]
        public GameplayTagContainer grantedTags = new GameplayTagContainer();
        /// <summary>The target must fulfil this when it is applied.</summary>
        [Tooltip("The target must fulfil this when the effect is applied, or nothing happens.")]
        public GameplayTagQuery applicationTags = new GameplayTagQuery();
        /// <summary>The effect pauses while the target does not fulfil this.</summary>
        [Tooltip("The effect stays but does nothing while the target does not fulfil this.")]
        public GameplayTagQuery ongoingTags = new GameplayTagQuery();
        /// <summary>The effect is over as soon as the target fulfils this, and cannot be applied while it does.</summary>
        [Tooltip("The effect is over as soon as the target fulfils this, for example when it dies, and cannot be applied while it does. Empty: only time or others end it.")]
        public GameplayTagQuery endTags = new GameplayTagQuery();
        /// <summary>Active effects with one of these asset tags are removed when this one is applied.</summary>
        [Tooltip("When this effect is applied, active effects with one of these asset tags are removed.")]
        public GameplayTagContainer removeEffects = new GameplayTagContainer();
        /// <summary>While active, effects with one of these asset tags cannot be applied.</summary>
        [Tooltip("While this effect is active, effects with one of these asset tags cannot be applied.")]
        public GameplayTagContainer immunity = new GameplayTagContainer();

        /// <summary>How further applications are counted.</summary>
        public EffectStacking stacking;
        /// <summary>Most applications that count; 0 for no limit.</summary>
        [Min(0), Tooltip("Most applications that count. 0: no limit.")]
        public int stackLimit = 5;
        /// <summary>A further application starts the time again.</summary>
        [Tooltip("A further application starts the time again.")]
        public bool refreshDuration = true;
        /// <summary>A further application starts the period again.</summary>
        [Tooltip("A further application starts the period again.")]
        public bool resetPeriod = true;
        /// <summary>What happens when the time is over.</summary>
        public StackExpiration expiration;
        /// <summary>Applied when an application goes over the limit.</summary>
        [Tooltip("Applied to the target when an application goes over the limit.")]
        public GameplayEffect[] overflowEffects = Array.Empty<GameplayEffect>();
        /// <summary>The whole stack goes when an application goes over the limit.</summary>
        [Tooltip("The whole stack is removed when an application goes over the limit.")]
        public bool clearOnOverflow;

        /// <summary>Abilities the target has while the effect is active.</summary>
        [Tooltip("Abilities the target has while the effect is active.")]
        public GameplayAbility[] grantedAbilities = Array.Empty<GameplayAbility>();
        /// <summary>Sounds and visuals.</summary>
        [TagFilter("Cue"), Tooltip("Sounds and visuals. Instant: played once. Otherwise they stay as long as the effect.")]
        public GameplayTagContainer cues = new GameplayTagContainer();

        /// <summary>Changes base values over and over instead of modifying the current ones.</summary>
        public bool IsPeriodic => duration != EffectDuration.Instant && period > 0f;

        /// <summary>Makes an effect in code, for example for tests. It is not saved.</summary>
        public static GameplayEffect Create(EffectDuration duration, params EffectModifier[] modifiers)
        {
            var effect = CreateInstance<GameplayEffect>();
            effect.duration = duration;
            effect.modifiers = modifiers;
            return effect;
        }
    }
}

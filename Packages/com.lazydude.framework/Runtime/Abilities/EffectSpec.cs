using System.Collections.Generic;
using LazyDude.Tags;
using UnityEngine;

namespace LazyDude.Abilities
{
    /// <summary>Who did something, with what, and where.</summary>
    public class EffectContext
    {
        /// <summary>The character behind it; may be null, for example for a trap.</summary>
        public AbilitySystemComponent instigator;
        /// <summary>The object that did it, for example a weapon or an arrow.</summary>
        public GameObject causer;
        /// <summary>The ability it came from, if any.</summary>
        public GameplayAbility ability;
        /// <summary>Where it hit, in world space; null when it hit nowhere in particular.</summary>
        public Vector3? point;
        /// <summary>Direction out of the surface that was hit; zero when it is not known.</summary>
        public Vector3 normal;
        /// <summary>The collider that was hit.</summary>
        public Collider collider;
        /// <summary>What the thing that was hit is made of. When it is not set, the collider decides, or without one the character.</summary>
        public GameplayTag surface;
        /// <summary>How strong it is, for cues that grow with it, such as a shake of the camera. Your game says in what: newton seconds of a blow, for example.</summary>
        public float strength = 1f;
        /// <summary>Anything else your game needs to know.</summary>
        public object data;
    }

    /// <summary>An effect that is ready to be applied: with a level, a context and the numbers the code sets.</summary>
    public class EffectSpec
    {
        readonly Dictionary<GameplayTag, float> magnitudes = new Dictionary<GameplayTag, float>();
        readonly Dictionary<(AttributeOwner, GameplayAttribute), float> snapshots = new Dictionary<(AttributeOwner, GameplayAttribute), float>();

        /// <summary>The data.</summary>
        public GameplayEffect Effect { get; }
        /// <summary>Level for curves.</summary>
        public float Level { get; }
        /// <summary>Who, with what and where.</summary>
        public EffectContext Context { get; }
        /// <summary>The tags the source had when the spec was made.</summary>
        public GameplayTagContainer SourceTags { get; } = new GameplayTagContainer();
        /// <summary>Tags for the target on top of those of the effect.</summary>
        public GameplayTagContainer ExtraGrantedTags { get; } = new GameplayTagContainer();
        /// <summary>Seconds instead of those of the effect.</summary>
        public float? DurationOverride { get; set; }

        /// <summary>Prepares an effect. The source's attributes and tags are read now.</summary>
        public EffectSpec(GameplayEffect effect, EffectContext context, float level = 1f)
        {
            (Effect, Context, Level) = (effect, context, level);
            var source = context.instigator;
            if (!source) return;
            foreach (var tag in source.Tags.Tags) SourceTags.Add(tag);
            Capture(effect.seconds);
            foreach (var modifier in effect.modifiers) Capture(modifier.magnitude);

            void Capture(EffectMagnitude magnitude)
            {
                if (magnitude.source == MagnitudeSource.Attribute && magnitude.owner == AttributeOwner.Source && magnitude.snapshot)
                    snapshots[(AttributeOwner.Source, magnitude.attribute)] = source.GetValue(magnitude.attribute);
            }
        }

        /// <summary>Sets a number that the effect asks for by tag.</summary>
        public EffectSpec SetMagnitude(GameplayTag tag, float value) { magnitudes[tag] = value; return this; }

        /// <summary>A number set by tag; 0 with an error when nobody set it.</summary>
        public float GetMagnitude(GameplayTag tag)
        {
            if (magnitudes.TryGetValue(tag, out float value)) return value;
            Debug.LogError($"{Effect.name}: the number '{tag}' was not set. Call SetMagnitude on the spec first.", Effect);
            return 0f;
        }

        /// <summary>A number set by tag, if it was set.</summary>
        public bool TryGetMagnitude(GameplayTag tag, out float value) => magnitudes.TryGetValue(tag, out value);

        internal float Read(AttributeOwner owner, GameplayAttribute attribute, bool snapshot, AbilitySystemComponent target)
        {
            if (snapshot && snapshots.TryGetValue((owner, attribute), out float kept)) return kept;
            var from = owner == AttributeOwner.Source ? Context.instigator : target;
            float value = from ? from.GetValue(attribute) : 0f;
            if (snapshot) snapshots[(owner, attribute)] = value;
            return value;
        }

        // Every target gets its own copy: what was read from one of them must not count for the next.
        internal EffectSpec ForTarget() => new EffectSpec(this);

        EffectSpec(EffectSpec from)
        {
            (Effect, Context, Level, DurationOverride) = (from.Effect, from.Context, from.Level, from.DurationOverride);
            SourceTags.Add(from.SourceTags);
            ExtraGrantedTags.Add(from.ExtraGrantedTags);
            foreach (var pair in from.magnitudes) magnitudes[pair.Key] = pair.Value;
            foreach (var pair in from.snapshots) snapshots[pair.Key] = pair.Value;
        }
    }

    /// <summary>What a calculation can read and change.</summary>
    public class CalculationContext
    {
        internal readonly List<(GameplayAttribute attribute, ModifierOperation operation, float magnitude)> outputs = new List<(GameplayAttribute, ModifierOperation, float)>();

        /// <summary>The effect.</summary>
        public EffectSpec Spec { get; }
        /// <summary>Who applied it; may be null.</summary>
        public AbilitySystemComponent Source => Spec.Context.instigator;
        /// <summary>Who gets it.</summary>
        public AbilitySystemComponent Target { get; }

        internal CalculationContext(EffectSpec spec, AbilitySystemComponent target) => (Spec, Target) = (spec, target);

        /// <summary>An attribute of the source; 0 when it has none.</summary>
        public float FromSource(GameplayAttribute attribute) => Source ? Source.GetValue(attribute) : 0f;
        /// <summary>An attribute of the target; 0 when it has none.</summary>
        public float FromTarget(GameplayAttribute attribute) => Target.GetValue(attribute);
        /// <summary>Changes a base value of the target once the calculation is over.</summary>
        public void Output(GameplayAttribute attribute, ModifierOperation operation, float magnitude) => outputs.Add((attribute, operation, magnitude));
    }

    /// <summary>An effect that is on a character.</summary>
    public class ActiveEffect
    {
        internal readonly List<float> magnitudes = new List<float>();
        internal readonly List<AbilitySpec> grantedAbilities = new List<AbilitySpec>();
        internal readonly List<ActiveCue> cues = new List<ActiveCue>();
        internal float periodLeft;
        internal bool switching;

        /// <summary>What was applied; with stacks the latest application.</summary>
        public EffectSpec Spec { get; internal set; }
        /// <summary>The data.</summary>
        public GameplayEffect Effect => Spec.Effect;
        /// <summary>Who has it.</summary>
        public AbilitySystemComponent Owner { get; internal set; }
        /// <summary>Seconds it stays in all; infinity when it stays until removed.</summary>
        public float Duration { get; internal set; } = float.PositiveInfinity;
        /// <summary>Seconds left.</summary>
        public float TimeLeft { get; internal set; } = float.PositiveInfinity;
        /// <summary>Applications that count.</summary>
        public int Stacks { get; internal set; } = 1;
        /// <summary>It is there but does nothing, because the target's tags do not fit.</summary>
        public bool IsPaused { get; internal set; } = true;
        /// <summary>False once it was removed.</summary>
        public bool IsActive { get; internal set; } = true;
    }
}

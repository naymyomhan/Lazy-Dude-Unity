using System;
using System.Collections.Generic;
using LazyDude.Tags;
using UnityEngine;

namespace LazyDude.Abilities
{
    /// <summary>
    /// What a character is and can do: its attributes, the effects on it, its tags and its abilities. This file holds
    /// the attributes and effects.
    /// </summary>
    [DisallowMultipleComponent, DefaultExecutionOrder(-50), AddComponentMenu("LazyDude/Ability System")]
    public partial class AbilitySystemComponent : MonoBehaviour, IGameplayTagOwner
    {
        const float TimeTolerance = 1e-4f;

        [Tooltip("Runs by itself every frame. Off: your code calls Tick, in the order it needs.")]
        [SerializeField] bool runInUpdate = true;
        [SerializeReference, SubclassPicker] List<AttributeSet> attributeSets = new List<AttributeSet>();
        [Tooltip("Applied to the character when it appears.")]
        [SerializeField] GameplayEffect[] startupEffects = Array.Empty<GameplayEffect>();
        [Tooltip("Abilities the character has from the start.")]
        [SerializeField] StartupAbility[] startupAbilities = Array.Empty<StartupAbility>();

        readonly GameplayTagCounter tags = new GameplayTagCounter();
        readonly Dictionary<GameplayAttribute, AttributeValue> values = new Dictionary<GameplayAttribute, AttributeValue>();
        readonly List<ActiveEffect> effects = new List<ActiveEffect>();
        // Effects on others (or on itself) that follow an attribute of this character.
        readonly List<ActiveEffect> following = new List<ActiveEffect>();
        ActorClock clock;
        bool initialized;

        /// <summary>The tags of the character, counted by source.</summary>
        public GameplayTagCounter Tags => tags;
        /// <summary>Its attribute sets.</summary>
        public IReadOnlyList<AttributeSet> AttributeSets { get { Initialize(); return attributeSets; } }
        /// <summary>The lasting effects on it.</summary>
        public IReadOnlyList<ActiveEffect> Effects => effects;

        /// <summary>A current value changed; with the value before.</summary>
        public event Action<AttributeValue, float> AttributeChanged;
        /// <summary>An effect was applied; the second one is null for an instant effect.</summary>
        public event Action<EffectSpec, ActiveEffect> EffectApplied;
        /// <summary>A lasting effect is gone.</summary>
        public event Action<ActiveEffect> EffectRemoved;
        /// <summary>An effect could not be applied because of the immunity that another one gives.</summary>
        public event Action<EffectSpec, ActiveEffect> EffectBlocked;

        void Awake() => Initialize();

        /// <summary>Reads the sets and gives the startup effects and abilities. Runs by itself; again does nothing.</summary>
        public void Initialize()
        {
            if (initialized) return;
            initialized = true;
            clock = ActorClock.Of(this);
            tags.Changed += OnTagChanged;
            foreach (var set in attributeSets) if (set != null) Register(set);
            InitializeAbilities();
            foreach (var effect in startupEffects) if (effect) ApplyToSelf(effect);
        }

        void Update() { if (runInUpdate) Tick(clock.Delta()); }

        void OnDestroy()
        {
            RemoveAllAbilities();
            foreach (var effect in effects.ToArray()) Remove(effect);
        }

        /// <summary>Lets time pass for effects, abilities and their tasks.</summary>
        public void Tick(float dt)
        {
            Initialize();
            if (dt <= 0f) return;
            using (UnityEngine.Pool.ListPool<ActiveEffect>.Get(out var now))
            {
                now.AddRange(effects);
                foreach (var effect in now) Advance(effect, dt);
            }
            TickAbilities(dt);
        }

        #region Attributes
        void Register(AttributeSet set)
        {
            foreach (var value in set.Values)
                if (!values.TryAdd(value.Attribute, value)) Debug.LogError($"{name} has the attribute set {set.GetType().Name} twice.", this);
            set.Initialize(this);
        }

        /// <summary>Gives the character another set.</summary>
        public T AddSet<T>(T set) where T : AttributeSet
        {
            Initialize();
            attributeSets.Add(set);
            Register(set);
            return set;
        }

        /// <summary>The set of this class; null when the character has none.</summary>
        public T GetSet<T>() where T : AttributeSet
        {
            Initialize();
            foreach (var set in attributeSets) if (set is T found) return found;
            return null;
        }

        /// <summary>An attribute; null when the character does not have it.</summary>
        public AttributeValue Find(GameplayAttribute attribute)
        {
            Initialize();
            return values.TryGetValue(attribute, out var value) ? value : null;
        }

        /// <summary>The current value of an attribute; 0 when the character does not have it.</summary>
        public float GetValue(GameplayAttribute attribute) => Find(attribute)?.Current ?? 0f;

        /// <summary>Changes a base value directly, for example when loading a saved game. In play, use effects.</summary>
        public void SetBase(AttributeValue attribute, float value)
        {
            attribute.Set.PreBaseChange(attribute, ref value);
            attribute.Base = value;
            Recompute(attribute);
        }

        void Recompute(AttributeValue attribute)
        {
            // An effect that follows the attribute it changes would never come to an end.
            if (attribute == null || attribute.Updating) return;
            attribute.Updating = true;
            try
            {
                float value = WithEffects(attribute);
                attribute.Set.PreChange(attribute, ref value);
                float before = attribute.Current;
                if (value == before) return;
                attribute.Current = value;
                attribute.Set.PostChange(attribute, before);
                attribute.RaiseChanged(before);
                AttributeChanged?.Invoke(attribute, before);
                UpdateFollowers(attribute);
            }
            finally { attribute.Updating = false; }
        }

        float WithEffects(AttributeValue attribute)
        {
            float add = 0f, multiply = 1f, divide = 1f, compound = 1f, addFinal = 0f, replaced = 0f;
            bool isReplaced = false;
            foreach (var effect in effects)
            {
                if (effect.IsPaused || effect.Effect.IsPeriodic) continue;
                for (int i = 0; i < effect.Effect.modifiers.Length; i++)
                {
                    var modifier = effect.Effect.modifiers[i];
                    if (modifier.attribute != attribute.Attribute || !Counts(modifier, effect.Spec)) continue;
                    float number = effect.magnitudes[i];
                    int stacks = effect.Stacks;
                    switch (modifier.operation)
                    {
                        case ModifierOperation.Add: add += number * stacks; break;
                        case ModifierOperation.Multiply: multiply += (number - 1f) * stacks; break;
                        case ModifierOperation.Divide: divide += (number - 1f) * stacks; break;
                        case ModifierOperation.MultiplyCompound: compound *= Mathf.Pow(number, stacks); break;
                        case ModifierOperation.AddFinal: addFinal += number * stacks; break;
                        case ModifierOperation.Override: (isReplaced, replaced) = (true, number); break;
                    }
                }
            }
            if (isReplaced) return replaced;
            return (attribute.Base + add) * multiply / (divide == 0f ? 1f : divide) * compound + addFinal;
        }

        bool Counts(EffectModifier modifier, EffectSpec spec)
            => (modifier.targetTags.IsEmpty || modifier.targetTags.Matches(this)) && (modifier.sourceTags.IsEmpty || modifier.sourceTags.Matches(spec.SourceTags));

        void UpdateFollowers(AttributeValue changed)
        {
            if (following.Count == 0) return;
            foreach (var effect in following.ToArray())
            {
                if (!effect.IsActive || !effect.Owner) continue;
                var modifiers = effect.Effect.modifiers;
                for (int i = 0; i < modifiers.Length; i++)
                {
                    var magnitude = modifiers[i].magnitude;
                    if (!magnitude.IsLive || magnitude.attribute != changed.Attribute) continue;
                    var from = magnitude.owner == AttributeOwner.Source ? effect.Spec.Context.instigator : effect.Owner;
                    if (from != this) continue;
                    effect.magnitudes[i] = magnitude.Evaluate(effect.Spec, effect.Owner);
                    effect.Owner.Recompute(effect.Owner.Find(modifiers[i].attribute));
                }
            }
        }
        #endregion

        #region Applying effects
        /// <summary>Describes this character as the one behind something.</summary>
        public EffectContext MakeContext(GameObject causer = null, GameplayAbility ability = null)
            => new EffectContext { instigator = this, causer = causer ? causer : gameObject, ability = ability };

        /// <summary>Prepares an effect that comes from this character.</summary>
        public EffectSpec MakeSpec(GameplayEffect effect, float level = 1f, EffectContext context = null)
        {
            Initialize();
            return new EffectSpec(effect, context ?? MakeContext(), level);
        }

        /// <summary>Applies an effect of this character to itself.</summary>
        public ActiveEffect ApplyToSelf(GameplayEffect effect, float level = 1f) => ApplyToSelf(MakeSpec(effect, level));

        /// <summary>Applies a prepared effect to this character. Returns null when it was instant or did not take hold.</summary>
        public ActiveEffect ApplyToSelf(EffectSpec spec) => TryApplyToSelf(spec, out var active) ? active : null;

        /// <summary>Applies a prepared effect to this character.</summary>
        /// <param name="active">The lasting effect; null for an instant one.</param>
        /// <returns>False when the character's tags or an immunity keep it off.</returns>
        public bool TryApplyToSelf(EffectSpec spec, out ActiveEffect active)
        {
            Initialize();
            active = null;
            var effect = spec.Effect;
            if (!effect.applicationTags.IsEmpty && !effect.applicationTags.Matches(this)) return false;
            if (effect.duration != EffectDuration.Instant && !effect.endTags.IsEmpty && effect.endTags.Matches(this)) return false;
            foreach (var other in effects)
                if (!other.IsPaused && effect.assetTags.HasAny(other.Effect.immunity)) { EffectBlocked?.Invoke(spec, other); return false; }

            spec = spec.ForTarget();
            if (!effect.removeEffects.IsEmpty) RemoveEffects(effect.removeEffects);

            if (effect.duration == EffectDuration.Instant) Execute(spec, 1);
            else
            {
                float seconds = float.PositiveInfinity;
                if (effect.duration == EffectDuration.HasDuration)
                {
                    seconds = spec.DurationOverride ?? effect.seconds.Evaluate(spec, this);
                    if (seconds <= 0f) return false;
                }
                active = FindStack(spec);
                if (active == null) Add(active = new ActiveEffect { Spec = spec, Owner = this }, seconds);
                else if (!Stack(active, spec, seconds)) active = null;
            }
            EffectApplied?.Invoke(spec, active);
            return true;
        }

        ActiveEffect FindStack(EffectSpec spec)
        {
            if (spec.Effect.stacking == EffectStacking.None) return null;
            foreach (var effect in effects)
                if (effect.Effect == spec.Effect && (spec.Effect.stacking == EffectStacking.ByTarget || effect.Spec.Context.instigator == spec.Context.instigator)) return effect;
            return null;
        }

        void Add(ActiveEffect active, float seconds)
        {
            active.Duration = active.TimeLeft = seconds;
            active.periodLeft = active.Effect.period;
            ReadMagnitudes(active);
            effects.Add(active);
            Follow(active);
            UpdatePause(active);
            if (active.IsActive && active.Effect.IsPeriodic && active.Effect.executeOnApply) ExecutePeriod(active);
        }

        // Returns false when the stack is gone afterwards.
        bool Stack(ActiveEffect active, EffectSpec spec, float seconds)
        {
            var effect = active.Effect;
            bool full = effect.stackLimit > 0 && active.Stacks >= effect.stackLimit;
            if (!full) active.Stacks++;
            Unfollow(active);
            active.Spec = spec;
            ReadMagnitudes(active);
            Follow(active);
            if (effect.refreshDuration) active.Duration = active.TimeLeft = seconds;
            if (full && effect.clearOnOverflow) Remove(active);
            else
            {
                RecomputeAll(active);
                if (effect.IsPeriodic && effect.resetPeriod)
                {
                    active.periodLeft = effect.period;
                    if (effect.executeOnApply) ExecutePeriod(active);
                }
            }
            if (full) foreach (var overflow in effect.overflowEffects) if (overflow) ApplyToSelf(new EffectSpec(overflow, spec.Context, spec.Level));
            return active.IsActive;
        }

        void ReadMagnitudes(ActiveEffect active)
        {
            active.magnitudes.Clear();
            if (active.Effect.IsPeriodic) return;   // read at every execution
            foreach (var modifier in active.Effect.modifiers) active.magnitudes.Add(modifier.magnitude.Evaluate(active.Spec, this));
        }

        void Follow(ActiveEffect active)
        {
            if (active.Effect.IsPeriodic) return;
            foreach (var modifier in active.Effect.modifiers)
            {
                if (!modifier.magnitude.IsLive) continue;
                var from = modifier.magnitude.owner == AttributeOwner.Source ? active.Spec.Context.instigator : this;
                if (from && !from.following.Contains(active)) from.following.Add(active);
            }
        }

        void Unfollow(ActiveEffect active)
        {
            following.Remove(active);
            if (active.Spec.Context.instigator) active.Spec.Context.instigator.following.Remove(active);
        }

        void RecomputeAll(ActiveEffect active)
        {
            if (active.Effect.IsPeriodic) return;
            foreach (var modifier in active.Effect.modifiers) Recompute(Find(modifier.attribute));
        }
        #endregion

        #region Lasting effects
        /// <summary>Whether an effect with this data is on the character.</summary>
        public bool HasEffect(GameplayEffect effect) => effects.Exists(e => e.Effect == effect);

        /// <summary>Takes an effect away, or only some of its stacks.</summary>
        public bool RemoveEffect(ActiveEffect effect, int stacks = int.MaxValue)
        {
            if (effect == null || !effect.IsActive || effect.Owner != this) return false;
            if (stacks < effect.Stacks) { effect.Stacks -= stacks; RecomputeAll(effect); }
            else Remove(effect);
            return true;
        }

        /// <summary>Takes away every effect with this data. Returns how many there were.</summary>
        public int RemoveEffects(GameplayEffect effect) => RemoveWhere(e => e.Effect == effect);
        /// <summary>Takes away every effect with one of these asset tags. Returns how many there were.</summary>
        public int RemoveEffects(GameplayTagContainer assetTags) => RemoveWhere(e => e.Effect.assetTags.HasAny(assetTags));

        int RemoveWhere(Predicate<ActiveEffect> match)
        {
            var found = effects.FindAll(match);
            foreach (var effect in found) if (effect.IsActive) Remove(effect);
            return found.Count;
        }

        void Remove(ActiveEffect effect)
        {
            effect.IsActive = false;
            effects.Remove(effect);
            Unfollow(effect);
            Pause(effect, true);
            EffectRemoved?.Invoke(effect);
        }

        void Advance(ActiveEffect effect, float dt)
        {
            if (!effect.IsActive) return;
            // A long frame executes every period that lies in it, and none after the end.
            float played = Mathf.Min(dt, effect.TimeLeft);
            if (effect.Effect.IsPeriodic)
            {
                effect.periodLeft -= played;
                while (effect.IsActive && effect.periodLeft <= TimeTolerance)
                {
                    effect.periodLeft += effect.Effect.period;
                    ExecutePeriod(effect);
                }
            }
            if (!effect.IsActive) return;
            effect.TimeLeft -= dt;
            while (effect.IsActive && effect.TimeLeft <= TimeTolerance)
            {
                if (effect.Effect.expiration == StackExpiration.RemoveOneAndRefresh && effect.Stacks > 1)
                {
                    effect.Stacks--;
                    effect.TimeLeft += effect.Duration;
                    RecomputeAll(effect);
                }
                else Remove(effect);
            }
        }

        void ExecutePeriod(ActiveEffect effect) { if (!effect.IsPaused) Execute(effect.Spec, effect.Stacks); }

        void OnTagChanged(GameplayTag tag, bool added)
        {
            using (UnityEngine.Pool.ListPool<ActiveEffect>.Get(out var now))
            {
                now.AddRange(effects);
                foreach (var effect in now)
                {
                    if (!effect.IsActive) continue;
                    if (!effect.Effect.endTags.IsEmpty && effect.Effect.endTags.Matches(this)) { Remove(effect); continue; }
                    if (!effect.Effect.ongoingTags.IsEmpty) UpdatePause(effect);
                    if (effect.IsPaused || effect.Effect.IsPeriodic) continue;
                    foreach (var modifier in effect.Effect.modifiers) if (!modifier.targetTags.IsEmpty) Recompute(Find(modifier.attribute));
                }
            }
        }

        void UpdatePause(ActiveEffect effect) => Pause(effect, !effect.Effect.ongoingTags.IsEmpty && !effect.Effect.ongoingTags.Matches(this));

        // Switches everything the effect does to the character on or off.
        void Pause(ActiveEffect effect, bool pause)
        {
            // While it is being switched, its own tags do not switch it again.
            if (effect.IsPaused == pause || effect.switching) return;
            effect.switching = true;
            effect.IsPaused = pause;
            RecomputeAll(effect);
            if (pause)
            {
                tags.Remove(effect.Effect.grantedTags);
                tags.Remove(effect.Spec.ExtraGrantedTags);
                foreach (var cue in effect.cues) RemoveCue(cue);
                effect.cues.Clear();
                foreach (var ability in effect.grantedAbilities) RemoveAbility(ability);
                effect.grantedAbilities.Clear();
            }
            else
            {
                tags.Add(effect.Effect.grantedTags);
                tags.Add(effect.Spec.ExtraGrantedTags);
                foreach (var cue in effect.Effect.cues) effect.cues.Add(AddCue(cue, effect.Spec.Context));
                foreach (var ability in effect.Effect.grantedAbilities) if (ability) effect.grantedAbilities.Add(GiveAbility(ability, effect.Spec.Level));
            }
            effect.switching = false;
            // Something that listens to the new tags may have removed the effect in the meantime.
            if (!pause && !effect.IsActive) Pause(effect, true);
        }
        #endregion

        #region Executing
        // Changes base values: an instant effect, or one period of a lasting one.
        void Execute(EffectSpec spec, int stacks)
        {
            foreach (var modifier in spec.Effect.modifiers)
            {
                if (!Counts(modifier, spec)) continue;
                float number = modifier.magnitude.Evaluate(spec, this);
                ExecuteModifier(spec, modifier.attribute, modifier.operation, number, stacks);
            }
            foreach (var calculation in spec.Effect.calculations)
            {
                if (calculation == null) continue;
                var context = new CalculationContext(spec, this);
                calculation.Execute(context);
                foreach (var (attribute, operation, magnitude) in context.outputs) ExecuteModifier(spec, attribute, operation, magnitude, stacks);
            }
            foreach (var cue in spec.Effect.cues) ExecuteCue(cue, spec.Context);
        }

        void ExecuteModifier(EffectSpec spec, GameplayAttribute name, ModifierOperation operation, float number, int stacks)
        {
            var attribute = Find(name);
            if (attribute == null) return;
            var execution = new EffectExecution { Spec = spec, Attribute = attribute, Operation = operation, Magnitude = Stacked(operation, number, stacks) };
            if (!attribute.Set.PreEffectExecute(ref execution)) return;
            execution.Before = attribute.Base;
            SetBase(attribute, Applied(attribute.Base, execution.Operation, execution.Magnitude));
            attribute.Set.PostEffectExecute(execution);
        }

        static float Stacked(ModifierOperation operation, float number, int stacks) => operation switch
        {
            ModifierOperation.Add or ModifierOperation.AddFinal => number * stacks,
            ModifierOperation.Multiply or ModifierOperation.Divide => 1f + (number - 1f) * stacks,
            ModifierOperation.MultiplyCompound => Mathf.Pow(number, stacks),
            _ => number,
        };

        static float Applied(float value, ModifierOperation operation, float number) => operation switch
        {
            ModifierOperation.Add or ModifierOperation.AddFinal => value + number,
            ModifierOperation.Multiply or ModifierOperation.MultiplyCompound => value * number,
            ModifierOperation.Divide => number == 0f ? value : value / number,
            _ => number,
        };
        #endregion
    }
}

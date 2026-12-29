using System;
using System.Collections.Generic;
using LazyDude.Animation;
using LazyDude.Tags;
using UnityEngine;

namespace LazyDude.Abilities
{
    /// <summary>Why an ability did not start.</summary>
    public enum ActivationFailure
    {
        /// <summary>It can start.</summary>
        None,
        /// <summary>It is running already.</summary>
        AlreadyActive,
        /// <summary>The character's tags do not allow it.</summary>
        Tags,
        /// <summary>Another running ability blocks it.</summary>
        Blocked,
        /// <summary>It is cooling down.</summary>
        Cooldown,
        /// <summary>The character cannot pay for it.</summary>
        Cost,
        /// <summary>Its own check refused.</summary>
        OwnCheck,
        /// <summary>The character does not have it.</summary>
        NotGiven,
    }

    /// <summary>Something that happened, sent as a tag with <see cref="AbilitySystemComponent.SendEvent"/>.</summary>
    public class AbilityEvent
    {
        /// <summary>Who did it.</summary>
        public AbilitySystemComponent instigator;
        /// <summary>Whom it was done to.</summary>
        public AbilitySystemComponent target;
        /// <summary>How strong it was.</summary>
        public float magnitude;
        /// <summary>Where and with what.</summary>
        public EffectContext context;
        /// <summary>Anything else your game needs to know.</summary>
        public object data;
    }

    /// <summary>
    /// Something a character can do. Derive from it, override <see cref="OnActivate"/> and call <see cref="End"/> when
    /// it is over. The asset holds the settings; every character gets a copy of its own, so an ability may remember
    /// things in fields.
    /// </summary>
    public abstract class GameplayAbility : ScriptableObject
    {
        /// <summary>What the ability is, so that others can find, block or cancel it.</summary>
        [TagFilter("Ability"), Tooltip("What the ability is, so that others can find, block or cancel it.")]
        public GameplayTagContainer assetTags = new GameplayTagContainer();
        /// <summary>The character must fulfil this to start it.</summary>
        [Tooltip("The character must fulfil this to start the ability.")]
        public GameplayTagQuery activationTags = new GameplayTagQuery();
        /// <summary>Other states from which it may start too: one of these is enough instead of <see cref="activationTags"/>.</summary>
        [Tooltip("Other states from which it may start too, although the condition above says no. For example a dodge out of an attack that has not struck yet: the attack gives a tag for that time, and the dodge cancels it.")]
        public GameplayTagQuery[] alsoFrom = Array.Empty<GameplayTagQuery>();
        /// <summary>Tags the character has while it runs.</summary>
        [Tooltip("Tags the character has while the ability runs.")]
        public GameplayTagContainer ownedTags = new GameplayTagContainer();
        /// <summary>Running abilities with one of these tags are cancelled when it starts.</summary>
        [TagFilter("Ability"), Tooltip("Running abilities with one of these tags are cancelled when this one starts.")]
        public GameplayTagContainer cancelAbilities = new GameplayTagContainer();
        /// <summary>Abilities with one of these tags cannot start while it runs.</summary>
        [TagFilter("Ability"), Tooltip("Abilities with one of these tags cannot start while this one runs.")]
        public GameplayTagContainer blockAbilities = new GameplayTagContainer();
        /// <summary>Events that start it.</summary>
        [TagFilter("Event"), Tooltip("An event with one of these tags starts the ability.")]
        public GameplayTagContainer triggers = new GameplayTagContainer();
        /// <summary>Starting it while it runs begins it anew.</summary>
        [Tooltip("Starting it while it runs begins it anew. Off: it has to end first.")]
        public bool restartable;

        /// <summary>Instant effect that is applied when the ability commits, for example -20 stamina.</summary>
        [Tooltip("Instant effect that is applied when the ability commits, for example -20 stamina.")]
        public GameplayEffect cost;
        /// <summary>It may start as long as anything is left to pay with.</summary>
        [Tooltip("It may start as long as anything is left to pay with. Off: the whole cost must be there.")]
        public bool costMayOverdraw;
        /// <summary>Effect with a duration that keeps the ability from starting again.</summary>
        [Tooltip("Effect with a duration; the ability cannot start again while it is active. Abilities whose cooldowns grant the same tags share it.")]
        public GameplayEffect cooldown;

        readonly List<AbilityTask> tasks = new List<AbilityTask>();
        readonly List<ActiveCue> cues = new List<ActiveCue>();

        /// <summary>The character.</summary>
        public AbilitySystemComponent Owner { get; private set; }
        /// <summary>How the character got it.</summary>
        public AbilitySpec Spec { get; private set; }
        /// <summary>It runs.</summary>
        public bool IsActive { get; private set; }
        /// <summary>The event that started it; null when it was started otherwise.</summary>
        public AbilityEvent TriggerEvent { get; private set; }
        /// <summary>Seconds since it started.</summary>
        public float ActiveTime { get; private set; }
        /// <summary>Whether others can stop it now. True again at every start.</summary>
        public bool CanBeCancelled { get; protected set; } = true;
        /// <summary>What it is waiting for.</summary>
        public IReadOnlyList<AbilityTask> Tasks => tasks;

        internal void Give(AbilitySystemComponent owner, AbilitySpec spec) { (Owner, Spec) = (owner, spec); OnGiven(); }

        #region For your ability
        /// <summary>The character got it.</summary>
        protected virtual void OnGiven() { }
        /// <summary>A check of your own, after tags, cost and cooldown.</summary>
        protected internal virtual bool CanActivate() => true;
        /// <summary>It starts. Call <see cref="Commit"/> to pay, and <see cref="End"/> when it is over.</summary>
        protected abstract void OnActivate();
        /// <summary>Every frame while it runs.</summary>
        protected virtual void OnTick(float dt) { }
        /// <summary>It is over, by itself or because it was cancelled. Always comes once for every start.</summary>
        protected virtual void OnEnd(bool cancelled) { }
        /// <summary>Its button was pressed again while it runs.</summary>
        protected internal virtual void OnInputPressed() { }
        /// <summary>Its button was let go while it runs.</summary>
        protected internal virtual void OnInputReleased() { }

        /// <summary>A component of the character.</summary>
        protected T GetComponent<T>() => Owner.GetComponent<T>();

        /// <summary>Starts a task; it ends with the ability at the latest.</summary>
        protected T Run<T>(T task) where T : AbilityTask
        {
            if (!IsActive) throw new InvalidOperationException($"{name}: a task can only run while the ability does.");
            tasks.Add(task);
            task.Start(this);
            return task;
        }

        /// <summary>Prepares an effect that comes from this ability.</summary>
        protected EffectSpec MakeSpec(GameplayEffect effect) => Owner.MakeSpec(effect, Spec.Level, Owner.MakeContext(null, this));

        /// <summary>Shows a cue until the ability is over.</summary>
        protected void AddCue(GameplayTag tag) => cues.Add(Owner.AddCue(tag, Owner.MakeContext(null, this)));
        #endregion

        #region Running
        internal void Activate(AbilityEvent trigger)
        {
            IsActive = CanBeCancelled = true;
            ActiveTime = 0f;
            TriggerEvent = trigger;
            Owner.Tags.Add(ownedTags);
            Owner.Block(blockAbilities, true);
            Owner.CancelAbilities(cancelAbilities, Spec);
            if (IsActive) OnActivate();
        }

        internal void Tick(float dt)
        {
            ActiveTime += dt;
            using (UnityEngine.Pool.ListPool<AbilityTask>.Get(out var now))
            {
                now.AddRange(tasks);
                foreach (var task in now) if (task.IsActive) task.Tick(dt);
            }
            if (IsActive) OnTick(dt);
        }

        internal void Forget(AbilityTask task) => tasks.Remove(task);

        /// <summary>The ability did what it had to do.</summary>
        public void End() => Finish(false);

        /// <summary>Stops it early. Returns false when it cannot be cancelled now.</summary>
        public bool Cancel()
        {
            if (!IsActive || !CanBeCancelled) return false;
            Finish(true);
            return true;
        }

        internal void Finish(bool cancelled)
        {
            if (!IsActive) return;
            IsActive = false;
            for (int i = tasks.Count - 1; i >= 0; i--) tasks[i].Stop(cancelled);
            tasks.Clear();
            foreach (var cue in cues) Owner.RemoveCue(cue);
            cues.Clear();
            Owner.Block(blockAbilities, false);
            Owner.Tags.Remove(ownedTags);
            OnEnd(cancelled);
            Owner.NotifyEnded(Spec, cancelled);
        }
        #endregion

        // An empty row under Also From allows nothing: it is one that was not filled in yet.
        internal bool TagsAllow(IGameplayTagged character)
        {
            if (activationTags.IsEmpty || activationTags.Matches(character)) return true;
            foreach (var state in alsoFrom) if (!state.IsEmpty && state.Matches(character)) return true;
            return false;
        }

        #region Cost and cooldown
        /// <summary>Pays the cost and starts the cooldown. Returns false, and does neither, when that is not possible any more.</summary>
        protected bool Commit()
        {
            if (!CanPay() || CooldownLeft > 0f) return false;
            if (cost && !AbilityCheats.NoCost) Owner.ApplyToSelf(MakeSpec(cost));
            if (cooldown && !AbilityCheats.NoCooldown) Owner.ApplyToSelf(MakeSpec(cooldown));
            return true;
        }

        /// <summary>Whether the character has what the ability costs.</summary>
        public virtual bool CanPay()
        {
            if (!cost || AbilityCheats.NoCost) return true;
            var spec = MakeSpec(cost);
            foreach (var modifier in cost.modifiers)
            {
                if (modifier.operation != ModifierOperation.Add) continue;
                float price = -modifier.magnitude.Evaluate(spec, Owner);
                if (price <= 0f) continue;
                float left = Owner.GetValue(modifier.attribute);
                if (left <= 0f || !costMayOverdraw && left < price) return false;
            }
            return true;
        }

        /// <summary>Seconds until it can start again.</summary>
        public float CooldownLeft => FindCooldown()?.TimeLeft ?? 0f;
        /// <summary>1 when the cooldown has just begun, 0 when it is over; for a clock on a button.</summary>
        public float CooldownFraction => FindCooldown() is { } active && active.Duration > 0f ? Mathf.Clamp01(active.TimeLeft / active.Duration) : 0f;

        ActiveEffect FindCooldown()
        {
            if (!cooldown || AbilityCheats.NoCooldown) return null;
            ActiveEffect longest = null;
            foreach (var effect in Owner.Effects)
            {
                if (effect.IsPaused || effect.Effect != cooldown && !effect.Effect.grantedTags.HasAny(cooldown.grantedTags)) continue;
                if (longest == null || effect.TimeLeft > longest.TimeLeft) longest = effect;
            }
            return longest;
        }
        #endregion
    }

    /// <summary>An ability that a character has.</summary>
    public class AbilitySpec
    {
        /// <summary>The asset.</summary>
        public GameplayAbility Asset { get; internal set; }
        /// <summary>The character's own copy.</summary>
        public GameplayAbility Ability { get; internal set; }
        /// <summary>Level for its effects.</summary>
        public float Level { get; set; } = 1f;
        /// <summary>The button that starts it; see <see cref="AbilitySystemComponent.PressInput"/>.</summary>
        public GameplayTag Input { get; set; }
        /// <summary>Its button is down.</summary>
        public bool InputHeld { get; internal set; }
        /// <summary>It runs.</summary>
        public bool IsActive => Ability && Ability.IsActive;
    }

    /// <summary>An ability that a character has from the start.</summary>
    [Serializable] public class StartupAbility
    {
        /// <summary>The ability.</summary>
        public GameplayAbility ability;
        /// <summary>The button that starts it.</summary>
        [TagFilter("Input"), Tooltip("The button that starts it; your code calls PressInput with this tag. Empty: no button.")]
        public GameplayTag input;
        /// <summary>Level for its effects.</summary>
        [Min(1f)] public float level = 1f;
    }
}

using System;
using LazyDude.Animation;
using LazyDude.Tags;

namespace LazyDude.Abilities
{
    /// <summary>
    /// Something an ability waits for. Set the callbacks when you make it and start it with
    /// <c>Run(new WaitDelay(1f) { Done = End })</c>. When the ability ends, so do its tasks, without a callback.
    /// </summary>
    public abstract class AbilityTask
    {
        /// <summary>The ability.</summary>
        public GameplayAbility Ability { get; private set; }
        /// <summary>The character.</summary>
        public AbilitySystemComponent Owner => Ability.Owner;
        /// <summary>It is still waiting.</summary>
        public bool IsActive { get; private set; }
        /// <summary>What it waits for, for the debugger.</summary>
        public virtual string Description => GetType().Name;

        internal void Start(GameplayAbility ability)
        {
            Ability = ability;
            IsActive = true;
            OnStart();
        }

        internal void Stop(bool cancelled)
        {
            if (!IsActive) return;
            IsActive = false;
            OnStop(cancelled);
        }

        /// <summary>Ends the task only; the ability goes on.</summary>
        public void Finish()
        {
            if (!IsActive) return;
            Stop(false);
            Ability.Forget(this);
        }

        /// <summary>It begins to wait.</summary>
        protected abstract void OnStart();
        /// <summary>Every frame.</summary>
        protected internal virtual void Tick(float dt) { }
        /// <summary>It is over: stop listening here.</summary>
        /// <param name="cancelled">The ability was cancelled.</param>
        protected virtual void OnStop(bool cancelled) { }
    }

    /// <summary>Waits some seconds.</summary>
    public class WaitDelay : AbilityTask
    {
        float left;

        /// <summary>The time is over.</summary>
        public Action Done;

        /// <summary>Waits this long.</summary>
        public WaitDelay(float seconds) => left = seconds;
        /// <inheritdoc/>
        public override string Description => $"Delay {left:0.0} s";
        /// <inheritdoc/>
        protected override void OnStart() { }
        /// <inheritdoc/>
        protected internal override void Tick(float dt)
        {
            left -= dt;
            if (left > 0f) return;
            Finish();
            Done?.Invoke();
        }
    }

    /// <summary>Waits for an event, from code or from a montage.</summary>
    public class WaitEvent : AbilityTask
    {
        readonly GameplayTag tag;
        readonly bool once;

        /// <summary>The event came.</summary>
        public Action<GameplayTag, AbilityEvent> Received;

        /// <param name="tag">This event or one below it.</param>
        /// <param name="once">Stops after the first one.</param>
        public WaitEvent(GameplayTag tag, bool once = true) => (this.tag, this.once) = (tag, once);
        /// <inheritdoc/>
        public override string Description => $"Event {tag}";
        /// <inheritdoc/>
        protected override void OnStart() => Owner.EventReceived += OnEvent;
        /// <inheritdoc/>
        protected override void OnStop(bool cancelled) => Owner.EventReceived -= OnEvent;

        void OnEvent(GameplayTag received, AbilityEvent data)
        {
            if (!IsActive || !received.Matches(tag)) return;
            if (once) Finish();
            Received?.Invoke(received, data);
        }
    }

    /// <summary>Waits until the character gets or loses a tag. Calls back at once when that is already so.</summary>
    public class WaitTag : AbilityTask
    {
        readonly GameplayTag tag;
        readonly bool present;

        /// <summary>The character has the tag, or no longer has it.</summary>
        public Action Done;

        /// <param name="tag">The tag.</param>
        /// <param name="present">Waits for it to appear; false waits until it is gone.</param>
        public WaitTag(GameplayTag tag, bool present = true) => (this.tag, this.present) = (tag, present);
        /// <inheritdoc/>
        public override string Description => present ? $"Tag {tag}" : $"No tag {tag}";
        /// <inheritdoc/>
        protected override void OnStart()
        {
            Owner.Tags.Changed += OnChanged;
            if (Owner.Tags.HasTag(tag) == present) Complete();
        }
        /// <inheritdoc/>
        protected override void OnStop(bool cancelled) => Owner.Tags.Changed -= OnChanged;

        void OnChanged(GameplayTag changed, bool added) { if (IsActive && changed == tag && added == present) Complete(); }
        void Complete() { Finish(); Done?.Invoke(); }
    }

    /// <summary>Waits until an attribute fulfils a condition. Calls back at once when it already does.</summary>
    public class WaitAttribute : AbilityTask
    {
        readonly GameplayAttribute attribute;
        readonly Predicate<float> condition;

        /// <summary>The condition is fulfilled.</summary>
        public Action Done;

        /// <summary>Waits for a value, for example <c>health => health &lt; 50f</c>.</summary>
        public WaitAttribute(GameplayAttribute attribute, Predicate<float> condition) => (this.attribute, this.condition) = (attribute, condition);
        /// <inheritdoc/>
        public override string Description => $"Attribute {attribute}";
        /// <inheritdoc/>
        protected override void OnStart()
        {
            Owner.AttributeChanged += OnChanged;
            if (condition(Owner.GetValue(attribute))) Complete();
        }
        /// <inheritdoc/>
        protected override void OnStop(bool cancelled) => Owner.AttributeChanged -= OnChanged;

        void OnChanged(AttributeValue changed, float before) { if (IsActive && changed.Attribute == attribute && condition(changed.Current)) Complete(); }
        void Complete() { Finish(); Done?.Invoke(); }
    }

    /// <summary>Plays a montage. When the ability is cancelled, the montage stops too.</summary>
    public class PlayMontage : AbilityTask
    {
        readonly MontageAsset montage;
        readonly string section;
        readonly float rate;

        /// <summary>It played to its end.</summary>
        public Action Completed;
        /// <summary>It begins to blend out by itself.</summary>
        public Action BlendingOut;
        /// <summary>Another montage took over, or it could not be played.</summary>
        public Action Interrupted;

        /// <summary>This run of the montage.</summary>
        public MontagePlayback Playback { get; private set; }

        /// <param name="montage">The montage.</param>
        /// <param name="section">Where it starts; null for the first section.</param>
        /// <param name="rate">Speed.</param>
        public PlayMontage(MontageAsset montage, string section = null, float rate = 1f) => (this.montage, this.section, this.rate) = (montage, section, rate);
        /// <inheritdoc/>
        public override string Description => $"Montage {(montage ? montage.name : "None")} {section}";

        /// <inheritdoc/>
        protected override void OnStart()
        {
            string start = section ?? (montage && montage.sections.Length > 0 ? montage.sections[0].name : null);
            Playback = Owner.Montages && start != null ? Owner.Montages.Play(montage, start, rate) : null;
            if (Playback == null) { Finish(); Interrupted?.Invoke(); return; }
            Playback.BlendingOut += OnBlendingOut;
            Playback.Ended += OnEnded;
        }

        /// <inheritdoc/>
        protected override void OnStop(bool cancelled)
        {
            if (Playback == null) return;
            Playback.BlendingOut -= OnBlendingOut;
            Playback.Ended -= OnEnded;
            if (cancelled && Owner.Montages.Current == Playback) Owner.Montages.Stop(montage, montage.blendOut);
        }

        void OnBlendingOut(bool interrupted) { if (IsActive && !interrupted) BlendingOut?.Invoke(); }

        void OnEnded(bool interrupted)
        {
            if (!IsActive) return;
            Finish();
            (interrupted ? Interrupted : Completed)?.Invoke();
        }
    }
}

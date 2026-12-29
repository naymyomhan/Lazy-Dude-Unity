using System;
using System.Collections.Generic;
using LazyDude.Animation;
using LazyDude.Tags;
using UnityEngine;

namespace LazyDude.Abilities
{
    // The abilities of the character, and the events that go to them.
    public partial class AbilitySystemComponent
    {
        readonly List<AbilitySpec> abilities = new List<AbilitySpec>();
        readonly GameplayTagCounter blocked = new GameplayTagCounter();
        MontagePlayer montages;

        /// <summary>The abilities the character has.</summary>
        public IReadOnlyList<AbilitySpec> Abilities { get { Initialize(); return abilities; } }
        /// <summary>Tags of abilities that cannot start now.</summary>
        public GameplayTagCounter BlockedAbilities => blocked;
        /// <summary>Plays the character's montages; null when it has none.</summary>
        public MontagePlayer Montages { get { Initialize(); return montages; } }

        /// <summary>An ability started.</summary>
        public event Action<AbilitySpec> AbilityActivated;
        /// <summary>An ability is over; true when it was cancelled.</summary>
        public event Action<AbilitySpec, bool> AbilityEnded;
        /// <summary>An ability did not start.</summary>
        public event Action<AbilitySpec, ActivationFailure> ActivationFailed;
        /// <summary>An event reached the character, from code or from a montage.</summary>
        public event Action<GameplayTag, AbilityEvent> EventReceived;

        void InitializeAbilities()
        {
            if (TryGetComponent(out montages)) montages.EventReceived += tag => SendEvent(tag);
            foreach (var startup in startupAbilities) if (startup.ability) GiveAbility(startup.ability, startup.level, startup.input);
        }

        #region Having abilities
        /// <summary>Gives the character an ability.</summary>
        /// <param name="input">The button that starts it, if any.</param>
        public AbilitySpec GiveAbility(GameplayAbility asset, float level = 1f, GameplayTag input = default)
        {
            Initialize();
            var spec = new AbilitySpec { Asset = asset, Ability = Instantiate(asset), Level = level, Input = input };
            spec.Ability.name = asset.name;
            spec.Ability.hideFlags = HideFlags.DontSave;
            abilities.Add(spec);
            spec.Ability.Give(this, spec);
            return spec;
        }

        /// <summary>Takes an ability away; when it runs, it is cancelled.</summary>
        public void RemoveAbility(AbilitySpec spec)
        {
            if (spec == null || !abilities.Remove(spec)) return;
            spec.Ability.Finish(true);
            if (Application.isPlaying) Destroy(spec.Ability);
            else DestroyImmediate(spec.Ability);
        }

        void RemoveAllAbilities() { while (abilities.Count > 0) RemoveAbility(abilities[abilities.Count - 1]); }

        /// <summary>The character's copy of an ability; null when it has none.</summary>
        public AbilitySpec FindAbility(GameplayAbility asset) { Initialize(); return abilities.Find(s => s.Asset == asset); }
        /// <summary>The first ability of this class; null when it has none.</summary>
        public AbilitySpec FindAbility<T>() where T : GameplayAbility { Initialize(); return abilities.Find(s => s.Ability is T); }
        /// <summary>Whether an ability with this tag runs.</summary>
        public bool IsRunning(GameplayTag abilityTag) => abilities.Exists(s => s.IsActive && s.Ability.assetTags.HasTag(abilityTag));
        #endregion

        #region Starting and stopping
        /// <summary>Whether an ability could start now, and if not, why.</summary>
        public bool CanActivate(AbilitySpec spec, out ActivationFailure failure)
        {
            failure = ActivationFailure.None;
            if (spec == null || !abilities.Contains(spec)) { failure = ActivationFailure.NotGiven; return false; }
            var ability = spec.Ability;
            if (ability.IsActive && !ability.restartable) failure = ActivationFailure.AlreadyActive;
            else if (!ability.TagsAllow(this)) failure = ActivationFailure.Tags;
            else if (IsBlocked(ability)) failure = ActivationFailure.Blocked;
            else if (ability.CooldownLeft > 0f) failure = ActivationFailure.Cooldown;
            else if (!ability.CanPay()) failure = ActivationFailure.Cost;
            else if (!ability.CanActivate()) failure = ActivationFailure.OwnCheck;
            return failure == ActivationFailure.None;
        }

        bool IsBlocked(GameplayAbility ability)
        {
            foreach (var tag in blocked.Tags) if (ability.assetTags.HasTag(tag)) return true;
            return false;
        }

        /// <summary>Starts an ability if it can start.</summary>
        public bool TryActivate(AbilitySpec spec, AbilityEvent trigger = null)
        {
            Initialize();
            if (!CanActivate(spec, out var failure)) { ActivationFailed?.Invoke(spec, failure); return false; }
            spec.Ability.Finish(true);
            AbilityActivated?.Invoke(spec);
            spec.Ability.Activate(trigger);
            return true;
        }

        /// <summary>Starts the character's copy of an ability.</summary>
        public bool TryActivate(GameplayAbility asset) => TryActivate(FindAbility(asset));
        /// <summary>Starts the first ability of this class.</summary>
        public bool TryActivate<T>() where T : GameplayAbility => TryActivate(FindAbility<T>());

        /// <summary>Starts the first ability with this tag that can start.</summary>
        public bool TryActivate(GameplayTag abilityTag)
        {
            Initialize();
            foreach (var spec in abilities.ToArray())
                if (spec.Ability && spec.Ability.assetTags.HasTag(abilityTag) && TryActivate(spec)) return true;
            return false;
        }

        /// <summary>Cancels the running abilities that have one of the tags.</summary>
        /// <param name="except">This one goes on.</param>
        public void CancelAbilities(GameplayTagContainer abilityTags, AbilitySpec except = null)
        {
            if (abilityTags.IsEmpty) return;
            foreach (var spec in abilities.ToArray())
                if (spec != except && spec.IsActive && spec.Ability.assetTags.HasAny(abilityTags)) spec.Ability.Cancel();
        }

        /// <summary>Cancels every running ability.</summary>
        public void CancelAllAbilities() { foreach (var spec in abilities.ToArray()) if (spec.IsActive) spec.Ability.Cancel(); }

        internal void Block(GameplayTagContainer abilityTags, bool block)
        {
            if (block) blocked.Add(abilityTags);
            else blocked.Remove(abilityTags);
        }

        internal void NotifyEnded(AbilitySpec spec, bool cancelled) => AbilityEnded?.Invoke(spec, cancelled);

        void TickAbilities(float dt)
        {
            using (UnityEngine.Pool.ListPool<AbilitySpec>.Get(out var now))
            {
                now.AddRange(abilities);
                foreach (var spec in now) if (spec.IsActive) spec.Ability.Tick(dt);
            }
        }
        #endregion

        #region Events and input
        /// <summary>Tells the character that something happened: running abilities can wait for it, others start with it.</summary>
        public void SendEvent(GameplayTag tag, AbilityEvent data = null)
        {
            Initialize();
            EventReceived?.Invoke(tag, data);
            if (!abilities.Exists(s => !s.Ability.triggers.IsEmpty)) return;
            foreach (var spec in abilities.ToArray())
                if (spec.Ability && Triggers(spec.Ability, tag)) TryActivate(spec, data ?? new AbilityEvent());
        }

        /// <summary>Whether an event with this tag would start one of its abilities now.</summary>
        public bool CanTrigger(GameplayTag tag)
        {
            Initialize();
            foreach (var spec in abilities) if (Triggers(spec.Ability, tag) && CanActivate(spec, out _)) return true;
            return false;
        }

        static bool Triggers(GameplayAbility ability, GameplayTag tag)
        {
            foreach (var trigger in ability.triggers) if (tag.Matches(trigger)) return true;
            return false;
        }

        /// <summary>A button went down: starts the abilities on it, or tells the running ones.</summary>
        /// <returns>True when an ability started.</returns>
        public bool PressInput(GameplayTag input)
        {
            Initialize();
            bool started = false;
            foreach (var spec in abilities.ToArray())
            {
                if (!spec.Input.IsValid || spec.Input != input) continue;
                spec.InputHeld = true;
                if (spec.IsActive && !spec.Ability.restartable) spec.Ability.OnInputPressed();
                else started |= TryActivate(spec);
            }
            return started;
        }

        /// <summary>A button went up.</summary>
        public void ReleaseInput(GameplayTag input)
        {
            foreach (var spec in abilities.ToArray())
            {
                if (!spec.Input.IsValid || spec.Input != input) continue;
                spec.InputHeld = false;
                if (spec.IsActive) spec.Ability.OnInputReleased();
            }
        }
        #endregion
    }
}

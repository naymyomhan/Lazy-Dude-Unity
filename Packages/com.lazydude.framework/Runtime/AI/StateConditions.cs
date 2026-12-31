using System;
using System.Collections.Generic;
using LazyDude.Abilities;
using LazyDude.Tags;
using UnityEngine;

namespace LazyDude.AI
{
    /// <summary>One of several conditions holds.</summary>
    [Serializable] public class AnyOfCondition : StateCondition
    {
        /// <summary>The conditions.</summary>
        [SerializeReference, SubclassPicker] public List<StateCondition> conditions = new List<StateCondition>();

        /// <inheritdoc/>
        protected override void OnBound() { foreach (var condition in conditions) condition?.Bind(Tree, State); }
        /// <inheritdoc/>
        protected override bool Test() => conditions.Exists(c => c != null && c.Holds);
        /// <inheritdoc/>
        public override string Describe() => conditions.Count == 0 ? "any of nothing" : string.Join(" or ", conditions.ConvertAll(c => c == null ? "?" : c.Text));
        /// <inheritdoc/>
        public override void Validate(List<string> problems)
        {
            if (conditions.Count == 0) problems.Add("Any Of has no conditions, so it never holds.");
            foreach (var condition in conditions) condition?.Validate(problems);
        }
    }

    /// <summary>The agent has a target.</summary>
    [Serializable] public class HasTargetCondition : StateCondition
    {
        /// <inheritdoc/>
        protected override bool Test() => Agent?.Target;
        /// <inheritdoc/>
        public override string Describe() => "has a target";
    }

    /// <summary>
    /// What it does among those who fight its target: press it, surround it or watch. Without a <see cref="CrowdRing"/> on the
    /// target, and for somebody who fights alone, it is always Front.
    /// </summary>
    [Serializable] public class CrowdRoleCondition : StateCondition
    {
        /// <summary>The role asked for.</summary>
        [Tooltip("Front: it presses the target. Around: it surrounds it and holds back. Watch: it stays farther away. How many have which role is in the Crowd Settings of the target.")]
        public CrowdRole role = CrowdRole.Around;

        /// <inheritdoc/>
        protected override bool Test() => CrowdRing.RoleAround(Agent?.Target, Owner) == role;
        /// <inheritdoc/>
        public override string Describe() => role switch { CrowdRole.Front => "in front", CrowdRole.Around => "around the target", _ => "watches" };
    }

    /// <summary>The target is this far away; no without one.</summary>
    [Serializable] public class TargetDistanceCondition : StateCondition
    {
        /// <summary>At least so far.</summary>
        [Min(0f)] public float min;
        /// <summary>At most so far.</summary>
        [Min(0f)] public float max = 3f;

        /// <inheritdoc/>
        protected override bool Test()
        {
            if (!(Agent?.Target is { } target) || !target) return false;
            float distance = Vector3.Distance(Owner.transform.position, target.position);
            return distance >= min && distance <= max;
        }

        /// <inheritdoc/>
        public override string Describe() => min <= 0f ? $"target within {max:0.#} m" : $"target {min:0.#} to {max:0.#} m away";
        /// <inheritdoc/>
        public override void Validate(List<string> problems) { if (min >= max) problems.Add("Target Distance: Min must be smaller than Max."); }
    }

    /// <summary>The gameplay tags of the owner, or of the target, fit.</summary>
    [Serializable] public class TagsCondition : StateCondition
    {
        /// <summary>Whose tags.</summary>
        public QuerySubject of = QuerySubject.Self;
        /// <summary>What they are asked.</summary>
        public GameplayTagQuery tags = new GameplayTagQuery();

        /// <inheritdoc/>
        protected override bool Test()
        {
            var whose = of == QuerySubject.Self ? Owner.transform : Agent?.Target;
            return whose && whose.GetComponentInParent<IGameplayTagOwner>() is { } owner && tags.Matches(owner.Tags);
        }

        /// <inheritdoc/>
        public override string Describe() => $"{(of == QuerySubject.Self ? "tags" : "target's tags")}: {tags}";
        /// <inheritdoc/>
        public override void Validate(List<string> problems) { if (tags.IsEmpty) problems.Add("Tags: no tag is asked for."); }
    }

    /// <summary>An attribute of the owner lies in a range, as a share of another one; for the phases of a boss.</summary>
    [Serializable] public class AttributeCondition : StateCondition
    {
        /// <summary>The attribute, for example health.</summary>
        public GameplayAttribute attribute;
        /// <summary>Its largest value, for example max health; none to compare the plain number.</summary>
        [Tooltip("Compares a share of this one, for example of Max Health. None compares the plain number.")]
        public GameplayAttribute outOf;
        /// <summary>At least this.</summary>
        [Tooltip("At least this. Below 0 for one that can be overdrawn, such as a stamina with debts.")]
        public float min;
        /// <summary>Less than this.</summary>
        [Tooltip("Less than this. With Out Of, 0.5 is one half.")]
        public float max = 0.5f;

        AbilitySystemComponent abilities;

        /// <inheritdoc/>
        protected override void OnBound() => abilities = Owner.GetComponentInParent<AbilitySystemComponent>();

        /// <inheritdoc/>
        protected override bool Test()
        {
            if (!abilities) return false;
            float value = abilities.GetValue(attribute);
            if (outOf.IsValid) value = abilities.GetValue(outOf) is var whole && whole > 0f ? value / whole : 0f;
            return value >= min && value < max;
        }

        /// <inheritdoc/>
        public override string Describe() => outOf.IsValid ? min <= 0f ? $"{Words(attribute.Field)} below {max * 100f:0.#} %" : $"{Words(attribute.Field)} {min * 100f:0.#} to {max * 100f:0.#} %" : $"{Words(attribute.Field)} {min:0.#} to {max:0.#}";
        /// <inheritdoc/>
        public override void Validate(List<string> problems)
        {
            if (!attribute.IsValid) problems.Add("Attribute: choose an attribute.");
            if (min >= max) problems.Add("Attribute: Min must be smaller than Max.");
        }
    }

    /// <summary>The state has not run for a while.</summary>
    [Serializable] public class CooldownCondition : StateCondition
    {
        /// <summary>Seconds since it was last left.</summary>
        [Min(0f)] public float seconds = 5f;

        /// <inheritdoc/>
        protected override bool Test() => !State.IsActive && Tree.Time - State.LeftAt >= seconds;
        /// <inheritdoc/>
        public override string Describe() => $"not in the last {seconds:0.#} s";
    }

    /// <summary>The state has run for a while.</summary>
    [Serializable] public class ActiveTimeCondition : StateCondition
    {
        /// <summary>Seconds since it was entered.</summary>
        [Min(0f)] public float seconds = 3f;

        /// <inheritdoc/>
        protected override bool Test() => State.IsActive && State.ActiveTime >= seconds;
        /// <inheritdoc/>
        public override string Describe() => $"after {seconds:0.#} s";
    }

    /// <summary>Luck. For a transition that is asked in every tick, luck comes sooner or later; use it on states.</summary>
    [Serializable] public class ChanceCondition : StateCondition
    {
        /// <summary>1 is always.</summary>
        [Range(0f, 1f)] public float chance = 0.5f;

        /// <inheritdoc/>
        protected override bool Test() => UnityEngine.Random.value < chance;
        /// <inheritdoc/>
        public override string Describe() => $"{chance * 100f:0} % chance";
    }
}

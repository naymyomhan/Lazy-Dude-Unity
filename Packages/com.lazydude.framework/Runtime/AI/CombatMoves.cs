using System;
using System.Collections.Generic;
using System.Linq;
using LazyDude.Abilities;
using LazyDude.Tags;
using UnityEngine;

namespace LazyDude.AI
{
    /// <summary>
    /// Condition of a situation: it may attack now. It asks for its turn, so put it before the situations with attacks, turned
    /// around, for what it does while it waits. With Walks End With It it goes on asking and leaves its walk as
    /// soon as it may attack.
    /// </summary>
    [Serializable] public class GetsTurnCondition : StateCondition
    {
        /// <inheritdoc/>
        protected override bool Test() => Agent is ITurnTaker one && one.AskForTurn();
        /// <inheritdoc/>
        public override string Describe() => "gets its turn to attack";
    }

    /// <summary>Condition of a situation: it bides its time, see <see cref="Patience"/>.</summary>
    [Serializable] public class BidesItsTimeCondition : StateCondition
    {
        /// <inheritdoc/>
        protected override bool Test() => Agent is IPatient { BidesItsTime: true };
        /// <inheritdoc/>
        public override string Describe() => "bides its time";
    }

    /// <summary>
    /// Move: walks around the target and looks for an opening: an attack that cannot reach it, or a target that
    /// is out of breath. Over when it sees one, and when it loses patience.
    /// </summary>
    [Serializable] public class AwaitOpeningMove : WalkAroundTask
    {
        IPatient patient;

        /// <inheritdoc/>
        protected override void OnBound() { base.OnBound(); patient = Agent as IPatient; }
        /// <inheritdoc/>
        protected internal override TaskResult OnTick(float dt) => patient is not { BidesItsTime: true } || patient.Patience.FindsItsMoment(dt) ? TaskResult.Succeeded : base.OnTick(dt);
        /// <inheritdoc/>
        protected internal override void OnExit() { patient?.Patience.StopWatching(); base.OnExit(); }
        /// <inheritdoc/>
        public override string Describe() => $"wait for an opening at {distance} m";
    }

    /// <summary>
    /// Move: hops, looking at the target. Where to is measured from the line to the target at the moment it starts,
    /// so several hops of about 75 degrees to the same side go around the target. The character needs an
    /// <see cref="IHopper"/>; how long a hop takes is up to that, how far it goes is said here.
    /// </summary>
    [Serializable] public class HopMove : FighterTask, IMoveTask, IMoveNeeds
    {
        /// <summary>Degrees off the way to the target.</summary>
        [Tooltip("Degrees off the way to the target, at random between the two: 180 straight back, 90 to the side, 135 back and aside, 45 ahead and aside. Straight aside ends a little farther away; about 75 keeps the distance and goes around the target. Nearer to 0 it hops towards the target.")]
        public FloatRange angle = new FloatRange(180f, 180f);
        /// <summary>To which side.</summary>
        [Tooltip("To which side it hops, seen from itself. Either: by luck to one that has room. Same As Before goes on to where its last hop or walk in this fight went, to get around the target. Where this side has no room, it does not choose the hop.")]
        public SideChoice side;
        /// <summary>Metres that it hops.</summary>
        [Tooltip("Metres that it hops, at random between the two. The time stays the same, so a long one is faster.")]
        public FloatRange distance = new FloatRange(2f, 2f);
        /// <summary>Metres of ground that it needs there.</summary>
        [Tooltip("Metres of ground that it needs there, for a character of size 1. A longer hop needs its own distance.")]
        [Min(0f)] public float room = 2.5f;

        // Nearer to straight back than this a hop has no side. Halfway between the side and back it counts as a retreat.
        const float StraightBack = 170f, Retreats = 135f;
        IHopper hopper;

        /// <inheritdoc/>
        protected override void OnBound() { base.OnBound(); hopper = Owner.GetComponent<IHopper>(); }

        /// <inheritdoc/>
        public MoveKind Kind => (angle.min + angle.max) * 0.5f > Retreats ? MoveKind.Retreat : MoveKind.Circle;
        /// <inheritdoc/>
        public bool IsCommitted => Result == TaskResult.Running && Fighter.IsBusy;
        /// <inheritdoc/>
        public string WhyNot() => hopper == null ? "cannot hop" : Choose() == null ? "no room there" : null;

        /// <inheritdoc/>
        public string Missing(UnityEngine.Object entry)
            => MissingForAny(entry) ?? (PartOf<IHopper>(entry) is { } body && ProblemWith(body.WhyNoHopTo) != null ? "has no clip for this hop, see Data Validation" : null);

        /// <summary>Which clip a hop needs is only known when its angle is set.</summary>
        public string MissingForAny(UnityEngine.Object entry) => PartOf<IHopper>(entry)?.LacksToHop;

        /// <summary>What a character cannot do of this hop, or does so that it looks wrong; null when all is well.</summary>
        public string ProblemFor(IHopper body) => ProblemWith(off => body.WhyNoHopTo(off) ?? body.WhatLooksWrong(off, distance.max));

        string ProblemWith(Func<float, string> way)
        {
            foreach (float off in new[] { angle.min, angle.max })
            {
                if (side != SideChoice.Left && way(off) is { } right) return right;
                if (side != SideChoice.Right && way(-off) is { } left) return left;
            }
            return null;
        }

        // Where it hops now, and on which side that is. When the angle that was drawn has no room, another one between the two may.
        (Vector3 direction, int side)? Choose()
        {
            float toTarget = LazyMath.Yaw(Fighter.Target.position - Owner.transform.position), needs = Mathf.Max(room * hopper.Size, distance.max);
            int wanted = side.After(Tree.Moves?.LastSide ?? 0), first = wanted != 0 ? wanted : UnityEngine.Random.value < 0.5f ? 1 : -1;
            foreach (float degrees in new[] { angle.Random(), angle.min, (angle.min + angle.max) * 0.5f, angle.max })
            {
                if (IsFree(first, out var direction)) return (direction, first);
                if (wanted == 0 && IsFree(-first, out direction)) return (direction, -first);

                bool IsFree(int to, out Vector3 way) => hopper.CanHop(way = LazyMath.YawToDirection(toTarget + degrees * to), needs);
            }
            return null;
        }

        /// <inheritdoc/>
        protected internal override TaskResult OnEnter()
        {
            if (hopper == null || Choose() is not { } way) return TaskResult.Failed;
            Agent.LookAt = Agent.Target.position;
            if (!hopper.Hop(way.direction, distance.Random(), Fighter.Target)) return TaskResult.Failed;
            if (angle.max < StraightBack) Tree.Moves?.WentTo(way.side);
            return TaskResult.Running;
        }

        // Busy, but not hopping any more: something threw it out of the hop, which it has not done then.
        /// <inheritdoc/>
        protected internal override TaskResult OnTick(float dt) => hopper.IsHopping ? TaskResult.Running : Fighter.IsBusy ? TaskResult.Failed : TaskResult.Succeeded;
        /// <inheritdoc/>
        protected internal override void OnExit() => Agent.LookAt = null;

        /// <inheritdoc/>
        public override string Describe()
        {
            string where = angle.min >= StraightBack ? "back" : $"{angle} degrees off the target";
            return $"hop {distance} m {where}{(side == SideChoice.Either || angle.min >= StraightBack ? "" : ", " + side.InWords())}";
        }

        /// <inheritdoc/>
        public override void Validate(List<string> problems)
        {
            if (!angle.IsSound || angle.min < 0f || angle.max > 180f) problems.Add("Angle: from 0 to 180, and the first number must not be larger than the second.");
            if (!distance.IsSound || distance.min <= 0f) problems.Add("Distance: more than 0, and the first number must not be larger than the second.");
        }
    }

    /// <summary>
    /// Holds the guard up at the same time as something else, in those of its rounds in which it guards, see
    /// <see cref="IGuarder.GuardsThisRound"/>. One that cannot guard does nothing.
    /// </summary>
    [Serializable] public class HoldGuardTask : FighterTask
    {
        /// <summary>In every round.</summary>
        [Tooltip("In every round, for a move of which the raised guard is the sign.")]
        public bool always;

        IGuarder guarder;

        /// <inheritdoc/>
        protected override void OnBound() { base.OnBound(); guarder = Owner.GetComponent<IGuarder>(); }
        /// <inheritdoc/>
        protected internal override TaskResult OnEnter() { if (guarder != null) guarder.WantsGuard = always || guarder.GuardsThisRound; return TaskResult.Running; }
        /// <inheritdoc/>
        protected internal override void OnExit() { if (guarder != null) guarder.WantsGuard = false; }
        /// <inheritdoc/>
        public override string Describe() => always ? "guard up, always" : "guard up";
    }

    /// <summary>
    /// Move that answers an attack of the target: it stands and holds its guard up, looking at the target, until
    /// no attack began and no blow came for a while. A blow that it cannot hold, or something else that happens, ends it.
    /// </summary>
    [Serializable] public class GuardMove : FighterTask, IMoveTask, IMoveNeeds
    {
        /// <summary>Seconds after the last attack.</summary>
        [Tooltip("Seconds it keeps the guard up after the last attack that the target began, or the last blow that came.")]
        [Min(0.1f)] public float staysUpFor = 0.8f;

        const float RaisedWithin = 0.2f;   // the guard goes up in the next frame, or something else keeps it down
        float left, waited;
        bool raised;
        IGuarder guarder;

        /// <inheritdoc/>
        protected override void OnBound() { base.OnBound(); guarder = Owner.GetComponent<IGuarder>(); }

        /// <inheritdoc/>
        public MoveKind Kind => MoveKind.Defend;
        /// <summary>Until the guard is up. One that guards out of reeling is still busy with that when it begins.</summary>
        public bool IsCommitted => Result == TaskResult.Running && !raised;
        /// <inheritdoc/>
        public string WhyNot() => guarder is { CanGuard: true } ? null : "cannot guard now";

        /// <inheritdoc/>
        public string Missing(UnityEngine.Object entry) => PartOf<IGuarder>(entry)?.LacksToGuard;

        /// <inheritdoc/>
        protected internal override TaskResult OnEnter()
        {
            if (guarder == null) return TaskResult.Failed;
            (guarder.WantsGuard, left, waited, raised) = (true, staysUpFor, 0f, false);
            Agent.Mover.Stop();
            Agent.LookAt = Agent.Target.position;
            return TaskResult.Running;
        }

        /// <inheritdoc/>
        protected internal override TaskResult OnTick(float dt)
        {
            Agent.LookAt = Agent.Target.position;
            raised |= guarder.IsGuarding;
            if (!raised && (waited += dt) > RaisedWithin) return TaskResult.Failed;
            return (left -= dt) > 0f ? TaskResult.Running : TaskResult.Succeeded;
        }

        /// <inheritdoc/>
        protected internal override void OnEvent(GameplayTag tag)
        {
            if (guarder.HasToGuardAfter(tag)) left = staysUpFor;
        }

        /// <inheritdoc/>
        protected internal override void OnExit() { if (guarder != null) guarder.WantsGuard = false; Agent.LookAt = null; }
        /// <inheritdoc/>
        public override string Describe() => $"guard until no attack came for {staysUpFor:0.##} s";
    }

    /// <summary>
    /// Move: raises its weapon and throws back the next blow from the front. Needs an ability that is an
    /// <see cref="IParryAbility"/>, which has the times. Done when it threw one back, so that a situation can follow with the
    /// answer; failed when nobody struck, or when a blow came from the side.
    /// </summary>
    [Serializable] public class ParryMove : AbilityMove<IParryAbility>
    {
        /// <inheritdoc/>
        public override MoveKind Kind => MoveKind.Defend;
        /// <inheritdoc/>
        protected override string Name => "Parry";
        /// <inheritdoc/>
        public override string Describe() => "raise the weapon and parry";
    }

    /// <summary>Move: gets its breath back, open to every blow. Needs an ability that is an <see cref="ICatchBreathAbility"/>, which says how long.</summary>
    [Serializable] public class CatchBreathMove : AbilityMove<ICatchBreathAbility>
    {
        /// <inheritdoc/>
        public override MoveKind Kind => MoveKind.Other;
        /// <inheritdoc/>
        protected override string Name => "Winded";
        /// <inheritdoc/>
        public override string Describe() => "catch its breath";
    }

    /// <summary>Move: makes itself stronger for a time, and can be stopped meanwhile. Needs an ability that is an <see cref="IPowerUpAbility"/>, which says what it gets.</summary>
    [Serializable] public class PowerUpMove : AbilityMove<IPowerUpAbility>
    {
        /// <inheritdoc/>
        public override MoveKind Kind => MoveKind.Other;
        /// <inheritdoc/>
        protected override string Name => "Power Up";
        /// <inheritdoc/>
        public override string Describe() => "power up";
    }

    /// <summary>Move that is one ability from beginning to end. It looks at the target meanwhile.</summary>
    [Serializable] public abstract class AbilityMove<T> : FighterTask, IMoveTask, IMoveNeeds where T : class, IMoveAbility
    {
        AbilitySystemComponent abilities;
        AbilitySpec spec;

        /// <summary>What the ability is called in a sentence.</summary>
        protected abstract string Name { get; }

        /// <inheritdoc/>
        public abstract MoveKind Kind { get; }
        /// <inheritdoc/>
        public bool IsCommitted => spec is { IsActive: true };
        /// <inheritdoc/>
        public bool WasDone => spec?.Ability is T { WasDone: true };
        /// <inheritdoc/>
        public string WhyNot() => spec == null ? $"has no ability {Name}" : abilities.CanActivate(spec, out _) ? null : "cannot do it now";
        /// <inheritdoc/>
        public string Missing(UnityEngine.Object entry) => PartOf<IAbilityUser>(entry) is { } user && !user.KnownAbilities.Any(a => a is T) ? $"needs the ability {Name}" : null;

        /// <inheritdoc/>
        protected override void OnBound()
        {
            base.OnBound();
            abilities = Owner.GetComponentInParent<AbilitySystemComponent>();
            spec = abilities ? abilities.FindAbility<T>() : null;
        }

        /// <inheritdoc/>
        protected internal override TaskResult OnEnter()
        {
            Agent.Mover.Stop();
            return spec != null && abilities.TryActivate(spec) ? OnTick(0f) : TaskResult.Failed;
        }

        // Over, but still busy: something threw it out.
        /// <inheritdoc/>
        protected internal override TaskResult OnTick(float dt)
        {
            Agent.LookAt = Agent.Target.position;
            return spec.IsActive ? TaskResult.Running : !Fighter.IsBusy && WasDone ? TaskResult.Succeeded : TaskResult.Failed;
        }

        /// <inheritdoc/>
        protected internal override void OnExit() => Agent.LookAt = null;
    }
}

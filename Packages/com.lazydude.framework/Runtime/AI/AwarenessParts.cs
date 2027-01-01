using System;
using System.Collections.Generic;
using LazyDude.Animation;
using UnityEngine;
using UnityEngine.AI;

namespace LazyDude.AI
{
    /// <summary>Somebody is known at least this well (<see cref="Perception.Level"/>).</summary>
    [Serializable] public class AwarenessCondition : StateCondition
    {
        /// <summary>At least this level.</summary>
        [Tooltip("At least this level. Suspicious: something was there. Search: somebody is there. Alert: it knows who and where he is.")]
        public AwarenessLevel atLeast = AwarenessLevel.Suspicious;

        Perception perception;

        /// <inheritdoc/>
        protected override void OnBound() => perception = Owner.GetComponent<Perception>();
        /// <inheritdoc/>
        protected override bool Test() => perception && perception.Level >= atLeast;
        /// <inheritdoc/>
        public override string Describe() => atLeast switch { AwarenessLevel.Suspicious => "suspects somebody", AwarenessLevel.Search => "knows that somebody is there", AwarenessLevel.Alert => "is sure of somebody", _ => "always" };
    }

    /// <summary>
    /// Stands and looks at where it noticed something: the head first, when the model has a <see cref="Animation.LookAt"/>, and
    /// the body only when that is too far to the side. Done when nothing is suspicious any more; how long that takes is up to
    /// its <see cref="AwarenessSettings"/>.
    /// </summary>
    [Serializable] public class LookWhereNoticedTask : StateTask
    {
        /// <summary>From here on the body turns too.</summary>
        [Tooltip("Degrees to the side from which on the whole body turns. Up to there only the head does, when the model has a Look At.")]
        [Range(0f, 180f)] public float bodyTurnsFrom = 60f;

        Perception perception;
        LookAt head;
        bool turns;

        /// <inheritdoc/>
        protected override void OnBound() => (perception, head) = (Owner.GetComponent<Perception>(), Owner.GetComponentInChildren<LookAt>());

        /// <inheritdoc/>
        protected internal override TaskResult OnEnter()
        {
            turns = false;
            return Agent == null || !perception ? TaskResult.Failed : Follow();
        }

        /// <inheritdoc/>
        protected internal override TaskResult OnTick(float dt) => Follow();

        TaskResult Follow()
        {
            if (perception.MostSuspicious is not { } suspect) return TaskResult.Succeeded;
            Vector3 place = suspect.LastPosition;
            if (head) head.Point = place;
            turns |= !head || Mathf.Abs(Mathf.DeltaAngle(Owner.transform.eulerAngles.y, LazyMath.Yaw(place - Owner.transform.position))) >= bodyTurnsFrom;
            if (turns) Agent.LookAt = place;
            return TaskResult.Running;
        }

        /// <inheritdoc/>
        protected internal override void OnExit()
        {
            if (head) head.Point = null;
            if (Agent != null) Agent.LookAt = null;
        }

        /// <inheritdoc/>
        public override string Describe() => "look where it noticed something";
    }

    /// <summary>
    /// Goes to some places around where it stands and looks around at each. Places without a way to them are left out; when
    /// there is none at all, it is done at once.
    /// </summary>
    [Serializable] public class SearchAroundTask : LookAroundTask
    {
        // A way around a corner may be longer than straight, but not lead somewhere else altogether.
        const float LongestWay = 2f, OnNavMesh = 0.5f, Acceptance = 0.1f;
        const int Tries = 8;

        /// <summary>How many places.</summary>
        [Tooltip("How many places it goes to, at random between the two whole numbers.")]
        public FloatRange places = new FloatRange(2f, 3f);
        /// <summary>How far they are.</summary>
        [Tooltip("Metres from where it stands at first, at random between the two.")]
        public FloatRange distance = new FloatRange(2.5f, 5f);

        Vector3 center;
        float direction;
        int left;
        bool walks;
        NavMeshPath path;

        /// <inheritdoc/>
        protected internal override TaskResult OnEnter()
        {
            if (Agent == null) return TaskResult.Failed;
            (center, direction, left) = (Owner.transform.position, UnityEngine.Random.Range(0f, 360f), Mathf.Max(1, Mathf.RoundToInt(places.Random())));
            return GoOn();
        }

        /// <inheritdoc/>
        protected internal override TaskResult OnTick(float dt)
        {
            if (walks)
            {
                if (Agent.Mover.Status == MoveStatus.Moving) return TaskResult.Running;
                walks = false;
                return Agent.Mover.Status == MoveStatus.Reached ? base.OnEnter() : GoOn();
            }
            return base.OnTick(dt) == TaskResult.Running ? TaskResult.Running : GoOn();
        }

        TaskResult GoOn()
        {
            Agent.LookAt = null;
            while (left-- > 0)
            {
                if (!Find(out var place)) continue;
                Agent.Mover.MoveTo(place, Acceptance);
                walks = true;
                return TaskResult.Running;
            }
            return TaskResult.Succeeded;
        }

        // Each one on another side than the last.
        bool Find(out Vector3 place)
        {
            path ??= new NavMeshPath();
            direction += 120f;
            for (int i = 0; i < Tries; i++)
            {
                float far = distance.Random();
                Vector3 wanted = center + LazyMath.YawToDirection(direction + UnityEngine.Random.Range(-60f, 60f)) * far;
                place = wanted;
                if (!NavMesh.SamplePosition(wanted, out var found, OnNavMesh, NavMesh.AllAreas)) continue;
                place = found.position;
                if (PathFollower.CalculatePath(Owner.transform.position, place, path) && path.status == NavMeshPathStatus.PathComplete && Length(path) <= Mathf.Max(far, distance.max) * LongestWay) return true;
            }
            place = default;
            return false;
        }

        static float Length(NavMeshPath path)
        {
            float length = 0f;
            var corners = path.corners;
            for (int i = 1; i < corners.Length; i++) length += Vector3.Distance(corners[i - 1], corners[i]);
            return length;
        }

        /// <inheritdoc/>
        protected internal override void OnExit()
        {
            walks = false;
            Agent?.Mover.Stop();
            base.OnExit();
        }

        /// <inheritdoc/>
        public override string Describe() => $"search at {places} places, {distance} m around";

        /// <inheritdoc/>
        public override void Validate(List<string> problems)
        {
            base.Validate(problems);
            if (!places.IsSound || places.min < 1f) problems.Add("Search Around: Places has to be at least 1, and the first number not larger than the second.");
            if (!distance.IsSound || distance.min <= 0f) problems.Add("Search Around: Distance has to be above 0, and the first number not larger than the second.");
        }
    }

    /// <summary>Its awareness does not fall while the state runs. Never ends the state.</summary>
    [Serializable] public class StayAwareTask : StateTask
    {
        Perception perception;

        /// <inheritdoc/>
        protected override void OnBound() => perception = Owner.GetComponent<Perception>();

        /// <inheritdoc/>
        protected internal override TaskResult OnEnter()
        {
            if (perception) perception.HoldsAwareness = true;
            return TaskResult.Running;
        }

        /// <inheritdoc/>
        protected internal override void OnExit() { if (perception) perception.HoldsAwareness = false; }
        /// <inheritdoc/>
        public override string Describe() => "its awareness does not fall";
    }

    /// <summary>It found nothing and lets go of its suspicion. Done at once.</summary>
    [Serializable] public class CalmDownTask : StateTask
    {
        /// <summary>So aware at most it still is.</summary>
        [Tooltip("So aware at most it still is afterwards, from 0 to 1, of everybody it is not sure of.")]
        [Range(0f, 1f)] public float to;

        /// <inheritdoc/>
        protected internal override TaskResult OnEnter()
        {
            if (!Owner.TryGetComponent(out Perception perception)) return TaskResult.Failed;
            perception.CalmDown(to);
            return TaskResult.Succeeded;
        }

        /// <inheritdoc/>
        public override string Describe() => "calm down";
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace LazyDude.AI
{
    /// <summary>Makes the points of a query. Derive from it for your own and mark the class [Serializable].</summary>
    [Serializable] public abstract class QueryGenerator
    {
        /// <summary>The points lie around this one.</summary>
        [Tooltip("The points lie around this one.")]
        public QuerySubject around = QuerySubject.Target;
        /// <summary>A point is moved to the NavMesh when that is not farther away than this; otherwise it is dropped.</summary>
        [Tooltip("A point is moved onto the NavMesh when that is not farther away than this, and dropped otherwise. 0 leaves the points in the air.")]
        [Min(0f)] public float navMeshDistance = 1f;

        /// <summary>Adds the raw points.</summary>
        protected abstract void Place(QueryRun run, List<Vector3> points);

        internal void Make(QueryRun run, List<Vector3> points)
        {
            Place(run, points);
            if (navMeshDistance <= 0f) return;
            for (int i = points.Count - 1; i >= 0; i--)
                if (NavMesh.SamplePosition(points[i], out var hit, navMeshDistance, NavMesh.AllAreas)) points[i] = hit.position;
                else points.RemoveAt(i);
        }

        /// <summary>Which points it makes, in words.</summary>
        public virtual string Describe() => StateTreePart.Words(GetType().Name).ToLowerInvariant();
        /// <summary>Adds one sentence per setting that makes no sense.</summary>
        public virtual void Validate(List<string> problems) { }
    }

    /// <summary>Points on circles, or on a piece of them.</summary>
    [Serializable] public class RingGenerator : QueryGenerator
    {
        /// <summary>Radius of the smallest circle.</summary>
        [Min(0f)] public float innerRadius = 3f;
        /// <summary>Radius of the largest circle.</summary>
        [Min(0f)] public float outerRadius = 6f;
        /// <summary>Number of circles.</summary>
        [Range(1, 10)] public int rings = 2;
        /// <summary>Points on each circle.</summary>
        [Range(1, 64)] public int pointsPerRing = 16;
        /// <summary>360 for whole circles; less for a piece in front.</summary>
        [Tooltip("360 for whole circles. Less for a piece of them in front.")]
        [Range(0f, 360f)] public float arc = 360f;
        /// <summary>The middle of the piece points at the other one, not where it looks.</summary>
        [Tooltip("The middle of the piece points at the other one instead of where it looks.")]
        public bool towardsOther = true;

        /// <inheritdoc/>
        protected override void Place(QueryRun run, List<Vector3> points)
        {
            var other = around == QuerySubject.Self ? QuerySubject.Target : QuerySubject.Self;
            Vector3 center = run.PositionOf(around), forward = towardsOther ? LazyMath.Flat(run.PositionOf(other) - center) : run.ForwardOf(around);
            if (forward.sqrMagnitude < 1e-6f) forward = run.ForwardOf(around);
            float yaw = LazyMath.Yaw(forward);
            bool closed = arc >= 360f;
            for (int ring = 0; ring < rings; ring++)
            {
                float radius = rings == 1 ? outerRadius : Mathf.Lerp(innerRadius, outerRadius, ring / (rings - 1f));
                for (int i = 0; i < pointsPerRing; i++)
                {
                    float share = closed ? (float)i / pointsPerRing : pointsPerRing == 1 ? 0.5f : i / (pointsPerRing - 1f);
                    points.Add(center + LazyMath.YawToDirection(yaw + (closed ? share * 360f : Mathf.Lerp(-arc, arc, share) * 0.5f)) * radius);
                }
            }
        }

        /// <inheritdoc/>
        public override string Describe() => $"{rings * pointsPerRing} points on {(rings == 1 ? $"a circle of {outerRadius:0.#} m" : $"{rings} circles of {innerRadius:0.#} to {outerRadius:0.#} m")} around the {(around == QuerySubject.Self ? "one who asks" : "target")}";

        /// <inheritdoc/>
        public override void Validate(List<string> problems) { if (rings > 1 && innerRadius >= outerRadius) problems.Add("Points: Inner Radius must be smaller than Outer Radius."); }
    }

    /// <summary>Points in a square grid.</summary>
    [Serializable] public class GridGenerator : QueryGenerator
    {
        /// <summary>Half of the length of a side.</summary>
        [Min(0.5f)] public float halfSize = 8f;
        /// <summary>Distance between two points.</summary>
        [Min(0.25f)] public float spacing = 1.5f;

        /// <inheritdoc/>
        protected override void Place(QueryRun run, List<Vector3> points)
        {
            int steps = Steps;
            Vector3 center = run.PositionOf(around);
            for (int x = -steps; x <= steps; x++) for (int z = -steps; z <= steps; z++) points.Add(center + new Vector3(x, 0f, z) * spacing);
        }

        /// <inheritdoc/>
        public override string Describe() => $"{(Steps * 2 + 1) * (Steps * 2 + 1)} points in a grid of {halfSize * 2f:0.#} m around the {(around == QuerySubject.Self ? "one who asks" : "target")}";

        int Steps => Mathf.FloorToInt(halfSize / Mathf.Max(spacing, 0.25f));

        /// <inheritdoc/>
        public override void Validate(List<string> problems)
        {
            int count = (Steps * 2 + 1) * (Steps * 2 + 1);
            if (count > 1000) problems.Add($"Points: {count} points are a lot of work. Make Spacing larger or Half Size smaller.");
        }
    }
}

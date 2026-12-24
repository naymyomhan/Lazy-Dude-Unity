using System;
using System.Collections.Generic;
using LazyDude.Tags;
using UnityEngine;
using UnityEngine.AI;

namespace LazyDude.AI
{
    /// <summary>
    /// Rules points out or gives them a score. Derive from it for your own and mark the class [Serializable].
    /// </summary>
    [Serializable] public abstract class QueryTest
    {
        /// <summary>How much its score counts beside the other tests; 0 only rules points out.</summary>
        [Tooltip("How much its score counts beside the other tests. 0 only rules points out.")]
        [Min(0f)] public float weight = 1f;

        /// <summary>It costs a lot, such as a search for a path, and is asked last.</summary>
        public virtual bool IsExpensive => false;
        /// <summary>Judges a point.</summary>
        /// <param name="score">0 to 1, higher is better.</param>
        /// <returns>False to rule it out.</returns>
        public abstract bool Judge(QueryRun run, Vector3 point, out float score);
        /// <summary>Adds one sentence per setting that makes no sense.</summary>
        public virtual void Validate(List<string> problems) { }

        /// <summary>1 at the best value and 0 at the end of the range that is farther from it.</summary>
        protected static float Closeness(float value, float best, float min, float max)
        {
            float room = Mathf.Max(best - min, max - best);
            return room <= 0f ? 1f : 1f - Mathf.Clamp01(Mathf.Abs(value - best) / room);
        }
    }

    /// <summary>How far the point is from somebody.</summary>
    [Serializable] public class DistanceTest : QueryTest
    {
        /// <summary>From whom.</summary>
        public QuerySubject from = QuerySubject.Self;
        /// <summary>Nearer points are ruled out.</summary>
        [Min(0f)] public float min;
        /// <summary>Farther points are ruled out.</summary>
        [Min(0f)] public float max = 20f;
        /// <summary>The distance with the best score.</summary>
        [Min(0f)] public float best;

        /// <inheritdoc/>
        public override bool Judge(QueryRun run, Vector3 point, out float score)
        {
            float distance = Vector3.Distance(run.PositionOf(from), point);
            score = Closeness(distance, best, min, max);
            return distance >= min && distance <= max;
        }

        /// <inheritdoc/>
        public override void Validate(List<string> problems)
        {
            if (min >= max) problems.Add("Distance test: Min must be smaller than Max.");
            else if (best < min || best > max) problems.Add("Distance test: Best must lie between Min and Max.");
        }
    }

    /// <summary>On which side of somebody the point is: 0 degrees is in front, 180 behind the back.</summary>
    [Serializable] public class SideTest : QueryTest
    {
        /// <summary>Of whom.</summary>
        public QuerySubject of = QuerySubject.Target;
        /// <summary>Points at a smaller angle are ruled out.</summary>
        [Range(0f, 180f)] public float min;
        /// <summary>Points at a larger angle are ruled out.</summary>
        [Range(0f, 180f)] public float max = 180f;
        /// <summary>The angle with the best score.</summary>
        [Range(0f, 180f)] public float best = 180f;

        /// <inheritdoc/>
        public override bool Judge(QueryRun run, Vector3 point, out float score)
        {
            float angle = Vector3.Angle(LazyMath.Flat(run.ForwardOf(of)), LazyMath.Flat(point - run.PositionOf(of)));
            score = Closeness(angle, best, min, max);
            return angle >= min && angle <= max;
        }

        /// <inheritdoc/>
        public override void Validate(List<string> problems)
        {
            if (min >= max) problems.Add("Side test: Min must be smaller than Max.");
            else if (best < min || best > max) problems.Add("Side test: Best must lie between Min and Max.");
        }
    }

    /// <summary>Whether the point and somebody see each other.</summary>
    [Serializable] public class SightTest : QueryTest
    {
        /// <summary>Whom.</summary>
        public QuerySubject to = QuerySubject.Target;
        /// <summary>Wants cover instead: a wall has to be between.</summary>
        [Tooltip("Wants cover: a wall has to be between.")]
        public bool hidden;
        /// <summary>Height of the eyes above the ground, at both ends.</summary>
        [Min(0f)] public float eyeHeight = 1.5f;
        /// <summary>Layers that block the view.</summary>
        public LayerMask walls = 1;

        /// <inheritdoc/>
        public override bool IsExpensive => true;

        /// <inheritdoc/>
        public override bool Judge(QueryRun run, Vector3 point, out float score)
        {
            score = 1f;
            return Physics.Linecast(point + Vector3.up * eyeHeight, run.PositionOf(to) + Vector3.up * eyeHeight, walls, QueryTriggerInteraction.Ignore) == hidden;
        }

        /// <inheritdoc/>
        public override void Validate(List<string> problems) { if (walls == 0) problems.Add("Sight test: no layer blocks the view."); }
    }

    /// <summary>Whether there is a way to the point, and how long it is.</summary>
    [Serializable] public class PathTest : QueryTest
    {
        /// <summary>For whom.</summary>
        public QuerySubject from = QuerySubject.Self;
        /// <summary>Longer ways are ruled out; a short one has a better score.</summary>
        [Min(0f)] public float maxLength = 30f;

        [NonSerialized] NavMeshPath path;
        [NonSerialized] Vector3[] corners;

        /// <inheritdoc/>
        public override bool IsExpensive => true;

        /// <inheritdoc/>
        public override bool Judge(QueryRun run, Vector3 point, out float score)
        {
            score = 0f;
            path ??= new NavMeshPath();
            if (!PathFollower.CalculatePath(run.PositionOf(from), point, path) || path.status != NavMeshPathStatus.PathComplete) return false;
            corners ??= new Vector3[64];
            int count = path.GetCornersNonAlloc(corners);
            float length = 0f;
            for (int i = 1; i < count; i++) length += Vector3.Distance(corners[i - 1], corners[i]);
            score = maxLength > 0f ? 1f - length / maxLength : 1f;
            return length <= maxLength;
        }
    }

    /// <summary>Keeps away from others, so that not everybody stands in the same place.</summary>
    [Serializable] public class SpacingTest : QueryTest
    {
        /// <summary>From whom, by tags; empty for everybody with a <see cref="PerceptionTarget"/>.</summary>
        [Tooltip("From whom, by their gameplay tags. Empty: everybody with a Perception Target.")]
        public GameplayTagQuery others = new GameplayTagQuery();
        /// <summary>Points nearer to one of them are ruled out.</summary>
        [Min(0f)] public float min = 1.5f;
        /// <summary>From this distance on the score is full.</summary>
        [Min(0f)] public float enough = 4f;

        /// <inheritdoc/>
        public override bool Judge(QueryRun run, Vector3 point, out float score)
        {
            float nearest = float.PositiveInfinity;
            foreach (var other in PerceptionTarget.All)
                if (other != run.Asker && (others.IsEmpty || other.Tags != null && others.Matches(other.Tags)))
                    nearest = Mathf.Min(nearest, Vector3.Distance(other.transform.position, point));
            score = enough > min ? Mathf.InverseLerp(min, enough, nearest) : 1f;
            return nearest >= min;
        }

        /// <inheritdoc/>
        public override void Validate(List<string> problems) { if (enough < min) problems.Add("Spacing test: Enough must not be smaller than Min."); }
    }

    /// <summary>Whether there is room to stand at the point.</summary>
    [Serializable] public class RoomTest : QueryTest
    {
        /// <summary>Half of the width that is needed.</summary>
        [Min(0.05f)] public float radius = 0.4f;
        /// <summary>The height that is needed.</summary>
        [Min(0.1f)] public float height = 1.8f;
        /// <summary>Layers that take the room away.</summary>
        public LayerMask obstacles = 1;

        /// <inheritdoc/>
        public override bool IsExpensive => true;

        /// <inheritdoc/>
        public override bool Judge(QueryRun run, Vector3 point, out float score)
        {
            const float step = 0.3f;   // a curb or a stair is no obstacle
            score = 1f;
            Vector3 low = point + Vector3.up * (step + radius), high = point + Vector3.up * Mathf.Max(height - radius, step + radius);
            return !Physics.CheckCapsule(low, high, radius, obstacles, QueryTriggerInteraction.Ignore);
        }
    }
}

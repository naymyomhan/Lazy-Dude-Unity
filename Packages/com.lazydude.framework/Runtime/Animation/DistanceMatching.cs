using UnityEngine;

namespace LazyDude.Animation
{
    /// <summary>
    /// Plays stop and turn clips by distance instead of by time, using the curves of the <see cref="AnimationDatabase"/>,
    /// so the planted foot never slides. The distances of a clip grow with the scale of the object this is on.
    /// </summary>
    public class DistanceMatching : MonoBehaviour
    {
        /// <summary>Least braking a stop may be given to line up the foot phase.</summary>
        [Tooltip("Braking (m/s2) a stop may be given to line up the foot phase.")]
        public float stopBrakingMin = 2.5f;
        /// <summary>Most braking a stop may be given.</summary>
        public float stopBrakingMax = 20f;

        /// <summary>A stop that fits the feet.</summary>
        public struct StopPlan
        {
            /// <summary>The clip to play.</summary>
            public ClipInfo clip;
            /// <summary>Metres until standing still.</summary>
            public float distance;
            /// <summary>Braking that stops the character after this distance.</summary>
            public float deceleration;
        }

        /// <summary>Distance covered before standing still: v2 / 2a.</summary>
        public static float StopDistance(float speed, float deceleration) => speed * speed / (2f * Mathf.Max(deceleration, 0.01f));

        /// <summary>
        /// Chooses the stop clip with the same foot phase as the cycle whose remaining distance is closest to the
        /// natural stop, and the braking that makes the character stop exactly there.
        /// </summary>
        public bool TryPlanStop(FootPhase phase, float speed, float naturalDeceleration, ClipInfo left, ClipInfo right, out StopPlan plan)
        {
            plan = default;
            float natural = StopDistance(speed, naturalDeceleration);
            foreach (var clip in new[] { left, right })
            {
                float distance = PhaseMatchedDistance(clip, phase, natural, transform.lossyScale.y);
                if (distance <= 0f) continue;
                float deceleration = speed * speed / (2f * distance);
                if (deceleration < stopBrakingMin || deceleration > stopBrakingMax) continue;
                if (plan.clip != null && Mathf.Abs(distance - natural) >= Mathf.Abs(plan.distance - natural)) continue;
                plan = new StopPlan { clip = clip, distance = distance, deceleration = deceleration };
            }
            return plan.clip != null;
        }

        static float PhaseMatchedDistance(ClipInfo clip, FootPhase phase, float wanted, float size)
        {
            float best = -1f;
            var markers = clip.markers;
            for (int i = 0; i + 1 < markers.Length; i++)
            {
                if (markers[i].foot != phase.previous || markers[i + 1].foot != phase.next) continue;
                float time = Mathf.Lerp(markers[i].time, markers[i + 1].time, phase.between);
                float remaining = clip.remainingDistance.Evaluate(time) * size;
                if (remaining <= 0.01f) continue;
                if (best < 0f || Mathf.Abs(remaining - wanted) < Mathf.Abs(best - wanted)) best = remaining;
            }
            return best;
        }

        /// <summary>Clip time where <paramref name="remaining"/> metres are left. Never moves backwards.</summary>
        /// <param name="clip">A stop clip.</param>
        /// <param name="currentTime">Where the clip is now.</param>
        /// <param name="remaining">Metres until standing still.</param>
        /// <param name="size">Metres the character goes for one metre of the clip.</param>
        public static float MatchDistance(ClipInfo clip, float currentTime, float remaining, float size = 1f)
        {
            remaining /= size;
            float low = currentTime, high = clip.length;
            var curve = clip.remainingDistance;
            if (curve.length == 0 || curve.Evaluate(low) <= remaining) return currentTime;
            // The curve only falls, so a bisection finds the first time at or below the distance.
            for (int i = 0; i < 24; i++)
            {
                float middle = 0.5f * (low + high);
                if (curve.Evaluate(middle) > remaining) low = middle; else high = middle;
            }
            return high;
        }

        /// <summary>Degrees a turn clip turns between two times.</summary>
        public static float TurnDelta(ClipInfo clip, float from, float to)
            => clip.remainingTurnYaw.Evaluate(from) - clip.remainingTurnYaw.Evaluate(to);
    }
}

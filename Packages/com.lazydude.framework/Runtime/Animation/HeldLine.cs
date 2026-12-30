using UnityEngine;

namespace LazyDude.Animation
{
    /// <summary>
    /// Something in a hand that touches others along a line, such as a blade or the shaft of a spear. Put it on a component of
    /// what is held; a <see cref="PairedContact"/> then brings this line to the body of somebody else.
    /// </summary>
    public interface IHeldLine
    {
        /// <summary>The line now, in world space.</summary>
        /// <param name="from">The end near the hand.</param>
        /// <param name="to">The far end.</param>
        void GetLine(out Vector3 from, out Vector3 to);
    }

    /// <summary>A line that is held in a hand: a place on it next to the palm, and its direction. Without a direction it is the palm alone.</summary>
    internal struct HeldLine
    {
        public Vector3 at, way;

        /// <summary>What a hand holds, seen from the wrist, in the directions of a <see cref="LimbTarget"/> and in metres of the world.</summary>
        /// <param name="hand">The bone.</param>
        /// <param name="palm">The palm in world space, with the directions of a LimbTarget.</param>
        public static HeldLine In(Transform hand, Pose palm)
        {
            var line = new HeldLine { at = palm.position };
            if (hand.GetComponentInChildren<IHeldLine>() is { } held)
            {
                held.GetLine(out var from, out var to);
                line.way = (to - from).normalized;
                line.at = from + line.way * Vector3.Dot(palm.position - from, line.way);
            }
            var back = Quaternion.Inverse(palm.rotation);
            return new HeldLine { at = back * (line.at - hand.position), way = back * line.way };
        }

        /// <summary>The line in the world, for a wrist that is there.</summary>
        public HeldLine On(Pose wrist) => new HeldLine { at = wrist.position + wrist.rotation * at, way = wrist.rotation * way };

        /// <summary>From the line to a place that may slide so far to both sides.</summary>
        /// <param name="nearest">Metres from the hand at which the part of the line begins that may touch.</param>
        public Vector3 Miss(Vector3 place, Vector3 slide, float nearest) => Miss(place, slide, nearest, out _);

        Vector3 Miss(Vector3 place, Vector3 slide, float nearest, out Vector3 best)
        {
            Vector3 start = at + way * nearest, there = place - start;
            // Where along its way the place is next to the line, next to where the line begins, and where one turns into the other.
            Vector3 miss = Across(there), side = Across(slide);
            float level = Vector3.Dot(slide, way);
            var self = this;
            var chosen = (miss: Beside(0f), share: 0f);
            Try(side.sqrMagnitude < 1e-8f ? 0f : -Vector3.Dot(miss, side) / side.sqrMagnitude);
            Try(slide.sqrMagnitude < 1e-8f ? 0f : -Vector3.Dot(there, slide) / slide.sqrMagnitude);
            Try(Mathf.Abs(level) < 1e-6f ? 0f : -Vector3.Dot(there, way) / level);
            best = place + slide * chosen.share;
            return chosen.miss;

            Vector3 Beside(float share)
            {
                Vector3 to = there + slide * share;
                return to - self.way * Mathf.Max(0f, Vector3.Dot(to, self.way));
            }

            void Try(float share)
            {
                share = Mathf.Clamp(share, -1f, 1f);
                var found = Beside(share);
                if (found.sqrMagnitude < chosen.miss.sqrMagnitude - 1e-10f) chosen = (found, share);
            }
        }

        Vector3 Across(Vector3 v) => v - way * Vector3.Dot(v, way);

        /// <summary>
        /// How the hand moves and turns so that the line goes through a place. It does not move along the line, how deep it goes is
        /// for the clip to say, unless the place would be nearer to the hand than it may; what is too far to move is made up by turning.
        /// </summary>
        public void Reach(Vector3 place, Vector3 slide, float nearest, float maxShift, float maxTurn, out Vector3 shift, out Quaternion turn)
        {
            Vector3 miss = Miss(place, slide, nearest, out var best);
            (shift, turn) = (Vector3.ClampMagnitude(miss, maxShift), Quaternion.identity);
            if (miss.magnitude <= maxShift) return;
            Vector3 there = best - at - shift;
            // What lies beside the hand or behind it cannot be reached by turning.
            if (Vector3.Dot(there, way) > there.magnitude * 0.5f) turn = Quaternion.RotateTowards(Quaternion.identity, Quaternion.FromToRotation(way, there), maxTurn);
        }
    }
}

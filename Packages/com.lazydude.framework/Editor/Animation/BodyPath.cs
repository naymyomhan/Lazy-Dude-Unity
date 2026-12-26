using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LazyDude.Animation.EditorTools
{
    /// <summary>
    /// The way of a character whose skeleton has no bone that carries it, worked out from the body. While both feet stand
    /// the character is between them, however far the body leans; otherwise it goes with the hips. Its height is the
    /// ground under the feet: a hop that comes down on the same level stays in the pose, and on the way to another level,
    /// where nobody stands on anything, the height goes with the hips too.
    /// </summary>
    public static class BodyPath
    {
        const float StillSpeed = 0.3f;   // m/s of the slowest part of a foot
        const float StillTime = 0.08f;   // s
        const float SameLevel = 0.1f;    // m; less is a foot that rolls

        /// <summary>From one sample to another the character has this place.</summary>
        struct Stand { public int from, to; public Vector3 place; }

        /// <summary>The place at every sample.</summary>
        /// <param name="hips">The middle of the body.</param>
        /// <param name="feet">For every foot the parts that touch the ground, measured from where they are when the character stands: between the feet is then below the hips, and on the ground is 0.</param>
        /// <param name="rate">Samples per second.</param>
        public static Vector3[] Find(Vector3[] hips, Vector3[][][] feet, float rate)
        {
            bool Still(Vector3[] part, int i) => (part[i + 1] - part[i]).magnitude * rate < StillSpeed;
            float Lowest(IEnumerable<Vector3[]> parts, int i) => parts.Select(part => part[i].y).DefaultIfEmpty(0f).Min();
            var parts = feet.SelectMany(foot => foot).ToArray();
            int steps = hips.Length - 1, hold = Mathf.Max(1, Mathf.CeilToInt(StillTime * rate));

            var places = Follow(hips, Periods(steps, hold, i => feet.All(foot => foot.Any(part => Still(part, i)))), LazyMath.Flat,
                (from, to) => new Vector3(Middle(from, to, i => parts.Average(part => part[i].x)), 0f, Middle(from, to, i => parts.Average(part => part[i].z))), i => LazyMath.Flat(hips[i]), false);
            var levels = Follow(hips, Periods(steps, hold, i => parts.Any(part => Still(part, i))), v => new Vector3(0f, v.y, 0f),
                (from, to) => new Vector3(0f, Middle(from, to, i => Lowest(parts.Where(part => Still(part, i)), i)), 0f), i => new Vector3(0f, Lowest(parts, i), 0f), true);
            return places.Zip(levels, (place, level) => place + level).ToArray();
        }

        /// <summary>Stays where it stands and goes with the hips in between.</summary>
        /// <param name="only">The part of a place that is meant.</param>
        /// <param name="placeOf">Where it stands in a period.</param>
        /// <param name="moving">Where it is when the clip begins or ends on the way.</param>
        /// <param name="level">Between two places of the same height it stays there.</param>
        static Vector3[] Follow(Vector3[] hips, List<(int from, int to)> periods, Func<Vector3, Vector3> only, Func<int, int, Vector3> placeOf, Func<int, Vector3> moving, bool level)
        {
            int last = hips.Length - 1;
            var stands = periods.Select(p => new Stand { from = p.from, to = p.to, place = placeOf(p.from, p.to) }).ToList();
            if (stands.Count == 0 || stands[0].from > 0) stands.Insert(0, new Stand { place = moving(0) });
            if (stands[^1].to < last) stands.Add(new Stand { from = last, to = last, place = moving(last) });

            var path = new Vector3[hips.Length];
            Vector3 before = Vector3.zero;
            for (int s = 0; s < stands.Count; s++)
            {
                var stand = stands[s];
                if (level && Mathf.Abs(stand.place.y - before.y) < SameLevel) stand.place = before;
                stands[s] = stand;
                for (int i = stand.from; i <= stand.to; i++) path[i] = stand.place;
                if (s > 0)
                {
                    var left = stands[s - 1];
                    Vector3 lead = only(hips[left.to]) - left.place, nextLead = only(hips[stand.from]) - stand.place;
                    for (int i = left.to + 1; i < stand.from; i++)
                        path[i] = level && left.place == stand.place ? stand.place : only(hips[i]) - Vector3.Lerp(lead, nextLead, Mathf.InverseLerp(left.to, stand.from, i));
                }
                before = stand.place;
            }
            return path;
        }

        /// <summary>From and to of every time in which something holds for long enough.</summary>
        static List<(int from, int to)> Periods(int steps, int hold, Func<int, bool> holds)
        {
            var periods = new List<(int, int)>();
            for (int i = 0; i < steps; i++)
            {
                int from = i;
                while (i < steps && holds(i)) i++;
                if (i - from >= hold) periods.Add((from, i));
            }
            return periods;
        }

        static float Middle(int from, int to, Func<int, float> value)
        {
            var values = Enumerable.Range(from, to - from).Select(value).OrderBy(v => v).ToArray();
            return values[values.Length / 2];
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LazyDude.Animation.EditorTools
{
    /// <summary>
    /// Looks through the clips of a <see cref="PairedAnimation"/> for a <see cref="PairedContact"/>: after a fast move of the
    /// hand, how long does it stay with a part of the other body? The person then says which part is meant, because a clip that fits
    /// the neck may fit the chest as well from one step nearer.
    /// </summary>
    static class ContactFinder
    {
        const float Step = 1f / 30f;
        // Metres per second between line and bone that still count as held there, and the shortest time for it. Along the line it may
        // move faster: that is how a blade goes in and out.
        const float Still = 0.35f, Along = 1f, Shortest = 0.2f;
        // A fast move has at least this share of the highest speed.
        const float Fast = 0.4f;
        // What a degree that the line turns counts, in metres: as if seen half a metre along it.
        const float PerDegree = 0.5f * Mathf.Deg2Rad;
        // Two bodies cannot be nearer to each other than this, from hips to hips.
        const float Apart = 0.35f;

        static readonly HumanBodyBones[] Bones = { HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.Neck, HumanBodyBones.Head };

        /// <summary>One way that it could be meant.</summary>
        public struct Found
        {
            public HumanBodyBones bone;
            /// <summary>Seconds of the scene.</summary>
            public float from, to;
            public float fromHand, missed, apart, moves;
        }

        /// <summary>All ways that the clips allow, the one that fits best first.</summary>
        public static List<Found> Find(PairedAnimation scene, PairedContact contact, Limb limb)
        {
            var all = new List<Found>();
            using var actors = new ContactRecorder.Actors(scene, true);
            if (actors[contact.role] is not { } who || actors[contact.other] is not { } other || contact.role == contact.other) return all;
            Pose own = scene.roles[contact.role].Place, its = scene.roles[contact.other].Place;
            int count = Mathf.FloorToInt(Mathf.Min(Length(scene.roles[contact.role]), Length(scene.roles[contact.other])) / Step);
            who.Show(0f, own);
            var held = who.Held(limb);
            var wrists = new Pose[count];
            var hips = new Vector3[count];
            var bones = Bones.ToDictionary(b => b, _ => new Pose?[count]);
            for (int i = 0; i < count; i++)
            {
                who.Show(i * Step, own);
                other.Show(i * Step, its);
                wrists[i] = who.Wrist(limb);
                hips[i] = LazyMath.Flat(who.Place(HumanBodyBones.Hips).Value.position - other.Place(HumanBodyBones.Hips).Value.position);
                foreach (var bone in Bones) bones[bone][i] = other.Place(bone);
            }
            foreach (var bone in Bones)
            {
                if (bones[bone].Any(b => b == null)) continue;
                Found? best = null;
                foreach (var (from, to) in Held(held, wrists, bones[bone]))
                    if (Try(bone, from, to) is { } found && (best == null || Rank(found) < Rank(best.Value))) best = found;
                if (best != null) all.Add(best.Value);
            }
            return all.OrderBy(Rank).ToList();

            Found? Try(HumanBodyBones bone, int from, int to)
            {
                var moments = Enumerable.Range(from, to - from + 1).ToArray();
                var trial = new PairedContact { bone = bone, maxShift = contact.maxShift, maxTurn = contact.maxTurn, slack = contact.slack };
                (trial.hands, trial.bones) = (moments.Select(i => wrists[i]).ToArray(), moments.Select(i => bones[bone][i].Value).ToArray());
                trial.fromHand = Mathf.Max(0.1f, moments.Average(i => { var line = held.On(wrists[i]); return Vector3.Dot(bones[bone][i].Value.position - line.at, line.way); }));
                Vector3 way = Vector3.zero;
                for (int round = 0; round < PlaceFit.Rounds; round++)
                {
                    var fit = new PlaceFit();
                    fit.Add(trial, Pose.identity, 1f, held, Pose.identity, 1f, way, 1f);
                    way = Vector3.Lerp(way, fit.Way, round == 0 ? 1f : 0.5f);
                }
                if (moments.Min(i => (hips[i] + way).magnitude) < Apart) return null;
                return new Found
                {
                    bone = bone, from = from * Step, to = to * Step, fromHand = trial.fromHand, moves = way.magnitude, apart = LazyMath.Flat(own.position + way - its.position).magnitude,
                    missed = trial.Missed(new Pose(way, Quaternion.identity), 1f, held, Pose.identity, 1f, out _, out _),
                };
            }
        }

        // The less the hand has to leave the clip and the characters their places, the likelier it was meant so.
        static float Rank(Found found) => found.missed + found.moves * 0.3f;

        // Every stretch after the first fast move in which the line stays with the bone.
        internal static IEnumerable<(int from, int to)> Held(HeldLine held, Pose[] wrists, Pose?[] bones)
        {
            float[] speeds = new float[wrists.Length], beside = new float[wrists.Length];
            for (int i = 1; i < wrists.Length; i++)
            {
                HeldLine before = Seen(i - 1), now = Seen(i);
                Vector3 moved = now.at - before.at;
                float turned = Vector3.Angle(before.way, now.way) * PerDegree, along = Mathf.Abs(Vector3.Dot(moved, now.way));
                speeds[i] = (moved.magnitude + turned) / Step;
                beside[i] = (Vector3.Cross(moved, now.way).magnitude + turned) / Step + Mathf.Max(0f, along / Step - Along);
            }
            for (int from = System.Array.FindIndex(speeds, s => s >= speeds.Max() * Fast) + 1; from < speeds.Length; from++)
            {
                if (beside[from] > Still) continue;
                int to = from;
                while (to + 1 < speeds.Length && beside[to + 1] <= Still) to++;
                if ((to - from) * Step >= Shortest) yield return (from, to);
                from = to;
            }

            HeldLine Seen(int i)
            {
                var line = held.On(wrists[i]);
                var back = Quaternion.Inverse(bones[i].Value.rotation);
                return new HeldLine { at = back * (line.at - bones[i].Value.position), way = back * line.way };
            }
        }

        static float Length(PairedRole role) => PairedActor.Sections(role).Sum(s => s.Length / s.rate);
    }
}

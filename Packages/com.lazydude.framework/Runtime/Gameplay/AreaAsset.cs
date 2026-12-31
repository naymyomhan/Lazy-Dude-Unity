using System.Collections.Generic;
using UnityEngine;

namespace LazyDude.Gameplay
{
    /// <summary>Where the ground is that an area strikes.</summary>
    public enum AreaPlace
    {
        /// <summary>At the feet of the one who strikes.</summary>
        Owner,
        /// <summary>Under his weapon, where it is when the area appears.</summary>
        Weapon,
        /// <summary>At the feet of the target. It moves along until it commits.</summary>
        Target,
    }

    /// <summary>What an area looks like from above.</summary>
    public enum AreaShape
    {
        /// <summary>A circle, a ring or a part of one.</summary>
        Round,
        /// <summary>A strip that leads away.</summary>
        Strip,
    }

    /// <summary>
    /// A piece of ground that is struck: where it is, how big it is and when it strikes. What it does to whoever is in it is up to
    /// the <see cref="IAreaHandler"/>, how it looks is in its <see cref="AreaLook"/>. An Area window of a montage starts it; see <see cref="AreaWave"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "LazyDude/Area", fileName = "AR_New")]
    public class AreaAsset : ScriptableObject, IValidated
    {
        /// <summary>How it looks. It gets its size from here, so what is seen is what strikes.</summary>
        [Tooltip("How it looks. It gets its size and its times from here, so what is seen is what strikes. Empty: it is not seen.")]
        public AreaLook look;

        /// <summary>Where it is.</summary>
        [Header("Place"), Tooltip("Where it is. Target: it moves along with the target until it commits.")]
        public AreaPlace place = AreaPlace.Owner;
        /// <summary>It is turned to the target instead of the way that the owner looks.</summary>
        [Tooltip("It is turned to the target. Off: it is turned as the owner is.")]
        public bool turnsToTarget;
        /// <summary>Metres ahead of that place.</summary>
        [Tooltip("Metres ahead of that place; below 0 behind.")]
        public float ahead;
        /// <summary>Seconds before it strikes when it stops moving along with the target.</summary>
        [Min(0f), Tooltip("Seconds before it strikes when it stops moving along with the target: whoever leaves then is safe. 0: it moves along until it strikes.")]
        public float commitsBefore = 0.25f;

        /// <summary>What it looks like from above.</summary>
        [Header("Shape"), Tooltip("Round: a circle, a ring or a part of one. Strip: it leads away from its place.")]
        public AreaShape shape = AreaShape.Round;
        /// <summary>Degrees of a round one: 360 is all around, 180 the half ahead.</summary>
        [Range(1f, 360f), Tooltip("360: all around. 180: the half ahead.")]
        public float angle = 360f;
        /// <summary>Metres around the middle that are safe.</summary>
        [Min(0f), Tooltip("Metres around the middle that are safe: a ring. 0: none.")]
        public float inner;
        /// <summary>Metres from the middle to its edge.</summary>
        [Min(0.1f), Tooltip("Metres from the middle to its edge.")]
        public float outer = 5f;
        /// <summary>Metres that a strip is long.</summary>
        [Min(0.1f), Tooltip("Metres that the strip is long.")]
        public float length = 10f;
        /// <summary>Metres that a strip is wide.</summary>
        [Min(0.1f), Tooltip("Metres that the strip is wide.")]
        public float width = 1.2f;
        /// <summary>Metres above the ground where it begins.</summary>
        [Tooltip("Metres above the ground where it begins: what is lower is not struck.")]
        public float low;
        /// <summary>Metres above the ground where it ends.</summary>
        [Tooltip("Metres above the ground where it ends: whoever jumps higher is not struck.")]
        public float high = 2f;
        /// <summary>Its heights count from the ground everywhere, not from the ground at its place.</summary>
        [Tooltip("On: it goes up and down with the ground, as a quake does. Off: it stays as high as it starts, as a blade of air does.")]
        public bool followsGround = true;

        /// <summary>Seconds from when it is there, with its mark, until it strikes.</summary>
        [Header("Time"), Min(0f), Tooltip("Seconds from when it is there, with its mark, until it strikes.")]
        public float warns = 0.8f;
        /// <summary>Metres per second that it grows from its middle when it strikes. 0: all of it at once.</summary>
        [Min(0f), Tooltip("Metres per second that it grows from its middle when it strikes: a wave. 0: all of it strikes at once.")]
        public float grows;
        /// <summary>Metres that the wave is thick. Only the wave strikes, not what it has passed.</summary>
        [Min(0.05f), Tooltip("Metres that the wave is thick. Only the wave strikes, not the ground that it has passed.")]
        public float thick = 0.5f;
        /// <summary>Seconds that all of it stays dangerous. 0: it strikes only once.</summary>
        [Min(0f), Tooltip("Seconds that all of it stays dangerous, as burning ground does. 0: it strikes only once.")]
        public float lasts;
        /// <summary>Seconds until one that lasts can strike the same body again.</summary>
        [Min(0.05f), Tooltip("Seconds until one that lasts can strike the same body again.")]
        public float strikesEvery = 0.5f;

        /// <summary>How many times.</summary>
        [Header("Again"), Range(1, 16), Tooltip("How many times.")]
        public int times = 1;
        /// <summary>Seconds from one time to the next.</summary>
        [Min(0f), Tooltip("Seconds from one time to the next.")]
        public float comesEvery = 1f;
        /// <summary>Metres that every time is bigger than the one before.</summary>
        [Tooltip("Metres that every time reaches farther than the one before.")]
        public float larger;

        /// <summary>Layers of what it can touch, such as the bodies of the characters.</summary>
        [Header("Touch"), Tooltip("Layers of what it can touch, such as the bodies of the characters.")]
        public LayerMask touches;
        /// <summary>Layers of the ground and the walls.</summary>
        [Tooltip("Layers of the ground that it lies on, and of the walls that shelter from it.")]
        public LayerMask world = 1;
        /// <summary>Walls do not shelter from it.</summary>
        [Tooltip("Walls do not shelter from it.")]
        public bool throughWalls;

        /// <summary>Where it begins, in metres from its place.</summary>
        public float Near => shape == AreaShape.Round ? Mathf.Min(inner, outer) : 0f;
        /// <summary>Where it ends, in metres from its place.</summary>
        /// <param name="time">Which time it comes, from 0.</param>
        public float Far(int time = 0) => Mathf.Max(Near + 0.05f, (shape == AreaShape.Round ? outer : length) + larger * time);
        /// <summary>Seconds that it needs to grow.</summary>
        public float GrowsFor(int time = 0) => grows > 0f ? (Far(time) - Near) / grows : 0f;
        /// <summary>Seconds after its start when it begins to strike.</summary>
        public float StrikesAt(int time = 0) => comesEvery * time + warns;
        /// <summary>Seconds after its start when it reaches somebody who is so far away from the owner.</summary>
        public float Reaches(float distance)
            => warns + (grows > 0f && place != AreaPlace.Target ? Mathf.Clamp(distance - ahead - Near, 0f, Far() - Near) / grows : 0f);

        /// <summary>The place of a part of it that is nearest to a point, seen from above: metres to the right and ahead of its place.</summary>
        /// <param name="from">Only what is at least so far away from its place,</param>
        /// <param name="to">and at most so far.</param>
        public Vector2 Nearest(Vector2 point, float from, float to)
        {
            if (shape == AreaShape.Strip) return new Vector2(Mathf.Clamp(point.x, -width * 0.5f, width * 0.5f), Mathf.Clamp(point.y, from, to));
            float away = point.magnitude, half = angle * 0.5f * Mathf.Deg2Rad, at = away > 1e-4f ? Mathf.Atan2(point.x, point.y) : 0f;
            if (Mathf.Abs(at) <= half) return new Vector2(Mathf.Sin(at), Mathf.Cos(at)) * Mathf.Clamp(away, from, to);
            // Beside it: the nearest place is on the edge of that side.
            float side = Mathf.Sign(at) * half;
            var edge = new Vector2(Mathf.Sin(side), Mathf.Cos(side));
            return edge * Mathf.Clamp(Vector2.Dot(point, edge), from, to);
        }

        /// <summary>A place in it; every place is as likely as any other.</summary>
        /// <param name="along">0 to 1, from its beginning to its end.</param>
        /// <param name="across">0 to 1, from its left side to its right one.</param>
        public Vector2 Inside(float along, float across, float from, float to)
        {
            if (shape == AreaShape.Strip) return new Vector2((across - 0.5f) * width, Mathf.Lerp(from, to, along));
            float away = Mathf.Sqrt(Mathf.Lerp(from * from, to * to, along)), at = (across - 0.5f) * angle * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(at), Mathf.Cos(at)) * away;
        }

        /// <summary>Square metres between two distances from its place.</summary>
        public float Size(float from, float to) => shape == AreaShape.Strip ? (to - from) * width : angle * 0.5f * Mathf.Deg2Rad * (to * to - from * from);

        void IValidated.Validate(List<string> problems)
        {
            if (touches == 0) problems.Add("Touches is empty, so it strikes nobody. Choose the layers of the bodies.");
            if ((touches & world) != 0) problems.Add("A layer is in Touches and in World. Keep it in one of them.");
            if (high <= low) problems.Add("High has to be above Low, or it strikes nothing.");
            if (shape == AreaShape.Round && inner >= outer) problems.Add("Inner has to be smaller than Outer, or nothing is left of the ring.");
            if (place == AreaPlace.Target && commitsBefore > warns) problems.Add($"Commits Before ({commitsBefore:0.##} s) is longer than Warns ({warns:0.##} s), so it never moves along. Make it shorter.");
            if (times > 1 && Far(times - 1) <= Near + 0.06f) problems.Add("Larger takes so much away that nothing is left of the last one.");
        }
    }
}

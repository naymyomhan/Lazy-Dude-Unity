using UnityEngine;

namespace LazyDude.Animation
{
    /// <summary>What strikes in a hit window: a capsule that goes where a bone goes.</summary>
    public readonly struct HitArea
    {
        /// <summary>The bone whose recorded path in the clip tells the way between two frames.</summary>
        public readonly HumanBodyBones Bone;
        /// <summary>The drawn object it hangs on: the weapon in the hand, or the bone itself.</summary>
        public readonly Transform Carrier;
        /// <summary>Centre of one end, in metres as the carrier is turned.</summary>
        public readonly Vector3 Start;
        /// <summary>Centre of the other end, in metres as the carrier is turned.</summary>
        public readonly Vector3 End;
        /// <summary>Metres.</summary>
        public readonly float Radius;

        /// <summary>A capsule between two places, as they are now.</summary>
        /// <param name="bone">The bone whose path it follows.</param>
        /// <param name="carrier">What it hangs on.</param>
        /// <param name="start">One end in the world.</param>
        /// <param name="end">The other end in the world.</param>
        /// <param name="radius">Metres, for a character of size 1.</param>
        /// <param name="size">Of the character.</param>
        public HitArea(HumanBodyBones bone, Transform carrier, Vector3 start, Vector3 end, float radius, float size)
        {
            (Bone, Carrier, Radius) = (bone, carrier, radius * size);
            var turn = Quaternion.Inverse(carrier.rotation);
            (Start, End) = (turn * (start - carrier.position), turn * (end - carrier.position));
        }
    }
}

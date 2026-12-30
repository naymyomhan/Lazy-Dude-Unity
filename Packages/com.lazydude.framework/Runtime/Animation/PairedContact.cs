using System;
using UnityEngine;

namespace LazyDude.Animation
{
    /// <summary>
    /// Where somebody in a <see cref="PairedAnimation"/> touches somebody else: a blade that goes into the belly, a hand on a
    /// shoulder. When it touches say the <see cref="LimbIKWindow"/>s with the name of the contact. The scene works out from it
    /// where both have to stand, for the clips, the sizes and the weapon that they have, and the hand makes up the rest.
    /// </summary>
    [Serializable] public class PairedContact
    {
        /// <summary>Its name, which is also the target of the Limb IK windows.</summary>
        [Tooltip("The target of the Limb IK windows that say when it touches.")]
        public string name = "Contact";
        /// <summary>Number of the role whose hand it is.</summary>
        [Tooltip("Whose hand it is.")]
        [Min(0)] public int role;
        /// <summary>Number of the role that is touched.</summary>
        [Tooltip("Who is touched.")]
        [Min(0)] public int other = 1;
        /// <summary>What is touched.</summary>
        [Tooltip("The bone that is touched.")]
        public HumanBodyBones bone = HumanBodyBones.Spine;
        /// <summary>The place seen from the bone, for a character of size 1 that stands straight: right, up, forward.</summary>
        [Tooltip("The place seen from the bone, in metres for a character of size 1 that stands straight: right, up, forward.")]
        public Vector3 offset;
        /// <summary>How far up and down along the bone it may be as well, in metres.</summary>
        [Tooltip("How far up and down along the bone it may be as well. A big or small body is then touched a little lower or higher instead of bending the arm.")]
        [Min(0f)] public float slack = 0.05f;
        /// <summary>Metres from the hand to the part of what it holds that should be there.</summary>
        [Tooltip("Metres from the hand to the part of what it holds that should be there, for example how far a blade sticks out of the body. How deep it goes in a moment comes from the clip, but the hand never comes nearer than half of this.")]
        [Min(0f)] public float fromHand = 0.15f;
        /// <summary>Metres that both stand farther apart than the clips would have it; the hand reaches out for them.</summary>
        [Tooltip("Metres that both stand farther apart than the clips would have it, for example when big bodies would go through each other. The hand reaches out that much farther.")]
        [Min(0f)] public float keepBack;
        /// <summary>Farthest that the hand leaves its clip, in metres.</summary>
        [Tooltip("Farthest that the hand leaves its clip, in metres.")]
        [Min(0f)] public float maxShift = 0.15f;
        /// <summary>Degrees that the hand turns away from its clip at most.</summary>
        [Tooltip("Degrees that the hand turns away from its clip at most, when moving it is not enough.")]
        [Range(0f, 90f)] public float maxTurn = 25f;

        // What the clips do while it touches, read by the editor: the wrist and the bone at the same moments, for size 1, seen from
        // where their characters start. Turns are those of a LimbTarget and of a body that stands straight.
        [SerializeField, HideInInspector] internal Limb limb = Limb.RightHand;
        [SerializeField, HideInInspector] internal Pose[] hands = Array.Empty<Pose>(), bones = Array.Empty<Pose>();

        /// <summary>Metres from the hand at which what it holds may begin to touch.</summary>
        internal float Nearest => fromHand * 0.5f;

        /// <summary>The editor has read its clips.</summary>
        public bool IsRecorded => hands.Length > 0 && hands.Length == bones.Length;

        internal HeldLine LineAt(int moment, Pose place, float size, in HeldLine held) => held.On(In(hands[moment], place, size));

        internal void PlaceAt(int moment, Pose place, float size, out Vector3 point, out Vector3 slide)
        {
            var now = In(bones[moment], place, size);
            (point, slide) = (now.position + now.rotation * offset * size, now.rotation * Vector3.up * (slack * size));
        }

        static Pose In(Pose pose, Pose place, float size) => new Pose(place.position + place.rotation * pose.position * size, place.rotation * pose.rotation);

        /// <summary>Farthest that the line passes the place when the hand has done what it may, in metres; and how far the hand goes for it.</summary>
        internal float Missed(Pose place, float size, in HeldLine held, Pose otherPlace, float otherSize, out float shifted, out float turned)
        {
            float worst = shifted = turned = 0f;
            for (int i = 0; i < hands.Length; i++)
            {
                var line = LineAt(i, place, size, held);
                PlaceAt(i, otherPlace, otherSize, out var point, out var slide);
                line.Reach(point, slide, Nearest, maxShift * size, maxTurn, out var shift, out var turn);
                shifted = Mathf.Max(shifted, shift.magnitude);
                turned = Mathf.Max(turned, Quaternion.Angle(Quaternion.identity, turn));
                worst = Mathf.Max(worst, new HeldLine { at = line.at + shift, way = turn * line.way }.Miss(point, slide, Nearest).magnitude);
            }
            return worst;
        }
    }

    // Finds the place on the ground from which lines pass nearest to points: least squares over all moments of all contacts.
    internal struct PlaceFit
    {
        // How deep a blade goes counts less than that it goes through the place at all.
        const float Along = 0.25f;
        public const int Rounds = 12;

        float xx, xz, zz, x, z;

        /// <summary>One contact, from places that were moved by so much already.</summary>
        /// <param name="sign">1 when who holds the line moves, -1 when who is touched does.</param>
        public void Add(PairedContact contact, Pose place, float size, in HeldLine held, Pose otherPlace, float otherSize, Vector3 moved, float sign)
        {
            for (int i = 0; i < contact.hands.Length; i++)
            {
                var line = contact.LineAt(i, place, size, held);
                contact.PlaceAt(i, otherPlace, otherSize, out var point, out var slide);
                Vector3 way = line.way, miss = point - line.at - way * contact.fromHand;
                // The nearer the hand is to the body already, the more it counts that it stays away.
                float along = Mathf.Lerp(Along, 1f, -Vector3.Dot(miss - moved * sign, way) / Mathf.Max(contact.Nearest, 0.01f));
                Vector3 Weighed(Vector3 v) => v - way * (Vector3.Dot(v, way) * (1f - along));
                float slides = Vector3.Dot(slide, Weighed(slide));
                if (slides > 1e-8f) miss += slide * Mathf.Clamp(-Vector3.Dot(slide, Weighed(miss - moved * sign)) / slides, -1f, 1f);
                Vector3 right = Weighed(Vector3.right), forward = Weighed(Vector3.forward), wanted = Weighed(miss) * sign;
                (xx, xz, zz, x, z) = (xx + right.x, xz + right.z, zz + forward.z, x + wanted.x, z + wanted.z);
            }
        }

        public Vector3 Way
        {
            get
            {
                float size = xx * zz - xz * xz;
                return size < 1e-8f ? Vector3.zero : new Vector3((x * zz - z * xz) / size, 0f, (z * xx - x * xz) / size);
            }
        }
    }
}

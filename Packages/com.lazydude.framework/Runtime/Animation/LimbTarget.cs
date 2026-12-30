using System;
using UnityEngine;

namespace LazyDude.Animation
{
    /// <summary>One of the four limbs of a Humanoid.</summary>
    public enum Limb
    {
        /// <summary>The left arm.</summary>
        LeftHand,
        /// <summary>The right arm.</summary>
        RightHand,
        /// <summary>The left leg.</summary>
        LeftFoot,
        /// <summary>The right leg.</summary>
        RightFoot,
    }

    /// <summary>
    /// What a limb touches: the palm of a hand or the ball of a foot goes there. Directions mean the same for every
    /// model: forward is where fingers or toes point, up is the back of the hand or the instep.
    /// </summary>
    public struct LimbTarget
    {
        /// <summary>Place in world space, or relative to <see cref="follow"/>.</summary>
        public Vector3 position;
        /// <summary>Rotation in world space, or relative to <see cref="follow"/>; null keeps the one of the clip.</summary>
        public Quaternion? rotation;
        /// <summary>Where elbow or knee point, in world space or relative to <see cref="follow"/>; null keeps the one of the clip.</summary>
        public Vector3? bend;
        /// <summary>Object the target moves with; null for a fixed place. What the character carries itself never pulls at its hips.</summary>
        public Transform follow;
        // For a hand around a bar: the ends of the stretch of its axis that may be held, relative to follow. The position is then
        // the palm of a hand that holds the first end. And how near the clip has to bring the palm to the axis, in metres.
        internal Vector3 barFrom, barTo;
        internal float within;
        // For a hand that brings a line it holds through the position: the line, half the stretch on which the position may slide,
        // relative to follow, how far the hand may leave the clip for it, in metres and degrees, and how near to the hand it may touch.
        internal HeldLine line;
        internal Vector3 slide;
        internal float maxShift, maxTurn, nearest;
        internal bool isLine;

        /// <summary>A place in the world.</summary>
        public LimbTarget(Vector3 position, Quaternion? rotation = null, Vector3? bend = null) => (this.position, this.rotation, this.bend, follow, barFrom, barTo, within, line, slide, maxShift, maxTurn, nearest, isLine) = (position, rotation, bend, null, default, default, 0f, default, default, 0f, 0f, 0f, false);

        /// <summary>A place on an object that may move.</summary>
        public LimbTarget(Transform follow, Vector3 position, Quaternion? rotation = null, Vector3? bend = null) => (this.position, this.rotation, this.bend, this.follow, barFrom, barTo, within, line, slide, maxShift, maxTurn, nearest, isLine) = (position, rotation, bend, follow, default, default, 0f, default, default, 0f, 0f, 0f, false);

        /// <summary>The place now.</summary>
        public Vector3 Position => follow ? follow.TransformPoint(position) : position;
        /// <summary>The rotation now, or null.</summary>
        public Quaternion? Rotation => follow && rotation is { } own ? follow.rotation * own : rotation;
        /// <summary>The direction of elbow or knee now, or null.</summary>
        public Vector3? Bend => follow && bend is { } own ? follow.TransformDirection(own) : bend;
    }

    /// <summary>
    /// A limb that holds on to something, from <see cref="LimbIK.Hold(Limb, in LimbTarget, float)"/>. A later hold of the
    /// same limb takes over; releasing the earlier one then changes nothing.
    /// </summary>
    public sealed class LimbHold
    {
        readonly LimbIK owner;
        LimbTarget target;

        internal LimbHold(LimbIK owner, Limb limb, string name, in LimbTarget target, float blendIn) => (this.owner, Limb, Name, this.target, BlendIn) = (owner, limb, name, target, blendIn);

        /// <summary>The limb.</summary>
        public Limb Limb { get; }
        /// <summary>Name of the target in the <see cref="LimbIK"/>; null when the hold has its own.</summary>
        public string Name { get; }
        /// <summary>Its own target. It may be moved in every frame.</summary>
        public LimbTarget Target
        {
            get => target;
            set => target = Name == null ? value : throw new InvalidOperationException($"This hold uses the target '{Name}'; move it with LimbIK.SetTarget.");
        }
        /// <summary>The limb belongs to this hold now.</summary>
        public bool IsActive => owner.Holds(this);
        internal float BlendIn { get; }

        /// <summary>Lets go: the limb eases back to the clip.</summary>
        /// <param name="blendOut">Seconds until it is back.</param>
        public void Release(float blendOut = 0.15f) => owner.Release(this, blendOut);
    }
}

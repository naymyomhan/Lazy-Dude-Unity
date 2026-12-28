using System;
using UnityEngine;

namespace LazyDude.Animation
{
    /// <summary>
    /// While it is open, a hand has other fingers than those of what it holds: a fist for a punch, or those of the clip for a
    /// move that has the right ones itself, such as drinking. Needs <see cref="HandPoses"/> on the character.
    /// </summary>
    [Serializable, AnimNotifyInfo("Hand Pose", Color = "#8C6E9C", Description = "The fingers have another pose for a while, or those of the clip.")]
    public class HandPoseWindow : AnimNotifyState
    {
        /// <summary>The hand.</summary>
        public Hands hands;
        /// <summary>Its pose; null for the fingers of the clip.</summary>
        [Tooltip("Empty: the fingers of the clip.")]
        public HandPose pose;

        /// <inheritdoc/>
        public override string Label => $"{hands}: {(pose ? pose.name : "clip")}";
        /// <inheritdoc/>
        public override object OnBegin(in NotifyContext context) => context.Player.Animator.TryGetComponent(out HandPoses poses) ? poses.Hold(hands, pose) : null;
        /// <inheritdoc/>
        public override void OnEnd(in NotifyContext context, object state) => (state as HandPoseHold)?.Release();
    }
}

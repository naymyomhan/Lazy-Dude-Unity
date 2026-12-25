using System;
using UnityEngine;

namespace LazyDude.Animation
{
    /// <summary>
    /// While it is open, a hand or foot holds on to a target. Without a target of that name the limb plays as in the clip.
    /// Windows that follow each other, also across sections, hand the limb over without a jump.
    /// </summary>
    [Serializable, AnimNotifyInfo("Limb IK", Color = "#3C8C8C", Description = "Keeps a hand or foot on a target, such as a ledge.")]
    public class LimbIKWindow : AnimNotifyState
    {
        /// <summary>The hand or foot.</summary>
        public Limb limb;
        /// <summary>Name the character's code sets the target by.</summary>
        [Tooltip("Name the character's code sets the target by, see LimbIK.SetTarget.")]
        public string target = "";
        /// <summary>Seconds until the limb is at the target, from the start of the window.</summary>
        [Min(0f), Tooltip("Seconds until the limb is there, from the start of the window.")]
        public float blendIn = 0.1f;
        /// <summary>Seconds until the limb is back in the clip, from the end of the window.</summary>
        [Min(0f), Tooltip("Seconds until the limb is back in the clip, from the end of the window.")]
        public float blendOut = 0.15f;

        /// <inheritdoc/>
        public override string Label => string.IsNullOrEmpty(target) ? null : $"{limb}: {target}";
        /// <inheritdoc/>
        public override string Problem => string.IsNullOrEmpty(target) ? "Name the target." : null;
        /// <inheritdoc/>
        public override object OnBegin(in NotifyContext context) => context.Player.Animator.TryGetComponent(out LimbIK ik) && ik.isActiveAndEnabled ? ik.Hold(limb, target, blendIn) : null;
        /// <inheritdoc/>
        public override void OnEnd(in NotifyContext context, object state) => (state as LimbHold)?.Release(blendOut);
    }
}

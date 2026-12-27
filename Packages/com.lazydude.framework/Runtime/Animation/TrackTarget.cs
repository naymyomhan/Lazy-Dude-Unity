using System;
using UnityEngine;

namespace LazyDude.Animation
{
    /// <summary>Somebody who aims the <see cref="MotionWarpWindow"/>s of what he does at a target that moves, for example an enemy that attacks.</summary>
    public interface IWarpAimer
    {
        /// <summary>Takes his aim anew, once in every frame. Whoever does not hear it any more has committed: his aim stays where it is.</summary>
        /// <param name="metres">How far the aim may move now, towards the target; infinite when nothing limits it.</param>
        void TakeAim(float metres);
    }

    /// <summary>
    /// How long an attack goes on following its target, and how well. While it is open the character keeps aiming its warp
    /// windows; where it closes the aim stays, also in the middle of a leap, and the target can get out of the way. Without
    /// one the character aims once, when it begins. The character needs an <see cref="IWarpAimer"/>.
    /// </summary>
    [Serializable, AnimNotifyInfo("Track Target", Color = "#B07A2E", Description = "The character keeps aiming its Motion Warping windows at its target. Where the window closes it commits: the aim stays where it is, and the target can get out of the way.")]
    public class TrackTargetWindow : AnimNotifyState
    {
        /// <summary>Metres per second that the aim may move at most; 0 for no limit.</summary>
        [Min(0f), Tooltip("Metres per second that the aim may move after the target. Whoever moves faster than this gets away from it. 0: no limit, the aim is always at the target.")]
        public float followSpeed;

        /// <inheritdoc/>
        public override string Label => followSpeed > 0f ? $"Track Target {followSpeed:0.#} m/s" : null;
        /// <inheritdoc/>
        public override void OnTick(in NotifyContext context, object state)
        {
            if (context.TryGet(out IWarpAimer aimer)) aimer.TakeAim(followSpeed > 0f ? followSpeed * context.Seconds : float.PositiveInfinity);
        }
    }
}

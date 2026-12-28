using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace LazyDude.Animation
{
    /// <summary>
    /// Plays a clip the way every part of the package does: montages, previews and the paths that the import records. So what
    /// is measured is what is seen.
    /// </summary>
    public static class ClipPose
    {
        /// <summary>
        /// A playable of the clip that puts the feet where the clip had them. A Humanoid clip that was made for another body
        /// turns the joints alike, but thighs and calves of other lengths then end above the ground or in it; the clip knows
        /// the places of the feet as well, in shares of the body's size. For a clip of the character's own body both are the same.
        /// </summary>
        public static AnimationClipPlayable Create(PlayableGraph graph, AnimationClip clip)
        {
            var playable = AnimationClipPlayable.Create(graph, clip);
            playable.SetApplyFootIK(true);
            return playable;
        }
    }
}

using System;
using LazyDude.Animation;
using LazyDude.Tags;

namespace LazyDude.Abilities
{
    /// <summary>Shows a gameplay cue at a moment of a montage: a footstep, the sound of a swing.</summary>
    [Serializable, AnimNotifyInfo("Cue", Track = "Cues", Color = "#5678A0", Description = "Shows a gameplay cue of the character's cue library.")]
    public class CueNotify : AnimNotify
    {
        /// <summary>The cue.</summary>
        [TagFilter("Cue")] public GameplayTag cue;
        /// <summary>It belongs to the ground below the character, such as a footstep.</summary>
        [UnityEngine.Tooltip("It belongs to the ground below the character, such as a footstep: the surface there decides.")]
        public bool onGround;

        /// <inheritdoc/>
        public override string Label => cue.IsValid ? cue.ShortName : null;
        /// <inheritdoc/>
        public override string Problem => cue.IsValid ? null : "Choose the cue.";
        /// <inheritdoc/>
        public override void OnNotify(in NotifyContext context)
        {
            if (!context.TryGet(out AbilitySystemComponent abilities)) return;
            if (onGround) abilities.ExecuteCueOnGround(cue);
            else abilities.ExecuteCue(cue);
        }
    }
}

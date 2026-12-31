using System;
using LazyDude.Gameplay;

namespace LazyDude.Animation
{
    /// <summary>
    /// Strikes a piece of ground: a circle, a half, a ring or a strip. When the montage is cut short while the window is open, what
    /// has not struck yet never does; when it is over, the area comes for certain. The character needs an <see cref="IAreaOwner"/>.
    /// </summary>
    [Serializable, AnimNotifyInfo("Area", Color = "#B5652F", Description = "Strikes a piece of ground: a circle, a half, a ring or a strip. The area begins where the window opens; how long it warns is in the asset. A blow that ends the montage while the window is open keeps back what has not struck yet. The character needs an IAreaOwner.")]
    public class AreaWindow : AnimNotifyState
    {
        /// <summary>What strikes.</summary>
        public AreaAsset area;

        /// <inheritdoc/>
        public override string Label => area ? area.times > 1 ? $"{area.name} x{area.times}" : area.name : null;
        /// <inheritdoc/>
        public override string Problem => area ? null : "Choose the area.";

        /// <inheritdoc/>
        public override object OnBegin(in NotifyContext context)
        {
            var playback = context.Playback;
            float speed = playback.Section.rate * playback.Rate;
            return area ? AreaWave.Begin(area, context.Player.transform, speed > 0f ? (playback.Time - time) / speed : 0f) : null;
        }
        /// <inheritdoc/>
        public override void OnEnd(in NotifyContext context, object state)
        {
            if (state is AreaCall call && context.Playback.WasInterrupted) call.Stop();
        }
    }
}

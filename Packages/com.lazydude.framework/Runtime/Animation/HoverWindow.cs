using System;
using LazyDude.Gameplay;

namespace LazyDude.Animation
{
    /// <summary>
    /// Calls projectiles that hover around the character and go by themselves, whatever it does then. When the montage is cut
    /// short while the window is open, those that are still to appear do not. The character needs an <see cref="IHoverOwner"/>.
    /// </summary>
    [Serializable, AnimNotifyInfo("Hover", Color = "#6D7FC7", Description = "Calls projectiles that hover around the character and go one after the other, also while it does something else. A blow that ends the montage while the window is open keeps the rest of them from appearing. The character needs an IHoverOwner.")]
    public class HoverWindow : AnimNotifyState
    {
        /// <summary>What hovers.</summary>
        public HoverAsset hover;

        /// <inheritdoc/>
        public override string Label => hover ? $"{hover.name} x{hover.Count}" : null;
        /// <inheritdoc/>
        public override string Problem => hover ? null : "Choose what hovers.";

        /// <inheritdoc/>
        public override object OnBegin(in NotifyContext context) => hover ? Hovering.Begin(hover, context.Player.transform) : null;
        /// <inheritdoc/>
        public override void OnEnd(in NotifyContext context, object state)
        {
            if (state is Hovering group && group && context.Playback.WasInterrupted) group.StopAppearing();
        }
    }
}

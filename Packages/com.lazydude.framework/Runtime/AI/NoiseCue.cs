using System;
using LazyDude.Abilities;
using LazyDude.Tags;
using UnityEngine;

namespace LazyDude.AI
{
    /// <summary>
    /// Lets AIs hear a cue: beside its sound in the cue library it makes a <see cref="Noise"/>. Made by whoever caused the
    /// cue, when AIs can notice him (<see cref="PerceptionTarget"/>), or else by the character it is shown on.
    /// </summary>
    [Serializable] public class NoiseCue : CueAction
    {
        /// <summary>How far it is heard.</summary>
        [Tooltip("Metres in which it is heard.")]
        [Min(0f)] public float radius = 5f;
        /// <summary>It carries farther the faster its maker moves.</summary>
        [Tooltip("It carries farther the faster its maker moves, as footsteps do: as far as Radius up to the first speed, as far as Fast Radius from the second one on, and evenly between them.")]
        public bool bySpeed;
        /// <summary>How far it is heard from somebody fast.</summary>
        [Tooltip("Metres in which it is heard from somebody who moves as fast as the second speed.")]
        [Min(0f)] public float fastRadius = 15f;
        /// <summary>Between these speeds the radius grows.</summary>
        [Tooltip("Metres per second over the ground.")]
        public FloatRange speed = new FloatRange(2f, 6f);
        /// <summary>It makes it only with these tags.</summary>
        [Tooltip("Only when its maker has these gameplay tags, for example not while he crouches. Empty: always.")]
        public GameplayTagQuery when = new GameplayTagQuery();

        /// <inheritdoc/>
        public override void OnExecute(in CueContext context)
        {
            var maker = Maker(context);
            if (!when.IsEmpty && !(maker && maker.Tags is { } tags && when.Matches(tags))) return;
            float reach = RadiusAt(maker ? LazyMath.Flat(maker.Velocity).magnitude : 0f);
            if (reach > 0f) Noise.Make(context.Position, reach, maker, context.Tag);
        }

        static PerceptionTarget Maker(in CueContext context)
        {
            if (context.Effect.instigator && context.Effect.instigator.TryGetComponent(out PerceptionTarget cause)) return cause;
            return context.Target && context.Target.TryGetComponent(out PerceptionTarget shownOn) ? shownOn : null;
        }

        /// <summary>How far it is heard from somebody who moves so fast, in metres per second.</summary>
        public float RadiusAt(float metresPerSecond) => bySpeed ? Mathf.Lerp(radius, fastRadius, Mathf.InverseLerp(speed.min, speed.max, metresPerSecond)) : radius;
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace LazyDude.Gameplay
{
    /// <summary>How the way of a blade is drawn. <see cref="WeaponTrail"/> draws it while the blade can hit.</summary>
    [CreateAssetMenu(menuName = "LazyDude/Weapon Trail", fileName = "TR_New")]
    public class TrailLook : ScriptableObject, IValidated
    {
        /// <summary>What the way is drawn with.</summary>
        [Required, Tooltip("A material with the shader LazyDude/Glow, or another one that uses the vertex colours. V is 1 at the tip of the blade, U is 0 where the blade is.")]
        public Material material;
        /// <summary>Its colour from the blade to its end.</summary>
        [Tooltip("Its colour, from where the blade is to where it ends.")]
        public Gradient color = new Gradient();
        /// <summary>Seconds of the way that are seen.</summary>
        [Range(0.02f, 1f), Tooltip("Seconds of the way that are seen: how long the trail is.")]
        public float seconds = 0.18f;
        /// <summary>Seconds of the way before the blade can hit that are seen too.</summary>
        [Range(0f, 0.5f), Tooltip("Seconds of the way before the blade can hit that are seen too.")]
        public float early = 0.05f;
        /// <summary>The part of the blade that draws it: 0 at its guard, 1 at its tip.</summary>
        [Tooltip("The part of the blade that draws it: 0 at the guard, 1 at the tip. Above 1 it reaches beyond the tip.")]
        public FloatRange blade = new FloatRange(0.15f, 1f);
        /// <summary>Particles that the tip leaves behind.</summary>
        [Tooltip("Particles that the tip leaves behind, such as sparks. Their own emission does not count.")]
        public ParticleSystem particles;
        /// <summary>Particles for every metre that the tip goes.</summary>
        [Min(0f), Tooltip("Particles for every metre that the tip goes.")]
        public float particlesPerMetre = 8f;

        void IValidated.Validate(List<string> problems)
        {
            if (!blade.IsSound || blade.min < 0f || blade.max <= blade.min) problems.Add("Blade: the first number has to be 0 or more, and the second one bigger.");
        }
    }
}

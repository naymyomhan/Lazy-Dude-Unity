using System;
using LazyDude.Animation;
using UnityEngine;

namespace LazyDude.AI.EditorTools
{
    /// <summary>
    /// How the attacks of a game play their montage that are an <see cref="AttackAsset"/> and are done by an <see cref="AttackMove"/>.
    /// Derive from it with your class; nothing has to be written, only what a character holds in the picture can be said.
    /// </summary>
    public abstract class AttackAssetKind<T> : AttackKind<T> where T : AttackAsset
    {
        /// <inheritdoc/>
        protected override MontageAsset MontageOf(T attack) => attack.montage;
        /// <inheritdoc/>
        protected override string SectionOf(T attack) => attack.section;
        /// <inheritdoc/>
        protected override void Play(T attack, MontageAsset montage, string section) => (attack.montage, attack.section) = (montage, section);

        /// <summary>An attack that reaches farther is begun from as much farther away, one that does not reach as far from nearer.</summary>
        protected override void Fit(T attack, StateTask move, float farther)
        {
            if (move is not AttackMove strikes) return;
            if (strikes.attack == attack) strikes.range = Farther(strikes.range);
            foreach (var next in strikes.followUps) if (next.attack == attack) next.range = Farther(next.range);

            float Farther(float range) => MathF.Round(Mathf.Max(0f, range + farther), 2);
        }
    }
}

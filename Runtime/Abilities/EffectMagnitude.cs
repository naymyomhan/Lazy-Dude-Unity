using System;
using LazyDude.Tags;
using UnityEngine;

namespace LazyDude.Abilities
{
    /// <summary>Where a number comes from.</summary>
    public enum MagnitudeSource
    {
        /// <summary>A fixed number.</summary>
        Number,
        /// <summary>A curve over the level of the effect.</summary>
        LevelCurve,
        /// <summary>An attribute of the source or the target.</summary>
        Attribute,
        /// <summary>A number the code sets by tag: <see cref="EffectSpec.SetMagnitude"/>.</summary>
        SetByCaller,
        /// <summary>A class of your own.</summary>
        Calculation,
    }

    /// <summary>Whose attribute is read.</summary>
    public enum AttributeOwner
    {
        /// <summary>The one who applied the effect.</summary>
        Source,
        /// <summary>The one who has it.</summary>
        Target,
    }

    /// <summary>One number from a rule of your own. Derive from it and mark the class [Serializable].</summary>
    [Serializable] public abstract class MagnitudeCalculation
    {
        /// <summary>Works out the number.</summary>
        public abstract float Calculate(EffectSpec spec, AbilitySystemComponent target);
    }

    /// <summary>A number of an effect.</summary>
    [Serializable] public class EffectMagnitude
    {
        /// <summary>Where it comes from.</summary>
        public MagnitudeSource source;
        /// <summary>The number itself.</summary>
        public float value;
        /// <summary>Level to number.</summary>
        public AnimationCurve curve = AnimationCurve.Linear(1f, 1f, 10f, 10f);
        /// <summary>Whose attribute.</summary>
        public AttributeOwner owner;
        /// <summary>The attribute that is read.</summary>
        public GameplayAttribute attribute;
        /// <summary>Multiplied with the attribute.</summary>
        public float coefficient = 1f;
        /// <summary>Added afterwards.</summary>
        public float offset;
        /// <summary>Keeps the value it had when the effect was made; otherwise the effect follows the attribute.</summary>
        [Tooltip("Keeps the value it had when the effect was applied. Off: the effect follows the attribute as it changes.")]
        public bool snapshot = true;
        /// <summary>Name of the number that the code sets.</summary>
        [TagFilter("Data")] public GameplayTag dataTag;
        /// <summary>Your own rule.</summary>
        [SerializeReference, SubclassPicker] public MagnitudeCalculation calculation;

        /// <summary>The number 0.</summary>
        public EffectMagnitude() { }
        /// <summary>A fixed number.</summary>
        public EffectMagnitude(float value) => this.value = value;
        /// <summary>A share of an attribute.</summary>
        public EffectMagnitude(AttributeOwner owner, GameplayAttribute attribute, float coefficient = 1f, float offset = 0f, bool snapshot = true)
            => (source, this.owner, this.attribute, this.coefficient, this.offset, this.snapshot) = (MagnitudeSource.Attribute, owner, attribute, coefficient, offset, snapshot);
        /// <summary>A number the code sets.</summary>
        public EffectMagnitude(GameplayTag dataTag) => (source, this.dataTag) = (MagnitudeSource.SetByCaller, dataTag);
        /// <summary>A fixed number.</summary>
        public static implicit operator EffectMagnitude(float value) => new EffectMagnitude(value);

        /// <summary>The effect has to follow an attribute.</summary>
        public bool IsLive => source == MagnitudeSource.Attribute && !snapshot;

        /// <summary>The number for this application of an effect.</summary>
        public float Evaluate(EffectSpec spec, AbilitySystemComponent target)
        {
            switch (source)
            {
                case MagnitudeSource.LevelCurve: return curve.Evaluate(spec.Level);
                case MagnitudeSource.Attribute: return coefficient * spec.Read(owner, attribute, snapshot, target) + offset;
                case MagnitudeSource.SetByCaller: return spec.GetMagnitude(dataTag);
                case MagnitudeSource.Calculation: return calculation?.Calculate(spec, target) ?? 0f;
                default: return value;
            }
        }
    }
}

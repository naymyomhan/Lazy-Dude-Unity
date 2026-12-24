using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace LazyDude.Abilities
{
    /// <summary>
    /// Names an attribute, for example Combat Set > Health. Effects refer to attributes with it; the value itself is an
    /// <see cref="AttributeValue"/> in an <see cref="AttributeSet"/>.
    /// </summary>
    [Serializable] public struct GameplayAttribute : IEquatable<GameplayAttribute>
    {
        [SerializeField] string set, field;

        /// <summary>Names an attribute by its set class and field.</summary>
        public GameplayAttribute(string set, string field) => (this.set, this.field) = (set, field);
        /// <summary>Names an attribute in code: <c>GameplayAttribute.Of&lt;CombatSet&gt;(nameof(CombatSet.health))</c>.</summary>
        public static GameplayAttribute Of<T>(string field) where T : AttributeSet => new GameplayAttribute(typeof(T).Name, field);

        /// <summary>Class name of the set.</summary>
        public string Set => set ?? "";
        /// <summary>Field name in the set.</summary>
        public string Field => field ?? "";
        /// <summary>False when nothing was chosen.</summary>
        public bool IsValid => !string.IsNullOrEmpty(set) && !string.IsNullOrEmpty(field);

        /// <inheritdoc/>
        public bool Equals(GameplayAttribute other) => Set == other.Set && Field == other.Field;
        /// <inheritdoc/>
        public override bool Equals(object other) => other is GameplayAttribute attribute && Equals(attribute);
        /// <inheritdoc/>
        public override int GetHashCode() => (Set, Field).GetHashCode();
        /// <summary>Same attribute.</summary>
        public static bool operator ==(GameplayAttribute a, GameplayAttribute b) => a.Equals(b);
        /// <summary>Different attributes.</summary>
        public static bool operator !=(GameplayAttribute a, GameplayAttribute b) => !a.Equals(b);
        /// <summary>Set and field.</summary>
        public override string ToString() => IsValid ? $"{set}.{field}" : "None";
    }

    /// <summary>
    /// A number of a character. The base value is changed for good, by instant effects; the current value is the base
    /// with every lasting effect on top.
    /// </summary>
    [Serializable] public class AttributeValue
    {
        [SerializeField] float baseValue;

        /// <summary>Starts at 0.</summary>
        public AttributeValue() { }
        /// <summary>Starts at a value; the Inspector of the character can change it.</summary>
        public AttributeValue(float baseValue) => this.baseValue = Current = baseValue;

        /// <summary>The lasting value.</summary>
        public float Base { get => baseValue; internal set => baseValue = value; }
        /// <summary>The value with all active effects.</summary>
        public float Current { get; internal set; }
        /// <summary>Its name.</summary>
        public GameplayAttribute Attribute { get; internal set; }
        /// <summary>The current value changed: old value, new value.</summary>
        public event Action<float, float> Changed;

        internal AttributeSet Set { get; set; }
        internal bool Updating { get; set; }

        internal void RaiseChanged(float before) => Changed?.Invoke(before, Current);
        /// <summary>The current value.</summary>
        public static implicit operator float(AttributeValue value) => value.Current;
        /// <inheritdoc/>
        public override string ToString() => Current.ToString("0.##");
    }

    /// <summary>What an effect is about to do to a base value, or has done.</summary>
    public struct EffectExecution
    {
        /// <summary>The effect with its context.</summary>
        public EffectSpec Spec;
        /// <summary>The attribute.</summary>
        public AttributeValue Attribute;
        /// <summary>How the number is applied.</summary>
        public ModifierOperation Operation;
        /// <summary>The number.</summary>
        public float Magnitude;
        /// <summary>The base value before; only in <see cref="AttributeSet.PostEffectExecute"/>.</summary>
        public float Before;
    }

    /// <summary>
    /// A group of attributes and their rules. Derive from it, mark the class [Serializable] and add fields of type
    /// <see cref="AttributeValue"/>; then add the set to an <see cref="AbilitySystemComponent"/>.
    /// </summary>
    [Serializable] public abstract class AttributeSet
    {
        AttributeValue[] values;

        /// <summary>The character.</summary>
        public AbilitySystemComponent Owner { get; private set; }

        /// <summary>Its attributes.</summary>
        public IReadOnlyList<AttributeValue> Values => values ??= Read();

        internal void Initialize(AbilitySystemComponent owner)
        {
            Owner = owner;
            foreach (var value in Values) value.Current = value.Base;
            OnInitialized();
        }

        /// <summary>The set has its owner and its starting values. The place to fill meters: health from maximum health.</summary>
        protected virtual void OnInitialized() { }

        AttributeValue[] Read()
        {
            var found = new List<AttributeValue>();
            foreach (var field in Fields(GetType()))
            {
                if (field.GetValue(this) is not AttributeValue value) field.SetValue(this, value = new AttributeValue());
                value.Set = this;
                value.Attribute = new GameplayAttribute(GetType().Name, field.Name);
                found.Add(value);
            }
            return found.ToArray();
        }

        /// <summary>The attribute fields of a set class.</summary>
        public static IEnumerable<FieldInfo> Fields(Type set)
        {
            foreach (var field in set.GetFields(BindingFlags.Instance | BindingFlags.Public))
                if (field.FieldType == typeof(AttributeValue)) yield return field;
        }

        /// <summary>A base value is about to change; clamp it here.</summary>
        protected internal virtual void PreBaseChange(AttributeValue attribute, ref float value) { }
        /// <summary>A current value is about to change; clamp it here.</summary>
        protected internal virtual void PreChange(AttributeValue attribute, ref float value) { }
        /// <summary>A current value has changed.</summary>
        protected internal virtual void PostChange(AttributeValue attribute, float before) { }
        /// <summary>An instant or periodic effect is about to change a base value. Return false to stop it.</summary>
        protected internal virtual bool PreEffectExecute(ref EffectExecution execution) => true;
        /// <summary>
        /// An instant or periodic effect has changed a base value. The place to turn an incoming amount such as damage
        /// into lost health.
        /// </summary>
        protected internal virtual void PostEffectExecute(in EffectExecution execution) { }
    }
}

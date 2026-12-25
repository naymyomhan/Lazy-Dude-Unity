using System;
using LazyDude.Abilities;
using UnityEngine;

namespace LazyDude.Samples
{
    /// <summary>The numbers of a fighter. Effects change them; the Gameplay Debugger (F1) shows them.</summary>
    [Serializable]
    public class FighterStats : AttributeSet
    {
        public AttributeValue health = new AttributeValue(100f);
        public AttributeValue maxHealth = new AttributeValue(100f);
        public AttributeValue stamina = new AttributeValue(100f);
        public AttributeValue maxStamina = new AttributeValue(100f);
        [Tooltip("Sips left in the flask.")] public AttributeValue sips = new AttributeValue(3f);

        protected override void PreBaseChange(AttributeValue attribute, ref float value)
        {
            if (attribute == health) value = Mathf.Clamp(value, 0f, maxHealth);
            if (attribute == stamina) value = Mathf.Clamp(value, 0f, maxStamina);
            if (attribute == sips) value = Mathf.Max(value, 0f);
        }

        /// <summary>As good as new.</summary>
        public void Restore()
        {
            Owner.SetBase(health, maxHealth);
            Owner.SetBase(stamina, maxStamina);
            Owner.SetBase(sips, 3f);
        }
    }
}

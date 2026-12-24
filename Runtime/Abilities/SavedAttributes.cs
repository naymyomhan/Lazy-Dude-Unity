using System;
using System.Collections.Generic;
using UnityEngine;

namespace LazyDude.Abilities
{
    /// <summary>
    /// Saves the base values of a character's attributes, such as health. Effects are not saved: what they changed for
    /// a time ends with the game.
    /// </summary>
    [RequireComponent(typeof(AbilitySystemComponent)), AddComponentMenu("LazyDude/Saved Attributes")]
    public class SavedAttributes : MonoBehaviour, ISaved<SavedAttributes.State>
    {
        /// <summary>What is saved.</summary>
        [Serializable] public class State
        {
            /// <summary>One entry per attribute.</summary>
            public List<Entry> attributes = new List<Entry>();
        }

        /// <summary>One attribute.</summary>
        [Serializable] public class Entry
        {
            /// <summary>Set and field.</summary>
            public string name;
            /// <summary>Base value.</summary>
            public float value;
        }

        /// <inheritdoc/>
        public State Save()
        {
            var state = new State();
            foreach (var set in GetComponent<AbilitySystemComponent>().AttributeSets)
                if (set != null) foreach (var value in set.Values) state.attributes.Add(new Entry { name = value.Attribute.ToString(), value = value.Base });
            return state;
        }

        /// <inheritdoc/>
        public void Load(State state)
        {
            var system = GetComponent<AbilitySystemComponent>();
            // Twice, because values limit each other: health cannot be 150 before the largest health is.
            for (int pass = 0; pass < 2; pass++)
                foreach (var set in system.AttributeSets)
                    if (set != null) foreach (var value in set.Values)
                        if (state.attributes.Find(e => e.name == value.Attribute.ToString()) is { } entry) system.SetBase(value, entry.value);
        }
    }
}

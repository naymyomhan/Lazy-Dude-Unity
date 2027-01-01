using System.Collections.Generic;
using UnityEngine;

namespace LazyDude.AI
{
    /// <summary>
    /// The senses of a kind of AI as an asset, for all its characters: what they see and hear, and how quickly they become
    /// sure of somebody. Let the script that controls them implement <see cref="ISensesOwner"/>; their
    /// <see cref="Perception"/> then uses these instead of senses of its own.
    /// </summary>
    [CreateAssetMenu(menuName = "LazyDude/Senses")]
    public class SensesAsset : ScriptableObject, IValidated
    {
        /// <summary>The senses.</summary>
        [SerializeReference, SubclassPicker] public List<PerceptionSense> senses = new List<PerceptionSense> { new SightSense() };
        /// <summary>How it becomes sure of somebody.</summary>
        public AwarenessSettings awareness = new AwarenessSettings();

        /// <inheritdoc/>
        public void Validate(List<string> problems) => Validate(senses, awareness, problems);

        internal static void Validate(IReadOnlyCollection<PerceptionSense> senses, AwarenessSettings awareness, List<string> problems)
        {
            if (senses.Count == 0) problems.Add("It has no senses, so it never notices anybody.");
            foreach (var sense in senses)
            {
                if (sense == null) problems.Add("A sense has lost its class. Remove it.");
                else sense.Validate(problems);
            }
            awareness.Validate(problems);
        }
    }

    /// <summary>Implement it in the script that controls a character whose senses are an asset.</summary>
    public interface ISensesOwner
    {
        /// <summary>Its senses; null: it uses those of its <see cref="Perception"/>.</summary>
        SensesAsset Senses { get; }
    }
}

using System;
using LazyDude.Tags;
using UnityEngine;

namespace LazyDude.Abilities
{
    /// <summary>
    /// What the cues of a game look and sound like. Game rules only name a cue by its tag; a tag without an entry uses
    /// that of its parent, so <c>Cue.Hit</c> also covers <c>Cue.Hit.Metal</c> until that gets its own.
    /// </summary>
    [CreateAssetMenu(menuName = "LazyDude/Gameplay Cue Library")]
    public class GameplayCueLibrary : ScriptableObject
    {
        /// <summary>One cue.</summary>
        [Serializable] public class Entry
        {
            /// <summary>Its tag.</summary>
            [TagFilter("Cue")] public GameplayTag tag;
            /// <summary>Everything that happens.</summary>
            [SerializeReference, SubclassPicker] public CueAction[] actions = Array.Empty<CueAction>();
        }

        /// <summary>The cues.</summary>
        public Entry[] entries = Array.Empty<Entry>();

        /// <summary>The entry for a tag or its nearest parent; null when there is none.</summary>
        public Entry Find(GameplayTag tag)
        {
            foreach (var member in tag.Family)
                foreach (var entry in entries) if (entry.tag == member) return entry;
            return null;
        }
    }
}

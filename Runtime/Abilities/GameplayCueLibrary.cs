using System;
using System.Collections.Generic;
using LazyDude.Gameplay;
using LazyDude.Tags;
using UnityEngine;

namespace LazyDude.Abilities
{
    /// <summary>
    /// What the cues of a game look and sound like. Game rules only name a cue by its tag; a tag without an entry uses
    /// that of its parent, so <c>Cue.Hit</c> also covers <c>Cue.Hit.Metal</c> until that gets its own. An entry can be
    /// for one surface only, such as footsteps on wood.
    /// </summary>
    [CreateAssetMenu(menuName = "LazyDude/Gameplay Cue Library")]
    public class GameplayCueLibrary : ScriptableObject, IValidated
    {
        /// <summary>One cue.</summary>
        [Serializable] public class Entry
        {
            /// <summary>Its tag.</summary>
            [TagFilter("Cue")] public GameplayTag tag;
            /// <summary>Only on this surface; none is for all others.</summary>
            [TagFilter("Surface"), Tooltip("Only on this surface. None: on every surface without an entry of its own.")]
            public GameplayTag surface;
            /// <summary>Everything that happens.</summary>
            [SerializeReference, SubclassPicker] public CueAction[] actions = Array.Empty<CueAction>();
        }

        /// <summary>What things are made of; needed for entries with a surface.</summary>
        public SurfaceLibrary surfaces;
        /// <summary>The cues.</summary>
        public Entry[] entries = Array.Empty<Entry>();

        /// <inheritdoc/>
        public void Validate(List<string> problems)
        {
            var seen = new HashSet<(GameplayTag, GameplayTag)>();
            foreach (var entry in entries)
            {
                string name = entry.surface.IsValid ? $"{entry.tag} on {entry.surface.ShortName}" : entry.tag.ToString();
                if (!entry.tag.IsValid) problems.Add("Choose the tag of every cue.");
                else if (!seen.Add((entry.tag, entry.surface))) problems.Add($"{name} is there more than once; only the first one is used.");
                if (entry.surface.IsValid && !surfaces) problems.Add($"{name} needs the surface library: choose it below.");
            }
        }

        /// <summary>The entry for a tag or its nearest parent, and there the one for the surface; null when there is none.</summary>
        public Entry Find(GameplayTag tag, GameplayTag surface = default)
        {
            foreach (var member in tag.Family)
            {
                foreach (var ground in surface.Family)
                    foreach (var entry in entries) if (entry.tag == member && entry.surface == ground) return entry;
                foreach (var entry in entries) if (entry.tag == member && !entry.surface.IsValid) return entry;
            }
            return null;
        }
    }
}

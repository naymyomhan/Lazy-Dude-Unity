using System;
using System.Collections.Generic;
using UnityEngine;

namespace LazyDude.Tags
{
    /// <summary>A list of tags that data uses. A project can have several. Edited in Tools > LazyDude > Gameplay Tags.</summary>
    [CreateAssetMenu(menuName = "LazyDude/Gameplay Tag Library")]
    public class GameplayTagLibrary : ScriptableObject
    {
        /// <summary>One tag and what it is for.</summary>
        [Serializable] public class Entry
        {
            /// <summary>The whole name.</summary>
            public string tagName;
            /// <summary>What the tag is for.</summary>
            public string comment;
        }

        /// <summary>The tags of this list.</summary>
        public List<Entry> entries = new List<Entry>();
    }
}

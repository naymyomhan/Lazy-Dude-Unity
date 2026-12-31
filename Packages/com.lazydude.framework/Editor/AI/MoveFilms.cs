using System;
using System.Collections.Generic;
using System.Linq;
using LazyDude.Animation;
using LazyDude.Tags;
using UnityEditor;
using UnityEngine;

namespace LazyDude.AI.EditorTools
{
    /// <summary>What a character plays for a move: a stretch of a montage, or a clip that repeats itself.</summary>
    public readonly struct MovePlay
    {
        /// <summary>The montage; null when it is a clip.</summary>
        public readonly MontageAsset montage;
        /// <summary>The section that it begins with; empty for the first one.</summary>
        public readonly string section;
        /// <summary>The clip, such as that of a walk.</summary>
        public readonly AnimationClip clip;

        /// <summary>A stretch of a montage.</summary>
        public MovePlay(MontageAsset montage, string section = "") => (this.montage, this.section, clip) = (montage, section ?? "", null);
        /// <summary>A clip.</summary>
        public MovePlay(AnimationClip clip) => (montage, section, this.clip) = (null, "", clip);
    }

    /// <summary>
    /// Tells the Moveset window what the characters of a game play, so that it can show their moves. What an
    /// <see cref="AttackMove"/> and a <see cref="PlayMontageTask"/> play it knows by itself. Derive from it in an editor
    /// assembly and give it a constructor without parameters; it is found by itself.
    /// </summary>
    public abstract class MoveFilms
    {
        /// <summary>The event of a montage at which the next attack of a combo begins. None: the one before is played to its end.</summary>
        protected internal virtual GameplayTag GoesOn => default;
        /// <summary>The events of a montage from which on the character is free again. None: when the montage is over.</summary>
        protected internal virtual IReadOnlyList<GameplayTag> IsFree => Array.Empty<GameplayTag>();
        /// <summary>What a character plays for a move that is no attack, such as a hop; null when it is not known.</summary>
        /// <param name="entry">The prefab of the character.</param>
        /// <param name="move">What the move does.</param>
        protected internal virtual MovePlay? Plays(GameObject entry, StateTask move) => null;

        /// <summary>What a character holds, and the name of the object that it hangs on; null when it is not known. Then the preview of the montage says it.</summary>
        /// <param name="entry">The prefab of the character.</param>
        protected internal virtual (GameObject item, string socket)? Holds(GameObject entry) => null;

        /// <summary>What to put into the hand of a character that does an attack, and where.</summary>
        internal static (GameObject item, string socket) InHand(UnityEngine.Object entry, AttackKind kind, MontageAsset montage)
        {
            if (entry is GameObject body && body && All.Select(f => f.Holds(body)).FirstOrDefault(h => h != null) is { } holds) return holds;
            return !montage ? (null, "") : (kind != null ? kind.Item(entry, montage) : montage.previewItem, montage.previewSocket);
        }

        /// <summary>Those of the project.</summary>
        internal static MoveFilms[] All => Known.All;

        static class Known
        {
            internal static readonly MoveFilms[] All = TypeCache.GetTypesDerivedFrom<MoveFilms>().Where(t => !t.IsAbstract && !t.ContainsGenericParameters).Select(t => (MoveFilms)Activator.CreateInstance(t)).ToArray();
        }
    }
}

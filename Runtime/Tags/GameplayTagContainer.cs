using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LazyDude.Tags
{
    /// <summary>Anything that can be asked for its tags.</summary>
    public interface IGameplayTagged
    {
        /// <summary>True when it has the tag or one below it.</summary>
        bool HasTag(GameplayTag tag);
    }

    /// <summary>A set of tags, edited in the Inspector. Asking for a parent also finds its children.</summary>
    [Serializable] public class GameplayTagContainer : IGameplayTagged, IReadOnlyCollection<GameplayTag>
    {
        [SerializeField] List<GameplayTag> tags = new List<GameplayTag>();

        /// <summary>An empty set.</summary>
        public GameplayTagContainer() { }
        /// <summary>A set of these tags.</summary>
        public GameplayTagContainer(params GameplayTag[] tags) { foreach (var tag in tags) Add(tag); }

        /// <summary>Number of tags, parents not counted.</summary>
        public int Count => tags.Count;
        /// <summary>True without any tag.</summary>
        public bool IsEmpty => tags.Count == 0;

        /// <inheritdoc/>
        public bool HasTag(GameplayTag tag)
        {
            foreach (var own in tags) if (own.Matches(tag)) return true;
            return false;
        }

        /// <summary>True when it has exactly this tag.</summary>
        public bool HasExactly(GameplayTag tag) => tags.Contains(tag);

        /// <summary>Adds a tag once.</summary>
        public void Add(GameplayTag tag) { if (tag.IsValid && !tags.Contains(tag)) tags.Add(tag); }
        /// <summary>Adds the tags of another set.</summary>
        public void Add(GameplayTagContainer other) { foreach (var tag in other.tags) Add(tag); }
        /// <summary>Takes out exactly this tag.</summary>
        public bool Remove(GameplayTag tag) => tags.Remove(tag);
        /// <summary>Takes out every tag.</summary>
        public void Clear() => tags.Clear();

        /// <inheritdoc cref="IEnumerable{T}.GetEnumerator"/>
        public List<GameplayTag>.Enumerator GetEnumerator() => tags.GetEnumerator();
        IEnumerator<GameplayTag> IEnumerable<GameplayTag>.GetEnumerator() => tags.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => tags.GetEnumerator();
        /// <summary>The names, separated by commas.</summary>
        public override string ToString() => string.Join(", ", tags);
    }

    /// <summary>Questions about several tags at once.</summary>
    public static class GameplayTaggedExtensions
    {
        /// <summary>True when it has at least one of the tags; false when none are asked for.</summary>
        public static bool HasAny(this IGameplayTagged owner, GameplayTagContainer tags)
        {
            foreach (var tag in tags) if (owner.HasTag(tag)) return true;
            return false;
        }

        /// <summary>True when it has every tag; also when none are asked for.</summary>
        public static bool HasAll(this IGameplayTagged owner, GameplayTagContainer tags)
        {
            foreach (var tag in tags) if (!owner.HasTag(tag)) return false;
            return true;
        }
    }

    /// <summary>A condition on tags: all of these, at least one of those, none of the others. Empty lists always pass.</summary>
    [Serializable] public class GameplayTagQuery
    {
        [Tooltip("Every one of these must be there.")] public GameplayTagContainer all = new GameplayTagContainer();
        [Tooltip("At least one of these must be there. Empty: does not matter.")] public GameplayTagContainer any = new GameplayTagContainer();
        [Tooltip("None of these may be there.")] public GameplayTagContainer none = new GameplayTagContainer();

        /// <summary>True when nothing is asked, so everything passes.</summary>
        public bool IsEmpty => all.IsEmpty && any.IsEmpty && none.IsEmpty;

        /// <summary>Whether the owner's tags fulfil the condition.</summary>
        public bool Matches(IGameplayTagged owner)
            => owner.HasAll(all) && (any.IsEmpty || owner.HasAny(any)) && !owner.HasAny(none);

        /// <summary>The condition as text.</summary>
        public override string ToString()
            => string.Join(" and ", new[] { all.IsEmpty ? null : $"all of [{all}]", any.IsEmpty ? null : $"any of [{any}]", none.IsEmpty ? null : $"none of [{none}]" }.Where(t => t != null));
    }

    /// <summary>Something that others may give tags to, such as a character.</summary>
    public interface IGameplayTagOwner : IGameplayTagged
    {
        /// <summary>The counted tags.</summary>
        GameplayTagCounter Tags { get; }
        bool IGameplayTagged.HasTag(GameplayTag tag) => Tags.HasTag(tag);
    }
}

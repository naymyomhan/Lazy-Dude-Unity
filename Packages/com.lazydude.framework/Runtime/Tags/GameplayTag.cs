using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace LazyDude.Tags
{
    /// <summary>
    /// A name in levels, such as <c>State.Attacking.Heavy</c>. A tag also counts as each of its parents, so asking for
    /// <c>State.Attacking</c> finds every kind of attack.
    /// </summary>
    [NoAutoStaticsCleanup]
    [Serializable] public struct GameplayTag : IEquatable<GameplayTag>
    {
        static readonly Regex Valid = new Regex(@"^[A-Za-z_][A-Za-z0-9_]*(\.[A-Za-z0-9_]+)*$");
        static readonly Dictionary<string, GameplayTag[]> Families = new Dictionary<string, GameplayTag[]>();

        [SerializeField] string tagName;

        /// <param name="name">Letters, digits and underscores; levels are separated by dots.</param>
        public GameplayTag(string name)
        {
            if (!IsValidName(name)) throw new ArgumentException($"'{name}' is not a tag name. Use letters, digits and underscores, with dots between levels.");
            tagName = name;
        }

        /// <summary>No tag.</summary>
        public static GameplayTag None => default;
        /// <summary>The whole name; empty for <see cref="None"/>.</summary>
        public string Name => tagName ?? "";
        /// <summary>False for <see cref="None"/>.</summary>
        public bool IsValid => !string.IsNullOrEmpty(tagName);
        /// <summary>The last level of the name.</summary>
        public string ShortName => Name.Substring(Name.LastIndexOf('.') + 1);
        /// <summary>One level up, or <see cref="None"/>.</summary>
        public GameplayTag Parent => Family.Count > 1 ? Family[1] : None;

        /// <summary>Whether a text can be the name of a tag.</summary>
        public static bool IsValidName(string name) => name != null && Valid.IsMatch(name);

        /// <summary>True when this is the other tag or lies below it.</summary>
        public bool Matches(GameplayTag other)
        {
            if (!IsValid || !other.IsValid) return false;
            int length = other.tagName.Length;
            return tagName.Length == length ? string.Equals(tagName, other.tagName, StringComparison.Ordinal)
                : tagName.Length > length && tagName[length] == '.' && tagName.StartsWith(other.tagName, StringComparison.Ordinal);
        }

        /// <summary>The tag itself, then its parents up to the first level. Empty for <see cref="None"/>.</summary>
        public IReadOnlyList<GameplayTag> Family
        {
            get
            {
                if (!IsValid) return Array.Empty<GameplayTag>();
                if (Families.TryGetValue(tagName, out var family)) return family;
                var list = new List<GameplayTag> { this };
                for (int dot = tagName.LastIndexOf('.'); dot > 0; dot = tagName.LastIndexOf('.', dot - 1))
                    list.Add(new GameplayTag { tagName = tagName.Substring(0, dot) });
                return Families[tagName] = list.ToArray();
            }
        }

        /// <inheritdoc/>
        public bool Equals(GameplayTag other) => string.Equals(Name, other.Name, StringComparison.Ordinal);
        /// <inheritdoc/>
        public override bool Equals(object other) => other is GameplayTag tag && Equals(tag);
        /// <inheritdoc/>
        public override int GetHashCode() => Name.GetHashCode();
        /// <summary>The whole name.</summary>
        public override string ToString() => IsValid ? tagName : "None";
        /// <summary>Exactly the same tag.</summary>
        public static bool operator ==(GameplayTag a, GameplayTag b) => a.Equals(b);
        /// <summary>Not exactly the same tag.</summary>
        public static bool operator !=(GameplayTag a, GameplayTag b) => !a.Equals(b);
    }

    /// <summary>
    /// Put this on a static class: its public static <see cref="GameplayTag"/> fields then appear in every tag picker.
    /// Use it for tags that code refers to; tags that only data uses belong in a <see cref="GameplayTagLibrary"/>.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class GameplayTagSourceAttribute : Attribute { }

    /// <summary>What a tag from code is for; shown in the pickers.</summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class TagCommentAttribute : Attribute
    {
        /// <summary>The text.</summary>
        public string Text { get; }
        /// <summary>Describes the tag.</summary>
        public TagCommentAttribute(string text) => Text = text;
    }

    /// <summary>Lets the picker of a tag field only offer tags below these.</summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class TagFilterAttribute : PropertyAttribute
    {
        /// <summary>Names of the allowed parents.</summary>
        public string[] Parents { get; }
        /// <summary>Allows these tags and everything below them.</summary>
        public TagFilterAttribute(params string[] parents) => Parents = parents;
    }
}

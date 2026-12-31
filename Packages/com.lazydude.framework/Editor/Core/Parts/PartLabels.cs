using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace LazyDude.EditorTools
{
    /// <summary>One sort of part, such as everything that a character can do. Its letters are the beginning of the numbers.</summary>
    [Serializable] public class PartGroup
    {
        [Tooltip("The letters that the numbers of its parts begin with, for example AB for AB_01.")]
        public string letters = "AB";
        public string name = "Group";
        [Tooltip("What these parts have in common, in one sentence.")]
        public string says = "";
        public Color color = new Color(0.91f, 0.55f, 0.29f);
        [Tooltip("The Data Catalog names those that an entry uses at the top of its page.")]
        public bool onPages;
    }

    /// <summary>Whether a part can be used.</summary>
    public enum PartState
    {
        /// <summary>It can be used.</summary>
        Built,
        /// <summary>It is planned.</summary>
        NotBuilt,
        /// <summary>It was planned once, and its number is not given to another one.</summary>
        Dropped,
    }

    /// <summary>What is asked of a value.</summary>
    public enum PartTest
    {
        /// <summary>It says something: not empty, not 0, not off.</summary>
        IsSet,
        /// <summary>It is, or contains, this. A tag also fits the ones above it.</summary>
        Is,
        /// <summary>It is something else.</summary>
        IsNot,
    }

    /// <summary>By what a part is recognized in the data: a class, or a value of a class.</summary>
    [Serializable] public class PartMatch
    {
        [Tooltip("The class, with its namespace. One that is derived from it is a part of its own, unless this one is only a base.")]
        public string type = "";
        [Tooltip("A value of it. Empty: the class itself is the part.")]
        public string field = "";
        public PartTest test;
        [Tooltip("What the value is, or is not, as it is written: a number, a name, a tag.")]
        public string value = "";

        /// <summary>The class; null when there is none with this name.</summary>
        public Type Type => PartTypes.Find(type);
    }

    /// <summary>The number and the name of one part, and how to recognize it.</summary>
    [Serializable] public class PartLabel
    {
        [Tooltip("The letters of its group, _ and digits, for example AB_01.")]
        public string number = "AB_01";
        public string title = "Part";
        [Tooltip("What it does, in one sentence.")]
        public string says = "";
        [Tooltip("Where it is set, in the words of the windows.")]
        public string where = "";
        public PartState state;
        [Tooltip("Any of these is this part.")]
        public List<PartMatch> matches = new List<PartMatch>();

        /// <summary>The letters of its group.</summary>
        public string Letters => number.Split('_')[0];
        /// <summary>The first class that it is recognized by; null for one that is not built.</summary>
        public Type Type => matches.Select(m => m.Type).FirstOrDefault(t => t != null);

        /// <summary>Number and name.</summary>
        public override string ToString() => $"{number} {title}";
    }

    /// <summary>
    /// Gives the parts that a game is made of a number and a name, so that people can talk about them. The windows show the
    /// numbers, menus find a part by its number, and the Parts window says who uses which. It belongs to the project; without one
    /// everything goes by the names of the classes. When there are several, all of them count.
    /// </summary>
    [CreateAssetMenu(menuName = "LazyDude/Part Labels")]
    public class PartLabels : ScriptableObject, IValidated
    {
        public List<PartGroup> groups = new List<PartGroup>();
        public List<PartLabel> labels = new List<PartLabel>();
        [Tooltip("Base classes and interfaces. Every class of these kinds has a number, or is named below: Data Validation tells of one that was forgotten.")]
        public List<string> kinds = new List<string>();
        [Tooltip("Classes of these kinds that need no number.")]
        public List<string> without = new List<string>();

        static List<PartLabels> all;
        static Dictionary<Type, List<PartLabel>> ofType;

        void OnValidate() => Forget();
        internal static void Forget() => (all, ofType) = (null, null);

        [InitializeOnLoadMethod] static void Follow() => EditorApplication.projectChanged += Forget;

        /// <summary>Those of the project.</summary>
        public static IReadOnlyList<PartLabels> All
        {
            get
            {
                if (all == null || all.Contains(null)) all = AssetDatabase.FindAssets("t:" + nameof(PartLabels)).Select(id => AssetDatabase.LoadAssetAtPath<PartLabels>(AssetDatabase.GUIDToAssetPath(id))).Where(a => a).ToList();
                return all;
            }
        }

        /// <summary>For tests: only these count until <see cref="Forget"/>.</summary>
        internal static void Use(params PartLabels[] only) => (all, ofType) = (only.ToList(), null);

        /// <summary>The label of a class that is a part by itself; null for one without.</summary>
        public static PartLabel Of(Type type)
        {
            if (type == null) return null;
            ofType ??= new Dictionary<Type, List<PartLabel>>();
            if (!ofType.TryGetValue(type, out var found))
                ofType[type] = found = All.SelectMany(a => a.labels).Where(l => l.matches.Any(m => m.field == "" && PartTypes.Fits(m.Type, type))).ToList();
            return found.FirstOrDefault();
        }

        /// <summary>The label of a value of a class, such as the cooldown of a move; null for one without, and for one that is only a part when it is something in particular.</summary>
        public static PartLabel Of(Type type, string field)
            => type == null ? null : All.SelectMany(a => a.labels).FirstOrDefault(l => l.matches.Any(m => m.field != "" && m.field == field && m.test != PartTest.Is && m.Type is { } holder && holder.IsAssignableFrom(type)));

        /// <summary>The group of a label; null when there is none with its letters.</summary>
        public static PartGroup GroupOf(PartLabel label) => All.SelectMany(a => a.groups).FirstOrDefault(g => g.letters == label.Letters);

        /// <summary>Tells of numbers that are wrong or given twice, of parts that no longer exist, and of classes without a number.</summary>
        public void Validate(List<string> problems)
        {
            foreach (var group in groups.GroupBy(g => g.letters).Where(g => g.Count() > 1)) problems.Add($"There are {group.Count()} groups with the letters {group.Key}. Give the others letters of their own.");
            foreach (var same in labels.GroupBy(l => l.number).Where(g => g.Count() > 1)) problems.Add($"{string.Join(" and ", same.Select(l => l.title))} have the same number, {same.Key}. Give one of them another.");
            foreach (var label in labels)
            {
                if (!Regex.IsMatch(label.number, @"^[A-Za-z]+_\d+$")) problems.Add($"{label}: a number is letters, _ and digits, for example AB_01.");
                else if (groups.All(g => g.letters != label.Letters)) problems.Add($"{label}: there is no group with the letters {label.Letters}. Add it.");
                if (label.state != PartState.Built) continue;
                if (label.matches.Count == 0) problems.Add($"{label}: say by which class it is recognized, or that it is not built.");
                foreach (var match in label.matches)
                    if (match.Type is not { } type) problems.Add($"{label}: there is no class {match.type}. Was it renamed or moved?");
                    else if (match.field != "" && PartTypes.Field(type, match.field) == null) problems.Add($"{label}: {match.type} has no value {match.field}. Was it renamed?");
            }
            foreach (string name in kinds.Concat(without)) if (PartTypes.Find(name) == null) problems.Add($"There is no class {name}. Was it renamed or moved?");
            var free = without.Select(PartTypes.Find).Where(t => t != null).ToHashSet();
            foreach (var type in Missing(free)) problems.Add($"{type.Name} has no number. Add a label for it, or name it under Without.");
        }

        IEnumerable<Type> Missing(HashSet<Type> free) => kinds.Select(PartTypes.Find).Where(t => t != null).SelectMany(PartTypes.Of).Distinct()
            .Where(t => !free.Contains(t) && !labels.Any(l => l.matches.Any(m => PartTypes.Fits(m.Type, t)))).OrderBy(t => t.Name, StringComparer.Ordinal);
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;

namespace LazyDude.Tags.EditorTools
{
    /// <summary>Every tag the project knows: from tag libraries, from code, and the parents in between.</summary>
    [NoAutoStaticsCleanup]
    public static class TagDatabase
    {
        /// <summary>A tag in the tree.</summary>
        public class Node
        {
            /// <summary>The tag.</summary>
            public GameplayTag tag;
            /// <summary>What it is for.</summary>
            public string comment = "";
            /// <summary>The library that lists it, if any.</summary>
            public GameplayTagLibrary library;
            /// <summary>The class that declares it, if any.</summary>
            public Type code;
            /// <summary>Tags one level below.</summary>
            public readonly List<Node> children = new List<Node>();
            /// <summary>Not listed itself: it only exists because of its children.</summary>
            public bool Implied => !library && code == null;
        }

        static Dictionary<GameplayTag, Node> nodes;
        static List<Node> roots;

        /// <summary>The list was read again.</summary>
        public static event Action Changed;

        /// <summary>First-level tags, sorted by name.</summary>
        public static IReadOnlyList<Node> Roots { get { Load(); return roots; } }
        /// <summary>True for listed tags and their parents.</summary>
        public static bool Knows(GameplayTag tag) => Find(tag) != null;
        /// <summary>The tag's place in the tree, or null.</summary>
        public static Node Find(GameplayTag tag) { Load(); return nodes.TryGetValue(tag, out var node) ? node : null; }

        /// <summary>Reads libraries and code again when the list is needed next.</summary>
        public static void Refresh()
        {
            nodes = null;
            Changed?.Invoke();
        }

        /// <summary>All tag libraries of the project.</summary>
        public static IEnumerable<GameplayTagLibrary> Libraries()
            => AssetDatabase.FindAssets("t:" + nameof(GameplayTagLibrary)).Select(g => AssetDatabase.LoadAssetAtPath<GameplayTagLibrary>(AssetDatabase.GUIDToAssetPath(g))).Where(l => l);

        static void Load()
        {
            if (nodes != null) return;
            nodes = new Dictionary<GameplayTag, Node>();
            roots = new List<Node>();
            foreach (var type in TypeCache.GetTypesWithAttribute<GameplayTagSourceAttribute>())
            foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Static).Where(f => f.FieldType == typeof(GameplayTag)))
            {
                var tag = (GameplayTag)field.GetValue(null);
                if (!tag.IsValid) continue;
                var node = Ensure(tag);
                node.code = type;
                node.comment = field.GetCustomAttribute<TagCommentAttribute>()?.Text ?? node.comment;
            }
            foreach (var library in Libraries())
            foreach (var entry in library.entries.Where(e => GameplayTag.IsValidName(e.tagName)))
            {
                var node = Ensure(new GameplayTag(entry.tagName));
                node.library = library;
                if (!string.IsNullOrEmpty(entry.comment)) node.comment = entry.comment;
            }
            Sort(roots);
        }

        static Node Ensure(GameplayTag tag)
        {
            if (nodes.TryGetValue(tag, out var node)) return node;
            nodes[tag] = node = new Node { tag = tag };
            (tag.Parent.IsValid ? Ensure(tag.Parent).children : roots).Add(node);
            return node;
        }

        static void Sort(List<Node> list)
        {
            list.Sort((a, b) => string.CompareOrdinal(a.tag.Name, b.tag.Name));
            foreach (var node in list) Sort(node.children);
        }

        /// <summary>Lists a new tag; asks where to put the library when the project has none yet.</summary>
        /// <returns>False when the name is wrong, known already, or the user cancelled.</returns>
        public static bool Add(string name, string comment = "", GameplayTagLibrary library = null)
        {
            if (!GameplayTag.IsValidName(name) || Find(new GameplayTag(name)) is { Implied: false }) return false;
            if (!library) library = Libraries().FirstOrDefault(l => AssetDatabase.IsOpenForEdit(l)) ?? CreateLibrary();
            if (!library) return false;
            Undo.RecordObject(library, "Add Tag");
            library.entries.Add(new GameplayTagLibrary.Entry { tagName = name, comment = comment });
            Save(library);
            return true;
        }

        /// <summary>Writes a changed library and reads the list again.</summary>
        public static void Save(GameplayTagLibrary library)
        {
            library.entries.Sort((a, b) => string.CompareOrdinal(a.tagName, b.tagName));
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssetIfDirty(library);
            Refresh();
        }

        static GameplayTagLibrary CreateLibrary()
        {
            string path = EditorUtility.SaveFilePanelInProject("New Gameplay Tag Library", "GameplayTags", "asset", "Where should the project's tags be kept?");
            if (path.Length == 0) return null;
            var library = ScriptableObject.CreateInstance<GameplayTagLibrary>();
            AssetDatabase.CreateAsset(library, path);
            return library;
        }

        class Watcher : AssetPostprocessor
        {
            static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
            {
                if (nodes == null) return;
                bool libraryChanged = deleted.Any(p => p.EndsWith(".asset")) || imported.Any(p => p.EndsWith(".asset") && AssetDatabase.GetMainAssetTypeAtPath(p) == typeof(GameplayTagLibrary));
                if (libraryChanged) Refresh();
            }
        }
    }
}

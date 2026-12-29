using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

[assembly: InternalsVisibleTo("LazyDude.Tests")]

namespace LazyDude.Saving.EditorTools
{
    /// <summary>
    /// Keeps every <see cref="SavedAssets"/> list of the project complete: whenever an asset that save games can name is made,
    /// copied, changed or deleted, also outside of the editor.
    /// </summary>
    public class SavedAssetsFiller : AssetPostprocessor
    {
        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (deleted.Length == 0 && !imported.Any(CanBeOne)) return;
            foreach (var list in Lists())
            {
                // A list that is new, or came with others from somewhere else, knows nothing yet.
                if (imported.Contains(AssetDatabase.GetAssetPath(list))) Fill(list);
                else Update(list, imported);
            }
        }

        /// <summary>Every list of the project.</summary>
        public static IEnumerable<SavedAssets> Lists() => AssetDatabase.FindAssets("t:" + nameof(SavedAssets), new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<SavedAssets>).Where(l => l);

        /// <summary>Looks through the whole project again.</summary>
        public static void Fill(SavedAssets list) => Update(list, All());

        internal static IEnumerable<string> All() => AssetDatabase.FindAssets("t:Prefab t:ScriptableObject", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath).Distinct();

        static void Update(SavedAssets list, IEnumerable<string> paths)
        {
            var known = list.Entries.Where(e => AssetDatabase.AssetPathExists(AssetDatabase.GUIDToAssetPath(e.id))).ToDictionary(e => e.id, e => e.asset);
            foreach (string path in paths)
            {
                string id = AssetDatabase.AssetPathToGUID(path);
                if (IsSavedAsset(path)) known[id] = AssetDatabase.LoadMainAssetAtPath(path);
                else known.Remove(id);
            }
            // In the order of their identities, so the file changes only where something was added or removed.
            var entries = known.OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => new SavedAssets.Entry { id = k.Key, asset = k.Value }).ToList();
            if (entries.SequenceEqual(list.Entries)) return;
            list.Entries = entries;
            EditorUtility.SetDirty(list);
            AssetDatabase.SaveAssetIfDirty(list);
        }

        static bool CanBeOne(string path) => path.StartsWith("Assets/", StringComparison.Ordinal) && (path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase));

        /// <summary>Save games can name the asset at this path.</summary>
        public static bool IsSavedAsset(string path)
        {
            if (!CanBeOne(path)) return false;
            var type = AssetDatabase.GetMainAssetTypeAtPath(path);
            if (type == typeof(GameObject)) return AssetDatabase.LoadAssetAtPath<GameObject>(path) is { } prefab && prefab && prefab.TryGetComponent(out ISavedAsset _);
            return type != null && typeof(ISavedAsset).IsAssignableFrom(type);
        }
    }

    class SavedAssetsRule : ValidationRule
    {
        public override IEnumerable<string> Check(Object target)
        {
            if (target is SavedAssets list)
            {
                var known = list.Entries.Where(e => e.asset).Select(e => e.id).ToHashSet();
                foreach (string path in SavedAssetsFiller.All().Where(SavedAssetsFiller.IsSavedAsset).Where(p => !known.Contains(AssetDatabase.AssetPathToGUID(p))))
                    yield return $"{path} is missing. Press Fill Again.";
            }
            else if (target is ISavedAsset && EditorUtility.IsPersistent(target) && !SavedAssetsFiller.Lists().Any())
                yield return "Save games cannot name it, because the project has no list for that. Create an asset LazyDude > Saved Assets.";
        }
    }

    [CustomEditor(typeof(SavedAssets))]
    class SavedAssetsEditor : Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var list = (SavedAssets)target;
            var root = new VisualElement();
            EditorUi.Style(root);
            var links = EditorUi.Box("");
            void Show()
            {
                links.Clear();
                if (list.Entries.Count == 0) links.Add(EditorUi.Hint("None yet. A ScriptableObject or a component on the root of a prefab says with ISavedAsset that save games can name it."));
                foreach (string path in list.Entries.Select(e => AssetDatabase.GUIDToAssetPath(e.id)).OrderBy(p => p)) links.Add(EditorUi.AssetLink(path));
            }
            Show();
            root.Add(EditorUi.Hint("Save games can name these assets. The list fills itself."));
            root.Add(EditorUi.Section("Assets", links));
            root.Add(EditorUi.Row(EditorUi.Button("Fill Again", "Looks through the whole project.", () => { SavedAssetsFiller.Fill(list); Show(); })));
            return root;
        }
    }
}

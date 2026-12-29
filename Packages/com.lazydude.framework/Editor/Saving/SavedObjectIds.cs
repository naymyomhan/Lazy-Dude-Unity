using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using LazyDude.EditorTools;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace LazyDude.Saving.EditorTools
{
    /// <summary>
    /// Gives every <see cref="SavedObject"/> of a scene an identity that stays: when it is added, copied, or at the
    /// latest when the scene is saved or played. A prefab has none; each of its copies in a scene gets its own.
    /// </summary>
    [InitializeOnLoad]
    public static class SavedObjectIds
    {
        static SavedObjectIds()
        {
            ObjectChangeEvents.changesPublished += OnChanges;
            EditorSceneManager.sceneSaving += (scene, _) => Complete(scene);
            EditorApplication.playModeStateChanged += change =>
            {
                if (change != PlayModeStateChange.ExitingEditMode) return;
                for (int i = 0; i < SceneManager.sceneCount; i++) Complete(SceneManager.GetSceneAt(i));
            };
        }

        /// <summary>All saved objects of a scene, also the inactive ones.</summary>
        public static IEnumerable<SavedObject> In(Scene scene) => scene.isLoaded ? scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<SavedObject>(true)) : Array.Empty<SavedObject>();

        static void OnChanges(ref ObjectChangeEventStream stream)
        {
            if (Application.isPlaying) return;
            for (int i = 0; i < stream.length; i++)
            {
                if (stream.GetEventType(i) != ObjectChangeKind.CreateGameObjectHierarchy) continue;
                stream.GetCreateGameObjectHierarchyEvent(i, out var created);
                if (EditorUtility.EntityIdToObject(created.entityId) is not GameObject added || !IsInScene(added)) continue;
                // A copy has the identity of its original; what comes back by Undo keeps its own.
                foreach (var item in added.GetComponentsInChildren<SavedObject>(true))
                    if (item.Id == "" || Loaded().Any(other => other != item && other.Id == item.Id && !other.transform.IsChildOf(added.transform))) Give(item);
            }
        }

        static bool IsInScene(GameObject item) => item.scene.IsValid() && !EditorSceneManager.IsPreviewScene(item.scene);
        static IEnumerable<SavedObject> Loaded() => Enumerable.Range(0, SceneManager.sceneCount).SelectMany(i => In(SceneManager.GetSceneAt(i)));

        /// <summary>Gives a new identity. Save games then no longer know the object.</summary>
        public static void Give(SavedObject item)
        {
            var data = new SerializedObject(item);
            data.FindProperty("id").stringValue = Guid.NewGuid().ToString("N");
            data.ApplyModifiedPropertiesWithoutUndo();
            NamePrefab(item);
        }

        // Which prefab it is one of can only be asked in the editor.
        static void NamePrefab(SavedObject item)
        {
            string id = PrefabUtility.IsAnyPrefabInstanceRoot(item.gameObject) ? AssetDatabase.AssetPathToGUID(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(item.gameObject)) : "";
            if (item.Prefab == id) return;
            var data = new SerializedObject(item);
            data.FindProperty("prefab").stringValue = id;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Gives an identity to those that have none, or that of another one, and writes down of which prefab each one is.</summary>
        public static void Complete(Scene scene)
        {
            var known = new HashSet<string>();
            foreach (var item in In(scene))
            {
                if (item.Id == "" || !known.Add(item.Id)) { Give(item); known.Add(item.Id); }
                else NamePrefab(item);
            }
        }
    }

    // A copied scene file has the same identities as its original, which no scene by itself can notice.
    [NoAutoStaticsCleanup]
    class SavedObjectRule : ValidationRule
    {
        static readonly Regex Identity = new Regex(@"^\s*(?:id|value): ([0-9a-f]{32})\s*$", RegexOptions.Multiline);

        public override IEnumerable<string> Check(Object target)
        {
            if (target is not SavedObject item) yield break;
            if (!item.gameObject.scene.IsValid())
            {
                if (item.Id != "") yield return "The prefab has an identity, so all its copies would be the same object. Remove and add the component.";
                yield break;
            }
            if (item.TryGetComponent(out ISavedAsset _) && !PrefabUtility.IsAnyPrefabInstanceRoot(item.gameObject))
                yield return "Save games cannot name it, because it is not one of a prefab. Drag it into the Project window to make one of it.";
            string own = item.gameObject.scene.path;
            foreach (string path in AssetDatabase.FindAssets("t:Scene", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath))
                if (path != own && item.Id != "" && IdentitiesIn(path).Contains(item.Id)) yield return $"It has the same identity as an object in {Path.GetFileNameWithoutExtension(path)}. Press New Identity in one of them.";
        }

        static readonly Dictionary<string, (DateTime, HashSet<string>)> read = new Dictionary<string, (DateTime, HashSet<string>)>();

        static HashSet<string> IdentitiesIn(string path)
        {
            var changed = File.GetLastWriteTimeUtc(path);
            if (!read.TryGetValue(path, out var known) || known.Item1 != changed)
                read[path] = known = (changed, new HashSet<string>(Identity.Matches(File.ReadAllText(path)).Select(m => m.Groups[1].Value)));
            return known.Item2;
        }
    }
}

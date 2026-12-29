using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace LazyDude.EditorTools
{
    /// <summary>
    /// Deleting an entry: who still uses it, which of its files nobody uses without it, and moving them to the trash. Here the
    /// files are looked at, not only the entries: whatever names a file would be broken without it.
    /// </summary>
    sealed class CatalogRemoval
    {
        /// <summary>A file that the entry leads to.</summary>
        public sealed class Part
        {
            public Object Asset { get; internal set; }
            public string Path { get; internal set; }
            public int Depth { get; internal set; }
            /// <summary>Nobody else uses it, so that there is a choice.</summary>
            public bool IsFree { get; internal set; }
            /// <summary>It goes together with the entry.</summary>
            public bool On { get; internal set; }
            /// <summary>The files that stay and name it, so that it has to stay too.</summary>
            public IReadOnlyList<string> KeptBy { get; internal set; } = Array.Empty<string>();
            internal bool wanted = true;
        }

        const string Untitled = "An untitled scene";
        // Files that are large, many and never name another one.
        static readonly HashSet<string> Mute = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".png", ".jpg", ".jpeg", ".tga", ".tif", ".tiff", ".psd", ".exr", ".hdr", ".bmp", ".wav", ".mp3", ".ogg", ".aif", ".aiff", ".ttf", ".otf", ".dll", ".txt", ".json", ".xml" };

        /// <summary>Moves files to the trash of the system; another way in a test.</summary>
        internal static Func<string[], List<string>, bool> toTrash = AssetDatabase.MoveAssetsToTrash;

        readonly Dictionary<string, HashSet<string>> namedBy = new Dictionary<string, HashSet<string>>();
        readonly HashSet<string> onlySaved = new HashSet<string>();
        readonly List<Part> parts;

        /// <param name="entry">The asset, or the root of the prefab.</param>
        public CatalogRemoval(CatalogGraph graph, Object entry)
        {
            (Entry, Path) = (entry, AssetDatabase.GetAssetPath(entry));
            parts = graph.From(entry).Where(p => !graph.IsEntry(p.asset)).Select(p => new Part { Asset = p.asset, Path = AssetDatabase.GetAssetPath(p.asset), Depth = p.depth }).ToList();
            foreach (string path in parts.Select(p => p.Path).Append(Path)) namedBy[path] = new HashSet<string>();
            foreach (string file in AssetDatabase.GetAllAssetPaths().Where(p => (p.StartsWith("Assets/") || p.StartsWith("ProjectSettings/")) && !Mute.Contains(System.IO.Path.GetExtension(p)) && !AssetDatabase.IsValidFolder(p)))
                foreach (string used in AssetDatabase.GetDependencies(file, false)) Name(used, file);
            LookAtWhatIsNotSaved(graph);
            Settle();
            foreach (var part in parts) part.IsFree = part.On;
        }

        /// <summary>What is deleted.</summary>
        public Object Entry { get; }
        public string Path { get; }
        /// <summary>The files that the entry leads to, each below the one that leads there.</summary>
        public IReadOnlyList<Part> Parts => parts;
        /// <summary>Who still uses the entry, and how. It can only be deleted when there is nobody.</summary>
        public IReadOnlyList<(string path, string how)> Users { get; private set; }
        /// <summary>All files that go.</summary>
        public string[] Files => parts.Where(p => p.On).Select(p => p.Path).Prepend(Path).ToArray();

        /// <summary>Chooses whether a file goes too. What that file names then stays with it.</summary>
        public void Turn(Part part, bool on)
        {
            part.wanted = on;
            Settle();
        }

        /// <summary>Moves the files to the trash, and removes the folders that are empty then.</summary>
        /// <returns>Those that could not be moved.</returns>
        public List<string> Do()
        {
            if (Users.Count > 0) throw new InvalidOperationException("It is still used.");
            var failed = new List<string>();
            string[] files = Files;
            toTrash(files, failed);
            foreach (string file in files)
                for (string folder = FolderOf(file); folder != "Assets" && AssetDatabase.IsValidFolder(folder) && !Directory.EnumerateFileSystemEntries(folder).Any(); folder = FolderOf(folder)) AssetDatabase.DeleteAsset(folder);
            return failed;
        }

        static string FolderOf(string path) => System.IO.Path.GetDirectoryName(path).Replace('\\', '/');

        void Name(string used, string by) { if (used != by && namedBy.TryGetValue(used, out var some)) some.Add(by); }

        // Files tell how things were saved. What has changed since then, in assets and in the scenes that are open, counts as well.
        void LookAtWhatIsNotSaved(CatalogGraph graph)
        {
            foreach (var asset in Resources.FindObjectsOfTypeAll<Object>().Where(o => EditorUtility.IsPersistent(o) && EditorUtility.IsDirty(o)).Select(CatalogGraph.Main).Where(m => m && CatalogGraph.IsData(m)).Distinct().ToList())
                foreach (var used in graph.LeadsTo(asset)) Name(AssetDatabase.GetAssetPath(used), AssetDatabase.GetAssetPath(asset));
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded || !scene.isDirty && scene.path != "") continue;
                var roots = scene.GetRootGameObjects();
                var used = EditorUtility.CollectDependencies(roots).Where(EditorUtility.IsPersistent).Select(AssetDatabase.GetAssetPath)
                    .Concat(roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Where(t => PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)).Select(t => PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject))).ToHashSet();
                foreach (string path in used) Name(path, scene.path == "" ? Untitled : scene.path);
                if (scene.path != "" && namedBy[Path].Contains(scene.path) && !used.Contains(Path)) onlySaved.Add(scene.path);
            }
        }

        // What nobody names who stays. One after the other falls out of it, until nothing changes any more.
        void Settle()
        {
            var going = parts.Where(p => p.wanted).Select(p => p.Path).Append(Path).ToHashSet();
            while (going.RemoveWhere(path => path != Path && namedBy[path].Any(by => !going.Contains(by))) > 0) { }
            foreach (var part in parts)
            {
                part.On = going.Contains(part.Path);
                part.KeptBy = part.On ? Array.Empty<string>() : namedBy[part.Path].Where(by => !going.Contains(by)).OrderBy(by => by, StringComparer.Ordinal).ToList();
            }
            Users = namedBy[Path].Where(by => !going.Contains(by)).OrderBy(by => by, StringComparer.Ordinal).Select(by => (by, How(by))).ToList();
        }

        string How(string by)
        {
            if (by == Untitled) return "it is in there";
            if (by.EndsWith(".unity", StringComparison.OrdinalIgnoreCase)) return onlySaved.Contains(by) ? "it is in there as the scene was saved last; save it" : "it is in there";
            return AssetDatabase.LoadMainAssetAtPath(by) is GameObject prefab && CatalogCopy.BaseOf(prefab) is { } parent && AssetDatabase.GetAssetPath(parent) == Path ? "is a variant of it" : "refers to it";
        }
    }
}

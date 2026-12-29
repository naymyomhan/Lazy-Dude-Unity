using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LazyDude.EditorTools
{
    /// <summary>
    /// A new entry that is made like another one: which files it gets for itself, what they are called, and making them. The
    /// one that it is made like, and all of its files, stay as they are.
    /// </summary>
    sealed class CatalogCopy
    {
        /// <summary>A file that the other entry leads to.</summary>
        public sealed class Part
        {
            public Object Asset { get; internal set; }
            /// <summary>How many files lead to it, for its place in the list.</summary>
            public int Depth { get; internal set; }
            /// <summary>Names of the others that use it as well; empty when only that entry does.</summary>
            public IReadOnlyList<string> Users { get; internal set; }
            /// <summary>It is an entry of a list itself, which is never copied along.</summary>
            public bool IsEntry { get; internal set; }
            /// <summary>The new entry gets one of its own; otherwise it uses the same.</summary>
            public bool On { get; internal set; }
            public string Folder { get; internal set; }
            public string Name { get; internal set; }
            internal bool named;
            internal string Extension => Path.GetExtension(AssetDatabase.GetAssetPath(Asset));
            internal string NewPath => $"{Folder}/{Name}{Extension}";
        }

        /// <summary>Copies a file; another one in a test.</summary>
        internal static Func<string, string, bool> copyFile = AssetDatabase.CopyAsset;

        readonly Dictionary<Object, Part> parts = new Dictionary<Object, Part>();
        readonly CatalogGraph graph;
        readonly Type type;
        readonly string home;

        /// <summary>Like an entry, by the asset or the root of the prefab.</summary>
        public CatalogCopy(CatalogGraph graph, Object like)
        {
            (this.graph, Like, home) = (graph, like, FolderOf(like));
            foreach (var (asset, depth) in graph.From(like))
            {
                var users = graph.UsersOf(asset, like).Select(u => u.catalog.Name(u.entry)).ToList();
                bool isEntry = graph.IsEntry(asset);
                parts[asset] = new Part { Asset = asset, Depth = depth, Users = users, IsEntry = isEntry, On = !isEntry && users.Count == 0 };
            }
            Name = like.name;
        }

        /// <summary>Like nothing: an empty asset of that class.</summary>
        public CatalogCopy(Type type, string folder)
        {
            (this.type, home) = (type, folder);
            Name = ObjectNames.NicifyVariableName(type.Name);
        }

        /// <summary>What it is made like; null for an empty one.</summary>
        public Object Like { get; }
        /// <summary>The files that the other one leads to, each below the one that leads there.</summary>
        public IReadOnlyCollection<Part> Parts => parts.Values;
        /// <summary>Folder of the new entry.</summary>
        public string Folder { get; private set; }
        /// <summary>How many files are made.</summary>
        public int Count => 1 + Parts.Count(p => p.On);

        string name;
        /// <summary>Name of the new entry. The names of its files follow, except for those that were given one by hand.</summary>
        public string Name
        {
            get => name;
            set
            {
                name = value;
                if (!Like) { Folder = home; return; }
                var names = new CatalogNames(Like.name, name);
                Folder = names.Folder(home);
                foreach (var part in parts.Values)
                {
                    part.Folder = names.Folder(FolderOf(part.Asset));
                    if (!part.named) part.Name = names.File(part.Asset.name);
                }
            }
        }

        /// <summary>Gives a file a name by hand.</summary>
        public void Rename(Part part, string to) => (part.Name, part.named) = (to, true);

        /// <summary>
        /// Chooses whether a file is copied. What leads to it is copied too, otherwise nobody would use the new one; and what is
        /// only led to by a file that stays shared stays shared as well.
        /// </summary>
        public void Turn(Part part, bool on)
        {
            if (part.IsEntry) return;
            if (on)
            {
                // The shortest way there from what is copied anyway.
                var cameFrom = new Dictionary<Object, Object> { [Like] = null };
                var next = new Queue<Object>(parts.Values.Where(p => p.On).Select(p => p.Asset).Prepend(Like));
                foreach (var start in next) cameFrom[start] = null;
                while (next.Count > 0 && !cameFrom.ContainsKey(part.Asset))
                {
                    var at = next.Dequeue();
                    foreach (var to in graph.LeadsTo(at)) if (!graph.IsEntry(to) && cameFrom.TryAdd(to, at)) next.Enqueue(to);
                }
                for (var at = part.Asset; at && at != Like; at = cameFrom[at]) parts[at].On = true;
                return;
            }
            part.On = false;
            var reached = new HashSet<Object> { Like };
            var more = new Queue<Object>(reached);
            while (more.Count > 0) foreach (var to in graph.LeadsTo(more.Dequeue())) if (parts.TryGetValue(to, out var p) && p.On && reached.Add(to)) more.Enqueue(to);
            foreach (var other in parts.Values) other.On &= reached.Contains(other.Asset);
        }

        #region What is wrong
        string Extension => Like is GameObject ? ".prefab" : Like ? Path.GetExtension(AssetDatabase.GetAssetPath(Like)) : ".asset";
        string NewPath => $"{Folder}/{Name}{Extension}";

        /// <summary>Why the entry cannot have its name; null when it can.</summary>
        public string Problem => CatalogNames.Problem(Folder, Name, Extension);

        /// <summary>Why a file cannot have its name; null when it can.</summary>
        public string ProblemOf(Part part)
        {
            if (!part.On) return null;
            if (CatalogNames.Problem(part.Folder, part.Name, part.Extension) is { } problem) return problem;
            return parts.Values.Where(p => p.On && p != part).Select(p => p.NewPath).Append(NewPath).Contains(part.NewPath, StringComparer.OrdinalIgnoreCase) ? "Two of them would have that name." : null;
        }

        /// <summary>It can be made.</summary>
        public bool IsRight => Problem == null && parts.Values.All(p => ProblemOf(p) == null);

        /// <summary>What becomes of the prefab, in a sentence; null when the entry is none.</summary>
        public string Prefab => !(Like is GameObject prefab) ? null
            : BaseOf(prefab) is { } parent ? $"It becomes a variant of {parent.name}, like {prefab.name}: what it does not say itself comes from there."
            : IsBase(prefab) ? $"It becomes a variant of {prefab.name}, as others are: what it does not say itself comes from there."
            : "It becomes a prefab of its own.";
        #endregion

        #region Making it
        /// <summary>Makes the files. When one cannot be made, those that were made are taken away again and it throws.</summary>
        /// <returns>The new asset, or the root of the new prefab.</returns>
        public Object Make()
        {
            if (!IsRight) throw new InvalidOperationException("Not every file can have its name.");
            List<string> files = new List<string>(), folders = new List<string>();
            try
            {
                var twins = new Dictionary<Object, Object>();
                var made = Like ? MakeLike(files, folders) : MakeEmpty(files, folders);
                if (Like) Pair(Like, made, twins);
                var copies = new List<Object> { made };
                foreach (var part in parts.Values.Where(p => p.On))
                {
                    var copy = Copy(AssetDatabase.GetAssetPath(part.Asset), part.NewPath, files, folders);
                    Pair(part.Asset, copy, twins);
                    copies.Add(copy);
                }
                foreach (var copy in copies) Point(copy, twins);
                return made;
            }
            catch
            {
                AssetDatabase.DeleteAssets(files.ToArray(), new List<string>());
                for (int i = folders.Count - 1; i >= 0; i--) AssetDatabase.DeleteAsset(folders[i]);
                throw;
            }
        }

        Object MakeEmpty(List<string> files, List<string> folders)
        {
            MakeFolder(Folder, folders);
            var made = ScriptableObject.CreateInstance(type);
            files.Add(NewPath);
            AssetDatabase.CreateAsset(made, NewPath);
            return made;
        }

        Object MakeLike(List<string> files, List<string> folders)
        {
            string path = AssetDatabase.GetAssetPath(Like);
            if (!(Like is GameObject prefab) || BaseOf(prefab) || !IsBase(prefab)) return Copy(path, NewPath, files, folders);
            Save(path);
            MakeFolder(Folder, folders);
            // In a scene that nobody sees, so that none that is open has changed.
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                files.Add(NewPath);
                PrefabUtility.SaveAsPrefabAsset((GameObject)PrefabUtility.InstantiatePrefab(prefab, scene), NewPath, out bool saved);
                if (!saved) throw new IOException($"{NewPath} could not be made. The Console says more.");
                return AssetDatabase.LoadMainAssetAtPath(NewPath);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        static Object Copy(string from, string to, List<string> files, List<string> folders)
        {
            Save(from);   // the file is copied, not what is only in the memory yet
            MakeFolder(Path.GetDirectoryName(to).Replace('\\', '/'), folders);
            files.Add(to);
            if (!copyFile(from, to) || !(AssetDatabase.LoadMainAssetAtPath(to) is { } made)) throw new IOException($"{to} could not be made. The Console says more.");
            return made;
        }

        static void Save(string path) => AssetDatabase.SaveAssetIfDirty(AssetDatabase.GUIDFromAssetPath(path));

        static void MakeFolder(string path, List<string> made)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int cut = path.LastIndexOf('/');
            MakeFolder(path.Substring(0, cut), made);
            AssetDatabase.CreateFolder(path.Substring(0, cut), path.Substring(cut + 1));
            made.Add(path);
        }

        // Every object of a file with the one that stands for it in the copy.
        static void Pair(Object from, Object to, Dictionary<Object, Object> twins)
        {
            if (from is GameObject body)
            {
                Transform[] a = body.GetComponentsInChildren<Transform>(true), b = ((GameObject)to).GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < a.Length; i++)
                {
                    twins[a[i].gameObject] = b[i].gameObject;
                    Component[] ones = a[i].GetComponents<Component>(), others = b[i].GetComponents<Component>();
                    for (int k = 0; k < ones.Length; k++) if (ones[k]) twins[ones[k]] = others[k];
                }
                return;
            }
            var ids = Objects(to).ToDictionary(Id);
            foreach (var one in Objects(from)) if (ids.TryGetValue(Id(one), out var other)) twins[one] = other;

            static IEnumerable<Object> Objects(Object main) => AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(main)).Where(o => o);
            static long Id(Object of) => AssetDatabase.TryGetGUIDAndLocalFileIdentifier(of, out string _, out long id) ? id : 0;
        }

        // The copies refer to each other, no longer to what they are copies of.
        static void Point(Object copy, Dictionary<Object, Object> twins)
        {
            foreach (var holder in CatalogGraph.Holders(copy).ToList())
                CatalogGraph.References(holder, field =>
                {
                    if (!twins.TryGetValue(field.objectReferenceValue, out var twin)) return false;
                    field.objectReferenceValue = twin;
                    return true;
                });
            Save(AssetDatabase.GetAssetPath(copy));
        }
        #endregion

        static string FolderOf(Object asset) => Path.GetDirectoryName(AssetDatabase.GetAssetPath(asset)).Replace('\\', '/');

        /// <summary>The prefab that a variant is based on; null for one that is none.</summary>
        internal static GameObject BaseOf(GameObject prefab) => PrefabUtility.GetPrefabAssetType(prefab) == PrefabAssetType.Variant ? PrefabUtility.GetCorrespondingObjectFromSource(prefab) : null;

        static bool IsBase(GameObject prefab)
        {
            string path = AssetDatabase.GetAssetPath(prefab);
            return AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath)
                .Any(p => p != path && AssetDatabase.GetDependencies(p, false).Contains(path) && AssetDatabase.LoadAssetAtPath<GameObject>(p) is { } other && BaseOf(other) == prefab);
        }
    }
}

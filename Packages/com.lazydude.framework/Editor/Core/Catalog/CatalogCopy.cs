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
        /// <summary>A file that the other entry leads to. Its users are the others that use it as well; empty when only that entry does.</summary>
        public sealed class Part : CatalogFile
        {
            /// <summary>How many files lead to it, for its place in the list.</summary>
            public int Depth { get; internal set; }
            /// <summary>It is an entry of a list itself, which is never copied along.</summary>
            public bool IsEntry { get; internal set; }
            /// <summary>The new entry gets one of its own; otherwise it uses the same.</summary>
            public bool On { get; internal set; }
            internal bool named;
        }

        readonly Dictionary<Object, Part> parts = new Dictionary<Object, Part>();
        readonly CatalogGraph graph;
        readonly Type type;
        readonly string home;

        /// <summary>Like an entry, by the asset or the root of the prefab.</summary>
        public CatalogCopy(CatalogGraph graph, Object like)
        {
            (this.graph, Like, home) = (graph, like, CatalogFile.FolderOf(like));
            foreach (var (asset, depth, _) in graph.From(like, true))
            {
                var users = graph.UsersOf(asset, like).Select(u => u.catalog.Name(u.entry)).ToList();
                bool isEntry = graph.IsEntry(asset);
                parts[asset] = new Part { Asset = asset, Depth = depth, Users = users, IsEntry = isEntry, On = !isEntry && users.Count == 0 };
            }
            Settle();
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
                    part.Folder = names.Folder(CatalogFile.FolderOf(part.Asset));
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
            Settle();
        }

        // Only what the new one leads to by files of its own can be its own.
        void Settle()
        {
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
        public string ProblemOf(Part part) => part.On ? part.ProblemBeside(parts.Values.Where(p => p.On && p != part).Select(p => p.NewPath).Append(NewPath)) : null;

        /// <summary>It can be made.</summary>
        public bool IsRight => Problem == null && parts.Values.All(p => ProblemOf(p) == null);

        /// <summary>What becomes of the prefab, in a sentence; null when the entry is none.</summary>
        public string Prefab => !(Like is GameObject prefab) ? null
            : CatalogTwins.BaseOf(prefab) is { } parent ? $"It becomes a variant of {parent.name}, like {prefab.name}: what it does not say itself comes from there."
            : IsBase(prefab) ? $"It becomes a variant of {prefab.name}, as others are: what it does not say itself comes from there."
            : "It becomes a prefab of its own.";
        #endregion

        #region Making it
        /// <summary>Makes the files. When one cannot be made, those that were made are taken away again and it throws.</summary>
        /// <returns>The new asset, or the root of the new prefab.</returns>
        public Object Make()
        {
            if (!IsRight) throw new InvalidOperationException("Not every file can have its name.");
            var twins = new CatalogTwins();
            try
            {
                var made = Like ? MakeLike(twins) : MakeEmpty(twins);
                foreach (var part in parts.Values.Where(p => p.On)) twins.Copy(part.Asset, part.NewPath);
                twins.Connect();
                return made;
            }
            catch
            {
                twins.TakeBack();
                throw;
            }
        }

        Object MakeEmpty(CatalogTwins twins) => twins.Make(null, NewPath, () => { AssetDatabase.CreateAsset(ScriptableObject.CreateInstance(type), NewPath); return true; });

        Object MakeLike(CatalogTwins twins)
        {
            if (!(Like is GameObject prefab) || CatalogTwins.BaseOf(prefab) || !IsBase(prefab)) return twins.Copy(Like, NewPath);
            CatalogTwins.Save(Like);
            return twins.Make(Like, NewPath, () =>
            {
                // In a scene that nobody sees, so that none that is open has changed.
                var scene = EditorSceneManager.NewPreviewScene();
                try
                {
                    PrefabUtility.SaveAsPrefabAsset((GameObject)PrefabUtility.InstantiatePrefab(prefab, scene), NewPath, out bool saved);
                    return saved;
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            });
        }
        #endregion

        static bool IsBase(GameObject prefab) => CatalogTwins.VariantsOf(prefab).Any();
    }
}

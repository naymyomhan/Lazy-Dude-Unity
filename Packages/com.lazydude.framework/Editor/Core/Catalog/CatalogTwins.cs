using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LazyDude.EditorTools
{
    /// <summary>A file that is going to be copied, and what the copy is called.</summary>
    class CatalogFile
    {
        public Object Asset { get; internal set; }
        /// <summary>Names of the others that use it as well.</summary>
        public IReadOnlyList<string> Users { get; internal set; } = Array.Empty<string>();
        public string Folder { get; internal set; }
        public string Name { get; internal set; }
        internal string Extension => Path.GetExtension(AssetDatabase.GetAssetPath(Asset));
        internal string NewPath => $"{Folder}/{Name}{Extension}";

        /// <summary>Why the copy cannot have its name, beside the other new files; null when it can.</summary>
        internal string ProblemBeside(IEnumerable<string> others) => CatalogNames.Problem(Folder, Name, Extension)
            ?? (others.Contains(NewPath, StringComparer.OrdinalIgnoreCase) ? "Two of them would have that name." : null);

        internal static string FolderOf(Object asset) => FolderOf(AssetDatabase.GetAssetPath(asset));
        internal static string FolderOf(string path) => Path.GetDirectoryName(path).Replace('\\', '/');
    }

    /// <summary>
    /// New files, each with the one that it stands for: whoever refers to an old one can be made to refer to the new one.
    /// </summary>
    sealed class CatalogTwins
    {
        /// <summary>Copies a file; another one in a test.</summary>
        internal static Func<string, string, bool> copyFile = AssetDatabase.CopyAsset;

        readonly Dictionary<Object, Object> twins = new Dictionary<Object, Object>();
        readonly List<string> files = new List<string>(), folders = new List<string>();
        readonly List<Object> made = new List<Object>();

        /// <summary>The new ones.</summary>
        public IReadOnlyList<Object> Made => made;
        /// <summary>What stands for an object; null when it was not copied.</summary>
        public Object Of(Object old) => twins.TryGetValue(old, out var twin) ? twin : null;

        #region Making files
        /// <summary>Copies a file.</summary>
        public Object Copy(Object of, string to)
        {
            string from = AssetDatabase.GetAssetPath(of);
            Save(of);   // the file is copied, not what is only in the memory yet
            return Make(of, to, () => copyFile(from, to));
        }

        /// <summary>Makes a file in a way of its own.</summary>
        /// <param name="of">What it stands for; null for a file that is new altogether.</param>
        /// <param name="to">Its path. The folder is made when there is none.</param>
        /// <param name="how">False when it did not work.</param>
        public Object Make(Object of, string to, Func<bool> how)
        {
            MakeFolder(CatalogFile.FolderOf(to));
            files.Add(to);
            if (!how() || !(AssetDatabase.LoadMainAssetAtPath(to) is { } one)) throw new IOException($"{to} could not be made. The Console says more.");
            if (of) Pair(of, one);
            made.Add(one);
            return one;
        }

        void MakeFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int cut = path.LastIndexOf('/');
            MakeFolder(path.Substring(0, cut));
            AssetDatabase.CreateFolder(path.Substring(0, cut), path.Substring(cut + 1));
            folders.Add(path);
        }

        /// <summary>Removes everything that was made.</summary>
        public void TakeBack()
        {
            AssetDatabase.DeleteAssets(files.ToArray(), new List<string>());
            for (int i = folders.Count - 1; i >= 0; i--) AssetDatabase.DeleteAsset(folders[i]);
        }

        // Every object of a file with the one that stands for it in the copy.
        void Pair(Object from, Object to)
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
        #endregion

        #region Referring to them
        /// <summary>The new files refer to each other, no longer to what they stand for.</summary>
        public void Connect()
        {
            foreach (var one in made) Point(one, false);
            // One that the others are based on comes first: then they take over from it what they need, and own only the rest.
            foreach (var one in made.OrderBy(Generation)) if (Inherit(one)) { Point(one, false); foreach (var holder in CatalogGraph.Holders(one)) Undo.ClearUndo(holder); }
            foreach (var one in made) Save(one);
        }

        /// <summary>
        /// A file that exists refers to the new ones as well. This can be undone. Whoever is a variant of it keeps what it has.
        /// </summary>
        public void Point(Object main)
        {
            var kept = main is GameObject prefab ? Keep(prefab) : null;
            Inherit(main);
            Point(main, true);
            Save(main);   // the variants of a prefab only follow when it is saved, and only what differs can be kept
            if (kept != null) GiveBack(kept);
        }

        void Point(Object main, bool undo)
        {
            foreach (var holder in CatalogGraph.Holders(main).ToList())
                CatalogGraph.References(holder, field =>
                {
                    if (!twins.TryGetValue(field.objectReferenceValue, out var twin)) return false;
                    field.objectReferenceValue = twin;
                    return true;
                }, undo);
        }

        // What it only takes over can only refer to a new one when it is its own.
        bool Inherit(Object main)
        {
            bool any = false;
            foreach (var holder in CatalogGraph.Holders(main).ToList())
                if (CatalogInheritance.Of(holder) is { } kind)
                    foreach (var asset in kind.Taken(holder).Where(a => a && twins.ContainsKey(a)).Distinct().ToList()) { kind.MakeOwn(holder, asset); any = true; }
            return any;
        }

        static int Generation(Object one)
        {
            int above = 0;
            var met = new HashSet<Object>();
            for (var at = one; at && met.Add(at) && CatalogInheritance.Of(at) is { } kind; at = kind.Base(at)) above++;
            return above;
        }

        /// <summary>A variant, and where it refers to something that now has a twin.</summary>
        sealed class Kept
        {
            public GameObject variant;
            public readonly List<(Object holder, string path, Object value)> fields = new List<(Object, string, Object)>();
            public List<Kept> below;
        }

        List<Kept> Keep(GameObject prefab)
        {
            var all = new List<Kept>();
            foreach (var variant in VariantsOf(prefab).ToList())
            {
                var kept = new Kept { variant = variant, below = Keep(variant) };
                foreach (var holder in CatalogGraph.Holders(variant))
                    CatalogGraph.References(holder, field =>
                    {
                        if (twins.ContainsKey(field.objectReferenceValue)) kept.fields.Add((holder, field.propertyPath, field.objectReferenceValue));
                        return false;
                    });
                all.Add(kept);
            }
            return all;
        }

        static void GiveBack(List<Kept> all)
        {
            foreach (var kept in all)
            {
                foreach (var some in kept.fields.GroupBy(f => f.holder))
                {
                    using var data = new SerializedObject(some.Key);
                    foreach (var (_, path, value) in some) if (data.FindProperty(path) is { } field && field.objectReferenceValue != value) field.objectReferenceValue = value;
                    data.ApplyModifiedProperties();
                }
                Save(kept.variant);
                GiveBack(kept.below);
            }
        }
        #endregion

        internal static void Save(Object main) => AssetDatabase.SaveAssetIfDirty(AssetDatabase.GUIDFromAssetPath(AssetDatabase.GetAssetPath(main)));

        /// <summary>The prefab that a variant is based on; null for one that is none.</summary>
        internal static GameObject BaseOf(GameObject prefab) => PrefabUtility.GetPrefabAssetType(prefab) == PrefabAssetType.Variant ? PrefabUtility.GetCorrespondingObjectFromSource(prefab) : null;

        /// <summary>The prefabs that are variants of this one itself.</summary>
        internal static IEnumerable<GameObject> VariantsOf(GameObject prefab)
        {
            string path = AssetDatabase.GetAssetPath(prefab);
            return AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath).Where(p => p != path && AssetDatabase.GetDependencies(p, false).Contains(path))
                .Select(AssetDatabase.LoadAssetAtPath<GameObject>).Where(p => p && BaseOf(p) == prefab);
        }
    }
}

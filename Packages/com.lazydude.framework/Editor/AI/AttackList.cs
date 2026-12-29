using System;
using System.Collections.Generic;
using System.Linq;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LazyDude.AI.EditorTools
{
    /// <summary>
    /// Attacks that are done one after another, without a moveset, such as those of a weapon: a list of an asset or of a
    /// component. Variants of a prefab follow it, except for those that have a list of their own.
    /// </summary>
    sealed class AttackList
    {
        readonly Object holder;
        readonly string path;

        /// <param name="holder">The asset or the component.</param>
        /// <param name="path">Path of the property that holds the list.</param>
        public AttackList(Object holder, string path)
        {
            (this.holder, this.path) = (holder, path);
            using var data = new SerializedObject(holder);
            if (data.FindProperty(path) is not { isArray: true } list) throw new ArgumentException($"{holder.GetType().Name} has no list '{path}'.");
            Title = list.displayName;
        }

        /// <summary>Its name in the Inspector.</summary>
        public string Title { get; }
        /// <summary>The attacks in their order.</summary>
        public IReadOnlyList<Object> Attacks => Read(holder);
        /// <summary>The file that it is in.</summary>
        public Object Main => CatalogGraph.Main(holder);
        /// <summary>The prefabs that take it over, and so get what is new in it.</summary>
        public IReadOnlyList<Object> Followers => Below(holder, false).Select(v => CatalogGraph.Main(v.holder)).ToList();
        /// <summary>The files that are written when it changes.</summary>
        public IReadOnlyList<Object> Files => Kept.Select(CatalogGraph.Main).Prepend(Main).ToList();

        // What a variant has of its own is kept by its place in the list, so it would slip when that of its base changes.
        List<Object> Kept => Below(holder, true).Where(v => v.isOwn).Select(v => v.holder).ToList();

        /// <summary>Changes the list, which can be undone.</summary>
        public void Set(IEnumerable<Object> attacks)
        {
            var kept = Kept.Select(v => (v, Read(v))).ToList();
            Write(holder, attacks.ToList());
            foreach (var (variant, own) in kept) Write(variant, own);
        }

        /// <summary>The list with one more behind another one.</summary>
        public IEnumerable<Object> With(Object more, Object behind)
        {
            var all = Attacks.ToList();
            all.Insert(all.IndexOf(behind) + 1, more);
            return all;
        }

        List<Object> Read(Object from)
        {
            using var data = new SerializedObject(from);
            var list = data.FindProperty(path);
            return Enumerable.Range(0, list.arraySize).Select(i => list.GetArrayElementAtIndex(i).objectReferenceValue).ToList();
        }

        void Write(Object to, List<Object> attacks)
        {
            using (var data = new SerializedObject(to))
            {
                var list = data.FindProperty(path);
                list.arraySize = attacks.Count;
                for (int i = 0; i < attacks.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = attacks[i];
                data.ApplyModifiedProperties();
            }
            CatalogTwins.Save(CatalogGraph.Main(to));   // the variants of a prefab only follow when it is saved
        }

        // The same component in the prefabs that are based on this one, each before those that are based on it.
        IEnumerable<(Object holder, bool isOwn)> Below(Object of, bool belowThoseWithTheirOwn)
        {
            if (of is not Component part) yield break;
            foreach (var variant in CatalogTwins.VariantsOf(part.transform.root.gameObject))
                foreach (var its in variant.GetComponentsInChildren(part.GetType(), true).Where(c => PrefabUtility.GetCorrespondingObjectFromSource(c) == part))
                {
                    bool isOwn = PrefabUtility.GetPropertyModifications(variant).Any(m => m.target == part && m.propertyPath.StartsWith(path + "."));
                    if (isOwn && !belowThoseWithTheirOwn) continue;
                    yield return (its, isOwn);
                    foreach (var further in Below(its, belowThoseWithTheirOwn)) yield return further;
                }
        }
    }
}

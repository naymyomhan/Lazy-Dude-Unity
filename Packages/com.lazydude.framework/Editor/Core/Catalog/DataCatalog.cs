using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

[assembly: InternalsVisibleTo("LazyDude.Tests")]
[assembly: InternalsVisibleTo("LazyDude.AI.Editor")]
[assembly: InternalsVisibleTo("LazyDude.Animation.Editor")]

namespace LazyDude.EditorTools
{
    /// <summary>
    /// One list of the Data Catalog window: all things of one kind, such as enemies or weapons, each with a page of everything
    /// that belongs to it. Derive from <see cref="DataCatalog{T}"/> in an editor assembly; it is found by itself.
    /// </summary>
    public abstract class DataCatalog
    {
        /// <summary>Name of the list.</summary>
        public virtual string Title => ObjectNames.NicifyVariableName(EntryType.Name);
        /// <summary>Lists with a lower number come first.</summary>
        public virtual int Order => 0;
        /// <summary>New entries can be made and old ones deleted in the window. False for a list of something that there is only one of.</summary>
        public virtual bool Grows => true;
        /// <summary>An asset, or a component on the root of a prefab.</summary>
        public abstract Type EntryType { get; }

        /// <summary>All entries of the project, by name.</summary>
        internal List<Object> Entries()
        {
            bool prefabs = typeof(Component).IsAssignableFrom(EntryType);
            return AssetDatabase.FindAssets(prefabs ? "t:Prefab" : "t:" + EntryType.Name, new[] { "Assets" }).Distinct().Select(AssetDatabase.GUIDToAssetPath)
                .Select(path => !prefabs ? AssetDatabase.LoadAssetAtPath(path, EntryType) : AssetDatabase.LoadAssetAtPath<GameObject>(path) is { } root && root.TryGetComponent(EntryType, out var part) ? part : null)
                .Where(entry => entry && Has(entry)).OrderBy(Name, StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <summary>It is one of the list: the asset, or the component on the root of a prefab.</summary>
        internal bool IsEntry(Object asset) => EntryType.IsInstanceOfType(asset) && AssetDatabase.GetAssetPath(asset).StartsWith("Assets/")
            && (asset is Component part ? part.transform.parent == null && part.GetComponent(EntryType) == part : AssetDatabase.IsMainAsset(asset)) && Has(asset);

        /// <summary>It stands in a scene. There it may refer to other assets than its prefab does.</summary>
        internal bool IsPlaced(Object one) => one is Component && EntryType.IsInstanceOfType(one) && !EditorUtility.IsPersistent(one) && Has(one);

        /// <summary>Its name in the list.</summary>
        internal abstract string Name(Object entry);
        internal abstract bool Has(Object entry);
        internal abstract void Fill(CatalogPage page);
        internal abstract void FillAll(CatalogPage page, IReadOnlyList<Object> entries);
        /// <summary>The bars of one entry.</summary>
        internal abstract CatalogMeasures MeasureOf(Object entry);

        /// <summary>All lists of the project, in their order.</summary>
        internal static List<DataCatalog> All() => TypeCache.GetTypesDerivedFrom<DataCatalog>()
            .Where(t => !t.IsAbstract && !t.ContainsGenericParameters && !t.IsNested && t.GetConstructor(Type.EmptyTypes) != null)
            .Select(t => (DataCatalog)Activator.CreateInstance(t)).OrderBy(c => c.Order).ThenBy(c => c.Title, StringComparer.Ordinal).ToList();
    }

    /// <summary>
    /// One list of the Data Catalog window. An entry is an asset, also one of a derived class, or a component on the root of a
    /// prefab. The class has a constructor without parameters and is not inside another class.
    /// </summary>
    public abstract class DataCatalog<T> : DataCatalog where T : Object
    {
        /// <inheritdoc/>
        public sealed override Type EntryType => typeof(T);

        /// <summary>Says what is on the page of an entry. It is asked again after every change, so it only reads.</summary>
        protected abstract void Describe(CatalogPage page, T entry);
        /// <summary>Says what is on the page about all entries together, to compare them. Nothing: there is no such page.</summary>
        protected virtual void DescribeAll(CatalogPage page, IReadOnlyList<T> entries) { }
        /// <summary>Gives the few numbers that say at first sight what one is like, such as its health. The page shows them as bars beside its picture, on the scale of all entries.</summary>
        protected virtual void Measure(CatalogMeasures measures, T entry) { }
        /// <summary>False leaves an entry out of the list.</summary>
        protected virtual bool Shows(T entry) => true;
        /// <summary>Its name in the list.</summary>
        protected virtual string NameOf(T entry) => entry.name;

        internal override string Name(Object entry) => NameOf((T)entry);
        internal override bool Has(Object entry) => Shows((T)entry);
        internal override void Fill(CatalogPage page) => Describe(page, (T)page.Entry);
        internal override CatalogMeasures MeasureOf(Object entry)
        {
            var measures = new CatalogMeasures();
            try { Measure(measures, (T)entry); }
            catch (Exception e) { Debug.LogException(e, entry); }   // one that is not finished yet
            return measures;
        }
        internal override void FillAll(CatalogPage page, IReadOnlyList<Object> entries) => DescribeAll(page, entries.Cast<T>().ToList());
    }
}

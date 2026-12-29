using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using Object = UnityEngine.Object;

namespace LazyDude.EditorTools
{
    /// <summary>
    /// A kind of asset that can be based on another one and takes over from it what it does not say itself, such as a moveset.
    /// The Data Catalog asks it what an asset really uses, and lets it have a part of its own instead of a copy of all that it
    /// is based on. Derive from <see cref="CatalogInheritance{T}"/> in an editor assembly; it is found by itself. A variant of
    /// a prefab needs none.
    /// </summary>
    public abstract class CatalogInheritance
    {
        internal abstract Type HeirType { get; }
        internal abstract Object Base(Object heir);
        internal abstract IEnumerable<Object> Taken(Object heir);
        internal abstract void MakeOwn(Object heir, Object asset);

        /// <summary>That of an object; null when its kind takes nothing over.</summary>
        internal static CatalogInheritance Of(Object heir) => Kinds.All.FirstOrDefault(k => k.HeirType.IsInstanceOfType(heir));

        static class Kinds
        {
            internal static readonly CatalogInheritance[] All = TypeCache.GetTypesDerivedFrom<CatalogInheritance>().Where(t => !t.IsAbstract && !t.ContainsGenericParameters).Select(t => (CatalogInheritance)Activator.CreateInstance(t)).ToArray();
        }
    }

    /// <summary>How assets of one class take things over from each other. It needs a constructor without parameters.</summary>
    public abstract class CatalogInheritance<T> : CatalogInheritance where T : Object
    {
        /// <summary>What it is based on; null when on nothing.</summary>
        protected abstract T BaseOf(T heir);
        /// <summary>The assets that are named in what it takes over, from however far above; not those that it names itself.</summary>
        protected abstract IEnumerable<Object> Takes(T heir);
        /// <summary>
        /// Gives it a copy of every part that it takes over and that names the asset. What it is based on stays as it is. The
        /// change can be undone.
        /// </summary>
        protected abstract void Own(T heir, Object asset);

        internal sealed override Type HeirType => typeof(T);
        internal sealed override Object Base(Object heir) => BaseOf((T)heir);
        internal sealed override IEnumerable<Object> Taken(Object heir) => Takes((T)heir);
        internal sealed override void MakeOwn(Object heir, Object asset) => Own((T)heir, asset);
    }
}

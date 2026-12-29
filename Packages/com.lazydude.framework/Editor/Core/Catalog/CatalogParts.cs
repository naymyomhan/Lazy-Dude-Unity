using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using Object = UnityEngine.Object;

namespace LazyDude.EditorTools
{
    /// <summary>
    /// Something that belongs to an asset, but lies in a file with that of others, such as the sections of an attack in a
    /// montage. A copy of the asset gets a copy of it, or changing it there would change it for the others as well. Derived
    /// classes are found by themselves.
    /// </summary>
    abstract class CatalogParts
    {
        internal static readonly CatalogParts[] All = TypeCache.GetTypesDerivedFrom<CatalogParts>().Where(t => !t.IsAbstract).Select(t => (CatalogParts)Activator.CreateInstance(t)).ToArray();

        /// <summary>What there is to do when an entry gets files of its own; null for nothing.</summary>
        internal abstract Work Plan(CatalogGraph graph, CatalogOwn own);

        internal abstract class Work
        {
            /// <summary>What is made, in one sentence.</summary>
            public abstract string Says { get; }
            /// <summary>The files that exist already and are changed with it.</summary>
            public abstract IEnumerable<Object> Changes { get; }
            /// <summary>Does it, inside of the step of Undo. The copies exist, and refer to each other.</summary>
            public abstract void Make(CatalogTwins twins);
        }
    }
}

using System;
using System.Linq;
using UnityEditor;
using Object = UnityEngine.Object;

namespace LazyDude.EditorTools
{
    /// <summary>
    /// Knows what speaks against a kind of thing in an asset, for example that the character it belongs to cannot do it. The
    /// menus show that and do not offer it. Derived classes are found by themselves.
    /// </summary>
    abstract class PartGate
    {
        static PartGate[] all;

        /// <summary>What speaks against each class in this asset, in a few words, or empty. Ask it when a menu opens: it may look at much.</summary>
        internal static Func<Type, string> For(Object asset)
        {
            all ??= TypeCache.GetTypesDerivedFrom<PartGate>().Where(t => !t.IsAbstract).Select(t => (PartGate)Activator.CreateInstance(t)).ToArray();
            return all.Select(g => g.Of(asset)).FirstOrDefault(g => g != null) ?? (_ => "");
        }

        /// <summary>Null when it knows nothing about such an asset.</summary>
        internal abstract Func<Type, string> Of(Object asset);
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LazyDude.EditorTools
{
    /// <summary>
    /// What the entries of the Data Catalog are made of: the assets that each of them leads to, followed along the values that it
    /// really has. Its file would not tell: that of a prefab variant names its base, and so everything of the base that the
    /// variant no longer uses. Another entry is a border: what a weapon is made of does not belong to those who carry it.
    /// </summary>
    sealed class CatalogGraph
    {
        // Lists of these hold no asset; without them the long ones of a mesh or a curve would be walked through.
        static readonly HashSet<string> Plain = new HashSet<string> { "int", "unsigned int", "float", "double", "bool", "char", "string", "UInt8", "SInt8", "UInt16", "SInt16", "UInt64", "SInt64", "Vector2f", "Vector3f", "Vector4f", "Quaternionf", "ColorRGBA", "PPtr<Transform>", "PPtr<$Transform>" };
        // Where a prefab comes from and what an object belongs to is not what it uses.
        static readonly HashSet<string> Inner = new HashSet<string> { "m_Script", "m_CorrespondingSourceObject", "m_PrefabInstance", "m_PrefabAsset", "m_GameObject", "m_Father" };

        readonly Dictionary<Object, List<Object>> leads = new Dictionary<Object, List<Object>>();
        readonly Dictionary<Object, List<(DataCatalog catalog, Object entry)>> users = new Dictionary<Object, List<(DataCatalog, Object)>>();
        readonly HashSet<Object> entries;

        public CatalogGraph(IEnumerable<DataCatalog> catalogs)
        {
            var all = catalogs.SelectMany(c => c.Entries().Select(e => (catalog: c, entry: e, main: Main(e)))).ToList();
            entries = all.Select(e => e.main).ToHashSet();
            // One that is in two lists is still one.
            foreach (var (catalog, entry, main) in all.GroupBy(e => e.main).Select(g => g.First()))
                foreach (var (asset, _) in From(main))
                {
                    if (!users.TryGetValue(asset, out var some)) users[asset] = some = new List<(DataCatalog, Object)>();
                    some.Add((catalog, entry));
                }
        }

        /// <summary>It is in a list itself.</summary>
        public bool IsEntry(Object main) => entries.Contains(main);

        /// <summary>The entries that lead to an asset, except for that one.</summary>
        public IEnumerable<(DataCatalog catalog, Object entry)> UsersOf(Object asset, Object except)
            => users.TryGetValue(asset, out var some) ? some.Where(u => Main(u.entry) != except) : Enumerable.Empty<(DataCatalog, Object)>();

        /// <summary>
        /// All assets that something leads to, each once and below the one that leads to it on the shortest way.
        /// </summary>
        public List<(Object asset, int depth)> From(Object main)
        {
            var below = new Dictionary<Object, List<Object>> { [main] = new List<Object>() };
            var next = new Queue<Object>();
            next.Enqueue(main);
            while (next.Count > 0)
            {
                var at = next.Dequeue();
                foreach (var asset in LeadsTo(at))
                {
                    if (below.ContainsKey(asset)) continue;
                    below[asset] = new List<Object>();
                    below[at].Add(asset);
                    if (!IsEntry(asset)) next.Enqueue(asset);
                }
            }
            var found = new List<(Object, int)>();
            void Take(Object at, int depth) { foreach (var asset in below[at]) { found.Add((asset, depth)); Take(asset, depth + 1); } }
            Take(main, 0);
            return found;
        }

        /// <summary>The data assets that an asset refers to itself.</summary>
        public IReadOnlyList<Object> LeadsTo(Object main)
        {
            if (leads.TryGetValue(main, out var known)) return known;
            var found = leads[main] = new List<Object>();
            foreach (var holder in Holders(main))
                References(holder, field =>
                {
                    var to = field.objectReferenceValue;
                    if (!(to is ScriptableObject || to is Material || to is GameObject || to is Component)) return false;
                    if (main is GameObject own && (to is Component part ? part.transform.root : to is GameObject body ? body.transform.root : null) == own.transform) return false;
                    var asset = Main(to);
                    if (asset && asset != main && IsData(asset) && !found.Contains(asset)) found.Add(asset);
                    return false;
                });
            return found;
        }

        /// <summary>
        /// An asset that a game is tuned with, so that it can be copied for one entry. Models, clips, pictures, sounds and what
        /// Unity itself makes, such as a font, are never copied.
        /// </summary>
        public static bool IsData(Object main)
        {
            if (!AssetDatabase.GetAssetPath(main).StartsWith("Assets/")) return false;
            if (main is GameObject) return PrefabUtility.GetPrefabAssetType(main) != PrefabAssetType.Model;
            return main is Material ? AssetDatabase.IsMainAsset(main) && AssetDatabase.GetAssetPath(main).EndsWith(".mat", StringComparison.OrdinalIgnoreCase)
                : main is ScriptableObject && !main.GetType().Assembly.GetName().Name.StartsWith("Unity");
        }

        /// <summary>The file that an object is in, as the object that stands for it: of a prefab its root.</summary>
        public static Object Main(Object of) => of is Component part ? part.transform.root.gameObject : of is GameObject body ? body.transform.root.gameObject
            : AssetDatabase.IsMainAsset(of) ? of : AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GetAssetPath(of));

        /// <summary>The objects in a file that may refer to others.</summary>
        public static IEnumerable<Object> Holders(Object main) => main is GameObject root
            ? root.GetComponentsInChildren<Component>(true).Where(c => c && !(c is Transform))
            : AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(main)).Where(a => a is ScriptableObject || a is Material);

        /// <summary>
        /// Goes through all references of an object that are not empty, also those inside of lists and of classes that are chosen.
        /// </summary>
        /// <param name="each">True when it has changed the reference.</param>
        /// <returns>True when one was changed; it is written into the object then, without a step of Undo.</returns>
        public static bool References(Object holder, Func<SerializedProperty, bool> each)
        {
            using var data = new SerializedObject(holder);
            var met = new HashSet<long>();   // a class that is chosen may be named twice, also by itself
            var field = data.GetIterator();
            bool changed = false;
            for (bool inside = true; field.Next(inside);)
            {
                inside = field.propertyType switch
                {
                    SerializedPropertyType.Generic => !field.isArray || !Plain.Contains(field.arrayElementType),
                    SerializedPropertyType.ManagedReference => met.Add(field.managedReferenceId),
                    _ => false
                };
                if (field.propertyType == SerializedPropertyType.ObjectReference && !Inner.Contains(field.name) && field.objectReferenceValue) changed |= each(field);
            }
            return changed && data.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}

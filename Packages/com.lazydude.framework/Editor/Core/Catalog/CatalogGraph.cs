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
    /// variant no longer uses. Another entry is a border: what a weapon is made of does not belong to those who carry it. And of
    /// an asset that others are based on, those use what they take over, not everything that it has.
    /// </summary>
    sealed class CatalogGraph
    {
        // Lists of these hold no asset; without them the long ones of a mesh or a curve would be walked through.
        static readonly HashSet<string> Plain = new HashSet<string> { "int", "unsigned int", "float", "double", "bool", "char", "string", "UInt8", "SInt8", "UInt16", "SInt16", "UInt64", "SInt64", "Vector2f", "Vector3f", "Vector4f", "Quaternionf", "ColorRGBA", "PPtr<Transform>", "PPtr<$Transform>" };
        // Where a prefab comes from and what an object belongs to is not what it uses.
        static readonly HashSet<string> Inner = new HashSet<string> { "m_Script", "m_CorrespondingSourceObject", "m_PrefabInstance", "m_PrefabAsset", "m_GameObject", "m_Father" };

        readonly Dictionary<Object, List<Object>> names = new Dictionary<Object, List<Object>>(), leads = new Dictionary<Object, List<Object>>();
        readonly Dictionary<Object, List<(DataCatalog catalog, Object entry)>> users = new Dictionary<Object, List<(DataCatalog, Object)>>();
        // One that is in two lists is still one.
        readonly Dictionary<Object, (DataCatalog catalog, Object entry)> entries;

        public CatalogGraph(IEnumerable<DataCatalog> catalogs) : this(EntriesOf(catalogs)) { foreach (var _ in LookThrough()) { } }

        CatalogGraph(Dictionary<Object, (DataCatalog, Object)> entries) => this.entries = entries;

        static Dictionary<Object, (DataCatalog, Object)> EntriesOf(IEnumerable<DataCatalog> catalogs)
            => catalogs.SelectMany(c => c.Entries().Select(e => (catalog: c, entry: e))).GroupBy(e => Main(e.entry)).ToDictionary(g => g.Key, g => g.First());

        /// <summary>Makes one in small steps, so that the editor stays usable. The last one that it gives is ready, the others are null.</summary>
        public static IEnumerable<CatalogGraph> InSteps(IEnumerable<DataCatalog> catalogs)
        {
            var graph = new CatalogGraph(EntriesOf(catalogs));
            foreach (var _ in graph.LookThrough()) yield return null;
            yield return graph;
        }

        IEnumerable<bool> LookThrough()
        {
            foreach (var (main, who) in entries)
            {
                if (!main) continue;
                // To read the files is what takes time; each is read once.
                var near = new List<Object> { main };
                for (int i = 0; i < near.Count; i++)
                {
                    if (i > 0 && IsEntry(near[i])) continue;
                    if (!leads.ContainsKey(near[i])) { LeadsTo(near[i]); yield return true; }
                    foreach (var next in LeadsTo(near[i])) if (!near.Contains(next)) near.Add(next);
                }
                foreach (var (asset, _, _) in From(main))
                {
                    if (!users.TryGetValue(asset, out var some)) users[asset] = some = new List<(DataCatalog, Object)>();
                    some.Add(who);
                }
                yield return true;
            }
        }

        /// <summary>It is in a list itself.</summary>
        public bool IsEntry(Object main) => entries.ContainsKey(main);

        /// <summary>The page of an asset; null when it is in no list.</summary>
        public (DataCatalog catalog, Object entry)? EntryOf(Object main) => entries.TryGetValue(main, out var found) ? found : null;

        /// <summary>The entries that lead to an asset, except for that one.</summary>
        public IEnumerable<(DataCatalog catalog, Object entry)> UsersOf(Object asset, Object except)
            => users.TryGetValue(asset, out var some) ? some.Where(u => u.entry && Main(u.entry) != except) : Enumerable.Empty<(DataCatalog, Object)>();

        /// <summary>
        /// All assets that something leads to, each once and below the one that leads to it on the shortest way.
        /// </summary>
        /// <param name="main">Where it begins.</param>
        /// <param name="all">Also what is only used by an asset that another one is based on, and not taken over from it.</param>
        /// <returns>With whether it is only there because another one is based on it.</returns>
        public List<(Object asset, int depth, bool isBase)> From(Object main, bool all = false)
        {
            var below = new Dictionary<Object, List<Object>> { [main] = new List<Object>() };
            var next = new Queue<(Object asset, bool isBase)>();
            var bases = new HashSet<Object>();
            next.Enqueue((main, false));
            while (next.Count > 0)
            {
                var (at, atBase) = next.Dequeue();
                var above = all ? new List<Object>() : BasesOf(at);
                foreach (var asset in atBase ? above : LeadsTo(at))
                {
                    if (!asset) continue;   // deleted since it was looked through
                    bool isBase = above.Contains(asset);
                    if (!below.ContainsKey(asset))
                    {
                        below[asset] = new List<Object>();
                        below[at].Add(asset);
                        if (isBase) bases.Add(asset);
                    }
                    else if (isBase || !bases.Remove(asset)) continue;
                    if (!IsEntry(asset)) next.Enqueue((asset, isBase));
                }
            }
            var found = new List<(Object, int, bool)>();
            void Take(Object at, int depth) { foreach (var asset in below[at]) { found.Add((asset, depth, bases.Contains(asset))); Take(asset, depth + 1); } }
            Take(main, 0);
            return found;
        }

        /// <summary>The data assets that an asset uses: those that it names, and those in what it takes over from another one.</summary>
        public IReadOnlyList<Object> LeadsTo(Object main)
        {
            if (leads.TryGetValue(main, out var known)) return known;
            var found = leads[main] = new List<Object>(Names(main));
            foreach (var holder in Holders(main))
                if (CatalogInheritance.Of(holder) is { } kind)
                    foreach (var taken in kind.Taken(holder)) Add(found, main, taken);
            return found;
        }

        /// <summary>The data assets that an asset refers to itself, as its file does when it is saved.</summary>
        public IReadOnlyList<Object> Names(Object main)
        {
            if (names.TryGetValue(main, out var known)) return known;
            var found = names[main] = new List<Object>();
            foreach (var holder in Holders(main)) References(holder, field => { Add(found, main, field.objectReferenceValue); return false; });
            return found;
        }

        static void Add(List<Object> found, Object main, Object to)
        {
            if (!(to is ScriptableObject || to is Material || to is GameObject || to is Component)) return;
            if (main is GameObject own && (to is Component part ? part.transform.root : to is GameObject body ? body.transform.root : null) == own.transform) return;
            var asset = Main(to);
            if (asset && asset != main && IsData(asset) && !found.Contains(asset)) found.Add(asset);
        }

        // What the objects of a file are based on, in other files.
        static List<Object> BasesOf(Object main) => Holders(main).Select(h => CatalogInheritance.Of(h) is { } kind && kind.Base(h) is { } its && its ? Main(its) : null).Where(b => b && b != main).Distinct().ToList();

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
        /// <param name="each">True when it has changed the reference; it is written into the object then.</param>
        /// <param name="undo">With a step of Undo.</param>
        public static void References(Object holder, Func<SerializedProperty, bool> each, bool undo = false)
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
            if (!changed) return;
            if (undo) data.ApplyModifiedProperties(); else data.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}

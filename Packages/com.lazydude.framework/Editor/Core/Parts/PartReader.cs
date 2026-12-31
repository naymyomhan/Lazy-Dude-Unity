using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LazyDude.EditorTools
{
    /// <summary>
    /// Knows what of an asset is really used, for a kind of asset that holds more than that: the moves that no situation
    /// chooses, or the sections of a montage that belong to another attack. Derived classes are found by themselves.
    /// </summary>
    abstract class PartSource
    {
        static PartSource[] all;

        /// <summary>That of an object; null when all of it counts.</summary>
        internal static PartSource Of(Object asset) => (all ??= TypeCache.GetTypesDerivedFrom<PartSource>().Where(t => !t.IsAbstract).Select(t => (PartSource)Activator.CreateInstance(t)).ToArray()).FirstOrDefault(s => s.Knows(asset));

        internal abstract bool Knows(Object asset);
        /// <summary>What counts of it. Itself: all its values.</summary>
        internal abstract IEnumerable<object> Used(Object asset);
        /// <summary>False for an asset that it names, but of which <see cref="Used"/> tells already what counts.</summary>
        internal virtual bool LeadsTo(Object asset, Object to) => true;
        /// <summary>Opens the window for it, at a place that has this name. False: there is none.</summary>
        internal virtual bool Open(Object asset, string place) => false;
    }

    /// <summary>A part that was found.</summary>
    /// <param name="label">What it is.</param>
    /// <param name="asset">The asset that holds it.</param>
    /// <param name="place">The name of the thing in the asset that holds it, such as a move; empty for the asset itself.</param>
    readonly struct PartFind
    {
        public readonly PartLabel Label;
        public readonly Object Asset;
        public readonly string Place;

        public PartFind(PartLabel label, Object asset, string place) => (Label, Asset, Place) = (label, asset, place);

        /// <summary>Asset and place, for a list.</summary>
        public override string ToString() => Place == "" ? Asset.name : $"{Asset.name} › {Place}";

        /// <summary>Shows it in its window, or in the Inspector.</summary>
        public void Open()
        {
            if (PartSource.Of(Asset)?.Open(Asset, Place) == true) return;
            Selection.activeObject = Asset is Component part ? part.gameObject : Asset;
            EditorGUIUtility.PingObject(Selection.activeObject);
        }
    }

    /// <summary>Finds the parts in an asset by going through its values, and the assets that it leads to.</summary>
    sealed class PartReader
    {
        class Known
        {
            public (FieldInfo field, bool leads)[] inside;
            public FieldInfo name;
            public (PartLabel label, FieldInfo field, PartMatch match)[] parts;
        }

        class SameObject : IEqualityComparer<object>
        {
            bool IEqualityComparer<object>.Equals(object a, object b) => ReferenceEquals(a, b);
            int IEqualityComparer<object>.GetHashCode(object of) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(of);
        }

        readonly List<(PartLabel label, PartMatch match, Type type)> matches;
        readonly Dictionary<Type, Known> types = new Dictionary<Type, Known>();
        readonly Dictionary<Object, (List<PartFind> finds, List<Object> leads)> read = new Dictionary<Object, (List<PartFind>, List<Object>)>();

        public PartReader(IEnumerable<PartLabel> labels) => matches = labels.SelectMany(l => l.matches.Select(m => (label: l, match: m, type: m.Type))).Where(m => m.type != null).ToList();

        /// <summary>The parts of a file, and the data assets that it leads to. Each file is only read once.</summary>
        public (List<PartFind> finds, List<Object> leads) Read(Object main)
        {
            if (read.TryGetValue(main, out var known)) return known;
            known = read[main] = (new List<PartFind>(), new List<Object>());
            foreach (var holder in CatalogGraph.Holders(main))
            {
                if (holder is Material) continue;
                var source = PartSource.Of(holder);
                var met = new HashSet<object>(new SameObject());
                foreach (object thing in source?.Used(holder) ?? new object[] { holder })
                    Walk(thing, "", holder, to => { if (source == null || source.LeadsTo(holder, to)) Lead(main, to, known.leads); }, known.finds, met);
            }
            return known;
        }

        /// <summary>The parts in a thing that is not an asset, such as a move, without what it leads to.</summary>
        public List<PartFind> In(object thing)
        {
            var finds = new List<PartFind>();
            Walk(thing, "", null, _ => { }, finds, new HashSet<object>(new SameObject()));
            return finds;
        }

        /// <summary>The same, and what is in the files that it leads to, such as the attack of a move.</summary>
        public List<PartFind> Below(object thing)
        {
            var finds = new List<PartFind>();
            var next = new List<Object>();
            Walk(thing, "", null, to => Lead(null, to, next), finds, new HashSet<object>(new SameObject()));
            for (int i = 0; i < next.Count; i++)
            {
                var (more, leads) = Read(next[i]);
                finds.AddRange(more);
                foreach (var to in leads) if (!next.Contains(to)) next.Add(to);
            }
            return finds;
        }

        static void Lead(Object main, Object to, List<Object> leads)
        {
            if (!(to is ScriptableObject || to is GameObject || to is Component)) return;
            var asset = CatalogGraph.Main(to);
            if (asset && asset != main && CatalogGraph.IsData(asset) && !leads.Contains(asset)) leads.Add(asset);
        }

        void Walk(object thing, string place, Object holder, Action<Object> lead, List<PartFind> finds, HashSet<object> met)
        {
            if (thing == null || !met.Add(thing)) return;
            var known = Know(thing.GetType());
            // What has a name is a place, such as a move or a section; the parts below lie in it.
            if (known.name?.GetValue(thing) is string { Length: > 0 } name) place = name;
            foreach (var (label, field, match) in known.parts)
                if ((field == null || Holds(field.GetValue(thing), match)) && !finds.Exists(f => f.Label == label && f.Place == place && f.Asset == holder)) finds.Add(new PartFind(label, holder, place));
            foreach (var (field, leads) in known.inside)
            {
                object value = field.GetValue(thing);
                if (value is IList list && !(value is Object)) foreach (object one in list) Go(one);
                else Go(value);

                void Go(object one)
                {
                    if (one is Object to) { if (to && leads) lead(to); }
                    else Walk(one, place, holder, lead, finds, met);
                }
            }
        }

        Known Know(Type type)
        {
            if (types.TryGetValue(type, out var known)) return known;
            var fields = PartTypes.Saved(type).ToArray();
            return types[type] = new Known
            {
                name = typeof(Object).IsAssignableFrom(type) ? null : fields.FirstOrDefault(f => f.Name == "name" && f.FieldType == typeof(string)),
                inside = fields.Where(f => Has(Element(f.FieldType))).Select(f => (f, typeof(Object).IsAssignableFrom(Element(f.FieldType)))).ToArray(),
                parts = matches.Where(m => m.match.field == "" ? PartTypes.Fits(m.type, type) : m.type.IsAssignableFrom(type)).Select(m => (m.label, m.match.field == "" ? null : fields.FirstOrDefault(f => f.Name == m.match.field), m.match))
                    .Where(m => m.match.field == "" || m.Item2 != null).ToArray(),
            };
        }

        static Type Element(Type type) => type.IsArray ? type.GetElementType() : type.IsGenericType && typeof(IList).IsAssignableFrom(type) ? type.GetGenericArguments()[0] : type;

        // Numbers, texts and Unity's own structs hold nothing further.
        static bool Has(Type type) => typeof(Object).IsAssignableFrom(type) || !type.IsPrimitive && !type.IsEnum && type != typeof(string) && !type.Assembly.GetName().Name.StartsWith("Unity") && type.Assembly != typeof(Decimal).Assembly;

        /// <summary>What a match asks of a value.</summary>
        internal static bool Holds(object value, PartMatch match) => match.test switch
        {
            PartTest.Is => Says(value).Any(text => Fits(text, match.value)),
            PartTest.IsNot => !Says(value).Any(text => Fits(text, match.value)),
            _ => value switch
            {
                null => false,
                Object to => to,
                string text => text != "",
                bool on => on,
                ICollection list => list.Count > 0,
                Enum or IConvertible => Convert.ToDouble(value, CultureInfo.InvariantCulture) != 0.0,
                ValueType => !value.Equals(Activator.CreateInstance(value.GetType())),
                _ => Says(value).Any(),
            },
        };

        // A name of several levels, such as a tag, is also everything above it.
        static bool Fits(string text, string wanted) => string.Equals(text, wanted, StringComparison.OrdinalIgnoreCase) || wanted != "" && !char.IsDigit(wanted[^1]) && text.StartsWith(wanted + ".", StringComparison.OrdinalIgnoreCase);

        // A value as it is written; of a list every entry.
        static IEnumerable<string> Says(object value) => value switch
        {
            null => Enumerable.Empty<string>(),
            string text => new[] { text },
            IFormattable number when !(value is Enum) => new[] { number.ToString(null, CultureInfo.InvariantCulture) },
            IEnumerable list => list.Cast<object>().SelectMany(Says),
            _ => value.ToString().Split(',').Select(t => t.Trim()).Where(t => t != ""),
        };
    }
}

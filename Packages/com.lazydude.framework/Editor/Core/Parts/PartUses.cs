using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Object = UnityEngine.Object;

namespace LazyDude.EditorTools
{
    /// <summary>
    /// Who uses which part: the entries of the Data Catalog with everything that they lead to. Another entry is a border, as in
    /// <see cref="CatalogGraph"/>: the parts of a weapon are not those of whoever carries it. It is worked out in small steps.
    /// </summary>
    sealed class PartUses
    {
        /// <summary>One entry and where in its data the part is.</summary>
        public sealed class Use
        {
            public DataCatalog Catalog;
            public Object Entry;
            public List<PartFind> At = new List<PartFind>();
            public string Name => Catalog.Name(Entry);
        }

        // By number: the label itself is another object after every change of its file.
        Dictionary<string, List<Use>> uses = new Dictionary<string, List<Use>>();
        IEnumerator<bool> work;

        /// <summary>There is something left to do.</summary>
        public bool IsWorking => work != null;
        /// <summary>It has looked at everything once.</summary>
        public bool IsKnown { get; private set; }

        /// <summary>Who uses a part, in the order of the catalogs.</summary>
        public IReadOnlyList<Use> Of(PartLabel label) => uses.TryGetValue(label.number, out var found) ? found : (IReadOnlyList<Use>)Array.Empty<Use>();

        /// <summary>Begins again; what is known stays until it is known better.</summary>
        public void Begin(IEnumerable<DataCatalog> catalogs, IEnumerable<PartLabel> labels) => work = Work(catalogs.ToList(), labels.ToList());

        /// <summary>Works on for so long. True when it has finished.</summary>
        public bool Step(int milliseconds)
        {
            var watch = Stopwatch.StartNew();
            while (work != null && watch.ElapsedMilliseconds < milliseconds)
                if (!work.MoveNext()) { work = null; return IsKnown = true; }
            return false;
        }

        IEnumerator<bool> Work(List<DataCatalog> catalogs, List<PartLabel> labels)
        {
            var entries = new List<(DataCatalog catalog, Object entry)>();
            foreach (var catalog in catalogs) { entries.AddRange(catalog.Entries().Select(e => (catalog, e))); yield return true; }
            var borders = entries.Select(e => CatalogGraph.Main(e.entry)).ToHashSet();
            var reader = new PartReader(labels);
            var found = new Dictionary<string, List<Use>>();
            foreach (var (catalog, entry) in entries)
            {
                if (!entry) continue;
                foreach (var finds in Walk(entry, borders, reader))
                {
                    foreach (var find in finds)
                    {
                        if (!found.TryGetValue(find.Label.number, out var some)) found[find.Label.number] = some = new List<Use>();
                        if (some.Count == 0 || some[^1].Entry != entry) some.Add(new Use { Catalog = catalog, Entry = entry });
                        some[^1].At.Add(find);
                    }
                    yield return true;
                }
            }
            uses = found;
        }

        /// <summary>What one entry is made of, file by file, without what belongs to other entries.</summary>
        /// <param name="borders">The files of all entries.</param>
        internal static IEnumerable<List<PartFind>> Walk(Object entry, HashSet<Object> borders, PartReader reader)
        {
            var met = new HashSet<Object> { CatalogGraph.Main(entry) };
            var next = new Queue<Object>(met);
            while (next.Count > 0)
            {
                var at = next.Dequeue();
                if (!at) continue;
                var (finds, leads) = reader.Read(at);
                foreach (var to in leads) if (!borders.Contains(to) && met.Add(to)) next.Enqueue(to);
                yield return finds;
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnityEditor;
using Object = UnityEngine.Object;

namespace LazyDude.EditorTools
{
    /// <summary>
    /// What can only be said about an entry by looking at all of them: who else shows an asset on its page, and which entries
    /// Data Validation finds something in. It is worked out in small steps, so that the editor stays usable.
    /// </summary>
    sealed class CatalogIndex
    {
        Dictionary<Object, List<(DataCatalog catalog, Object entry)>> users = new Dictionary<Object, List<(DataCatalog, Object)>>();
        readonly Dictionary<Object, List<string>> problems = new Dictionary<Object, List<string>>();
        readonly Dictionary<Object, int> checkedAt = new Dictionary<Object, int>();
        HashSet<Object> mains = new HashSet<Object>();
        IEnumerator<bool> work;

        /// <summary>Which files each entry is made of; null until everything was looked through once.</summary>
        public CatalogGraph Graph { get; private set; }

        /// <summary>There is something left to do.</summary>
        public bool IsWorking => work != null;

        /// <summary>Whose pages show an asset, except for that entry and for the asset itself.</summary>
        public IEnumerable<(DataCatalog catalog, Object entry)> UsersOf(Object asset, Object except)
            => users.TryGetValue(asset, out var found) ? found.Where(u => u.entry && u.entry != except && u.entry != asset) : Enumerable.Empty<(DataCatalog, Object)>();

        /// <summary>It is in a list itself, or a part of something that is.</summary>
        public bool IsOfEntry(Object asset) => mains.Contains(CatalogGraph.Main(asset));

        /// <summary>What is wrong with the assets on the page of an entry.</summary>
        public IReadOnlyList<string> ProblemsOf(Object entry) => problems.TryGetValue(entry, out var found) ? found : (IReadOnlyList<string>)Array.Empty<string>();

        /// <summary>Begins again; what is known stays until it is known better.</summary>
        /// <param name="first">The entry that is checked first.</param>
        /// <param name="all">False only checks the entries with an asset that was changed since the last time.</param>
        public void Begin(IEnumerable<DataCatalog> catalogs, Object first, bool all)
        {
            if (all) checkedAt.Clear();
            work = Work(catalogs.ToList(), first);
        }

        /// <summary>Works on for so long. True when something new is known.</summary>
        public bool Step(int milliseconds)
        {
            var watch = Stopwatch.StartNew();
            bool news = false;
            while (work != null && (watch.ElapsedMilliseconds < milliseconds))
                if (work.MoveNext()) news |= work.Current; else work = null;
            return news;
        }

        IEnumerator<bool> Work(List<DataCatalog> catalogs, Object first)
        {
            var entries = new List<(DataCatalog catalog, Object entry)>();
            foreach (var catalog in catalogs) { entries.AddRange(catalog.Entries().Select(e => (catalog, e))); yield return false; }
            var found = new Dictionary<Object, List<(DataCatalog, Object)>>();
            var pages = new List<(Object entry, CatalogPage page)>();
            foreach (var (catalog, entry) in entries)
            {
                if (!entry) continue;
                var page = CatalogPage.Of(catalog, entry);
                pages.Add((entry, page));
                foreach (var asset in page.Assets)
                {
                    if (!found.TryGetValue(asset, out var some)) found[asset] = some = new List<(DataCatalog, Object)>();
                    some.Add((catalog, entry));
                }
                yield return false;
            }
            (users, mains) = (found, entries.Where(e => e.entry).Select(e => CatalogGraph.Main(e.entry)).ToHashSet());
            yield return true;
            foreach (var graph in CatalogGraph.InSteps(catalogs))
            {
                if (graph != null) Graph = graph;
                yield return graph != null;
            }

            // Many share an asset, so each file is only checked once.
            var known = new Dictionary<string, List<string>>();
            foreach (var (entry, page) in pages.OrderBy(p => p.entry == first ? 0 : 1))
            {
                int edits = page.Edits;
                if (!entry || checkedAt.TryGetValue(entry, out int before) && before == edits) continue;
                var texts = new List<string>();
                if (page.Error != null) texts.Add(page.Error);
                foreach (string path in page.Assets.Where(a => a).Select(AssetDatabase.GetAssetPath).Where(p => p != "").Distinct().ToList())
                {
                    if (!known.TryGetValue(path, out var some))
                    {
                        known[path] = some = DataValidation.CheckAsset(path).Select(p => $"{System.IO.Path.GetFileNameWithoutExtension(path)}{(p.Place == "" ? "" : ", " + p.Place)}: {p.Text}").ToList();
                        yield return false;
                    }
                    texts.AddRange(some);
                }
                if (!entry) continue;
                checkedAt[entry] = edits;
                if (ProblemsOf(entry).SequenceEqual(texts)) continue;
                problems[entry] = texts;
                yield return true;
            }
        }
    }
}

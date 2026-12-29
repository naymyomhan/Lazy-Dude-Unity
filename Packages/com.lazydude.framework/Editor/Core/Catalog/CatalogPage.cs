using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LazyDude.EditorTools
{
    /// <summary>
    /// The page of one entry of a <see cref="DataCatalog"/>: cards that show and edit the assets themselves. What no card names
    /// is shown in a last card, so that nothing stays hidden.
    /// </summary>
    public sealed class CatalogPage
    {
        readonly List<CatalogCard> cards = new List<CatalogCard>();

        readonly DataCatalog catalog;

        CatalogPage(DataCatalog catalog, Object entry) => (this.catalog, Entry) = (catalog, entry);

        /// <summary>What the page is about; null on the page about all entries.</summary>
        public Object Entry { get; }
        /// <summary>Name of the entry in its list.</summary>
        public string Name => Entry ? catalog.Name(Entry) : catalog.Title;
        /// <summary>The pages of the other entries of the list, for a card that takes something over from them. They are described when they are asked for, so do that on a click.</summary>
        public IEnumerable<CatalogPage> Others => catalog.Entries().Where(e => e != Entry).Select(e => Of(catalog, e));
        /// <summary>The cards in their order.</summary>
        public IReadOnlyList<CatalogCard> Cards => cards;
        /// <summary>Why the page could not be described to its end; null when it could.</summary>
        internal string Error { get; private set; }

        /// <summary>What a catalog says about an entry.</summary>
        internal static CatalogPage Of(DataCatalog catalog, Object entry)
        {
            var page = new CatalogPage(catalog, entry);
            page.Describe(() => catalog.Fill(page));
            if (RestCard.For(page) is { } rest) page.cards.Add(rest);
            return page;
        }

        /// <summary>What a catalog says about all of its entries. It has no card when the catalog has no such page.</summary>
        internal static CatalogPage OfAll(DataCatalog catalog, IReadOnlyList<Object> entries)
        {
            var page = new CatalogPage(catalog, null);
            page.Describe(() => catalog.FillAll(page, entries));
            return page;
        }

        void Describe(Action how)
        {
            try { how(); }
            catch (Exception e) { Error = $"{catalog.GetType().Name} could not describe it: {e.Message}"; }
        }

        /// <summary>Shows the page of another entry of the same list, for a card that leads to it.</summary>
        public void Show(Object entry) => Shown?.Invoke(entry);
        internal Action<Object> Shown { get; set; }
        /// <summary>All lists, when the page is shown in the window.</summary>
        internal IReadOnlyList<DataCatalog> Catalogs { get; set; } = Array.Empty<DataCatalog>();
        /// <summary>Tells the window of files that were made for the entry.</summary>
        internal Action<CatalogMade> Made { get; set; }

        /// <summary>A card with fields of the entry itself, by the path of the property, such as "speed" or "guard.angle".</summary>
        public void Card(string title, params string[] fields) => Add(new FieldsCard(title, Entry, fields));

        /// <summary>A card with another asset or component: those fields, or all of it when none are named.</summary>
        public void Card(string title, Object asset, params string[] fields) => Add(new FieldsCard(title, asset, fields));

        /// <summary>A table with a row for each asset, however often it is named; say with its methods which columns it has.</summary>
        public CatalogTable<T> Table<T>(string title, IEnumerable<T> assets) where T : Object
        {
            var table = new CatalogTable<T>(title, assets, this);
            Add(table);
            return table;
        }

        /// <summary>A card of another kind.</summary>
        public void Add(CatalogCard card) => cards.Add(card);

        /// <summary>The entry and everything that its cards show, each once.</summary>
        internal IEnumerable<Object> Assets => cards.SelectMany(c => c.Assets).Prepend(Entry).Where(a => a).Distinct();

        /// <summary>Changes with every change of one of its assets, also with one that nobody announces.</summary>
        internal int Edits => Assets.Sum(EditorUtility.GetDirtyCount);

        /// <summary>The page has to be built anew when this is another one; for all else its cards are only refreshed.</summary>
        internal string Shape => string.Join("\n", cards.Select(c => c.GetType().Name + "|" + c.Title + "|" + c.Shape).Prepend(Error));
    }
}

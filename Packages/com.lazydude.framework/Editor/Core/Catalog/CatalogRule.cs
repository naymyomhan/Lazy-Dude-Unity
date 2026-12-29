using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace LazyDude.EditorTools
{
    /// <summary>Data Validation says what the cards of the Data Catalog know to be wrong with an entry, or with one that stands in a scene.</summary>
    class CatalogRule : ValidationRule
    {
        internal IReadOnlyList<DataCatalog> catalogs;

        public override IEnumerable<string> Check(Object target)
        {
            var problems = new List<string>();
            foreach (var catalog in catalogs ??= DataCatalog.All())
                if (catalog.IsEntry(target) || catalog.IsPlaced(target)) foreach (var card in CatalogPage.Of(catalog, target).Cards) card.Check(problems);
            return problems.Distinct();
        }
    }
}

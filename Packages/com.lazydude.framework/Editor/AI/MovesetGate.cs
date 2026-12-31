using System;
using System.Collections.Generic;
using System.Linq;
using LazyDude.EditorTools;
using Object = UnityEngine.Object;

namespace LazyDude.AI.EditorTools
{
    /// <summary>A move that nobody can do who fights by the moveset is not offered. See <see cref="IMoveNeeds"/>.</summary>
    sealed class MovesetGate : PartGate
    {
        internal override Func<Type, string> Of(Object asset) => asset is Moveset set ? Of(Users(set, DataCatalog.All())) : null;

        /// <summary>The entries of the Data Catalog that fight by a moveset, or by one that is based on it.</summary>
        internal static List<Object> Users(Moveset set, IEnumerable<DataCatalog> catalogs) => catalogs.SelectMany(c => c.Entries().Where(e => CatalogPage.Of(c, e).Cards.OfType<MovesetCard>().Any(m => m.Set && (m.Set == set || m.Set.DescendsFrom(set))))).ToList();

        internal static Func<Type, string> Of(IReadOnlyList<Object> users) => type =>
        {
            if (users.Count == 0 || !typeof(IMoveNeeds).IsAssignableFrom(type)) return "";
            var task = (IMoveNeeds)Activator.CreateInstance(type);
            var lacks = users.Select(u => (user: u, what: task.MissingForAny(u))).ToList();
            // One that has it is enough: for the others Data Validation tells of it when they may choose it.
            return lacks.Any(l => string.IsNullOrEmpty(l.what)) ? "" : string.Join("; ", lacks.GroupBy(l => l.what).Select(g => $"{string.Join(", ", g.Select(l => l.user.name))} {g.Key}"));
        };
    }
}

using System.Collections.Generic;
using System.Linq;
using Object = UnityEngine.Object;

namespace LazyDude.EditorTools
{
    /// <summary>
    /// The files that an entry of the Data Catalog is made of, as a tree: below each file those that it leads to. Files of one
    /// kind that hang on the same one are together.
    /// </summary>
    sealed class CatalogFiles
    {
        /// <summary>One file, or several of one kind.</summary>
        public sealed class Node
        {
            /// <summary>What they are for.</summary>
            public DataPurposeAttribute purpose;
            /// <summary>The files, and who else uses each of them.</summary>
            public readonly List<(Object asset, IReadOnlyList<string> others)> files = new List<(Object, IReadOnlyList<string>)>();
            /// <summary>What they lead to.</summary>
            public readonly List<Node> below = new List<Node>();
            /// <summary>It has a page of its own.</summary>
            public (DataCatalog catalog, Object entry)? page;
            /// <summary>All files of the branch below.</summary>
            public int Below => below.Sum(b => b.files.Count + b.Below);
        }

        const int Many = 3;   // entries from which on it can be said that most of them use a file

        /// <summary>The entry itself, with its files below.</summary>
        public Node Root { get; }
        /// <summary>How many files most entries of the list use as well.</summary>
        public int Common { get; }

        /// <param name="entry">A main object.</param>
        /// <param name="all">Also the files that most entries of its list use.</param>
        public CatalogFiles(CatalogGraph graph, DataCatalog catalog, Object entry, bool all)
        {
            int entries = catalog.Entries().Count;
            Root = new Node { purpose = DataPurposeAttribute.Of(entry) };
            Root.files.Add((entry, new string[0]));
            var way = new List<Node> { Root };   // the node at each depth
            int hidden = int.MaxValue;           // the depth below which a hidden one stands
            foreach (var (asset, depth, _) in graph.From(entry))
            {
                var users = graph.UsersOf(asset, entry).ToList();
                bool common = !graph.IsEntry(asset) && entries >= Many && (users.Count(u => u.catalog == catalog) + 1) * 2 > entries;
                if (common) Common++;
                if (depth <= hidden) hidden = int.MaxValue;
                if (common && !all && hidden == int.MaxValue) hidden = depth;
                if (hidden != int.MaxValue) { if (!common) Common++; continue; }
                var purpose = DataPurposeAttribute.Of(asset);
                way.RemoveRange(depth + 1, way.Count - depth - 1);
                var node = way[depth].below.Find(n => n.purpose.Type == purpose.Type && n.page == null && !graph.IsEntry(asset));
                if (node == null) way[depth].below.Add(node = new Node { purpose = purpose, page = graph.EntryOf(asset) });
                node.files.Add((asset, users.Select(u => u.catalog.Name(u.entry)).ToList()));
                way.Add(node);
            }
            Sort(Root);
        }

        // What leads on comes first, and what is only used here before what is shared.
        static void Sort(Node node)
        {
            var sorted = node.below.OrderByDescending(n => n.below.Count > 0).ThenByDescending(n => n.files.Exists(f => f.others.Count == 0)).ToList();
            node.below.Clear();
            node.below.AddRange(sorted);
            node.below.ForEach(Sort);
        }
    }
}

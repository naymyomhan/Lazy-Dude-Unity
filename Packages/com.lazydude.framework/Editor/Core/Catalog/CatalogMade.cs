using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LazyDude.EditorTools
{
    /// <summary>
    /// Copies that were made for an entry. After Undo nobody refers to them; Undo knows nothing of files, so they have to be
    /// removed by hand.
    /// </summary>
    sealed class CatalogMade : ScriptableObject
    {
        public Object entry;
        public List<Object> files = new List<Object>();
        public List<Object> holders = new List<Object>();

        /// <summary>Remembers what was made.</summary>
        /// <param name="entry">For whom.</param>
        /// <param name="holders">The files that refer to the new ones, or that were changed with them.</param>
        /// <param name="files">The new files.</param>
        public static CatalogMade Of(Object entry, IEnumerable<Object> holders, IEnumerable<Object> files)
        {
            var made = CreateInstance<CatalogMade>();
            made.hideFlags = HideFlags.HideAndDontSave;
            (made.entry, made.files, made.holders) = (entry, files.ToList(), holders.ToList());
            return made;
        }

        /// <summary>The files that nobody uses any more: neither those that they were made for, nor another entry.</summary>
        public List<Object> Unused(IReadOnlyList<DataCatalog> catalogs)
        {
            var there = files.Where(f => f).ToList();
            if (there.Count == 0) return there;
            var graph = new CatalogGraph(catalogs);
            if (holders.Any(h => h && graph.Names(h).Intersect(there).Any())) return new List<Object>();
            return there.Any(f => graph.UsersOf(f, null).Any()) ? new List<Object>() : there;
        }

        /// <summary>Moves them to the trash.</summary>
        /// <returns>What another file still names, or what could not be moved; empty when all are gone.</returns>
        public List<string> Remove(IReadOnlyList<DataCatalog> catalogs)
        {
            // The files of the holders still name them until they are saved.
            foreach (var holder in holders) if (holder) CatalogTwins.Save(holder);
            var graph = new CatalogGraph(catalogs);
            string[] paths = files.Where(f => f).Select(AssetDatabase.GetAssetPath).ToArray();
            var used = CatalogRemoval.NamedBy(graph, paths).Where(n => n.Value.Any(by => !paths.Contains(by))).Select(n => $"{Path.GetFileNameWithoutExtension(n.Key)} is used by {string.Join(", ", n.Value.Where(by => !paths.Contains(by)))}").ToList();
            if (used.Count > 0) return used;
            var left = CatalogRemoval.Trash(paths);
            // A step of its own, so that what refers to these files cannot be redone any more.
            Undo.RegisterCompleteObjectUndo(this, "Move to Trash");
            files.Clear();
            return left;
        }
    }
}

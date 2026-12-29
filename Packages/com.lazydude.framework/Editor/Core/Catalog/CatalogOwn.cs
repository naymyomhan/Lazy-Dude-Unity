using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using Object = UnityEngine.Object;

namespace LazyDude.EditorTools
{
    /// <summary>
    /// One entry gets its own copy of a file that it shares with others, and refers to it wherever it referred to the old one.
    /// The others keep what they have. A shared file on the way there is copied as well, otherwise the others would follow.
    /// </summary>
    sealed class CatalogOwn
    {
        readonly List<CatalogFile> files = new List<CatalogFile>();
        readonly List<Object> changed = new List<Object>();
        readonly List<CatalogParts.Work> with = new List<CatalogParts.Work>();

        /// <param name="graph">What the entries are made of.</param>
        /// <param name="entry">The asset, or the root of the prefab.</param>
        /// <param name="asset">The file that it shares.</param>
        public CatalogOwn(CatalogGraph graph, Object entry, Object asset)
        {
            (Entry, Asset) = (entry, asset);
            var way = graph.From(entry);
            var users = graph.UsersOf(asset, entry).ToList();
            if (graph.IsEntry(asset)) Obstacle = $"{asset.name} is in a list itself. Make a new one there, and choose it here.";
            else if (way.All(w => w.asset != asset)) Obstacle = $"{entry.name} does not use {asset.name} itself.";
            else if (users.Count == 0) Obstacle = $"{asset.name} belongs to {entry.name} alone already.";
            if (Obstacle != null) return;

            // Back from the file to the entry. Whoever names a file that is copied has to name the copy.
            var holders = way.Where(w => !w.isBase && !graph.IsEntry(w.asset)).Select(w => w.asset).Prepend(entry).ToList();
            var copied = new HashSet<Object> { asset };
            var next = new Queue<Object>(copied);
            while (next.Count > 0)
            {
                var to = next.Dequeue();
                foreach (var holder in holders.Where(h => h != to && graph.LeadsTo(h).Contains(to)))
                    if (holder != entry && graph.UsersOf(holder, entry).Any()) { if (copied.Add(holder)) next.Enqueue(holder); }
                    else if (!changed.Contains(holder)) changed.Add(holder);
            }
            foreach (var one in holders.Where(copied.Contains))
            {
                var others = graph.UsersOf(one, entry).Select(u => CatalogGraph.Main(u.entry).name).Distinct().ToList();
                var fitting = CatalogNames.For(one.name, others, entry.name);
                var file = new CatalogFile { Asset = one, Users = others, Folder = fitting.Folder(CatalogFile.FolderOf(one)) };
                string name = file.Name = fitting.File(one.name);
                for (int i = 2; ProblemOf(file) != null && i < 100; i++) file.Name = name + (name.Contains(' ') && !name.Contains('_') ? " " : "_") + i;
                files.Add(file);
            }
            foreach (var parts in CatalogParts.All) if (parts.Plan(graph, this) is { } work) with.Add(work);
        }

        public Object Entry { get; }
        /// <summary>The file that it gets for itself.</summary>
        public Object Asset { get; }
        /// <summary>Why it cannot have one of its own; null when it can.</summary>
        public string Obstacle { get; }
        /// <summary>The files that are copied: the one that is asked for, and those that lead to it and are shared as well.</summary>
        public IReadOnlyList<CatalogFile> Files => files;
        /// <summary>The files of the entry that refer to the new ones afterwards.</summary>
        public IReadOnlyList<Object> Changed => changed;

        /// <summary>Those, and the files that get something for the copies.</summary>
        public IEnumerable<Object> Touched => changed.Concat(with.SelectMany(w => w.Changes)).Distinct();
        /// <summary>What else is made for the copies, one sentence each.</summary>
        public IEnumerable<string> With => with.Select(w => w.Says);

        /// <summary>Why a copy cannot have its name; null when it can.</summary>
        public string ProblemOf(CatalogFile file) => file.ProblemBeside(files.Where(f => f != file).Select(f => f.NewPath));

        /// <summary>It can be made.</summary>
        public bool IsRight => Obstacle == null && files.All(f => ProblemOf(f) == null);

        /// <summary>
        /// Makes the copies and refers to them. One step of Undo takes all references back; the files stay, since Redo needs them.
        /// When something goes wrong everything is as it was, and it throws.
        /// </summary>
        /// <returns>The new files.</returns>
        public IReadOnlyList<Object> Make()
        {
            if (!IsRight) throw new InvalidOperationException(Obstacle ?? "Not every file can have its name.");
            var twins = new CatalogTwins();
            int step = -1;
            try
            {
                foreach (var file in files) twins.Copy(file.Asset, file.NewPath);
                twins.Connect();
                Undo.IncrementCurrentGroup();
                step = Undo.GetCurrentGroup();
                foreach (var one in changed) twins.Point(one);
                foreach (var work in with) work.Make(twins);
                Undo.SetCurrentGroupName($"Make {Asset.name} Its Own");
                Undo.CollapseUndoOperations(step);
                Undo.IncrementCurrentGroup();
                return twins.Made;
            }
            catch
            {
                if (step >= 0)
                {
                    Undo.RevertAllDownToGroup(step);
                    foreach (var one in Touched) CatalogTwins.Save(one);   // some of the files name the copies already
                }
                twins.TakeBack();
                throw;
            }
        }
    }
}

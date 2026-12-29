using System.Collections.Generic;
using System.Linq;
using LazyDude.Animation;
using LazyDude.Animation.EditorTools;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LazyDude.AI.EditorTools
{
    /// <summary>
    /// Where the sections of an entry's own attacks go: into a montage that only this entry uses, or into the one that bears its
    /// name, or else into a new one. Sections that exist are never touched.
    /// </summary>
    sealed class AttackSections
    {
        readonly MontageAsset like;

        /// <param name="graph">What the entries are made of.</param>
        /// <param name="entry">The entry.</param>
        /// <param name="like">The montage that the sections come from. The other one plays the same part of the body, and blends in the same way.</param>
        /// <param name="others">The montages that its other attacks play.</param>
        public AttackSections(CatalogGraph graph, Object entry, MontageAsset like, IEnumerable<MontageAsset> others)
        {
            this.like = like;
            var fitting = others.Where(o => o && o.mask == like.mask && o.blendIn == like.blendIn && o.blendOut == like.blendOut && o.holdAtEnd == like.holdAtEnd).Prepend(like).Distinct().ToList();
            List<string> UsersOf(MontageAsset montage) => graph.UsersOf(montage, entry).Select(u => CatalogGraph.Main(u.entry).name).Distinct().ToList();
            Existing = fitting.FirstOrDefault(m => UsersOf(m).Count == 0) ?? fitting.FirstOrDefault(m => UsersOf(m).All(user => new CatalogNames(entry.name, user).IsIn(m.name)));
            if (Existing) return;
            var names = CatalogNames.For(like.name, UsersOf(like), entry.name);
            string folder = names.Folder(CatalogFile.FolderOf(like)), name = names.File(like.name);
            NewPath = $"{folder}/{name}.asset";
            for (int i = 2; System.IO.File.Exists(NewPath); i++) NewPath = $"{folder}/{name}_{i}.asset";
        }

        /// <summary>The montage; null when it has to be made.</summary>
        public MontageAsset Existing { get; }
        /// <summary>Path of the one that is made.</summary>
        public string NewPath { get; }
        /// <summary>Name of the montage, whether it exists or not.</summary>
        public string Name => Existing ? Existing.name : System.IO.Path.GetFileNameWithoutExtension(NewPath);

        /// <summary>It has a section with that name already.</summary>
        public bool Has(string section) => Existing && Existing.Section(section) != null;

        /// <summary>Puts sections into it. In one that exists this can be undone.</summary>
        public MontageAsset Add(IReadOnlyList<MontageSection> sections, CatalogTwins twins)
        {
            var montage = Existing;
            if (montage) Undo.RegisterCompleteObjectUndo(montage, "New Sections");
            else montage = (MontageAsset)twins.Make(null, NewPath, () =>
            {
                var made = Object.Instantiate(like);
                made.sections = System.Array.Empty<MontageSection>();
                AssetDatabase.CreateAsset(made, NewPath);
                return true;
            });
            montage.sections = montage.sections.Concat(sections).ToArray();
            EditorUtility.SetDirty(montage);
            CatalogTwins.Save(montage);
            return montage;
        }

        /// <summary>Copies of the sections that a run plays, with other names.</summary>
        public static MontageSection[] Copy(IEnumerable<PlayedSection> run, System.Func<string, string> rename)
        {
            var names = run.ToDictionary(p => p.Section.name, p => rename(p.Section.name));
            return run.Select(p => p.Section).Select(s => new MontageSection
            {
                name = names[s.name], clip = s.clip, start = s.start, end = s.end, rate = s.rate, ownBlend = s.ownBlend, blendIn = s.blendIn,
                next = !string.IsNullOrEmpty(s.next) && names.TryGetValue(s.next, out string next) ? next : "", notifies = s.notifies.Where(n => n != null).Select(NotifyTypes.Clone).ToArray()
            }).ToArray();
        }
    }

    /// <summary>A copy of an attack also gets its own sections, or dragging its blow would move that of the others.</summary>
    sealed class AttackParts : CatalogParts
    {
        internal override Work Plan(CatalogGraph graph, CatalogOwn own)
        {
            var some = own.Files.Select(f => (asset: f.Asset, kind: AttackKind.Of(f.Asset))).Where(f => f.kind != null && f.kind.Start(f.asset) != null && own.Files.All(o => o.Asset != f.kind.Montage(f.asset))).ToList();
            if (some.Count == 0) return null;
            var montages = graph.From(own.Entry).Where(a => !a.isBase).Select(a => a.asset).Where(a => AttackKind.Of(a) != null).Select(a => AttackKind.Of(a).Montage(a)).ToList();
            return new Sections(some.Select(f => new Part
            {
                attack = f.asset, kind = f.kind, to = new AttackSections(graph, own.Entry, f.kind.Montage(f.asset), montages),
                names = CatalogNames.For(f.kind.Start(f.asset), graph.UsersOf(f.asset, own.Entry).Select(u => CatalogGraph.Main(u.entry).name).Distinct(), own.Entry.name)
            }).ToList());
        }

        class Part { public Object attack; public AttackKind kind; public AttackSections to; public CatalogNames names; }

        sealed class Sections : Work
        {
            readonly List<Part> parts;
            public Sections(List<Part> parts) => this.parts = parts;

            public override string Says => string.Join(" ", parts.GroupBy(p => p.to.Name).Select(g => $"The clips and windows of {string.Join(", ", g.Select(p => p.attack.name))} are copied into {g.Key}{(g.First().to.Existing ? "" : ", which is new")}."));
            public override IEnumerable<Object> Changes => parts.Select(p => p.to.Existing).Where(m => m);

            public override void Make(CatalogTwins twins)
            {
                var fresh = new Dictionary<string, MontageAsset>();   // several attacks may need the same new one
                foreach (var part in parts)
                {
                    var into = part.to.Existing ? part.to.Existing : fresh.TryGetValue(part.to.NewPath, out var known) ? known : null;
                    var taken = (into ? into.sections : System.Array.Empty<MontageSection>()).Select(s => s.name).ToHashSet();
                    string Rename(string old)
                    {
                        string name = part.names.File(old), free = name;
                        for (int i = 2; !taken.Add(free); i++) free = $"{name}_{i}";
                        return free;
                    }
                    string start = part.kind.Start(part.attack);
                    var sections = AttackSections.Copy(part.kind.Montage(part.attack).PlayedFrom(start), Rename);
                    if (into && !part.to.Existing)
                    {
                        into.sections = into.sections.Concat(sections).ToArray();
                        EditorUtility.SetDirty(into);
                        CatalogTwins.Save(into);
                    }
                    else into = part.to.Add(sections, twins);
                    if (!part.to.Existing) fresh[part.to.NewPath] = into;
                    var copy = twins.Of(part.attack);
                    part.kind.Point(copy, into, sections[0].name);
                    EditorUtility.SetDirty(copy);
                    CatalogTwins.Save(copy);
                }
            }
        }
    }
}

using System;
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
    /// Other clips and times for an attack that exists. Its sections are written anew; when something else plays them too, those
    /// stay as they are and the attack gets sections of its own.
    /// </summary>
    sealed class AttackClips
    {
        readonly AttackKind kind;
        readonly AttackRun run;
        readonly string before;       // the sections as they were found
        readonly string unchanged;    // and what comes out of the draft when nothing is changed

        /// <param name="kind">How attacks play their montage.</param>
        /// <param name="graph">What the entries are made of.</param>
        /// <param name="entry">The entry on whose page it is.</param>
        /// <param name="attack">The attack. It has to play something.</param>
        public AttackClips(AttackKind kind, CatalogGraph graph, Object entry, Object attack)
        {
            (this.kind, Entry, Attack) = (kind, CatalogGraph.Main(entry), attack);
            run = new AttackRun(kind, graph, attack);
            Draft = new RunDraft(run.Montage, run.Start, MontageChecks.DatabaseOf(run.Montage, Entry as GameObject));
            before = Text(run.Sections);
            unchanged = Text(Draft.Build("Run"));
            Users = graph.UsersOf(attack, Entry).Select(u => CatalogGraph.Main(u.entry).name).Distinct().ToList();
            Moves = AssetDatabase.FindAssets("t:Moveset").Select(id => AssetDatabase.LoadAssetAtPath<Moveset>(AssetDatabase.GUIDToAssetPath(id))).Where(s => s)
                .SelectMany(set => MovesetEdit.OwnMoves(set, attack).Select(move => (set, move))).ToList();
        }

        public Object Entry { get; }
        public Object Attack { get; }
        public MontageAsset Montage => run.Montage;
        /// <summary>What it plays.</summary>
        public RunDraft Draft { get; }
        /// <summary>Whatever else plays its sections.</summary>
        public IReadOnlyList<string> Others => run.Others;
        /// <summary>The other entries that use the attack, and so get the change too.</summary>
        public IReadOnlyList<string> Users { get; }
        /// <summary>The moves that do it, each with the moveset that it belongs to.</summary>
        public IReadOnlyList<(Moveset set, Move move)> Moves { get; }
        /// <summary>The moves are adapted when it reaches farther than before, or not as far.</summary>
        public bool FitMoves { get; set; } = true;
        /// <summary>It is not as it was.</summary>
        public bool HasChanged => Text(Draft.Build("Run")) != unchanged;

        /// <summary>Everything that speaks against it, one sentence each; empty when it can be saved.</summary>
        public List<string> Problems()
        {
            var problems = Draft.Problems();
            if (kind.Montage(Attack) != Montage || kind.Start(Attack) != run.Start || Text(Montage.PlayedFrom(run.Start).Select(p => p.Section)) != before)
                problems.Insert(0, "It was changed somewhere else in the meantime. Close this window and open it again.");
            return problems;
        }

        /// <summary>Its sections as they will be called, one for each piece.</summary>
        public List<string> Names()
        {
            var taken = Montage.sections.Where(s => Others.Count > 0 || !run.Sections.Contains(s)).Select(s => s.name).ToHashSet();
            // Those that it has keep their names.
            var names = Others.Count > 0 ? new List<string>() : run.Sections.Select(s => s.name).Take(Draft.Pieces.Count).ToList();
            string first = names.Count > 0 ? names[0] : Attack.name.Substring(Attack.name.IndexOf('_') + 1);
            taken.UnionWith(names);
            for (int number = 1; names.Count < Draft.Pieces.Count; number++)
            {
                string name = number == 1 ? first : $"{first}_{number}";
                if (taken.Add(name)) names.Add(name);
            }
            return names;
        }

        /// <summary>Writes the sections, in one step of Undo. When something goes wrong everything is as it was, and it throws.</summary>
        /// <param name="farther">Metres that it reaches farther than before.</param>
        public void Save(float farther)
        {
            if (Problems().FirstOrDefault() is { } problem) throw new InvalidOperationException(problem);
            foreach (var (clip, bone) in Draft.Striking().Distinct().ToList()) ClipChoice.Record(Draft.Database, clip, bone);
            var changed = new List<Object> { Montage };
            Undo.IncrementCurrentGroup();
            int step = Undo.GetCurrentGroup();
            try
            {
                var names = Names();
                var made = Draft.Build(names);
                Undo.RegisterCompleteObjectUndo(Montage, "Change Clips");
                var all = Montage.sections.ToList();
                int at = all.IndexOf(run.Sections[0]);
                if (Others.Count == 0) all.RemoveAll(run.Sections.Contains);
                else at = run.Sections.Max(all.IndexOf) + 1;
                all.InsertRange(Mathf.Min(at, all.Count), made);
                Montage.sections = all.ToArray();
                EditorUtility.SetDirty(Montage);
                if (Others.Count > 0)
                {
                    changed.Add(Attack);
                    Undo.RegisterCompleteObjectUndo(Attack, "Change Clips");
                    kind.Point(Attack, Montage, names[0]);
                    EditorUtility.SetDirty(Attack);
                }
                if (FitMoves && farther != 0f)
                    foreach (var some in Moves.GroupBy(m => m.set))
                    {
                        changed.Add(some.Key);
                        MovesetEdit.Change(some.Key, "Fit Moves", () => { foreach (var (_, move) in some) foreach (var task in move.beside.Prepend(move.does)) if (task != null) kind.FitMove(Attack, task, farther); });
                    }
                foreach (var one in changed) CatalogTwins.Save(one);
                Undo.SetCurrentGroupName($"Change Clips of {Attack.name}");
                Undo.CollapseUndoOperations(step);
                Undo.IncrementCurrentGroup();
            }
            catch
            {
                Undo.RevertAllDownToGroup(step);
                foreach (var one in changed) { CatalogTwins.Save(one); if (one is Moveset set) set.Changed(); }
                throw;
            }
        }

        static string Text(IEnumerable<MontageSection> sections) => string.Join("\n", sections.Select(s =>
            $"{(s.clip ? s.clip.GetEntityId().ToString() : "")} {s.start:R} {s.end:R} {s.rate:R} {(s.ownBlend ? s.blendIn : -1f):R} " + string.Concat(s.notifies.Where(n => n != null).Select(n => n.GetType().FullName + JsonUtility.ToJson(n)))));
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LazyDude.Animation;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LazyDude.AI.EditorTools
{
    /// <summary>
    /// Deleting an attack of an entry: who else needs it, and what goes with it. That are the moves that do nothing but this
    /// attack, or its place in a list, and the sections that only it plays. Clips are never touched.
    /// </summary>
    sealed class AttackRemoval
    {
        readonly Moveset moves;
        readonly AttackList order;
        readonly AttackRun run;
        readonly List<Move> going = new List<Move>();
        readonly List<MontageSection> sections = new List<MontageSection>();
        readonly List<(string, string)> obstacles = new List<(string, string)>();
        readonly List<string> goes = new List<string>(), notes = new List<string>();
        readonly List<Object> stale = new List<Object>();   // files that only named it when they were saved last

        /// <param name="kind">How attacks play their montage.</param>
        /// <param name="graph">What the entries are made of.</param>
        /// <param name="entry">The entry on whose page it is.</param>
        /// <param name="attack">What is deleted.</param>
        /// <param name="moves">The moveset of the entry; null for none.</param>
        /// <param name="order">The list of the entry, when it has no moveset; null for none.</param>
        public AttackRemoval(AttackKind kind, CatalogGraph graph, Object entry, Object attack, Moveset moves, AttackList order)
        {
            (Attack, this.moves, this.order) = (attack, moves, order);
            var main = CatalogGraph.Main(entry);
            string path = AssetDatabase.GetAssetPath(attack);
            foreach (string by in CatalogRemoval.NamedBy(graph, new[] { path })[path].OrderBy(b => b, StringComparer.Ordinal)) Look(kind, graph, by);
            foreach (var user in graph.UsersOf(attack, main).Select(u => CatalogGraph.Main(u.entry)).Distinct())
                if (AssetDatabase.GetAssetPath(user) is var its && obstacles.All(o => o.Item1 != its)) obstacles.Add((its, "has it as well"));

            foreach (var move in going)
            {
                goes.Add($"The move {move.name} of {moves.name}");
                if (MovesetEdit.Replaces(moves, move)) { notes.Add($"The move {move.name} of {moves.basedOn.name} is back then."); continue; }
                foreach (var situation in moves.situations)
                    for (int i = 0; i < situation.bands.Count; i++)
                        if (situation.bands[i].choices is var choices && choices.Exists(c => c.move == move.name) && choices.TrueForAll(c => going.Exists(g => g.name == c.move)))
                            notes.Add($"In {situation.name}, from {situation.StartOf(i):0.#} m on, nothing is chosen any more. Choose another move there.");
            }
            if (order != null && order.Attacks.Contains(attack)) goes.Add($"Its place in {order.Title} of {order.Main.name}");
            if (kind.Start(attack) == null) return;
            run = new AttackRun(kind, graph, attack);
            sections.AddRange(run.Own);
            if (run.IsMontageFree) goes.Add($"The montage {run.Montage.name}, which nobody else plays");
            else if (sections.Count > 0) goes.Add($"The {(sections.Count == 1 ? "section" : "sections")} {string.Join(", ", sections.Select(s => s.name))} of {run.Montage.name}");
            if (sections.Count < run.Sections.Count) notes.Add($"{string.Join(", ", run.Sections.Except(sections).Select(s => s.name))} of {run.Montage.name} {(run.Sections.Count - sections.Count == 1 ? "stays" : "stay")}, played by {string.Join(", ", run.Others)} too.");
        }

        public Object Attack { get; }
        /// <summary>Who needs it, and how. It can only be deleted when there is nobody.</summary>
        public IReadOnlyList<(string path, string how)> Obstacles => obstacles.Distinct().ToList();
        /// <summary>What goes with it.</summary>
        public IReadOnlyList<string> Goes => goes;
        /// <summary>What else is to be known.</summary>
        public IReadOnlyList<string> Notes => notes.Distinct().ToList();

        // One of the files that name it.
        void Look(AttackKind kind, CatalogGraph graph, string file)
        {
            var asset = AssetDatabase.LoadMainAssetAtPath(file);
            if (asset && CatalogGraph.IsData(asset) && !graph.Names(asset).Contains(Attack)) { stale.Add(asset); return; }
            if (moves && asset == moves) { LookAtMoves(kind, file); return; }
            if (order != null && asset == order.Main)
            {
                if (order.Attacks.All(a => a == Attack)) obstacles.Add((file, $"has no other one in {order.Title}"));
                int named = 0;
                foreach (var holder in CatalogGraph.Holders(asset)) CatalogGraph.References(holder, field => { if (field.objectReferenceValue == Attack) named++; return false; });
                if (named > order.Attacks.Count(a => a == Attack)) obstacles.Add((file, $"names it outside of {order.Title} too"));
                return;
            }
            if (asset is Moveset other) obstacles.Add((file, $"does it in {string.Join(", ", MovesetEdit.OwnMoves(other, Attack).Select(m => m.name).Concat(MovesetEdit.OwnSituations(other, Attack).Select(s => s.name)))}"));
            else obstacles.Add((file, file.EndsWith(".unity", StringComparison.OrdinalIgnoreCase) || !asset ? "it is in there" : "refers to it"));
        }

        void LookAtMoves(AttackKind kind, string file)
        {
            var uses = MovesetEdit.Uses<ScriptableObject>(moves).Where(u => u.Key != Attack && kind.AttackType.IsInstanceOfType(u.Key)).ToList();
            foreach (var move in MovesetEdit.OwnMoves(moves, Attack))
            {
                var with = uses.Where(u => u.Value.Contains(move.name)).Select(u => u.Key.name).ToList();
                if (with.Count > 0) obstacles.Add((file, $"does it in {move.name}, together with {string.Join(", ", with)}. Take it out of that move first"));
                else going.Add(move);
            }
            foreach (var situation in MovesetEdit.OwnSituations(moves, Attack)) obstacles.Add((file, $"names it in the situation {situation.name}"));
            foreach (var move in going.Where(m => !MovesetEdit.Replaces(moves, m)))
            {
                foreach (var situation in moves.situations.Where(s => s.when == SituationTrigger.AfterMove && s.afterMoves.Count > 0 && s.afterMoves.TrueForAll(m => m == move.name)))
                    obstacles.Add((file, $"asks the situation {situation.name} only after {move.name}. Remove it, or let it follow another move"));
                foreach (var heir in MovesetEdit.Descendants(moves).Where(h => MovesetEdit.OwnerOf(h, h.FindMove(move.name) ?? move) == moves || h.without.Contains(move.name)))
                    if (heir.without.Contains(move.name) || heir.situations.Exists(s => s.afterMoves.Contains(move.name) || s.bands.Exists(b => b.choices.Exists(c => c.move == move.name))))
                        obstacles.Add((AssetDatabase.GetAssetPath(heir), $"names the move {move.name}"));
            }
        }

        /// <summary>
        /// Moves the file to the trash, and takes out what goes with it. Undo knows nothing of files, so there is none for this,
        /// and none any more for what was changed before in the assets that are written. When the file cannot be moved,
        /// everything is as it was, and it throws.
        /// </summary>
        public void Do()
        {
            if (obstacles.Count > 0) throw new InvalidOperationException("It is still needed.");
            string path = AssetDatabase.GetAssetPath(Attack);
            var changed = new List<Object>(stale);
            Undo.IncrementCurrentGroup();
            int step = Undo.GetCurrentGroup();
            try
            {
                if (order != null)
                {
                    changed.AddRange(order.Files);
                    order.Set(order.Attacks.Where(a => a != Attack));
                }
                if (going.Count > 0) changed.Add(moves);
                foreach (var move in going) MovesetEdit.Remove(moves, move);
                if (run != null && !run.IsMontageFree && sections.Count > 0)
                {
                    changed.Add(run.Montage);
                    Undo.RegisterCompleteObjectUndo(run.Montage, "Delete Attack");
                    run.Montage.sections = run.Montage.sections.Except(sections).ToArray();
                    EditorUtility.SetDirty(run.Montage);
                }
                foreach (var one in changed) CatalogTwins.Save(one);
                if (CatalogRemoval.Trash(new[] { path }).Count > 0) throw new IOException($"{path} could not be moved to the trash.");
            }
            catch
            {
                Undo.RevertAllDownToGroup(step);
                foreach (var one in changed) { CatalogTwins.Save(one); if (one is Moveset set) set.Changed(); }
                throw;
            }
            foreach (var one in changed) foreach (var holder in CatalogGraph.Holders(one)) Undo.ClearUndo(holder);
            if (run is { IsMontageFree: true }) CatalogRemoval.Trash(new[] { AssetDatabase.GetAssetPath(run.Montage) });
        }
    }
}

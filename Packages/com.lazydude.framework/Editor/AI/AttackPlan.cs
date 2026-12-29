using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using LazyDude.Animation;
using LazyDude.Animation.EditorTools;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LazyDude.AI.EditorTools
{
    /// <summary>
    /// A new attack of an entry, made like one that it has: a copy of the attack asset, its sections in a montage, a copy of the
    /// move that uses the other one, and the places where that one is chosen. Without a moveset it gets its place in a list.
    /// </summary>
    sealed class AttackPlan
    {
        /// <summary>A stretch of distance in a situation where the other move is chosen.</summary>
        public sealed class Choice
        {
            public string situation;
            public int band;
            /// <summary>The new move is chosen there as well.</summary>
            public bool on = true;
            /// <summary>Metres.</summary>
            public float from, to;
            /// <summary>Per cent of the times that the other move is chosen there: now, and when both are.</summary>
            public float before, after;
        }

        readonly AttackKind kind;
        readonly CatalogGraph graph;
        readonly IReadOnlyList<Object> attacks;
        AttackSections into;

        /// <param name="kind">How its attacks play their montage.</param>
        /// <param name="graph">What the entries are made of.</param>
        /// <param name="entry">For whom it is made.</param>
        /// <param name="attacks">The attacks that it has.</param>
        /// <param name="moves">The moveset that it fights by; null for none.</param>
        /// <param name="order">The list that says which attack comes after which, when that is not said by a moveset; null for none.</param>
        public AttackPlan(AttackKind kind, CatalogGraph graph, Object entry, IEnumerable<Object> attacks, Moveset moves, AttackList order = null)
        {
            (this.kind, this.graph, Entry, Moves, Order) = (kind, graph, CatalogGraph.Main(entry), moves, order);
            this.attacks = attacks.Where(a => kind.Start(a) != null).ToList();
            var montage = this.attacks.Count > 0 ? kind.Montage(this.attacks[0]) : null;
            if (montage) Database = MontageChecks.DatabaseOf(montage, Entry as GameObject);
            if (this.attacks.Count > 0) SetLike(this.attacks[0]);
        }

        public Object Entry { get; }
        public Moveset Moves { get; }
        /// <summary>The attacks one after another, for one that has no moveset.</summary>
        public AttackList Order { get; }
        /// <summary>The new one comes into the list, behind the other one.</summary>
        public bool InOrder { get; set; } = true;
        /// <summary>Somebody does it once it is made: a move, or the list has it.</summary>
        public bool IsUsed => Move != null || Order != null && InOrder;
        /// <summary>Knows the clips of the character.</summary>
        public AnimationDatabase Database { get; }
        /// <summary>The attacks that a new one can be made like: those that play something.</summary>
        public IReadOnlyList<Object> Attacks => attacks;
        /// <summary>The attack that it is made like.</summary>
        public Object Like { get; private set; }
        /// <summary>The montage of that one.</summary>
        public MontageAsset Montage => kind.Montage(Like);
        /// <summary>What it plays.</summary>
        public RunDraft Draft { get; private set; }
        /// <summary>Its name, as the move is called.</summary>
        public string Name { get; set; } = "";
        /// <summary>The moves that use the other attack.</summary>
        public IReadOnlyList<string> Users { get; private set; }
        /// <summary>The move that the new one is made like; null: no move uses it yet.</summary>
        public string Move { get; private set; }
        /// <summary>Where that one is chosen.</summary>
        public IReadOnlyList<Choice> Choices { get; private set; } = Array.Empty<Choice>();

        /// <summary>Begins anew, like another attack.</summary>
        public void SetLike(Object attack)
        {
            string proposed = Like ? Proposed : "";
            Like = attack;
            Draft = new RunDraft(Montage, kind.Start(attack), Database);
            into = new AttackSections(graph, Entry, Montage, attacks.Select(kind.Montage));
            var uses = Moves ? MovesetEdit.Uses<ScriptableObject>(Moves).Where(u => kind.AttackType.IsInstanceOfType(u.Key)).ToDictionary(u => u.Key, u => u.Value) : new Dictionary<ScriptableObject, List<string>>();
            Users = uses.TryGetValue((ScriptableObject)attack, out var moves) ? moves : new List<string>();
            // By itself a move that has no other attack, and one of its own before an inherited one.
            SetMove(Users.OrderBy(m => uses.Values.Count(others => others.Contains(m))).ThenBy(m => Moves.moves.Exists(own => own.name == m) ? 0 : 1).FirstOrDefault());
            if (Name == proposed) Name = Proposed;
        }

        // The first free name after that of the other one.
        string Proposed
        {
            get
            {
                string start = kind.Start(Like);
                // In a list the files are what one sees, so it follows them when the section has another name.
                if (Order != null && Like.name.IndexOf(start, StringComparison.OrdinalIgnoreCase) < 0) start = Like.name.Substring(Like.name.IndexOf('_') + 1);
                string name = Regex.Replace(start.Replace('_', ' '), @" \d+$", "");
                int number = 2;
                while (into.Has(SectionOf($"{name} {number}")) || File.Exists(PathOf($"{name} {number}"))) number++;
                return $"{name} {number}";
            }
        }

        /// <summary>Makes the new move like another one; null for no move.</summary>
        public void SetMove(string move)
        {
            Move = move;
            var found = new List<Choice>();
            if (move != null)
                foreach (var situation in Moves.AllSituations)
                    for (int i = 0; i < situation.bands.Count; i++)
                        if (situation.bands[i].choices.FirstOrDefault(c => c.move == move) is { weight: > 0f } choice)
                        {
                            float total = situation.bands[i].choices.Sum(c => c.weight);
                            found.Add(new Choice { situation = situation.name, band = i, from = situation.StartOf(i), to = situation.EndOf(i), before = choice.weight / total * 100f, after = choice.weight / (total + choice.weight) * 100f });
                        }
            Choices = found;
        }

        /// <summary>Whoever else fights by the moveset or takes the list over, and so gets the new one as well.</summary>
        public List<string> AlsoFor()
        {
            if (Order != null) return InOrder ? Order.Followers.Select(f => f.name).ToList() : new List<string>();
            if (!Moves || Move == null) return new List<string>();
            return graph.UsersOf(Moves, Entry).Select(u => CatalogGraph.Main(u.entry).name).Distinct().ToList();
        }

        #region Names
        static string SectionOf(string name) => name.Trim().Replace(' ', '_');
        /// <summary>Its first section.</summary>
        public string Section => SectionOf(Name);
        /// <summary>The montage that gets the sections.</summary>
        public string Into => into.Name;
        /// <summary>That montage does not exist yet.</summary>
        public bool IsIntoNew => !into.Existing;
        /// <summary>The file of the new attack.</summary>
        public string Path => PathOf(Name);

        // Where the name of the other one has its section, the new one has its own.
        string PathOf(string name)
        {
            var users = graph.UsersOf(Like, Entry).Select(u => CatalogGraph.Main(u.entry).name).Distinct().ToList();
            string folder = CatalogFile.FolderOf(Like), file = Like.name, old = kind.Start(Like), section = SectionOf(name);
            if (users.Count > 0) folder = CatalogNames.For(Like.name, users, Entry.name).Folder(folder);
            int at = file.IndexOf(old, StringComparison.OrdinalIgnoreCase);
            file = at >= 0 ? file.Substring(0, at) + section + file.Substring(at + old.Length) : file.IndexOf('_') is > 0 and var cut ? file.Substring(0, cut + 1) + section : section;
            return $"{folder}/{file}.asset";
        }

        /// <summary>Everything that speaks against it, one sentence each; empty when it can be made.</summary>
        public List<string> Problems()
        {
            var problems = new List<string>();
            string path = Path;
            if (string.IsNullOrWhiteSpace(Name)) problems.Add("It needs a name.");
            else if (CatalogNames.Problem(CatalogFile.FolderOf(path), Name.Trim(), ".asset") is { } wrong) problems.Add(wrong);
            else if (File.Exists(path)) problems.Add($"There is a file {System.IO.Path.GetFileNameWithoutExtension(path)} already. Choose another name.");
            else if (Draft.Build(Section).FirstOrDefault(s => into.Has(s.name)) is { } taken) problems.Add($"{Into} has a section {taken.name} already. Choose another name.");
            else if (Move != null && Moves.FindMove(Name.Trim()) != null) problems.Add($"There is a move {Name.Trim()} already. Choose another name.");
            problems.AddRange(Draft.Problems());
            return problems;
        }
        #endregion

        /// <summary>
        /// Makes it. One step of Undo takes back what was changed; the new files stay, since Redo needs them. When something goes
        /// wrong everything is as it was, and it throws.
        /// </summary>
        /// <param name="farther">Metres that it reaches farther than the other one.</param>
        /// <returns>What was made.</returns>
        public CatalogMade Make(float farther)
        {
            if (Problems().FirstOrDefault() is { } problem) throw new InvalidOperationException(problem);
            foreach (var (clip, bone) in Draft.Striking().Distinct().ToList()) ClipChoice.Record(Database, clip, bone);
            var twins = new CatalogTwins();
            var changed = new List<Object>();
            int step = -1;
            try
            {
                var attack = twins.Copy(Like, Path);
                Undo.IncrementCurrentGroup();
                step = Undo.GetCurrentGroup();
                if (into.Existing) changed.Add(into.Existing);
                kind.Point(attack, into.Add(Draft.Build(Section), twins), Section);
                EditorUtility.SetDirty(attack);
                CatalogTwins.Save(attack);
                if (Move != null)
                {
                    changed.Add(Moves);
                    var move = MovesetEdit.Copy(Moves, Moves.FindMove(Move), Name.Trim(), Like, attack, task => kind.FitMove(attack, task, farther));
                    foreach (var choice in Choices.Where(c => c.on)) MovesetEdit.ChooseBeside(Moves, choice.situation, choice.band, Move, move);
                    CatalogTwins.Save(Moves);
                }
                if (Order != null && InOrder)
                {
                    changed.AddRange(Order.Files);
                    Order.Set(Order.With(attack, Like));
                }
                Undo.SetCurrentGroupName($"New Attack {Name.Trim()}");
                Undo.CollapseUndoOperations(step);
                Undo.IncrementCurrentGroup();
                return CatalogMade.Of(Entry, changed, twins.Made);
            }
            catch
            {
                if (step >= 0)
                {
                    Undo.RevertAllDownToGroup(step);
                    foreach (var one in changed) CatalogTwins.Save(one);
                    if (Moves) Moves.Changed();
                }
                twins.TakeBack();
                throw;
            }
        }
    }
}

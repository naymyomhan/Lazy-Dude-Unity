using System;
using System.Collections.Generic;
using System.Linq;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEngine;

namespace LazyDude.AI.EditorTools
{
    /// <summary>Changes a moveset. Every change can be undone, and counts at once while the game runs.</summary>
    public static class MovesetEdit
    {
        /// <summary>Distances are set in steps of so many metres, and no stretch is shorter than <see cref="Shortest"/>.</summary>
        public const float Step = 0.1f, Shortest = 0.2f;

        /// <summary>Does something to a moveset that can be undone.</summary>
        public static void Change(Moveset set, string what, Action change) => Change(new[] { set }, what, change);

        static void Change(IEnumerable<Moveset> sets, string what, Action change)
        {
            var all = sets.ToArray();
            Undo.RegisterCompleteObjectUndo(all, what);
            change();
            foreach (var set in all) { EditorUtility.SetDirty(set); set.Changed(); }
        }

        #region The family
        /// <summary>All movesets of the project that are based on this one, directly or not.</summary>
        public static List<Moveset> Descendants(Moveset set) => All().Where(s => s != set && s.DescendsFrom(set)).OrderBy(s => s.name).ToList();

        static IEnumerable<Moveset> All() => AssetDatabase.FindAssets("t:Moveset").Select(id => AssetDatabase.LoadAssetAtPath<Moveset>(AssetDatabase.GUIDToAssetPath(id))).Where(s => s);

        /// <summary>Where a move of the moveset comes from: itself, or the nearest one it is based on.</summary>
        public static Moveset OwnerOf(Moveset set, Move move) => Chain(set).FirstOrDefault(s => s.moves.Contains(move));
        /// <summary>Where a situation of the moveset comes from.</summary>
        public static Moveset OwnerOf(Moveset set, Situation situation) => Chain(set).FirstOrDefault(s => s.situations.Contains(situation));
        /// <summary>It takes the place of an inherited one with the same name.</summary>
        public static bool Replaces(Moveset set, Move move) => set.basedOn && set.moves.Contains(move) && set.basedOn.FindMove(move.name) != null;
        /// <inheritdoc cref="Replaces(Moveset, Move)"/>
        public static bool Replaces(Moveset set, Situation situation) => set.basedOn && set.situations.Contains(situation) && set.basedOn.FindSituation(situation.name) != null;

        /// <summary>The moveset, the one it is based on, and so on.</summary>
        public static IEnumerable<Moveset> Chain(Moveset set)
        {
            var seen = new HashSet<Moveset>();
            for (; set && seen.Add(set); set = set.basedOn) yield return set;
        }

        /// <summary>A copy of an inherited move, to do it in its own way.</summary>
        public static Move Override(Moveset set, Move inherited)
        {
            var owner = OwnerOf(set, inherited);
            Move own = null;
            FromCopy(owner, copy => own = copy.moves[owner.moves.IndexOf(inherited)]);
            Change(set, "Change Inherited Move", () => set.moves.Add(own));
            return own;
        }

        /// <summary>A copy of an inherited situation, to answer it in its own way. One that is switched off stays so.</summary>
        public static Situation Override(Moveset set, Situation inherited)
        {
            var owner = OwnerOf(set, inherited);
            Situation own = null;
            FromCopy(owner, copy => own = copy.situations[owner.situations.IndexOf(inherited)]);
            bool isOff = set.IsOff(inherited.name);
            Change(set, "Change Inherited Situation", () =>
            {
                set.situations.Add(own);
                if (isOff && !set.off.Contains(own.name)) set.off.Add(own.name);
            });
            return own;
        }

        // The parts of a copied asset are parts of their own.
        static void FromCopy(Moveset set, Action<Moveset> take)
        {
            var copy = UnityEngine.Object.Instantiate(set);
            take(copy);
            UnityEngine.Object.DestroyImmediate(copy);
        }

        /// <summary>Has an inherited move or situation no more, or has it again.</summary>
        public static void GoWithout(Moveset set, string name, bool without) => Change(set, without ? "Go Without" : "Take Back", () =>
        {
            set.without.RemoveAll(w => w == name);
            if (without) set.without.Add(name);
            if (without && !set.situations.Exists(s => s.name == name)) set.off.RemoveAll(o => o == name);
        });

        /// <summary>
        /// Switches a situation on or off, its own or an inherited one, only for this moveset and those based on it. One that
        /// the moveset it comes from has switched off gets a copy here, which is on.
        /// </summary>
        public static void Switch(Moveset set, string situation, bool on)
        {
            if (on != set.IsOff(situation)) return;
            if (on && !set.situations.Exists(s => s.name == situation) && set.basedOn && set.basedOn.IsOff(situation)) Override(set, set.FindSituation(situation));
            Change(set, on ? "Switch Situation On" : "Switch Situation Off", () =>
            {
                set.off.RemoveAll(o => o == situation);
                if (!on) set.off.Add(situation);
            });
        }

        /// <summary>The moveset whose phases a moveset belongs to, as the first one or as a later one; itself when there is no other.</summary>
        public static Moveset PhasesOf(Moveset set)
        {
            bool Leads(Moveset one) => one && one != set && one.Phases.Any(p => p.moveset == set);
            return Chain(set).FirstOrDefault(Leads) ?? All().FirstOrDefault(Leads) ?? set;
        }

        /// <summary>Gives a moveset a copy of the phases that it inherits, to have them in its own way.</summary>
        public static void OwnPhases(Moveset set)
        {
            if (set.WithPhases == set) return;
            List<FightPhase> own = null;
            string begins = set.Opening;
            FromCopy(set.WithPhases, copy => own = copy.phases);
            Change(set, "Change Inherited Phases", () => (set.phases, set.beginsWith, set.ownPhases) = (own, begins, true));
        }

        /// <summary>Chooses the move with which a fight begins.</summary>
        /// <param name="move">Its name; empty for none.</param>
        public static void BeginWith(Moveset set, string move)
        {
            OwnPhases(set);
            Change(set, "Change Begins With", () => (set.beginsWith, set.ownPhases) = (move, true));
        }

        /// <summary>Adds a phase after the last one. Without a moveset it is not complete yet.</summary>
        public static FightPhase AddPhase(Moveset set, Moveset moveset)
        {
            OwnPhases(set);
            var phase = new FightPhase { name = $"Phase {set.phases.Count + 2}", moveset = moveset };
            Change(set, "Add Phase", () => { set.phases.Add(phase); set.ownPhases = true; });
            return phase;
        }

        /// <summary>Takes a phase out. The moveset that it used stays in the project.</summary>
        public static void RemovePhase(Moveset set, int index)
        {
            OwnPhases(set);
            Change(set, "Remove Phase", () => set.phases.RemoveAt(index));
        }

        /// <summary>
        /// The assets of one kind that the moves of a moveset name, at any depth, with the moves that do: an attack that two
        /// moves use is there once. In the order of the moves.
        /// </summary>
        public static Dictionary<T, List<string>> Uses<T>(Moveset set) where T : UnityEngine.Object
        {
            var uses = new Dictionary<T, List<string>>();
            if (!set) return uses;
            foreach (var (part, named) in Named(set, set.AllMoves))
                foreach (var asset in named.OfType<T>())
                {
                    if (!uses.TryGetValue(asset, out var moves)) uses[asset] = moves = new List<string>();
                    if (!moves.Contains(((Move)part).name)) moves.Add(((Move)part).name);
                }
            return uses;
        }

        /// <summary>The moves of its own that name an asset, at any depth; the inherited ones are not among them.</summary>
        internal static List<Move> OwnMoves(Moveset set, UnityEngine.Object asset) => Named(set, set.moves).Where(p => p.assets.Contains(asset)).Select(p => (Move)p.part).ToList();
        /// <summary>The situations of its own that name an asset, for example in a condition.</summary>
        internal static List<Situation> OwnSituations(Moveset set, UnityEngine.Object asset) => Named(set, set.situations).Where(p => p.assets.Contains(asset)).Select(p => (Situation)p.part).ToList();

        /// <summary>The assets that inherited moves and situations of a moveset name, also those of situations that are switched off.</summary>
        internal static List<UnityEngine.Object> Inherited(Moveset set) => Named(set, InheritedParts(set)).SelectMany(p => p.assets).Distinct().ToList();

        /// <summary>Gives a moveset a copy of every inherited move and situation that names an asset.</summary>
        internal static void OverrideWith(Moveset set, UnityEngine.Object asset)
        {
            foreach (var part in Named(set, InheritedParts(set)).Where(p => p.assets.Contains(asset)).Select(p => p.part))
                if (part is Move move) Override(set, move); else if (part is Situation situation) Override(set, situation); else OwnPhases(set);
        }

        static List<object> InheritedParts(Moveset set) => !set.basedOn ? new List<object>()
            : set.AllMoves.Where(m => !set.moves.Contains(m)).Concat<object>(set.KnownSituations.Where(s => !set.situations.Contains(s))).Concat(set.WithPhases != set ? set.Phases : Array.Empty<FightPhase>()).ToList();

        // The assets that moves, situations and phases of a moveset name, at any depth, wherever these come from.
        static List<(object part, List<UnityEngine.Object> assets)> Named(Moveset set, IEnumerable<object> parts)
        {
            var found = new List<(object, List<UnityEngine.Object>)>();
            var opened = new Dictionary<Moveset, SerializedObject>();
            foreach (var part in parts)
            {
                var (owner, list, index) = part switch
                {
                    Move move when OwnerOf(set, move) is var of => (of, "moves", of.moves.IndexOf(move)),
                    Situation situation when OwnerOf(set, situation) is var of => (of, "situations", of.situations.IndexOf(situation)),
                    _ => (set.WithPhases, "phases", set.WithPhases.phases.IndexOf((FightPhase)part)),
                };
                if (!opened.TryGetValue(owner, out var data)) opened[owner] = data = new SerializedObject(owner);
                var field = data.FindProperty(list).GetArrayElementAtIndex(index);
                var end = field.GetEndProperty();
                var assets = new List<UnityEngine.Object>();
                for (bool inside = true; field.Next(inside) && !SerializedProperty.EqualContents(field, end);)
                {
                    inside = field.propertyType is SerializedPropertyType.Generic or SerializedPropertyType.ManagedReference;
                    if (field.propertyType == SerializedPropertyType.ObjectReference && field.objectReferenceValue is { } asset && asset) assets.Add(asset);
                }
                found.Add((part, assets));
            }
            foreach (var data in opened.Values) data.Dispose();
            return found;
        }
        #endregion

        #region Moves and situations
        static string Free(string name, Func<string, bool> taken)
        {
            if (!taken(name)) return name;
            int number = 2;
            while (taken($"{name} {number}")) number++;
            return $"{name} {number}";
        }

        /// <summary>Gives a new moveset the footwork that every fight needs, and one situation that holds always.</summary>
        public static void Begin(Moveset set)
        {
            set.moves.Add(new Move { name = "Close In", does = new ApproachTargetTask() });
            set.moves.Add(new Move { name = "Circle", does = new WalkAroundTask() });
            set.moves.Add(new Move { name = "Back Off", does = new BackOffTask(), cooldown = 4f });
            MoveBand Band(float until, params (string move, float weight)[] choices) => new MoveBand { until = until, choices = choices.Select(c => new MoveChoice { move = c.move, weight = c.weight }).ToList() };
            set.situations.Add(new Situation { name = "Always", endless = true, bands = { Band(2f, ("Back Off", 50f), ("Circle", 50f)), Band(4f, ("Circle", 100f)), Band(8f, ("Close In", 100f)) } });
            set.Changed();
        }

        /// <summary>Adds a move that does something.</summary>
        public static Move AddMove(Moveset set, string name, StateTask does)
        {
            var move = new Move { name = Free(name, n => set.FindMove(n) != null), does = does };
            Change(set, "Add Move", () => set.moves.Add(move));
            return move;
        }

        /// <summary>Adds a situation that holds at every distance, and starts out with the first move that is no attack.</summary>
        public static Situation AddSituation(Moveset set, string name = "Situation")
        {
            var situation = new Situation { name = Free(name, n => set.FindSituation(n) != null), endless = true, bands = { new MoveBand() } };
            if ((set.AllMoves.FirstOrDefault(m => m.Kind != MoveKind.Attack) ?? set.AllMoves.FirstOrDefault()) is { } move) situation.bands[0].choices.Add(new MoveChoice { move = move.name, weight = 100f });
            Change(set, "Add Situation", () => set.situations.Insert(0, situation));
            return situation;
        }

        /// <summary>
        /// Takes a move over from another moveset, with everything that it does at the same time, and chooses it in a stretch of
        /// distance. The assets that it names stay the same ones.
        /// </summary>
        public static Move Take(Moveset set, Moveset from, Move move, MoveBand into)
        {
            var owner = OwnerOf(from, move);
            Move own = null;
            FromCopy(owner, copy => own = copy.moves[owner.moves.IndexOf(move)]);
            own.name = Free(move.name, n => set.FindMove(n) != null);
            Change(set, "Take Move", () => { set.moves.Add(own); Choose(into, own); });
            return own;
        }

        /// <summary>
        /// Copies a move, its own or an inherited one, and names another asset in it wherever it names the old one. The move that
        /// it is made like stays as it is.
        /// </summary>
        /// <param name="fit">Gets every task of the new move.</param>
        internal static Move Copy(Moveset set, Move like, string name, UnityEngine.Object old, UnityEngine.Object now, Action<StateTask> fit)
        {
            var owner = OwnerOf(set, like);
            Move twin = null;
            FromCopy(owner, copy =>
            {
                copy.moves = new List<Move> { copy.moves[owner.moves.IndexOf(like)] };
                copy.situations.Clear();
                CatalogGraph.References(copy, field =>
                {
                    if (field.objectReferenceValue != old) return false;
                    field.objectReferenceValue = now;
                    return true;
                });
                twin = copy.moves[0];
            });
            twin.name = name;
            foreach (var task in twin.beside.Prepend(twin.does)) if (task != null) fit(task);
            Change(set, "New Move", () => set.moves.Insert(owner == set ? set.moves.IndexOf(like) + 1 : set.moves.Count, twin));
            return twin;
        }

        /// <summary>Chooses a move beside another one, as often as that one. An inherited situation becomes its own for that.</summary>
        internal static void ChooseBeside(Moveset set, string situation, int band, string like, Move move)
        {
            var row = set.FindSituation(situation);
            if (!set.situations.Contains(row)) row = Override(set, row);
            Change(set, "Choose Move", () =>
            {
                var choices = row.bands[band].choices;
                int at = choices.FindIndex(c => c.move == like);
                choices.Insert(at + 1, new MoveChoice { move = move.name, weight = choices[at].weight });
            });
        }

        /// <summary>Chooses a move in a stretch of distance, as often as the others there on average.</summary>
        internal static void Choose(MoveBand band, Move move) => band.choices.Add(new MoveChoice { move = move.name, weight = Mathf.Max(1f, band.choices.Count == 0 ? 100f : band.choices.Average(c => c.weight)) });

        /// <summary>Copies a move of its own.</summary>
        public static Move Duplicate(Moveset set, Move move)
        {
            Move twin = null;
            int index = set.moves.IndexOf(move);
            FromCopy(set, copy => twin = copy.moves[index]);
            twin.name = Free(move.name, n => set.FindMove(n) != null);
            Change(set, "Duplicate Move", () => set.moves.Insert(index + 1, twin));
            return twin;
        }

        /// <summary>Copies a situation of its own.</summary>
        public static Situation Duplicate(Moveset set, Situation situation)
        {
            Situation twin = null;
            int index = set.situations.IndexOf(situation);
            FromCopy(set, copy => twin = copy.situations[index]);
            twin.name = Free(situation.name, n => set.FindSituation(n) != null);
            Change(set, "Duplicate Situation", () => set.situations.Insert(index + 1, twin));
            return twin;
        }

        /// <summary>
        /// Removes a move of its own. When it took the place of an inherited one, that one is back; otherwise nothing chooses it
        /// any more. A situation that is only asked after this move keeps its name: without one it would be asked after every attack.
        /// </summary>
        public static void Remove(Moveset set, Move move) => Change(set, "Remove Move", () =>
        {
            set.moves.Remove(move);
            set.Changed();
            if (set.FindMove(move.name) != null) return;
            foreach (var band in set.situations.SelectMany(s => s.bands)) band.choices.RemoveAll(c => c.move == move.name);
            foreach (var situation in set.situations.Where(s => s.afterMoves.Any(m => m != move.name))) situation.afterMoves.RemoveAll(m => m == move.name);
        });

        /// <summary>Removes a situation of its own. When it took the place of an inherited one, that one is back.</summary>
        public static void Remove(Moveset set, Situation situation) => Change(set, "Remove Situation", () =>
        {
            set.situations.Remove(situation);
            set.off.RemoveAll(o => o == situation.name);
        });

        /// <summary>
        /// Whether <see cref="Shift"/> does anything. One that takes the place of an inherited one stays in that place, and none
        /// goes behind the last inherited one, which holds for everything that is left.
        /// </summary>
        public static bool CanShift(Moveset set, Situation situation, int by)
        {
            if (!set.situations.Contains(situation) || Replaces(set, situation)) return false;
            int to = set.KnownSituations.ToList().IndexOf(situation) + by;
            return to >= 0 && to < set.KnownSituations.Count - (set.basedOn && set.KnownSituations.Any(s => !IsNew(set, s)) ? 1 : 0);
        }

        static bool IsNew(Moveset set, Situation situation) => set.situations.Contains(situation) && !Replaces(set, situation);

        /// <summary>Asks a situation of its own earlier or later. Past an inherited one, it is asked before the one that follows from then on.</summary>
        public static void Shift(Moveset set, Situation situation, int by)
        {
            if (!CanShift(set, situation, by)) return;
            var order = set.KnownSituations.ToList();
            int to = order.IndexOf(situation) + by;
            order.Remove(situation);
            order.Insert(to, situation);
            Change(set, "Move Situation", () =>
            {
                foreach (var own in order.Where(s => IsNew(set, s)).ToList()) own.before = order.Skip(order.IndexOf(own) + 1).FirstOrDefault(s => !IsNew(set, s))?.name ?? "";
                set.situations = order.Where(set.situations.Contains).ToList();
            });
        }

        /// <summary>Gives a move another name, everywhere: also where it is chosen, where a phase begins with it, and in every moveset that is based on this one.</summary>
        /// <returns>False when the name is empty or taken.</returns>
        public static bool Rename(Moveset set, Move move, string name)
        {
            string old = move.name;
            if (string.IsNullOrWhiteSpace(name) || name == old || set.FindMove(name) != null) return false;
            var heirs = Replaces(set, move) ? new List<Moveset>() : Descendants(set);
            var phases = All().Append(set).Distinct().SelectMany(s => s.phases.Where(p => p.beginsWith == old && (p.moveset == set || heirs.Contains(p.moveset))).Select(p => (of: s, phase: p))).ToList();
            Change(heirs.Prepend(set).Concat(phases.Select(p => p.of)).Distinct(), "Rename Move", () =>
            {
                foreach (var one in heirs.Prepend(set)) if (one.beginsWith == old) one.beginsWith = name;
                foreach (var (_, phase) in phases) phase.beginsWith = name;
                foreach (var one in heirs.Prepend(set))
                {
                    foreach (var known in one.moves.Where(m => m.name == old)) known.name = name;
                    foreach (var choice in one.situations.SelectMany(s => s.bands).SelectMany(b => b.choices).Where(c => c.move == old)) choice.move = name;
                    foreach (var known in one.situations) Replace(known.afterMoves, old, name);
                    Replace(one.without, old, name);
                }
            });
            return true;
        }

        /// <summary>Gives a situation another name, also in every moveset that is based on this one.</summary>
        /// <returns>False when the name is empty or taken.</returns>
        public static bool Rename(Moveset set, Situation situation, string name)
        {
            string old = situation.name;
            if (string.IsNullOrWhiteSpace(name) || name == old || set.FindSituation(name) != null) return false;
            var heirs = Replaces(set, situation) ? new List<Moveset>() : Descendants(set);
            Change(heirs.Prepend(set), "Rename Situation", () =>
            {
                foreach (var one in heirs.Prepend(set))
                {
                    foreach (var known in one.situations)
                    {
                        if (known.name == old) known.name = name;
                        if (known.before == old) known.before = name;
                    }
                    Replace(one.without, old, name);
                    Replace(one.off, old, name);
                }
            });
            return true;
        }

        static void Replace(List<string> names, string old, string name) { for (int i = 0; i < names.Count; i++) if (names[i] == old) names[i] = name; }
        #endregion

        #region Distances and shares
        /// <summary>Moves an edge between two stretches: 0 is where the first one begins, 1 where it ends, and so on. It stays between its neighbours.</summary>
        public static void SetEdge(Situation situation, int edge, float metres)
        {
            float low = edge == 0 ? 0f : situation.StartOf(edge - 1) + Shortest;
            float high = edge >= situation.bands.Count ? float.PositiveInfinity : situation.EndOf(edge) - Shortest;
            metres = Mathf.Clamp(Mathf.Round(metres / Step) * Step, low, Mathf.Max(low, high));
            if (edge == 0) situation.from = metres; else situation.bands[edge - 1].until = metres;
        }

        /// <summary>Per cent of the times that a choice is made, as long as nothing speaks against any of them.</summary>
        public static float ShareOf(MoveBand band, int choice)
        {
            float total = band.choices.Sum(c => c.weight);
            return total > 0f ? band.choices[choice].weight / total * 100f : 0f;
        }

        /// <summary>Moves the border between two choices; the others keep their share.</summary>
        /// <param name="band">The stretch.</param>
        /// <param name="left">The choice before the border.</param>
        /// <param name="right">The one behind it.</param>
        /// <param name="percent">Where the border lies, from 0 to 100.</param>
        public static void SetBorder(MoveBand band, MoveChoice left, MoveChoice right, float percent)
        {
            float total = band.choices.Sum(c => c.weight), before = band.choices.Take(band.choices.IndexOf(left)).Sum(c => c.weight), both = left.weight + right.weight;
            // One per cent at least stays for each: a border that nobody sees cannot be pulled back.
            float least = Mathf.Min(total * 0.01f, both * 0.5f);
            left.weight = Mathf.Clamp(Mathf.Round(percent - before / total * 100f) * 0.01f * total, least, both - least);
            right.weight = both - left.weight;
        }

        /// <summary>Cuts a stretch in two that choose the same.</summary>
        public static void Split(Moveset set, Situation situation, int band, float at) => Change(set, "Split Distance", () =>
        {
            var whole = situation.bands[band];
            var near = new MoveBand { choices = whole.choices.Select(c => new MoveChoice { move = c.move, weight = c.weight }).ToList() };
            float start = situation.StartOf(band), end = situation.EndOf(band);
            near.until = Mathf.Clamp(Mathf.Round(at / Step) * Step, start + Shortest, float.IsPositiveInfinity(end) ? float.MaxValue : Mathf.Max(start + Shortest, end - Shortest));
            if (whole.until <= near.until) whole.until = near.until + 4f;
            situation.bands.Insert(band, near);
        });

        /// <summary>Removes a stretch; the one before it, or else the one after it, takes its place.</summary>
        public static void RemoveBand(Moveset set, Situation situation, int band) => Change(set, "Remove Distance", () =>
        {
            if (band > 0 && !(situation.endless && band == situation.bands.Count - 1)) situation.bands[band - 1].until = situation.bands[band].until;
            situation.bands.RemoveAt(band);
        });
        #endregion
    }
}

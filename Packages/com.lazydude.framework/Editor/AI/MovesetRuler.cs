using System;
using System.Collections.Generic;
using System.Linq;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.AI.EditorTools
{
    /// <summary>
    /// The situations of a moveset as lanes on a ruler of distance: every lane shows what is chosen where, and how often. The
    /// edges between distances and the borders between moves can be dragged.
    /// </summary>
    class MovesetRuler : VisualElement
    {
        // The ruler goes on behind the last edge, so that one can pull it farther and sees what is endless.
        const float Behind = 1.35f, Least = 6f;
        // So many pixels a text needs per letter, with its margins.
        const float Letter = 6.3f, Margins = 8f;
        // And so many a number of the ruler.
        const float TickRoom = 30f;

        readonly Action<Situation, int> select;
        readonly Action<Situation, DropdownMenu, int, float> fillMenu;
        readonly Action<Situation, bool> turn;
        readonly Action changed;
        readonly VisualElement axis = EditorUi.Box("ruler__axis"), lanes = EditorUi.Box("ruler__lanes"), marks = EditorUi.Box("ruler__marks");
        readonly VisualElement space = EditorUi.Box("ruler__space", new Label("personal space") { pickingMode = PickingMode.Ignore }), target = EditorUi.Box("ruler__target", new Label());
        readonly Dictionary<(string situation, int band), VisualElement> shown = new Dictionary<(string, int), VisualElement>();

        /// <summary>The parts of a situation that its name is followed by.</summary>
        internal Func<Situation, IReadOnlyList<PartLabel>> PartsOf { get; set; } = _ => Array.Empty<PartLabel>();

        /// <summary>How far it goes.</summary>
        public float Metres => length;

        Moveset set;
        float length = Least;
        VisualElement lit;

        /// <param name="select">A situation was clicked, and one of its stretches, or -1.</param>
        /// <param name="fillMenu">Fills the context menu of a situation, for one of its stretches (or -1) and a distance.</param>
        /// <param name="turn">Switches a situation on or off.</param>
        /// <param name="changed">Something was dragged to its new place.</param>
        public MovesetRuler(Action<Situation, int> select, Action<Situation, DropdownMenu, int, float> fillMenu, Action<Situation, bool> turn, Action changed)
        {
            (this.select, this.fillMenu, this.turn, this.changed) = (select, fillMenu, turn, changed);
            AddToClassList("ruler");
            marks.pickingMode = space.pickingMode = target.pickingMode = PickingMode.Ignore;
            target.Q<Label>().pickingMode = PickingMode.Ignore;
            marks.Add(space);
            marks.Add(target);
            Add(EditorUi.Box("ruler__head", EditorUi.Box("ruler__corner"), axis));
            axis.RegisterCallback<GeometryChangedEvent>(e => { if (e.oldRect.width != e.newRect.width) Ticks(); });
            var scroll = new ScrollView();
            scroll.AddToClassList("tool__grow");
            scroll.Add(EditorUi.Box("ruler__body", lanes, marks));
            Add(scroll);
        }

        /// <summary>Shows a moveset.</summary>
        /// <param name="moveset">The moveset.</param>
        /// <param name="selected">The situation that is selected, or null.</param>
        /// <param name="selectedBand">Its selected stretch, or -1.</param>
        /// <param name="move">The move that is selected; it stands out everywhere.</param>
        public void Show(Moveset moveset, Situation selected, int selectedBand, Move move)
        {
            set = moveset;
            lanes.Clear();
            shown.Clear();
            lit = null;
            if (!set) return;
            length = Mathf.Max(Least, set.KnownSituations.SelectMany(s => Enumerable.Range(0, s.bands.Count).Select(s.EndOf)).Where(e => !float.IsPositiveInfinity(e)).DefaultIfEmpty(0f).Max() * Behind);
            // The start of an endless stretch behind everything else has to be on it as well.
            length = Mathf.Max(length, set.KnownSituations.Where(s => s.bands.Count > 0).Select(s => s.StartOf(s.bands.Count - 1)).DefaultIfEmpty(0f).Max() * Behind);
            Ticks();
            foreach (var group in new[] { SituationTrigger.Event, SituationTrigger.AfterMove, SituationTrigger.NextMove })
            {
                var some = set.KnownSituations.Where(s => s.when == group).ToList();
                if (some.Count == 0) continue;
                lanes.Add(EditorUi.Text(MovesetText.Group(group), "ruler__group"));
                foreach (var situation in some) lanes.Add(Lane(situation, situation == selected, selectedBand, move));
            }
            space.style.left = Length.Percent(set.Space / length * 100f);
            EditorUi.Show(space, set.Space > 0f);
            ShowTarget(null, null, -1);
        }

        void Ticks()
        {
            axis.Clear();
            float wide = axis.contentRect.width is > 0f and var known ? known : 400f;
            float step = new[] { 1f, 2f, 5f, 10f, 20f, 50f, 100f }.FirstOrDefault(s => s / length * wide >= TickRoom);
            if (step == 0f) step = length;
            for (float at = 0f; at <= length - step * 0.4f; at += step)
            {
                var tick = EditorUi.Text(at == 0f ? "0 m" : $"{at:0}", "ruler__tick");
                tick.style.left = Length.Percent(at / length * 100f);
                axis.Add(tick);
            }
        }

        /// <summary>Where the target of the character is that is followed, and what it chooses from. Null when none is.</summary>
        public void ShowTarget(float? gap, string situation, int band)
        {
            bool visible = gap is { } metres && !float.IsPositiveInfinity(metres);
            EditorUi.Show(target, visible);
            if (visible)
            {
                target.style.left = Length.Percent(Mathf.Min(1f, gap.Value / length) * 100f);
                target.Q<Label>().text = $"target {gap.Value:0.0} m";
            }
            var now = situation != null && shown.TryGetValue((situation, band), out var found) ? found : null;
            if (now == lit) return;
            lit?.RemoveFromClassList("band--lit");
            now?.AddToClassList("band--lit");
            lit = now;
        }

        #region Lanes
        VisualElement Lane(Situation situation, bool selected, int selectedBand, Move move)
        {
            bool own = set.situations.Contains(situation), off = set.IsOff(situation.name);
            var name = EditorUi.Box("ruler__name", new Label(situation.name));
            if (PartsOf(situation) is { Count: > 0 } parts) name.Add(EditorUi.Box("ruler__parts", parts.Select(p => (VisualElement)EditorUi.SmallBadge(p)).ToArray()));
            string when = MovesetText.When(situation);
            if (when != "") name.Add(EditorUi.Text(when, "ruler__when"));
            name.tooltip = (own ? MovesetEdit.Replaces(set, situation) ? "Takes the place of the inherited one.\n" : "" : $"Comes from {MovesetEdit.OwnerOf(set, situation)?.name}.\n") + when;
            var track = EditorUi.Box("ruler__track");
            for (int i = 0; i < situation.bands.Count; i++) track.Add(shown[(situation.name, i)] = Band(situation, i, own, selected && i == selectedBand, move));
            if (own) for (int i = 0; i <= situation.bands.Count; i++) if (i < situation.bands.Count || !situation.endless) track.Add(Edge(situation, i, track));
            var lane = EditorUi.Box("ruler__lane", MovesetText.Switch(off, on => turn(situation, on)), name, track);
            lane.EnableInClassList("ruler__lane--off", off);
            lane.EnableInClassList("ruler__lane--selected", selected);
            lane.EnableInClassList("ruler__lane--inherited", !own);
            name.RegisterCallback<PointerDownEvent>(e => { if (e.button == 0) select(situation, -1); });
            lane.AddManipulator(new ContextualMenuManipulator(e =>
            {
                float at = track.WorldToLocal(e.mousePosition).x / Mathf.Max(1f, track.contentRect.width) * length;
                fillMenu(situation, e.menu, situation.BandAt(at), at);
            }));
            return lane;
        }

        VisualElement Band(Situation situation, int index, bool own, bool selected, Move move)
        {
            var band = situation.bands[index];
            var box = EditorUi.Box("band");
            box.EnableInClassList("band--selected", selected);
            Place(box, situation, index);
            var known = band.choices.Where(c => c.weight > 0f).ToList();
            if (known.Count == 0) box.Add(EditorUi.Text("nothing", "band__nothing"));
            foreach (var choice in known)
            {
                var chosen = set.FindMove(choice.move);
                float share = MovesetEdit.ShareOf(band, band.choices.IndexOf(choice));
                var piece = EditorUi.Box("band__piece " + (chosen == null ? "move--lost" : MovesetText.ColourOf(chosen.Kind)), new Label { pickingMode = PickingMode.Ignore });
                piece.style.flexGrow = choice.weight;
                piece.tooltip = $"{choice.move}: {share:0.#} %\n{MovesetText.Distance(situation, index)}\n" + (chosen == null ? "There is no such move." : chosen.does?.Describe());
                piece.EnableInClassList("band__piece--quiet", move != null && move.name != choice.move);
                piece.RegisterCallback<GeometryChangedEvent>(e => Write(piece.Q<Label>(), choice.move, $"{share:0}", e.newRect.width));
                box.Add(piece);
                if (own && known.IndexOf(choice) < known.Count - 1) box.Add(Border(band, choice, known[known.IndexOf(choice) + 1], box));
            }
            box.RegisterCallback<PointerDownEvent>(e => { if (e.button == 0) select(situation, index); });
            return box;
        }

        void Place(VisualElement box, Situation situation, int index)
        {
            float start = situation.StartOf(index), end = Mathf.Min(length, situation.EndOf(index));
            box.style.left = Length.Percent(start / length * 100f);
            box.style.width = Length.Percent(Mathf.Max(0f, end - start) / length * 100f);
            box.EnableInClassList("band--endless", float.IsPositiveInfinity(situation.EndOf(index)));
        }

        static void Write(Label label, string move, string share, float width)
            => label.text = width >= (move.Length + share.Length + 1) * Letter + Margins ? $"{move} {share}" : width >= share.Length * Letter + Margins ? share : "";
        #endregion

        #region Dragging
        VisualElement Edge(Situation situation, int edge, VisualElement track)
        {
            var handle = EditorUi.Box("ruler__edge");
            float At() => edge == 0 ? situation.from : situation.bands[edge - 1].until;
            void Follow() { handle.style.left = Length.Percent(At() / length * 100f); handle.tooltip = $"{At():0.0} m. Drag it to another distance."; }
            Follow();
            // The first one lies at the end of the ruler as long as nothing was pulled away from there.
            handle.AddManipulator(new Drag("Change Distance", () => set, at =>
            {
                MovesetEdit.SetEdge(situation, edge, track.WorldToLocal(at).x / track.contentRect.width * length);
                Follow();
                for (int i = 0; i < situation.bands.Count; i++) Place(shown[(situation.name, i)], situation, i);
                return $"{At():0.0} m";
            }, changed));
            return handle;
        }

        VisualElement Border(MoveBand band, MoveChoice left, MoveChoice right, VisualElement box)
        {
            var handle = EditorUi.Box("band__border");
            // It lies over the end of a narrow one, whose own tooltip can hardly be reached then.
            string Says(MoveChoice one) => $"{one.move}: {MovesetEdit.ShareOf(band, band.choices.IndexOf(one)):0.#} %";
            handle.tooltip = $"{Says(left)}\n{Says(right)}\nDrag it to choose one more often than the other.";
            handle.AddManipulator(new Drag("Change Share", () => set, at =>
            {
                MovesetEdit.SetBorder(band, left, right, box.WorldToLocal(at).x / Mathf.Max(1f, box.contentRect.width) * 100f);
                int index = box.IndexOf(handle);
                box[index - 1].style.flexGrow = left.weight;
                box[index + 1].style.flexGrow = right.weight;
                return $"{left.move} {MovesetEdit.ShareOf(band, band.choices.IndexOf(left)):0} %   {right.move} {MovesetEdit.ShareOf(band, band.choices.IndexOf(right)):0} %";
            }, changed));
            return handle;
        }

        /// <summary>Drags a handle. The change is one step for Undo, and is seen and played with while it is dragged.</summary>
        class Drag : PointerManipulator
        {
            readonly string what;
            readonly Func<Moveset> set;
            readonly Func<Vector2, string> move;
            readonly Action done;
            readonly Label note = EditorUi.Text("", "ruler__note");
            bool moved;

            public Drag(string what, Func<Moveset> set, Func<Vector2, string> move, Action done) => (this.what, this.set, this.move, this.done) = (what, set, move, done);

            protected override void RegisterCallbacksOnTarget()
            {
                target.RegisterCallback<PointerDownEvent>(Down);
                target.RegisterCallback<PointerMoveEvent>(Move);
                target.RegisterCallback<PointerUpEvent>(Up);
                target.RegisterCallback<PointerCaptureOutEvent>(Out);
            }

            protected override void UnregisterCallbacksFromTarget()
            {
                target.UnregisterCallback<PointerDownEvent>(Down);
                target.UnregisterCallback<PointerMoveEvent>(Move);
                target.UnregisterCallback<PointerUpEvent>(Up);
                target.UnregisterCallback<PointerCaptureOutEvent>(Out);
            }

            void Down(PointerDownEvent e)
            {
                if (e.button != 0) return;
                moved = false;
                target.CapturePointer(e.pointerId);
                e.StopPropagation();
            }

            void Move(PointerMoveEvent e)
            {
                if (!target.HasPointerCapture(e.pointerId)) return;
                if (!moved) { Undo.RegisterCompleteObjectUndo(set(), what); moved = true; target.panel.visualTree.Add(note); }
                note.text = move(e.position);
                (note.style.left, note.style.top) = (e.position.x + 12f, e.position.y - 26f);
                EditorUtility.SetDirty(set());
                set().Changed();
                e.StopPropagation();
            }

            void Up(PointerUpEvent e) { if (target.HasPointerCapture(e.pointerId)) target.ReleasePointer(e.pointerId); }

            void Out(PointerCaptureOutEvent e)
            {
                note.RemoveFromHierarchy();
                if (moved) done();
                moved = false;
            }
        }
        #endregion
    }

    /// <summary>What a moveset says, in words and colours.</summary>
    static class MovesetText
    {
        public static string ColourOf(MoveKind kind) => "move--" + kind.ToString().ToLowerInvariant();

        /// <summary>A later phase by its number, and its name when it says more.</summary>
        public static string Phase(FightPhase phase, int index) => phase.name == "" || phase.name == $"Phase {index + 2}" ? $"Phase {index + 2}" : $"Phase {index + 2}: {phase.name}";

        /// <summary>From where to where a stretch goes.</summary>
        public static string Distance(Situation situation, int band)
            => float.IsPositiveInfinity(situation.EndOf(band)) ? $"from {situation.StartOf(band):0.##} m on" : $"{situation.StartOf(band):0.##} to {situation.EndOf(band):0.##} m";

        /// <summary>Heading of the situations that are asked at the same time.</summary>
        public static string Group(SituationTrigger when) => when switch { SituationTrigger.Event => "When something happens", SituationTrigger.AfterMove => "Right after a move of its own", _ => "Otherwise: the first one that fits, from above" };

        /// <summary>What is chosen in a stretch, and how often.</summary>
        public static string Shares(MoveBand band)
        {
            var some = band.choices.Where(c => c.weight > 0f).Select(c => $"{(c.move == "" ? "?" : c.move)} {MovesetEdit.ShareOf(band, band.choices.IndexOf(c)):0.#} %").ToList();
            return some.Count > 0 ? string.Join(",  ", some) : "nothing";
        }

        /// <summary>Switches a situation on and off.</summary>
        public static Toggle Switch(bool off, Action<bool> turn)
        {
            var toggle = new Toggle { value = !off, tooltip = off ? "It is switched off: never asked, but it keeps what it says. Click to have it asked again." : "Click to switch it off: it keeps what it says, but is not asked any more." };
            toggle.AddToClassList("moveset__switch");
            toggle.RegisterValueChangedCallback(e => turn(e.newValue));
            return toggle;
        }

        /// <summary>When a situation holds, in a few words; empty for always.</summary>
        public static string When(Situation situation)
        {
            var parts = new List<string>();
            if (situation.when == SituationTrigger.Event) parts.Add(situation.eventTag.IsValid ? situation.eventTag.ShortName : "event ?");
            if (situation.when == SituationTrigger.AfterMove) parts.Add("after " + (situation.afterMoves.Count == 0 ? "every attack" : string.Join(" or ", situation.afterMoves)));
            if (situation.when != SituationTrigger.NextMove && situation.chance < 100f) parts.Add($"{situation.chance:0.#} %");
            if (situation.sides != TargetSides.Anywhere) parts.Add(situation.sides switch
            {
                TargetSides.Front => "target in front", TargetSides.Behind => "target behind it", TargetSides.Left | TargetSides.Right => "target beside it",
                0 => "never", _ => "target " + situation.sides.ToString().ToLowerInvariant(),
            });
            if (situation.conditions.Count > 0) parts.Add(StateTreeText.Conditions(situation.conditions));
            return string.Join(", ", parts);
        }
    }
}

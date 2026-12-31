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
    /// A moveset seen from above: the character in the middle, looking up, and around it how often it attacks, or does the
    /// move that is selected, by where its target stands. The target can be dragged: beside the map stands what is chosen
    /// there. While the game runs the target is where it is.
    /// </summary>
    class MovesetMap : VisualElement
    {
        const float Margin = 20f, Body = 9f, Dot = 7f, Grip = 5f;
        // Near distances get more room than far ones, where little changes.
        const float Squeeze = 0.6f;

        readonly VisualElement field = EditorUi.Box("map__field"), swatch = EditorUi.Box("moveset__dot"), bars = EditorUi.Box("map__bars");
        readonly Label legend = EditorUi.Text("", "map__legend"), place = EditorUi.Text("", "map__place"), note = EditorUi.Text("", "ruler__note");
        readonly Button why, ask;
        readonly Action<string> pickMove;
        readonly Action<Situation, int> pickSituation;
        readonly Action<Situation> askAbout;
        readonly Action changed;

        Moveset set;
        Situation asked;
        Move move;
        float length = 6f;
        Vector2 stands = new Vector2(20f, 2.5f);   // degrees off the front, metres
        Vector2 dragsFrom;
        (Situation situation, int edge)? edge;
        bool dragsDot, moved, lives;
        MovesetOdds shown;
        string now;

        /// <param name="pickMove">A move was clicked.</param>
        /// <param name="pickSituation">The situation that decides was clicked, with its stretch of distance.</param>
        /// <param name="askAbout">Another situation was chosen to be asked about; null for none.</param>
        /// <param name="changed">A distance was dragged to its new place.</param>
        public MovesetMap(Action<string> pickMove, Action<Situation, int> pickSituation, Action<Situation> askAbout, Action changed)
        {
            (this.pickMove, this.pickSituation, this.askAbout, this.changed) = (pickMove, pickSituation, askAbout, changed);
            AddToClassList("map");
            ask = EditorUi.Button("", "What happens at that moment. As Usual: it is its turn and nothing special happens.", ChooseAsked);
            ask.AddToClassList("map__ask");
            why = EditorUi.Button("", "The situation that decides here. Click to see its settings.", () => { if (shown != null) this.pickSituation(shown.Situation, shown.Band); });
            why.AddToClassList("map__why");
            field.generateVisualContent += Draw;
            field.RegisterCallback<PointerDownEvent>(Down);
            field.RegisterCallback<PointerMoveEvent>(Drag);
            field.RegisterCallback<PointerUpEvent>(e => { if (field.HasPointerCapture(e.pointerId)) field.ReleasePointer(e.pointerId); });
            field.RegisterCallback<PointerCaptureOutEvent>(_ => Drop());
            Add(EditorUi.Box("map__left", field, EditorUi.Box("map__key", swatch, legend)));
            Add(EditorUi.Box("map__odds", EditorUi.Box("map__when", EditorUi.Text("When", "range__word"), ask), place, why, bars));
        }

        /// <summary>The move that is chosen most often where the target stands; null when none is.</summary>
        public Move Likely => shown?.Shares[0].move;
        /// <summary>For tests: what is chosen where the target stands.</summary>
        internal MovesetOdds Shown => shown;

        /// <summary>Shows a moveset.</summary>
        /// <param name="asked">The situation that is asked about; null for none.</param>
        /// <param name="selected">The move whose places are shown; null: those of all attacks.</param>
        /// <param name="metres">How far the map goes.</param>
        public void Show(Moveset moveset, Situation asked, Move selected, float metres)
        {
            (set, this.asked, move, length) = (moveset, asked, selected, metres);
            ask.text = asked == null ? "As Usual" : asked.name;
            foreach (MoveKind kind in Enum.GetValues(typeof(MoveKind))) swatch.EnableInClassList(MovesetText.ColourOf(kind), kind == (move?.Kind ?? MoveKind.Attack));
            legend.text = move == null ? "how often it attacks" : $"how often: {move.name}";
            Tell();
        }

        /// <summary>Puts the target somewhere.</summary>
        /// <param name="degrees">Off the front, to the right.</param>
        /// <param name="gap">Metres between the two bodies.</param>
        internal void Stand(float degrees, float gap)
        {
            stands = new Vector2(degrees, Mathf.Clamp(gap, 0f, length));
            Tell();
        }

        /// <summary>Follows a character of the game, or nobody when there is no distance.</summary>
        /// <param name="gap">Metres to its target.</param>
        /// <param name="degrees">Where the target is, off its front to the right.</param>
        /// <param name="chosen">The move that it does now.</param>
        public void Follow(float? gap, float degrees, string chosen)
        {
            bool live = gap is { } metres && !float.IsPositiveInfinity(metres);
            if (!live && !lives) return;
            bool same = lives == live && chosen == now && (!live || Mathf.Abs(gap.Value - stands.y) < 0.02f && Mathf.Abs(Mathf.DeltaAngle(degrees, stands.x)) < 1f);
            (lives, now) = (live, live ? chosen : null);
            if (same) return;
            if (live) Stand(degrees, gap.Value); else Tell();
        }

        void ChooseAsked()
        {
            var some = set.AllSituations.Where(s => !MovesetOdds.IsUsual(s)).Select(s => ($"{Plain(s.name)}   ({Plain(MovesetText.When(s))})", s == asked, (Action)(() => askAbout(s))));
            EditorUi.DropDown(ask, some.Prepend(("As Usual", asked == null, () => askAbout(null))).ToArray());
        }

        // A menu takes a slash for the way into another one.
        static string Plain(string text) => text.Replace('/', '\u2215');

        // What is chosen where the target stands.
        void Tell()
        {
            field.MarkDirtyRepaint();
            if (!set) return;
            var side = MovesetOdds.SideOf(stands.x);
            shown = MovesetOdds.At(set, asked, stands.y, side);
            place.text = $"Target {stands.y:0.0} m away, {(side switch { TargetSides.Front => "in front", TargetSides.Behind => "behind it", TargetSides.Left => "to its left", _ => "to its right" })}";
            EditorUi.Show(why, shown != null);
            bars.Clear();
            if (shown == null) { bars.Add(EditorUi.Hint("Nothing can be chosen here.")); return; }
            var decides = shown.Situation;
            why.text = decides.name + (decides.when != SituationTrigger.NextMove && decides.chance < 100f ? $", {decides.chance:0.#} % of the times" : "") + (set.situations.Contains(decides) ? "" : $"  ({MovesetEdit.OwnerOf(set, decides)?.name})");
            foreach (var share in shown.Shares) bars.Add(Bar(share));
        }

        VisualElement Bar(MovesetOdds.Share share)
        {
            string name = share.move.name;
            var fill = EditorUi.Box("map__fill " + MovesetText.ColourOf(share.move.Kind));
            fill.style.width = Length.Percent(share.percent);
            var bar = EditorUi.Box("map__bar", EditorUi.Box("map__line", EditorUi.Text(name, "map__name"), EditorUi.Text($"{share.percent:0} %", "map__percent")), EditorUi.Box("map__track", fill));
            bar.tooltip = $"{share.move.Kind}: {share.move.does.Describe()}";
            bar.EnableInClassList("map__bar--selected", move != null && name == move.name);
            bar.EnableInClassList("map__bar--now", name == now);
            bar.RegisterCallback<ClickEvent>(_ => pickMove(name));
            return bar;
        }

        #region Places
        Vector2 Middle => field.contentRect.center;
        float Reach => Mathf.Max(1f, Mathf.Min(field.contentRect.width, field.contentRect.height) * 0.5f - Margin - Body);
        float RadiusOf(float gap) => Body + Mathf.Pow(Mathf.Clamp01(gap / length), Squeeze) * Reach;
        float GapOf(float radius) => Mathf.Pow(Mathf.Clamp01((radius - Body) / Reach), 1f / Squeeze) * length;
        Vector2 At(float degrees, float radius) => Middle + radius * new Vector2(Mathf.Sin(degrees * Mathf.Deg2Rad), -Mathf.Cos(degrees * Mathf.Deg2Rad));
        static float Degrees(Vector2 off) => Mathf.Atan2(off.x, -off.y) * Mathf.Rad2Deg;
        #endregion

        #region Dragging
        // The edge of an own situation that lies under the mouse.
        (Situation situation, int edge)? EdgeAt(Vector2 mouse)
        {
            Vector2 off = mouse - Middle;
            return EdgeNear(Degrees(off), GapOf(off.magnitude));
        }

        /// <inheritdoc cref="EdgeAt"/>
        internal (Situation situation, int edge)? EdgeNear(float degrees, float gap)
        {
            var side = MovesetOdds.SideOf(degrees);
            foreach (float at in MovesetOdds.Edges(set, asked, side))
            {
                if (Mathf.Abs(RadiusOf(at) - RadiusOf(gap)) > Grip) continue;
                // On one of its sides ends or begins a stretch of the situation that decides there.
                foreach (var odds in new[] { MovesetOdds.At(set, asked, at - 0.001f, side), MovesetOdds.At(set, asked, at, side) })
                {
                    if (odds == null || !set.situations.Contains(odds.Situation)) continue;
                    for (int i = 0; i <= odds.Situation.bands.Count; i++)
                        if (Mathf.Abs((i == 0 ? odds.Situation.from : odds.Situation.EndOf(i - 1)) - at) < 0.0005f) return (odds.Situation, i);
                }
            }
            return null;
        }

        void Down(PointerDownEvent e)
        {
            if (e.button != 0 || !set) return;
            (edge, moved) = (Vector2.Distance(e.localPosition, At(stands.x, RadiusOf(stands.y))) <= Dot + 2f ? null : EdgeAt(e.localPosition), false);
            dragsDot = edge == null && !lives;
            if (edge == null && !dragsDot) return;
            dragsFrom = e.localPosition;
            field.CapturePointer(e.pointerId);
            e.StopPropagation();
            if (dragsDot) StandAt(e.localPosition);
        }

        void StandAt(Vector2 mouse) { Vector2 off = mouse - Middle; Stand(Degrees(off), GapOf(off.magnitude)); }

        void Drag(PointerMoveEvent e)
        {
            if (!field.HasPointerCapture(e.pointerId))
            {
                field.EnableInClassList("map__field--edge", set && EdgeAt(e.localPosition) != null);
                return;
            }
            if (dragsDot) { StandAt(e.localPosition); return; }
            if (edge is not { } dragged || !moved && Vector2.Distance(dragsFrom, e.localPosition) < 2f) return;
            DragEdge(dragged, GapOf(((Vector2)e.localPosition - Middle).magnitude));
            (note.style.left, note.style.top) = (e.position.x + 12f, e.position.y - 26f);
        }

        /// <summary>Moves an edge; one <see cref="Drop"/> later that is one step for Undo.</summary>
        internal void DragEdge((Situation situation, int edge) dragged, float metres)
        {
            if (!moved) { Undo.RegisterCompleteObjectUndo(set, "Change Distance"); moved = true; panel.visualTree.Add(note); }
            MovesetEdit.SetEdge(dragged.situation, dragged.edge, metres);
            EditorUtility.SetDirty(set);
            set.Changed();
            note.text = $"{dragged.situation.name}: {(dragged.edge == 0 ? dragged.situation.from : dragged.situation.EndOf(dragged.edge - 1)):0.0} m";
            Tell();
        }

        internal void Drop()
        {
            note.RemoveFromHierarchy();
            bool was = moved;
            (edge, dragsDot, moved) = (null, false, false);
            if (was) changed();
        }
        #endregion

        #region Drawing
        void Draw(MeshGenerationContext context)
        {
            if (!set || field.contentRect.width < 40f || field.contentRect.height < 40f) return;
            var painter = context.painter2D;
            var ink = EditorGUIUtility.isProSkin ? Color.white : Color.black;
            var colour = swatch.resolvedStyle.backgroundColor;
            var texts = new List<(string text, Vector2 at)>();
            for (int quarter = 0; quarter < 4; quarter++)
            {
                float middle = quarter * 90f;
                var side = MovesetOdds.Sides[quarter];
                var edges = MovesetOdds.Edges(set, asked, side).Where(e => e < length).Prepend(0f).Append(length).ToList();
                for (int i = 0; i + 1 < edges.Count; i++)
                {
                    float near = RadiusOf(edges[i]), far = RadiusOf(edges[i + 1]);
                    var odds = MovesetOdds.At(set, asked, (edges[i] + edges[i + 1]) * 0.5f, side);
                    float often = odds?.Of(m => move == null ? m.Kind == MoveKind.Attack : m == move) ?? 0f;
                    Sector(painter, middle, near, far, often > 0f ? new Color(colour.r, colour.g, colour.b, 0.12f + often * 0.0068f) : new Color(ink.r, ink.g, ink.b, 0.03f), new Color(ink.r, ink.g, ink.b, 0.3f));
                    if (often >= 0.5f && far - near > (side is TargetSides.Left or TargetSides.Right ? 30f : 13f)) texts.Add(($"{often:0} %", At(middle, (near + far) * 0.5f)));
                }
            }
            // Circles that say how far it is, whatever the edges are.
            float said = 0f;
            foreach (float metres in Rings())
            {
                Circle(painter, Middle, RadiusOf(metres), new Color(ink.r, ink.g, ink.b, 0.16f), null);
                if (RadiusOf(metres) - said < 24f) continue;
                said = RadiusOf(metres);
                texts.Add(($"{metres:0} m", At(45f, said)));
            }
            if (set.Space > 0f && set.Space < length) Circle(painter, Middle, RadiusOf(set.Space), new Color(ink.r, ink.g, ink.b, 0.5f), null);

            // The character looks up.
            painter.fillColor = ink;
            painter.BeginPath();
            painter.MoveTo(Middle + new Vector2(0f, -Body));
            painter.LineTo(Middle + new Vector2(Body * 0.7f, Body * 0.6f));
            painter.LineTo(Middle + new Vector2(-Body * 0.7f, Body * 0.6f));
            painter.ClosePath();
            painter.Fill();
            Vector2 target = At(stands.x, RadiusOf(stands.y));
            Circle(painter, target, Dot, ink, new Color(0.36f, 0.66f, 0.98f));
            foreach (var (text, at) in texts)
                if (Vector2.Distance(at, target) > 16f) context.DrawText(text, at - new Vector2(text.Length * 2.8f, 6f), 10f, new Color(ink.r, ink.g, ink.b, 0.85f));
            context.DrawText("front", new Vector2(Middle.x - 12f, Middle.y - Reach - Body - 16f), 10f, new Color(ink.r, ink.g, ink.b, 0.6f));
            context.DrawText("behind", new Vector2(Middle.x - 17f, Middle.y + Reach + Body + 3f), 10f, new Color(ink.r, ink.g, ink.b, 0.6f));
        }

        IEnumerable<float> Rings() => new[] { 2f, 5f, 10f, 20f, 50f }.Where(m => m < length * 0.95f);

        void Sector(Painter2D painter, float degrees, float near, float far, Color fill, Color line)
        {
            float from = degrees - 135f, to = degrees - 45f;   // the painter begins on the right
            painter.fillColor = fill;
            painter.strokeColor = line;
            painter.lineWidth = 1f;
            painter.BeginPath();
            painter.Arc(Middle, far, from, to);
            painter.Arc(Middle, near, to, from, ArcDirection.CounterClockwise);
            painter.ClosePath();
            painter.Fill();
            painter.Stroke();
        }

        static void Circle(Painter2D painter, Vector2 middle, float radius, Color line, Color? fill)
        {
            painter.BeginPath();
            painter.Arc(middle, radius, 0f, 360f);
            if (fill is { } colour) { painter.fillColor = colour; painter.Fill(); }
            painter.strokeColor = line;
            painter.lineWidth = 1f;
            painter.Stroke();
        }
        #endregion
    }
}

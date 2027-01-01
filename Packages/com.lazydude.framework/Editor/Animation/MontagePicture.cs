using System;
using System.Collections.Generic;
using System.Linq;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.Animation.EditorTools
{
    /// <summary>A stretch of time that the game adds to a <see cref="MontagePicture"/>, for example when one can dodge.</summary>
    public struct PictureBand
    {
        /// <summary>Name of its row, text on it, and more about it.</summary>
        public string row, label, tooltip;
        /// <summary>Seconds after the start of the run.</summary>
        public float from, to;
        /// <summary>Colour of the bar; it also tints the picture.</summary>
        public Color color;
    }

    /// <summary>
    /// How something that goes to a target plays, for an Inspector: all sections of a run one after the other in the seconds
    /// that a player sees. Above, the way of the character: where it still follows the target, where it has committed, when
    /// the blow comes. Below, the windows that decide it; they can be dragged, and a click shows their values. What is
    /// changed here is changed in the montage.
    /// </summary>
    public class MontagePicture : VisualElement
    {
        const float Step = 1f / 60f, AfterTheBlow = 0.5f;
        static readonly Color Follows = new Color(0.98f, 0.75f, 0.14f), Committed = new Color(0.97f, 0.44f, 0.44f), Aimed = new Color(0.62f, 0.66f, 0.72f);

        readonly VisualElement way = EditorUi.Box("way"), fields = EditorUi.Box("way__fields");
        readonly Label commits = EditorUi.Text("", "way__label way__label--left"), blow = EditorUi.Text("", "way__label"), readout = EditorUi.Text("", "way__readout");
        readonly TimelineView timeline = new TimelineView { WheelZooms = false };
        readonly List<Shown> windows = new List<Shown>();
        readonly List<Label> metres = new List<Label>();
        List<(float time, Vector3 place)> places = new List<(float, Vector3)>();
        List<PlayedSection> played = new List<PlayedSection>();
        PictureBand[] bands = Array.Empty<PictureBand>();
        MontageAsset montage;
        AnimationDatabase database;
        VisualElement watcher;
        string section, fieldsOf;
        (int section, int notify) selected;
        float ahead, shown = 1f;
        bool dragging;

        /// <summary>A window of the run. An undo or an import makes new objects, so what is chosen is remembered by its place.</summary>
        struct Shown
        {
            public PlayedSection part;
            public (int section, int notify) place;
            public AnimNotifyState window;

            public float Begins => part.TimeOf(window.time);
            public float Ends => part.TimeOf(window.End);
        }

        /// <summary>The montage was changed, here or somewhere else. The picture shows it already; a game whose bands depend on it calls <see cref="Show"/> again.</summary>
        public event Action Edited;

        /// <summary>An empty picture; <see cref="Show"/> fills it.</summary>
        public MontagePicture()
        {
            EditorUi.Style(this);
            styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>(AnimationFrame.StylePath));
            AddToClassList("montage-picture");
            way.generateVisualContent += DrawWay;
            way.RegisterCallback<GeometryChangedEvent>(_ => PlaceLabels());
            foreach (var label in new[] { commits, blow, readout }) { label.pickingMode = PickingMode.Ignore; way.Add(label); }
            timeline.TimeChanged += _ => { ShowReadout(); way.MarkDirtyRepaint(); };
            timeline.Selected += index => Select(index);
            timeline.Moved += Move;
            Add(way);
            Add(timeline);
            Add(fields);
        }

        /// <summary>Seconds after the start at which the aim stays where it is; 0 when it is only taken at the start.</summary>
        public float Commits { get; private set; }
        /// <summary>Seconds after the start at which the first blow lands; null when there is none.</summary>
        public float? Blow { get; private set; }
        /// <summary>Metres over the ground that it has gone at the blow, or at the end when there is none.</summary>
        public float Goes { get; private set; }

        /// <summary>Shows a run.</summary>
        /// <param name="montage">The montage.</param>
        /// <param name="section">Where the run starts.</param>
        /// <param name="ahead">Metres ahead where the targets of the warp windows are.</param>
        /// <param name="bands">What the game adds.</param>
        public void Show(MontageAsset montage, string section, float ahead, params PictureBand[] bands)
        {
            if (montage != this.montage) Watch(montage);
            (this.montage, this.section, this.ahead, this.bands) = (montage, section, ahead, bands);
            Refresh();
        }

        void Watch(MontageAsset montage)
        {
            (selected, fieldsOf, database) = ((-1, -1), null, montage ? MontageChecks.DatabaseOf(montage, null) : null);
            watcher?.RemoveFromHierarchy();
            Add(watcher = new VisualElement());
            if (montage) watcher.TrackSerializedObjectValue(new SerializedObject(montage), _ => { if (!dragging) Changed(); });
        }

        void Changed()
        {
            Refresh();
            Edited?.Invoke();
        }

        void Refresh()
        {
            played = montage ? montage.PlayedFrom(section) : new List<PlayedSection>();
            EditorUi.Show(this, played.Count > 0);
            windows.Clear();
            foreach (var part in played)
                for (int i = 0; i < part.Section.notifies.Length; i++)
                    if (part.Section.notifies[i] is AnimNotifyState window and (TrackTargetWindow or MotionWarpWindow or ISweepNotify))
                        windows.Add(new Shown { part = part, place = (Array.IndexOf(montage.sections, part.Section), i), window = window });
            if (played.Count == 0) return;
            if (Selected < 0 && windows.Count > 0) selected = windows[Mathf.Max(0, windows.FindLastIndex(w => w.window is TrackTargetWindow))].place;
            Measure();
            shown = Blow == null ? played[^1].Ends : Mathf.Min(played[^1].Ends, windows.Where(w => w.window is ISweepNotify).Max(w => w.Ends) + AfterTheBlow);
            FillTimeline();
            FillFields();
            ShowReadout();
            PlaceLabels();
        }

        int Selected => windows.FindIndex(w => w.place == selected);

        void Measure()
        {
            places = Way(played, database, ahead);
            Commits = windows.Where(w => w.window is TrackTargetWindow).Select(w => w.Ends).DefaultIfEmpty(0f).Max();
            Blow = windows.Where(w => w.window is ISweepNotify).Select(w => (float?)w.Begins).Min();
            Goes = LazyMath.Flat(PlaceAt(Blow ?? played[^1].Ends)).magnitude;
        }

        /// <summary>Where a character is while it plays these sections towards a target straight ahead that stands still: seconds after the start, and metres from there.</summary>
        /// <param name="ahead">Metres to the target; null: there is none, and it goes as its clips do.</param>
        internal static List<(float time, Vector3 place)> Way(List<PlayedSection> played, AnimationDatabase database, float? ahead) => Walk(played, database, ahead).ConvertAll(w => (w.time, w.stands.position));

        /// <inheritdoc cref="Way"/>
        /// <returns>With the way that it faces.</returns>
        internal static List<(float time, Pose stands)> Walk(List<PlayedSection> played, AnimationDatabase database, float? ahead)
        {
            var targets = new Dictionary<string, WarpTarget>();
            foreach (var window in played.SelectMany(p => p.Section.notifies).OfType<MotionWarpWindow>())
                if (ahead is { } metres && !string.IsNullOrEmpty(window.target)) targets[window.target] = new WarpTarget { position = Vector3.forward * metres, rotation = Quaternion.identity };
            return Walk(played, clip => database ? database.Find(clip) : null, targets, true);
        }

        /// <summary>Where a character is and which way it faces while it plays these sections.</summary>
        /// <param name="find">What is known of a clip; null: it does not move the character.</param>
        /// <param name="targets">The targets of the Motion Warping windows. Without one a window does nothing.</param>
        /// <param name="grounded">The ground decides how high it stands, except in a window that says it. Otherwise it rises as its clips do.</param>
        internal static List<(float time, Pose stands)> Walk(IReadOnlyList<PlayedSection> played, Func<AnimationClip, ClipInfo> find, IReadOnlyDictionary<string, WarpTarget> targets, bool grounded)
        {
            var actor = Pose.identity;
            var places = new List<(float, Pose)> { (0f, actor) };
            foreach (var part in played)
            {
                var clip = find(part.Section.clip);
                int steps = Mathf.Max(1, Mathf.CeilToInt((part.Ends - part.Begins) / Step));
                for (int i = 1; i <= steps; i++)
                {
                    float from = Mathf.Lerp(part.Begins, part.Ends, (i - 1f) / steps), to = Mathf.Lerp(part.Begins, part.Ends, (float)i / steps);
                    if (clip != null)
                    {
                        var window = MotionWarping.Step(new MontageSpan(part.Section, clip, part.ClipTimeAt(from), part.ClipTimeAt(to)), actor, targets, to - from, out var delta, out float turn);
                        if (grounded && (window == null || !window.height)) delta.y = 0f;
                        actor = new Pose(actor.position + delta, Quaternion.Euler(0f, turn, 0f) * actor.rotation);
                    }
                    places.Add((to, actor));
                }
            }
            return places;
        }

        /// <summary>Where it stands at a moment of a <see cref="Walk(IReadOnlyList{PlayedSection}, Func{AnimationClip, ClipInfo}, IReadOnlyDictionary{string, WarpTarget}, bool)"/>.</summary>
        internal static Pose StandsAt(List<(float time, Pose stands)> walk, float time)
        {
            int next = walk.FindIndex(w => w.time >= time);
            if (next <= 0) return next < 0 ? walk[^1].stands : walk[0].stands;
            var (a, b) = (walk[next - 1], walk[next]);
            float share = Mathf.InverseLerp(a.time, b.time, time);
            return new Pose(Vector3.Lerp(a.stands.position, b.stands.position, share), Quaternion.Slerp(a.stands.rotation, b.stands.rotation, share));
        }

        /// <summary>Metres from the start at a moment of the run.</summary>
        Vector3 PlaceAt(float time)
        {
            int next = places.FindIndex(p => p.time >= time);
            if (next <= 0) return next < 0 ? places[^1].place : places[0].place;
            return Vector3.Lerp(places[next - 1].place, places[next].place, Mathf.InverseLerp(places[next - 1].time, places[next].time, time));
        }

        #region The windows
        void FillTimeline()
        {
            var rows = windows.Select(w => NotifyTypes.Of(w.window).track).Concat(bands.Select(b => b.row)).Distinct().ToArray();
            var items = windows.Select(w =>
            {
                var kind = NotifyTypes.Of(w.window);
                float from = w.Begins, to = w.Ends;
                return new TimelineItem
                {
                    label = "", tooltip = $"{NotifyTypes.Label(w.window)}\n{from:0.00} to {to:0.00} s\n{kind.description}", color = kind.color, track = Array.IndexOf(rows, kind.track),
                    start = from, duration = to - from, window = true, from = w.part.Begins, to = Mathf.Min(w.part.Ends, shown),
                };
            }).Concat(bands.Select(b => new TimelineItem { label = b.label ?? "", tooltip = b.tooltip, color = b.color, track = Array.IndexOf(rows, b.row), start = Mathf.Max(0f, b.from), duration = Mathf.Max(0f, b.to - Mathf.Max(0f, b.from)), window = true, locked = true }));
            timeline.SetItems(shown, rows, items, Selected);
            timeline.style.height = 26f + rows.Length * 27f;
        }

        void Select(int index)
        {
            if (index < 0 || index >= windows.Count) return;
            selected = windows[index].place;
            FillFields();
        }

        /// <summary>Takes over where a window was dragged to.</summary>
        /// <param name="index">Which one, in the order of the run.</param>
        /// <param name="start">Seconds after the start of the run.</param>
        /// <param name="duration">Seconds that a player sees.</param>
        /// <param name="finished">The mouse was let go.</param>
        internal void Move(int index, float start, float duration, bool finished)
        {
            var (part, place, window) = (windows[index].part, windows[index].place, windows[index].window);
            // An undo in the middle of a drag: the montage has other objects now.
            if (!montage.sections.Contains(part.Section)) { dragging = false; Refresh(); return; }
            float time = Mathf.Max(part.Section.start, part.ClipTimeAt(start)), length = Mathf.Max(AnimNotifyState.Shortest, Mathf.Min(part.ClipTimeAt(start + duration), part.Section.end) - time);
            dragging = !finished;
            if (!Mathf.Approximately(time, window.time) || !Mathf.Approximately(length, window.duration))
            {
                Undo.RegisterCompleteObjectUndo(montage, "Move Event");
                (window.time, window.duration) = (time, length);
                EditorUtility.SetDirty(montage);
            }
            Measure();
            PlaceLabels();
            if (!finished) return;
            // They fire in the order of the list, so it has to be the order of time.
            part.Section.notifies = part.Section.notifies.OrderBy(n => n?.time ?? 0f).ToArray();
            selected = (place.section, Array.IndexOf(part.Section.notifies, window));
            Changed();
        }

        // Only anew when it is another one: whoever types into a field goes on typing.
        void FillFields()
        {
            int index = Selected;
            string wanted = index < 0 ? "" : $"{windows[index].place} {windows[index].part.Section.name} {windows[index].window.GetType()}";
            if (wanted == fieldsOf) return;
            fieldsOf = wanted;
            fields.Clear();
            if (index < 0) return;
            fields.Add(EditorUi.Text($"{NotifyTypes.Of(windows[index].window).name}, section {windows[index].part.Section.name}", "anim__kind"));
            fields.Add(NotifyTypes.Fields(montage, windows[index].place.section, windows[index].place.notify));
        }
        #endregion

        #region The way
        float Width => Mathf.Max(1f, way.contentRect.width);
        float XOf(float time) => time / shown * Width;
        float Ground => way.contentRect.height - 20f;
        // A run without a jump still gets some air above it, and a high one fits.
        float YOf(float height) => Ground - height / Mathf.Max(1f, places.Max(p => p.place.y) * 1.15f) * (Ground - 34f);

        void ShowReadout()
        {
            var place = PlaceAt(timeline.Time);
            readout.text = $"{timeline.Time:0.00} s: {LazyMath.Flat(place).magnitude:0.0} m gone" + (place.y > 0.05f ? $", {place.y:0.0} m high" : "");
        }

        void PlaceLabels()
        {
            foreach (var label in metres) label.RemoveFromHierarchy();
            metres.Clear();
            way.MarkDirtyRepaint();
            if (places.Count == 0) return;
            EditorUi.Show(commits, Commits > 0f);
            EditorUi.Show(blow, Blow != null);
            commits.text = $"commits {Commits:0.00} s";
            commits.style.right = Width - XOf(Commits) + 4f;
            if (Blow is { } hit) { blow.text = $"blow {hit:0.00} s"; blow.style.left = XOf(hit) + 4f; }
            float every = Goes <= 3f ? 1f : Goes <= 7f ? 2f : Goes <= 20f ? 4f : 10f;
            foreach (var (time, metre) in Marks(every))
            {
                var label = EditorUi.Text($"{metre:0} m", "way__metre");
                label.pickingMode = PickingMode.Ignore;
                label.style.left = XOf(time) - 15f;
                metres.Add(label);
                way.Add(label);
            }
        }

        /// <summary>When it has gone so many metres, until the blow.</summary>
        IEnumerable<(float time, float metre)> Marks(float every)
        {
            float next = every;
            foreach (var (time, place) in places)
            {
                if (time > shown) yield break;
                if (LazyMath.Flat(place).magnitude < next) continue;
                yield return (time, next);
                next += every;
            }
        }

        void DrawWay(MeshGenerationContext context)
        {
            if (places.Count == 0) return;
            var painter = context.painter2D;
            foreach (var band in bands) Fill(painter, Mathf.Max(0f, band.from), band.to, new Color(band.color.r, band.color.g, band.color.b, 0.16f));
            Line(painter, new Vector2(0f, Ground + 1f), new Vector2(Width, Ground + 1f), new Color(0.5f, 0.5f, 0.5f, 0.6f), 1f);
            if (Commits > 0f) Line(painter, new Vector2(XOf(Commits), 18f), new Vector2(XOf(Commits), Ground), Follows * 0.8f, 1f);
            if (Blow is { } hit) Line(painter, new Vector2(XOf(hit), 18f), new Vector2(XOf(hit), Ground), Committed, 2f);

            painter.lineWidth = 3f;
            painter.lineCap = LineCap.Round;
            for (int i = 1; i < places.Count && places[i].time <= shown + Step; i++)
            {
                float middle = (places[i - 1].time + places[i].time) * 0.5f;
                bool follows = windows.Exists(w => w.window is TrackTargetWindow && middle >= w.Begins && middle <= w.Ends);
                painter.strokeColor = follows ? Follows : Commits > 0f && Blow is { } end && middle < end ? Committed : Aimed;
                painter.BeginPath();
                painter.MoveTo(new Vector2(XOf(places[i - 1].time), YOf(places[i - 1].place.y)));
                painter.LineTo(new Vector2(XOf(places[i].time), YOf(places[i].place.y)));
                painter.Stroke();
            }
            foreach (var label in metres) Dot(painter, new Vector2(label.style.left.value.value + 15f, Ground + 1f), 2.5f, Aimed);
            var now = PlaceAt(timeline.Time);
            Dot(painter, new Vector2(XOf(timeline.Time), YOf(now.y)), 5f, new Color(0.92f, 0.35f, 0.27f));
        }

        void Fill(Painter2D painter, float from, float to, Color color)
        {
            if (to <= from) return;
            painter.fillColor = color;
            painter.BeginPath();
            painter.MoveTo(new Vector2(XOf(from), 0f));
            painter.LineTo(new Vector2(XOf(to), 0f));
            painter.LineTo(new Vector2(XOf(to), Ground));
            painter.LineTo(new Vector2(XOf(from), Ground));
            painter.ClosePath();
            painter.Fill();
        }

        static void Line(Painter2D painter, Vector2 from, Vector2 to, Color color, float width)
        {
            painter.strokeColor = color;
            painter.lineWidth = width;
            painter.BeginPath();
            painter.MoveTo(from);
            painter.LineTo(to);
            painter.Stroke();
        }

        static void Dot(Painter2D painter, Vector2 at, float radius, Color color)
        {
            painter.fillColor = color;
            painter.BeginPath();
            painter.Arc(at, radius, 0f, 360f);
            painter.Fill();
        }
        #endregion
    }
}

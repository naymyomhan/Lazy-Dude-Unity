using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace LazyDude.Animation.EditorTools
{
    /// <summary>
    /// Edits a <see cref="RunDraft"/>: the character playing it, its clips and events on a timeline, and in
    /// <see cref="Details"/> the values of what is selected.
    /// </summary>
    sealed class RunDraftView : VisualElement, IDisposable
    {
        const string ClipsRow = "Clips", TurnsRow = "Turns", BlowRow = "Blow";
        static readonly Color ClipColor = new Color(0.36f, 0.42f, 0.5f), OtherClipColor = new Color(0.29f, 0.35f, 0.43f), TurnsColor = new Color(0.75f, 0.56f, 0.12f), BlowColor = new Color(0.75f, 0.25f, 0.22f);

        readonly ClipPreview preview = new ClipPreview();
        readonly TimelineView timeline = new TimelineView();
        readonly PreviewTransport transport;
        readonly VisualElement piece = new VisualElement(), thing = new VisualElement(), refused = new VisualElement();
        readonly Label readout = EditorUi.Hint("");
        readonly FloatField closer;
        readonly Button exchange, add, cut, remove, blow, over;
        readonly List<object> items = new List<object>();   // what each bar stands for: a piece, a blow, a happening, or this for the turning
        readonly object turning = new object();
        List<(float time, Pose stands)> walk = new List<(float, Pose)>();
        MontageAsset scratch;   // holds what is selected, so that its fields can be edited
        object selected, shownPiece;

        /// <summary>Something about the run has changed.</summary>
        public event Action Changed;

        public RunDraftView()
        {
            EditorUi.Style(this);
            styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>(AnimationFrame.StylePath));
            AddToClassList("tool__grow");
            transport = new PreviewTransport(timeline, Pose);
            exchange = Tool("Change Clip…", "Plays another clip in place of the selected one. The blow goes to the moment at which it strikes, and everything else follows. An FBX from the Project window can also be dropped on the picture.", () => ClipChoiceWindow.Open(exchange, Draft.Database, e => Take(e, Exchange)));
            add = Tool("+ Clip", "Plays one more clip behind the selected one.", () => ClipChoiceWindow.Open(add, Draft.Database, e => Take(e, AddClip)));
            cut = Tool("Cut", "Cuts the clip at the playhead, so that each part can have its own speed.", () => Change(() => selected = Draft.Cut(timeline.Time)));
            remove = Tool("Remove", "Takes out what is selected.", Remove);
            blow = Tool("+ Blow", "One more blow at the playhead, like the first one.", () => Change(() => selected = Draft.AddBlow(timeline.Time)));
            over = Tool("Start Over", "Everything is as in the attack that it is made like.", () => Change(() => { Draft.StartOver(); selected = Draft.Pieces.FirstOrDefault(); }));
            var tools = EditorUi.Box("transport", exchange, add, cut, blow, remove, EditorUi.Box("transport__space"), over);
            closer = new FloatField("Comes Closer") { isDelayed = true };
            closer.RegisterValueChangedCallback(e => Change(() => Draft.Extra = Mathf.Max(0f, e.newValue)));

            var main = EditorUi.Split(1, 250f, TwoPaneSplitViewOrientation.Vertical, "run-main", preview, EditorUi.Box("anim__bottom", transport, tools, timeline));
            main.AddToClassList("tool__grow");
            main.focusable = true;
            main.RegisterCallback<PointerDownEvent>(_ => main.Focus(), TrickleDown.TrickleDown);
            main.RegisterCallback<KeyDownEvent>(e => { if (transport.HandleKey(e.keyCode)) e.StopPropagation(); else if (e.keyCode == KeyCode.Delete) { Remove(); e.StopPropagation(); } });
            Add(main);
            foreach (var part in new[] { refused, piece, thing, EditorUi.Heading("Until the Blow"), closer, readout }) Details.Add(part);
            Details.AddToClassList("anim__side");

            timeline.Selected += index => { if (index >= 0) Select(items[index]); };
            timeline.Moved += Move;
            RegisterCallback<DragUpdatedEvent>(e => { if (Dragged() is { } path && path != "") { DragAndDrop.visualMode = DragAndDropVisualMode.Copy; e.StopPropagation(); } });
            RegisterCallback<DragPerformEvent>(e =>
            {
                if (Draft == null || DragAndDrop.objectReferences.FirstOrDefault() is not { } dragged) return;
                DragAndDrop.AcceptDrag();
                e.StopPropagation();
                Drop(dragged);
            });
            RegisterCallback<AttachToPanelEvent>(_ => Undo.undoRedoPerformed += Refresh);
            RegisterCallback<DetachFromPanelEvent>(_ => { Undo.undoRedoPerformed -= Refresh; Dispose(); });
        }

        static Button Tool(string text, string tooltip, Action click)
        {
            var button = EditorUi.Button(text, tooltip, click);
            button.AddToClassList("transport__add");
            button.focusable = false;
            return button;
        }

        static string Dragged() => DragAndDrop.objectReferences.FirstOrDefault() is { } one ? AssetDatabase.GetAssetPath(one) : null;

        /// <summary>What is selected, how far it goes, and why a clip was not taken. The window puts it where it likes.</summary>
        public VisualElement Details { get; } = new VisualElement();
        /// <summary>The run.</summary>
        public RunDraft Draft { get; private set; }

        /// <summary>Shows a run.</summary>
        /// <param name="draft">The run.</param>
        /// <param name="character">Who plays it.</param>
        /// <param name="item">What it holds.</param>
        /// <param name="socket">Name of the bone or socket that holds it.</param>
        public void Show(RunDraft draft, GameObject character, GameObject item, string socket)
        {
            (Draft, selected) = (draft, draft.Pieces.FirstOrDefault());
            preview.SetCharacter(character, item, socket);
            refused.Clear();
            Refresh();
            timeline.Fit();
            timeline.SetTime(0f, true);
        }

        public void Dispose()
        {
            preview.Dispose();
            if (scratch) Object.DestroyImmediate(scratch);
        }

        #region Clips
        /// <summary>Uses a clip, after it was imported if need be.</summary>
        internal void Take(ClipChoice.Entry entry, Action<ClipInfo> use)
        {
            refused.Clear();
            try
            {
                var clip = ClipChoice.Take(entry);
                Change(() => use(clip));
            }
            catch (Exception e) when (e is InvalidDataException or IOException) { Refuse(e.Message); }
        }

        /// <summary>Uses what was dropped on it in place of the selected clip.</summary>
        internal void Drop(Object dragged)
        {
            try { Take(ClipChoice.Of(dragged, Draft.Database), Exchange); }
            catch (InvalidDataException e) { Refuse(e.Message); }
        }

        void Refuse(string why)
        {
            refused.Clear();
            refused.Add(EditorUi.Box("summary summary--problem", new Label(why)));
        }

        RunDraft.Piece Chosen => selected as RunDraft.Piece ?? (selected as RunDraft.Blow)?.piece ?? (Draft.Pieces.Count > 0 ? Draft.At(timeline.Time).piece : null);

        internal void Exchange(ClipInfo clip) => selected = Draft.Exchange(Chosen, clip, window => Fastest(clip, window));
        internal void AddClip(ClipInfo clip) => selected = Draft.Add(Chosen, clip);

        float? Fastest(ClipInfo clip, AnimNotifyState window) => Tip(window) is { } name ? preview.Fastest(clip, name) : null;
        static string Tip(AnimNotifyState window) => window is ISweepNotify sweep ? sweep.Edge.end : (window as LaunchWindow)?.bone.ToString();

        /// <summary>Metres ahead of where it began that the first blow reaches: to a target that is far away, or by itself when it has no limit. Null for one that shoots.</summary>
        public float? ReachOf(RunDraft draft)
        {
            var first = draft.Blows.OrderBy(b => draft.TimeOf(b).from).FirstOrDefault();
            if (first == null || first.window is not ISweepNotify || draft.Database.Find(first.piece.clip) is not { } clip) return null;
            var (own, most) = draft.Reach();
            return (float.IsPositiveInfinity(most) ? own : most) + preview.Ahead(clip, Tip(first.window), first.from, first.to);
        }

        void Remove()
        {
            if (selected is RunDraft.Piece { } one && Draft.Pieces.Count > 1) Change(() => { int at = Draft.Pieces.IndexOf(one); Draft.Remove(one); selected = Draft.Pieces[Mathf.Max(0, at - 1)]; });
            else if (selected is RunDraft.Blow hit) Change(() => { Draft.Blows.Remove(hit); selected = hit.piece; });
        }
        #endregion

        #region Showing it
        /// <summary>Changes the run, and shows it.</summary>
        public void Change(Action change)
        {
            change();
            Refresh();
            Changed?.Invoke();
        }

        void Refresh()
        {
            if (Draft == null) return;
            if (selected == null || selected is RunDraft.Piece p && !Draft.Pieces.Contains(p) || selected is RunDraft.Blow b && !Draft.Blows.Contains(b)) selected = Draft.Pieces.FirstOrDefault();
            Measure();
            FillTimeline();
            FillDetails();
            shownPiece = null;
            timeline.SetTime(timeline.Time, true);
        }

        void Measure()
        {
            var (own, most) = Draft.Reach();
            // It stands where a target would be that it reaches as it goes by itself: then its clips show, and also the height.
            walk = MontagePicture.Walk(RunDraft.Played(Draft.Build("Run")), Draft.Database, Mathf.Max(0.01f, own));
            string far = float.IsPositiveInfinity(most) ? "as far as its target is" : $"at most {most:0.0} m";
            readout.text = Draft.Blows.Count == 0 ? $"It takes {Draft.Length:0.00} s." : $"The blow comes after {Draft.FirstBlow:0.00} s. Until then it goes {own:0.0} m by itself{(Draft.CanWarp ? $", {far} to its target" : "")}. All of it takes {Draft.Length:0.00} s.";
        }

        void Pose(float time)
        {
            if (Draft == null || Draft.Pieces.Count == 0) return;
            var (at, clip) = Draft.At(time);
            if (at != shownPiece)
            {
                shownPiece = at;
                preview.Stands = null;
                preview.SetClip(Draft.Database ? Draft.Database.Find(at.clip) : null);
                preview.Stands = moment => StandsAt(Draft.TimeOf(at, moment));
                preview.ShowSweeps(Draft.Sweeps(at));
            }
            preview.Pose(clip);
        }

        Pose StandsAt(float time)
        {
            int next = walk.FindIndex(w => w.time >= time);
            if (next <= 0) return next < 0 ? walk[^1].stands : walk[0].stands;
            var (a, b) = (walk[next - 1], walk[next]);
            float share = Mathf.InverseLerp(a.time, b.time, time);
            return new Pose(Vector3.Lerp(a.stands.position, b.stands.position, share), Quaternion.Slerp(a.stands.rotation, b.stands.rotation, share));
        }

        void FillTimeline()
        {
            items.Clear();
            var rows = new List<string> { ClipsRow };
            if (Draft.HasAim) rows.Add(TurnsRow);
            rows.Add(BlowRow);
            var bars = new List<TimelineItem>();
            void Bar(object of, string row, TimelineItem bar)
            {
                if (!rows.Contains(row)) rows.Add(row);
                bar.track = rows.IndexOf(row);
                items.Add(of);
                bars.Add(bar);
            }
            for (int i = 0; i < Draft.Pieces.Count; i++)
            {
                var one = Draft.Pieces[i];
                string name = one.clip ? one.clip.name : "gone";
                Bar(one, ClipsRow, new TimelineItem { label = one.speed == 1f ? name : $"×{one.speed:0.##}  {name}", tooltip = $"{name}, {one.from:0.00} to {one.to:0.00} s", color = i % 2 == 0 ? ClipColor : OtherClipColor, window = true, still = true });
            }
            if (Draft.HasAim) Bar(turning, TurnsRow, new TimelineItem { label = "follows its target", tooltip = "It turns with its target until here. Drag the end.", color = TurnsColor, window = true });
            foreach (var one in Draft.Blows) Bar(one, BlowRow, new TimelineItem { label = NotifyTypes.Label(one.window), tooltip = NotifyTypes.Of(one.window).description, color = BlowColor, window = true });
            foreach (var one in Others())
            {
                var kind = NotifyTypes.Of(one.notify);
                Bar(one, kind.track, new TimelineItem { label = NotifyTypes.Label(one.notify), tooltip = kind.description, color = kind.color, window = one.IsWindow });
            }
            var times = Times();
            for (int i = 0; i < bars.Count; i++)
            {
                var bar = bars[i];
                (bar.start, bar.duration) = times[i];
                bars[i] = bar;
            }
            timeline.SetItems(Draft.Length, rows.ToArray(), bars, items.IndexOf(selected));
        }

        // What turns and carries it is said by the end of the turning, and by the metres.
        IEnumerable<RunDraft.Happening> Others() => Draft.Others.Where(o => o.notify is not (MotionWarpWindow or TrackTargetWindow));

        List<(float start, float duration)> Times() => items.Select(item =>
        {
            var (from, to) = item switch
            {
                RunDraft.Piece one => (Draft.Begins(one), Draft.Ends(one)),
                RunDraft.Blow one => Draft.TimeOf(one),
                RunDraft.Happening one => Draft.TimeOf(one),
                _ => (0f, Draft.Aimed)
            };
            return (from, to - from);
        }).ToList();

        void Move(int index, float start, float duration, bool finished)
        {
            switch (items[index])
            {
                case RunDraft.Blow one: Draft.Move(one, start, duration); break;
                case RunDraft.Happening one: Draft.Move(one, start, duration); break;
                case RunDraft.Piece: return;
                default: Draft.Aimed = start + duration; break;
            }
            if (finished) { Refresh(); Changed?.Invoke(); return; }
            timeline.Place(Times(), index);
            Measure();
        }

        internal void Select(object what)
        {
            selected = what;
            FillDetails();
        }
        #endregion

        #region What is selected
        void FillDetails()
        {
            FillPiece(Chosen);
            FillThing();
            closer.SetValueWithoutNotify(Mathf.Round((Draft.Extra ?? Draft.ModelExtra) * 100f) / 100f);
            closer.showMixedValue = Draft.Unlimited && Draft.Extra == null;
            closer.SetEnabled(Draft.CanWarp);
            closer.tooltip = Draft.CanWarp ? "Metres that it may at most come closer to its target than its clips go by themselves, until the blow." : "The attack that it is made like has no Motion Warping, so it goes as its clips do.";
            remove.SetEnabled(selected is RunDraft.Blow || selected is RunDraft.Piece && Draft.Pieces.Count > 1);
        }

        void FillPiece(RunDraft.Piece one)
        {
            piece.Clear();
            if (one == null) return;
            float length = one.clip ? one.clip.length : one.to;
            piece.Add(EditorUi.Heading(one.clip ? one.clip.name : "A clip that is gone"));
            piece.Add(Number("From", $"Seconds of the clip, which has {length:0.00}.", one.from, v => Draft.SetStretch(one, v, one.to)));
            piece.Add(Number("To", $"Seconds of the clip, which has {length:0.00}.", one.to, v => Draft.SetStretch(one, one.from, v)));
            piece.Add(Number("Speed", "2 is twice as fast. The blow stays at its moment of the clip.", one.speed, v => one.speed = Mathf.Clamp(v, 0.05f, 10f)));
            if (Draft.Pieces.IndexOf(one) > 0) piece.Add(Number("Blend", "Seconds in which the pose of the clip before goes over into this one. The picture does not show it.", one.ownBlend ? one.blend : (float?)null, v => (one.ownBlend, one.blend) = (v != null, Mathf.Max(0f, v ?? 0f)), "as the montage"));
            if (!Draft.CanWarp) return;
            piece.Add(Number("Ends Above", "Metres above its target at the end of this clip, for an attack from the air. The next one with the same height hangs there, and one with 0 comes down on the target.", Draft.HeightOf(one), v => (one.ownHeight, one.above) = (true, v is { } metres ? Mathf.Max(0f, metres) : null), "on the ground"));
            piece.Add(Number("Comes Closer", "Metres that it may come closer in this clip alone. Empty: it has its share of all.", one.closer, v => one.closer = v is { } metres ? Mathf.Max(0f, metres) : null, "its share"));
        }

        VisualElement Number(string label, string tooltip, float value, Action<float> set)
        {
            var field = EditorUi.Number(label, Mathf.Round(value * 1000f) / 1000f, v => Change(() => set(v)));
            field.tooltip = tooltip;
            return field;
        }

        // A number that may also be left out.
        VisualElement Number(string label, string tooltip, float? value, Action<float?> set, string without)
        {
            var field = new TextField(label) { value = value is { } number ? $"{number:0.##}" : "", isDelayed = true, tooltip = tooltip };
            field.textEdition.placeholder = without;
            field.RegisterValueChangedCallback(e =>
            {
                string text = e.newValue.Trim();
                if (text == "") Change(() => set(null));
                else if (float.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float typed) || float.TryParse(text, out typed)) Change(() => set(typed));
                else field.SetValueWithoutNotify(e.previousValue);
            });
            return field;
        }

        void FillThing()
        {
            thing.Clear();
            var notify = (selected as RunDraft.Blow)?.window ?? (selected as RunDraft.Happening)?.notify;
            if (notify == null) return;
            // Not HideAndDontSave: that also means that its fields cannot be edited.
            if (!scratch) (scratch = ScriptableObject.CreateInstance<MontageAsset>()).hideFlags = HideFlags.HideInHierarchy | HideFlags.DontSave;
            scratch.sections = new[] { new MontageSection { name = "Selected", notifies = new[] { NotifyTypes.Clone(notify) } } };
            thing.Add(EditorUi.Heading(NotifyTypes.Of(notify).name));
            thing.Add(NotifyTypes.Fields(scratch, 0, 0, () => TakeFields(selected)));
            if (selected is not RunDraft.Blow hit || Tip(hit.window) == null) return;
            thing.Add(EditorUi.Button("Find Its Moment", "Puts the blow where what strikes is fastest in the clip.", () =>
            {
                if (Draft.Database.Find(hit.piece.clip) is { } clip && Fastest(clip, hit.window) is { } fastest) Change(() => Draft.Strike(hit, fastest));
                else Refuse($"The character has no '{Tip(hit.window)}', or it does not move in this clip.");
            }));
        }

        // The fields write into the scratch, and what is selected takes them over. The fields themselves stay as they are.
        void TakeFields(object of)
        {
            if (of != selected || !scratch) return;
            var notify = NotifyTypes.Clone(scratch.sections[0].notifies[0]);
            if (of is RunDraft.Blow hit) hit.window = (AnimNotifyState)notify;
            else if (of is RunDraft.Happening other) other.notify = notify;
            FillTimeline();
            shownPiece = null;
            timeline.SetTime(timeline.Time, true);
            Changed?.Invoke();
        }
        #endregion
    }
}

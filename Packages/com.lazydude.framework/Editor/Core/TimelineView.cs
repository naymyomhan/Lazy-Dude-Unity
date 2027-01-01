using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.EditorTools
{
    /// <summary>A bar on a <see cref="TimelineView"/>.</summary>
    public struct TimelineItem
    {
        /// <summary>Texts of the bar.</summary>
        public string label, tooltip;
        /// <summary>Fill of the bar.</summary>
        public Color color;
        /// <summary>Row.</summary>
        public int track;
        /// <summary>Seconds.</summary>
        public float start, duration;
        /// <summary>Has a length that can be dragged.</summary>
        public bool window;
        /// <summary>Seconds that it stays between while it is dragged; with the same number twice, the whole timeline.</summary>
        public float from, to;
        /// <summary>Why it goes no further, shown when it is dragged beyond <see cref="from"/> or <see cref="to"/>.</summary>
        public string limit;
        /// <summary>Only to look at, on a timeline whose other items can be changed.</summary>
        public bool locked;
        /// <summary>Can be selected, but not dragged.</summary>
        public bool still;
    }

    /// <summary>
    /// A time ruler above named tracks of items. Items are dragged and windows are also resized at their ends (Shift
    /// moves the playhead along). The wheel zooms, the bar below and the middle button pan, a click on a track moves the playhead.
    /// </summary>
    public class TimelineView : VisualElement
    {
        /// <summary>Frames per second that times snap to.</summary>
        public const float FrameRate = 60f;
        const float EdgeWidth = 7f, PointWidth = 9f, LaneHeight = 22f, SnapPixels = 6f, ShortestView = 0.1f;

        readonly VisualElement ruler = new VisualElement(), overlay = new VisualElement { pickingMode = PickingMode.Ignore };
        readonly VisualElement playhead = new VisualElement { pickingMode = PickingMode.Ignore };
        readonly Label readout = new Label { pickingMode = PickingMode.Ignore };
        readonly ScrollView tracksView = new ScrollView(ScrollViewMode.Vertical) { verticalScrollerVisibility = ScrollerVisibility.Auto };
        readonly Scroller scroller;
        readonly List<VisualElement> bars = new List<VisualElement>(), lanes = new List<VisualElement>();
        readonly List<TimelineItem> items = new List<TimelineItem>();
        string[] trackNames = Array.Empty<string>();
        float duration = 1f, start, viewStart, viewLength = 1f, time, blendIn, blendOut;
        readonly bool readOnly;
        int selected = -1;

        /// <summary>The playhead moved.</summary>
        public event Action<float> TimeChanged;
        /// <summary>Index of the item, or -1 when nothing is selected any more.</summary>
        public event Action<int> Selected;
        /// <summary>Index, new start, new duration; the last argument is true once the drag is finished.</summary>
        public event Action<int, float, float, bool> Moved;
        /// <summary>Fills the right-click menu of a track; the number is the time under the pointer.</summary>
        public Action<DropdownMenu, int, float> TrackMenu;
        /// <summary>Fills the right-click menu of an item.</summary>
        public Action<DropdownMenu, int> ItemMenu;

        /// <summary>The track is a heading of those below it.</summary>
        public Func<int, bool> IsHeading;
        /// <summary>The wheel zooms. Off inside something that scrolls, such as an Inspector.</summary>
        public bool WheelZooms = true;

        /// <summary>An empty timeline.</summary>
        /// <param name="readOnly">The items cannot be changed; each track is one line high.</param>
        public TimelineView(bool readOnly = false)
        {
            this.readOnly = readOnly;
            styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>("Packages/com.lazydude.framework/Editor/Core/Timeline.uss"));
            AddToClassList("timeline");
            EnableInClassList("timeline--read-only", readOnly);
            ruler.AddToClassList("timeline__ruler");
            ruler.generateVisualContent += DrawRuler;
            ruler.AddManipulator(new DragManipulator((x, _, _, _) => SetTime(TimeAt(x), true)));
            tracksView.AddToClassList("timeline__tracks");
            overlay.AddToClassList("timeline__overlay");
            overlay.generateVisualContent += DrawGrid;
            playhead.AddToClassList("timeline__playhead");
            var head = new VisualElement { pickingMode = PickingMode.Ignore };
            head.AddToClassList("timeline__playhead-head");
            playhead.Add(head);
            readout.AddToClassList("timeline__readout");
            readout.style.display = DisplayStyle.None;
            overlay.Add(playhead);
            overlay.Add(readout);
            Add(ruler);
            Add(tracksView);
            scroller = new Scroller(0f, 1f, at => { if (!Mathf.Approximately(at, viewStart)) SetView(at, viewLength); }, SliderDirection.Horizontal);
            scroller.AddToClassList("timeline__scroller");
            scroller.RegisterCallback<GeometryChangedEvent>(_ => scroller.Adjust(viewLength / duration));   // its handle needs to know how long the bar is
            EditorUi.Show(scroller, false);
            Add(scroller);
            Add(overlay);

            overlay.RegisterCallback<GeometryChangedEvent>(_ => { StackAll(); Layout(); });
            RegisterCallback<WheelEvent>(OnWheel, TrickleDown.TrickleDown);
            RegisterCallback<PointerDownEvent>(StartPan);
            RegisterCallback<PointerMoveEvent>(Pan);
            RegisterCallback<PointerUpEvent>(EndPan);
        }

        float Width => Mathf.Max(1f, overlay.resolvedStyle.width);
        /// <summary>Something on it is held with the mouse. Its items have to stay until it is let go: what is built anew slips out of the hand.</summary>
        public bool IsDragging => panel?.GetCapturingElement(PointerId.mousePointerId) is VisualElement held && Contains(held);
        /// <summary>Seconds at the playhead.</summary>
        public float Time => time;
        /// <summary>Seconds shown at most.</summary>
        public float Duration => duration;

        /// <summary>Seconds where the content begins; what lies before is shaded and takes no items.</summary>
        public float Start
        {
            get => start;
            set { start = value; overlay.MarkDirtyRepaint(); }
        }

        float XOf(float t) => (t - viewStart) / viewLength * Width;
        float TimeAt(float x) => viewStart + x / Width * viewLength;
        static float Snap(float t) => Mathf.Round(t * FrameRate) / FrameRate;

        /// <summary>Time and frame, as every read-out of the tools shows it.</summary>
        public static string Clock(float t) => $"{t:0.000} s  ·  frame {t * FrameRate:0}";

        /// <summary>Moves the playhead and scrolls to it.</summary>
        public void SetTime(float value, bool notify)
        {
            time = Mathf.Clamp(value, 0f, duration);
            if (time < viewStart || time > viewStart + viewLength) SetView(time < viewStart || time > viewStart + 2f * viewLength ? time : viewStart + viewLength, viewLength);
            playhead.style.left = Mathf.Round(XOf(time));
            if (notify) TimeChanged?.Invoke(time);
        }

        /// <summary>Shades where the montage blends in and out.</summary>
        public void SetBlend(float fadeIn, float fadeOut)
        {
            (blendIn, blendOut) = (fadeIn, fadeOut);
            overlay.MarkDirtyRepaint();
        }

        /// <summary>Shows content.</summary>
        /// <param name="length">Seconds.</param>
        /// <param name="tracks">Names of the rows.</param>
        /// <param name="content">The items.</param>
        /// <param name="selection">Index of the selected item, or -1.</param>
        /// <param name="sameContent">It is what was shown before, changed: the zoom stays. Otherwise another length shows all of it.</param>
        public void SetItems(float length, string[] tracks, IEnumerable<TimelineItem> content, int selection, bool sameContent = false)
        {
            length = Mathf.Max(length, 0.01f);
            if (length != duration)
            {
                bool whole = !sameContent || viewLength >= duration;
                duration = length;
                if (whole) Fit(); else SetView(viewStart, viewLength);
            }
            trackNames = tracks;
            items.Clear();
            items.AddRange(content);
            selected = selection;
            Build();
        }

        /// <summary>Puts the items elsewhere, for example those that follow the one that is dragged, which stays under the mouse.</summary>
        /// <param name="times">Start and length of every item, in seconds.</param>
        /// <param name="dragged">The one that is dragged; -1 for none.</param>
        public void Place(IReadOnlyList<(float start, float duration)> times, int dragged)
        {
            for (int i = 0; i < items.Count && i < times.Count; i++)
            {
                if (i == dragged) continue;
                var item = items[i];
                (item.start, item.duration) = times[i];
                items[i] = item;
                Place(i);
            }
        }

        #region Building
        void Build()
        {
            tracksView.Clear();
            bars.Clear();
            lanes.Clear();
            bars.AddRange(items.Select(CreateBar));
            for (int i = 0; i < trackNames.Length; i++)
            {
                var row = new VisualElement();
                row.AddToClassList("timeline__track");
                row.EnableInClassList("timeline__track--head", IsHeading?.Invoke(i) == true);
                var name = new Label(trackNames[i]) { tooltip = readOnly ? trackNames[i] : null };
                name.AddToClassList("timeline__track-name");
                var lane = new VisualElement();
                lane.AddToClassList("timeline__lane");
                foreach (int index in ItemsOf(i)) lane.Add(bars[index]);
                int track = i;
                lane.AddManipulator(new DragManipulator((x, grabbed, _, _) =>
                {
                    if (grabbed != null && selected >= 0) Select(-1);
                    SetTime(TimeAt(x), true);
                }));
                if (!readOnly) lane.AddManipulator(new ContextualMenuManipulator(e =>
                    TrackMenu?.Invoke(e.menu, track, Mathf.Clamp(Snap(TimeAt(lane.WorldToLocal(e.mousePosition).x)), 0f, duration))));
                row.Add(name);
                row.Add(lane);
                tracksView.Add(row);
                lanes.Add(lane);
            }
            StackAll();
            Layout();
        }

        IEnumerable<int> ItemsOf(int track) => Enumerable.Range(0, items.Count).Where(i => items[i].track == track).OrderBy(i => items[i].start);

        /// <summary>Depends on the width of the window, not on the zoom, so items keep their lane while zooming.</summary>
        void StackAll()
        {
            for (int i = 0; i < lanes.Count; i++) lanes[i].style.height = Stack(i) * LaneHeight;
        }

        /// <summary>Puts items whose bars or labels would cover each other on lanes below; returns the number of lanes.</summary>
        int Stack(int track)
        {
            if (readOnly) return 1;
            var ends = new List<float>();
            foreach (int index in ItemsOf(track))
            {
                var item = items[index];
                float left = item.start / duration * Width, wide = item.duration / duration * Width;
                float right = left + (item.still && item.window ? wide : Mathf.Max(wide, 16f + item.label.Length * 6.5f));   // the text of one that stays where it is ends with its bar
                int lane = ends.FindIndex(end => end <= left + 0.5f);
                if (lane < 0) { lane = ends.Count; ends.Add(0f); }
                ends[lane] = right;
                bars[index].style.top = lane * LaneHeight + 2f;
            }
            return Mathf.Max(1, ends.Count);
        }

        VisualElement CreateBar(TimelineItem item, int index)
        {
            var bar = new VisualElement { tooltip = item.tooltip };
            bar.AddToClassList("timeline__bar");
            bar.AddToClassList(item.window ? "timeline__bar--window" : "timeline__bar--point");
            bar.style.backgroundColor = item.color;
            bar.EnableInClassList("timeline__bar--selected", index == selected);
            bool moves = !readOnly && !item.locked;
            bar.EnableInClassList("timeline__bar--still", item.still && item.window);
            bar.EnableInClassList("timeline__bar--moves", moves && !item.still);
            // A point is narrow, so its text can be grabbed as well.
            var label = new Label(item.label) { pickingMode = moves && !item.window ? PickingMode.Position : PickingMode.Ignore };
            label.AddToClassList("timeline__label");
            bar.Add(label);
            if (readOnly) bar.style.top = 2f;
            if (!moves) return bar;   // presses go on to the track and move the playhead
            if (item.window && !item.still) { bar.Add(Edge("left")); bar.Add(Edge("right")); }
            bar.AddManipulator(new DragManipulator((x, grabbed, finished, shift) => Drag(index, x, grabbed, finished, shift)));
            bar.AddManipulator(new ContextualMenuManipulator(e => { Select(index); ItemMenu?.Invoke(e.menu, index); e.StopPropagation(); }));
            return bar;
        }

        /// <summary>Only shows the resize cursor; the bar itself handles the drag.</summary>
        static VisualElement Edge(string side)
        {
            var edge = new VisualElement();
            edge.AddToClassList("timeline__edge");
            edge.AddToClassList("timeline__edge--" + side);
            return edge;
        }

        void Layout()
        {
            for (int i = 0; i < bars.Count; i++) Place(i);
            playhead.style.left = Mathf.Round(XOf(time));
            ruler.MarkDirtyRepaint();
            overlay.MarkDirtyRepaint();
        }

        void Place(int index)
        {
            float x = XOf(items[index].start);
            bars[index].style.left = items[index].window ? x : Mathf.Min(x, XOf(duration) - PointWidth);
            bars[index].EnableInClassList("timeline__bar--late", !items[index].window && x > Width * 0.85f);
            if (!items[index].window) return;
            float width = Mathf.Max(3f, items[index].duration / viewLength * Width);
            bars[index].style.width = width;
            foreach (var edge in bars[index].Children()) if (edge.ClassListContains("timeline__edge")) edge.style.width = EdgeOf(width);
        }
        #endregion

        #region Dragging
        // A short window keeps a middle to take hold of.
        static float EdgeOf(float width) => Mathf.Min(EdgeWidth, width / 3f);

        enum Grip { Whole, Start, End }
        Grip grip;
        TimelineItem original;

        void Drag(int index, float x, float? grabbed, bool finished, bool scrub)
        {
            if (grabbed is float inside)
            {
                original = items[index];
                float barWidth = bars[index].resolvedStyle.width;
                grip = !original.window ? Grip.Whole : inside < EdgeOf(barWidth) ? Grip.Start : inside > barWidth - EdgeOf(barWidth) ? Grip.End : Grip.Whole;
                Select(index);
                return;
            }
            if (original.still) return;
            float delta = x / Width * viewLength;
            float start = original.start, end = original.start + original.duration, frame = 1f / FrameRate;
            float first = Mathf.Max(Start, original.from), last = original.to > original.from ? Mathf.Min(duration, original.to) : duration;
            bool stopped = false;
            if (Mathf.Abs(x) >= 1f)
            {
                stopped = grip != Grip.End && original.start + delta < first - frame || grip != Grip.Start && original.start + original.duration + delta > last + frame;
                if (grip == Grip.Whole)
                {
                    start = Mathf.Clamp(SnapTo(start + delta), first, Mathf.Max(first, last - original.duration));
                    end = start + original.duration;
                }
                else if (grip == Grip.Start) start = Mathf.Clamp(SnapTo(start + delta), first, end - frame);
                else end = Mathf.Clamp(SnapTo(end + delta), start + frame, last);
            }

            var item = items[index];
            item.start = start;
            item.duration = original.window ? end - start : 0f;
            items[index] = item;
            Place(index);
            float held = grip == Grip.End ? end : start;
            ShowReadout(held, !finished, stopped ? original.limit : null);
            if (scrub) SetTime(held, true);
            Moved?.Invoke(index, item.start, item.duration, finished);
        }

        /// <summary>To the playhead when it is close, otherwise to whole frames.</summary>
        float SnapTo(float t) => Mathf.Abs(XOf(t) - XOf(time)) < SnapPixels ? time : Snap(t);

        void ShowReadout(float t, bool visible, string limit)
        {
            readout.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            readout.text = string.IsNullOrEmpty(limit) ? Clock(t) : $"{Clock(t)}  ·  {limit}";
            readout.style.left = Mathf.Clamp(XOf(t) + 8f, 0f, Mathf.Max(0f, Width - 15f - readout.text.Length * 6f));
        }

        void Select(int index)
        {
            selected = index;
            for (int i = 0; i < bars.Count; i++) bars[i].EnableInClassList("timeline__bar--selected", i == index);
            Selected?.Invoke(index);
        }
        #endregion

        #region Zoom and pan
        float panX;
        bool panning;

        /// <summary>Shows the whole length.</summary>
        public void Fit() => SetView(0f, duration);

        /// <summary>Shows less or more around the playhead, or around the middle when the playhead is not in view.</summary>
        /// <param name="factor">0.5 shows half as many seconds.</param>
        public void Zoom(float factor)
        {
            bool sees = time >= viewStart && time <= viewStart + viewLength;
            ZoomAt(sees ? XOf(time) : Width / 2f, factor);
        }

        void ZoomAt(float x, float factor)
        {
            float under = TimeAt(x), length = Mathf.Clamp(viewLength * factor, Mathf.Min(ShortestView, duration), duration);
            SetView(under - x / Width * length, length);
        }

        void SetView(float start, float length)
        {
            viewLength = Mathf.Clamp(length, Mathf.Min(ShortestView, duration), duration);
            viewStart = Mathf.Clamp(start, 0f, duration - viewLength);
            EditorUi.Show(scroller, viewLength < duration - 1e-4f);
            scroller.slider.highValue = Mathf.Max(1e-4f, duration - viewLength);
            scroller.slider.SetValueWithoutNotify(viewStart);
            scroller.Adjust(viewLength / duration);
            Layout();
        }

        void OnWheel(WheelEvent e)
        {
            float x = overlay.WorldToLocal(e.mousePosition).x;
            if (x < 0f || !WheelZooms) return;   // over the track names the list scrolls
            if (e.shiftKey) SetView(viewStart + Mathf.Clamp(e.delta.y + e.delta.x, -5f, 5f) * viewLength * 0.05f, viewLength);
            else ZoomAt(x, Mathf.Pow(1.1f, Mathf.Clamp(e.delta.y, -5f, 5f)));
            e.StopPropagation();
        }

        void StartPan(PointerDownEvent e)
        {
            if (e.button != (int)MouseButton.MiddleMouse) return;
            panning = true;
            panX = e.position.x;
            this.CapturePointer(e.pointerId);
        }

        void Pan(PointerMoveEvent e)
        {
            if (!panning) return;
            SetView(viewStart - (e.position.x - panX) / Width * viewLength, viewLength);
            panX = e.position.x;
        }

        void EndPan(PointerUpEvent e)
        {
            if (!panning) return;
            panning = false;
            this.ReleasePointer(e.pointerId);
        }
        #endregion

        #region Drawing
        static readonly float[] Steps = { 0.05f, 0.1f, 0.25f, 0.5f, 1f, 5f, 10f };

        /// <summary>Seconds between two labels: the smallest step that leaves room for the text.</summary>
        float LabelStep => Steps.FirstOrDefault(s => s / viewLength * Width >= 70f) is > 0f and var step ? step : 30f;

        void DrawRuler(MeshGenerationContext context)
        {
            var painter = context.painter2D;
            painter.lineWidth = 1f;
            painter.strokeColor = new Color(0.6f, 0.6f, 0.6f, 0.7f);
            float step = LabelStep, small = step / 5f;
            for (int i = Mathf.CeilToInt(viewStart / small - 1e-3f); i * small <= viewStart + viewLength + 1e-4f; i++)
            {
                bool labelled = i % 5 == 0;
                float x = XOf(i * small);
                painter.BeginPath();
                painter.MoveTo(new Vector2(x, labelled ? 10f : 17f));
                painter.LineTo(new Vector2(x, 24f));
                painter.Stroke();
                if (labelled) context.DrawText((i * small).ToString(step < 0.1f ? "0.00" : "0.0#"), new Vector2(x + 4f, 5f), 10f, new Color(0.6f, 0.6f, 0.6f));
            }
        }

        void DrawGrid(MeshGenerationContext context)
        {
            var painter = context.painter2D;
            float height = overlay.resolvedStyle.height;
            if (start > 0f)
            {
                painter.fillColor = new Color(0f, 0f, 0f, 0.35f);
                painter.BeginPath();
                painter.MoveTo(new Vector2(XOf(0f), 24f));
                painter.LineTo(new Vector2(XOf(start), 24f));
                painter.LineTo(new Vector2(XOf(start), height));
                painter.LineTo(new Vector2(XOf(0f), height));
                painter.ClosePath();
                painter.Fill();
            }
            Blend(start, start + blendIn, true);
            Blend(duration - blendOut, duration, false);

            painter.lineWidth = 1f;
            painter.strokeColor = new Color(0.5f, 0.5f, 0.5f, 0.13f);
            for (int i = Mathf.CeilToInt(viewStart / LabelStep); i * LabelStep <= viewStart + viewLength; i++)
            {
                painter.BeginPath();
                painter.MoveTo(new Vector2(XOf(i * LabelStep), 24f));
                painter.LineTo(new Vector2(XOf(i * LabelStep), height));
                painter.Stroke();
            }

            // Darker where the montage has less weight.
            void Blend(float from, float to, bool rising)
            {
                if (to <= from) return;
                painter.fillColor = new Color(0f, 0f, 0f, 0.16f);
                painter.BeginPath();
                painter.MoveTo(new Vector2(XOf(from), 24f));
                painter.LineTo(new Vector2(XOf(to), 24f));
                painter.LineTo(new Vector2(XOf(rising ? from : to), height));
                painter.ClosePath();
                painter.Fill();
            }
        }
        #endregion
    }

    /// <summary>
    /// Reports a drag: position, <c>grabbed</c> (position inside the target, only while pressing), finished, Shift held.
    /// An item gets the distance from where it was pressed; a ruler or lane, which stay in place, get the position.
    /// </summary>
    class DragManipulator : PointerManipulator
    {
        readonly Action<float, float?, bool, bool> moved;
        float pressed, last;
        bool dragging;

        public DragManipulator(Action<float, float?, bool, bool> moved)
        {
            this.moved = moved;
            activators.Add(new ManipulatorActivationFilter { button = MouseButton.LeftMouse });
            activators.Add(new ManipulatorActivationFilter { button = MouseButton.LeftMouse, modifiers = EventModifiers.Shift });
        }

        protected override void RegisterCallbacksOnTarget()
        {
            target.RegisterCallback<PointerDownEvent>(Down);
            target.RegisterCallback<PointerMoveEvent>(Move);
            target.RegisterCallback<PointerUpEvent>(Up);
            target.RegisterCallback<PointerCaptureOutEvent>(Lost);
        }

        protected override void UnregisterCallbacksFromTarget()
        {
            target.UnregisterCallback<PointerDownEvent>(Down);
            target.UnregisterCallback<PointerMoveEvent>(Move);
            target.UnregisterCallback<PointerUpEvent>(Up);
            target.UnregisterCallback<PointerCaptureOutEvent>(Lost);
        }

        // Bars move under the pointer, so distances are measured in the window.
        bool IsBar => target.ClassListContains("timeline__bar");
        float Position(Vector3 local, Vector3 inWindow) => IsBar ? inWindow.x - pressed : local.x;

        void Down(PointerDownEvent e)
        {
            if (dragging || !CanStartManipulation(e)) return;
            dragging = true;
            pressed = e.position.x;
            last = IsBar ? 0f : e.localPosition.x;
            target.CapturePointer(e.pointerId);
            moved(e.localPosition.x, e.localPosition.x, false, e.shiftKey);
            e.StopPropagation();
        }

        void Move(PointerMoveEvent e)
        {
            if (dragging) moved(last = Position(e.localPosition, e.position), null, false, e.shiftKey);
        }

        void Up(PointerUpEvent e)
        {
            if (!dragging) return;
            dragging = false;
            target.ReleasePointer(e.pointerId);
            moved(Position(e.localPosition, e.position), null, true, e.shiftKey);
            e.StopPropagation();
        }

        // Something else took the mouse, for example another window: it ends where it was last.
        void Lost(PointerCaptureOutEvent e)
        {
            if (!dragging) return;
            dragging = false;
            if (target.panel != null) moved(last, null, true, false);
        }
    }
}

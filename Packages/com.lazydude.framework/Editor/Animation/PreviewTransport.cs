using System;
using System.Collections.Generic;
using LazyDude.EditorTools;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.Animation.EditorTools
{
    /// <summary>Playback bar of a clip window: jump, step by frame, play, loop, speed and the clock.</summary>
    [NoAutoStaticsCleanup]
    public class PreviewTransport : VisualElement
    {
        static readonly List<float> Speeds = new List<float> { 0.1f, 0.25f, 0.5f, 1f };

        const float ZoomStep = 0.7f;   // share of the seconds that one click leaves in view

        readonly TimelineView timeline;
        readonly Button play;
        readonly Label clock = new Label();
        double last;
        float speed = 1f;
        bool playing, loop = true;

        /// <summary>The first of the buttons on the right.</summary>
        internal int ToolsAt => childCount - 3;

        /// <summary>Drives a timeline and shows its time with <paramref name="pose"/>.</summary>
        public PreviewTransport(TimelineView timeline, Action<float> pose)
        {
            this.timeline = timeline;
            AddToClassList("transport");
            Add(EditorUi.IconButton("Animation.FirstKey", "To the start (Home)", () => Jump(timeline.Start)));
            Add(EditorUi.IconButton("Animation.PrevKey", "One frame back (Left arrow)", () => Step(-1)));
            Add(play = EditorUi.IconButton("Animation.Play", "Play or pause (Space)", Toggle));
            Add(EditorUi.IconButton("Animation.NextKey", "One frame on (Right arrow)", () => Step(1)));
            Add(EditorUi.IconButton("Animation.LastKey", "To the end (End)", () => Jump(timeline.Duration)));

            var looping = new Toggle { text = "Loop", value = loop };
            looping.RegisterValueChangedCallback(e => loop = e.newValue);
            Add(looping);
            var speeds = new PopupField<float>(Speeds, speed, Percent, Percent) { tooltip = "Playback speed" };
            speeds.RegisterValueChangedCallback(e => speed = e.newValue);
            Add(speeds);
            clock.AddToClassList("transport__clock");
            Add(clock);
            var space = new VisualElement();
            space.AddToClassList("transport__space");
            Add(space);
            Add(new Button(() => timeline.Zoom(1f / ZoomStep)) { text = "−", tooltip = "Zoom out (wheel)", focusable = false });
            Add(new Button(() => timeline.Zoom(ZoomStep)) { text = "+", tooltip = "Zoom in (wheel). Middle button, or Shift and the wheel: pan.", focusable = false });
            Add(new Button(timeline.Fit) { text = "Fit", tooltip = "Show all of it (F)", focusable = false });

            timeline.TimeChanged += t => { clock.text = TimelineView.Clock(t); pose(t); };
            schedule.Execute(Tick).Every(15);
        }

        static string Percent(float value) => $"{value * 100f:0}%";

        /// <summary>Shows the time again after the content changed.</summary>
        public void Refresh() => timeline.SetTime(timeline.Time, true);

        /// <summary>Space, arrows, Home, End and F; true when the key was one of them.</summary>
        public bool HandleKey(KeyCode key)
        {
            switch (key)
            {
                case KeyCode.Space: Toggle(); return true;
                case KeyCode.LeftArrow: Step(-1); return true;
                case KeyCode.RightArrow: Step(1); return true;
                case KeyCode.Home: Jump(timeline.Start); return true;
                case KeyCode.End: Jump(timeline.Duration); return true;
                case KeyCode.F: timeline.Fit(); return true;
                default: return false;
            }
        }

        void Step(int frames) => Jump((Mathf.Round(timeline.Time * TimelineView.FrameRate) + frames) / TimelineView.FrameRate);

        void Jump(float time)
        {
            SetPlaying(false);
            timeline.SetTime(time, true);
        }

        void Toggle()
        {
            if (!playing && timeline.Time >= timeline.Duration) timeline.SetTime(timeline.Start, true);
            SetPlaying(!playing);
        }

        void SetPlaying(bool value)
        {
            playing = value;
            play.Q<Image>().image = EditorGUIUtility.IconContent(playing ? "PauseButton" : "Animation.Play").image;
            last = EditorApplication.timeSinceStartup;
        }

        void Tick()
        {
            if (!playing) return;
            double now = EditorApplication.timeSinceStartup;
            float next = timeline.Time + (float)(now - last) * speed;
            last = now;
            if (next >= timeline.Duration && !loop) { Jump(timeline.Duration); return; }
            timeline.SetTime(next < timeline.Duration ? next : timeline.Start, true);
        }
    }
}

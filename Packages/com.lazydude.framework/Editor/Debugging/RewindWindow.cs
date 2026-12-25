using System.Collections.Generic;
using System.Linq;
using LazyDude.EditorTools;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.Debugging.EditorTools
{
    /// <summary>
    /// Records the last seconds while the game runs. When the game is paused, a timeline shows what every character did,
    /// and the characters themselves go back to any moment of it.
    /// </summary>
    [NoAutoStaticsCleanup]
    class RewindWindow : EditorWindow
    {
        const string RecordKey = "LazyDude.Rewind.Record", SecondsKey = "LazyDude.Rewind.Seconds";
        static readonly List<float> Speeds = new List<float> { 0.1f, 0.25f, 0.5f, 1f };
        static readonly List<int> Lengths = new List<int> { 10, 30, 60, 120 };

        readonly DebugPage nothing = new DebugPage();
        List<RecordedCharacter> shown = new List<RecordedCharacter>();
        List<RecordingRow> rows = new List<RecordingRow>();
        RecordedCharacter selected;
        VisualElement content, steps;
        ListView list;
        TimelineView timeline;
        DebugPageView page;
        Label clock, state;
        Button pause, play;
        VisualElement live, empty;
        int index = -1;
        float speed = 1f;
        double last;
        bool playing;

        static bool Records { get => EditorPrefs.GetBool(RecordKey, true); set => EditorPrefs.SetBool(RecordKey, value); }
        static int Seconds { get => EditorPrefs.GetInt(SecondsKey, 30); set => EditorPrefs.SetInt(SecondsKey, value); }
        static Recorder Recorder => Recorder.Instance;
        static bool CanLookBack => Application.isPlaying && EditorApplication.isPaused && Recorder && Recorder.Moments.Count > 0;

        [MenuItem(EditorUi.Menu + "Rewind")]
        static void Open() => GetWindow<RewindWindow>("Rewind").minSize = new Vector2(760f, 320f);

        void OnEnable()
        {
            SceneView.duringSceneGui += DrawInScene;
            EditorApplication.pauseStateChanged += OnPause;
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        void OnDisable()
        {
            SceneView.duringSceneGui -= DrawInScene;
            EditorApplication.pauseStateChanged -= OnPause;
            EditorApplication.playModeStateChanged -= OnPlayMode;
            if (Application.isPlaying) Recorder.End();
        }

        void CreateGUI()
        {
            EditorUi.Style(rootVisualElement);
            var record = new Toggle { text = "Record", value = Records, tooltip = "Records while the game runs and this window is open." };
            record.AddToClassList("tool__inline-toggle");
            record.RegisterValueChangedCallback(e => { Records = e.newValue; Begin(); });
            var length = new PopupField<int>(Lengths, Mathf.Max(Lengths.IndexOf(Seconds), 0), Last, Last) { tooltip = "How much is remembered." };
            length.RegisterValueChangedCallback(e => { Seconds = e.newValue; Begin(); });
            pause = EditorUi.Button("", "", () => EditorApplication.isPaused = !EditorApplication.isPaused);
            pause.AddToClassList("tool__main-button");

            steps = EditorUi.Box("tool__toolbar",
                EditorUi.IconButton("Animation.FirstKey", "To the oldest moment (Home)", () => Jump(0)),
                EditorUi.IconButton("Animation.PrevKey", "One frame back (Left arrow)", () => Jump(index - 1)),
                play = EditorUi.IconButton("Animation.Play", "Play what was recorded (Space)", TogglePlaying),
                EditorUi.IconButton("Animation.NextKey", "One frame on (Right arrow)", () => Jump(index + 1)),
                EditorUi.IconButton("Animation.LastKey", "To the present (End)", () => Jump(int.MaxValue)));
            steps.style.marginBottom = 0f;
            steps.style.marginLeft = 8f;
            var speeds = new PopupField<float>(Speeds, speed, Percent, Percent) { tooltip = "Speed of playing" };
            speeds.RegisterValueChangedCallback(e => speed = e.newValue);
            steps.Add(speeds);
            clock = new Label();
            clock.style.marginLeft = 10f;
            steps.Add(clock);
            var bar = EditorUi.Box("tool__toolbar", record, length, pause, steps);
            bar.style.paddingTop = bar.style.paddingLeft = 4f;

            list = new ListView { fixedItemHeight = 20f, makeItem = EditorUi.ListItem, bindItem = (item, i) => EditorUi.Bind(item, shown[i].Name, shown[i].Object ? "" : "gone"), selectionType = SelectionType.Single };
            list.AddToClassList("tool__list");
            list.selectionChanged += _ => { if (list.selectedIndex >= 0 && list.selectedIndex < shown.Count) Choose(shown[list.selectedIndex]); };
            list.itemsChosen += _ => { if (selected?.Object) { Selection.activeGameObject = selected.Object; SceneView.FrameLastActiveSceneView(); } };
            var left = EditorUi.Box("tool__pane", list, EditorUi.Hint("Double-click a name to see the character in the Scene view."));
            left.style.minWidth = 150f;

            timeline = new TimelineView(true) { IsHeading = i => rows[i].IsHeading };
            timeline.TimeChanged += t => { Stop(); ShowAt(IndexAt(t)); };
            live = EditorUi.Box("tool__empty", state = EditorUi.Text("", "tool__hint"), EditorUi.Button("Look Back", "Pauses the game.", () => EditorApplication.isPaused = true));
            var middle = EditorUi.Box("tool__grow", timeline, live);
            middle.focusable = true;
            middle.RegisterCallback<PointerDownEvent>(_ => middle.Focus(), TrickleDown.TrickleDown);
            middle.RegisterCallback<KeyDownEvent>(OnKey);

            page = new DebugPageView();
            var scroll = new ScrollView();
            scroll.Add(page);
            scroll.style.flexGrow = 1f;
            scroll.style.minWidth = 220f;
            scroll.style.backgroundColor = new Color(0.07f, 0.09f, 0.12f);
            content = EditorUi.Box("tool__grow", bar, EditorUi.Split(0, 170f, TwoPaneSplitViewOrientation.Horizontal, "rewind-list", left, EditorUi.Split(1, 320f, TwoPaneSplitViewOrientation.Horizontal, "rewind-page", middle, scroll)));
            empty = EditorUi.Empty("Start Play Mode and play. When something looks wrong, pause: the last seconds can be looked at again, frame by frame.", "Play", () => EditorApplication.isPlaying = true);
            rootVisualElement.Add(content);
            rootVisualElement.Add(empty);
            rootVisualElement.schedule.Execute(Refresh).Every(100);
            rootVisualElement.schedule.Execute(Advance).Every(15);
            Begin();
            Enter();
        }

        static string Last(int seconds) => $"Last {seconds} s";
        static string Percent(float value) => $"{value * 100f:0}%";

        void Begin()
        {
            if (!Application.isPlaying) return;
            if (Records) Recorder.Begin(Seconds);
            else Recorder.End();
            Enter();
        }

        void OnPlayMode(PlayModeStateChange change)
        {
            (selected, index) = (null, -1);
            if (change == PlayModeStateChange.EnteredPlayMode) Begin();
            else Enter();
        }

        void OnPause(PauseState now)
        {
            if (now == PauseState.Unpaused && Recorder) Recorder.Release();
            Enter();
        }

        // Sets the window up for running or looking back.
        void Enter()
        {
            if (content == null) return;
            Stop();
            index = -1;
            EditorUi.Show(content, Application.isPlaying);
            EditorUi.Show(empty, !Application.isPlaying);
            EditorUi.Show(timeline, CanLookBack);
            EditorUi.Show(live, !CanLookBack);
            steps.SetEnabled(CanLookBack);
            pause.text = CanLookBack ? "Back to the Game" : "Look Back";
            pause.tooltip = CanLookBack ? "The game goes on from the present (Ctrl+Shift+P)." : "Pauses the game (Ctrl+Shift+P) and shows its last seconds.";
            clock.text = "";
            FillList();
            if (CanLookBack) { BuildRows(); Jump(int.MaxValue); }
            Refresh();
        }

        void FillList()
        {
            shown = Recorder ? Recorder.Characters.OrderBy(c => c.Name).ToList() : new List<RecordedCharacter>();
            if (!shown.Contains(selected)) selected = shown.FirstOrDefault();
            list.itemsSource = shown;
            list.RefreshItems();
            list.SetSelectionWithoutNotify(selected == null ? new int[0] : new[] { shown.IndexOf(selected) });
        }

        void Choose(RecordedCharacter who)
        {
            selected = who;
            if (CanLookBack) { BuildRows(); ShowAt(index); }
            else Refresh();
        }

        void BuildRows()
        {
            rows = selected == null ? new List<RecordingRow>() : RecordingRows.Of(Recorder.Moments, selected);
            timeline.SetItems(TimeOf(Recorder.Moments.Count - 1), rows.Select(r => r.Name).ToArray(), rows.SelectMany((r, i) => r.Items.Select(item => { item.track = i; return item; })), -1);
        }

        void Refresh()
        {
            if (!Application.isPlaying || CanLookBack) return;
            if (Recorder && Recorder.Characters.Count != shown.Count) FillList();
            pause.SetEnabled(Recorder);
            live.Q<Button>().style.display = Recorder ? DisplayStyle.Flex : DisplayStyle.None;
            int count = Recorder ? Recorder.Moments.Count : 0;
            state.text = !Recorder ? "Nothing is recorded. Switch Record on." : count == 0 ? "Recording…" : $"Recording: {TimeOf(count - 1):0} s of {shown.Count} characters. Pause when something looks wrong.";
            page.Show(count > 0 ? PageAt(count - 1) : nothing);
        }

        static float TimeOf(int i) => i < 0 ? 0f : Recorder.Moments[i].Time - Recorder.Moments[0].Time;

        static int IndexAt(float time)
        {
            var moments = Recorder.Moments;
            int low = 0, high = moments.Count - 1;
            while (low < high)
            {
                int middle = (low + high + 1) / 2;
                if (TimeOf(middle) <= time + 1e-4f) low = middle; else high = middle - 1;
            }
            return low;
        }

        DebugPage PageAt(int i) => selected != null && Recorder.Moments[i].Of(selected) is { } snapshot ? snapshot.Page : nothing;

        void Jump(int to)
        {
            Stop();
            if (!CanLookBack) return;
            to = Mathf.Clamp(to, 0, Recorder.Moments.Count - 1);
            timeline.SetTime(TimeOf(to), false);
            ShowAt(to);
        }

        void ShowAt(int i)
        {
            if (!CanLookBack) return;
            index = Mathf.Clamp(i, 0, Recorder.Moments.Count - 1);
            var moment = Recorder.Moments[index];
            if (index == Recorder.Moments.Count - 1) Recorder.Release();
            else Recorder.Show(moment);
            float ago = TimeOf(Recorder.Moments.Count - 1) - TimeOf(index);
            clock.text = $"{(ago < 0.0005f ? "now" : $"{ago:0.00} s ago")}  ·  frame {moment.Frame}";
            page.Show(PageAt(index));
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }

        void TogglePlaying()
        {
            if (!CanLookBack) return;
            if (playing) { Stop(); return; }
            if (index >= Recorder.Moments.Count - 1) Jump(0);
            playing = true;
            play.Q<Image>().image = EditorGUIUtility.IconContent("PauseButton").image;
            last = EditorApplication.timeSinceStartup;
        }

        void Stop()
        {
            playing = false;
            if (play != null) play.Q<Image>().image = EditorGUIUtility.IconContent("Animation.Play").image;
        }

        void Advance()
        {
            if (!playing) return;
            if (!CanLookBack) { Stop(); return; }
            double now = EditorApplication.timeSinceStartup;
            float time = timeline.Time + (float)(now - last) * speed;
            last = now;
            timeline.SetTime(time, false);
            ShowAt(IndexAt(time));
            if (index >= Recorder.Moments.Count - 1) Stop();
        }

        void OnKey(KeyDownEvent e)
        {
            switch (e.keyCode)
            {
                case KeyCode.Space: TogglePlaying(); break;
                case KeyCode.LeftArrow: Jump(index - 1); break;
                case KeyCode.RightArrow: Jump(index + 1); break;
                case KeyCode.Home: Jump(0); break;
                case KeyCode.End: Jump(int.MaxValue); break;
                case KeyCode.F: timeline.Fit(); break;
                default: return;
            }
            e.StopPropagation();
        }

        void OnSelectionChange()
        {
            var chosen = Selection.activeTransform ? shown.Find(c => c.Object && Selection.activeTransform.IsChildOf(c.Object.transform)) : null;
            if (chosen == null || chosen == selected) return;
            list.SetSelection(shown.IndexOf(chosen));
        }

        void DrawInScene(SceneView scene) { if (CanLookBack && index >= 0) DebuggerWindow.DrawShapes(PageAt(index)); }
    }
}

using System.Collections.Generic;
using System.Linq;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.Debugging.EditorTools
{
    /// <summary>
    /// The Gameplay Debugger as a window: every character on the left, what it is doing on the right. It also works
    /// while the game is paused, and draws the character's shapes in the Scene view.
    /// </summary>
    class DebuggerWindow : EditorWindow
    {
        readonly DebugPage page = new DebugPage();
        List<DebugTarget> targets = new List<DebugTarget>(), shown = new List<DebugTarget>();
        ListView list;
        DebugPageView view;
        ScrollView scroll;
        VisualElement empty, content;
        PartButtons parts;
        string search = "", part;
        GameObject selected;

        [MenuItem(EditorUi.Menu + "Gameplay Debugger")]
        static void Open() => GetWindow<DebuggerWindow>("Gameplay Debugger").minSize = new Vector2(520f, 300f);

        void OnEnable() => SceneView.duringSceneGui += DrawInScene;
        void OnDisable() => SceneView.duringSceneGui -= DrawInScene;

        void CreateGUI()
        {
            EditorUi.Style(rootVisualElement);
            var filter = new UnityEditor.UIElements.ToolbarSearchField { tooltip = "Find a character by name" };
            filter.style.width = StyleKeyword.Auto;
            filter.RegisterValueChangedCallback(e => { search = e.newValue; Filter(); });
            list = new ListView { fixedItemHeight = 20f, makeItem = EditorUi.ListItem, bindItem = (item, i) => EditorUi.Bind(item, shown[i].Object ? shown[i].Object.name : "", ""), selectionType = SelectionType.Single };
            list.AddToClassList("tool__list");
            list.selectionChanged += _ => { if (list.selectedIndex >= 0 && list.selectedIndex < shown.Count) Choose(shown[list.selectedIndex].Object); };
            list.itemsChosen += _ => { if (selected) { Selection.activeGameObject = selected; SceneView.FrameLastActiveSceneView(); } };
            var overlay = EditorUi.Button("Show in the Game View", "The same over the game (F1).", () => ShowInGame());
            var left = EditorUi.Box("tool__pane", filter, list, EditorUi.Hint("Double-click a name to see the character in the Scene view."), overlay);

            parts = new PartButtons(title => { part = title; Refresh(); });
            view = new DebugPageView();
            scroll = new ScrollView();
            scroll.Add(view);
            scroll.style.flexGrow = 1f;
            scroll.style.backgroundColor = new Color(0.07f, 0.09f, 0.12f);
            var right = EditorUi.Box("tool__pane", parts, scroll);
            content = EditorUi.Split(0, 210f, TwoPaneSplitViewOrientation.Horizontal, "debugger", left, right);
            empty = EditorUi.Empty("Start Play Mode to see what the characters are doing.", "Play", () => EditorApplication.isPlaying = true);
            rootVisualElement.Add(content);
            rootVisualElement.Add(empty);
            rootVisualElement.schedule.Execute(Refresh).Every(100);
            rootVisualElement.schedule.Execute(Search).Every(1000);
            Search();
        }

        void ShowInGame()
        {
            var debugger = GameplayDebugger.Instance;
            if (!debugger) return;
            debugger.Show(true);
            if (selected) debugger.Select(selected);
        }

        void Search()
        {
            EditorUi.Show(content, Application.isPlaying);
            EditorUi.Show(empty, !Application.isPlaying);
            targets = Application.isPlaying ? DebugTarget.FindAll() : new List<DebugTarget>();
            Filter();
            Refresh();
        }

        void Filter()
        {
            shown = targets.Where(t => t.Object && t.Object.name.IndexOf(search, System.StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            list.itemsSource = shown;
            list.RefreshItems();
            int index = shown.FindIndex(t => t.Object == selected);
            if (index < 0 && shown.Count > 0) { index = 0; Choose(shown[0].Object); }
            list.SetSelectionWithoutNotify(index < 0 ? new int[0] : new[] { index });
        }

        void Choose(GameObject target)
        {
            selected = target;
            part = null;
            Refresh();
        }

        void Refresh()
        {
            var target = targets.Find(t => t.Object && t.Object == selected);
            page.Clear();
            parts.Show(target == null ? new List<string>() : target.Parts.Select(p => p.DebugTitle).Distinct().ToList(), part);
            target?.Describe(page, part);
            view.Show(page);
            if (page.Shapes.Count > 0) SceneView.RepaintAll();
        }

        void DrawInScene(SceneView scene) => DrawShapes(page);

        /// <summary>Draws the shapes of a page into the Scene view.</summary>
        internal static void DrawShapes(DebugPage page)
        {
            foreach (var shape in page.Shapes)
            {
                Handles.color = shape.Color;
                if (shape.Points.Length > 1) Handles.DrawAAPolyLine(3f, shape.Points);
                else Handles.SphereHandleCap(0, shape.Points[0], Quaternion.identity, HandleUtility.GetHandleSize(shape.Points[0]) * 0.08f, EventType.Repaint);
                if (!string.IsNullOrEmpty(shape.Text)) Handles.Label(shape.Points[0], shape.Text);
            }
        }

        // A row of buttons, one per part, and one for all of them.
        class PartButtons : VisualElement
        {
            readonly System.Action<string> choose;
            string signature;

            public PartButtons(System.Action<string> choose) { this.choose = choose; AddToClassList("chips"); }

            public void Show(List<string> titles, string current)
            {
                string now = string.Join("|", titles) + "#" + current;
                if (now == signature) return;
                signature = now;
                Clear();
                if (titles.Count < 2) return;
                foreach (string title in titles.Prepend(null))
                {
                    var button = EditorUi.Button(title ?? "All", null, () => choose(title));
                    button.AddToClassList("chip__add");
                    button.style.opacity = title == current ? 1f : 0.55f;
                    Add(button);
                }
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using LazyDude.Debugging;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.AI.EditorTools
{
    /// <summary>
    /// Edits a state tree: the states as a table that reads from left to right, and the settings of the selected one
    /// beside it. While the game runs, it follows a character: its active states light up.
    /// </summary>
    public class StateTreeWindow : EditorWindow
    {
        [SerializeField] StateTree tree;
        [SerializeField] int selected;

        readonly DebugPage page = new DebugPage();
        readonly HashSet<int> lit = new HashSet<int>();
        SerializedObject serialized;
        MultiColumnTreeView view;
        ObjectField assetField;
        VisualElement details, problems, content, empty, buttons, live;
        DebugPageView livePage;
        Button follow;
        StateTreeRunner runner;
        string built;

        [MenuItem(EditorUi.Menu + "State Tree", false, 11)]
        static void OpenEmpty() => Open(Selection.activeObject as StateTree);

        /// <summary>Opens the window with a tree.</summary>
        public static StateTreeWindow Open(StateTree asset)
        {
            var window = GetWindow<StateTreeWindow>("State Tree");
            window.minSize = new Vector2(620f, 320f);
            if (asset) window.Load(asset);
            return window;
        }

        [OnOpenAsset]
        static bool OnOpenAsset(EntityId id, int line)
        {
            if (EditorUtility.EntityIdToObject(id) is not StateTree asset) return false;
            Open(asset);
            return true;
        }

        StateTreeState Selected => tree ? tree.Find(selected) : null;

        void OnEnable() => Undo.undoRedoPerformed += Rebuild;
        void OnDisable() => Undo.undoRedoPerformed -= Rebuild;

        void CreateGUI()
        {
            EditorUi.Style(rootVisualElement);
            assetField = new ObjectField { objectType = typeof(StateTree), value = tree };
            assetField.AddToClassList("tool__grow");
            assetField.RegisterValueChangedCallback(e => Load((StateTree)e.newValue));
            follow = EditorUi.Button("", "Click to follow another character. Selecting one in the scene does the same.", ChooseRunner);

            view = new MultiColumnTreeView { fixedItemHeight = 24f, selectionType = SelectionType.Single, reorderable = true, autoExpand = true, viewDataKey = "lazydude-state-tree" };
            view.AddToClassList("tool__list");
            Column("State", 190f, 120f, NameCell);
            Column("Enter When", 170f, 70f, (state, cell) => Words(cell, StateTreeText.Conditions(state.conditions)));
            Column("Do", 190f, 70f, (state, cell) => Words(cell, StateTreeText.Tasks(state)));
            Column("Then", 240f, 70f, (state, cell) => Words(cell, StateTreeText.Transitions(tree, state)));
            view.columns.stretchMode = Columns.StretchMode.GrowAndFill;
            view.selectionChanged += _ => { if (view.selectedIndex >= 0 && view.GetIdForIndex(view.selectedIndex) is var id && id != selected) { selected = id; ShowDetails(); } };
            view.itemIndexChanged += (_, _) => TakeOverOrder();
            view.RegisterCallback<KeyDownEvent>(OnKey);
            view.RegisterCallback<ValidateCommandEvent>(e => { if (CommandOf(e.commandName) != null) e.StopPropagation(); });
            view.RegisterCallback<ExecuteCommandEvent>(e => { if (CommandOf(e.commandName) is { } command) { command(); e.StopPropagation(); } });
            view.AddManipulator(new ContextualMenuManipulator(e => Menu(e.menu)));

            buttons = EditorUi.Row(
                EditorUi.Button("Add", "Adds a state after the selected one.", () => AddState(false)),
                EditorUi.Button("Add Below", "Adds a state inside the selected one.", () => AddState(true)),
                EditorUi.Button("Duplicate", "Copies the state with everything below it (Ctrl+D).", Duplicate),
                EditorUi.Button("Remove", "Removes the state with everything below it (Delete).", Remove));
            livePage = new DebugPageView();
            live = EditorUi.Box("state-live", EditorUi.Hint("Changes to the tree count from the next time that it starts."), new ScrollView { style = { flexGrow = 1f } });
            live.Q<ScrollView>().Add(livePage);
            problems = new VisualElement();
            details = new ScrollView();
            details.AddToClassList("tool__side");
            var left = EditorUi.Box("tool__pane", EditorUi.Box("tool__toolbar", assetField, follow), view, buttons, live);
            var right = EditorUi.Box("tool__pane", problems, details);
            details.style.flexGrow = 1f;
            content = EditorUi.Split(1, 330f, TwoPaneSplitViewOrientation.Horizontal, "state-tree", left, right);
            empty = EditorUi.Empty("", "New State Tree", NewAsset);
            rootVisualElement.Add(content);
            rootVisualElement.Add(empty);
            rootVisualElement.schedule.Execute(FollowGame).Every(100);
            Rebuild();
        }

        void Column(string title, float width, float min, Action<StateTreeState, VisualElement> bind) => view.columns.Add(new Column
        {
            name = title, title = title, width = width, minWidth = min, stretchable = title != "State",
            makeCell = () => title == "State" ? EditorUi.Box("state__name", new Label()) : EditorUi.Text("", "state__words"),
            bindCell = (cell, index) => { if (view.GetItemDataForIndex<StateTreeState>(index) is { } state) bind(state, cell); },
        });

        static void Words(VisualElement cell, string text) { ((Label)cell).text = text; cell.tooltip = text.Replace(";  ", "\n"); }

        void NameCell(StateTreeState state, VisualElement cell)
        {
            var label = cell.Q<Label>();
            label.text = state.name;
            bool sound = !HasProblem(state);
            label.tooltip = sound ? "" : "Something is wrong with this state; select it.";
            cell.EnableInClassList("state--off", !state.enabled);
            cell.EnableInClassList("state--problem", !sound);
            cell.EnableInClassList("state--active", lit.Contains(state.id));
        }

        bool HasProblem(StateTreeState state) => Problems().Any(p => p.StartsWith($"State '{state.name}': "));
        List<string> Problems() { var found = new List<string>(); if (tree) tree.Validate(found); return found; }

        void NewAsset()
        {
            string path = EditorUtility.SaveFilePanelInProject("New State Tree", "ST_New", "asset", "");
            if (path == "") return;
            var asset = CreateInstance<StateTree>();
            asset.Add("Idle").tasks.Add(new WaitTask());
            AssetDatabase.CreateAsset(asset, path);
            Load(asset);
        }

        /// <summary>Shows another tree.</summary>
        public void Load(StateTree asset)
        {
            tree = asset;
            selected = asset && asset.states.Count > 0 ? asset.ChildrenOf(0).First().id : 0;
            runner = null;
            Rebuild();
        }

        #region Showing
        void Rebuild()
        {
            if (view == null) return;
            assetField.SetValueWithoutNotify(tree);
            EditorUi.Show(content, tree);
            EditorUi.Show(empty, !tree);
            empty.Q<Label>().text = "A state tree says what a character does and when. Double-click one in the Project window, or make a new one.";
            serialized = tree ? new SerializedObject(tree) : null;
            view.SetRootItems(tree ? Items(0) : new List<TreeViewItemData<StateTreeState>>());
            view.Rebuild();
            view.ExpandAll();
            built = Shape();
            if (Selected != null) view.SetSelectionByIdWithoutNotify(new[] { selected });
            ShowDetails();
        }

        List<TreeViewItemData<StateTreeState>> Items(int parent)
            => tree.ChildrenOf(parent).Select(s => new TreeViewItemData<StateTreeState>(s.id, s, Items(s.id))).ToList();

        // Which states there are and where; a changed setting does not build the table anew.
        string Shape() => tree ? string.Join(",", tree.states.Select(s => $"{s.id}<{s.parent}")) : "";

        void ShowDetails()
        {
            details.Clear();
            buttons.Query<Button>().ForEach(b => b.SetEnabled(b.text == "Add" || Selected != null));
            if (Selected == null) { details.Add(EditorUi.Hint(tree && tree.states.Count == 0 ? "Press Add to make the first state." : "Select a state to see its settings.")); ShowProblems(); return; }
            serialized.Update();
            var shown = new StateDetails(tree, serialized, tree.states.IndexOf(Selected));
            shown.TrackSerializedObjectValue(serialized, _ => { if (built != Shape()) Rebuild(); else { view.RefreshItems(); ShowProblems(); } });
            details.Add(shown);
            ShowProblems();
        }

        void ShowProblems()
        {
            problems.Clear();
            foreach (string problem in Problems()) problems.Add(EditorUi.Box("summary summary--problem", new Label(problem)));
        }
        #endregion

        #region Editing
        void AddState(bool below)
        {
            if (!tree) return;
            var state = below ? StateTreeEdit.Add(tree, null, selected) : StateTreeEdit.Add(tree, Selected, Selected?.parent ?? 0);
            Select(state);
            // The name is the first thing to change.
            details.schedule.Execute(() => details.Q<TextField>()?.Focus()).ExecuteLater(50);
        }

        void Duplicate() { if (Selected != null) Select(StateTreeEdit.Duplicate(tree, Selected)); }

        void Remove()
        {
            if (Selected == null) return;
            var level = tree.ChildrenOf(Selected.parent).ToList();
            int index = level.IndexOf(Selected), parent = Selected.parent;
            var next = level.Count > 1 ? level[index == level.Count - 1 ? index - 1 : index + 1] : tree.Find(parent);
            StateTreeEdit.Remove(tree, Selected);
            Select(next);
        }

        void Select(StateTreeState state)
        {
            selected = state?.id ?? 0;
            Rebuild();
            if (state != null) view.ScrollToItemById(selected);
        }

        void TakeOverOrder()
        {
            var order = new List<(int, int)>();
            foreach (int id in view.GetRootIds() ?? Array.Empty<int>()) Collect(id, 0);
            StateTreeEdit.Arrange(tree, order);
            // Outside the event: the view is still busy with the drag.
            view.schedule.Execute(Rebuild);

            void Collect(int id, int parent)
            {
                order.Add((id, parent));
                foreach (int child in view.viewController.GetChildrenIds(id)) Collect(child, id);
            }
        }

        void OnKey(KeyDownEvent e)
        {
            if (e.keyCode == KeyCode.Delete) Remove();
            else if (e.keyCode == KeyCode.F2) details.Q<TextField>()?.Focus();
            else return;
            e.StopPropagation();
        }

        Action CommandOf(string command) => command == "Duplicate" ? Duplicate : null;

        void Menu(DropdownMenu menu)
        {
            var status = Selected == null ? DropdownMenuAction.Status.Disabled : DropdownMenuAction.Status.Normal;
            menu.AppendAction("Add", _ => AddState(false));
            menu.AppendAction("Add Below", _ => AddState(true), status);
            menu.AppendAction("Duplicate", _ => Duplicate(), status);
            menu.AppendSeparator();
            menu.AppendAction("Remove", _ => Remove(), status);
        }
        #endregion

        #region Following the game
        bool Runs(StateTreeRunner candidate) => candidate && candidate.Instance is { IsRunning: true } && (candidate.Tree == tree || candidate.Instance.Active.Any(s => s.Source == tree));
        List<StateTreeRunner> Runners() => FindObjectsByType<StateTreeRunner>().Where(Runs).OrderBy(r => r.name).ToList();

        void ChooseRunner() => EditorUi.DropDown(follow, Runners().Select(r => (r.name, r == runner, (Action)(() => { runner = r; Selection.activeGameObject = r.gameObject; }))).ToArray());

        void FollowGame()
        {
            if (!tree) return;
            if (Application.isPlaying)
            {
                var chosen = Selection.activeGameObject ? Selection.activeGameObject.GetComponentInParent<StateTreeRunner>() : null;
                if (chosen && Runs(chosen)) runner = chosen;
                else if (!Runs(runner)) runner = Runners().FirstOrDefault();
            }
            else runner = null;
            bool follows = runner;
            EditorUi.Show(live, follows);
            EditorUi.Show(follow, follows);
            page.Clear();
            var now = new HashSet<int>();
            if (follows)
            {
                follow.text = $"Follows {runner.name}";
                page.Add(runner);
                livePage.Show(page);
                now.UnionWith(runner.Instance.Active.Where(s => s.Source == tree).Select(s => s.SourceId));
            }
            if (now.SetEquals(lit)) return;
            lit.Clear();
            lit.UnionWith(now);
            view.RefreshItems();
        }
        #endregion
    }

    /// <summary>The Inspector of a state tree says what it is and leads to its window.</summary>
    [CustomEditor(typeof(StateTree))]
    class StateTreeInspector : Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement();
            EditorUi.Style(root);
            var tree = (StateTree)target;
            root.Add(new SummaryBox(serializedObject, () => $"{tree.states.Count} states: {string.Join(", ", tree.ChildrenOf(0).Select(s => s.name))}.", () => { var found = new List<string>(); tree.Validate(found); return found; }));
            var open = EditorUi.Button("Open State Tree", "", () => StateTreeWindow.Open(tree));
            open.AddToClassList("tool__main-button");
            open.style.marginTop = 6f;
            root.Add(open);
            return root;
        }
    }
}

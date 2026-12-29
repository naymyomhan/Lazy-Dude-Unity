using System;
using System.Collections.Generic;
using System.Linq;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.AI.EditorTools
{
    /// <summary>
    /// Edits a <see cref="Moveset"/>: its moves on the left, what is chosen at which distance on a ruler in the middle, and the
    /// settings of what is selected on the right. While the game runs it follows a character: where its target is, what it
    /// chooses and why. Every change counts from its next choice on.
    /// </summary>
    public class MovesetWindow : EditorWindow
    {
        [SerializeField] Moveset set;
        // What is selected, by name, so that it outlives Undo and a new start of the editor.
        [SerializeField] string move = "", situation = "";
        [SerializeField] int band = -1;

        ObjectField assetField, basedOn;
        MovesetRuler ruler;
        VisualElement content, empty, moves, heirs, without, withoutBox, problems, live, log;
        ScrollView details;
        Toggle ownSpace, ownRest;
        FloatField wider, keepsFrom, keepsTo, rest, restWithin;
        VisualElement keeps;
        FloatField space;
        Button follow;
        StateTreeRunner runner;
        GameObject lastSelection;
        string logged;
        int edits;
        readonly Dictionary<string, (VisualElement row, Label detail)> rows = new Dictionary<string, (VisualElement, Label)>();

        [MenuItem(EditorUi.Menu + "Moveset", false, 12)]
        static void OpenEmpty() => Open(Selection.activeObject as Moveset);

        /// <summary>Opens the window with a moveset.</summary>
        public static MovesetWindow Open(Moveset asset)
        {
            var window = GetWindow<MovesetWindow>("Moveset");
            window.minSize = new Vector2(760f, 340f);
            if (asset) window.Load(asset);
            return window;
        }

        /// <summary>Opens the window with a moveset, and selects a move or a situation in it.</summary>
        public static MovesetWindow Open(Moveset asset, string name)
        {
            var window = Open(asset);
            window.Select(name);
            return window;
        }

        [OnOpenAsset]
        static bool OnOpenAsset(EntityId id, int line)
        {
            if (EditorUtility.EntityIdToObject(id) is not Moveset asset) return false;
            Open(asset);
            return true;
        }

        void OnEnable() => Undo.undoRedoPerformed += OnUndo;
        void OnDisable() => Undo.undoRedoPerformed -= OnUndo;

        void OnUndo()
        {
            foreach (var one in MovesetEdit.Chain(set)) one.Changed();
            Rebuild();
        }

        void CreateGUI()
        {
            EditorUi.Style(rootVisualElement);
            assetField = new ObjectField { objectType = typeof(Moveset) };
            assetField.AddToClassList("tool__grow");
            assetField.RegisterValueChangedCallback(e => Load((Moveset)e.newValue));
            follow = EditorUi.Button("", "Click to follow another character. Selecting one in the scene does the same.", ChooseRunner);
            var heir = EditorUi.Button("New From This", "Makes a moveset that is based on this one: it does everything in the same way, until you change something in it.", () => NewAsset(set));

            basedOn = new ObjectField("Based On") { objectType = typeof(Moveset), tooltip = "It does everything as that one does, except what it says itself." };
            basedOn.RegisterValueChangedCallback(e => { MovesetEdit.Change(set, "Change Based On", () => set.basedOn = (Moveset)e.newValue); Rebuild(); });
            heirs = EditorUi.Box("chips");
            ownSpace = new Toggle { tooltip = "Its own one, instead of the inherited one." };
            ownSpace.RegisterValueChangedCallback(e => { MovesetEdit.Change(set, "Change Personal Space", () => (set.personalSpace, set.widerSpace, set.spaceKeeps, set.ownSpace) = (set.Space, set.WithSpace.widerSpace, set.WithSpace.spaceKeeps, e.newValue)); Rebuild(); });
            space = EditorUi.Number("Personal Space", 0f, v => { MovesetEdit.Change(set, "Change Personal Space", () => set.personalSpace = Mathf.Max(0f, v)); Rebuild(); });
            space.tooltip = "Metres, the thin line on the ruler. When the target comes closer than this, whatever walking it does is over and it chooses anew at once.";
            space.AddToClassList("tool__grow");
            wider = EditorUi.Number("up to", 0f, v => { MovesetEdit.Change(set, "Change Personal Space", () => set.widerSpace = Mathf.Max(0f, v)); Rebuild(); });
            wider.tooltip = "When larger, the personal space changes between the two numbers while it fights, so nobody can learn where it begins. 0: it is always the same.";
            FloatField Seconds(string label, Func<FloatRange, float, FloatRange> with)
            {
                var field = EditorUi.Number(label, 0f, v => { MovesetEdit.Change(set, "Change Personal Space", () => set.spaceKeeps = with(set.spaceKeeps, Mathf.Max(0f, v))); Rebuild(); });
                field.tooltip = "Seconds until the personal space changes.";
                return field;
            }
            keepsFrom = Seconds("Changes after (s)", (range, v) => new FloatRange(v, Mathf.Max(v, range.max)));
            keepsTo = Seconds("to", (range, v) => new FloatRange(Mathf.Min(v, range.min), v));
            keeps = EditorUi.Box("tool__toolbar", keepsFrom, keepsTo);
            ownRest = new Toggle { tooltip = "Its own one, instead of the inherited one." };
            ownRest.RegisterValueChangedCallback(e => { MovesetEdit.Change(set, "Change Longest Rest", () => (set.longestRest, set.restWithin, set.ownRest) = (set.WithRest.longestRest, set.WithRest.restWithin, e.newValue)); Rebuild(); });
            rest = EditorUi.Number("Longest Rest (s)", 0f, v => { MovesetEdit.Change(set, "Change Longest Rest", () => set.longestRest = Mathf.Max(0f, v)); Rebuild(); });
            rest.tooltip = "Seconds in total that it goes without an attack while its target is near. Then only the attacks of its situation count, and a walk is over as soon as one of them can be done. 0: there is no limit.";
            rest.AddToClassList("tool__grow");
            restWithin = EditorUi.Number("within (m)", 0f, v => { MovesetEdit.Change(set, "Change Longest Rest", () => set.restWithin = Mathf.Max(0f, v)); Rebuild(); });
            restWithin.tooltip = "Metres. The time counts while the target is this near.";
            moves = new ScrollView();
            moves.AddToClassList("tool__list");
            without = EditorUi.Box("chips");
            withoutBox = EditorUi.Box("", EditorUi.Hint("Does without:"), without);
            Button addMove = null;
            addMove = EditorUi.Button("+ Move", "Adds something that it can do.", () => AddMove(addMove));
            var left = EditorUi.Box("tool__pane moveset__moves", basedOn, heirs, EditorUi.Box("tool__toolbar", ownSpace, space, wider), keeps, EditorUi.Box("tool__toolbar", ownRest, rest, restWithin), EditorUi.Heading("Moves"), moves, withoutBox, EditorUi.Row(addMove));

            ruler = new MovesetRuler((s, b) => Select("", s.name, b), SituationMenu, Turn, Rebuild);
            log = new VisualElement();
            live = EditorUi.Box("moveset__live", EditorUi.Text("Its last choices", "section__title"), log);
            problems = new VisualElement();
            var middle = EditorUi.Box("tool__pane", problems, ruler, EditorUi.Row(EditorUi.Button("+ Situation", "Adds a line to the table. It is asked before the others.", () => Select("", MovesetEdit.AddSituation(set).name, 0))), live);
            details = new ScrollView();
            details.AddToClassList("tool__side");
            details.style.flexGrow = 1f;

            var table = EditorUi.Split(1, 320f, TwoPaneSplitViewOrientation.Horizontal, "moveset-details", middle, EditorUi.Box("tool__pane", details));
            content = EditorUi.Box("tool__grow", EditorUi.Box("tool__toolbar moveset__head", assetField, heir, follow), EditorUi.Split(0, 210f, TwoPaneSplitViewOrientation.Horizontal, "moveset-moves", left, table));
            empty = EditorUi.Empty("A moveset says how a character fights: what it can do, and how often it does it at which distance. Double-click one in the Project window, or make a new one.", "New Moveset", () => NewAsset(null));
            rootVisualElement.Add(content);
            rootVisualElement.Add(empty);
            rootVisualElement.RegisterCallback<KeyDownEvent>(OnKey);
            rootVisualElement.schedule.Execute(FollowGame).Every(50);
            Rebuild();
        }

        void NewAsset(Moveset from)
        {
            string path = EditorUtility.SaveFilePanelInProject("New Moveset", from ? from.name + "_New" : "MS_New", "asset", "");
            if (path == "") return;
            var asset = CreateInstance<Moveset>();
            asset.basedOn = from;
            if (!from) MovesetEdit.Begin(asset);
            AssetDatabase.CreateAsset(asset, path);
            Load(asset);
        }

        /// <summary>Shows another moveset.</summary>
        public void Load(Moveset asset)
        {
            if (asset != set) (move, situation, band) = ("", "", -1);
            set = asset;
            Rebuild();
        }

        /// <summary>Selects a move or a situation by name.</summary>
        public void Select(string name)
        {
            if (!set) return;
            bool isMove = set.FindMove(name) != null;
            Select(isMove ? name : "", isMove ? "" : name, -1);
        }

        void Select(string move, string situation, int band) { (this.move, this.situation, this.band) = (move, situation, band); Rebuild(); }

        // What the details have done, or where they lead.
        void Go(object to)
        {
            if (to is Move m) Select(m.name, "", -1);
            else if (to is Situation s) Select("", s.name, -1);
            else if (to is ValueTuple<Situation, int> place) Select("", place.Item1.name, place.Item2);
            else Rebuild();
        }

        #region Showing
        void Rebuild()
        {
            if (ruler == null) return;
            assetField.SetValueWithoutNotify(set);
            EditorUi.Show(content, set);
            EditorUi.Show(empty, !set);
            if (!set) return;
            basedOn.SetValueWithoutNotify(set.basedOn);
            EditorUi.Show(ownSpace, set.basedOn);
            ownSpace.SetValueWithoutNotify(set.ownSpace);
            space.SetValueWithoutNotify(set.Space);
            var from = set.WithSpace;
            wider.SetValueWithoutNotify(from.widerSpace);
            keepsFrom.SetValueWithoutNotify(from.spaceKeeps.min);
            keepsTo.SetValueWithoutNotify(from.spaceKeeps.max);
            EditorUi.Show(keeps, from.widerSpace > from.personalSpace);
            foreach (var field in new VisualElement[] { space, wider, keeps }) field.SetEnabled(set.ownSpace || !set.basedOn);
            EditorUi.Show(ownRest, set.basedOn);
            ownRest.SetValueWithoutNotify(set.ownRest);
            rest.SetValueWithoutNotify(set.WithRest.longestRest);
            restWithin.SetValueWithoutNotify(set.WithRest.restWithin);
            EditorUi.Show(restWithin, set.WithRest.longestRest > 0f);
            foreach (var field in new VisualElement[] { rest, restWithin }) field.SetEnabled(set.ownRest || !set.basedOn);
            heirs.Clear();
            foreach (var one in MovesetEdit.Descendants(set).Where(d => d.basedOn == set)) heirs.Add(EditorUi.Button(one.name, "It is based on this one. Click to open it.", () => Load(one)).Also(b => b.AddToClassList("chip__add")));
            if (heirs.childCount > 0) heirs.Insert(0, EditorUi.Hint("Based on this:"));
            without.Clear();
            foreach (string name in set.without) without.Add(EditorUi.Button(name + "  ↩", "Click to have it again.", () => { MovesetEdit.GoWithout(set, name, false); Rebuild(); }).Also(b => b.AddToClassList("chip__add")));
            foreach (string name in set.off.Where(o => set.FindSituation(o) == null))
                without.Add(EditorUi.Button(name + "  ↩", "It is switched off here, but there is no situation with that name any more. Click to forget it.", () => { MovesetEdit.Change(set, "Take Back", () => set.off.Remove(name)); Rebuild(); }).Also(b => b.AddToClassList("chip__add")));
            EditorUi.Show(withoutBox, without.childCount > 0);

            moves.Clear();
            rows.Clear();
            foreach (var one in set.AllMoves) moves.Add(Row(one));
            if (set.AllMoves.Count == 0) moves.Add(EditorUi.Hint("Press + Move to add the first thing that it can do."));
            var chosen = set.FindMove(move);
            var row = set.FindSituation(situation);
            ruler.Show(set, row, band, chosen);
            problems.Clear();
            var found = new List<string>();
            set.Validate(found);
            foreach (string problem in found) problems.Add(EditorUi.Box("summary summary--problem", new Label(problem)));
            details.Clear();
            details.Add(chosen != null ? MovesetDetails.Of(set, chosen, Go) : row != null ? MovesetDetails.Of(set, row, band, Go) : EditorUi.Hint("Select a move on the left, or a situation on the ruler, to see its settings."));
            // Fields that are bound change the asset by themselves; the rest of the window has to follow.
            if (chosen != null || row != null)
            {
                var owner = chosen != null ? MovesetEdit.OwnerOf(set, chosen) : MovesetEdit.OwnerOf(set, row);
                details[0].TrackSerializedObjectValue(new SerializedObject(owner), _ => Refresh());
            }
            logged = null;
        }

        // Without building the details anew, in which somebody is typing.
        int Edits => MovesetEdit.Chain(set).Sum(EditorUtility.GetDirtyCount);

        void Refresh()
        {
            edits = Edits;
            foreach (var one in set.AllMoves) if (rows.TryGetValue(one.name, out var known)) Colour(known.row, one);
            ruler.Show(set, set.FindSituation(situation), band, set.FindMove(move));
            problems.Clear();
            var found = new List<string>();
            set.Validate(found);
            foreach (string problem in found) problems.Add(EditorUi.Box("summary summary--problem", new Label(problem)));
        }

        static void Colour(VisualElement row, Move move)
        {
            var dot = row.Q("dot");
            foreach (MoveKind kind in Enum.GetValues(typeof(MoveKind))) dot.EnableInClassList(MovesetText.ColourOf(kind), kind == move.Kind);
            row.tooltip = $"{move.Kind}: {(move.does == null ? "nothing yet" : move.does.Describe())}";
        }

        VisualElement Row(Move one)
        {
            var detail = EditorUi.Text("", "moveset__share");
            var row = EditorUi.Box("moveset__move", EditorUi.Box("moveset__dot").Also(d => d.name = "dot"), new Label(one.name), detail);
            Colour(row, one);
            bool own = set.moves.Contains(one);
            row.EnableInClassList("moveset__move--inherited", !own);
            row.EnableInClassList("moveset__move--selected", one.name == move);
            row.RegisterCallback<PointerDownEvent>(e => { if (e.button == 0) Select(one.name, "", -1); });
            row.AddManipulator(new ContextualMenuManipulator(e => MoveMenu(one, e.menu)));
            rows[one.name] = (row, detail);
            return row;
        }
        #endregion

        #region Editing
        void AddMove(VisualElement at)
        {
            // What is made to be a move comes first; every other task is one more click away.
            var menu = new GenericMenu();
            foreach (var type in SubclassPicker.TypesFor(typeof(StateTask)).OrderBy(t => typeof(IMoveTask).IsAssignableFrom(t) ? 0 : 1))
            {
                string name = SubclassPicker.NameOf(type, typeof(StateTask));
                menu.AddItem(new GUIContent((typeof(IMoveTask).IsAssignableFrom(type) ? "" : "Other Tasks/") + name), false, () => Select(MovesetEdit.AddMove(set, name, (StateTask)Activator.CreateInstance(type)).name, "", -1));
            }
            menu.DropDown(at.worldBound);
        }

        void MoveMenu(Move one, DropdownMenu menu)
        {
            bool own = set.moves.Contains(one);
            if (own) menu.AppendAction("Duplicate", _ => Select(MovesetEdit.Duplicate(set, one).name, "", -1));
            else menu.AppendAction("Change It Here", _ => Go(MovesetEdit.Override(set, one)));
            menu.AppendSeparator();
            menu.AppendAction(!own ? "Go Without" : MovesetEdit.Replaces(set, one) ? "Back to the Inherited One" : "Remove", _ => Remove(one));
        }

        void SituationMenu(Situation one, DropdownMenu menu, int at, float metres)
        {
            bool own = set.situations.Contains(one);
            if (own)
            {
                if (at >= 0) menu.AppendAction($"Split Here, at {metres:0.0} m", _ => { MovesetEdit.Split(set, one, at, metres); Select("", one.name, at); });
                if (at >= 0 && one.bands.Count > 1) menu.AppendAction($"Remove {MovesetText.Distance(one, at)}", _ => { MovesetEdit.RemoveBand(set, one, at); Select("", one.name, -1); });
                menu.AppendSeparator();
                menu.AppendAction("Ask Earlier", _ => Shift(-1), MovesetEdit.CanShift(set, one, -1) ? DropdownMenuAction.Status.Normal : DropdownMenuAction.Status.Disabled);
                menu.AppendAction("Ask Later", _ => Shift(1), MovesetEdit.CanShift(set, one, 1) ? DropdownMenuAction.Status.Normal : DropdownMenuAction.Status.Disabled);
                menu.AppendAction("Duplicate", _ => Select("", MovesetEdit.Duplicate(set, one).name, -1));
            }
            else menu.AppendAction("Change It Here", _ => Go(MovesetEdit.Override(set, one)));
            bool off = set.IsOff(one.name);
            menu.AppendAction(off ? "Switch On" : "Switch Off", _ => Turn(one, off));
            menu.AppendSeparator();
            menu.AppendAction(!own ? "Go Without" : MovesetEdit.Replaces(set, one) ? "Back to the Inherited One" : "Remove", _ => Remove(one));

            void Shift(int by) { MovesetEdit.Shift(set, one, by); Select("", one.name, -1); }
        }

        void Turn(Situation one, bool on)
        {
            MovesetEdit.Switch(set, one.name, on);
            Rebuild();
        }

        void Remove(Move one)
        {
            if (set.moves.Contains(one)) MovesetEdit.Remove(set, one); else MovesetEdit.GoWithout(set, one.name, true);
            Rebuild();
        }

        void Remove(Situation one)
        {
            if (set.situations.Contains(one)) MovesetEdit.Remove(set, one); else MovesetEdit.GoWithout(set, one.name, true);
            Rebuild();
        }

        void OnKey(KeyDownEvent e)
        {
            bool types = e.target is TextElement text && (text.GetFirstAncestorOfType<TextField>() != null || text.GetFirstAncestorOfType<FloatField>() != null);
            if (!set || types || e.keyCode != KeyCode.Delete) return;
            if (set.FindMove(move) is { } one) Remove(one);
            else if (set.FindSituation(situation) is { } row) Remove(row);
            else return;
            e.StopPropagation();
        }
        #endregion

        #region Following the game
        static bool Fights(StateTreeRunner candidate) => candidate && candidate.Instance?.Moves != null;
        bool Shows(StateTreeRunner candidate) => Fights(candidate) && (candidate.Instance.Moves.Asset == set || candidate.Instance.Moves.Asset.DescendsFrom(set));
        static List<StateTreeRunner> Runners() => FindObjectsByType<StateTreeRunner>().Where(Fights).OrderBy(r => r.name).ToList();

        void ChooseRunner() => EditorUi.DropDown(follow, Runners().Select(r => ($"{r.name}  ({r.Instance.Moves.Asset.name})", r == runner, (Action)(() => Selection.activeGameObject = r.gameObject))).DefaultIfEmpty(("Nobody fights now", false, null)).ToArray());

        void FollowGame()
        {
            if (ruler == null) return;
            // Changed somewhere else, such as in the Data Catalog. In this window whoever makes a change also shows it.
            if (set && focusedWindow != this && Edits != edits) Rebuild();
            if (!Application.isPlaying) runner = null;
            else if (Selection.activeGameObject != lastSelection)
            {
                // Whoever is selected in the scene is followed, and its own moveset is shown. One that does not fight yet is waited for.
                var chosen = Selection.activeGameObject ? Selection.activeGameObject.GetComponentInParent<StateTreeRunner>() : null;
                if (Fights(chosen)) { runner = chosen; Load(chosen.Instance.Moves.Asset); }
                if (!chosen || Fights(chosen)) lastSelection = Selection.activeGameObject;
            }
            if (!set) return;
            if (Application.isPlaying && !Shows(runner)) runner = Runners().FirstOrDefault(Shows);
            EditorUi.Show(follow, Application.isPlaying);
            EditorUi.Show(live, runner);
            follow.text = runner ? $"Follows {runner.name}" : "Follow…";
            var fight = runner ? runner.Instance.Moves : null;
            float? gap = runner && runner.Instance.Agent is IFighter { Target: { } } fighter ? fighter.TargetGap : null;
            ruler.ShowTarget(gap, fight?.Decision?.Situation, fight?.Decision?.Band ?? -1);
            foreach (var (name, (row, detail)) in rows)
            {
                float left = fight?.CooldownLeft(name) ?? 0f;
                detail.text = left > 0f ? $"{left:0.0} s" : "";
                row.EnableInClassList("moveset__move--now", fight?.Current == name);
            }
            if (fight != null) ShowLog(fight);
        }

        void ShowLog(MovesetInstance fight)
        {
            var last = fight.Decisions.Reverse().Take(5).ToList();
            string now = string.Join("|", last.Select(d => $"{d.Time}{d.End}"));
            if (now == logged) return;
            logged = now;
            log.Clear();
            foreach (var choice in last)
            {
                var line = EditorUi.Box("moveset__line", EditorUi.Box("moveset__dot " + MovesetText.ColourOf(choice.Kind)), EditorUi.Text(choice.Move, "moveset__chosen"),
                    EditorUi.Text($"{choice.Situation}, at {choice.Gap:0.0} m, {choice.Share:0} %.  {choice.Outcome}", "moveset__why"));
                line.tooltip = string.Join("\n", choice.Options.Select(o => $"{o.move}: {(o.whyNot == null ? $"{o.weight:0.#}" : o.whyNot)}"));
                log.Add(line);
            }
        }
        #endregion
    }

    /// <summary>The Inspector of a moveset says what it is and leads to its window.</summary>
    [CustomEditor(typeof(Moveset))]
    class MovesetInspector : Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement();
            EditorUi.Style(root);
            var set = (Moveset)target;
            root.Add(new SummaryBox(serializedObject, () => $"{(set.basedOn ? $"Based on {set.basedOn.name}. " : "")}{set.AllMoves.Count} moves: {string.Join(", ", set.AllMoves.Select(m => m.name))}.", () => { var found = new List<string>(); set.Validate(found); return found; }));
            var open = EditorUi.Button("Open Moveset", "", () => MovesetWindow.Open(set));
            open.AddToClassList("tool__main-button");
            open.style.marginTop = 6f;
            root.Add(open);
            return root;
        }
    }
}

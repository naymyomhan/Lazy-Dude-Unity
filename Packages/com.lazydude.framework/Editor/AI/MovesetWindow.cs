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
    /// Edits a <see cref="Moveset"/>: its moves on the left; in the middle what it does where its target stands, on a map and
    /// below it as a table on a ruler of distance; on the right a move as the character plays it, and the settings of what is
    /// selected. While the game runs it follows a character: where its target is, what it chooses and why. Every change counts
    /// from its next choice on.
    /// </summary>
    public class MovesetWindow : EditorWindow
    {
        [SerializeField] Moveset set;
        // What is selected, by name, so that it outlives Undo and a new start of the editor.
        [SerializeField] string move = "", situation = "";
        [SerializeField] int band = -1;
        // The moveset whose phases are shown: this one, or the one of which it is a later phase. And whether that phase is selected.
        [SerializeField] Moveset phasesOf;
        [SerializeField] bool phase;
        [SerializeField] int phaseAt;
        // The situation that the map is asked about; empty for none.
        [SerializeField] string asked = "";
        // The character that shows the moves, among those that fight by the moveset.
        [SerializeField] string shows = "";

        ObjectField assetField, basedOn;
        MovesetRuler ruler;
        MovesetMap map;
        MoveFilmView film;
        Button whose;
        List<GameObject> fighters;
        VisualElement content, empty, moves, phases, heirs, without, withoutBox, problems, live, log;
        ScrollView details;
        Toggle ownSpace, ownRest;
        FloatField space, wider, keepsFrom, keepsTo, rest, restWithin;
        VisualElement keeps, within;
        ToolbarSearchField search;
        MoveParts parts;
        Button follow;
        StateTreeRunner runner;
        Moveset inUse;   // by the runner, when last seen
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
            window.minSize = new Vector2(1000f, 520f);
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
        void OnDisable() { Undo.undoRedoPerformed -= OnUndo; film?.Dispose(); }

        // What the moves lead to may have been changed in another window.
        void OnFocus()
        {
            if (ruler == null || !set) return;
            if (phasesOf == set && set.Phases.Count == 0) phasesOf = null;   // perhaps it is one by now
            parts = null;
            Rebuild();
        }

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

            whose = EditorUi.Button("", "The character that shows the moves. All that fight by this moveset can be chosen.", ChooseFighter);

            basedOn = new ObjectField("Based On") { objectType = typeof(Moveset), tooltip = "It does everything as that one does, except what it says itself." };
            basedOn.RegisterValueChangedCallback(e => { MovesetEdit.Change(set, "Change Based On", () => set.basedOn = (Moveset)e.newValue); Rebuild(); });
            heirs = EditorUi.Box("chips");
            ownSpace = new Toggle { tooltip = "Its own one, instead of the inherited one." };
            ownSpace.RegisterValueChangedCallback(e => { MovesetEdit.Change(set, "Change Personal Space", () => (set.personalSpace, set.widerSpace, set.spaceKeeps, set.ownSpace) = (set.Space, set.WithSpace.widerSpace, set.WithSpace.spaceKeeps, e.newValue)); Rebuild(); });
            space = EditorUi.Number("", 0f, v => { MovesetEdit.Change(set, "Change Personal Space", () => set.personalSpace = Mathf.Max(0f, v)); Rebuild(); });
            space.tooltip = "Metres, the thin line on the ruler. When the target comes closer than this, whatever walking it does is over and it chooses anew at once.";
            wider = EditorUi.Number("", 0f, v => { MovesetEdit.Change(set, "Change Personal Space", () => set.widerSpace = Mathf.Max(0f, v)); Rebuild(); });
            wider.tooltip = "When larger, the personal space changes between the two numbers while it fights, so nobody can learn where it begins. 0: it is always the same.";
            FloatField Seconds(Func<FloatRange, float, FloatRange> with)
            {
                var field = EditorUi.Number("", 0f, v => { MovesetEdit.Change(set, "Change Personal Space", () => set.spaceKeeps = with(set.spaceKeeps, Mathf.Max(0f, v))); Rebuild(); });
                field.tooltip = "Seconds until the personal space changes.";
                return field;
            }
            keepsFrom = Seconds((range, v) => new FloatRange(v, Mathf.Max(v, range.max)));
            keepsTo = Seconds((range, v) => new FloatRange(Mathf.Min(v, range.min), v));
            keeps = Setting(null, "Changes After (s)", keepsFrom, keepsTo);
            ownRest = new Toggle { tooltip = "Its own one, instead of the inherited one." };
            ownRest.RegisterValueChangedCallback(e => { MovesetEdit.Change(set, "Change Longest Rest", () => (set.longestRest, set.restWithin, set.ownRest) = (set.WithRest.longestRest, set.WithRest.restWithin, e.newValue)); Rebuild(); });
            rest = EditorUi.Number("", 0f, v => { MovesetEdit.Change(set, "Change Longest Rest", () => set.longestRest = Mathf.Max(0f, v)); Rebuild(); });
            rest.tooltip = "Seconds in total that it goes without an attack while its target is near. Then only the attacks of its situation count, and a walk is over as soon as one of them can be done. 0: there is no limit.";
            restWithin = EditorUi.Number("", 0f, v => { MovesetEdit.Change(set, "Change Longest Rest", () => set.restWithin = Mathf.Max(0f, v)); Rebuild(); });
            restWithin.tooltip = "Metres. The time counts while the target is this near.";
            within = Setting(null, "Within (m)", restWithin);
            phases = EditorUi.Box("chips moveset__phases");
            search = new ToolbarSearchField { tooltip = "Finds a move by its name, or by the number or the name of what it is made of" };
            search.style.width = StyleKeyword.Auto;
            search.RegisterValueChangedCallback(_ => ShowMoves());
            moves = new ScrollView();
            moves.AddToClassList("tool__list");
            without = EditorUi.Box("chips");
            withoutBox = EditorUi.Box("", EditorUi.Hint("Does without:"), without);
            Button addMove = null;
            addMove = EditorUi.Button("+ Move", "Adds something that it can do.", () => AddMove(addMove));
            var left = EditorUi.Box("tool__pane moveset__moves", basedOn, heirs, Setting(ownSpace, "Personal Space (m)", space, wider), keeps, Setting(ownRest, "Longest Rest (s)", rest), within, phases, EditorUi.Heading("Moves"), search, moves, withoutBox, EditorUi.Row(addMove));

            map = new MovesetMap(name => Select(name, "", -1), (s, b) => Select("", s.name, b), Ask, Rebuild);
            film = new MoveFilmView();
            ruler = new MovesetRuler((s, b) => Select("", s.name, b), SituationMenu, Turn, Rebuild);
            log = new VisualElement();
            live = EditorUi.Box("moveset__live", EditorUi.Text("Its last choices", "section__title"), log);
            problems = new VisualElement();
            var below = EditorUi.Box("tool__pane", ruler, EditorUi.Row(EditorUi.Button("+ Situation", "Adds a line to the table. It is asked before the others.", () => Select("", MovesetEdit.AddSituation(set).name, 0))), live);
            var middle = EditorUi.Box("moveset__middle tool__grow", problems, Fill(EditorUi.Split(0, 290f, TwoPaneSplitViewOrientation.Vertical, "moveset-map", EditorUi.Box("tool__pane", map), below)));
            details = new ScrollView();
            details.AddToClassList("tool__side");
            details.style.flexGrow = 1f;

            var table = EditorUi.Split(1, 350f, TwoPaneSplitViewOrientation.Horizontal, "moveset-side", middle, EditorUi.Box("moveset__side tool__grow", Fill(EditorUi.Split(0, 330f, TwoPaneSplitViewOrientation.Vertical, "moveset-film", film, EditorUi.Box("tool__pane", details)))));
            content = EditorUi.Box("tool__grow", EditorUi.Box("tool__toolbar moveset__head", assetField, heir, whose, follow), EditorUi.Split(0, 260f, TwoPaneSplitViewOrientation.Horizontal, "moveset-list", left, table));
            empty = EditorUi.Empty("A moveset says how a character fights: what it can do, and how often it does it at which distance. Double-click one in the Project window, or make a new one.", "New Moveset", () => NewAsset(null));
            rootVisualElement.Add(content);
            rootVisualElement.Add(empty);
            rootVisualElement.RegisterCallback<KeyDownEvent>(OnKey);
            rootVisualElement.schedule.Execute(FollowGame).Every(50);
            Rebuild();

            // Name on the left, one or two numbers on the right.
            static VisualElement Setting(Toggle own, string name, FloatField from, FloatField to = null)
            {
                var line = EditorUi.Box("moveset__setting", own, EditorUi.Text(name, "moveset__setting-name").Also(n => n.tooltip = from.tooltip), from, to == null ? null : EditorUi.Text("to", "range__word"), to);
                from.AddToClassList("moveset__number");
                to?.AddToClassList("moveset__number");
                return line;
            }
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
            if (asset != set) (move, situation, band, asked, parts, fighters, phase) = ("", "", -1, "", null, null, false);
            set = asset;
            Rebuild();
        }

        // A phase has its settings in the moveset that it follows, and its moves in one of its own: both are shown.
        // So is the first one, by index -1: how a fight begins.
        void ShowPhase(Moveset of, int index)
        {
            var later = index < 0 ? of : of.Phases[index].moveset;
            Load(later && later != of ? later : of);
            (phasesOf, phase, phaseAt, move, situation, band) = (of, true, index, "", "", -1);
            Rebuild();
        }

        /// <summary>Selects a move, a situation or a later phase by name.</summary>
        public void Select(string name)
        {
            if (!set) return;
            if (set.FindMove(name) == null && set.FindSituation(name) == null)
            {
                var first = phasesOf ? phasesOf : set;   // perhaps a later phase is shown now
                if (name == "Phase 1") { ShowPhase(first, -1); return; }
                for (int i = 0; i < first.Phases.Count; i++) if (name != "" && (first.Phases[i].name == name || first.Phases[i].beginsWith == name)) { ShowPhase(first, i); return; }
            }
            bool isMove = set.FindMove(name) != null;
            Select(isMove ? name : "", isMove ? "" : name, -1);
        }

        void Select(string move, string situation, int band)
        {
            (this.move, this.situation, this.band, phase) = (move, situation, band, false);
            // Whoever looks at a situation wants to see it on the map too.
            if (set && set.FindSituation(situation) is { } one) asked = MovesetOdds.IsUsual(one) ? "" : situation;
            else if (set && set.FindMove(move) is { } shown) asked = MovesetOdds.AskFor(set, Asked, shown)?.name ?? "";
            Rebuild();
        }

        // What the map is asked about; nothing else is selected.
        void Ask(Situation about) { asked = about?.name ?? ""; ShowPictures(); }

        // What the details have done, or where they lead.
        void Go(object to)
        {
            if (to is Move m) Select(m.name, "", -1);
            else if (to is Situation s) Select("", s.name, -1);
            else if (to is FightPhase p && phasesOf && Array.IndexOf(phasesOf.Phases.ToArray(), p) is >= 0 and var at) ShowPhase(phasesOf, at);
            else if (to is Moveset other) { phase = false; Load(other); }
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
            if (parts == null || Edits != edits) (parts, edits) = (new MoveParts(set), Edits);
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
            EditorUi.Show(within, set.WithRest.longestRest > 0f);
            foreach (var field in new VisualElement[] { rest, within }) field.SetEnabled(set.ownRest || !set.basedOn);
            heirs.Clear();
            foreach (var one in MovesetEdit.Descendants(set).Where(d => d.basedOn == set)) heirs.Add(EditorUi.Button(one.name, "It is based on this one. Click to open it.", () => Load(one)).Also(b => b.AddToClassList("chip__add")));
            if (heirs.childCount > 0) heirs.Insert(0, EditorUi.Hint("Based on this:"));
            without.Clear();
            foreach (string name in set.without) without.Add(EditorUi.Button(name + "  ↩", "Click to have it again.", () => { MovesetEdit.GoWithout(set, name, false); Rebuild(); }).Also(b => b.AddToClassList("chip__add")));
            foreach (string name in set.off.Where(o => set.FindSituation(o) == null))
                without.Add(EditorUi.Button(name + "  ↩", "It is switched off here, but there is no situation with that name any more. Click to forget it.", () => { MovesetEdit.Change(set, "Take Back", () => set.off.Remove(name)); Rebuild(); }).Also(b => b.AddToClassList("chip__add")));
            EditorUi.Show(withoutBox, without.childCount > 0);

            ShowPhases();
            ShowMoves();
            var chosen = set.FindMove(move);
            var row = set.FindSituation(situation);
            ruler.PartsOf = parts.Of;
            ruler.Show(set, row, band, chosen);
            ShowPictures();
            problems.Clear();
            var found = new List<string>();
            set.Validate(found);
            foreach (string problem in found) problems.Add(EditorUi.Box("summary summary--problem", new Label(problem)));
            details.Clear();
            details.Add(phase ? phaseAt < 0 ? MovesetDetails.OfBeginning(phasesOf, Go) : MovesetDetails.OfPhase(phasesOf, phaseAt, Go) : chosen != null ? MovesetDetails.Of(set, chosen, Go, parts.Of(chosen)) : row != null ? MovesetDetails.Of(set, row, band, Go) : EditorUi.Hint("Select a move on the left, or a situation on the ruler, to see its settings."));
            // Fields that are bound change the asset by themselves; the rest of the window has to follow.
            if (phase || chosen != null || row != null)
            {
                var owner = phase ? phasesOf.WithPhases : chosen != null ? MovesetEdit.OwnerOf(set, chosen) : MovesetEdit.OwnerOf(set, row);
                details[0].TrackSerializedObjectValue(new SerializedObject(owner), _ => Refresh());
            }
            logged = null;
        }

        static VisualElement Fill(VisualElement of) { of.AddToClassList("tool__grow"); return of; }

        Situation Asked => set.AllSituations.FirstOrDefault(s => s.name == asked && !MovesetOdds.IsUsual(s));

        void ShowPictures()
        {
            map.Show(set, Asked, set.FindMove(move), ruler.Metres);
            ShowFilm();
        }

        // The selected move, or the one that it does most often where the target stands.
        void ShowFilm()
        {
            fighters ??= Fighters();
            var who = fighters.FirstOrDefault(f => f && f.name == shows) ?? fighters.FirstOrDefault(f => f);
            EditorUi.Show(whose, who);
            whose.text = who ? $"Shown by {who.name}" : "";
            whose.SetEnabled(fighters.Count > 1);
            var chosen = set.FindMove(move) ?? map.Likely;
            film.Show(set, chosen, who, chosen == null ? 0 : Stamp(chosen));
        }

        List<GameObject> Fighters() => MovesetGate.Users(set, DataCatalog.All()).Select(CatalogGraph.Main).OfType<GameObject>().Distinct()
            .ToList();

        // Changes when the move, its attacks or their montages do.
        int Stamp(Move of)
        {
            int stamp = Edits;
            if (of.does is AttackMove strikes)
                foreach (var attack in strikes.followUps.Select(f => f.attack).Prepend(strikes.attack).Where(a => a))
                    stamp = unchecked(stamp * 31 + EditorUtility.GetDirtyCount(attack) + (attack.montage ? EditorUtility.GetDirtyCount(attack.montage) * 7 : 0));
            return stamp;
        }

        void ChooseFighter() => EditorUi.DropDown(whose, fighters.Where(f => f).Select(f => (f.name, f.name == shows, (Action)(() => { shows = f.name; ShowFilm(); }))).ToArray());

        // Without building the details anew, in which somebody is typing.
        int Edits => MovesetEdit.Chain(set).Sum(EditorUtility.GetDirtyCount);

        void Refresh()
        {
            (parts, edits) = (new MoveParts(set), Edits);
            ruler.PartsOf = parts.Of;
            foreach (var one in set.AllMoves) if (rows.TryGetValue(one.name, out var known)) Colour(known.row, one);
            ruler.Show(set, set.FindSituation(situation), band, set.FindMove(move));
            ShowPictures();
            problems.Clear();
            var found = new List<string>();
            set.Validate(found);
            foreach (string problem in found) problems.Add(EditorUi.Box("summary summary--problem", new Label(problem)));
        }

        // The phases of the fight to which this moveset belongs, beside each other.
        void ShowPhases()
        {
            if (!phasesOf || phasesOf != set && phasesOf.Phases.All(p => p.moveset != set)) phasesOf = MovesetEdit.PhasesOf(set);
            var all = phasesOf.Phases;
            if (phaseAt >= all.Count) phase = false;
            phases.Clear();
            phases.Add(Chip("Phase 1", $"How a fight begins, and how it fights first: {phasesOf.name}.", set == phasesOf && !(phase && phaseAt >= 0), () => ShowPhase(phasesOf, -1)));
            for (int i = 0; i < all.Count; i++)
            {
                int at = i;
                phases.Add(Chip(MovesetText.Phase(all[i], i), $"{all[i].Describe()}.\n{(all[i].moveset ? all[i].moveset.name : "It has no moveset yet.")}", phase ? phaseAt == i : set != phasesOf && all[i].moveset == set, () => ShowPhase(phasesOf, at)));
            }
            phases.Add(Chip("+ Phase", "Adds a stage of the fight after the last one, with a moveset that is based on the one before.", false, AddPhase));

            static Button Chip(string text, string tooltip, bool on, Action click)
            {
                var chip = EditorUi.Button(text, tooltip, click);
                chip.AddToClassList("chip__add");
                chip.EnableInClassList("chip__add--on", on);
                return chip;
            }
        }

        void AddPhase()
        {
            var all = phasesOf.Phases;
            var before = all.Count > 0 && all[all.Count - 1].moveset is var last && last ? last : phasesOf;
            string path = EditorUtility.SaveFilePanelInProject("New Phase", $"{phasesOf.name}_Phase_{all.Count + 2}", "asset", "");
            if (path == "") return;
            var asset = CreateInstance<Moveset>();
            asset.basedOn = before;
            AssetDatabase.CreateAsset(asset, path);
            MovesetEdit.AddPhase(phasesOf, asset);
            ShowPhase(phasesOf, phasesOf.Phases.Count - 1);
        }

        // Below what they are for, as in the menu that adds one.
        void ShowMoves()
        {
            moves.Clear();
            rows.Clear();
            if (!set) return;
            string text = (search.value ?? "").Trim();
            foreach (var group in MoveChoices.Sorted(set.AllMoves.Where(m => Has(m, text))))
            {
                moves.Add(EditorUi.Text(group.Key, "moveset__group"));
                foreach (var one in group) moves.Add(Row(one));
            }
            if (set.AllMoves.Count == 0) moves.Add(EditorUi.Hint("Press + Move to add the first thing that it can do."));
            else if (rows.Count == 0) moves.Add(EditorUi.Hint($"No move is called or made of \"{text}\"."));
        }

        /// <summary>For tests: the moves that are listed for a text, in their order.</summary>
        internal IReadOnlyList<string> Find(string text) { search.SetValueWithoutNotify(text); ShowMoves(); return rows.Keys.ToList(); }

        bool Has(Move one, string text)
        {
            bool In(string where) => where != null && where.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0;
            return text == "" || In(one.name) || In(one.does?.GetType().Name) || parts.Of(one).Select(f => f.Label).Append(MoveParts.Main(one)).Any(l => l != null && (In(l.number) || In(l.title)));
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
            var row = EditorUi.Box("moveset__move", EditorUi.Box("moveset__dot").Also(d => d.name = "dot"), EditorUi.Badge(MoveParts.Main(one)), EditorUi.Text(one.name, "moveset__name"),
                EditorUi.Box("moveset__made", parts.Of(one).Select(f => (VisualElement)EditorUi.SmallBadge(f.Label)).ToArray()), detail);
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
            PartPicker.Show(at, MoveChoices.Sorted(set), choice => Select(MovesetEdit.AddMove(set, choice.Name, (StateTask)Activator.CreateInstance(choice.Type)).name, "", -1));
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
        bool Shows(StateTreeRunner candidate) => Fights(candidate) && candidate.Instance.Moves is var fight && (fight.InUse == set || fight.Asset == set || fight.InUse.DescendsFrom(set));
        static List<StateTreeRunner> Runners() => FindObjectsByType<StateTreeRunner>().Where(Fights).OrderBy(r => r.name).ToList();

        void ChooseRunner() => EditorUi.DropDown(follow, Runners().Select(r => ($"{r.name}  ({r.Instance.Moves.InUse.name})", r == runner, (Action)(() => Selection.activeGameObject = r.gameObject))).DefaultIfEmpty(("Nobody fights now", false, null)).ToArray());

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
                if (Fights(chosen)) { (runner, inUse) = (chosen, chosen.Instance.Moves.InUse); Load(inUse); }
                if (!chosen || Fights(chosen)) lastSelection = Selection.activeGameObject;
            }
            if (!set) return;
            if (Application.isPlaying && !Shows(runner)) runner = Runners().FirstOrDefault(Shows);
            // It goes along into the next phase, and back into the first one.
            if (Fights(runner) && runner.Instance.Moves.InUse is var now && now != inUse) { if (set == inUse) Load(now); inUse = now; }
            EditorUi.Show(follow, Application.isPlaying);
            EditorUi.Show(live, runner);
            follow.text = runner ? $"Follows {runner.name}" : "Follow…";
            var fight = runner ? runner.Instance.Moves : null;
            float? gap = runner && runner.Instance.Agent is IFighter { Target: { } } fighter ? fighter.TargetGap : null;
            ruler.ShowTarget(gap, fight?.Decision?.Situation, fight?.Decision?.Band ?? -1);
            FollowOnMap(fight, gap);
            foreach (var (name, (row, detail)) in rows)
            {
                float left = fight?.CooldownLeft(name) ?? 0f;
                detail.text = left > 0f ? $"{left:0.0} s" : "";
                EditorUi.Show(detail, left > 0f);
                row.EnableInClassList("moveset__move--now", fight?.Current == name);
            }
            if (fight != null) ShowLog(fight);
        }

        // What it chose from, as it was then: also the situation, whose conditions held.
        void FollowOnMap(MovesetInstance fight, float? gap)
        {
            float off = 0f;
            if (gap != null && runner.Instance.Agent is IFighter { Target: { } target }) off = Mathf.DeltaAngle(runner.transform.eulerAngles.y, LazyMath.Yaw(target.position - runner.transform.position));
            if (fight != null && set.FindSituation(fight.Decision?.Situation) is { } now)
            {
                string about = MovesetOdds.IsUsual(now) ? "" : now.name;
                if (about != asked) { asked = about; map.Show(set, about == "" ? null : now, set.FindMove(move), ruler.Metres); }
            }
            map.Follow(gap, off, fight?.Current);
            if (move == "" && !Application.isPlaying) ShowFilm();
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

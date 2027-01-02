using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

[assembly: InternalsVisibleTo("LazyDude.Tests")]

namespace LazyDude.AI.EditorTools
{
    /// <summary>The settings of one move or one situation. An inherited one is shown as it is, with a way to change it here.</summary>
    class MovesetDetails : VisualElement
    {
        readonly Moveset set, owner;
        readonly SerializedObject serialized;
        readonly Action<object> go;
        readonly CatalogPage page;

        MovesetDetails(Moveset set, Moveset owner, Action<object> go, CatalogPage page = null) => (this.set, this.owner, this.go, this.page, serialized) = (set, owner, go, page, new SerializedObject(owner));

        /// <param name="go">Selects a move or a situation.</param>
        /// <param name="made">What the move is made of besides.</param>
        public static VisualElement Of(Moveset set, Move move, Action<object> go, IReadOnlyList<PartFind> made = null) => new MovesetDetails(set, MovesetEdit.OwnerOf(set, move), go).Build(move, made ?? Array.Empty<PartFind>());
        /// <param name="page">Of the entry that has the moveset, to say what it cannot do and to take moves over from others; null when nobody knows.</param>
        /// <inheritdoc cref="Of(Moveset, Move, Action{object}, IReadOnlyList{PartFind})"/>
        public static VisualElement Of(Moveset set, Situation situation, int band, Action<object> go, CatalogPage page = null) => new MovesetDetails(set, MovesetEdit.OwnerOf(set, situation), go, page).Build(situation, band);

        /// <summary>How a fight begins: the first phase, which is the moveset itself.</summary>
        public static VisualElement OfBeginning(Moveset set, Action<object> go) => new MovesetDetails(set, set.WithPhases, go).BuildBeginning();
        /// <summary>A later phase of the moveset; 0 is the first one in its list.</summary>
        public static VisualElement OfPhase(Moveset set, int phase, Action<object> go) => new MovesetDetails(set, set.WithPhases, go).Build(phase);

        bool IsOwn => owner == set;

        // The head says where it comes from, and what can be done about it.
        void Head(string name, bool replaces, Func<object> change, Action remove)
        {
            if (!IsOwn)
            {
                Add(EditorUi.Box("summary", new Label($"It comes from {owner.name}. A change there counts for everyone who is based on it.")));
                Add(EditorUi.Row(
                    EditorUi.Button("Change It Here", $"{set.name} gets its own {name}; the others keep theirs.", () => go(change())),
                    EditorUi.Button("Go Without", $"{set.name} does not have it any more.", () => { MovesetEdit.GoWithout(set, name, true); go(null); }),
                    EditorUi.Button("Show There", $"Opens {owner.name}.", () => MovesetWindow.Open(owner).Select(name))));
            }
            else if (replaces)
            {
                Add(EditorUi.Box("summary", new Label("It takes the place of the inherited one.")));
                Add(EditorUi.Row(EditorUi.Button("Back to the Inherited One", "Removes its own way of doing it.", () => { remove(); go(null); })));
            }
        }

        VisualElement Fields(params VisualElement[] children)
        {
            var fields = new VisualElement();
            foreach (var child in children) if (child != null) fields.Add(child);
            fields.SetEnabled(IsOwn);
            Add(fields);
            return fields;
        }

        TextField Name(string name, Func<string, bool> rename)
        {
            var field = new TextField("Name") { value = name, isDelayed = true };
            field.RegisterValueChangedCallback(e => { if (!rename(e.newValue)) field.SetValueWithoutNotify(name); });
            return field;
        }

        #region A phase
        VisualElement BuildBeginning()
        {
            Add(EditorUi.Box("parts__title", new Label("Phase 1") { name = "title" }));
            InheritedPhases(() => null);
            Fields(EditorUi.Section("Begins With", EditorUi.Hint("The first thing that it does in a fight, as soon as it is free, and once. What cuts it short is not made up for."),
                EditorUi.Box("moveset__line", Begins(set.Opening, set.AllMoves, "The move with which a fight begins.", name => { MovesetEdit.BeginWith(set, name); go(null); }))));
            return this;
        }

        // The head when the phases are those of another one.
        void InheritedPhases(Func<object> shows)
        {
            if (IsOwn) return;
            Add(EditorUi.Box("summary", new Label($"The phases come from {owner.name}. A change there counts for everyone who is based on it.")));
            Add(EditorUi.Row(EditorUi.Button("Change Them Here", $"{set.name} gets its own phases; the others keep theirs.", () => { MovesetEdit.OwnPhases(set); go(shows()); })));
        }

        // A button that says with which move something begins, and lets one choose another.
        static Button Begins(string now, IReadOnlyList<Move> moves, string tooltip, Action<string> choose)
        {
            bool lost = now != "" && moves.All(m => m.name != now);
            Button button = null;
            button = EditorUi.Button(now == "" ? "Nothing" : lost ? $"{now} (lost)" : now, tooltip,
                () => EditorUi.DropDown(button, moves.Select(m => (Plain(m.name), m.name == now, (Action)(() => choose(m.name)))).Prepend(("Nothing", now == "", () => choose(""))).ToArray()));
            button.AddToClassList("moveset__choice");
            return button;
        }

        VisualElement Build(int index)
        {
            var phase = set.Phases[index];
            Add(EditorUi.Box("parts__title", new Label(MovesetText.Phase(phase, index)) { name = "title" }));
            InheritedPhases(() => set.Phases[index]);
            var property = serialized.FindProperty("phases").GetArrayElementAtIndex(index);
            var name = new TextField("Name") { value = phase.name, isDelayed = true };
            name.RegisterValueChangedCallback(e => Do("Rename Phase", () => phase.name = e.newValue.Trim()));
            var begins = Begins(phase.beginsWith, phase.moveset ? phase.moveset.AllMoves : Array.Empty<Move>(), "The move that announces it. It is done as soon as the phase comes, and again when something cut it short. Choose one of the moves of the phase.",
                name => Do("Change Begins With", () => phase.beginsWith = name));
            var fights = new ObjectField("Moveset") { objectType = typeof(Moveset), value = phase.moveset, tooltip = "How it fights from then on." };
            fights.RegisterValueChangedCallback(e => Do("Change Moveset", () => phase.moveset = (Moveset)e.newValue));
            Fields(
                EditorUi.Box("section", name),
                EditorUi.Section("Comes When", EditorUi.Hint("All of these hold and it is free. Never in the middle of an attack."), new CardList(property.FindPropertyRelative("when"), "Condition", typeof(StateCondition))),
                EditorUi.Section("Begins With", EditorUi.Box("moveset__line", begins)),
                EditorUi.Section("From Then On", fights),
                EditorUi.Row(EditorUi.Button("Remove This Phase", "Takes it out. Its moveset stays in the project.", () => { MovesetEdit.RemovePhase(set, index); go(set); })));
            this.Bind(serialized);
            return this;

            void Do(string what, Action change) { MovesetEdit.Change(set, what, change); go(phase); }
        }
        #endregion

        #region A move
        VisualElement Build(Move move, IReadOnlyList<PartFind> made)
        {
            var label = MoveParts.Main(move);
            Add(EditorUi.Box("parts__title", EditorUi.Badge(label), new Label(move.name) { name = "title" }, move.does == null ? null : EditorUi.Origin(move.does.GetType())));
            if (label != null && label.says != "") Add(EditorUi.Text(label.says, "parts__says"));
            if (made.Count > 0) Add(EditorUi.Box("chips", made.Select(f => (VisualElement)EditorUi.Chip(f.Label, _ => f.Open()).Also(c => c.tooltip = $"{f.Label.says}\nClick to open it: {f}")).ToArray()));
            Head(move.name, MovesetEdit.Replaces(set, move), () => MovesetEdit.Override(set, move), () => MovesetEdit.Remove(set, move));
            var property = serialized.FindProperty("moves").GetArrayElementAtIndex(owner.moves.IndexOf(move));
            PropertyField Field(string name, string label) => new PropertyField(property.FindPropertyRelative(name), label);
            var cooldown = EditorUi.Section("Cools Down", PartLabels.Of(typeof(Move), nameof(Move.cooldown)), Field("cooldown", "Seconds"), Field("cooldownExtra", "Plus Up To"), Field("whileCooling", "Meanwhile (%)"));
            Fields(
                EditorUi.Box("section", Name(move.name, n => MovesetEdit.Rename(set, move, n))),
                EditorUi.Section("Does", Field("does", "")),
                EditorUi.Section("At the Same Time", new CardList(property.FindPropertyRelative("beside"), "Task", typeof(StateTask))),
                move.Kind == MoveKind.Attack ? null : EditorUi.Section("Longest Rest", Field("announces", "Announces an Attack")),
                cooldown);
            this.Bind(serialized);

            var used = set.KnownSituations.SelectMany(s => s.bands.SelectMany((b, i) => b.choices.Where(c => c.move == move.name && c.weight > 0f).Select(c => (situation: s, band: i, share: MovesetEdit.ShareOf(b, b.choices.IndexOf(c)))))).ToList();
            var where = EditorUi.Section("Chosen", used.Count == 0 ? EditorUi.Hint("Nowhere yet. Select a situation and add it there.") : null);
            foreach (var (situation, band, share) in used)
            {
                var line = EditorUi.ListItem();
                EditorUi.Bind(line, $"{situation.name}, {MovesetText.Distance(situation, band)}", set.IsOff(situation.name) ? "off" : $"{share:0.#} %");
                line.AddToClassList("moveset__link");
                line.RegisterCallback<ClickEvent>(_ => go((situation, band)));
                where.Add(line);
            }
            Add(where);
            return this;
        }
        #endregion

        #region A situation
        VisualElement Build(Situation situation, int selected)
        {
            Head(situation.name, MovesetEdit.Replaces(set, situation), () => MovesetEdit.Override(set, situation), () => MovesetEdit.Remove(set, situation));
            // Also for an inherited one: that is a matter of this moveset.
            Add(new Toggle("Switched On") { value = !set.IsOff(situation.name), tooltip = $"Off: {set.name} never asks it, but it keeps what it says." }.Also(t => t.RegisterValueChangedCallback(e => { MovesetEdit.Switch(set, situation.name, e.newValue); go(set.FindSituation(situation.name)); })));
            var property = serialized.FindProperty("situations").GetArrayElementAtIndex(owner.situations.IndexOf(situation));
            VisualElement Field(string name, string label) => EditorUi.Numbered(new PropertyField(property.FindPropertyRelative(name), label), PartLabels.Of(typeof(Situation), name));

            VisualElement tag = Field("eventTag", "Event"), chance = Field("chance", "Chance (%)"), more = Field("moreEachTime", "More Each Time (%)"), forgets = Field("forgetsAfter", "Forgets After"), busy = Field("evenWhileBusy", "Even While Busy"), free = Field("breaksFree", "Breaks Free"), delay = Field("delay", "After Seconds"), tries = Field("triesFor", "Tries For"), cooldown = Field("cooldown", "Cooldown");
            var when = new PropertyField(property.FindPropertyRelative("when"), "Asked");
            var after = AfterMoves(situation);
            void ShowAnswers()
            {
                bool isEvent = situation.when == SituationTrigger.Event, answers = situation.when != SituationTrigger.NextMove;
                foreach (var field in new[] { tag, busy, free, delay, tries }) EditorUi.Show(field, isEvent);
                EditorUi.Show(after, situation.when == SituationTrigger.AfterMove);
                foreach (var field in new[] { chance, more, forgets, cooldown }) EditorUi.Show(field, answers);
            }
            ShowAnswers();
            when.RegisterValueChangeCallback(_ => ShowAnswers());
            var conditions = new CardList(property.FindPropertyRelative("conditions"), "Condition", typeof(StateCondition));
            Fields(
                EditorUi.Box("section", Name(situation.name, n => MovesetEdit.Rename(set, situation, n))),
                EditorUi.Section("Holds When", when, tag, after, chance, more, forgets, busy, free, delay, tries, cooldown, Field("sides", "Target Is"), conditions, Field("breaksOff", "Walks End With It")));
            this.Bind(serialized);

            for (int i = 0; i < situation.bands.Count; i++) Fields(Band(situation, i, i == selected));
            Fields(new Toggle("Last One Has No End") { value = situation.endless, tooltip = "The last stretch of distance goes on without end." }.Also(t => t.RegisterValueChangedCallback(e => Change("Change Distance", () => situation.endless = e.newValue))));
            return this;
        }

        // The moves it comes after, by name; none is every attack.
        VisualElement AfterMoves(Situation situation)
        {
            var box = new VisualElement { tooltip = "Only after these moves of its own. None: after every attack. A move that is no attack has to be done to its end: nothing follows one that was cut short." };
            box.Add(EditorUi.Hint(situation.afterMoves.Count == 0 ? "After every attack of its own" : "Only after"));
            foreach (string move in situation.afterMoves)
                box.Add(EditorUi.Box("moveset__line", EditorUi.Box("moveset__dot " + (set.FindMove(move) is { } known ? MovesetText.ColourOf(known.Kind) : "move--lost")), EditorUi.Text(move, "moveset__choice"),
                    EditorUi.IconButton("Toolbar Minus", "Remove it from here", () => Change("Remove Move", () => situation.afterMoves.Remove(move)))));
            Button add = null;
            add = EditorUi.Button("+ Move", null, () => EditorUi.DropDown(add, set.AllMoves.Where(m => !situation.afterMoves.Contains(m.name)).OrderBy(m => m.Kind != MoveKind.Attack)
                .Select(m => (m.name, false, (Action)(() => Change("Add Move", () => situation.afterMoves.Add(m.name))))).DefaultIfEmpty(("All moves are here already", false, null)).ToArray()));
            add.AddToClassList("cards__add");
            box.Add(add);
            return box;
        }

        VisualElement Band(Situation situation, int index, bool selected)
        {
            var band = situation.bands[index];
            float start = situation.StartOf(index), end = situation.EndOf(index);
            var from = EditorUi.Number("", start, v => Change("Change Distance", () => MovesetEdit.SetEdge(situation, index, v)));
            var to = float.IsPositiveInfinity(end) ? (VisualElement)EditorUi.Text("no end", "range__word") : EditorUi.Number("", end, v => Change("Change Distance", () => MovesetEdit.SetEdge(situation, index + 1, v)));
            foreach (var number in new[] { from, to }) if (number is FloatField) number.AddToClassList("range__number");
            Button more = null;
            more = EditorUi.IconButton("_Menu", "Split or remove this stretch", () => EditorUi.DropDown(more,
                ("Split in Two", false, () => { MovesetEdit.Split(set, situation, index, MiddleOf(situation, index)); go((situation, index)); }),
                ("Remove", false, situation.bands.Count < 2 ? null : () => { MovesetEdit.RemoveBand(set, situation, index); go((situation, -1)); })));
            var box = EditorUi.Box("section" + (selected ? " section--selected" : ""), EditorUi.Box("range moveset__distance", from, EditorUi.Text("to", "range__word"), to, EditorUi.Text(float.IsPositiveInfinity(end) ? "" : "m", "range__word tool__grow"), more));
            for (int i = 0; i < band.choices.Count; i++) box.Add(Choice(band, i));
            Button add = null;
            add = EditorUi.Button("+ Move", null, () => EditorUi.DropDown(add, ToAdd(band).ToArray()));
            add.AddToClassList("cards__add");
            box.Add(add);
            return box;
        }

        /// <summary>What can be chosen in a stretch of distance: the other moves that it has, and those of the other entries.</summary>
        internal IEnumerable<(string text, bool on, Action chosen)> ToAdd(MoveBand band)
        {
            var free = set.AllMoves.Where(m => band.choices.All(c => c.move != m.name)).ToList();
            if (free.Count == 0) yield return ("All of its moves are here already", false, null);
            foreach (var move in free) yield return Offer("", move, () => Change("Add Choice", () => MovesetEdit.Choose(band, move)));
            if (page == null) yield break;
            // What the other has from one that both are based on is no news.
            foreach (var (name, other) in page.Others.SelectMany(p => p.Cards.OfType<MovesetCard>().Select(c => (p.Name, c.Set))).Where(o => o.Set && o.Set != set))
                foreach (var move in other.AllMoves.Where(m => !MovesetEdit.OwnerOf(set, m)))
                    yield return Offer($"From Another/{Plain(name)}/", move, () => { MovesetEdit.Take(set, other, move, band); go(this); });
        }

        (string, bool, Action) Offer(string at, Move move, Action choose, bool on = false)
            => (page?.Entry ? move.Missing(page.Entry) : null) is { } missing ? ($"{at}{Plain(move.name)}   ({Plain(missing)})", on, null) : (at + Plain(move.name), on, choose);

        // A menu takes a slash for the way into another one.
        static string Plain(string text) => text.Replace('/', '\u2215');

        VisualElement Choice(MoveBand band, int index)
        {
            var choice = band.choices[index];
            var move = set.FindMove(choice.move);
            var dot = EditorUi.Box("moveset__dot " + (move == null ? "move--lost" : MovesetText.ColourOf(move.Kind)));
            Button name = null;
            name = EditorUi.Button(move == null ? $"{choice.move} (lost)" : choice.move, "Choose another move.", () => EditorUi.DropDown(name,
                set.AllMoves.Select(m => Offer("", m, () => Change("Change Choice", () => choice.move = m.name), m.name == choice.move)).ToArray()));
            if (page?.Entry && move?.Missing(page.Entry) is { } missing) (name.text, name.tooltip) = ("⚠ " + name.text, $"{page.Name} {missing}. Choose another move.");
            name.AddToClassList("moveset__choice");
            var weight = EditorUi.Number("", choice.weight, v => Change("Change Weight", () => choice.weight = Mathf.Max(0f, v)));
            weight.AddToClassList("range__number");
            weight.tooltip = "Its weight: how often it is chosen, compared with the others here.";
            return EditorUi.Box("moveset__line", dot, name, weight, EditorUi.Text($"{MovesetEdit.ShareOf(band, index):0} %", "moveset__share"),
                EditorUi.IconButton("Toolbar Minus", "Remove it from here", () => Change("Remove Choice", () => band.choices.RemoveAt(index))));
        }

        /// <summary>Where a stretch is cut when nobody says where.</summary>
        public static float MiddleOf(Situation situation, int band)
            => float.IsPositiveInfinity(situation.EndOf(band)) ? situation.StartOf(band) + 4f : (situation.StartOf(band) + situation.EndOf(band)) * 0.5f;

        void Change(string what, Action change) { MovesetEdit.Change(set, what, change); go(this); }
        #endregion
    }

    static class ElementExtensions
    {
        public static T Also<T>(this T element, Action<T> action) where T : VisualElement { action(element); return element; }
    }

    /// <summary>The way somebody walks, without a foldout around it.</summary>
    [CustomPropertyDrawer(typeof(WalkPace))]
    class WalkPaceDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var root = new VisualElement();
            root.Add(new PropertyField(property.FindPropertyRelative("speed"), "Walks At (m/s)"));
            root.Add(new PropertyField(property.FindPropertyRelative("keeps"), "Changes After"));
            return root;
        }
    }

    /// <summary>When somebody runs up, without a foldout around it. From how far away only counts when it runs by itself at all.</summary>
    [CustomPropertyDrawer(typeof(RunUp))]
    class RunUpDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var root = new VisualElement();
            var chance = property.FindPropertyRelative("chance");
            var from = new PropertyField(property.FindPropertyRelative("from"), "Runs From (m)");
            root.Add(new PropertyField(chance, "Runs Up (%)"));
            root.Add(from);
            root.Add(new PropertyField(property.FindPropertyRelative("losesPatience"), "Loses Patience (s)"));
            root.Add(new PropertyField(property.FindPropertyRelative("speed"), "Runs At (m/s)"));
            void Show(SerializedProperty now) => from.SetEnabled(now.floatValue > 0f);
            Show(chance);
            root.TrackPropertyValue(chance, Show);
            return root;
        }
    }
}

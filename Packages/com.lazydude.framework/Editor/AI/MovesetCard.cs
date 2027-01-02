using System;
using System.Collections.Generic;
using System.Linq;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace LazyDude.AI.EditorTools
{
    /// <summary>What movesets add to a page of the Data Catalog.</summary>
    public static class MovesetCatalog
    {
        /// <summary>
        /// A card with the situations of a moveset: each can be switched on and off, shows what is done in it at which distance
        /// and how often, and can be unfolded to change that. Every later phase of the fight gets a card below it, with what is
        /// different in it.
        /// </summary>
        public static MovesetCard Moveset(this CatalogPage page, string title, Moveset moveset)
        {
            var card = new MovesetCard(title, moveset, page);
            page.Add(card);
            if (moveset) for (int i = 0; i < moveset.Phases.Count; i++) page.Add(new MovesetCard(MovesetText.Phase(moveset.Phases[i], i), moveset.Phases[i].moveset, page, moveset, i));
            return card;
        }

        /// <summary>A table for the page of all entries: what each of them answers to what happens, and how often.</summary>
        public static void Answers<T>(this CatalogPage page, string title, IEnumerable<T> entries, Func<T, Moveset> moveset) where T : Object
            => page.Add(new AnswersCard(title, entries.Select(e => ((Object)e, moveset(e))), page.Show));
    }

    /// <summary>The situations of a moveset as a card in the Data Catalog.</summary>
    public sealed class MovesetCard : CatalogCard
    {
        /// <summary>One situation in the card. It stays the same element while it is edited, so that nothing is lost that is being typed.</summary>
        sealed class Row
        {
            public Situation situation;
            public VisualElement root, bands, details;
            public Label name, when;
            public Toggle on;
            public Button fold;
            public string shown, detailed;
        }

        readonly Moveset set;
        readonly CatalogPage page;
        readonly Moveset phaseOf;   // null: it is no later phase
        readonly int phase;
        readonly Label comes = EditorUi.Hint("");
        readonly List<(string situation, Object asset, string[] fields)> with = new List<(string, Object, string[])>();
        readonly VisualElement rows = new VisualElement();
        readonly List<Row> built = new List<Row>();
        readonly HashSet<string> open = new HashSet<string>();
        string order;

        internal MovesetCard(string title, Moveset set, CatalogPage page, Moveset phaseOf = null, int phase = 0) : base(title) => (this.set, this.page, this.phaseOf, this.phase) = (set, page, phaseOf, phase);

        /// <summary>What it shows.</summary>
        internal Moveset Set => set;

        /// <summary>
        /// Shows fields of another asset with a situation, such as the setting that makes an event happen. They are left out
        /// when the moveset has no such situation; then they are in the last card of the page.
        /// </summary>
        public MovesetCard With(string situation, Object asset, params string[] fields)
        {
            if (set && asset && set.FindSituation(situation) != null) with.Add((situation, asset, fields));
            return this;
        }

        /// <inheritdoc/>
        public override IEnumerable<Object> Assets => with.Select(w => w.asset).Prepend(set).Where(a => a).Distinct();
        /// <inheritdoc/>
        public override IEnumerable<(Object asset, IReadOnlyList<string> fields)> Parts => with.Select(w => (w.asset, (IReadOnlyList<string>)w.fields));
        /// <inheritdoc/>
        public override string Shape => base.Shape + string.Concat(with.Select(w => $" {w.situation}:{string.Join(",", w.fields)}"));

        /// <summary>Moves that it may choose, although the entry cannot do them. One that nobody chooses, or only a situation that is switched off, does no harm.</summary>
        public override void Check(List<string> problems)
        {
            if (!set || !page.Entry) return;
            var chosen = set.AllSituations.SelectMany(s => s.bands.SelectMany(b => b.choices).Where(c => c.weight > 0f).Select(c => (c.move, situation: s.name))).Distinct();
            foreach (var some in chosen.GroupBy(c => c.move))
                if (set.FindMove(some.Key)?.Missing(page.Entry) is { } missing)
                    problems.Add($"{Title}: it may choose '{some.Key}' in {string.Join(", ", some.Select(c => $"'{c.situation}'"))}, but {missing}. Give it what is missing, or take the move out there.");
            string begins = phaseOf ? phase < phaseOf.Phases.Count ? phaseOf.Phases[phase].beginsWith : "" : set.Opening;
            if (set.FindMove(begins)?.Missing(page.Entry) is { } lacks) problems.Add($"{Title}: it begins with '{begins}', but {lacks}. Give it what is missing, or choose another move.");
        }

        /// <inheritdoc/>
        public override VisualElement Build()
        {
            if (!set) return EditorUi.Hint("It has no moveset.");
            Show();
            return EditorUi.Box("moveset__card", comes, rows, EditorUi.Button("Open the Moveset Window", "To add moves and situations, and to see them all on one ruler.", () => MovesetWindow.Open(set)).Also(b => b.AddToClassList("cards__add")));
        }

        /// <inheritdoc/>
        public override void Refresh(CatalogCard now) => Show();

        // A move is shown in the first situation that chooses it.
        internal override VisualElement At(Object asset, string place)
            => asset == set ? (built.FirstOrDefault(r => r.situation.name == place) ?? built.FirstOrDefault(r => !set.IsOff(r.situation.name) && r.situation.bands.SelectMany(b => b.choices).Any(c => c.move == place && c.weight > 0f)))?.root : null;

        void Show()
        {
            if (!phaseOf)
            {
                comes.text = $"A fight begins with {set.Opening}.";
                EditorUi.Show(comes, set.Opening != "");
            }
            else if (phase < phaseOf.Phases.Count) comes.text = $"Comes when: {phaseOf.Phases[phase].Describe()}. {(Shown.Count == 0 ? "It fights as before." : set.basedOn ? "Only what is different from before is shown." : "")}";
            string now = string.Join("\n", Shown.Select(s => $"{s.name}|{s.when}|{set.situations.Contains(s)}"));
            if (now == order && built.All(r => r.situation == set.FindSituation(r.situation.name))) { foreach (var row in built) Update(row); return; }
            order = now;
            rows.Clear();
            built.Clear();
            foreach (var group in new[] { SituationTrigger.Event, SituationTrigger.AfterMove, SituationTrigger.NextMove })
            {
                var some = Shown.Where(s => s.when == group).ToList();
                if (some.Count == 0) continue;
                rows.Add(EditorUi.Text(MovesetText.Group(group), "ruler__group"));
                foreach (var situation in some) rows.Add(Make(situation).root);
            }
        }

        // Of a later phase only what it says itself.
        IReadOnlyList<Situation> Shown => !phaseOf ? set.KnownSituations : set.KnownSituations.Where(s => set.situations.Contains(s) || set.off.Contains(s.name)).ToList();

        Row Make(Situation situation)
        {
            bool own = set.situations.Contains(situation);
            var row = new Row { situation = situation, name = new Label(situation.name), when = EditorUi.Text("", "ruler__when"), bands = new VisualElement(), details = EditorUi.Box("catalog__more moveset__card-details") };
            row.on = MovesetText.Switch(set.IsOff(situation.name), on => { MovesetEdit.Switch(set, situation.name, on); Show(); });
            row.fold = new Button { tooltip = "Shows all of it, to change it." };
            row.fold.AddToClassList("catalog__fold");
            row.fold.clicked += Turn;
            var name = EditorUi.Box("moveset__card-name", row.name, row.when);
            name.tooltip = (own ? "" : $"Comes from {MovesetEdit.OwnerOf(set, situation)?.name}. ") + "Click to change it.";
            name.RegisterCallback<ClickEvent>(_ => Turn());
            var does = EditorUi.Box("moveset__card-does", row.bands);
            foreach (var (_, asset, fields) in with.Where(w => w.situation == situation.name)) does.Add(FieldsOf(asset, fields));
            row.root = EditorUi.Box("moveset__card-entry", EditorUi.Box("moveset__card-row", row.fold, row.on, name, does), row.details);
            row.root.EnableInClassList("moveset__card-row--inherited", !own);
            built.Add(row);
            Update(row);
            return row;

            void Turn()
            {
                if (!open.Remove(situation.name)) open.Add(situation.name);
                row.detailed = null;
                Update(row);
            }
        }

        void Update(Row row)
        {
            var situation = row.situation;
            bool off = set.IsOff(situation.name), isOpen = open.Contains(situation.name);
            row.on.SetValueWithoutNotify(!off);
            row.root.EnableInClassList("moveset__card-row--off", off);
            row.fold.text = isOpen ? "▼" : "►";
            row.when.text = MovesetText.When(situation);
            EditorUi.Show(row.when, row.when.text != "");
            string says = off + row.when.text + situation.endless + string.Concat(situation.bands.Select((b, i) => $"\n{MovesetText.Distance(situation, i)}\t{MovesetText.Shares(b)}"));
            if (row.shown != says)
            {
                row.shown = says;
                row.bands.Clear();
                for (int i = 0; i < situation.bands.Count; i++) row.bands.Add(EditorUi.Box("moveset__card-band", EditorUi.Text(MovesetText.Distance(situation, i), "moveset__card-distance"), new Label(MovesetText.Shares(situation.bands[i]))));
            }
            EditorUi.Show(row.details, isOpen);
            if (!isOpen) { row.details.Clear(); return; }
            // Its fields follow by themselves. What is made of its lists is made anew, but not under the hands of somebody who types.
            string lists = $"{off}{situation.when}{situation.endless}{string.Join(",", situation.afterMoves)}{string.Concat(situation.bands.Select((b, i) => $"\n{MovesetText.Distance(situation, i)}\t{MovesetText.Shares(b)}"))}";
            if (row.detailed == lists || row.detailed != null && IsUsed(row.details)) return;
            row.detailed = lists;
            row.details.Clear();
            row.details.Add(MovesetDetails.Of(set, situation, -1, to => Go(row, to), page));
        }

        static bool IsUsed(VisualElement part) => part.focusController?.focusedElement is VisualElement at && part.Contains(at);

        // What the details have done, or where they lead.
        void Go(Row row, object to)
        {
            if (to is Move move) { MovesetWindow.Open(set, move.name); return; }
            if (to is Situation other && other.name != row.situation.name && open.Remove(row.situation.name)) open.Add(other.name);
            row.detailed = null;
            Show();
        }

        static VisualElement FieldsOf(Object asset, string[] fields)
        {
            var box = EditorUi.Box("catalog__fields catalog__fields--named");
            var data = new SerializedObject(asset);
            foreach (string path in fields)
                box.Add(data.FindProperty(path) is { } field ? new PropertyField(field) { name = path } : EditorUi.Box("summary summary--problem", new Label($"{asset.GetType().Name} has no field '{path}'.")));
            box.Bind(data);
            return box;
        }
    }

    /// <summary>What many movesets answer to the same things, beside each other.</summary>
    sealed class AnswersCard : CatalogCard
    {
        readonly List<(Object entry, Moveset set)> sets;
        readonly Action<Object> show;
        readonly VisualElement table = EditorUi.Box("catalog__table");
        readonly List<(string says, VisualElement cell)> cells = new List<(string, VisualElement)>();
        string shown;

        public AnswersCard(string title, IEnumerable<(Object entry, Moveset set)> sets, Action<Object> show) : base(title) => (this.sets, this.show) = (sets.Where(s => s.set).ToList(), show);

        /// <inheritdoc/>
        public override IEnumerable<Object> Assets => sets.Select(s => (Object)s.set).Distinct();
        /// <inheritdoc/>
        public override string Shape => base.Shape + string.Concat(sets.Select(s => " " + s.entry.name));

        static IEnumerable<Situation> Answers(Moveset set) => set.KnownSituations.Where(s => s.when != SituationTrigger.NextMove);

        /// <inheritdoc/>
        public override VisualElement Build()
        {
            if (sets.Count == 0) return EditorUi.Hint("There is no moveset here.");
            Show();
            var scroll = new ScrollView(ScrollViewMode.Horizontal);
            scroll.Add(table);
            return EditorUi.Box("moveset__card", EditorUi.Hint("How often each answers to what happens, in per cent, and with what. A change of one that is inherited gives it one of its own."), scroll);
        }

        /// <inheritdoc/>
        public override void Refresh(CatalogCard now) => Show();

        // Only what has changed is made anew, so that one can go from number to number with the Tab key.
        void Show()
        {
            // The same thing has the same name everywhere when it is inherited or was copied.
            var columns = sets.SelectMany(s => Answers(s.set)).OrderBy(s => s.when == SituationTrigger.Event ? 0 : 1).Select(s => s.name).Distinct().ToList();
            string now = string.Join("\n", columns);
            if (now != shown)
            {
                shown = now;
                table.Clear();
                cells.Clear();
                var head = EditorUi.Box("catalog__row catalog__row--head", EditorUi.Text("Name", "catalog__name"));
                foreach (string column in columns) head.Add(EditorUi.Box("answers__cell", new Label(column)));
                table.Add(head);
                foreach (var (entry, _) in sets)
                {
                    var row = EditorUi.Box("catalog__row", new Button(() => show(entry)) { text = entry.name, tooltip = "Shows its page." }.Also(b => b.AddToClassList("catalog__name")));
                    foreach (string _ in columns) { var cell = new VisualElement(); row.Add(cell); cells.Add(("", cell)); }
                    table.Add(EditorUi.Box("catalog__entry", row));
                }
            }
            for (int i = 0; i < cells.Count; i++)
            {
                var set = sets[i / columns.Count].set;
                var situation = set.FindSituation(columns[i % columns.Count]);
                if (situation?.when == SituationTrigger.NextMove) situation = null;
                string says = situation == null ? "–" : $"{set.situations.Contains(situation)}|{set.IsOff(situation.name)}|{situation.chance}|{What(situation)}";
                if (says == cells[i].says) continue;
                var (cell, row) = (Cell(set, situation), cells[i].cell.parent);
                row.Insert(row.IndexOf(cells[i].cell), cell);
                cells[i].cell.RemoveFromHierarchy();
                cells[i] = (says, cell);
            }
        }

        VisualElement Cell(Moveset set, Situation situation)
        {
            if (situation == null) return EditorUi.Box("answers__cell", EditorUi.Text("–", "tool__hint"));
            string name = situation.name;
            bool off = set.IsOff(name), own = set.situations.Contains(situation);
            FloatField chance = null;
            chance = EditorUi.Number("", situation.chance, v =>
            {
                var known = set.FindSituation(name);
                var mine = set.situations.Contains(known) ? known : MovesetEdit.Override(set, known);
                MovesetEdit.Change(set, "Change Chance", () => mine.chance = Mathf.Clamp(v, 0f, 100f));
                chance.SetValueWithoutNotify(mine.chance);
                Show();
            });
            chance.tooltip = own ? "Per cent" : $"Per cent. It comes from {MovesetEdit.OwnerOf(set, situation)?.name}.";
            chance.AddToClassList("answers__chance");
            var cell = EditorUi.Box("answers__cell", EditorUi.Box("moveset__line", MovesetText.Switch(off, on => { MovesetEdit.Switch(set, name, on); Show(); }), chance, EditorUi.Text("%", "range__word")),
                EditorUi.Text(What(situation), "answers__what"));
            cell.EnableInClassList("moveset__card-row--inherited", !own);
            cell.EnableInClassList("answers__cell--off", off);
            return cell;
        }

        static string What(Situation situation) => string.Join("\n", situation.bands.Select((b, i) => situation.bands.Count == 1 ? MovesetText.Shares(b) : MovesetText.Distance(situation, i) + ": " + MovesetText.Shares(b)));
    }
}

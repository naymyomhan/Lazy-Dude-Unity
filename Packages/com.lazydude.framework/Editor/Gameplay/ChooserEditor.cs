using System;
using System.Collections.Generic;
using System.Linq;
using LazyDude.EditorTools;
using LazyDude.Tags;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.Gameplay.EditorTools
{
    /// <summary>
    /// A chooser as the table it is: a condition per column, a result per row. Below it, values can be tried; the row that
    /// they choose lights up. While the game runs, the row of the last choice lights up.
    /// </summary>
    [CustomEditor(typeof(ChooserTable))]
    class ChooserEditor : Editor
    {
        readonly Dictionary<string, float> tried = new Dictionary<string, float>();
        ChooserTable table;
        TriedTags triedTags;
        VisualElement grid, trial;
        Label verdict;
        int lit = -2, seenChoices;
        string built;

        /// <summary>Holds the tags to try, so that the normal tag field can edit them.</summary>
        class TriedTags : ScriptableObject { public GameplayTagContainer tags = new GameplayTagContainer(); }

        SerializedProperty Rows => serializedObject.FindProperty("rows");
        SerializedProperty Columns => serializedObject.FindProperty("columns");

        void OnEnable()
        {
            table = (ChooserTable)target;
            triedTags = CreateInstance<TriedTags>();
            triedTags.hideFlags = HideFlags.DontSave;
        }

        void OnDisable() => DestroyImmediate(triedTags);

        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement();
            EditorUi.Style(root);
            root.Add(new SummaryBox(serializedObject, Describe, () => { var problems = new List<string>(); table.Validate(problems); return problems; }));
            grid = new VisualElement();
            Button addRow = EditorUi.Button("+ Row", "Adds a result.", () => Change(() => Rows.arraySize++)), addColumn = null;
            addColumn = EditorUi.Button("+ Condition", "Adds a question that every row answers.", () => EditorUi.DropDown(addColumn, SubclassPicker.TypesFor(typeof(ChooserColumn))
                .Select(t => (Title(t), false, (Action)(() => AddColumn(t)))).ToArray()));
            foreach (var button in new[] { addRow, addColumn }) button.AddToClassList("cards__add");
            var scroll = new ScrollView(ScrollViewMode.Horizontal);
            scroll.Add(grid);
            root.Add(scroll);
            root.Add(EditorUi.Box("tool__toolbar", addRow, addColumn));

            trial = new VisualElement();
            verdict = EditorUi.Text("", "chooser__verdict");
            root.Add(EditorUi.Section("Try It", trial, verdict));

            Build();
            root.TrackSerializedObjectValue(serializedObject, _ => { if (built != Shape()) Build(); else Try(); });
            root.schedule.Execute(FollowGame).Every(100);
            return root;
        }

        string Describe() => table.rows.Count == 0 ? "Add conditions and rows. The code sets the values, and the first row that fits is chosen."
            : table.columns.OfType<NearestColumn>().Any() ? "Of the rows that fit, the one with the nearest value is chosen."
            : table.columns.OfType<RandomColumn>().Any() ? "One of the rows that fit is chosen at random, not the same one twice in a row."
            : "The first row that fits is chosen: put special cases above general ones.";

        static string Title(Type column) => ObjectNames.NicifyVariableName(column.Name.EndsWith("Column") ? column.Name.Substring(0, column.Name.Length - 6) : column.Name);

        // What the grid looks like; a changed value in a cell does not build it anew.
        string Shape() => table.rows.Count + "|" + string.Join(",", table.columns.Select(c => c == null ? "?" : c.GetType().Name + c.input));

        #region Table
        void Build()
        {
            table.Fit();
            serializedObject.Update();
            built = Shape();
            grid.Clear();
            var head = EditorUi.Box("chooser__row chooser__head", EditorUi.Text("", "chooser__number"));
            for (int i = 0; i < table.columns.Count; i++) head.Add(Header(i));
            head.Add(EditorUi.Text("Result", "chooser__result"));
            head.Add(EditorUi.Text("Name", "chooser__name"));
            head.Add(EditorUi.Text("", "chooser__more"));
            grid.Add(head);
            for (int row = 0; row < table.rows.Count; row++) grid.Add(RowOf(row));
            grid.Bind(serializedObject);
            BuildTrial();
            Try();
        }

        VisualElement Header(int index)
        {
            var column = table.columns[index];
            var box = EditorUi.Box("chooser__column");
            if (column == null) { box.Add(new Label("Lost class")); }
            else
            {
                box.Add(EditorUi.Text(Title(column.GetType()), "chooser__kind"));
                if (column.UsesInput)
                {
                    var input = new TextField { isDelayed = true, value = column.input, tooltip = "Name of the value, as the game's code sets it: inputs.Set(\"name\", value)." };
                    input.textEdition.placeholder = "value name";
                    input.RegisterValueChangedCallback(e => Change(() => Columns.GetArrayElementAtIndex(index).FindPropertyRelative("input").stringValue = e.newValue.Trim()));
                    box.Add(input);
                }
            }
            Button more = null;
            more = EditorUi.IconButton("_Menu", "Move or remove this condition", () => EditorUi.DropDown(more,
                ("Move Left", false, index > 0 ? () => Change(() => Columns.MoveArrayElement(index, index - 1)) : null),
                ("Move Right", false, index < table.columns.Count - 1 ? () => Change(() => Columns.MoveArrayElement(index, index + 1)) : null),
                ("Remove", false, () => Change(() => Columns.DeleteArrayElementAtIndex(index)))));
            more.AddToClassList("card__more");
            return EditorUi.Box("chooser__cell", box, more);
        }

        VisualElement RowOf(int row)
        {
            var line = EditorUi.Box("chooser__row", EditorUi.Text((row + 1).ToString(), "chooser__number"));
            for (int i = 0; i < table.columns.Count; i++)
            {
                var cells = Columns.GetArrayElementAtIndex(i).FindPropertyRelative("cells");
                line.Add(EditorUi.Box("chooser__cell", cells != null && row < cells.arraySize ? new PropertyField(cells.GetArrayElementAtIndex(row), "") : null));
            }
            var data = Rows.GetArrayElementAtIndex(row);
            line.Add(EditorUi.Box("chooser__result", new PropertyField(data.FindPropertyRelative("result"), "") { tooltip = "What is chosen; another chooser goes on there." }));
            line.Add(EditorUi.Box("chooser__name", new PropertyField(data.FindPropertyRelative("name"), "") { tooltip = "A name that goes with it, for example a section of the montage." }));
            Button more = null;
            more = EditorUi.IconButton("_Menu", "Move, duplicate or remove this row", () => EditorUi.DropDown(more,
                ("Move Up", false, row > 0 ? () => EachList(l => l.MoveArrayElement(row, row - 1)) : null),
                ("Move Down", false, row < table.rows.Count - 1 ? () => EachList(l => l.MoveArrayElement(row, row + 1)) : null),
                ("Duplicate", false, () => EachList(l => l.InsertArrayElementAtIndex(row))),
                ("Remove", false, () => EachList(l => l.DeleteArrayElementAtIndex(row)))));
            more.AddToClassList("card__more");
            line.Add(more);
            return line;
        }

        // The rows and the cells of every column move together.
        void EachList(Action<SerializedProperty> change) => Change(() =>
        {
            change(Rows);
            for (int i = 0; i < Columns.arraySize; i++) if (Columns.GetArrayElementAtIndex(i).FindPropertyRelative("cells") is { } cells) change(cells);
        });

        void AddColumn(Type type) => Change(() =>
        {
            Columns.arraySize++;
            Columns.GetArrayElementAtIndex(Columns.arraySize - 1).managedReferenceValue = Activator.CreateInstance(type);
        });

        void Change(Action change)
        {
            serializedObject.Update();
            change();
            serializedObject.ApplyModifiedProperties();
            Build();
        }
        #endregion

        #region Trying
        void BuildTrial()
        {
            trial.Clear();
            foreach (var group in table.columns.Where(c => c != null && c.UsesInput && c.input != "").GroupBy(c => c.input))
            {
                string name = group.Key;
                tried.TryGetValue(name, out float value);
                if (group.First() is YesNoColumn)
                {
                    var toggle = new Toggle(name) { value = value != 0f };
                    toggle.RegisterValueChangedCallback(e => { tried[name] = e.newValue ? 1f : 0f; Try(); });
                    trial.Add(toggle);
                }
                else if (group.First() is DirectionColumn)
                {
                    var slider = new Slider(name, -180f, 180f) { value = value, showInputField = true };
                    slider.RegisterValueChangedCallback(e => { tried[name] = e.newValue; Try(); });
                    trial.Add(slider);
                }
                else
                {
                    var field = new FloatField(name) { value = value };
                    field.RegisterValueChangedCallback(e => { tried[name] = e.newValue; Try(); });
                    trial.Add(field);
                }
            }
            if (!table.columns.OfType<TagsColumn>().Any()) return;
            var tags = new SerializedObject(triedTags);
            var tagField = new PropertyField(tags.FindProperty("tags"));
            tagField.Bind(tags);
            tagField.TrackSerializedObjectValue(tags, _ => Try());
            trial.Add(tagField);
        }

        void Try()
        {
            if (table.rows.Count == 0) { verdict.text = "There is no row yet."; Light(-1); return; }
            if (table.columns.Any(c => c == null || c.UsesInput && c.input == "")) { verdict.text = "Give every condition the name of its value first."; Light(-1); return; }
            var inputs = new ChooserInputs { Tags = triedTags.tags };
            foreach (var column in table.columns.Where(c => c.UsesInput)) inputs.Set(column.input, tried.TryGetValue(column.input, out float value) ? value : 0f);
            int row = table.ChooseRow(inputs);
            seenChoices = table.Choices;
            verdict.text = row < 0 ? "No row fits these values." : $"Chooses row {row + 1}: {ResultText(table.rows[row])}";
            Light(row);
        }

        static string ResultText(ChooserTable.Row row) => string.Join(", ", new[] { row.result ? row.result.name : null, row.name }.Where(t => !string.IsNullOrEmpty(t)));

        void FollowGame()
        {
            if (!Application.isPlaying || table.Choices == seenChoices) return;
            seenChoices = table.Choices;
            verdict.text = table.LastRow < 0 ? "The game asked, and no row fitted." : $"The game chose row {table.LastRow + 1}: {ResultText(table.rows[table.LastRow])}";
            Light(table.LastRow);
        }

        void Light(int row)
        {
            lit = row;
            for (int i = 1; i < grid.childCount; i++) grid[i].EnableInClassList("chooser__row--chosen", i - 1 == lit);
        }
        #endregion
    }
}

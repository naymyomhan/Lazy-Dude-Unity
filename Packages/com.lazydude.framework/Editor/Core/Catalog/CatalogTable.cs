using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace LazyDude.EditorTools
{
    /// <summary>
    /// A card with a row for each of several assets, to compare and edit them side by side. A row can be unfolded, then it
    /// shows everything that the asset has.
    /// </summary>
    public sealed class CatalogTable<T> : CatalogCard where T : Object
    {
        abstract class Column { public string title, tooltip = ""; public float width; }
        sealed class FieldColumn : Column { public string path; }
        sealed class TextColumn : Column { public Func<T, string> text; }
        sealed class PictureColumn : Column { public Func<T, string> shape; public Func<T, VisualElement> draw; }
        sealed class ButtonColumn : Column { public Action<T> click; }

        readonly List<T> assets;
        readonly List<Column> columns = new List<Column>();
        readonly List<(Label label, T asset, int column)> texts = new List<(Label, T, int)>();
        readonly List<(VisualElement at, T asset, int column)> pictures = new List<(VisualElement, T, int)>();
        readonly HashSet<T> unfolded = new HashSet<T>();
        readonly Dictionary<T, VisualElement> rows = new Dictionary<T, VisualElement>();
        readonly Dictionary<T, Button> owns = new Dictionary<T, Button>();
        VisualElement table;
        IReadOnlyCollection<Object> shared = Array.Empty<Object>();
        Action<Object> own;

        internal CatalogTable(string title, IEnumerable<T> assets, CatalogPage page) : base(title) => (this.assets, Page) = (assets.Where(a => a).Distinct().ToList(), page);

        /// <summary>The page that it is on.</summary>
        internal CatalogPage Page { get; private set; }
        /// <summary>Its rows.</summary>
        internal IReadOnlyList<T> Rows => assets;
        /// <summary>What stands below the rows. It gets the table as it is described at that moment.</summary>
        internal Func<Func<CatalogTable<T>>, VisualElement> Foot { get; set; }
        /// <summary>A button in every row that is only there while the game runs.</summary>
        internal RowButton? Live { get; set; }
        /// <summary>Buttons in every row that are only there while it does not run.</summary>
        internal IReadOnlyList<RowButton> Edits { get; set; } = Array.Empty<RowButton>();
        /// <summary>What the buttons need to know.</summary>
        internal object With { get; set; }

        /// <summary>A button in every row. It gets the table as it is described at that moment, the asset of the row, and itself.</summary>
        internal readonly struct RowButton
        {
            public readonly string text, tooltip;
            public readonly Action<CatalogTable<T>, T, VisualElement> click;
            public RowButton(string text, string tooltip, Action<CatalogTable<T>, T, VisualElement> click) => (this.text, this.tooltip, this.click) = (text, tooltip, click);
        }

        CatalogTable<T> now;   // as it was described last

        #region Columns
        /// <summary>Columns to edit fields, by the path of the property.</summary>
        public CatalogTable<T> Fields(params string[] paths)
        {
            foreach (string path in paths) Field(NameOf(path), path);
            return this;
        }

        /// <summary>A column to edit a field, with a heading of its own.</summary>
        public CatalogTable<T> Field(string title, string path)
        {
            columns.Add(new FieldColumn { title = title, path = path });
            return this;
        }

        /// <summary>A column that is worked out and only read. It follows every change.</summary>
        public CatalogTable<T> Text(string title, Func<T, string> text, string tooltip = "", float width = 75f)
        {
            columns.Add(new TextColumn { title = title, text = text, tooltip = tooltip, width = width });
            return this;
        }

        /// <summary>A column with a small picture that is drawn from the asset.</summary>
        /// <param name="shape">It is drawn anew when this changes.</param>
        internal CatalogTable<T> Picture(string title, Func<T, string> shape, Func<T, VisualElement> draw, string tooltip, float width)
        {
            columns.Add(new PictureColumn { title = title, shape = shape, draw = draw, tooltip = tooltip, width = width });
            return this;
        }

        /// <summary>A column with a button, for example to open the editor of something that belongs to the asset.</summary>
        public CatalogTable<T> Button(string text, string tooltip, Action<T> click)
        {
            columns.Add(new ButtonColumn { title = text, tooltip = tooltip, click = click, width = 75f });
            return this;
        }
        #endregion

        /// <inheritdoc/>
        public override IEnumerable<Object> Assets => assets;
        /// <inheritdoc/>
        public override string Shape => base.Shape + " " + string.Join(",", columns.Select(c => c.title + (c as FieldColumn)?.path));

        /// <inheritdoc/>
        public override VisualElement Build()
        {
            texts.Clear();
            pictures.Clear();
            owns.Clear();
            rows.Clear();
            now = this;
            if (assets.Count == 0) return EditorUi.Hint("There are none here.");
            var data = assets.ToDictionary(a => a, a => new SerializedObject(a));
            var content = new VisualElement();
            foreach (var column in columns)
            {
                if (column is not FieldColumn field) continue;
                var example = data.Values.Select(d => d.FindProperty(field.path)).FirstOrDefault(p => p != null);
                if (example == null) content.Add(Problem($"{typeof(T).Name} has no field '{field.path}'."));
                else (field.width, field.tooltip) = (WidthOf(example), example.tooltip);
            }
            table = EditorUi.Box("catalog__table");
            var head = EditorUi.Box("catalog__row catalog__row--head", EditorUi.Text("", "catalog__fold"), EditorUi.Text("Name", "catalog__name"), EditorUi.Box("catalog__own"), EditorUi.Box("catalog__live"), EditorUi.Box("catalog__edits"));
            foreach (var column in columns.Where(c => c.width > 0f)) head.Add(Cell(column, EditorUi.Box("catalog__column", column is FieldColumn field ? EditorUi.Badge(PartLabels.Of(typeof(T), field.path)) : null, new Label(column is ButtonColumn ? "" : column.title) { tooltip = column.tooltip })));
            table.Add(head);
            foreach (var asset in assets) table.Add(Row(asset, data[asset]));
            var scroll = new ScrollView(ScrollViewMode.Horizontal);
            scroll.Add(table);
            content.Add(scroll);
            if (Foot != null) content.Add(Foot(() => now));
            FollowPlaying();
            if (Live != null || Edits.Count > 0) table.schedule.Execute(FollowPlaying).Every(200);
            ShowOwn();
            return content;
        }

        void FollowPlaying()
        {
            table.EnableInClassList("catalog__table--playing", Live != null && EditorApplication.isPlaying);
            table.EnableInClassList("catalog__table--editing", Edits.Count > 0 && !EditorApplication.isPlayingOrWillChangePlaymode);
        }

        VisualElement Row(T asset, SerializedObject data)
        {
            var whole = EditorUi.Box("catalog__more");
            var fold = new Button { tooltip = "Shows everything that it has." };
            fold.AddToClassList("catalog__fold");
            void Fold()
            {
                bool open = unfolded.Contains(asset);
                fold.text = open ? "▼" : "►";
                whole.Clear();
                if (open) whole.Add(Whole(asset));
                EditorUi.Show(whole, open);
            }
            fold.clicked += () => { if (!unfolded.Remove(asset)) unfolded.Add(asset); Fold(); };
            Fold();
            var name = new Button(() => EditorGUIUtility.PingObject(asset)) { text = asset.name, tooltip = asset.name + "\nClick to find it in the Project window." };
            name.AddToClassList("catalog__name");
            owns[asset] = EditorUi.Button(OwnText, OwnTip, () => own?.Invoke(asset));
            // Beside the name, where it is seen however wide the table is.
            var row = EditorUi.Box("catalog__row", fold, name, EditorUi.Box("catalog__own", owns[asset]));
            if (Live is { } live) row.Add(EditorUi.Box("catalog__live", Press(live, () => now.Live.Value, asset)));
            if (Edits.Count > 0) row.Add(EditorUi.Box("catalog__edits", Edits.Select((edit, i) => (VisualElement)Press(edit, () => now.Edits[i], asset)).ToArray()));
            for (int i = 0; i < columns.Count; i++)
            {
                var column = columns[i];
                if (column.width > 0f) row.Add(Cell(column, column switch
                {
                    FieldColumn field => data.FindProperty(field.path) is { } property ? Edit(property) : null,
                    PictureColumn picture => Drawn(picture, asset, i),
                    ButtonColumn button => EditorUi.Button(button.title, button.tooltip, () => button.click(asset)),
                    _ => Written(asset, i)
                }));
            }
            row.Bind(data);
            return rows[asset] = EditorUi.Box("catalog__entry", row, whole);
        }

        internal override VisualElement At(Object asset, string place) => asset is T one && rows.TryGetValue(one, out var row) ? row : null;

        // What it does is asked for when it is pressed: it may have been described anew since.
        Button Press(RowButton shown, Func<RowButton> now, T asset)
        {
            Button button = null;
            return button = EditorUi.Button(shown.text, shown.tooltip, () => now().click(this.now, asset, button));
        }

        /// <inheritdoc/>
        internal override bool Offer(IReadOnlyCollection<Object> some, Action<Object> make)
        {
            (shared, own) = (some, make);
            if (table != null) ShowOwn();
            return true;
        }

        void ShowOwn()
        {
            foreach (var (asset, button) in owns) EditorUi.Show(button, shared.Contains(asset));
            table.EnableInClassList("catalog__table--shared", owns.Keys.Any(a => shared.Contains(a)));
        }

        // Without the [Header] and [Space] above the field, which would hide the value.
        static VisualElement Edit(SerializedProperty property)
        {
            var field = new PropertyField(property, "") { name = property.propertyPath };
            field.AddToClassList("table-cell");
            return field;
        }

        static VisualElement Cell(Column column, VisualElement content)
        {
            var cell = EditorUi.Box("catalog__cell", content);
            cell.style.width = column.width;
            return cell;
        }

        Label Written(T asset, int column)
        {
            var label = new Label();
            texts.Add((label, asset, column));
            Write(label, asset, (TextColumn)columns[column]);
            return label;
        }

        VisualElement Drawn(PictureColumn column, T asset, int at)
        {
            var place = new VisualElement();
            pictures.Add((place, asset, at));
            Draw(place, asset, column);
            return place;
        }

        static void Draw(VisualElement place, T asset, PictureColumn column)
        {
            try
            {
                string shape = column.shape(asset) ?? "";
                if (place.childCount > 0 && shape.Equals(place.userData)) return;
                place.Clear();
                place.userData = shape;
                place.Add(column.draw(asset));
            }
            catch (Exception e) { place.Clear(); place.Add(new Label("?") { tooltip = "It could not be drawn: " + e.Message }); }
        }

        static void Write(Label label, T asset, TextColumn column)
        {
            try { (label.text, label.tooltip) = (column.text(asset) ?? "", column.tooltip); }
            catch (Exception e) { (label.text, label.tooltip) = ("?", "It could not be worked out: " + e.Message); }
        }

        static float WidthOf(SerializedProperty field) => field.propertyType switch
        {
            SerializedPropertyType.Boolean => 78f,
            SerializedPropertyType.Integer or SerializedPropertyType.Float => 75f,
            SerializedPropertyType.Enum => 110f,
            _ => 170f
        };

        /// <inheritdoc/>
        public override void Refresh(CatalogCard now)
        {
            // The new one has the same columns and rows, but may have taken other values along in its functions.
            var table = this.now = (CatalogTable<T>)now;
            foreach (var (label, asset, column) in texts) if (asset) Write(label, asset, (TextColumn)table.columns[column]);
            foreach (var (place, asset, column) in pictures) if (asset) Draw(place, asset, (PictureColumn)table.columns[column]);
            for (int i = 0; i < columns.Count; i++) if (columns[i] is ButtonColumn button) button.click = ((ButtonColumn)table.columns[i]).click;
        }
    }
}

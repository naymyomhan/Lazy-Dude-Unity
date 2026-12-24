using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.Search;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.EditorTools
{
    /// <summary>
    /// Shows all assets of one kind as a table, to compare and edit them side by side. The table is that of Unity Search,
    /// which can edit, sort, save layouts and export CSV; this puts in the right columns, which is slow by hand.
    /// </summary>
    [NoAutoStaticsCleanup]
    class DataTables : EditorWindow
    {
        const int MaxShown = 10;
        const string CellKind = "LazyDude/Field";
        List<(Type type, int count)> kinds = new List<(Type, int)>(), shown = new List<(Type, int)>();
        ListView list;

        [MenuItem(EditorUi.Menu + "Data Tables")]
        static void Open() => GetWindow<DataTables>("Data Tables").minSize = new Vector2(260f, 220f);

        [MenuItem("Assets/Compare in a Table", true)]
        static bool CanCompare() => Selection.activeObject is ScriptableObject;
        [MenuItem("Assets/Compare in a Table", false, 32)]
        static void Compare() => Show(Selection.activeObject.GetType());

        /// <summary>Opens the table of a kind of asset.</summary>
        internal static void Show(Type type)
        {
            string path = AssetDatabase.FindAssets("t:" + type.Name, new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault(p => AssetDatabase.LoadAssetAtPath<ScriptableObject>(p)?.GetType() == type);
            if (path == null) return;
            string title = ObjectNames.NicifyVariableName(type.Name);
            var columns = new List<SearchColumn> { new SearchColumn("Name", "label", "Name", new GUIContent("Name")) };
            var fields = Columns(AssetDatabase.LoadAssetAtPath<ScriptableObject>(path));
            for (int i = 0; i < fields.Count; i++)
                columns.Add(new SearchColumn("#" + fields[i].path, fields[i].path, CellKind, new GUIContent(fields[i].title),
                    i < MaxShown ? SearchColumnFlags.Default : SearchColumnFlags.Default | SearchColumnFlags.Hidden));
            SearchService.ShowWindow(new SearchViewState(SearchService.CreateContext("asset", "p: t:" + type.Name), new SearchTable(title, columns)) { title = title, windowTitle = new GUIContent(title) });
        }

        /// <summary>The fields that fit into a cell: single values, and small types with a drawer of their own.</summary>
        internal static List<(string path, string title)> Columns(ScriptableObject example)
        {
            var found = new List<(string, string)>();
            using var data = new SerializedObject(example);
            var field = data.GetIterator();
            for (bool inside = true; field.NextVisible(inside);)
            {
                inside = false;
                if (field.name == "m_Script" || field.isArray && field.propertyType != SerializedPropertyType.String) continue;
                if (field.propertyType == SerializedPropertyType.ManagedReference) continue;
                if (field.propertyType == SerializedPropertyType.Generic && !HasDrawer(field.boxedValue?.GetType())) { inside = true; continue; }
                string title = string.Join(" ", field.propertyPath.Split('.').Select(ObjectNames.NicifyVariableName));
                found.Add((field.propertyPath, title));
            }
            return found;
        }

        /// <summary>
        /// A cell with the field itself. Unity's own cells also draw the [Header] above a field, which hides the value.
        /// </summary>
        [SearchColumnProvider(CellKind)]
        internal static void FieldColumn(SearchColumn column)
        {
            column.getter = args =>
            {
                using var field = FieldOf(args.item, args.column);
                return field == null ? null : field.propertyType == SerializedPropertyType.ObjectReference ? field.objectReferenceValue ? field.objectReferenceValue.name : "" : field.boxedValue;
            };
            column.comparer = args => args.lhs.value is IComparable left && args.rhs.value != null && left.GetType() == args.rhs.value.GetType() ? left.CompareTo(args.rhs.value)
                : string.CompareOrdinal(args.lhs.value?.ToString(), args.rhs.value?.ToString());
            column.cellCreator = _ =>
            {
                var cell = EditorUi.Box("table-cell");
                EditorUi.Style(cell);
                return cell;
            };
            column.binder = (args, cell) =>
            {
                cell.Clear();
                var field = FieldOf(args.item, args.column);
                if (field == null) return;
                var drawn = new PropertyField(field, "");
                cell.Add(drawn);
                drawn.Bind(field.serializedObject);
            };
        }

        static SerializedProperty FieldOf(SearchItem item, SearchColumn column)
        {
            var asset = item.ToObject<ScriptableObject>();
            return asset ? new SerializedObject(asset).FindProperty(column.selector) : null;
        }

        static HashSet<Type> drawn;
        static bool HasDrawer(Type type)
        {
            drawn ??= new HashSet<Type>(TypeCache.GetTypesWithAttribute<CustomPropertyDrawer>().SelectMany(t => t.GetCustomAttributesData())
                .Where(a => a.AttributeType == typeof(CustomPropertyDrawer)).Select(a => a.ConstructorArguments[0].Value as Type));
            return type != null && drawn.Contains(type);
        }

        void CreateGUI()
        {
            EditorUi.Style(rootVisualElement);
            var search = new ToolbarSearchField { tooltip = "Find a kind of asset" };
            search.style.width = StyleKeyword.Auto;
            search.RegisterValueChangedCallback(e => Filter(e.newValue));
            list = new ListView { fixedItemHeight = 20f, makeItem = EditorUi.ListItem, bindItem = (row, i) => EditorUi.Bind(row, ObjectNames.NicifyVariableName(shown[i].type.Name), shown[i].count.ToString()) };
            list.AddToClassList("tool__list");
            list.itemsChosen += _ => { if (list.selectedIndex >= 0) Show(shown[list.selectedIndex].type); };
            rootVisualElement.Add(EditorUi.Box("tool__pane", search, list, EditorUi.Hint("Double-click a kind of asset to compare and edit all of them in a table. You can also right-click an asset and choose Compare in a Table.")));
            Read();
        }

        void OnProjectChange() => Read();

        void Read()
        {
            if (list == null) return;
            kinds = AssetDatabase.FindAssets("t:ScriptableObject", new[] { "Assets" }).Select(g => AssetDatabase.GetMainAssetTypeAtPath(AssetDatabase.GUIDToAssetPath(g)))
                .Where(t => t != null && !t.FullName.StartsWith("Unity")).GroupBy(t => t).Select(g => (g.Key, g.Count())).OrderBy(k => k.Key.Name, StringComparer.Ordinal).ToList();
            Filter("");
        }

        void Filter(string text)
        {
            shown = kinds.Where(k => ObjectNames.NicifyVariableName(k.type.Name).IndexOf(text ?? "", StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            list.itemsSource = shown;
            list.Rebuild();
        }
    }
}

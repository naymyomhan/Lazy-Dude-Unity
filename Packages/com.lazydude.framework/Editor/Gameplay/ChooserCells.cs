using LazyDude.EditorTools;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace LazyDude.Gameplay.EditorTools
{
    /// <summary>A cell of a chooser on one line, without labels: the header already says what it is.</summary>
    abstract class CellDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty cell)
        {
            var line = EditorUi.Box("cell");
            EditorUi.Style(line);
            Fill(line, cell);
            return line;
        }

        protected abstract void Fill(VisualElement line, SerializedProperty cell);

        protected static VisualElement Field(SerializedProperty cell, string name, string tooltip = null)
        {
            var field = new PropertyField(cell.FindPropertyRelative(name), "") { tooltip = tooltip };
            field.AddToClassList("cell__field");
            return field;
        }
    }

    [CustomPropertyDrawer(typeof(NumberColumn.Cell))]
    class NumberCellDrawer : CellDrawer
    {
        protected override void Fill(VisualElement line, SerializedProperty cell)
        {
            var (min, max, to) = (Field(cell, "min", "At least this"), Field(cell, "max", "Smaller than this"), new Label("to"));
            line.Add(Field(cell, "test"));
            line.Add(min);
            line.Add(to);
            line.Add(max);
            var test = cell.FindPropertyRelative("test");
            line.TrackPropertyValue(test, Refresh);
            Refresh(test);

            void Refresh(SerializedProperty now)
            {
                var kind = (NumberColumn.Test)now.enumValueIndex;
                EditorUi.Show(min, kind == NumberColumn.Test.From || kind == NumberColumn.Test.Between);
                EditorUi.Show(to, kind == NumberColumn.Test.Between);
                EditorUi.Show(max, kind == NumberColumn.Test.Below || kind == NumberColumn.Test.Between);
            }
        }
    }

    [CustomPropertyDrawer(typeof(DirectionColumn.Cell))]
    class DirectionCellDrawer : CellDrawer
    {
        protected override void Fill(VisualElement line, SerializedProperty cell)
        {
            var any = cell.FindPropertyRelative("any");
            var kind = new DropdownField(new System.Collections.Generic.List<string> { "Any", "Slice" }, any.boolValue ? 0 : 1) { tooltip = "Any direction, or a slice of the circle: 0 is ahead, 90 right, -90 left, 180 behind." };
            kind.AddToClassList("cell__field");
            var slice = EditorUi.Box("cell cell__field", Field(cell, "from", "Begins here, clockwise"), new Label("to"), Field(cell, "to", "Ends here"));
            kind.RegisterValueChangedCallback(e => { any.boolValue = e.newValue == "Any"; any.serializedObject.ApplyModifiedProperties(); });
            line.Add(kind);
            line.Add(slice);
            line.TrackPropertyValue(any, Refresh);
            Refresh(any);

            void Refresh(SerializedProperty now)
            {
                kind.SetValueWithoutNotify(now.boolValue ? "Any" : "Slice");
                EditorUi.Show(slice, !now.boolValue);
            }
        }
    }

    [CustomPropertyDrawer(typeof(YesNoColumn.Cell))]
    class YesNoCellDrawer : CellDrawer
    {
        protected override void Fill(VisualElement line, SerializedProperty cell) => line.Add(Field(cell, "answer"));
    }

    [CustomPropertyDrawer(typeof(NearestColumn.Cell))]
    class NearestCellDrawer : CellDrawer
    {
        protected override void Fill(VisualElement line, SerializedProperty cell) => line.Add(Field(cell, "value"));
    }

    [CustomPropertyDrawer(typeof(RandomColumn.Cell))]
    class RandomCellDrawer : CellDrawer
    {
        protected override void Fill(VisualElement line, SerializedProperty cell) => line.Add(Field(cell, "weight"));
    }
}

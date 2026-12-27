using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace LazyDude.EditorTools
{
    /// <summary>Shows a <see cref="FloatRange"/> in one line: from one number to another.</summary>
    [CustomPropertyDrawer(typeof(FloatRange))]
    public class FloatRangeDrawer : PropertyDrawer
    {
        /// <inheritdoc/>
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var field = new RangeField(property.displayName) { tooltip = property.tooltip };
            EditorUi.Style(field);
            field.AddToClassList(BaseField<float>.alignedFieldUssClassName);
            var numbers = field.Q(className: BaseField<float>.inputUssClassName);
            numbers.Add(Number(property.FindPropertyRelative("min")));
            numbers.Add(EditorUi.Text("to", "range__word"));
            numbers.Add(Number(property.FindPropertyRelative("max")));
            return field;
        }

        static FloatField Number(SerializedProperty property)
        {
            var number = new FloatField { bindingPath = property.propertyPath, isDelayed = true };
            number.AddToClassList("range__number");
            return number;
        }

        class RangeField : BaseField<float> { public RangeField(string label) : base(label, EditorUi.Box("range")) { } }
    }
}

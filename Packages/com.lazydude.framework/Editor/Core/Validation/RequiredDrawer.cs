using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace LazyDude.EditorTools
{
    /// <summary>Marks a [Required] field while it is empty.</summary>
    [CustomPropertyDrawer(typeof(RequiredAttribute))]
    class RequiredDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var root = new VisualElement();
            EditorUi.Style(root);
            var field = new PropertyField(property) { label = preferredLabel };
            var note = EditorUi.Text("Required", "required__note");
            root.Add(field);
            root.Add(note);
            root.TrackPropertyValue(property, Refresh);
            Refresh(property);
            return root;

            void Refresh(SerializedProperty now)
            {
                bool empty = now.propertyType == SerializedPropertyType.ObjectReference ? !now.objectReferenceValue && !now.hasMultipleDifferentValues
                    : now.propertyType == SerializedPropertyType.String ? now.stringValue == "" : now.isArray && now.arraySize == 0;
                root.EnableInClassList("required--empty", empty);
                EditorUi.Show(note, empty);
            }
        }
    }
}

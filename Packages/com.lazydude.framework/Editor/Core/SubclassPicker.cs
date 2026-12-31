using System;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.EditorTools
{
    /// <summary>A [SerializeReference] field: a button chooses the class, the settings of the chosen one lie below.</summary>
    [CustomPropertyDrawer(typeof(SubclassPickerAttribute))]
    public class SubclassPicker : PropertyDrawer
    {
        /// <summary>The classes that fit a field, by name.</summary>
        public static Type[] TypesFor(Type baseType) => TypeCache.GetTypesDerivedFrom(baseType).Append(baseType)
            .Where(t => !TestCode.Holds(t.Assembly) && !t.IsAbstract && !t.IsGenericType && t.IsSerializable && t.GetConstructor(Type.EmptyTypes) != null).OrderBy(t => t.Name).ToArray();

        /// <summary>Name of a class for a menu, without the kind that its base class already says: "Wait" for a WaitTask.</summary>
        public static string NameOf(Type type, Type baseType)
        {
            string kind = ObjectNames.NicifyVariableName(baseType.Name).Split(' ')[^1];
            string name = type.Name.EndsWith(kind) && type.Name.Length > kind.Length ? type.Name.Substring(0, type.Name.Length - kind.Length) : type.Name;
            return ObjectNames.NicifyVariableName(name);
        }

        /// <inheritdoc/>
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var root = EditorUi.Box("picker");
            EditorUi.Style(root);
            Separate(property);
            property = property.Copy();
            var pick = new Button { tooltip = "Choose what kind of thing this is." };
            pick.AddToClassList("picker__type");
            var label = new Label(property.displayName.StartsWith("Element ") ? "" : preferredLabel) { tooltip = property.tooltip };
            label.AddToClassList("picker__label");
            EditorUi.Show(label, label.text != "");
            var body = EditorUi.Box("picker__body");
            var marks = EditorUi.Box("picker__marks");
            root.Add(EditorUi.Box("picker__head", label, marks, pick));
            root.Add(body);

            var baseType = Element(fieldInfo.FieldType);
            pick.clicked += () =>
            {
                var now = property.managedReferenceValue?.GetType();
                var choices = PartPicker.For(baseType, property.serializedObject.targetObject).ToList();
                foreach (var choice in choices) choice.IsNow = choice.Type == now;
                PartPicker.Show(pick, choices.Prepend(new PartChoice { Name = "None", IsNow = now == null }), choice => Set(choice.Type));
            };
            root.TrackPropertyValue(property, _ => Rebuild());
            Rebuild();
            return root;

            void Set(Type type)
            {
                property.serializedObject.Update();
                if (property.managedReferenceValue?.GetType() == type) return;
                property.managedReferenceValue = type == null ? null : Activator.CreateInstance(type);
                property.serializedObject.ApplyModifiedProperties();
                Rebuild();
            }

            void Rebuild()
            {
                string name = property.managedReferenceFullTypename;
                if (body.userData as string == name + property.managedReferenceId) return;
                body.userData = name + property.managedReferenceId;
                body.Clear();
                var type = property.managedReferenceValue?.GetType();
                pick.text = type == null ? "Choose…" : NameOf(type, baseType);
                marks.Clear();
                if (PartLabels.Of(type) is { } part) { marks.Add(EditorUi.Badge(part)); marks.Add(EditorUi.Origin(type)); }
                pick.EnableInClassList("picker__type--none", type == null);
                foreach (var child in Children(property)) body.Add(EditorUi.Numbered(new PropertyField(child), PartLabels.Of(type, child.name)));
                body.style.display = body.childCount > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                body.Bind(property.serializedObject);
            }
        }

        /// <summary>The direct children of a property.</summary>
        public static System.Collections.Generic.IEnumerable<SerializedProperty> Children(SerializedProperty property)
        {
            var child = property.Copy();
            var end = property.GetEndProperty();
            for (bool enter = true; child.NextVisible(enter) && !SerializedProperty.EqualContents(child, end); enter = false) yield return child.Copy();
        }

        static Type Element(Type type) => type.IsArray ? type.GetElementType() : type.IsGenericType ? type.GetGenericArguments()[0] : type;

        // Unity's list repeats the last entry when one is added; as a reference, both would be the same object.
        static void Separate(SerializedProperty property)
        {
            int bracket = property.propertyPath.LastIndexOf(".Array.data[", StringComparison.Ordinal);
            // Only what is an entry of a list itself; in "moves.Array.data[2].does" the list holds something else.
            if (bracket < 0 || !property.propertyPath.EndsWith("]") || property.managedReferenceValue == null) return;
            var list = property.serializedObject.FindProperty(property.propertyPath.Substring(0, bracket));
            for (int i = 0; i < list.arraySize; i++)
            {
                var other = list.GetArrayElementAtIndex(i);
                if (other.propertyPath == property.propertyPath) return;
                if (other.managedReferenceId != property.managedReferenceId) continue;
                var copy = Activator.CreateInstance(property.managedReferenceValue.GetType());
                EditorJsonUtility.FromJsonOverwrite(EditorJsonUtility.ToJson(property.managedReferenceValue), copy);
                property.managedReferenceValue = copy;
                property.serializedObject.ApplyModifiedPropertiesWithoutUndo();
                return;
            }
        }
    }
}

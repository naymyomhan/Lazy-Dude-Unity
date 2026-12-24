using System;
using System.Linq;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.Abilities.EditorTools
{
    /// <summary>Chooses an attribute from the sets that the project's code has.</summary>
    [CustomPropertyDrawer(typeof(GameplayAttribute))]
    public class AttributeDrawer : PropertyDrawer
    {
        /// <summary>Every attribute set class.</summary>
        public static Type[] Sets => TypeCache.GetTypesDerivedFrom<AttributeSet>().Where(t => !t.IsAbstract).OrderBy(t => t.Name).ToArray();

        /// <summary>Whether the code has this attribute.</summary>
        public static bool Exists(GameplayAttribute attribute)
            => Sets.Any(s => s.Name == attribute.Set && AttributeSet.Fields(s).Any(f => f.Name == attribute.Field));

        /// <summary>The name to show.</summary>
        public static string Name(GameplayAttribute attribute) => attribute.IsValid ? ObjectNames.NicifyVariableName(attribute.Field) : "None";

        /// <inheritdoc/>
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var set = property.FindPropertyRelative("set");
            var field = property.FindPropertyRelative("field");
            var button = new Button();
            button.AddToClassList("tag-field__button");
            var row = new PickerRow(preferredLabel, button) { tooltip = property.tooltip };
            EditorUi.Style(row);
            button.clicked += () =>
            {
                var menu = new GenericMenu();
                menu.AddItem(new GUIContent("None"), !Current().IsValid, () => Set(default));
                var sets = Sets;
                if (sets.Length == 0) menu.AddDisabledItem(new GUIContent("No class derives from AttributeSet yet"));
                foreach (var type in sets)
                    foreach (var info in AttributeSet.Fields(type))
                    {
                        var choice = new GameplayAttribute(type.Name, info.Name);
                        menu.AddItem(new GUIContent($"{ObjectNames.NicifyVariableName(type.Name)}/{Name(choice)}"), Current() == choice, () => Set(choice));
                    }
                menu.DropDown(button.worldBound);
            };
            row.TrackPropertyValue(set, _ => Refresh());
            row.TrackPropertyValue(field, _ => Refresh());
            Refresh();
            return row;

            GameplayAttribute Current() => new GameplayAttribute(set.stringValue, field.stringValue);

            void Set(GameplayAttribute attribute)
            {
                (set.stringValue, field.stringValue) = (attribute.Set, attribute.Field);
                property.serializedObject.ApplyModifiedProperties();
                Refresh();
            }

            void Refresh()
            {
                var current = Current();
                bool missing = current.IsValid && !Exists(current);
                button.text = Name(current);
                button.tooltip = missing ? $"No attribute set has {current}. Was it renamed?" : current.ToString();
                button.EnableInClassList("tag-field__button--unknown", missing);
                button.EnableInClassList("tag-field__button--none", !current.IsValid);
            }
        }

        // A field without a value of its own, so that label and button line up with the other fields.
        class PickerRow : BaseField<string>
        {
            public PickerRow(string label, VisualElement input) : base(label, input) => AddToClassList(alignedFieldUssClassName);
        }
    }
}

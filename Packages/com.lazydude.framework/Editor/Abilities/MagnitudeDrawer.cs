using System.Collections.Generic;
using System.Linq;
using LazyDude.EditorTools;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace LazyDude.Abilities.EditorTools
{
    /// <summary>A number of an effect: where it comes from, and only the fields that this needs.</summary>
    [CustomPropertyDrawer(typeof(EffectMagnitude))]
    [NoAutoStaticsCleanup]
    public class MagnitudeDrawer : PropertyDrawer
    {
        static readonly Dictionary<MagnitudeSource, string[]> Fields = new Dictionary<MagnitudeSource, string[]>
        {
            [MagnitudeSource.Number] = new string[0],
            [MagnitudeSource.LevelCurve] = new[] { "curve" },
            [MagnitudeSource.Attribute] = new[] { "owner", "attribute", "coefficient", "offset", "snapshot" },
            [MagnitudeSource.SetByCaller] = new[] { "dataTag" },
            [MagnitudeSource.Calculation] = new[] { "calculation" },
        };

        /// <inheritdoc/>
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var root = new VisualElement();
            EditorUi.Style(root);
            var source = property.FindPropertyRelative("source");
            var kind = new PropertyField(source, preferredLabel) { tooltip = "Where the number comes from." };
            kind.AddToClassList("magnitude__source");
            var value = new PropertyField(property.FindPropertyRelative("value"), "");
            value.AddToClassList("magnitude__value");
            root.Add(EditorUi.Box("magnitude__head", kind, value));
            var all = Fields.Values.SelectMany(f => f).ToDictionary(name => name, name => new PropertyField(property.FindPropertyRelative(name)));
            foreach (var field in all.Values) { field.AddToClassList("magnitude__more"); root.Add(field); }
            kind.RegisterValueChangeCallback(_ => Refresh());
            Refresh();
            return root;

            void Refresh()
            {
                var shown = Fields[(MagnitudeSource)source.enumValueIndex];
                EditorUi.Show(value, source.enumValueIndex == (int)MagnitudeSource.Number);
                foreach (var pair in all) EditorUi.Show(pair.Value, shown.Contains(pair.Key));
            }
        }
    }

    /// <summary>One change of an attribute; the conditions are folded away.</summary>
    [CustomPropertyDrawer(typeof(EffectModifier))]
    public class ModifierDrawer : PropertyDrawer
    {
        /// <inheritdoc/>
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var root = new VisualElement();
            foreach (string name in new[] { "attribute", "operation", "magnitude" }) root.Add(new PropertyField(property.FindPropertyRelative(name)));
            var conditions = new Foldout { text = "Only counts when", value = false, viewDataKey = "lazydude-modifier-conditions" };
            conditions.Add(new PropertyField(property.FindPropertyRelative("targetTags")));
            conditions.Add(new PropertyField(property.FindPropertyRelative("sourceTags")));
            root.Add(conditions);
            return root;
        }
    }
}

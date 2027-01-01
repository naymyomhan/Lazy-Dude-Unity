using System.Collections.Generic;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace LazyDude.AI.EditorTools
{
    /// <summary>The senses of a kind of AI as cards, and how it becomes sure of somebody.</summary>
    [CustomEditor(typeof(SensesAsset))]
    class SensesAssetEditor : Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var asset = (SensesAsset)target;
            var root = new VisualElement();
            EditorUi.Style(root);
            root.Add(new SummaryBox(serializedObject, () => PerceptionEditor.Describe(asset.senses, asset.awareness), () => { var found = new List<string>(); asset.Validate(found); return found; }));
            root.Add(EditorUi.Section("Senses", new CardList(serializedObject.FindProperty(nameof(SensesAsset.senses)), "Sense", typeof(PerceptionSense))));
            root.Add(Awareness(serializedObject));
            return root;
        }

        /// <summary>The settings of the meter; only the switch while it is off.</summary>
        internal static VisualElement Awareness(SerializedObject owner)
        {
            var rest = new VisualElement();
            foreach (var field in new[] { nameof(AwarenessSettings.suspicious), nameof(AwarenessSettings.search), nameof(AwarenessSettings.hold), nameof(AwarenessSettings.drain), nameof(AwarenessSettings.onGuardTime), nameof(AwarenessSettings.onGuardPace) })
                rest.Add(EditorUi.Field(owner, $"awareness.{field}"));
            var gradual = owner.FindProperty($"awareness.{nameof(AwarenessSettings.gradual)}");
            void Show(SerializedProperty property) => rest.style.display = property.boolValue ? DisplayStyle.Flex : DisplayStyle.None;
            Show(gradual);
            rest.TrackPropertyValue(gradual, Show);
            return EditorUi.Section("Awareness", EditorUi.Field(owner, $"awareness.{nameof(AwarenessSettings.gradual)}"), rest);
        }
    }
}

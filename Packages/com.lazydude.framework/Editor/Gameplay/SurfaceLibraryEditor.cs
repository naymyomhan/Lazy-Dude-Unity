using System.Collections.Generic;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace LazyDude.Gameplay.EditorTools
{
    /// <summary>The surfaces as cards.</summary>
    [CustomEditor(typeof(SurfaceLibrary))]
    class SurfaceLibraryEditor : Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement();
            EditorUi.Style(root);
            var library = (SurfaceLibrary)target;
            root.Add(new SummaryBox(serializedObject, () => "A collider is made of what its physics material says, a terrain of the layer painted there. A Surface Override component on an object goes first.",
                () => { var problems = new List<string>(); library.Validate(problems); return problems; }));
            root.Add(new CardList(serializedObject.FindProperty("entries"), "Surface", null, entry => EditorUi.Box("cue",
                new PropertyField(entry.FindPropertyRelative("tag"), "Surface"), new PropertyField(entry.FindPropertyRelative("materials"), "Physics Materials"), new PropertyField(entry.FindPropertyRelative("terrainLayers")))));
            root.Add(EditorUi.Section("Everything Else", EditorUi.Field(serializedObject, "fallback", "Is Made Of"), EditorUi.Field(serializedObject, "groundLayers")));
            return root;
        }
    }
}

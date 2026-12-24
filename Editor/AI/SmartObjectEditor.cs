using System.Collections.Generic;
using System.Linq;
using LazyDude.Animation;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.AI.EditorTools
{
    /// <summary>A smart object with its places, which can be moved and turned in the Scene view.</summary>
    [CustomEditor(typeof(SmartObject))]
    class SmartObjectEditor : Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var thing = (SmartObject)target;
            var root = new VisualElement();
            EditorUi.Style(root);
            root.Add(new SummaryBox(serializedObject, () => Describe(thing), () => { var found = new List<string>(); thing.Validate(found); return found; }));
            root.Add(EditorUi.Section("What and for Whom", EditorUi.Field(serializedObject, "activities"), EditorUi.Field(serializedObject, "users")));
            root.Add(EditorUi.Section("Places", EditorUi.Hint("Move and turn them in the Scene view."), new CardList(serializedObject.FindProperty("slots"), "Place", null, slot =>
                EditorUi.Box("", new PropertyField(slot.FindPropertyRelative("position")), new PropertyField(slot.FindPropertyRelative("yaw"), "Looks Towards")))));

            var section = new VisualElement();
            var use = EditorUi.Section("Use", EditorUi.Field(serializedObject, "montage"), section, EditorUi.Field(serializedObject, "seconds"), EditorUi.Field(serializedObject, "cooldown"));
            root.Add(use);
            root.Add(EditorUi.Section("Events", EditorUi.Field(serializedObject, "onUseStarted"), EditorUi.Field(serializedObject, "onUseEnded")));
            ShowSections();
            use.TrackPropertyValue(serializedObject.FindProperty("montage"), _ => ShowSections());
            return root;

            // The names come from the montage, so none has to be typed.
            void ShowSections()
            {
                section.Clear();
                var montage = (MontageAsset)serializedObject.FindProperty("montage").objectReferenceValue;
                EditorUi.Show(section, montage);
                if (!montage) return;
                var property = serializedObject.FindProperty("section");
                var names = montage.sections.Select(s => s.name).Prepend("").ToList();
                if (!names.Contains(property.stringValue)) names.Add(property.stringValue);
                var pick = new PopupField<string>("Starts With", names, property.stringValue, Shown, Shown);
                pick.AddToClassList(BaseField<string>.alignedFieldUssClassName);
                pick.RegisterValueChangedCallback(e => { property.stringValue = e.newValue; serializedObject.ApplyModifiedProperties(); });
                pick.TrackPropertyValue(property, p => pick.SetValueWithoutNotify(p.stringValue));
                section.Add(pick);
            }

            static string Shown(string name) => name == "" ? "First Section" : name;
        }

        static string Describe(SmartObject thing)
        {
            string what = thing.Activities.IsEmpty ? "Something" : string.Join(", ", thing.Activities.Select(t => t.ShortName));
            return $"{what} for {thing.Slots.Count} at a time{(thing.Montage ? $", with {thing.Montage.name}" : "")}.";
        }

        void OnSceneGUI()
        {
            var thing = (SmartObject)target;
            for (int i = 0; i < thing.Slots.Count; i++)
            {
                Vector3 at = thing.SlotPosition(i);
                var facing = Quaternion.Euler(0f, thing.SlotYaw(i), 0f);
                Handles.Label(at + Vector3.up * 0.3f, $"Place {i + 1}");
                EditorGUI.BeginChangeCheck();
                Vector3 moved = Handles.PositionHandle(at, facing);
                Handles.color = Handles.yAxisColor;
                var turned = Handles.Disc(facing, at, Vector3.up, 0.6f, false, EditorSnapSettings.rotate);
                if (!EditorGUI.EndChangeCheck()) continue;
                Undo.RecordObject(thing, "Move Place");
                thing.Slots[i].position = thing.transform.InverseTransformPoint(moved);
                thing.Slots[i].yaw = LazyMath.NormalizeAngle(turned.eulerAngles.y - thing.transform.eulerAngles.y);
                PrefabUtility.RecordPrefabInstancePropertyModifications(thing);
            }
        }
    }
}

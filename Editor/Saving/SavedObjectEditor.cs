using System.Linq;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.Saving.EditorTools
{
    [CustomEditor(typeof(SavedObject))]
    class SavedObjectEditor : Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var item = (SavedObject)target;
            var root = new VisualElement();
            EditorUi.Style(root);
            root.Add(new SummaryBox(serializedObject, () => Describe(item), () => Enumerable.Empty<string>()));
            root.Add(EditorUi.Section("Behaviour", EditorUi.Field(serializedObject, "staysGone")));
            if (EditorUtility.IsPersistent(item)) { root.Add(EditorUi.Hint("Each copy in a scene gets an identity of its own.")); return root; }

            var identity = EditorUi.Text(item.Id == "" ? "Given when the scene is saved" : item.Id, "tool__hint");
            identity.selection.isSelectable = true;
            var fresh = EditorUi.Button("New Identity", "Save games then no longer know this object.", () => { SavedObjectIds.Give(item); identity.text = item.Id; });
            fresh.SetEnabled(!Application.isPlaying);
            root.Add(EditorUi.Section("Identity", identity, EditorUi.Row(fresh)));
            return root;
        }

        static string Describe(SavedObject item)
        {
            var parts = item.GetComponentsInChildren<ISaved>(true).Where(p => ((Component)p).GetComponentInParent<SavedObject>(true) == item).Select(p => ObjectNames.NicifyVariableName(p.SaveKey)).ToList();
            return "Remembers whether it is there and active" + (parts.Count == 0 ? ". Add components that are saved, such as Saved Transform, for more." : $", and: {string.Join(", ", parts)}.");
        }
    }
}

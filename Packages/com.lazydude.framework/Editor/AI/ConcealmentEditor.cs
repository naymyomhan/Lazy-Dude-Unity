using LazyDude.EditorTools;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.AI.EditorTools
{
    /// <summary>A box to hide in, whose sides can be dragged in the Scene view.</summary>
    [CustomEditor(typeof(Concealment)), CanEditMultipleObjects]
    class ConcealmentEditor : Editor
    {
        readonly BoxBoundsHandle box = new BoxBoundsHandle();

        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement();
            EditorUi.Style(root);
            root.Add(EditorUi.Hint("Drag the sides of the box in the Scene view. It only says that there is something to hide in; what hides somebody there is up to the game."));
            root.Add(EditorUi.Field(serializedObject, "size"));
            root.Add(EditorUi.Field(serializedObject, "amount"));
            return root;
        }

        void OnSceneGUI()
        {
            var place = (Concealment)target;
            using (new Handles.DrawingScope(new Color(0.3f, 0.85f, 0.45f), Matrix4x4.TRS(place.transform.position, place.transform.rotation, Vector3.one)))
            {
                box.center = Vector3.up * (place.Size.y * 0.5f);
                box.size = place.Size;
                EditorGUI.BeginChangeCheck();
                box.DrawHandle();
                if (!EditorGUI.EndChangeCheck()) return;
            }
            Undo.RecordObjects(new Object[] { place, place.transform }, "Size of Concealment");
            // The side that was dragged moves, the other one stays: the box stands on its object, so the object goes along.
            place.transform.position += place.transform.rotation * (box.center - Vector3.up * (box.size.y * 0.5f));
            place.Size = box.size;
        }
    }
}

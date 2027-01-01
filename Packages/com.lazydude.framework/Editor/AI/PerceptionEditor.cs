using System.Collections.Generic;
using System.Linq;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.AI.EditorTools
{
    /// <summary>The senses as cards, and their reach in the Scene view while the character is selected.</summary>
    [CustomEditor(typeof(Perception))]
    class PerceptionEditor : Editor
    {
        static readonly Color Sees = new Color(0.4f, 0.9f, 0.5f), StillSees = new Color(1f, 0.6f, 0.3f), Close = new Color(0.5f, 0.75f, 1f);

        public override VisualElement CreateInspectorGUI()
        {
            var perception = (Perception)target;
            var root = new VisualElement();
            EditorUi.Style(root);
            root.Add(new SummaryBox(serializedObject, () => Describe(perception), () => { var found = new List<string>(); perception.Validate(found); return found; }));
            if (perception.Asset)
            {
                var asset = new ObjectField("Senses") { value = perception.Asset, objectType = typeof(SensesAsset) };
                asset.SetEnabled(false);
                var open = new Button(() => Selection.activeObject = perception.Asset) { text = "Open" };
                root.Add(EditorUi.Section("Senses", EditorUi.Hint("They are an asset, which the script that controls this character names. Other characters may share it."), asset, open));
            }
            else
            {
                root.Add(EditorUi.Section("Senses", new CardList(serializedObject.FindProperty("senses"), "Sense", typeof(PerceptionSense))));
                root.Add(SensesAssetEditor.Awareness(serializedObject));
            }
            root.Add(EditorUi.Section("Whom It Notices", EditorUi.Hint("Only characters that carry a Perception Target."), EditorUi.Field(serializedObject, "whom", "Only With Tags")));
            root.Add(EditorUi.Section("Body", EditorUi.Field(serializedObject, "center"), EditorUi.Field(serializedObject, "eyes"), EditorUi.Field(serializedObject, "walls")));
            root.Add(EditorUi.Section("Timing", EditorUi.Field(serializedObject, "automatic"), EditorUi.Field(serializedObject, "interval")));
            return root;
        }

        static string Describe(Perception perception) => Describe(perception.Senses, perception.Awareness);

        internal static string Describe(IEnumerable<PerceptionSense> all, AwarenessSettings awareness)
        {
            var senses = all.Where(s => s != null).ToList();
            if (senses.Count == 0) return "Notices nobody.";
            string text = string.Join(", ", senses.Select(s => s.Describe()));
            float least = senses.Min(s => s.memory), most = senses.Max(s => s.memory);
            return $"{char.ToUpperInvariant(text[0])}{text.Substring(1)}. Remembers for {(least == most ? $"{most:0.#}" : $"{least:0.#} to {most:0.#}")} s.{(awareness.gradual ? " Becomes sure of somebody little by little." : "")}";
        }

        void OnSceneGUI()
        {
            var perception = (Perception)target;
            foreach (var sense in perception.Senses)
            {
                if (sense is SightSense sight)
                {
                    Vector3 tip = perception.EyePosition - perception.transform.forward * sight.backwardOffset;
                    var edge = sight.Outline(perception);
                    Handles.color = new Color(Sees.r, Sees.g, Sees.b, 0.07f);
                    for (int i = 2; i < edge.Length - 1; i++) Handles.DrawAAConvexPolygon(edge[0], edge[i - 1], edge[i]);
                    Handles.color = Sees;
                    Handles.DrawPolyLine(edge);
                    Cone(tip, perception.transform, sight.halfAngle, sight.loseRadius + sight.backwardOffset, StillSees);
                }
                else if (sense is ProximitySense near)
                {
                    Handles.color = Close;
                    Handles.DrawWireDisc(perception.Center, Vector3.up, near.radius);
                }
            }
            Handles.color = Sees;
            Handles.DrawWireDisc(perception.EyePosition, perception.transform.forward, 0.08f, 2f);
        }

        static void Cone(Vector3 tip, Transform body, float halfAngle, float range, Color color)
        {
            Vector3 from = Quaternion.AngleAxis(-halfAngle, Vector3.up) * body.forward, to = Quaternion.AngleAxis(halfAngle, Vector3.up) * body.forward;
            Handles.color = color;
            Handles.DrawWireArc(tip, Vector3.up, from, halfAngle * 2f, range);
            if (halfAngle >= 180f) return;
            Handles.DrawLine(tip, tip + from * range);
            Handles.DrawLine(tip, tip + to * range);
        }
    }
}

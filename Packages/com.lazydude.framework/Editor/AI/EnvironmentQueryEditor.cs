using System.Collections.Generic;
using System.Linq;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.AI.EditorTools
{
    /// <summary>A query as a sentence, the points it makes and its tests as cards.</summary>
    [CustomEditor(typeof(EnvironmentQuery))]
    class EnvironmentQueryEditor : Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var query = (EnvironmentQuery)target;
            var root = new VisualElement();
            EditorUi.Style(root);
            root.Add(new SummaryBox(serializedObject, () => Describe(query), () => { var found = new List<string>(); query.Validate(found); return found; }));
            root.Add(EditorUi.Section("Points", EditorUi.Field(serializedObject, nameof(EnvironmentQuery.points), "Kind")));
            root.Add(EditorUi.Section("Tests", EditorUi.Hint("A test rules a point out, or gives it a score. Weight says how much its score counts."),
                new CardList(serializedObject.FindProperty(nameof(EnvironmentQuery.tests)), "Test", typeof(QueryTest))));
            root.Add(EditorUi.Section("Choice", EditorUi.Field(serializedObject, nameof(EnvironmentQuery.choice), "Share of the Best")));
            var preview = EditorUi.Button("Show in the Scene", "Puts a preview into the Scene view that shows every point with its score. It is not saved with the scene.", () => Preview(query));
            preview.AddToClassList("tool__main-button");
            root.Add(preview);
            return root;
        }

        static string Describe(EnvironmentQuery query)
        {
            if (query.points == null) return "Makes no points.";
            string points = query.points.Describe();
            var tests = query.tests.Where(t => t != null).Select(t => SubclassPicker.NameOf(t.GetType(), typeof(QueryTest)).ToLowerInvariant()).ToList();
            return $"{char.ToUpperInvariant(points[0])}{points.Substring(1)}. {(tests.Count == 0 ? "No tests: the first point is taken." : $"Judged by {string.Join(", ", tests)}.")}";
        }

        static void Preview(EnvironmentQuery query)
        {
            var shown = FindObjectsByType<EnvironmentQueryPreview>().FirstOrDefault(p => p.Query == query);
            if (!shown)
            {
                var self = new GameObject($"Preview of {query.name}") { hideFlags = HideFlags.DontSave };
                var target = new GameObject("Target") { hideFlags = HideFlags.DontSave };
                self.transform.position = Ground(Vector3.zero);
                target.transform.SetParent(self.transform);
                target.transform.position = Ground(Vector3.forward * 5f);
                shown = self.AddComponent<EnvironmentQueryPreview>();
                (shown.Query, shown.Target) = (query, target.transform);
            }
            Selection.activeGameObject = shown.gameObject;
            var view = SceneView.lastActiveSceneView;
            if (view) view.drawGizmos = true;
            SceneView.FrameLastActiveSceneView();
        }

        // Where the Scene view looks, on the ground.
        static Vector3 Ground(Vector3 offset)
        {
            var at = (SceneView.lastActiveSceneView ? SceneView.lastActiveSceneView.pivot : Vector3.zero) + offset;
            return Physics.Raycast(at + Vector3.up * 50f, Vector3.down, out var hit, 200f, ~0, QueryTriggerInteraction.Ignore) ? hit.point : at;
        }
    }

    /// <summary>What the query finds from here, and the query itself to try other values.</summary>
    [CustomEditor(typeof(EnvironmentQueryPreview))]
    class EnvironmentQueryPreviewEditor : Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var preview = (EnvironmentQueryPreview)target;
            var root = new VisualElement();
            EditorUi.Style(root);
            var result = new Label();
            root.Add(EditorUi.Box("summary", result));
            root.Add(EditorUi.Field(serializedObject, "query"));
            root.Add(EditorUi.Field(serializedObject, "target"));
            root.Add(EditorUi.Field(serializedObject, "showFailed"));
            var asset = new VisualElement();
            root.Add(asset);
            Show();
            root.TrackPropertyValue(serializedObject.FindProperty("query"), _ => Show());
            root.schedule.Execute(() => result.text = Result(preview)).Every(200);
            return root;

            void Show()
            {
                asset.Clear();
                if (preview.Query) asset.Add(new InspectorElement(preview.Query));
            }
        }

        static string Result(EnvironmentQueryPreview preview)
        {
            if (!preview) return "";
            if (!preview.Query) return "Choose a query.";
            preview.Look();   // the Scene view may be closed
            var points = preview.Points;
            int good = points.Count(p => p.IsGood);
            string text = $"{good} of {points.Count} points are good. {(good > 0 ? $"The best scores {points[0].Score:0.00}. " : "")}The search takes {preview.Milliseconds:0.00} ms.";
            var failed = points.Where(p => !p.IsGood).GroupBy(p => p.FailedBy).OrderByDescending(g => g.Count())
                .Select(g => $"{SubclassPicker.NameOf(g.Key.GetType(), typeof(QueryTest)).ToLowerInvariant()} {g.Count()}").ToList();
            return failed.Count > 0 ? $"{text}\nRuled out by {string.Join(", ", failed)}." : text;
        }
    }
}

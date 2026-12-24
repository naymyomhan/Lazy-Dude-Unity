using System.Collections.Generic;
using System.Linq;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.Animation.EditorTools
{
    /// <summary>Builds the ragdoll with one button, and lets it fall in Play Mode to try it.</summary>
    [CustomEditor(typeof(Ragdoll))]
    class RagdollEditor : Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var ragdoll = (Ragdoll)target;
            var root = new VisualElement();
            EditorUi.Style(root);
            bool isAsset = EditorUtility.IsPersistent(ragdoll);
            root.Add(new SummaryBox(serializedObject, () => Describe(ragdoll), () => Problems(ragdoll)));

            float kilos = Weight(ragdoll) is var now && now > 0f ? now : 75f;
            var build = EditorUi.Button(ragdoll.Hips ? "Build Again" : "Build", "Makes bodies, colliders and joints for the bones of the Humanoid.", () => { RagdollBuilder.Build(ragdoll, kilos); ActiveEditorTracker.sharedTracker.ForceRebuild(); });
            var remove = EditorUi.Button("Remove", "Takes bodies, colliders and joints away.", () => { RagdollBuilder.Remove(ragdoll); ActiveEditorTracker.sharedTracker.ForceRebuild(); });
            var body = EditorUi.Section("Body", EditorUi.Number("Weight (kg)", kilos, value => kilos = Mathf.Max(value, 1f)), EditorUi.Row(build, remove));
            if (isAsset) body.Add(EditorUi.Hint("Open the prefab to build it."));
            body.SetEnabled(!isAsset && !Application.isPlaying && RagdollBuilder.Problem(ragdoll) == null);
            root.Add(body);
            root.Add(EditorUi.Section("Behaviour", EditorUi.Field(serializedObject, "blendBack"), EditorUi.Field(serializedObject, "freezeAtRest")));

            var push = EditorUi.Button("Fall", "Lets go of the body with a push from the front.", () => ragdoll.Fall(ragdoll.transform.forward * -60f, ragdoll.transform.position + Vector3.up * 1.3f));
            var up = EditorUi.Button("Get Up", "Gives it back to the Animator where it lies.", () => ragdoll.GetUp(~0, pose => ragdoll.transform.root.SetPositionAndRotation(pose.position, pose.rotation)));
            var trial = EditorUi.Section("Try It", EditorUi.Row(push, up));
            if (!Application.isPlaying) trial.Add(EditorUi.Hint("In Play Mode."));
            trial.SetEnabled(Application.isPlaying);
            root.Add(trial);
            return root;
        }

        static float Weight(Ragdoll ragdoll) => ragdoll.Hips ? ragdoll.Hips.GetComponentsInChildren<Rigidbody>(true).Sum(b => b.mass) : 0f;

        static string Describe(Ragdoll ragdoll) => ragdoll.Hips
            ? $"{ragdoll.Hips.GetComponentsInChildren<Rigidbody>(true).Length} bodies with {Weight(ragdoll):0.#} kg in all. Call Fall to let go and GetUp to take over again."
            : "Lets a character fall by physics and get up again.";

        static IEnumerable<string> Problems(Ragdoll ragdoll)
        {
            if (RagdollBuilder.Problem(ragdoll) is { } problem) return new[] { problem };
            var found = new List<string>();
            ragdoll.Validate(found);
            return found;
        }
    }
}

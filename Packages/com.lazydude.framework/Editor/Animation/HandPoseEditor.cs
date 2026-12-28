using System.Collections.Generic;
using System.Linq;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.Animation.EditorTools
{
    /// <summary>Shows the hand while its fingers are bent with sliders, and takes a pose from a clip that has a good one.</summary>
    [CustomEditor(typeof(HandPose))]
    class HandPoseEditor : Editor
    {
        static readonly string[] Fingers = { nameof(HandPose.thumb), nameof(HandPose.index), nameof(HandPose.middle), nameof(HandPose.ring), nameof(HandPose.little) };

        HandPosePreview preview;
        AnimationClip clip;
        bool fromRight = true;
        float time;

        HandPose Pose => (HandPose)target;

        void OnDisable() => preview?.Dispose();

        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement();
            EditorUi.Style(root);
            root.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>(AnimationFrame.StylePath));
            root.Add(new SummaryBox(serializedObject, () => "The fingers of one hand. It fits the left and the right hand of every Humanoid. Hand Poses puts it on a character, a Hand Pose window for a part of a montage.", Problems));

            preview = new HandPosePreview();
            preview.style.height = 280f;
            root.Add(EditorUi.Box("section", preview, EditorUi.Field(serializedObject, nameof(HandPose.previewCharacter), "Character"),
                EditorUi.Field(serializedObject, nameof(HandPose.previewItem), "Item"), EditorUi.Field(serializedObject, nameof(HandPose.previewSocket), "Socket")));
            root.Add(EditorUi.Section("Fingers: 1 is closed, -1 is stretched", Fingers.Select(FingerFields).ToArray()));
            root.Add(ClipFields());
            root.TrackSerializedObjectValue(serializedObject, _ => Show());
            Show();
            return root;
        }

        IEnumerable<string> Problems()
        {
            var character = HandPosePreview.CharacterOf(Pose);
            if (!character) yield return "Character: choose a Humanoid for the picture.";
            else if (HandPoses.AvatarProblem(character.GetComponentInChildren<Animator>(true)) is { } problem) yield return problem;
            if (Pose.previewItem && character && !character.GetComponentsInChildren<Transform>(true).Any(t => t.name == Pose.previewSocket))
                yield return $"Socket: the character in the picture has no object '{Pose.previewSocket}', so the item is not shown.";
        }

        // One slider for all three joints, and each of them below.
        VisualElement FingerFields(string name)
        {
            var finger = serializedObject.FindProperty(name);
            var joints = new[] { nameof(HandPose.Finger.knuckle), nameof(HandPose.Finger.middle), nameof(HandPose.Finger.tip) }.Select(j => finger.FindPropertyRelative(j)).ToArray();
            float Bend() => joints.Average(j => j.floatValue);
            var all = new Slider(finger.displayName, -1f, 1f) { value = Bend(), showInputField = true, tooltip = "Bends all three joints by the same amount." };
            all.AddToClassList(Slider.alignedFieldUssClassName);
            all.RegisterValueChangedCallback(e =>
            {
                float by = e.newValue - Bend();
                if (Mathf.Abs(by) < 1e-4f) return;
                foreach (var joint in joints) joint.floatValue = Mathf.Clamp(joint.floatValue + by, -HandPose.Most, HandPose.Most);
                serializedObject.ApplyModifiedProperties();
            });
            all.TrackPropertyValue(finger, _ => all.SetValueWithoutNotify(Bend()));
            var each = new Foldout { text = "Joints", value = false, viewDataKey = "lazydude-hand-pose-" + name };
            foreach (var joint in joints.Append(finger.FindPropertyRelative(nameof(HandPose.Finger.spread)))) each.Add(new PropertyField(joint));
            return EditorUi.Box("", all, each);
        }

        VisualElement ClipFields()
        {
            var clipField = new ObjectField("Clip") { objectType = typeof(AnimationClip), value = clip };
            var handField = new DropdownField("Hand", new List<string> { "Left", "Right" }, fromRight ? 1 : 0);
            var timeField = new Slider("Time", 0f, 1f) { showInputField = true, value = time };
            var hint = EditorUi.Hint("");
            var take = EditorUi.Button("Take", "Writes the fingers that the picture shows into the pose.", () =>
            {
                if (!HandPoseClips.Read(clip, fromRight, time, out var muscles)) return;
                Undo.RecordObject(Pose, "Take Hand Pose");
                Pose.Write(muscles);
                EditorUtility.SetDirty(Pose);
                clipField.value = null;
            });
            clipField.RegisterValueChangedCallback(e => { clip = (AnimationClip)e.newValue; Changed(); });
            handField.RegisterValueChangedCallback(_ => { fromRight = handField.index == 1; Changed(); });
            timeField.RegisterValueChangedCallback(e => { time = e.newValue; Changed(); });
            Changed();
            return EditorUi.Section("Take It From a Clip", clipField, handField, timeField, hint, take);

            void Changed()
            {
                if (clip) timeField.highValue = clip.length;
                bool has = HandPoseClips.Read(clip, fromRight, time, out var muscles);
                hint.text = !clip ? "Choose a clip whose fingers are right at some moment." : has ? "The picture shows the clip until you take it." : "The clip has no fingers.";
                take.SetEnabled(has);
                Show(has ? muscles : null);
            }
        }

        void Show(float[] muscles = null)
        {
            if (muscles == null) Pose.Read(muscles = new float[HandPose.Muscles]);
            preview.Show(Pose, muscles);
        }
    }

    /// <summary>Fingers of a Humanoid clip.</summary>
    static class HandPoseClips
    {
        static readonly string[] Names = { "Thumb", "Index", "Middle", "Ring", "Little" }, Moves = { "1 Stretched", "Spread", "2 Stretched", "3 Stretched" };

        /// <summary>The muscles of a hand at a moment, in the order of <see cref="HandPose"/>. False when the clip has none.</summary>
        public static bool Read(AnimationClip clip, bool right, float time, out float[] muscles)
        {
            muscles = new float[HandPose.Muscles];
            bool any = false;
            if (!clip) return false;
            for (int i = 0; i < muscles.Length; i++)
            {
                var curve = AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), $"{(right ? "Right" : "Left")}Hand.{Names[i / 4]}.{Moves[i % 4]}"));
                if (curve == null) continue;
                muscles[i] = curve.Evaluate(time);
                any = true;
            }
            return any;
        }
    }

    /// <summary>One hand of a character, close up.</summary>
    class HandPosePreview : PreviewStage
    {
        GameObject prefab, itemPrefab, character, item;
        string socket;
        Animator animator;
        HumanPoseHandler handler;
        HumanPose body;
        float[] shown;
        bool left;

        public HandPosePreview() : base(200f, 0.55f)
        {
            var hand = new Toggle { text = "Left Hand" };
            hand.RegisterValueChangedCallback(e => { left = e.newValue; Bend(); });
            Bar.Insert(0, hand);
            LooksAt = () =>
            {
                var wrist = animator.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                var middle = animator.GetBoneTransform(left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
                return middle ? middle.position : wrist.position;
            };
        }

        public static GameObject CharacterOf(HandPose pose)
            => pose.previewCharacter ? pose.previewCharacter : AssetDatabase.FindAssets("t:" + nameof(AnimationDatabase)).Select(g => AssetDatabase.LoadAssetAtPath<AnimationDatabase>(AssetDatabase.GUIDToAssetPath(g)).import.character).FirstOrDefault(c => c);

        public void Show(HandPose pose, float[] muscles)
        {
            shown = muscles;
            Set(CharacterOf(pose), pose.previewItem, pose.previewSocket);
            Bend();
        }

        void Set(GameObject who, GameObject what, string where)
        {
            if (IsOpen && (who, what, where) == (prefab, itemPrefab, socket)) return;
            Dispose();
            (prefab, itemPrefab, socket) = (who, what, where);
            if (!who || !(who.GetComponentInChildren<Animator>() is { isHuman: true })) return;
            character = Add(who);
            animator = character.GetComponentInChildren<Animator>();
            handler = new HumanPoseHandler(animator.avatar, animator.transform);
            handler.GetHumanPose(ref body);
            var place = what ? character.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == where) : null;
            if (!place) return;
            item = Add(what);
            item.transform.SetParent(place, false);
            item.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        }

        void Bend()
        {
            if (handler == null) return;
            for (int i = 0; i < shown.Length; i++)
                body.muscles[FirstMuscle(false) + i] = body.muscles[FirstMuscle(true) + i] = shown[i];
            handler.SetHumanPose(ref body);
            Refresh();
        }

        // Unity lists the muscles of a hand in the order of HandPose too.
        static int FirstMuscle(bool right) => HumanTrait.MuscleFromBone((int)(right ? HumanBodyBones.RightThumbProximal : HumanBodyBones.LeftThumbProximal), 2);

        public override void Dispose()
        {
            handler?.Dispose();
            handler = null;
            if (item) Object.DestroyImmediate(item);
            if (character) Object.DestroyImmediate(character);
            base.Dispose();
        }
    }
}

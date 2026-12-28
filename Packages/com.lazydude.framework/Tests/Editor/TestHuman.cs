using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace LazyDude.Tests
{
    /// <summary>A Humanoid of bare bones, 1.7 m tall, in a T-pose; and the calls that Unity makes only while it plays.</summary>
    [NoAutoStaticsCleanup]
    static class TestHuman
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        public static object Call(this Component component, string method, params object[] arguments)
            => component.GetType().GetMethod(method, Any).Invoke(component, arguments);

        public static T Wake<T>(this T component) where T : Component { component.Call("Awake"); return component; }

        const float Leg = 0.9f;

        static readonly (string bone, string parent, Vector3 place)[] Bones =
        {
            ("Hips", "Body", new Vector3(0f, 0.95f, 0f)), ("Spine", "Hips", new Vector3(0f, 1.05f, 0f)), ("Chest", "Spine", new Vector3(0f, 1.2f, 0f)), ("Neck", "Chest", new Vector3(0f, 1.45f, 0f)), ("Head", "Neck", new Vector3(0f, 1.55f, 0f)),
            ("LeftUpperLeg", "Hips", new Vector3(-0.1f, 0.9f, 0f)), ("LeftLowerLeg", "LeftUpperLeg", new Vector3(-0.1f, 0.5f, 0f)), ("LeftFoot", "LeftLowerLeg", new Vector3(-0.1f, 0.08f, 0f)),
            ("RightUpperLeg", "Hips", new Vector3(0.1f, 0.9f, 0f)), ("RightLowerLeg", "RightUpperLeg", new Vector3(0.1f, 0.5f, 0f)), ("RightFoot", "RightLowerLeg", new Vector3(0.1f, 0.08f, 0f)),
            ("LeftUpperArm", "Chest", new Vector3(-0.18f, 1.4f, 0f)), ("LeftLowerArm", "LeftUpperArm", new Vector3(-0.45f, 1.4f, 0f)), ("LeftHand", "LeftLowerArm", new Vector3(-0.7f, 1.4f, 0f)),
            ("RightUpperArm", "Chest", new Vector3(0.18f, 1.4f, 0f)), ("RightLowerArm", "RightUpperArm", new Vector3(0.45f, 1.4f, 0f)), ("RightHand", "RightLowerArm", new Vector3(0.7f, 1.4f, 0f)),
        };

        static readonly (string bone, string parent, Vector3 place)[] Toes =
        {
            ("LeftToes", "LeftFoot", new Vector3(-0.1f, 0.02f, 0.13f)), ("RightToes", "RightFoot", new Vector3(0.1f, 0.02f, 0.13f)),
        };

        // Four fingers and a thumb: the hand of a T-pose has its palm down.
        static IEnumerable<(string bone, string parent, Vector3 place)> Fingers()
        {
            foreach (var (side, to) in new[] { ("Left", -1f), ("Right", 1f) })
                foreach (var (finger, ahead) in new[] { ("Thumb", 0.05f), ("Index", 0.03f), ("Middle", 0.01f), ("Ring", -0.01f), ("Little", -0.03f) })
                {
                    string parent = side + "Hand";
                    foreach (var (part, along) in new[] { ("Proximal", 0.09f), ("Intermediate", 0.125f), ("Distal", 0.15f) })
                    {
                        string bone = $"{side} {finger} {part}";
                        yield return (bone, parent, new Vector3(to * (0.7f + along), 1.4f, ahead));
                        parent = bone;
                    }
                }
        }

        /// <param name="lying">Like a model from a file with another up axis: the avatar has the turn in the root, the model in the object below it.</param>
        /// <param name="legs">How long the legs are, 1 is usual.</param>
        /// <param name="toes">With bones for the toes, as the import of clips needs them.</param>
        /// <param name="fingers">With bones for the fingers.</param>
        public static Animator Make(List<Object> made, bool lying = false, float legs = 1f, bool toes = false, bool fingers = false)
        {
            var body = new GameObject("Body");
            made.Add(body);
            var file = new GameObject("File").transform;
            file.SetParent(body.transform, false);
            var turn = Quaternion.Euler(-90f, 0f, 0f);
            if (lying) body.transform.rotation = turn;
            var all = new Dictionary<string, Transform> { ["Body"] = body.transform };
            var bones = Bones.Concat(toes ? Toes : Enumerable.Empty<(string bone, string parent, Vector3 place)>()).Concat(fingers ? Fingers() : Enumerable.Empty<(string bone, string parent, Vector3 place)>()).ToArray();
            foreach (var (bone, parent, place) in bones)
            {
                var made1 = new GameObject(bone).transform;
                made1.SetParent(parent == "Body" ? file : all[parent], false);
                made1.SetPositionAndRotation(new Vector3(place.x, place.y < Leg ? place.y * legs : place.y + Leg * (legs - 1f), place.z), Quaternion.identity);
                all.Add(bone, made1);
            }
            var avatar = AvatarBuilder.BuildHumanAvatar(body, new HumanDescription
            {
                human = bones.Select(b => new HumanBone { boneName = b.bone, humanName = b.bone, limit = new HumanLimit { useDefaultValues = true } }).ToArray(),
                skeleton = all.Values.Append(file).Select(t => new SkeletonBone { name = t.name, position = t.localPosition, rotation = t.localRotation, scale = Vector3.one }).ToArray(),
                upperArmTwist = 0.5f, lowerArmTwist = 0.5f, upperLegTwist = 0.5f, lowerLegTwist = 0.5f, armStretch = 0.05f, legStretch = 0.05f,
            });
            made.Add(avatar);
            if (lying) (body.transform.rotation, file.localRotation) = (Quaternion.identity, turn);
            var animator = body.AddComponent<Animator>();
            animator.avatar = avatar;
            return animator;
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;

namespace LazyDude.Animation.EditorTools
{
    /// <summary>Gives a Humanoid the bodies, colliders and joints of a <see cref="Ragdoll"/>.</summary>
    [NoAutoStaticsCleanup]
    public static class RagdollBuilder
    {
        enum Shape { Box, Ball, Limb }

        // Share of the weight; how far the joint bends (min and max around its hinge), swings to the side and twists; and
        // how thick a limb is for its length. The angles are those of an adult, a little narrower for calm joints.
        class Part
        {
            public HumanBodyBones bone, parent, end;
            public Shape shape;
            public float weight, min, max, side, twist, thickness;
        }

        static readonly Part[] Parts =
        {
            new Part { bone = HumanBodyBones.Hips, parent = HumanBodyBones.LastBone, shape = Shape.Box, weight = 0.2f },
            new Part { bone = HumanBodyBones.Chest, parent = HumanBodyBones.Hips, end = HumanBodyBones.Neck, shape = Shape.Box, weight = 0.28f, min = -20f, max = 40f, side = 20f, twist = 25f },
            new Part { bone = HumanBodyBones.Head, parent = HumanBodyBones.Chest, shape = Shape.Ball, weight = 0.07f, min = -35f, max = 40f, side = 25f, twist = 45f },
            Limb(HumanBodyBones.LeftUpperLeg, HumanBodyBones.Hips, HumanBodyBones.LeftLowerLeg, 0.1f, -20f, 100f, 35f, 20f, 0.17f),
            Limb(HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftFoot, 0.055f, -5f, 130f, 5f, 8f, 0.13f),
            Limb(HumanBodyBones.RightUpperLeg, HumanBodyBones.Hips, HumanBodyBones.RightLowerLeg, 0.1f, -20f, 100f, 35f, 20f, 0.17f),
            Limb(HumanBodyBones.RightLowerLeg, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightFoot, 0.055f, -5f, 130f, 5f, 8f, 0.13f),
            Limb(HumanBodyBones.LeftUpperArm, HumanBodyBones.Chest, HumanBodyBones.LeftLowerArm, 0.04f, -40f, 110f, 75f, 40f, 0.17f),
            Limb(HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftHand, 0.03f, -5f, 135f, 5f, 40f, 0.15f),
            Limb(HumanBodyBones.RightUpperArm, HumanBodyBones.Chest, HumanBodyBones.RightLowerArm, 0.04f, -40f, 110f, 75f, 40f, 0.17f),
            Limb(HumanBodyBones.RightLowerArm, HumanBodyBones.RightUpperArm, HumanBodyBones.RightHand, 0.03f, -5f, 135f, 5f, 40f, 0.15f),
        };

        static Part Limb(HumanBodyBones bone, HumanBodyBones parent, HumanBodyBones end, float weight, float min, float max, float side, float twist, float thickness)
            => new Part { bone = bone, parent = parent, end = end, shape = Shape.Limb, weight = weight, min = min, max = max, side = side, twist = twist, thickness = thickness };

        /// <summary>Says why it cannot be built; null when it can.</summary>
        public static string Problem(Ragdoll ragdoll)
        {
            var animator = ragdoll.GetComponent<Animator>();
            if (!animator.isHuman) return "The Animator needs a Humanoid avatar.";
            var missing = Parts.Where(p => p.bone != HumanBodyBones.Chest && !animator.GetBoneTransform(p.bone)).Select(p => p.bone.ToString()).ToList();
            return missing.Count > 0 ? $"The avatar has no {string.Join(", ", missing)}." : null;
        }

        /// <summary>Builds everything anew. The character should stand straight, as its model was made.</summary>
        /// <param name="ragdoll">Sits next to the Animator.</param>
        /// <param name="kilos">Weight of the whole body.</param>
        public static void Build(Ragdoll ragdoll, float kilos)
        {
            Remove(ragdoll);
            var animator = ragdoll.GetComponent<Animator>();
            var bodies = new Dictionary<HumanBodyBones, Rigidbody>();
            Transform root = ragdoll.transform, hips = Bone(HumanBodyBones.Hips);
            foreach (var part in Parts)
            {
                var bone = Bone(part.bone);
                var body = Undo.AddComponent<Rigidbody>(bone.gameObject);
                body.mass = kilos * part.weight;
                body.angularDamping = 0.5f;
                body.solverIterations = 14;   // jointed bodies jitter with Unity's 6
                body.solverVelocityIterations = 4;
                body.isKinematic = true;      // the Animator has it first
                bodies[part.bone] = body;
                AddShape(part, bone);
                if (bodies.TryGetValue(part.parent, out var parent)) AddJoint(part, bone, body, parent);
            }
            var serialized = new SerializedObject(ragdoll);
            serialized.FindProperty("hips").objectReferenceValue = bodies[HumanBodyBones.Hips];
            serialized.FindProperty("head").objectReferenceValue = bodies[HumanBodyBones.Head];
            serialized.ApplyModifiedProperties();
            Undo.SetCurrentGroupName("Build Ragdoll");

            // Chest is optional in a Humanoid; the spine then does its work.
            Transform Bone(HumanBodyBones bone) => animator.GetBoneTransform(bone) is { } found ? found : bone == HumanBodyBones.Chest ? animator.GetBoneTransform(HumanBodyBones.Spine) : bone == HumanBodyBones.Neck ? animator.GetBoneTransform(HumanBodyBones.Head) : null;

            void AddShape(Part part, Transform bone)
            {
                float shoulders = Vector3.Distance(Bone(HumanBodyBones.LeftUpperArm).position, Bone(HumanBodyBones.RightUpperArm).position);
                float legs = Vector3.Distance(Bone(HumanBodyBones.LeftUpperLeg).position, Bone(HumanBodyBones.RightUpperLeg).position);
                Vector3 up = root.up, from = bone.position;
                switch (part.shape)
                {
                    case Shape.Ball:
                        // A head is about as wide as half the shoulders are.
                        var ball = Undo.AddComponent<SphereCollider>(bone.gameObject);
                        float radius = shoulders * 0.3f;
                        ball.radius = radius / Scale(bone);
                        ball.center = bone.InverseTransformPoint(from + up * radius * 0.9f);
                        break;
                    case Shape.Box:
                        bool isHips = part.bone == HumanBodyBones.Hips;
                        float bottom = isHips ? Vector3.Dot(Bone(HumanBodyBones.LeftUpperLeg).position - from, up) - legs * 0.25f : 0f;
                        float top = Vector3.Dot(Bone(isHips ? HumanBodyBones.Chest : part.end).position - from, up);
                        float width = isHips ? Mathf.Max(legs * 1.7f, shoulders * 0.75f) : shoulders * 0.85f;
                        var box = Undo.AddComponent<BoxCollider>(bone.gameObject);
                        box.center = bone.InverseTransformPoint(from + up * (top + bottom) * 0.5f);
                        box.size = LocalSize(bone, root, new Vector3(width, top - bottom, shoulders * 0.5f));
                        break;
                    default:
                        Vector3 way = Bone(part.end).position - from;
                        // Forearm and shin go on a little, for hand and heel.
                        if (part.parent != HumanBodyBones.Hips && part.parent != HumanBodyBones.Chest) way *= 1.15f;
                        var capsule = Undo.AddComponent<CapsuleCollider>(bone.gameObject);
                        capsule.direction = MainAxis(bone.InverseTransformDirection(way));
                        capsule.radius = way.magnitude * part.thickness / Scale(bone);
                        capsule.height = way.magnitude / Scale(bone);
                        capsule.center = bone.InverseTransformPoint(from + way * 0.5f);
                        break;
                }
            }

            void AddJoint(Part part, Transform bone, Rigidbody body, Rigidbody parent)
            {
                // Around this axis the part bends the way it is made for: knees back, everything else forward.
                Vector3 along = part.shape == Shape.Limb ? (Bone(part.end).position - bone.position).normalized : root.up;
                bool knee = part.bone == HumanBodyBones.LeftLowerLeg || part.bone == HumanBodyBones.RightLowerLeg;
                Vector3 hinge = Vector3.Cross(along, knee ? -root.forward : root.forward).normalized;
                var joint = Undo.AddComponent<CharacterJoint>(bone.gameObject);
                joint.connectedBody = parent;
                joint.anchor = Vector3.zero;
                joint.axis = bone.InverseTransformDirection(hinge);
                joint.swingAxis = bone.InverseTransformDirection(Vector3.Cross(hinge, along));
                // The joint counts the bend the other way round.
                joint.lowTwistLimit = new SoftJointLimit { limit = -part.max };
                joint.highTwistLimit = new SoftJointLimit { limit = -part.min };
                joint.swing1Limit = new SoftJointLimit { limit = part.side };
                joint.swing2Limit = new SoftJointLimit { limit = part.twist };
                joint.enableProjection = true;      // pulls the parts together again when a wall came between them
                joint.enablePreprocessing = false;  // and does not explode then
            }
        }

        /// <summary>Takes the bodies, joints and colliders away.</summary>
        public static void Remove(Ragdoll ragdoll)
        {
            var hips = ragdoll.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Hips);
            if (!hips) return;
            foreach (var body in hips.GetComponentsInChildren<Rigidbody>(true))
            {
                if (body.TryGetComponent<Joint>(out var joint)) Undo.DestroyObjectImmediate(joint);
                foreach (var collider in body.GetComponents<Collider>()) Undo.DestroyObjectImmediate(collider);
                Undo.DestroyObjectImmediate(body);
            }
        }

        static float Scale(Transform bone) => Mathf.Max(Mathf.Abs(bone.lossyScale.x), 1e-5f);

        static int MainAxis(Vector3 direction)
        {
            var size = new Vector3(Mathf.Abs(direction.x), Mathf.Abs(direction.y), Mathf.Abs(direction.z));
            return size.x > size.y && size.x > size.z ? 0 : size.y > size.z ? 1 : 2;
        }

        // The bone may lie on its side; the box keeps the measures it has seen from the character.
        static Vector3 LocalSize(Transform bone, Transform root, Vector3 size)
        {
            var local = Vector3.zero;
            local[MainAxis(bone.InverseTransformDirection(root.right))] = size.x;
            local[MainAxis(bone.InverseTransformDirection(root.up))] = size.y;
            local[MainAxis(bone.InverseTransformDirection(root.forward))] = size.z;
            return local / Scale(bone);
        }
    }
}

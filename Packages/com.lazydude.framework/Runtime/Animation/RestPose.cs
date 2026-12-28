using System.Collections.Generic;
using UnityEngine;

namespace LazyDude.Animation
{
    /// <summary>
    /// The T-pose of the avatar of a Humanoid, standing upright with its soles at height 0 and looking along z. It tells
    /// how the bones of this model are turned and how far a joint is over the ground, whatever pose the model is in now.
    /// </summary>
    internal class RestPose
    {
        readonly Dictionary<string, SkeletonBone> bones = new Dictionary<string, SkeletonBone>();
        readonly Transform model;
        readonly Quaternion upright = Quaternion.identity;

        public RestPose(Animator animator)
        {
            model = animator.transform;
            foreach (var bone in animator.avatar.humanDescription.skeleton) bones[bone.name] = bone;
            Vector3 Place(HumanBodyBones bone) => Of(animator.GetBoneTransform(bone)).position;
            upright = Quaternion.Inverse(Upright(Place(HumanBodyBones.RightUpperArm) - Place(HumanBodyBones.LeftUpperArm), Place(HumanBodyBones.Head) - Place(HumanBodyBones.Hips)));
        }

        /// <summary>Where a bone is, seen from the model.</summary>
        public Pose Of(Transform bone)
        {
            var pose = Pose.identity;
            for (var t = bone; t && t != model; t = t.parent)
            {
                bool known = bones.TryGetValue(t.name, out var own);
                Quaternion turn = known ? own.rotation : t.localRotation;
                pose = new Pose((known ? own.position : t.localPosition) + turn * Vector3.Scale(known ? own.scale : t.localScale, pose.position), turn * pose.rotation);
            }
            return new Pose(upright * pose.position, upright * pose.rotation);
        }

        // The avatar of an imported model may lie on its back: files with another up axis keep that turn in another object
        // than the model does. So the body itself says where up is, and the turn is always a multiple of 90 degrees.
        internal static Quaternion Upright(Vector3 right, Vector3 up)
        {
            up = Snap(up);
            return Quaternion.LookRotation(Vector3.Cross(Snap(Vector3.ProjectOnPlane(right, up)), up), up);

            static Vector3 Snap(Vector3 v)
            {
                Vector3 a = new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
                return a.x >= a.y && a.x >= a.z ? new Vector3(Mathf.Sign(v.x), 0f, 0f) : a.y >= a.z ? new Vector3(0f, Mathf.Sign(v.y), 0f) : new Vector3(0f, 0f, Mathf.Sign(v.z));
            }
        }
    }
}

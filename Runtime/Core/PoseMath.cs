using UnityEngine;

namespace LazyDude
{
    /// <summary>Unity's Pose has no blend or inverse of its own.</summary>
    public static class PoseMath
    {
        public static Pose WorldPose(this Transform transform) => new Pose(transform.position, transform.rotation);

        public static Pose To(this Pose from, Pose to, float t)
            => new Pose(Vector3.Lerp(from.position, to.position, t), Quaternion.Slerp(from.rotation, to.rotation, t));

        /// <summary>This pose as a child of <paramref name="parent"/>: <c>local.GetTransformedBy(parent)</c> gives it back.</summary>
        public static Pose RelativeTo(this Pose pose, Pose parent)
        {
            Quaternion inverse = Quaternion.Inverse(parent.rotation);
            return new Pose(inverse * (pose.position - parent.position), inverse * pose.rotation);
        }
    }
}

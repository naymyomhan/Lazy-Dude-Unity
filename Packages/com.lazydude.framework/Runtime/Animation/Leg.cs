using UnityEngine;

namespace LazyDude.Animation
{
    /// <summary>
    /// A leg whose ankle is put somewhere else, for corrections of the pose. A knee is a hinge: whatever it has to bend more
    /// goes to the front of the thigh. So a leg that is straight, or that a mix of two poses stretched too far, bends as a leg does.
    /// </summary>
    internal class Leg
    {
        readonly Transform upper, lower, ankle;
        readonly Vector3 front;   // where the knee points, in the directions of the upper bone

        public Leg(Animator animator, RestPose rest, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones ankle)
        {
            (this.upper, this.lower, this.ankle) = (animator.GetBoneTransform(upper), animator.GetBoneTransform(lower), animator.GetBoneTransform(ankle));
            front = Quaternion.Inverse(rest.Of(this.upper).rotation) * Vector3.forward;
        }

        public Transform Ankle => ankle;

        Vector3 Front(Vector3 direction) => Vector3.ProjectOnPlane(upper.rotation * front, direction).normalized;
        Vector3 Knee(Vector3 direction) => Vector3.ProjectOnPlane(lower.position - upper.position, direction);

        /// <summary>The knee is behind the line from the hip to the ankle.</summary>
        public bool IsOverstretched
        {
            get
            {
                Vector3 direction = (ankle.position - upper.position).normalized;
                return Vector3.Dot(Knee(direction), Front(direction)) < 0f;
            }
        }

        /// <summary>Puts the ankle there, or as near as the leg reaches. The foot stays turned as it is.</summary>
        public void MoveAnkle(Vector3 goal)
        {
            Vector3 way = goal - upper.position;
            if (way.sqrMagnitude < 1e-8f) return;
            Quaternion foot = ankle.rotation;
            Vector3 direction = way.normalized;
            LimbIK.Turn(upper, ankle.position - upper.position, direction);

            // How far the knee has to be from the line: what it has now, and the rest of it to the front.
            float length = LimbIK.LengthOf(upper, lower, ankle, way.magnitude), thigh = (lower.position - upper.position).magnitude;
            float off = thigh * LimbIK.BendOf(upper, lower, ankle, length);
            Vector3 knee = Knee(direction), ahead = Front(direction);
            float along = Vector3.Dot(knee, ahead);
            knee += ahead * (Mathf.Sqrt(Mathf.Max(0f, along * along + off * off - knee.sqrMagnitude)) - along);
            LimbIK.Bend(upper, lower, ankle, direction, length, knee.normalized);
            ankle.rotation = foot;
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace LazyDude.Animation
{
    /// <summary>
    /// Puts hands and feet exactly where they touch something, on top of what the clip does: a ledge, a rung, a door
    /// handle. The clip gives the posture, this the contact. When something is out of reach, the hips give way first and
    /// the limb then stretches as far as it can. Sits next to the Animator of a Humanoid.
    /// </summary>
    [DefaultExecutionOrder(-38)]   // after the inertializer, which would drag the hand along; before a hit shakes the body
    [RequireComponent(typeof(Animator)), DisallowMultipleComponent, AddComponentMenu("LazyDude/Limb IK")]
    public class LimbIK : MonoBehaviour, IPoseModifier, IDebugInfo
    {
        [Tooltip("Farthest the hips move so that a limb reaches its target, in metres.")]
        [SerializeField, Min(0f)] float maxHipShift = 0.35f;
        [Tooltip("Middle of the palm seen from the wrist: right, up (the back of the hand), along the fingers.")]
        [SerializeField] Vector3 palm = new Vector3(0f, -0.03f, 0.08f);
        [Tooltip("Ball of the foot in front of the ankle, in metres. Its height comes from the model.")]
        [SerializeField] float ballOfFoot = 0.1f;

        // A limb that is stretched completely has no bend left to work with, and looks like a stick.
        const float Straightest = 0.998f;

        internal class Chain
        {
            public Limb limb;
            public Transform upper, lower, end;
            public Quaternion toBone;      // from the directions of a LimbTarget to those of the bone
            public Vector3 contact;        // from the joint to what touches, in the directions of a LimbTarget
            public LimbHold hold, shownHold;
            public LimbTarget target;
            public float weight, fade;     // share before smoothing; seconds of the change that goes on
            public Vector3 shownPosition, carriedPosition;
            public Quaternion shownRotation, carriedRotation;
            public bool letGo;             // the hold was released since the last frame
            public float carried;          // share of the way from an earlier target that is left
            public Vector3 goal;
            public Quaternion goalRotation;
            public Vector3? bend;
            public float share;

            public float Reach => ((lower.position - upper.position).magnitude + (end.position - lower.position).magnitude) * Straightest;
        }

        readonly Chain[] chains = new Chain[4];
        readonly Dictionary<string, LimbTarget> targets = new Dictionary<string, LimbTarget>();
        Transform hips;
        ActorClock clock;

        /// <summary>How much of the way all limbs go: 0 leaves the clip as it is.</summary>
        public float Weight { get; set; } = 1f;
        /// <summary>How far the hips moved in this frame, in world space.</summary>
        public Vector3 HipShift { get; private set; }

        void Awake()
        {
            clock = ActorClock.Of(this);
            var animator = GetComponent<Animator>();
            if (!animator.isHuman) { Debug.LogError($"{name}: Limb IK needs a Humanoid.", this); enabled = false; return; }
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);

            // The T-pose of the avatar tells how the bones of this model are turned, whatever pose it is in now.
            var rest = new Dictionary<string, SkeletonBone>();
            foreach (var bone in animator.avatar.humanDescription.skeleton) rest[bone.name] = bone;
            Vector3 Place(HumanBodyBones bone) => RestPose(animator.GetBoneTransform(bone)).position;
            Quaternion upright = Quaternion.Inverse(Upright(Place(HumanBodyBones.RightUpperArm) - Place(HumanBodyBones.LeftUpperArm), Place(HumanBodyBones.Head) - Place(HumanBodyBones.Hips)));
            chains[(int)Limb.LeftHand] = Make(Limb.LeftHand, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
            chains[(int)Limb.RightHand] = Make(Limb.RightHand, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
            chains[(int)Limb.LeftFoot] = Make(Limb.LeftFoot, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot);
            chains[(int)Limb.RightFoot] = Make(Limb.RightFoot, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot);

            Chain Make(Limb limb, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones end)
            {
                var chain = new Chain { limb = limb, upper = animator.GetBoneTransform(upper), lower = animator.GetBoneTransform(lower), end = animator.GetBoneTransform(end) };
                Pose joint = Stand(RestPose(chain.end)), middle = Stand(RestPose(chain.lower));
                bool hand = limb == Limb.LeftHand || limb == Limb.RightHand;
                Vector3 forward = hand ? Vector3.ProjectOnPlane(joint.position - middle.position, Vector3.up) : Vector3.forward;
                chain.toBone = Quaternion.Inverse(Quaternion.LookRotation(forward, Vector3.up)) * joint.rotation;
                chain.contact = hand ? palm : new Vector3(0f, -joint.position.y, ballOfFoot);
                return chain;
            }

            Pose Stand(Pose pose) => new Pose(upright * pose.position, upright * pose.rotation);

            Pose RestPose(Transform bone)
            {
                var pose = Pose.identity;
                for (var t = bone; t && t != transform; t = t.parent)
                {
                    bool known = rest.TryGetValue(t.name, out var own);
                    Quaternion turn = known ? own.rotation : t.localRotation;
                    pose = new Pose((known ? own.position : t.localPosition) + turn * Vector3.Scale(known ? own.scale : t.localScale, pose.position), turn * pose.rotation);
                }
                return pose;
            }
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

        void OnDisable()
        {
            foreach (var chain in chains) if (chain != null) (chain.hold, chain.shownHold, chain.weight, chain.carried, chain.letGo) = (null, null, 0f, 0f, false);
            HipShift = Vector3.zero;
        }

        #region Targets and holds
        /// <summary>Sets a target that <see cref="LimbIKWindow"/>s ask for by name. It may be set again in every frame.</summary>
        public void SetTarget(string name, in LimbTarget target) => targets[name] = target;
        /// <summary>Forgets a target; limbs that hold on to it ease back to the clip.</summary>
        public void RemoveTarget(string name) => targets.Remove(name);
        /// <summary>A target by name.</summary>
        public bool TryGetTarget(string name, out LimbTarget target) => targets.TryGetValue(name, out target);

        /// <summary>Moves a limb to a target and keeps it there until the hold is released.</summary>
        /// <param name="limb">The limb.</param>
        /// <param name="target">What it touches.</param>
        /// <param name="blendIn">Seconds until it is there.</param>
        public LimbHold Hold(Limb limb, in LimbTarget target, float blendIn = 0.1f) => chains[(int)limb].hold = new LimbHold(this, limb, null, target, blendIn);

        /// <summary>Moves a limb to a named target. While there is none of that name, the limb follows the clip.</summary>
        public LimbHold Hold(Limb limb, string target, float blendIn = 0.1f) => chains[(int)limb].hold = new LimbHold(this, limb, target, default, blendIn);

        /// <summary>How much a limb is at its target now: 0 is the clip.</summary>
        public float ShareOf(Limb limb) => Mathf.SmoothStep(0f, 1f, chains[(int)limb].weight) * Mathf.Clamp01(Weight);

        internal bool Holds(LimbHold hold) => chains[(int)hold.Limb].hold == hold;

        internal void Release(LimbHold hold, float blendOut)
        {
            var chain = chains[(int)hold.Limb];
            if (chain.hold != hold) return;
            (chain.hold, chain.fade, chain.letGo) = (null, blendOut, true);
        }
        #endregion

        void LateUpdate() => Reach(clock.Delta());

        internal void Reach(float dt)
        {
            bool any = false;
            foreach (var chain in chains) any |= Aim(chain, dt);
            HipShift = any ? Shift() : Vector3.zero;
            if (!any) return;
            hips.position += HipShift;
            foreach (var chain in chains)
            {
                if (chain.share <= 0f) continue;
                Solve(chain.upper, chain.lower, chain.end, chain.goal, chain.bend, chain.share, Fallback(chain.limb));
                chain.end.rotation = chain.goalRotation;
            }
        }

        // Where the joint at the end of a limb has to go in this frame. False when the clip keeps it.
        bool Aim(Chain chain, float dt)
        {
            bool holds = false;
            LimbTarget target = default;
            if (chain.hold is { } hold) holds = hold.Name == null || targets.TryGetValue(hold.Name, out target);
            if (holds)
            {
                chain.target = chain.hold.Name == null ? chain.hold.Target : target;
                chain.fade = chain.hold.BlendIn;
            }
            // A window that follows directly on another one may only open in the next frame; the limb does not twitch in between.
            if (!chain.letGo || holds) chain.weight = Toward(chain.weight, holds ? 1f : 0f, dt, chain.fade);
            chain.letGo = false;
            chain.share = ShareOf(chain.limb);
            if (chain.weight <= 0f) { chain.shownHold = null; chain.carried = 0f; }
            if (chain.share <= 0f) return false;

            Quaternion clip = chain.end.rotation * Quaternion.Inverse(chain.toBone), rotation = chain.target.Rotation ?? clip;
            Vector3 position = chain.target.Position;
            if (holds && chain.shownHold != chain.hold)
            {
                // From one hold to the next: the limb goes from where it was, not by way of the clip.
                if (chain.shownHold != null)
                    (chain.carried, chain.carriedPosition, chain.carriedRotation) = (1f, chain.shownPosition - position, chain.shownRotation * Quaternion.Inverse(rotation));
                chain.shownHold = chain.hold;
            }
            chain.carried = Toward(chain.carried, 0f, dt, chain.fade);
            float left = Mathf.SmoothStep(0f, 1f, chain.carried);
            if (left > 0f) (position, rotation) = (position + chain.carriedPosition * left, Quaternion.Slerp(Quaternion.identity, chain.carriedRotation, left) * rotation);
            (chain.shownPosition, chain.shownRotation) = (position, rotation);

            chain.goal = Vector3.Lerp(chain.end.position, position - rotation * chain.contact * transform.lossyScale.y, chain.share);
            chain.goalRotation = Quaternion.Slerp(clip, rotation, chain.share) * chain.toBone;
            chain.bend = chain.target.Bend;
            return true;
        }

        static float Toward(float value, float end, float dt, float seconds) => seconds <= 0f ? end : Mathf.MoveTowards(value, end, dt / seconds);

        // The hips follow a limb that is too short. Each limb pulls in turn, so several of them find a place between them.
        Vector3 Shift()
        {
            Vector3 shift = Vector3.zero;
            for (int i = 0; i < 6; i++)
            {
                bool pulled = false;
                foreach (var chain in chains)
                {
                    if (chain.share <= 0f) continue;
                    Vector3 way = chain.goal - chain.upper.position - shift;
                    float missing = way.magnitude - chain.Reach;
                    if (missing <= 1e-4f) continue;
                    shift += way.normalized * missing;
                    pulled = true;
                }
                if (!pulled) break;
            }
            return Vector3.ClampMagnitude(shift, maxHipShift * transform.lossyScale.y);
        }

        // Where a straight limb bends to.
        Vector3 Fallback(Limb limb) => limb == Limb.LeftFoot || limb == Limb.RightFoot ? transform.forward : -transform.forward - transform.up;

        /// <summary>Turns two bones so that the end of the second one is at the goal, or as near as it gets.</summary>
        /// <param name="upper">First joint; it stays in place.</param>
        /// <param name="lower">Second joint.</param>
        /// <param name="end">What has to be at the goal.</param>
        /// <param name="goal">Place in world space.</param>
        /// <param name="bend">Direction the second joint points to; null keeps the present one.</param>
        /// <param name="bendShare">How much of the way it turns to that direction.</param>
        /// <param name="fallback">Direction for a straight limb.</param>
        internal static void Solve(Transform upper, Transform lower, Transform end, Vector3 goal, Vector3? bend, float bendShare, Vector3 fallback)
        {
            Vector3 way = goal - upper.position;
            if (way.sqrMagnitude < 1e-8f) return;   // on the joint itself there is no direction
            float a = (lower.position - upper.position).magnitude, b = (end.position - lower.position).magnitude;
            float length = Mathf.Clamp(way.magnitude, Mathf.Abs(a - b) + 1e-3f, (a + b) * Straightest);
            Vector3 direction = way.normalized;

            // First the limb as a whole, with the bend that it has; then the bend around the new direction.
            Turn(upper, end.position - upper.position, direction);
            Vector3 side = Vector3.ProjectOnPlane(lower.position - upper.position, direction);
            if (side.magnitude < a * 0.01f) side = Vector3.ProjectOnPlane(fallback, direction);
            if (side.sqrMagnitude < 1e-8f) side = Vector3.Cross(direction, Mathf.Abs(direction.y) < 0.9f ? Vector3.up : Vector3.right);
            if (bend is { } hint && Vector3.ProjectOnPlane(hint, direction) is var wanted && wanted.sqrMagnitude > 1e-6f)
            {
                var turn = Quaternion.AngleAxis(Vector3.SignedAngle(side, wanted, direction) * bendShare, direction);
                upper.rotation = turn * upper.rotation;
                side = turn * side;
            }

            float cos = Mathf.Clamp((a * a + length * length - b * b) / (2f * a * length), -1f, 1f);
            Vector3 joint = upper.position + (direction * cos + side.normalized * Mathf.Sqrt(1f - cos * cos)) * a;
            Turn(upper, lower.position - upper.position, joint - upper.position);
            Turn(lower, end.position - lower.position, upper.position + direction * length - lower.position);
        }

        static void Turn(Transform bone, Vector3 from, Vector3 to) => bone.rotation = Quaternion.FromToRotation(from, to) * bone.rotation;

        string IDebugInfo.DebugTitle => "Limb IK";
        int IDebugInfo.DebugOrder => 47;
        void IDebugInfo.Describe(DebugPage page)
        {
            foreach (var chain in chains)
            {
                if (chain == null || chain.share <= 0f) continue;
                float missing = (chain.goal - chain.end.position).magnitude;
                page.Row(chain.limb.ToString(), $"{chain.hold?.Name ?? (chain.hold != null ? "a place" : "lets go")}, {chain.share * 100f:0}%{(missing > 0.01f ? $", {missing * 100f:0} cm short" : "")}", missing > 0.01f ? DebugPage.Quiet : DebugPage.Good);
                page.Path(DebugPage.Good, chain.end.position, chain.shownPosition);
            }
            if (HipShift.sqrMagnitude > 1e-6f) page.Row("Hips moved", $"{HipShift.magnitude * 100f:0} cm");
        }
    }
}

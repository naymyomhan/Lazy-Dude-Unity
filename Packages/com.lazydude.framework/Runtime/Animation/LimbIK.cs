using System.Collections.Generic;
using UnityEngine;

namespace LazyDude.Animation
{
    /// <summary>
    /// Puts hands and feet exactly where they touch something, on top of what the clip does: a ledge, a rung, a door
    /// handle, the second hand on the grip of a weapon. The clip gives the posture, this the contact. When something is out of
    /// reach, the hips give way first and the limb then stretches as far as it can; something that the character carries itself
    /// is let go instead. Sits next to the Animator of a Humanoid.
    /// </summary>
    [DefaultExecutionOrder(-38)]   // after the inertializer, which would drag the hand along, and after a hit has shaken the body
    [RequireComponent(typeof(Animator)), DisallowMultipleComponent, AddComponentMenu("LazyDude/Limb IK")]
    public class LimbIK : MonoBehaviour, IPoseModifier, IDebugInfo
    {
        [Tooltip("Farthest the hips move so that a limb reaches its target, in metres.")]
        [SerializeField, Min(0f)] float maxHipShift = 0.35f;
        [Tooltip("Middle of the palm seen from the wrist: right, up (the back of the hand), along the fingers.")]
        [SerializeField] Vector3 palm = UsualPalm;
        [Tooltip("Ball of the foot in front of the ankle, in metres. Its height comes from the model.")]
        [SerializeField] float ballOfFoot = 0.1f;

        // A limb that is stretched completely has no bend left to work with, and looks like a stick.
        const float Straightest = 0.998f;
        // Metres that an arm may be too short for something that the character carries, until the hand is back in the clip.
        const float LetsGo = 0.08f;
        // A second hand is as in the clip when the clip has it so many times as far away as it may be to hold on.
        const float Leaves = 1.5f;
        // Metres a second hand slides along a grip in a second, and degrees that it turns away from the clip at most: beyond that
        // the wrist would look broken.
        const float Slides = 0.6f, Turns = 60f;

        internal static readonly Vector3 UsualPalm = new Vector3(0f, -0.03f, 0.08f);
        internal Vector3 Palm => palm;

        internal class Chain
        {
            public Limb limb;
            public Transform upper, lower, end;
            public Quaternion toBone;      // from the directions of a LimbTarget to those of the bone
            public Vector3 contact;        // from the joint to what touches, in the directions of a LimbTarget
            public LimbHold hold, standing, shownHold;   // the standing one is for when there is no other
            public LimbTarget target;
            public bool holds;             // there is a target in this frame
            public bool isCarried;         // it hangs, or hung at last, on the own body
            public Pose onBody;            // where it was there, seen from the hips
            public float along;            // metres along the bar that it holds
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
            public LimbHold Now => hold ?? standing;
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

            var rest = new RestPose(animator);
            chains[(int)Limb.LeftHand] = Make(Limb.LeftHand, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
            chains[(int)Limb.RightHand] = Make(Limb.RightHand, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
            chains[(int)Limb.LeftFoot] = Make(Limb.LeftFoot, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot);
            chains[(int)Limb.RightFoot] = Make(Limb.RightFoot, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot);

            Chain Make(Limb limb, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones end)
            {
                var chain = new Chain { limb = limb, upper = animator.GetBoneTransform(upper), lower = animator.GetBoneTransform(lower), end = animator.GetBoneTransform(end) };
                bool hand = limb == Limb.LeftHand || limb == Limb.RightHand;
                chain.toBone = ToBone(rest, chain.lower, chain.end, hand);
                chain.contact = hand ? palm : new Vector3(0f, -rest.Of(chain.end).position.y, ballOfFoot);
                return chain;
            }
        }

        // From the directions of a LimbTarget to those of the bone at the end of a limb.
        internal static Quaternion ToBone(RestPose rest, Transform lower, Transform end, bool hand)
        {
            Pose joint = rest.Of(end);
            Vector3 forward = hand ? Vector3.ProjectOnPlane(joint.position - rest.Of(lower).position, Vector3.up) : Vector3.forward;
            return Quaternion.Inverse(Quaternion.LookRotation(forward, Vector3.up)) * joint.rotation;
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

        /// <summary>
        /// Keeps a limb at a named target for as long as nothing else holds it: any other hold goes first, and after that one the
        /// limb comes back. For what lasts, such as a weapon that is held with both hands.
        /// </summary>
        public LimbHold Keep(Limb limb, string target, float blendIn = 0.15f) => chains[(int)limb].standing = new LimbHold(this, limb, target, default, blendIn);

        /// <summary>
        /// A target for the second hand on something that the first one holds, such as a weapon. The second hand lies on it as the
        /// first one does, mirrored; how far it is turned around it, and where on the stretch it holds, comes from the clip as far
        /// as the arm reaches. While the clip has the hand somewhere else, or the arm is too short, it stays in the clip. So one
        /// target does for all clips, whatever length arms and grip have. It stays valid for as long as the first hand does not
        /// change its hold.
        /// </summary>
        /// <param name="first">The hand that holds it.</param>
        /// <param name="item">What it holds.</param>
        /// <param name="from">One end of the stretch for the second hand, on the axis of the grip, in the space of the item.</param>
        /// <param name="to">The other end.</param>
        /// <param name="within">Metres from the axis at which the clip has the palm of a hand that is meant to hold it.</param>
        public LimbTarget SecondHand(Limb first, Transform item, Vector3 from, Vector3 to, float within)
        {
            var palmOf = PalmOf(chains[(int)first]);
            Vector3 axis = (to - from).normalized, place = item.InverseTransformPoint(palmOf.position) - from;
            Quaternion turn = Quaternion.Inverse(item.rotation) * palmOf.rotation;
            // The plane of the mirror goes through the axis; which one it is does not matter, since the hand is turned around the axis.
            Vector3 normal = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 Mirrored(Vector3 v) => Vector3.Reflect(v, normal);
            return new LimbTarget(item, from + Mirrored(Vector3.ProjectOnPlane(place, axis)), Quaternion.LookRotation(Mirrored(turn * Vector3.forward), Mirrored(turn * Vector3.up))) { barFrom = from, barTo = to, within = within };
        }

        /// <summary>What a hand holds now, see <see cref="IHeldLine"/>.</summary>
        internal HeldLine LineIn(Limb limb) => HeldLine.In(chains[(int)limb].end, PalmOf(chains[(int)limb]));

        // The palm of a hand or the ball of a foot, with the directions of a LimbTarget.
        Pose PalmOf(Chain chain)
        {
            Quaternion rotation = chain.end.rotation * Quaternion.Inverse(chain.toBone);
            return new Pose(chain.end.position + rotation * chain.contact * transform.lossyScale.y, rotation);
        }

        /// <summary>How much a limb is at its target now: 0 is the clip.</summary>
        public float ShareOf(Limb limb) => Mathf.SmoothStep(0f, 1f, chains[(int)limb].weight) * Mathf.Clamp01(Weight);

        internal bool Holds(LimbHold hold) => chains[(int)hold.Limb].Now == hold;

        internal void Release(LimbHold hold, float blendOut)
        {
            var chain = chains[(int)hold.Limb];
            bool isShown = chain.Now == hold;
            if (chain.hold == hold) chain.hold = null;
            else if (chain.standing == hold) chain.standing = null;
            if (isShown) (chain.fade, chain.letGo) = (blendOut, true);
        }
        #endregion

        void LateUpdate() => Reach(clock.Delta());

        internal void Reach(float dt)
        {
            HipShift = Vector3.zero;
            bool any = false;
            foreach (var chain in chains)
            {
                Choose(chain);
                if (!chain.isCarried) any |= Aim(chain, dt);
            }
            if (any)
            {
                HipShift = Shift();
                hips.position += HipShift;
                foreach (var chain in chains) if (!chain.isCarried) Go(chain);
            }
            // What the character carries moves with all of this, so its place is only known now.
            foreach (var chain in chains) if (chain.isCarried && Aim(chain, dt)) Go(chain);
        }

        void Go(Chain chain)
        {
            if (chain.share <= 0f) return;
            Solve(chain.upper, chain.lower, chain.end, chain.goal, chain.bend, chain.share, Fallback(chain.limb));
            chain.end.rotation = chain.goalRotation;
        }

        void Choose(Chain chain)
        {
            LimbTarget target = default;
            chain.holds = chain.Now is { } hold && (hold.Name == null || targets.TryGetValue(hold.Name, out target));
            if (chain.holds)
            {
                chain.target = chain.Now.Name == null ? chain.Now.Target : target;
                chain.fade = chain.Now.BlendIn;
            }
            // What it hung on is gone: the limb leaves from where it was.
            if (chain.target.follow is not null && !chain.target.follow) (chain.holds, chain.target) = (false, new LimbTarget(chain.shownPosition, chain.shownRotation));
            if (chain.holds) chain.isCarried = chain.target.follow && chain.target.follow.IsChildOf(hips);
        }

        // Where the joint at the end of a limb has to go in this frame. False when the clip keeps it.
        bool Aim(Chain chain, float dt)
        {
            bool holds = chain.holds;
            Quaternion clip = chain.end.rotation * Quaternion.Inverse(chain.toBone), rotation = chain.target.Rotation ?? clip;
            Vector3 position = chain.target.Position;
            // The thing may lie on the ground by now: the hand leaves from where it held it on the body.
            if (chain.isCarried && !holds) (position, rotation) = (hips.TransformPoint(chain.onBody.position), hips.rotation * chain.onBody.rotation);
            float wanted = holds ? 1f : 0f;
            if (holds && chain.target.within > 0f) wanted *= Around(chain, clip, dt, ref position, ref rotation);
            if (chain.target.isLine) Through(chain, clip, ref position, ref rotation);
            if (chain.isCarried && holds) wanted *= Mathf.Clamp01(1f - Short(chain, position, rotation) / (LetsGo * transform.lossyScale.y));
            // A window that follows directly on another one may only open in the next frame; the limb does not twitch in between.
            if (!chain.letGo || holds) chain.weight = Toward(chain.weight, wanted, dt, chain.fade);
            chain.letGo = false;
            chain.share = ShareOf(chain.limb);
            if (chain.weight <= 0f) { chain.shownHold = null; chain.carried = 0f; }
            if (chain.share <= 0f) return false;

            if (holds && chain.shownHold != chain.Now)
            {
                // From one hold to the next: the limb goes from where it was, not by way of the clip.
                if (chain.shownHold != null)
                    (chain.carried, chain.carriedPosition, chain.carriedRotation) = (1f, chain.shownPosition - position, chain.shownRotation * Quaternion.Inverse(rotation));
                chain.shownHold = chain.Now;
            }
            chain.carried = Toward(chain.carried, 0f, dt, chain.fade);
            float left = Mathf.SmoothStep(0f, 1f, chain.carried);
            if (left > 0f) (position, rotation) = (position + chain.carriedPosition * left, Quaternion.Slerp(Quaternion.identity, chain.carriedRotation, left) * rotation);
            (chain.shownPosition, chain.shownRotation) = (position, rotation);
            if (chain.isCarried) chain.onBody = new Pose(hips.InverseTransformPoint(position), Quaternion.Inverse(hips.rotation) * rotation);

            chain.goal = Vector3.Lerp(chain.end.position, position - rotation * chain.contact * transform.lossyScale.y, chain.share);
            chain.goalRotation = Quaternion.Slerp(clip, rotation, chain.share) * chain.toBone;
            chain.bend = chain.target.Bend;
            return true;
        }

        // How a hand is held so that the line in it goes through the position; the palm of that hand comes back.
        void Through(Chain chain, Quaternion clip, ref Vector3 position, ref Quaternion rotation)
        {
            var target = chain.target;
            var line = target.line.On(new Pose(chain.end.position, clip));
            Vector3 slide = target.follow ? target.follow.TransformVector(target.slide) : target.slide;
            line.Reach(position, slide, target.nearest, target.maxShift * transform.lossyScale.y, target.maxTurn, out var shift, out var turn);
            rotation = turn * clip;
            position = line.at + shift + turn * (chain.end.position - line.at) + rotation * chain.contact * transform.lossyScale.y;
        }

        // Metres that the limb is too short for a place.
        float Short(Chain chain, Vector3 position, Quaternion rotation) => Mathf.Max(0f, (position - rotation * chain.contact * transform.lossyScale.y - chain.upper.position).magnitude - chain.Reach);

        // How a hand lies around a bar: turned as in the clip, and at the place nearest to it that the arm reaches. Gives how much
        // it holds on: all of it while the clip has the palm near, nothing when it is somewhere else.
        float Around(Chain chain, Quaternion clip, float dt, ref Vector3 position, ref Quaternion rotation)
        {
            var target = chain.target;
            Vector3 from = target.follow.TransformPoint(target.barFrom), way = target.follow.TransformPoint(target.barTo) - from;
            float length = way.magnitude;
            Vector3 axis = way / length, palmOfClip = chain.end.position + clip * chain.contact * transform.lossyScale.y;

            Quaternion turn = clip * Quaternion.Inverse(rotation);
            float around = Vector3.Dot(new Vector3(turn.x, turn.y, turn.z), axis);
            if (around * around + turn.w * turn.w > 1e-6f) turn = new Quaternion(axis.x * around, axis.y * around, axis.z * around, turn.w).normalized;
            else turn = Quaternion.identity;
            (position, rotation) = (from + turn * (position - from), Quaternion.RotateTowards(clip, turn * rotation, Turns));

            // The wrist moves along a line, and the arm reaches the part of it that lies in a sphere around the shoulder.
            Vector3 wrist = position - rotation * chain.contact * transform.lossyScale.y - chain.upper.position;
            float nearest = -Vector3.Dot(wrist, axis), reach = chain.Reach, aside = (wrist + axis * nearest).sqrMagnitude;
            float half = Mathf.Sqrt(Mathf.Max(0f, reach * reach - aside)), at = Vector3.Dot(palmOfClip - from, axis);
            float along = Mathf.Clamp(Mathf.Clamp(at, nearest - half, nearest + half), 0f, length);
            chain.along = chain.weight > 0f ? Mathf.MoveTowards(chain.along, along, Slides * transform.lossyScale.y * dt) : along;
            position += axis * chain.along;

            float apart = Vector3.Distance(palmOfClip, from + axis * Mathf.Clamp(at, 0f, length)) / transform.lossyScale.y;
            return Mathf.InverseLerp(target.within * Leaves, target.within, apart);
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
                    // A line that passes a little beside its place is better than a body that slides.
                    if (chain.share <= 0f || chain.isCarried || chain.target.isLine) continue;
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
            float length = LengthOf(upper, lower, end, way.magnitude);
            Vector3 direction = way.normalized;

            // First the limb as a whole, with the bend that it has; then the bend around the new direction.
            Turn(upper, end.position - upper.position, direction);
            Vector3 side = Vector3.ProjectOnPlane(lower.position - upper.position, direction);
            if (side.magnitude < (lower.position - upper.position).magnitude * 0.01f) side = Vector3.ProjectOnPlane(fallback, direction);
            if (side.sqrMagnitude < 1e-8f) side = Vector3.Cross(direction, Mathf.Abs(direction.y) < 0.9f ? Vector3.up : Vector3.right);
            if (bend is { } hint && Vector3.ProjectOnPlane(hint, direction) is var wanted && wanted.sqrMagnitude > 1e-6f)
            {
                var turn = Quaternion.AngleAxis(Vector3.SignedAngle(side, wanted, direction) * bendShare, direction);
                upper.rotation = turn * upper.rotation;
                side = turn * side;
            }

            Bend(upper, lower, end, direction, length, side.normalized);
        }

        // What a limb can be long, from its first joint to its end.
        internal static float LengthOf(Transform upper, Transform lower, Transform end, float wanted)
        {
            float a = (lower.position - upper.position).magnitude, b = (end.position - lower.position).magnitude;
            return Mathf.Clamp(wanted, Mathf.Abs(a - b) + 1e-3f, (a + b) * Straightest);
        }

        // How far the second joint is from the straight line for that length; 1 is the length of the first bone.
        internal static float BendOf(Transform upper, Transform lower, Transform end, float length)
        {
            float a = (lower.position - upper.position).magnitude, b = (end.position - lower.position).magnitude;
            float cos = Mathf.Clamp((a * a + length * length - b * b) / (2f * a * length), -1f, 1f);
            return Mathf.Sqrt(1f - cos * cos);
        }

        // Makes a limb so long, with the second joint on that side of the line.
        internal static void Bend(Transform upper, Transform lower, Transform end, Vector3 direction, float length, Vector3 side)
        {
            float a = (lower.position - upper.position).magnitude, b = (end.position - lower.position).magnitude;
            float along = (a * a + length * length - b * b) / (2f * length);
            Turn(upper, lower.position - upper.position, direction * along + side * (a * BendOf(upper, lower, end, length)));
            Turn(lower, end.position - lower.position, upper.position + direction * length - lower.position);
        }

        internal static void Turn(Transform bone, Vector3 from, Vector3 to) => bone.rotation = Quaternion.FromToRotation(from, to) * bone.rotation;

        string IDebugInfo.DebugTitle => "Limb IK";
        int IDebugInfo.DebugOrder => 47;
        void IDebugInfo.Describe(DebugPage page)
        {
            foreach (var chain in chains)
            {
                if (chain == null || chain.share <= 0f) continue;
                float missing = (chain.goal - chain.end.position).magnitude;
                page.Row(chain.limb.ToString(), $"{(chain.Now == null ? "lets go" : chain.Now.Name ?? "a place")}, {chain.share * 100f:0}%{(missing > 0.01f ? $", {missing * 100f:0} cm short" : "")}", missing > 0.01f ? DebugPage.Quiet : DebugPage.Good);
                page.Path(DebugPage.Good, chain.end.position, chain.shownPosition);
            }
            if (HipShift.sqrMagnitude > 1e-6f) page.Row("Hips moved", $"{HipShift.magnitude * 100f:0} cm");
        }
    }
}

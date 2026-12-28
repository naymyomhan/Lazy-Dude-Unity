using UnityEngine;

namespace LazyDude.Animation
{
    /// <summary>
    /// Keeps the feet out of the ground. Every change of the pose that knows joints and not places, such as the
    /// <see cref="PoseInertializer"/>, may leave a foot below the ground for a moment, and so may a clip. This comes after all of
    /// them: a foot whose sole is too low is put on the ground and the knee bends for it. A foot that is on or above the
    /// ground stays as it is, so it changes nothing else and also works in the air. To put the feet of somebody who
    /// stands on a slope down on it, use <see cref="FootPlacement"/>. Sits next to the Animator of a Humanoid.
    /// </summary>
    [DefaultExecutionOrder(-34)]   // after everything that turns the joints
    [RequireComponent(typeof(Animator)), DisallowMultipleComponent, AddComponentMenu("LazyDude/Foot Clearance")]
    public class FootClearance : MonoBehaviour, IPoseModifier, IDebugInfo
    {
        [Tooltip("What the feet stand on.")]
        [SerializeField] LayerMask ground = 1;
        [Tooltip("Ground that is higher than this over the feet of the character is a wall for it, and is left alone. Metres, for a character of size 1.")]
        [SerializeField, Min(0f)] float highest = 0.4f;
        [Tooltip("End of the heel behind the ankle, in metres.")]
        [SerializeField, Min(0f)] float heel = 0.055f;
        [Tooltip("Tip of the shoe in front of the ball of the foot, in metres.")]
        [SerializeField, Min(0f)] float toe = 0.07f;
        [Tooltip("Width of the shoe at the ball of the foot, in metres. The heel and the tip are narrower.")]
        [SerializeField, Min(0.01f)] float width = 0.13f;

        // Without a bone for the toes the ball of the foot is so far in front of the ankle.
        const float BallOfFoot = 0.12f;
        // The shape of a shoe: how wide the heel and the tip are for the width at the ball, and how round its edges are.
        const float HeelWidth = 0.46f, TipWidth = 0.65f, Roundness = 0.115f;
        // The edge of a step moves a foot no more than this at once, and the rest of it fades in so many seconds.
        const float Edge = 0.02f, EdgeTime = 0.1f;

        class Foot
        {
            public Leg leg;
            // Balls that touch the edge of the sole from within, so it is right for a foot that is turned any way.
            public (Transform bone, Vector3 place)[] sole;   // in the directions of the bone, in metres of the model
            public bool wasOnGround;
            public Plane under;
            public float edge, lift;
        }

        readonly Foot[] feet = new Foot[2];
        ActorClock clock;

        /// <summary>How far a foot is lifted in this frame, in metres.</summary>
        public float LiftOf(Limb foot) => feet[foot == Limb.LeftFoot ? 0 : 1]?.lift ?? 0f;

        void Awake()
        {
            clock = ActorClock.Of(this);
            var animator = GetComponent<Animator>();
            if (!animator.isHuman) { Debug.LogError($"{name}: Foot Clearance needs a Humanoid.", this); enabled = false; return; }
            var rest = new RestPose(animator);
            feet[0] = Make(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes);
            feet[1] = Make(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, HumanBodyBones.RightToes);

            Foot Make(HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones end, HumanBodyBones toes)
            {
                var foot = new Foot { leg = new Leg(animator, rest, upper, lower, end) };
                Transform ankle = foot.leg.Ankle;
                var front = animator.GetBoneTransform(toes);
                Vector3 back = LazyMath.Flat(rest.Of(ankle).position), ball = front ? LazyMath.Flat(rest.Of(front).position) : back + Vector3.forward * BallOfFoot;
                Vector3 ahead = (ball - back).normalized, side = Vector3.Cross(Vector3.up, ahead);
                if (!front) front = ankle;
                foot.sole = new[]
                {
                    On(ankle, back - ahead * (heel - Round), HeelWidth), On(ankle, back - ahead * (heel - Round), -HeelWidth),
                    On(front, ball, 1f), On(front, ball, -1f),
                    On(front, ball + ahead * (toe - Round), TipWidth), On(front, ball + ahead * (toe - Round), -TipWidth),
                };
                return foot;

                (Transform, Vector3) On(Transform bone, Vector3 place, float toSide)
                {
                    var pose = rest.Of(bone);
                    place += side * (toSide * width * 0.5f - Mathf.Sign(toSide) * Round) + Vector3.up * Round;
                    return (bone, Quaternion.Inverse(pose.rotation) * (place - pose.position));
                }
            }
        }

        float Round => width * Roundness;

        void OnDisable() { foreach (var foot in feet) if (foot != null) (foot.wasOnGround, foot.edge, foot.lift) = (false, 0f, 0f); }

        void LateUpdate() => Clear(clock.Delta());

        internal void Clear(float dt)
        {
            foreach (var foot in feet)
            {
                foot.lift = Mathf.Max(0f, Missing(foot, dt));
                if (foot.lift > 0f) foot.leg.MoveAnkle(foot.leg.Ankle.position + Vector3.up * foot.lift);
            }
        }

        // Metres from the lowest place of the sole up to the ground; less than 0 when it is above.
        float Missing(Foot foot, float dt)
        {
            float scale = transform.lossyScale.y, most = highest * scale, level = transform.position.y;
            Vector3 middle = (Point(foot.sole[0]) + Point(foot.sole[1]) + Point(foot.sole[2]) + Point(foot.sole[3])) * 0.25f;
            foot.edge = Mathf.MoveTowards(foot.edge, 0f, dt / EdgeTime * most);
            bool found = Physics.Raycast(new Vector3(middle.x, level + most, middle.z), Vector3.down, out var hit, most * 2f, ground, QueryTriggerInteraction.Ignore);
            if (!found) { (foot.wasOnGround, foot.edge) = (false, 0f); return -1f; }

            var under = new Plane(hit.normal, hit.point);
            if (foot.wasOnGround && StepOf(foot.under, middle, hit.point.y) is var step && Mathf.Abs(step) <= most) foot.edge -= step;
            (foot.wasOnGround, foot.under) = (true, under);

            float missing = float.NegativeInfinity;
            foreach (var part in foot.sole) missing = Mathf.Max(missing, (Round * scale - under.GetDistanceToPoint(Point(part))) / under.normal.y);
            return missing + foot.edge;

            Vector3 Point((Transform bone, Vector3 place) part) => part.bone.position + part.bone.rotation * (part.place * scale);
        }

        /// <summary>How much higher the ground is than where the ground of the last frame would go on; 0 without an edge in between.</summary>
        internal static float StepOf(in Plane last, Vector3 point, float height)
        {
            if (last.normal.y <= 0f) return 0f;   // there was none
            float step = height - (point.y - last.GetDistanceToPoint(point) / last.normal.y);
            return Mathf.Abs(step) > Edge ? step : 0f;
        }

        string IDebugInfo.DebugTitle => "Foot Clearance";
        int IDebugInfo.DebugOrder => 48;
        void IDebugInfo.Describe(DebugPage page)
        {
            if (feet[0] != null && feet[0].lift > 0.001f) page.Row("Left foot", $"{feet[0].lift * 100f:0} cm up");
            if (feet[1] != null && feet[1].lift > 0.001f) page.Row("Right foot", $"{feet[1].lift * 100f:0} cm up");
        }
    }
}

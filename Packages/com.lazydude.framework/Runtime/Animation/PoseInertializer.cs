using UnityEngine;

namespace LazyDude.Animation
{
    /// <summary>
    /// Smooths pose changes without cross-fading. The Animator switches to a new state at once; this component remembers how the
    /// character was posed and moving, and lets the difference to the new pose die out. Unlike a cross-fade it keeps
    /// the speed of every bone, and it can be interrupted at any moment without a jump. The feet of a Humanoid go from their old
    /// height to the new one and not below, as they would when only the angles of the hips and the knees changed. The length of
    /// its legs is carried over too: Foot IK stretches them a little.
    /// </summary>
    [DefaultExecutionOrder(-40)]   // after the other pose corrections, before weapons read the hand position
    [RequireComponent(typeof(Animator))]
    public class PoseInertializer : MonoBehaviour, IPoseModifier
    {
        [Tooltip("Degrees per second a bone may carry over into the new pose.")]
        [SerializeField] float maxCarriedSpeed = 2000f;
        [Tooltip("First bone of the body. Empty: the hips of a Humanoid.")]
        [SerializeField] Transform hips;

        // Between two steps a leg that only turns takes its foot along an arc, through the ground. So the height of the foot
        // fades by itself as well, and where the arc is lower, the knee bends.
        Leg[] legs = System.Array.Empty<Leg>();
        CarriedPosition[] heights = System.Array.Empty<CarriedPosition>();

        // Foot IK of a clip moves the knee and the ankle away from the joint above, by the Leg Stretch of the avatar.
        static readonly HumanBodyBones[] Stretching = { HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot };
        Transform[] joints = System.Array.Empty<Transform>();
        CarriedPosition[] places = System.Array.Empty<CarriedPosition>();

        Transform[] bones;
        CarriedRotation[] rotations;
        CarriedPosition hipsPosition;
        float requested, decay;
        bool hasHistory, active;

        ActorClock clock;

        void Awake()
        {
            clock = ActorClock.Of(this);
            var animator = GetComponent<Animator>();
            if (!hips) hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            bones = hips.GetComponentsInChildren<Transform>();
            rotations = new CarriedRotation[bones.Length];
            if (!animator.isHuman) return;
            var rest = new RestPose(animator);
            legs = new[]
            {
                new Leg(animator, rest, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot),
                new Leg(animator, rest, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot),
            };
            heights = new CarriedPosition[legs.Length];
            joints = System.Array.ConvertAll(Stretching, animator.GetBoneTransform);
            places = new CarriedPosition[joints.Length];
        }

        void OnDisable() => hasHistory = active = false;

        /// <summary>
        /// Call in the frame that changes the pose. The old pose is gone after <paramref name="duration"/> seconds. Calls in
        /// many frames in a row are fine: what is left of the older changes goes on fading.
        /// </summary>
        public void Request(float duration) => requested = Mathf.Max(requested, duration, 0.01f);

        void LateUpdate() => Smooth(clock.Delta());

        internal void Smooth(float dt)
        {
            if (dt <= 0f) { Hold(); return; }

            if (!hasHistory) Begin();
            else if (requested > 0f) Change(dt);
            else Step(dt);
            requested = 0f;
        }

        // No time passes, but the Animator writes its pose all the same. What was drawn last stays; a change waits.
        void Hold()
        {
            if (!hasHistory) return;
            Draw();
            if (active) LiftFeet();
        }

        void Draw()
        {
            for (int i = 0; i < bones.Length; i++) rotations[i].Draw(bones[i]);
            for (int i = 0; i < joints.Length; i++) joints[i].localPosition = places[i].Output;
            hips.localPosition = hipsPosition.Output;
        }

        Vector3 HeightOf(Leg leg) => new Vector3(0f, transform.InverseTransformPoint(leg.Ankle.position).y, 0f);

        void LiftFeet()
        {
            for (int i = 0; i < legs.Length; i++)
            {
                // A knee that was stretching when the pose changed goes on past the straight leg, and does not bend there.
                float missing = Mathf.Max(0f, heights[i].Output.y - HeightOf(legs[i]).y);
                if (missing > 1e-4f || legs[i].IsOverstretched) legs[i].MoveAnkle(legs[i].Ankle.position + transform.TransformVector(0f, missing, 0f));
            }
        }

        void Begin()
        {
            for (int i = 0; i < bones.Length; i++) rotations[i].Begin(bones[i].localRotation);
            hipsPosition.Begin(hips.localPosition);
            for (int i = 0; i < legs.Length; i++) heights[i].Begin(HeightOf(legs[i]));
            for (int i = 0; i < joints.Length; i++) places[i].Begin(joints[i].localPosition);
            hasHistory = true;
        }

        void Change(float dt)
        {
            for (int i = 0; i < legs.Length; i++) heights[i].Change(HeightOf(legs[i]), decay, dt);
            for (int i = 0; i < bones.Length; i++) rotations[i].Change(rotations[i].Raw(bones[i].localRotation), decay, dt);
            for (int i = 0; i < joints.Length; i++) places[i].Change(joints[i].localPosition, decay, dt);
            hipsPosition.Change(hips.localPosition, decay, dt);
            Draw();
            LiftFeet();
            decay = 4.74f / requested;   // critically damped: 5% is left after the duration
            active = true;
        }

        void Step(float dt)
        {
            for (int i = 0; i < legs.Length; i++) heights[i].Step(HeightOf(legs[i]), decay, dt);
            float largest = 0f, farthest = 0f;
            for (int i = 0; i < bones.Length; i++)
            {
                rotations[i].Step(rotations[i].Raw(bones[i].localRotation), decay, maxCarriedSpeed, dt);
                largest = Mathf.Max(largest, rotations[i].Distance);
            }
            for (int i = 0; i < joints.Length; i++)
            {
                places[i].Step(joints[i].localPosition, decay, dt);
                farthest = Mathf.Max(farthest, places[i].Distance);
            }
            hipsPosition.Step(hips.localPosition, decay, dt);
            farthest = Mathf.Max(farthest, hipsPosition.Distance);
            if (!active) return;

            if (largest < 0.1f && farthest < 1e-4f)
            {
                active = false;
                for (int i = 0; i < bones.Length; i++) rotations[i].Settle();
                hipsPosition.Settle();
                for (int i = 0; i < legs.Length; i++) heights[i].Settle();
                for (int i = 0; i < joints.Length; i++) places[i].Settle();
            }
            Draw();
            LiftFeet();
        }
    }
}

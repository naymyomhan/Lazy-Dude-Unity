using UnityEngine;

namespace LazyDude.Animation
{
    /// <summary>
    /// Smooths pose changes without cross-fading. The Animator switches to a new state at once; this component remembers how the
    /// character was posed and moving, and lets the difference to the new pose die out. Unlike a cross-fade it keeps
    /// the speed of every bone, and it can be interrupted at any moment without a jump.
    /// </summary>
    [DefaultExecutionOrder(-40)]   // after the other pose corrections, before weapons read the hand position
    [RequireComponent(typeof(Animator))]
    public class PoseInertializer : MonoBehaviour, IPoseModifier
    {
        [Tooltip("Degrees per second a bone may carry over into the new pose.")]
        [SerializeField] float maxCarriedSpeed = 2000f;
        [Tooltip("First bone of the body. Empty: the hips of a Humanoid.")]
        [SerializeField] Transform hips;

        Transform[] bones;
        CarriedRotation[] rotations;
        CarriedPosition hipsPosition;
        float requested, decay;
        bool hasHistory, active;

        ActorClock clock;

        void Awake()
        {
            clock = ActorClock.Of(this);
            if (!hips) hips = GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Hips);
            bones = hips.GetComponentsInChildren<Transform>();
            rotations = new CarriedRotation[bones.Length];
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
            for (int i = 0; i < bones.Length; i++) rotations[i].Draw(bones[i]);
            hips.localPosition = hipsPosition.Output;
        }

        void Begin()
        {
            for (int i = 0; i < bones.Length; i++) rotations[i].Begin(bones[i].localRotation);
            hipsPosition.Begin(hips.localPosition);
            hasHistory = true;
        }

        void Change(float dt)
        {
            for (int i = 0; i < bones.Length; i++)
            {
                rotations[i].Change(rotations[i].Raw(bones[i].localRotation), decay, dt);
                rotations[i].Draw(bones[i]);
            }
            hipsPosition.Change(hips.localPosition, decay, dt);
            hips.localPosition = hipsPosition.Output;
            decay = 4.74f / requested;   // critically damped: 5% is left after the duration
            active = true;
        }

        void Step(float dt)
        {
            float largest = 0f;
            for (int i = 0; i < bones.Length; i++)
            {
                rotations[i].Step(rotations[i].Raw(bones[i].localRotation), decay, maxCarriedSpeed, dt);
                largest = Mathf.Max(largest, rotations[i].Distance);
            }
            hipsPosition.Step(hips.localPosition, decay, dt);
            if (!active) return;

            if (largest < 0.1f && hipsPosition.Distance < 1e-4f)
            {
                active = false;
                for (int i = 0; i < bones.Length; i++) rotations[i].Settle();
                hipsPosition.Settle();
            }
            for (int i = 0; i < bones.Length; i++) rotations[i].Draw(bones[i]);
            hips.localPosition = hipsPosition.Output;
        }
    }
}

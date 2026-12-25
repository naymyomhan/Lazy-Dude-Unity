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

        struct Bone
        {
            public Transform transform;
            public Quaternion raw, output;
            public Vector3 outputSpeed;   // rotation vector, degrees per second
            public Vector3 offset, offsetSpeed;
        }

        Bone[] bones;
        Vector3 hipsRaw, hipsOutput, hipsOutputSpeed, hipsOffset, hipsOffsetSpeed;
        float requested, decay;
        bool hasHistory, needsRawSpeed, active;

        ActorClock clock;

        void Awake()
        {
            clock = ActorClock.Of(this);
            if (!hips) hips = GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Hips);
            var transforms = hips.GetComponentsInChildren<Transform>();
            bones = new Bone[transforms.Length];
            for (int i = 0; i < bones.Length; i++) bones[i].transform = transforms[i];
        }

        void OnDisable() => hasHistory = active = false;

        /// <summary>Call in the frame that changes the pose. The old pose is gone after <paramref name="duration"/> seconds.</summary>
        public void Request(float duration) => requested = Mathf.Max(requested, duration, 0.01f);

        void LateUpdate()
        {
            float dt = clock.Delta();
            if (dt <= 0f) return;

            bool start = requested > 0f && hasHistory;
            if (start)
            {
                decay = 4.74f / requested;   // critically damped: 5% is left after the duration
                active = needsRawSpeed = true;
            }
            requested = 0f;

            float largest = 0f;
            for (int i = 0; i < bones.Length; i++)
            {
                ref var bone = ref bones[i];
                Quaternion read = bone.transform.localRotation;
                // A bone without a curve still holds what was written last frame.
                Quaternion raw = hasHistory && read == bone.output ? bone.raw : read;
                if (start)
                    bone.offset = RotationVector(FromVector(bone.outputSpeed * dt) * bone.output * Quaternion.Inverse(raw));
                else if (active)
                {
                    if (needsRawSpeed)
                        bone.offsetSpeed = Vector3.ClampMagnitude(bone.outputSpeed - RotationVector(raw * Quaternion.Inverse(bone.raw)) / dt, maxCarriedSpeed);
                    Decay(ref bone.offset, ref bone.offsetSpeed, dt);
                    largest = Mathf.Max(largest, bone.offset.sqrMagnitude);
                }

                Quaternion output = active ? FromVector(bone.offset) * raw : raw;
                bone.outputSpeed = hasHistory ? RotationVector(output * Quaternion.Inverse(bone.output)) / dt : Vector3.zero;
                bone.raw = raw;
                bone.output = output;
                if (active) bone.transform.localRotation = output;
            }

            Vector3 position = hips.localPosition;
            if (start) hipsOffset = hipsOutput + hipsOutputSpeed * dt - position;
            else if (active)
            {
                if (needsRawSpeed) hipsOffsetSpeed = hipsOutputSpeed - (position - hipsRaw) / dt;
                Decay(ref hipsOffset, ref hipsOffsetSpeed, dt);
            }
            Vector3 hipsNow = active ? position + hipsOffset : position;
            hipsOutputSpeed = hasHistory ? (hipsNow - hipsOutput) / dt : Vector3.zero;
            hipsRaw = position;
            hipsOutput = hipsNow;
            if (active) hips.localPosition = hipsNow;

            hasHistory = true;
            if (start) return;
            needsRawSpeed = false;
            if (active && largest < 0.01f && hipsOffset.sqrMagnitude < 1e-8f) active = false;
        }

        // Exact step of a critically damped spring towards zero.
        void Decay(ref Vector3 offset, ref Vector3 speed, float dt)
        {
            Vector3 push = speed + decay * offset;
            float left = Mathf.Exp(-decay * dt);
            offset = (offset + push * dt) * left;
            speed = (speed - decay * dt * push) * left;
        }

        static Vector3 RotationVector(Quaternion q)
        {
            if (q.w < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
            var axis = new Vector3(q.x, q.y, q.z);
            float sine = axis.magnitude;
            return sine < 1e-6f ? Vector3.zero : axis * (2f * Mathf.Atan2(sine, q.w) * Mathf.Rad2Deg / sine);
        }

        static Quaternion FromVector(Vector3 v)
        {
            float angle = v.magnitude;
            return angle < 1e-5f ? Quaternion.identity : Quaternion.AngleAxis(angle, v / angle);
        }
    }
}

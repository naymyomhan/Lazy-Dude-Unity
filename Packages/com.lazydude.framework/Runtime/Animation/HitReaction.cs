using System.Collections.Generic;
using UnityEngine;

namespace LazyDude.Animation
{
    /// <summary>
    /// Lets the body give way to a hit, on top of any animation: the bones near the hit are pushed and swing back like
    /// springs. The push is worked out from where and how hard it was, so every hit looks different. Sits next to the
    /// Animator of a Humanoid.
    /// </summary>
    [DefaultExecutionOrder(-39)]   // after the inertializer, which would smooth the push away; before LimbIK, so that a hand still holds what it holds
    [RequireComponent(typeof(Animator)), DisallowMultipleComponent, AddComponentMenu("LazyDude/Hit Reaction")]
    public class HitReaction : MonoBehaviour, IPoseModifier
    {
        [Tooltip("Makes all pushes stronger or weaker.")]
        [SerializeField, Min(0f)] float strength = 1f;
        [Tooltip("Swings per second. High is stiff.")]
        [SerializeField, Range(0.5f, 10f)] float frequency = 2.5f;
        [Tooltip("How fast the swinging ends. Low swings several times, 1 not at all.")]
        [SerializeField, Range(0.1f, 0.99f)] float damping = 0.6f;
        [Tooltip("Farthest a bone may be bent, in degrees.")]
        [SerializeField, Range(0f, 90f)] float maxAngle = 30f;

        // Weight in kg and reach in metres of what hangs on the joint, for an adult of about 75 kg.
        static readonly (HumanBodyBones bone, float mass, float reach)[] Parts =
        {
            (HumanBodyBones.Spine, 38f, 0.35f), (HumanBodyBones.Chest, 30f, 0.32f), (HumanBodyBones.UpperChest, 26f, 0.3f), (HumanBodyBones.Neck, 6f, 0.2f), (HumanBodyBones.Head, 5f, 0.16f),
            (HumanBodyBones.LeftUpperArm, 4f, 0.35f), (HumanBodyBones.LeftLowerArm, 2f, 0.25f), (HumanBodyBones.RightUpperArm, 4f, 0.35f), (HumanBodyBones.RightLowerArm, 2f, 0.25f),
        };

        // Farther from the middle of the trunk a blow does not take hold of it: what meets a stretched arm arrives at the shoulder.
        const float HalfWidth = 0.2f;

        class Joint
        {
            public Transform bone, end;
            public float reach, inertia;
            public bool trunk;
            public Vector3 offset, speed;   // rotation vectors in the space of the character, in radians
        }

        readonly List<Joint> joints = new List<Joint>();
        ActorClock clock;
        bool active;

        /// <summary>Makes all pushes stronger or weaker.</summary>
        public float Strength { get => strength; set => strength = Mathf.Max(0f, value); }
        /// <summary>Swings per second. High is stiff: the body gives way less, and is back sooner.</summary>
        public float Frequency { get => frequency; set => frequency = Mathf.Max(0.1f, value); }
        /// <summary>How fast the swinging ends. Low swings several times, 1 not at all.</summary>
        public float Damping { get => damping; set => damping = Mathf.Clamp(value, 0.1f, 0.99f); }
        /// <summary>Farthest a bone may be bent, in degrees.</summary>
        public float MaxAngle { get => maxAngle; set => maxAngle = Mathf.Clamp(value, 0f, 90f); }
        /// <summary>The body still swings.</summary>
        public bool IsActive => active;

        void Awake()
        {
            clock = ActorClock.Of(this);
            var animator = GetComponent<Animator>();
            if (!animator.isHuman) { Debug.LogError($"{name}: Hit Reaction needs a Humanoid.", this); enabled = false; return; }
            foreach (var (part, mass, reach) in Parts)
                if (animator.GetBoneTransform(part) is { } bone) joints.Add(new Joint { bone = bone, reach = reach, inertia = mass * reach * reach, trunk = part is HumanBodyBones.Spine or HumanBodyBones.Chest or HumanBodyBones.UpperChest });
            foreach (var joint in joints)
                joint.end = joints.Find(j => j != joint && j.bone.IsChildOf(joint.bone))?.bone ?? (joint.bone.childCount > 0 ? joint.bone.GetChild(0) : joint.bone);
        }

        void OnDisable()
        {
            foreach (var joint in joints) joint.offset = joint.speed = Vector3.zero;
            active = false;
        }

        /// <summary>
        /// Pushes the body. The trunk always goes along with the push, by the same angle wherever the blow meets it; a blow beside its middle
        /// turns it as well. A head or an arm that is hit is flung on top of that.
        /// </summary>
        /// <param name="point">Where it was hit.</param>
        /// <param name="impulse">Direction and strength in N·s; a sword blow has about 20 to 40.</param>
        public void AddHit(Vector3 point, Vector3 impulse)
        {
            if (!isActiveAndEnabled || joints.Count == 0) return;
            Joint nearest = null;
            float best = float.MaxValue;
            foreach (var joint in joints)
            {
                float distance = DistanceTo(point, joint.bone.position, joint.end.position);
                if (distance < best) (best, nearest) = (distance, joint);
            }
            var (first, last) = (joints.Find(j => j.trunk), joints.FindLast(j => j.trunk));
            Vector3 along = (last.end.position - first.bone.position).normalized;
            float highest = maxAngle * Mathf.Deg2Rad * frequency * 2f * Mathf.PI;
            foreach (var joint in joints)
            {
                Vector3 spin, arm = point - joint.bone.position;
                if (joint.trunk)
                {
                    // The legs and muscles hold it, so it does not spin around like a loose stick, which a blow below a joint would tip over towards the one who strikes.
                    Vector3 side = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(arm, along), HalfWidth);
                    spin = Vector3.Cross(along * joint.reach, impulse) + Vector3.Project(Vector3.Cross(side, impulse), along);
                }
                // The hit part and what it hangs on; each turns around its own joint.
                else if (joint == nearest || nearest.bone.IsChildOf(joint.bone)) spin = Vector3.Cross(arm, impulse);
                else continue;
                joint.speed = Vector3.ClampMagnitude(joint.speed + transform.InverseTransformDirection(spin) * (strength / joint.inertia), highest);
            }
            active = true;
        }

        static float DistanceTo(Vector3 point, Vector3 a, Vector3 b)
        {
            Vector3 way = b - a;
            float t = way.sqrMagnitude < 1e-8f ? 0f : Mathf.Clamp01(Vector3.Dot(point - a, way) / way.sqrMagnitude);
            return Vector3.Distance(point, a + way * t);
        }

        void LateUpdate() => Swing(clock.Delta());

        internal void Swing(float dt)
        {
            if (!active) return;
            float still = 0f, limit = maxAngle * Mathf.Deg2Rad;
            foreach (var joint in joints)
            {
                Spring(ref joint.offset, ref joint.speed, dt);
                joint.offset = Vector3.ClampMagnitude(joint.offset, limit);
                still = Mathf.Max(still, joint.offset.sqrMagnitude + joint.speed.sqrMagnitude * 0.01f);
                float angle = joint.offset.magnitude;
                if (angle > 1e-5f) joint.bone.rotation = Quaternion.AngleAxis(angle * Mathf.Rad2Deg, transform.TransformDirection(joint.offset / angle)) * joint.bone.rotation;
            }
            if (still < 1e-6f) OnDisable();
        }

        // Exact step of a damped spring, so the frame rate does not matter.
        void Spring(ref Vector3 offset, ref Vector3 speed, float dt)
        {
            float natural = frequency * 2f * Mathf.PI, decay = damping * natural, wave = natural * Mathf.Sqrt(1f - damping * damping);
            float left = Mathf.Exp(-decay * dt), cos = Mathf.Cos(wave * dt), sin = Mathf.Sin(wave * dt);
            Vector3 b = (speed + decay * offset) / wave, a = offset;
            offset = left * (a * cos + b * sin);
            speed = left * ((b * wave - decay * a) * cos - (a * wave + decay * b) * sin);
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace LazyDude.Animation
{
    /// <summary>
    /// Turns spine, neck and head so that a Humanoid looks at something, on top of what the clip does. Sits next to the
    /// Animator. Somebody behind the back is not followed: the head then goes back to the clip.
    /// </summary>
    [DefaultExecutionOrder(-45)]   // after the hips were turned, before the inertializer smooths the pose
    [RequireComponent(typeof(Animator)), DisallowMultipleComponent, AddComponentMenu("LazyDude/Look At")]
    public class LookAt : MonoBehaviour, IPoseModifier, IDebugInfo
    {
        [Tooltip("How far to the side it looks, in degrees from where the body faces.")]
        [SerializeField, Range(0f, 120f)] float maxYaw = 75f;
        [Tooltip("How far up and down it looks.")]
        [SerializeField, Range(0f, 80f)] float maxPitch = 40f;
        [Tooltip("Farther to the side than this, it no longer tries.")]
        [SerializeField, Range(0f, 180f)] float giveUpYaw = 110f;
        [Tooltip("How much of the turning the spine does. The rest is for neck and head.")]
        [SerializeField, Range(0f, 1f)] float bodyShare = 0.25f;
        [Tooltip("About the seconds until it has turned.")]
        [SerializeField, Min(0.01f)] float smoothTime = 0.2f;
        [Tooltip("Fastest turning in degrees per second.")]
        [SerializeField, Min(1f)] float maxSpeed = 360f;

        // Below this angle beyond the limit nothing changes, so that it does not nod in and out.
        const float Hysteresis = 10f;

        readonly List<(Transform bone, float share)> chain = new List<(Transform, float)>();
        Transform head;
        Vector3 headForward;
        Vector2 offset, speed;
        bool looking;
        ActorClock clock;

        /// <summary>What it looks at; null for nothing.</summary>
        public Transform Target { get; set; }
        /// <summary>A place it looks at; goes before <see cref="Target"/>.</summary>
        public Vector3? Point { get; set; }
        /// <summary>How much of the way it turns: 0 leaves the clip as it is, for example during an attack.</summary>
        public float Weight { get; set; } = 1f;
        /// <summary>It has something to look at and the angle allows it.</summary>
        public bool IsLooking => looking;
        /// <summary>Degrees that the head is turned away from the clip: to the right, and down.</summary>
        public Vector2 Offset => offset;

        void Awake()
        {
            clock = ActorClock.Of(this);
            var animator = GetComponent<Animator>();
            head = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            if (!head) { Debug.LogError($"{name}: Look At needs a Humanoid.", this); enabled = false; return; }
            // The model stands straight before its first clip, so its head looks where the body does.
            headForward = Quaternion.Inverse(head.rotation) * transform.forward;

            var body = new List<Transform>();
            foreach (var bone in new[] { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest }) if (animator.GetBoneTransform(bone) is { } found) body.Add(found);
            var neck = animator.GetBoneTransform(HumanBodyBones.Neck);
            for (int i = 0; i < body.Count; i++) chain.Add((body[i], bodyShare * (i + 1) / body.Count));
            if (neck) chain.Add((neck, Mathf.Lerp(body.Count > 0 ? bodyShare : 0f, 1f, 0.4f)));
            chain.Add((head, 1f));
        }

        void OnDisable() => (offset, speed, looking) = (Vector2.zero, Vector2.zero, false);

        void LateUpdate() => Turn(clock.Delta());

        internal void Turn(float dt)
        {
            Vector2 clip = Angles(head.rotation * headForward), wanted = Vector2.zero;
            looking = Weight > 0f && Find(out var goal) && Reaches(goal, out wanted);
            if (looking) wanted = new Vector2(Mathf.DeltaAngle(clip.x, wanted.x), wanted.y - clip.y) * Mathf.Clamp01(Weight);
            else wanted = Vector2.zero;
            if (dt > 0f) offset = Vector2.SmoothDamp(offset, wanted, ref speed, smoothTime, maxSpeed, dt);
            if (offset.sqrMagnitude < 1e-4f) return;

            // Every bone takes the head a part of the way; the head itself does what is left, so the end is exact.
            Quaternion body = transform.rotation, fromBody = Quaternion.Inverse(body);
            foreach (var (bone, share) in chain)
            {
                Vector2 now = Angles(head.rotation * headForward), then = clip + offset * share;
                bone.rotation = body * Quaternion.Euler(then.y, then.x, 0f) * Quaternion.Inverse(Quaternion.Euler(now.y, now.x, 0f)) * fromBody * bone.rotation;
            }
        }

        bool Find(out Vector3 goal)
        {
            goal = Point ?? (Target ? Target.position : Vector3.zero);
            return Point != null || Target;
        }

        bool Reaches(Vector3 goal, out Vector2 angles)
        {
            angles = Angles(goal - head.position);
            if (Mathf.Abs(angles.x) > giveUpYaw - (looking ? 0f : Hysteresis)) return false;
            angles = new Vector2(Mathf.Clamp(angles.x, -maxYaw, maxYaw), Mathf.Clamp(angles.y, -maxPitch, maxPitch));
            return true;
        }

        // Degrees to the right and down, seen from the body.
        Vector2 Angles(Vector3 direction)
        {
            var local = transform.InverseTransformDirection(direction);
            return new Vector2(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg);
        }

        string IDebugInfo.DebugTitle => "Look At";
        int IDebugInfo.DebugOrder => 45;
        void IDebugInfo.Describe(DebugPage page)
        {
            page.Row("Looks at", looking ? Point != null ? "a point" : Target.name : "nothing", looking ? DebugPage.Good : DebugPage.Quiet);
            page.Row("Turned", $"{offset.x:0}° side, {-offset.y:0}° up");
            if (looking && head) page.Path(DebugPage.Good, head.position, Point ?? Target.position);
        }
    }
}

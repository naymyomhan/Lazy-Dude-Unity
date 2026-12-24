using System;
using System.Collections.Generic;
using UnityEngine;

namespace LazyDude.Animation
{
    /// <summary>Who moves the body.</summary>
    public enum RagdollState
    {
        /// <summary>The Animator.</summary>
        Animated,
        /// <summary>Physics.</summary>
        Falling,
        /// <summary>The Animator again, while the fallen pose fades.</summary>
        GettingUp,
    }

    /// <summary>
    /// Hands the body over to physics and back. Build the bodies and joints with the button in its Inspector. Sits next to
    /// the Animator.
    /// </summary>
    [DefaultExecutionOrder(100)]   // reads the finished pose
    [RequireComponent(typeof(Animator)), DisallowMultipleComponent, AddComponentMenu("LazyDude/Ragdoll")]
    public class Ragdoll : MonoBehaviour, IDebugInfo, IValidated
    {
        [Tooltip("Body of the hips. The Build button sets it.")]
        [SerializeField] Rigidbody hips;
        [Tooltip("Body of the head. The Build button sets it.")]
        [SerializeField] Rigidbody head;
        [Tooltip("Seconds in which the fallen pose fades when it gets up.")]
        [SerializeField, Min(0f)] float blendBack = 0.4f;
        [Tooltip("Freezes the body when it has come to rest, which costs nothing any more.")]
        [SerializeField] bool freezeAtRest = true;

        const float RestSpeed = 0.15f, RestTime = 0.5f;

        static readonly RaycastHit[] Hits = new RaycastHit[24];

        struct Part { public Rigidbody body; public Vector3 position; public Quaternion rotation; public Vector3 speed, spin; }

        Part[] parts = Array.Empty<Part>();
        Collider[] colliders = Array.Empty<Collider>();
        Transform[] bones = Array.Empty<Transform>();
        Quaternion[] fallen = Array.Empty<Quaternion>();
        readonly List<Behaviour> switchedOff = new List<Behaviour>();
        Pose fallenHips;
        Vector3 hipsForward;
        Animator animator;
        Transform character;
        float restingFor, upFor;
        bool hasHistory;

        /// <summary>Who moves the body now.</summary>
        public RagdollState State { get; private set; }
        /// <summary>It fell and has come to rest.</summary>
        public bool IsAtRest { get; private set; }
        /// <summary>It fell and has come to rest.</summary>
        public event Action CameToRest;
        /// <summary>The hips; while it falls, the character is where they are.</summary>
        public Rigidbody Hips => hips;
        /// <summary>It lies on its stomach; decides which clip gets it up.</summary>
        public bool IsFaceDown => hips && Vector3.Dot(hips.transform.rotation * hipsForward, Vector3.up) < 0f;

        void Awake()
        {
            animator = GetComponent<Animator>();
            character = GetComponentInParent<IRootMotionReceiver>()?.transform ?? transform;
            if (!hips) { Debug.LogError($"{name}: the ragdoll has no bodies. Press Build in its Inspector.", this); enabled = false; return; }
            hipsForward = Quaternion.Inverse(hips.transform.rotation) * transform.forward;
            var bodies = hips.GetComponentsInChildren<Rigidbody>();
            parts = new Part[bodies.Length];
            for (int i = 0; i < bodies.Length; i++) parts[i].body = bodies[i];
            var found = new List<Collider>();
            foreach (var collider in hips.GetComponentsInChildren<Collider>()) if (collider.attachedRigidbody && Array.IndexOf(bodies, collider.attachedRigidbody) >= 0) found.Add(collider);
            colliders = found.ToArray();
            bones = hips.GetComponentsInChildren<Transform>();
            fallen = new Quaternion[bones.Length];
            Loosen(false);
        }

        void Loosen(bool loose)
        {
            // The colliders are off while it is animated: nothing in the game should hit them.
            foreach (var collider in colliders) collider.enabled = loose;
            foreach (var part in parts)
            {
                part.body.isKinematic = !loose;
                part.body.interpolation = loose ? RigidbodyInterpolation.Interpolate : RigidbodyInterpolation.None;
            }
        }

        /// <summary>Lets go of the body: it goes on with the movement that it has.</summary>
        /// <param name="impulse">A push in N·s, for example of the last blow.</param>
        /// <param name="point">Where it is pushed; the nearest part gets it. Null pushes the hips.</param>
        public void Fall(Vector3 impulse = default, Vector3? point = null)
        {
            if (!hips || State == RagdollState.Falling) return;
            State = RagdollState.Falling;
            (IsAtRest, restingFor) = (false, 0f);
            foreach (var modifier in GetComponents<IPoseModifier>())
                if (modifier is Behaviour { enabled: true } behaviour) { behaviour.enabled = false; switchedOff.Add(behaviour); }
            animator.enabled = false;
            Loosen(true);
            // The bodies start inside the capsule of the character, which would throw them out. Asked each time, because
            // a weapon may have come into the hand.
            foreach (var own in character.GetComponentsInChildren<Collider>())
                if (Array.IndexOf(colliders, own) < 0) foreach (var collider in colliders) Physics.IgnoreCollision(collider, own);
            if (hasHistory) foreach (var part in parts) (part.body.linearVelocity, part.body.angularVelocity) = (part.speed, part.spin);

            var pushed = hips;
            if (point is { } at)
            {
                float best = float.MaxValue;
                foreach (var part in parts)
                    if ((part.body.worldCenterOfMass - at).sqrMagnitude is var distance && distance < best) (best, pushed) = (distance, part.body);
            }
            if (impulse != Vector3.zero) pushed.AddForceAtPosition(impulse, point ?? pushed.worldCenterOfMass, ForceMode.Impulse);
        }

        /// <summary>
        /// Where the character should stand to get up from here: on the ground below the hips. Lying on the back it looks
        /// to its feet, lying on the stomach to its head, as clips for getting up are made.
        /// </summary>
        /// <param name="ground">Layers it can stand on.</param>
        public Pose StandingPose(LayerMask ground)
        {
            Vector3 from = hips.transform.position, up = head ? LazyMath.Flat(head.transform.position - from) : transform.forward;
            if (up.sqrMagnitude < 1e-4f) up = transform.forward;
            var position = from;
            float nearest = float.MaxValue;
            int count = gameObject.scene.GetPhysicsScene().Raycast(from + Vector3.up * 0.5f, Vector3.down, Hits, 3f, ground, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (Hits[i].distance < nearest && !Hits[i].collider.transform.IsChildOf(character)) (nearest, position) = (Hits[i].distance, Hits[i].point);
            return new Pose(position, Quaternion.LookRotation(IsFaceDown ? up : -up));
        }

        /// <summary>Gives the body back to the Animator, which should begin a clip that gets up.</summary>
        /// <param name="ground">Layers it can stand on.</param>
        /// <param name="place">Moves the character to where it should stand, by its own way to teleport.</param>
        public void GetUp(LayerMask ground, Action<Pose> place)
        {
            if (State != RagdollState.Falling) return;
            var standing = StandingPose(ground);
            for (int i = 0; i < bones.Length; i++) fallen[i] = bones[i].localRotation;
            fallenHips = hips.transform.WorldPose();
            Loosen(false);
            place(standing);
            // The bones went along with the character.
            hips.transform.SetPositionAndRotation(fallenHips.position, fallenHips.rotation);
            foreach (var behaviour in switchedOff) if (behaviour) behaviour.enabled = true;
            switchedOff.Clear();
            animator.enabled = true;
            (State, upFor, IsAtRest, hasHistory) = (RagdollState.GettingUp, 0f, false, false);
        }

        void LateUpdate() => Follow(Time.deltaTime);

        internal void Follow(float dt)
        {
            if (dt <= 0f || !hips) return;
            if (State == RagdollState.Falling) { Rest(dt); return; }
            if (State == RagdollState.GettingUp) BlendBack(dt);
            // The speed of every part is known at any time, so a fall can begin at any time.
            for (int i = 0; i < parts.Length; i++)
            {
                ref var part = ref parts[i];
                Vector3 position = part.body.transform.position;
                Quaternion rotation = part.body.transform.rotation;
                if (hasHistory)
                {
                    part.speed = (position - part.position) / dt;
                    (rotation * Quaternion.Inverse(part.rotation)).ToAngleAxis(out float angle, out var axis);
                    part.spin = axis * (Mathf.DeltaAngle(0f, angle) * Mathf.Deg2Rad / dt);
                    if (!(part.spin.sqrMagnitude < 1e6f)) part.spin = Vector3.zero;   // no turning has no axis
                }
                (part.position, part.rotation) = (position, rotation);
            }
            hasHistory = true;
        }

        void Rest(float dt)
        {
            if (IsAtRest) return;
            float fastest = 0f;
            foreach (var part in parts) fastest = Mathf.Max(fastest, part.body.linearVelocity.magnitude);
            restingFor = fastest < RestSpeed ? restingFor + dt : 0f;
            if (restingFor < RestTime) return;
            IsAtRest = true;
            if (freezeAtRest) foreach (var part in parts) part.body.isKinematic = true;
            CameToRest?.Invoke();
        }

        void BlendBack(float dt)
        {
            upFor += dt;
            float share = blendBack > 0f ? Mathf.SmoothStep(0f, 1f, upFor / blendBack) : 1f;
            if (share >= 1f) { State = RagdollState.Animated; return; }
            var body = hips.transform;
            body.SetPositionAndRotation(Vector3.Lerp(fallenHips.position, body.position, share), Quaternion.Slerp(fallenHips.rotation, body.rotation, share));
            for (int i = 1; i < bones.Length; i++) bones[i].localRotation = Quaternion.Slerp(fallen[i], bones[i].localRotation, share);
        }

        /// <inheritdoc/>
        public void Validate(List<string> problems) { if (!hips) problems.Add("It has no bodies yet. Press Build."); }

        string IDebugInfo.DebugTitle => "Ragdoll";
        int IDebugInfo.DebugOrder => 46;
        void IDebugInfo.Describe(DebugPage page) => page.Row("Body", State switch { RagdollState.Animated => "animated", RagdollState.GettingUp => "gets up", _ => IsAtRest ? "at rest" : "falls" }, State == RagdollState.Animated ? DebugPage.Plain : DebugPage.Warn);
    }
}

using System.Collections.Generic;
using LazyDude.Abilities;
using LazyDude.AI;
using LazyDude.Animation;
using LazyDude.Gameplay;
using LazyDude.Tags;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace LazyDude.Samples
{
    /// <summary>
    /// The body that the player and the enemies share: it walks, plays montages, swings a sword, gives way to blows, falls
    /// and gets up. What it does is decided elsewhere: by abilities, by <see cref="ArenaPlayer"/> and by a state tree.
    /// </summary>
    [RequireComponent(typeof(CharacterController), typeof(AbilitySystemComponent), typeof(MontagePlayer))]
    [NoAutoStaticsCleanup]   // each fighter takes itself off the list
    public class Fighter : MonoBehaviour, IRootMotionReceiver, IPathMover, ITeleportable, IHittable
    {
        const float Acceleration = 22f, TurnSpeed = 600f, Gravity = 20f, LieTime = 0.6f, StepNoise = 7f;
        const int SweepSteps = 6;
        static readonly int Forward = Animator.StringToHash("Forward"), Right = Animator.StringToHash("Right");
        static readonly Collider[] Touched = new Collider[16];
        static readonly List<Fighter> all = new List<Fighter>();

        /// <summary>Every fighter in the scene.</summary>
        public static IReadOnlyList<Fighter> All => all;

        [Header("Parts")]
        [SerializeField, Required] AnimatorGraph graph;
        [SerializeField, Required] MotionWarping warping;
        [SerializeField, Required] HitReaction hitReaction;
        [SerializeField, Required] Ragdoll ragdoll;
        [SerializeField, Required] LookAt look;
        [SerializeField, Required] ClipEvents clipEvents;
        [SerializeField, Required, Tooltip("Lower end of the blade.")] Transform bladeStart;
        [SerializeField, Required, Tooltip("Tip of the blade.")] Transform bladeEnd;

        [Header("Data")]
        [SerializeField, Tooltip("Tags it always has, for example its team.")] GameplayTagContainer tags = new GameplayTagContainer();
        [SerializeField, Required, Tooltip("How it gets up. Asked with FaceDown.")] ChooserTable getUp;
        [SerializeField] LayerMask ground = 1;
        [SerializeField, Min(0f)] float walkSpeed = 1.7f;
        [SerializeField, Min(0f)] float runSpeed = 4.2f;

        CharacterController controller;
        Vector3 wish, velocity, handStart, handEnd;
        float falling, lying;
        bool rises;
        Blow lastBlow;

        public AbilitySystemComponent Abilities { get; private set; }
        public FighterStats Stats { get; private set; }
        public MontagePlayer Montages { get; private set; }
        public ActorClock Clock { get; private set; }
        public MotionWarping Warping => warping;
        public LookAt Look => look;
        /// <summary>It runs instead of walking.</summary>
        public bool Runs { get; set; }
        /// <summary>It turns to this point; null to where it walks.</summary>
        public Vector3? Facing { get; set; }
        /// <summary>Where it was told to walk in this frame.</summary>
        public Vector3 Wish => wish;
        public bool IsDead => Abilities.Tags.HasTag(ArenaTags.Dead);
        /// <summary>It stands on its own feet.</summary>
        public bool IsUp => !IsDead && !Abilities.Tags.HasTag(ArenaTags.Down) && !Abilities.Tags.HasTag(ArenaTags.Held);
        /// <summary>It stands and does nothing else.</summary>
        public bool IsFree => IsUp && !Abilities.Tags.HasTag(ArenaTags.Ability);
        /// <summary>Middle of the body, also while it lies on the ground.</summary>
        public Vector3 Center => ragdoll.State == RagdollState.Falling ? ragdoll.Hips.position : transform.position + Vector3.up;

        Vector3 IPathMover.Feet => transform.position;
        float IPathMover.Radius => controller.radius;
        float IPathMover.Height => controller.height;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            Abilities = GetComponent<AbilitySystemComponent>();
            Montages = GetComponent<MontagePlayer>();
            Clock = ActorClock.Of(this);
            Stats = Abilities.GetSet<FighterStats>();
            Abilities.Tags.Add(tags);
            ragdoll.CameToRest += () => lying = LieTime;
            clipEvents.Received += OnClipEvent;

            // Where the blade is, seen from the hand; see Sweep.
            var hand = graph.Animator.GetBoneTransform(HumanBodyBones.RightHand);
            (handStart, handEnd) = (hand.InverseTransformPoint(bladeStart.position), hand.InverseTransformPoint(bladeEnd.position));
        }

        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);

        void OnClipEvent(GameplayTag tag)
        {
            if (tag != ArenaTags.Step) return;
            Abilities.ExecuteCueOnGround(ArenaTags.CueStep);
            if (Runs) Noise.Make(transform.position, StepNoise, GetComponent<PerceptionTarget>());   // walk to come from behind
        }

        void Update()
        {
            float dt = Clock.Delta();
            if (Stats.health <= 0f && !IsDead && !Abilities.Tags.HasTag(ArenaTags.Held)) Die();
            if (rises && ragdoll.IsAtRest && (lying -= dt) <= 0f) GetUp();

            Montages.Tick(dt);
            // Once an ability is over, the rest of its clip is only for show, and walking cuts it short.
            if (wish != Vector3.zero && Montages.FullBodyActive && IsFree) Montages.Stop();
            if (controller.enabled && !Montages.FullBodyActive) Move(dt);
            var local = Quaternion.Inverse(transform.rotation) * velocity;
            graph.Controller.SetFloat(Forward, local.z);
            graph.Controller.SetFloat(Right, local.x);
            wish = Vector3.zero;
        }

        #region Movement
        /// <summary>Walks this way in this frame.</summary>
        public void Walk(Vector3 direction) => wish = Vector3.ClampMagnitude(LazyMath.Flat(direction), 1f);

        void Move(float dt)
        {
            velocity = Vector3.MoveTowards(velocity, wish * (Runs ? runSpeed : walkSpeed), Acceleration * dt);
            falling = controller.isGrounded ? 2f : falling + Gravity * dt;
            controller.Move((velocity + Vector3.down * falling) * dt);
            Vector3 way = Facing is { } point ? LazyMath.Flat(point - transform.position) : wish;
            if (way.sqrMagnitude > 0.01f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(way), TurnSpeed * dt);
        }

        /// <summary>Motion Warping calls this while a montage moves the body.</summary>
        void IRootMotionReceiver.ApplyRootMotion(Vector3 worldDelta, float yawDelta, float dt, bool withHeight)
        {
            if (!controller.enabled || dt <= 0f) return;
            controller.Move(withHeight ? worldDelta : LazyMath.Flat(worldDelta) + Vector3.down * 2f * dt);
            transform.Rotate(0f, yawDelta, 0f);
            velocity = Vector3.ClampMagnitude(LazyMath.Flat(worldDelta) / dt, walkSpeed);   // so that it does not stop dead when the clip ends
        }

        public void Teleport(Vector3 feet, float yaw)
        {
            bool collided = controller.enabled;
            controller.enabled = false;   // it keeps its own position and would jump back
            transform.SetPositionAndRotation(feet, Quaternion.Euler(0f, yaw, 0f));
            controller.enabled = collided;
            velocity = Vector3.zero;
            Physics.SyncTransforms();
        }
        #endregion

        #region Fighting
        /// <summary>The nearest fighter of another team in front of it; null when there is none.</summary>
        public Fighter FindEnemy(float reach, float angle)
        {
            Fighter best = null;
            foreach (var other in all)
            {
                Vector3 way = LazyMath.Flat(other.transform.position - transform.position);
                if (other == this || other.IsDead || other.tags.HasAny(tags) || way.magnitude > reach || Vector3.Angle(transform.forward, way) > angle) continue;
                if (!best || way.sqrMagnitude < LazyMath.Flat(best.transform.position - transform.position).sqrMagnitude) best = other;
            }
            return best;
        }

        /// <summary>
        /// Hits what the blade touched in this frame. The clip knows where the hand was at any moment, so a fast swing
        /// misses nothing, however low the frame rate is.
        /// </summary>
        public void Sweep(SwordSwing swing, HashSet<IHittable> done)
        {
            var root = Montages.AnimatedRoot;
            Vector3 lastTip = Vector3.zero;
            for (int i = 0; i <= SweepSteps; i++)
            {
                var hand = Montages.SampleBone(HumanBodyBones.RightHand, (float)i / SweepSteps);
                Vector3 start = root.TransformPoint(hand.position + hand.rotation * handStart), tip = root.TransformPoint(hand.position + hand.rotation * handEnd);
                Vector3 way = i == 0 ? root.forward : (tip - lastTip).normalized;
                lastTip = tip;
                int count = Physics.OverlapCapsuleNonAlloc(start, tip, 0.06f, Touched, ~0, QueryTriggerInteraction.Ignore);
                for (int c = 0; c < count; c++)
                {
                    var target = Touched[c].GetComponentInParent<IHittable>();
                    if (target == null || ReferenceEquals(target, this) || target is Fighter other && other.tags.HasAny(tags) || !done.Add(target)) continue;
                    var blow = new Blow
                    {
                        attacker = this, effect = swing.effect, damage = swing.damage, knocksDown = swing.knocksDown,
                        point = Touched[c].ClosestPoint(Vector3.Lerp(start, tip, 0.7f)), impulse = (way + root.forward * 0.5f).normalized * swing.impulse,
                    };
                    if (target.TakeHit(blow)) Clock.Slow(0.05f, 0.06f);   // the blade sticks for a moment
                }
            }
        }

        public bool TakeHit(in Blow blow)
        {
            if (IsDead || Abilities.Tags.HasTag(ArenaTags.Down)) return false;
            var context = blow.attacker.Abilities.MakeContext(blow.attacker.gameObject);
            context.point = blow.point;
            // The effect asks for a target that is not invulnerable, so a dodge is nothing special here.
            if (!Abilities.TryApplyToSelf(blow.attacker.Abilities.MakeSpec(blow.effect, 1f, context).SetMagnitude(ArenaTags.Damage, -blow.damage), out _)) return false;

            lastBlow = blow;
            if (TryGetComponent(out Perception perception) && blow.attacker.TryGetComponent(out PerceptionTarget mark)) perception.ReportDamage(mark);
            if (Stats.health <= 0f) return true;   // Update lets it die
            if (blow.knocksDown) Fall(false);
            else hitReaction.AddHit(blow.point, blow.impulse);
            Clock.Slow(0.05f, 0.06f);
            return true;
        }

        void Die()
        {
            Abilities.Tags.Add(ArenaTags.Dead);
            Fall(true);
            GameplayMessages.Send(ArenaTags.FighterDied, this);
        }

        void Fall(bool forGood)
        {
            Abilities.CancelAllAbilities();
            Montages.Stop();
            if (ragdoll.State == RagdollState.Falling) return;
            rises = !forGood;
            if (rises) Abilities.Tags.Add(ArenaTags.Down);
            controller.enabled = false;
            velocity = Vector3.zero;
            ragdoll.Fall(lastBlow.impulse * 2f, lastBlow.attacker ? lastBlow.point : null);
        }

        void GetUp()
        {
            rises = false;
            var choice = getUp.Choose(new ChooserInputs().Set("FaceDown", ragdoll.IsFaceDown));
            ragdoll.GetUp(ground, pose => Teleport(pose.position, pose.rotation.eulerAngles.y));
            controller.enabled = true;
            var playback = Montages.Play(choice.Asset as MontageAsset, choice.Name);
            if (playback == null) Abilities.Tags.Remove(ArenaTags.Down);
            else playback.Ended += _ => Abilities.Tags.Remove(ArenaTags.Down);
        }

        /// <summary>Stands somewhere, as good as new.</summary>
        public void Revive(Vector3 feet, float yaw)
        {
            Abilities.CancelAllAbilities();
            Montages.Stop();
            if (ragdoll.State == RagdollState.Falling) ragdoll.GetUp(ground, _ => { });
            if (rises) Abilities.Tags.Remove(ArenaTags.Down);
            if (IsDead) Abilities.Tags.Remove(ArenaTags.Dead);
            rises = false;
            Teleport(feet, yaw);
            controller.enabled = true;
            Stats.Restore();
            if (TryGetComponent(out Perception perception)) perception.ForgetAll();
        }
        #endregion
    }
}

using System;
using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Animations;

namespace LazyDude.Animation
{
    /// <summary>One hand of a character, or both.</summary>
    public enum Hands
    {
        /// <summary>The left and the right one.</summary>
        Both,
        /// <summary>The left one.</summary>
        Left,
        /// <summary>The right one.</summary>
        Right,
    }

    /// <summary>Another pose that a hand has for a while. The last one that began is seen.</summary>
    public sealed class HandPoseHold
    {
        internal readonly HandPose pose;
        internal bool isReleased;

        /// <summary>Whose pose it is.</summary>
        public Hands Hands { get; }

        internal HandPoseHold(Hands hands, HandPose pose) => (Hands, this.pose) = (hands, pose);

        /// <summary>
        /// The hand goes back to what it holds, from the next frame on: another hold that begins until then takes over
        /// without a gap. A second call does nothing.
        /// </summary>
        public void Release() => isReleased = true;
    }

    /// <summary>
    /// The fingers of a character. Clips seldom have the right ones: how a hand closes depends on what it holds. So what is held
    /// says it, with a <see cref="HandPose"/>, and it is put over everything that plays, also over montages that begin later.
    /// Nothing but the fingers changes. Without a pose a hand keeps the fingers of the clip. Sits next to the
    /// <see cref="AnimatorGraph"/> of a Humanoid.
    /// </summary>
    [DefaultExecutionOrder(500)]   // after the character said what its hands hold, before the Animator
    [RequireComponent(typeof(AnimatorGraph)), DisallowMultipleComponent, AddComponentMenu("LazyDude/Hand Poses")]
    public class HandPoses : MonoBehaviour, IDebugInfo, IValidated
    {
        [Tooltip("Seconds in which the fingers go from one pose to another.")]
        [SerializeField, Min(0f)] float blendTime = 0.15f;

        class Hand
        {
            public HandPose holds, shown;
            public readonly List<HandPoseHold> windows = new List<HandPoseHold>();
            public readonly float[] from = new float[HandPose.Muscles], to = new float[HandPose.Muscles];
            public float fromShare, left;   // how much of the pose was seen when the change began; how much of the change is left
            public bool started;

            public HandPose Wanted
            {
                get
                {
                    var pose = windows.Count > 0 ? windows[windows.Count - 1].pose : holds;
                    return pose ? pose : null;
                }
            }
        }

        // Runs after all layers of the graph, so it has the last word.
        [BurstCompile]
        struct FingerJob : IAnimationJob
        {
            [ReadOnly] public NativeArray<MuscleHandle> muscles;
            [ReadOnly] public NativeArray<float> values, shares;

            public void ProcessRootMotion(AnimationStream stream) { }

            public void ProcessAnimation(AnimationStream stream)
            {
                if (!stream.isHumanStream) return;
                var human = stream.AsHuman();
                for (int hand = 0; hand < shares.Length; hand++)
                {
                    float share = shares[hand];
                    if (share <= 0f) continue;
                    for (int i = hand * HandPose.Muscles; i < (hand + 1) * HandPose.Muscles; i++)
                        human.SetMuscle(muscles[i], share >= 1f ? values[i] : Mathf.Lerp(human.GetMuscle(muscles[i]), values[i], share));
                }
            }
        }

        readonly Hand[] hands = { new Hand(), new Hand() };
        NativeArray<MuscleHandle> muscles;
        NativeArray<float> values, shares;
        AnimatorGraph graph;
        AnimationScriptPlayable job;
        ActorClock clock;

        /// <summary>The pose of what the left hand holds, or of the empty hand. Null: the fingers of the clip.</summary>
        public HandPose Left { get => hands[0].holds; set => hands[0].holds = value; }
        /// <summary>The pose of what the right hand holds, or of the empty hand. Null: the fingers of the clip.</summary>
        public HandPose Right { get => hands[1].holds; set => hands[1].holds = value; }

        void Awake()
        {
            clock = ActorClock.Of(this);
            graph = GetComponent<AnimatorGraph>();
            if (!graph.Animator.isHuman) { Debug.LogError($"{name}: Hand Poses needs a Humanoid.", this); enabled = false; return; }
            muscles = new NativeArray<MuscleHandle>(HandPose.Muscles * 2, Allocator.Persistent);
            for (int i = 0; i < muscles.Length; i++) muscles[i] = HandPose.MuscleOf(i >= HandPose.Muscles, i % HandPose.Muscles);
            values = new NativeArray<float>(muscles.Length, Allocator.Persistent);
            shares = new NativeArray<float>(2, Allocator.Persistent);
            job = graph.AddJob(new FingerJob { muscles = muscles, values = values, shares = shares });
        }

        void OnDisable()
        {
            foreach (var hand in hands) hand.started = false;
            if (shares.IsCreated) shares[0] = shares[1] = 0f;
        }

        void OnDestroy()
        {
            if (!muscles.IsCreated) return;
            graph.RemoveJob(job);
            muscles.Dispose();
            values.Dispose();
            shares.Dispose();
        }

        /// <summary>Gives a hand another pose until the hold is released.</summary>
        /// <param name="which">The hand.</param>
        /// <param name="pose">Null: the fingers that the clip has.</param>
        public HandPoseHold Hold(Hands which, HandPose pose)
        {
            var hold = new HandPoseHold(which, pose);
            if (which != Hands.Right) hands[0].windows.Add(hold);
            if (which != Hands.Left) hands[1].windows.Add(hold);
            return hold;
        }

        void Update() => Step(clock.Delta());

        internal void Step(float dt)
        {
            for (int i = 0; i < hands.Length; i++)
            {
                shares[i] = Step(hands[i], i * HandPose.Muscles, shares[i], dt);
                hands[i].windows.RemoveAll(IsReleased);
            }
        }

        static readonly Predicate<HandPoseHold> IsReleased = hold => hold.isReleased;

        // The pose is read in every frame, so it can be tuned while the game runs.
        float Step(Hand hand, int first, float share, float dt)
        {
            var wanted = hand.Wanted;
            if (wanted != hand.shown || !hand.started)
            {
                // A character that just appeared has its fingers where they belong.
                for (int i = 0; i < HandPose.Muscles; i++) hand.from[i] = values[first + i];
                (hand.fromShare, hand.left) = hand.started ? (share, 1f) : (0f, 0f);
                (hand.shown, hand.started) = (wanted, true);
            }
            hand.left = blendTime > 0f ? Mathf.MoveTowards(hand.left, 0f, dt / blendTime) : 0f;
            float done = Mathf.SmoothStep(1f, 0f, hand.left);
            if (wanted)
            {
                wanted.Read(hand.to);
                // Coming from the clip there is no older pose to turn from; the share brings it in.
                for (int i = 0; i < HandPose.Muscles; i++) values[first + i] = hand.fromShare > 0f ? Mathf.Lerp(hand.from[i], hand.to[i], done) : hand.to[i];
            }
            return Mathf.Lerp(hand.fromShare, wanted ? 1f : 0f, done);
        }

        void IValidated.Validate(List<string> problems)
        {
            if (AvatarProblem(GetComponent<Animator>()) is { } problem) problems.Add(problem);
        }

        /// <summary>
        /// Says whether the avatar of a model has the joints of the fingers one place too high. Some skeletons have a bone in the
        /// palm for every finger, and Unity takes it for the first joint: then the tips never bend, and poses and clips of other
        /// models close the hand in the wrong places.
        /// </summary>
        internal static string AvatarProblem(Animator animator)
        {
            if (!animator || !animator.avatar || !animator.avatar.isHuman) return null;
            var bones = animator.GetComponentsInChildren<Transform>(true);
            var human = animator.avatar.humanDescription.human;
            Transform Bone(string name) => Array.Find(bones, b => b.name == Array.Find(human, h => h.humanName == name).boneName);
            foreach (string side in new[] { "Left", "Right" })
            {
                Transform hand = Bone(side + "Hand"), first = Bone(side + " Index Proximal"), second = Bone(side + " Index Intermediate");
                // From the wrist to the knuckle is farther than from there to the next joint.
                if (hand && first && second && Vector3.Distance(hand.position, first.position) < Vector3.Distance(first.position, second.position))
                    return $"The avatar takes '{first.name}', a bone in the palm, for the first joint of a finger. In the Rig of the model, press Configure and move Proximal, Intermediate and Distal of the four fingers one bone towards the tip.";
            }
            return null;
        }

        string IDebugInfo.DebugTitle => "Hand Poses";
        int IDebugInfo.DebugOrder => 49;
        void IDebugInfo.Describe(DebugPage page)
        {
            page.Row("Left hand", NameOf(hands[0]));
            page.Row("Right hand", NameOf(hands[1]));
        }

        static string NameOf(Hand hand) => (hand.shown ? hand.shown.name : "as in the clip") + (hand.windows.Count > 0 ? ", window" : "") + (hand.left > 0f ? $", {(1f - hand.left) * 100f:0}% there" : "");
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace LazyDude.Animation
{
    /// <summary>
    /// Keeps the trunk upright while only the upper body plays something, such as drinking or a raised shield, and the legs walk
    /// on. Hips swing with every step. A walk turns the spine against them, but the clip of the upper body, made for somebody
    /// who stands, does not: put on top of the hips, everything above them would swing along like a board. Here the trunk is
    /// held the way its own clip has it, seen from the character instead of from the hips, and the chest keeps the small
    /// movement that the walk gives it. Sits next to the <see cref="AnimatorGraph"/> of a Humanoid; what plays on the whole body
    /// is left alone.
    /// </summary>
    [DefaultExecutionOrder(-55)]   // the first after the Animator: the others go on from the pose that was meant
    [RequireComponent(typeof(AnimatorGraph)), DisallowMultipleComponent, AddComponentMenu("LazyDude/Trunk Balance")]
    public class TrunkBalance : MonoBehaviour, IPoseModifier, IDebugInfo
    {
        [Tooltip("How much of the swinging of the hips the trunk does not take part in. 0: it swings along like a board.")]
        [SerializeField, Range(0f, 1f)] float share = 1f;
        [Tooltip("How much of the movement that the chest has in the walk itself it keeps. 0: it is held quite still.")]
        [SerializeField, Range(0f, 1f)] float walk = 1f;
        [Tooltip("Seconds over which the usual posture of the walk is taken. What differs from it is the movement.")]
        [SerializeField, Min(0.1f)] float postureTime = 1f;

        [Tooltip("Degrees that the walk moves the chest at most. More than a step does is a change of posture, such as setting off sideways, and the trunk does not follow it.")]
        [SerializeField, Range(0f, 30f)] float maxWalk = 6f;

        readonly List<Transform> spine = new List<Transform>(), head = new List<Transform>();
        AnimatorGraph graph;
        AnimatorGraph.TrunkProbe below;
        Transform hips;
        ActorClock clock;
        Quaternion posture;
        bool started;

        /// <summary>Degrees that the chest is turned away from where the hips would carry it.</summary>
        public float Turned { get; private set; }

        void Awake()
        {
            clock = ActorClock.Of(this);
            graph = GetComponent<AnimatorGraph>();
            var animator = graph.Animator;
            if (!animator.isHuman) { Debug.LogError($"{name}: Trunk Balance needs a Humanoid.", this); enabled = false; return; }
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            foreach (var bone in new[] { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest }) if (animator.GetBoneTransform(bone) is { } found) spine.Add(found);
            foreach (var bone in new[] { HumanBodyBones.Neck, HumanBodyBones.Head }) if (animator.GetBoneTransform(bone) is { } found) head.Add(found);
            below = graph.ReadTrunk(hips, spine[spine.Count - 1]);
        }

        void OnDisable() => (started, Turned) = (false, 0f);

        void LateUpdate() => Balance(clock.Delta());

        internal void Balance(float dt)
        {
            // Everything is seen from the character.
            Quaternion body = transform.rotation, parent = Quaternion.Inverse(body) * hips.parent.rotation;
            Quaternion chest = parent * below.Hips * below.Chest;
            posture = started ? Quaternion.Slerp(posture, chest, 1f - Mathf.Exp(-dt / postureTime)) : chest;
            started = true;
            // The posture is never farther behind than a step moves the chest.
            float apart = Quaternion.Angle(posture, chest);
            if (apart > maxWalk) posture = Quaternion.Slerp(posture, chest, 1f - maxWalk / apart);

            // From below to above, as the layers cover each other.
            Quaternion now = Quaternion.Inverse(body) * hips.rotation, upright = Quaternion.identity;
            float covered = 0f;
            foreach (var layer in graph.Layers)
            {
                if (layer.Weight <= 0f || layer.probe == null && layer.mask) continue;
                bool trunk = layer.probe != null;
                upright = Quaternion.Slerp(upright, trunk ? parent * layer.probe.Hips * Quaternion.Inverse(now) : Quaternion.identity, layer.Weight);
                covered = Mathf.Lerp(covered, trunk ? 1f : 0f, layer.Weight);
            }
            Turned = 0f;
            if (covered <= 0f) return;

            Quaternion sway = Quaternion.Slerp(Quaternion.identity, chest * Quaternion.Inverse(posture), covered * share * walk);
            Quaternion turn = sway * Quaternion.Slerp(Quaternion.identity, upright, share);
            Turned = Quaternion.Angle(Quaternion.identity, turn);
            Spread(spine, turn, body);
            Spread(head, Quaternion.Inverse(sway), body);   // the walk keeps the head still
        }

        // Every joint takes the same part, and the last one ends with the whole turn.
        static void Spread(List<Transform> joints, Quaternion turn, Quaternion body)
        {
            if (joints.Count == 0) return;
            Quaternion part = body * Quaternion.Slerp(Quaternion.identity, turn, 1f / joints.Count) * Quaternion.Inverse(body);
            foreach (var joint in joints) joint.rotation = part * joint.rotation;
        }

        string IDebugInfo.DebugTitle => "Trunk Balance";
        int IDebugInfo.DebugOrder => 44;
        void IDebugInfo.Describe(DebugPage page) => page.Row("Turned back", $"{Turned:0}°", Turned > 0f ? DebugPage.Good : DebugPage.Quiet);
    }
}

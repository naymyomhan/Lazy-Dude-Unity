using System;
using System.Collections.Generic;
using UnityEngine;

namespace LazyDude.Animation
{
    /// <summary>The part of a character that moves it; gets the root motion of its montages.</summary>
    public interface IRootMotionReceiver
    {
        /// <summary>The object that moves.</summary>
        Transform transform { get; }
        /// <summary>Moves by an animation's step.</summary>
        /// <param name="worldDelta">Metres in world space.</param>
        /// <param name="yawDelta">Degrees to turn.</param>
        /// <param name="dt">Length of the frame.</param>
        /// <param name="withHeight">The step may leave the ground; otherwise gravity and ground decide the height.</param>
        void ApplyRootMotion(Vector3 worldDelta, float yawDelta, float dt, bool withHeight);
    }

    /// <summary>What a warp window turns the character to.</summary>
    public enum WarpRotation
    {
        /// <summary>The clip's own turning stays.</summary>
        Keep,
        /// <summary>Ends with the rotation of the target.</summary>
        MatchTarget,
        /// <summary>Ends looking at the target.</summary>
        FaceTarget,
    }

    /// <summary>
    /// While it is open, root motion is bent so that the character is at the target when it closes. Without a target of
    /// that name the clip plays as it was made.
    /// </summary>
    [Serializable, AnimNotifyInfo("Motion Warping", Color = "#6E54A0", Description = "Bends the root motion so that the character reaches a target when the window closes.")]
    public class MotionWarpWindow : AnimNotifyState
    {
        /// <summary>Name the character's code sets the target by.</summary>
        [Tooltip("Name the character's code sets the target by, see MotionWarping.SetTarget.")]
        public string target = "";
        /// <summary>Bends the way over the ground.</summary>
        public bool translation = true;
        /// <summary>Also reaches the height of the target, for example for a leap on a ledge.</summary>
        [Tooltip("Also reaches the height of the target, for example for a leap onto a ledge.")]
        public bool height;
        /// <summary>Bends the turning.</summary>
        public WarpRotation rotation = WarpRotation.MatchTarget;
        /// <summary>Fastest turning in degrees per second; 0 for no limit.</summary>
        [Min(0f), Tooltip("Fastest turning in degrees per second. 0: no limit.")]
        public float maxTurnRate;
        /// <summary>Longest way to a target in metres; a target that is farther away is only approached. 0 for no limit.</summary>
        [Min(0f), Tooltip("Longest way the window may carry the character, in metres. A target farther away is only approached. 0: no limit.")]
        public float maxDistance;
        /// <summary>Share of the way over the ground by the share of the window. Without keys the clip decides.</summary>
        [Tooltip("Share of the way over the ground by the share of the window. Without keys the clip decides, and a clip that stands still moves evenly.")]
        public AnimationCurve progress = new AnimationCurve();
        /// <summary>Share of the climb by the share of the window, when <see cref="height"/> is on. Without keys the clip decides.</summary>
        [Tooltip("Share of the climb by the share of the window, when Height is on. Without keys the clip decides, and a clip that stands still rises evenly.")]
        public AnimationCurve climb = new AnimationCurve();
        /// <summary>How far the way bows upwards in its middle, in metres, when <see cref="height"/> is on: a jump.</summary>
        [Min(0f), Tooltip("How far the way bows upwards in its middle, in metres, when Height is on: a jump.")]
        public float arc;
        /// <summary>How far above the target it ends, in metres, when <see cref="height"/> is on: one window that rises to a height, one that stays there, and one that comes down on the target.</summary>
        [Min(0f), Tooltip("Ends so many metres above the target, when Height is on. For an attack from the air: one window rises to a height, the next one with the same height hangs there, and one with 0 comes down on the target.")]
        public float above;

        /// <inheritdoc/>
        public override string Label => string.IsNullOrEmpty(target) ? null : target;
        /// <inheritdoc/>
        public override string Problem => string.IsNullOrEmpty(target) ? "Name the target." : !translation && !height && rotation == WarpRotation.Keep ? "Warps nothing."
            : !height && (arc > 0f || above > 0f || HasKeys(climb)) ? "Climb, Arc and Above need Height." : !Arrives(progress) || !Arrives(climb) ? "A curve has to end at 1, or it never arrives." : null;

        internal static bool HasKeys(AnimationCurve curve) => curve != null && curve.length > 0;
        static bool Arrives(AnimationCurve curve) => !HasKeys(curve) || Mathf.Abs(curve.Evaluate(1f) - 1f) < 0.01f;
    }

    /// <summary>Where a warp ends. It may follow an object that moves.</summary>
    public struct WarpTarget
    {
        /// <summary>Place in world space, or relative to <see cref="follow"/>.</summary>
        public Vector3 position;
        /// <summary>Rotation in world space, or relative to <see cref="follow"/>.</summary>
        public Quaternion rotation;
        /// <summary>Object the target moves with; null for a fixed place.</summary>
        public Transform follow;
        /// <summary>Longest way to it in metres, in place of <see cref="MotionWarpWindow.maxDistance"/>; 0 leaves it to the window. So one montage serves for a short and for a long hop.</summary>
        public float maxDistance;

        /// <summary>The place now.</summary>
        public Vector3 Position => follow ? follow.TransformPoint(position) : position;
        /// <summary>The rotation now.</summary>
        public Quaternion Rotation => follow ? follow.rotation * rotation : rotation;
    }

    /// <summary>
    /// Moves the character by the root motion of its whole-body montages, bent inside <see cref="MotionWarpWindow"/>s.
    /// The way of a clip grows with the scale of the Animator, as the steps of its legs do.
    /// Sits next to the Animator, because Unity only sends OnAnimatorMove there.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class MotionWarping : MonoBehaviour
    {
        [SerializeField] MontagePlayer montages;

        readonly Dictionary<string, WarpTarget> targets = new Dictionary<string, WarpTarget>();
        IRootMotionReceiver receiver;
        Func<IReadOnlyList<MontageSpan>, Pose> way;
        bool wayHasHeight;

        /// <summary>Metres the character goes for one metre of a clip.</summary>
        internal float Size => transform.lossyScale.y;

        /// <summary>A target bends the movement in this frame.</summary>
        public bool IsWarping { get; private set; }

        /// <summary>Sets a fixed target.</summary>
        /// <param name="name">Name in the <see cref="MotionWarpWindow"/>.</param>
        /// <param name="position">Where the character's feet are when the window closes.</param>
        /// <param name="rotation">How it stands then.</param>
        /// <param name="maxDistance">Longest way in metres, in place of that of the window. 0: that of the window counts.</param>
        public void SetTarget(string name, Vector3 position, Quaternion rotation, float maxDistance = 0f) => targets[name] = new WarpTarget { position = position, rotation = rotation, maxDistance = maxDistance };

        /// <summary>Sets a target that moves with an object.</summary>
        public void SetTarget(string name, Transform follow, Vector3 localPosition, Quaternion localRotation)
            => targets[name] = new WarpTarget { follow = follow, position = localPosition, rotation = localRotation };

        /// <summary>Forgets a target; its windows then play as they were made.</summary>
        public void RemoveTarget(string name) => targets.Remove(name);
        /// <summary>A target by name.</summary>
        public bool TryGetTarget(string name, out WarpTarget target) => targets.TryGetValue(name, out target);

        /// <summary>Where the window that is open now carries the character, and when: to make room there, or to show the place.</summary>
        /// <param name="place">Where its feet are when the window closes, if its Max Distance lets it get that far.</param>
        /// <param name="seconds">Until then, in seconds of the character.</param>
        /// <returns>False when no window is open, or its target is not set.</returns>
        public bool TryGetGoal(out Vector3 place, out float seconds)
        {
            (place, seconds) = (receiver.transform.position, 0f);
            if (!montages.FullBodyActive) return false;
            var playback = montages.Current;
            foreach (var notify in playback.Section.notifies)
            {
                if (notify is not MotionWarpWindow window || playback.Time < window.time || playback.Time >= window.End) continue;
                if (!targets.TryGetValue(window.target, out var target)) continue;
                if (window.translation) (place.x, place.z) = (target.Position.x, target.Position.z);
                if (window.height) place.y = target.Position.y + window.above;
                float speed = playback.Section.rate * playback.Rate;
                seconds = speed > 0f ? (window.End - playback.Time) / speed : float.PositiveInfinity;
                return true;
            }
            return false;
        }

        /// <summary>Lets something else say where the character belongs, instead of the clip and the windows. Null ends it.</summary>
        internal void Follow(Func<IReadOnlyList<MontageSpan>, Pose> where, bool withHeight) => (way, wayHasHeight) = (where, withHeight);

        ActorClock clock;

        void Awake()
        {
            receiver = GetComponentInParent<IRootMotionReceiver>();
            clock = ActorClock.Of(this);
        }

        // Implementing this also stops the Animator from moving the object itself.
        void OnAnimatorMove()
        {
            IsWarping = false;
            Vector3 step = Vector3.zero;
            float turn = 0f;
            bool moved = false, withHeight = false;
            var actor = receiver.transform;
            Pose start = actor.WorldPose();
            if (way != null && montages.RootMotion.Count > 0)
            {
                bool height = wayHasHeight;
                var pose = way(montages.RootMotion);
                receiver.ApplyRootMotion(pose.position - start.position, Mathf.DeltaAngle(start.rotation.eulerAngles.y, pose.rotation.eulerAngles.y), clock.Delta(), height);
                return;
            }
            foreach (var span in montages.RootMotion)
            {
                if (span.Clip == null || span.To <= span.From) continue;
                moved = true;
                var pose = new Pose(start.position + step, Quaternion.Euler(0f, turn, 0f) * start.rotation);
                if (Step(span, pose, targets, clock.Delta(), out var delta, out float yawDelta, Size) is { } window)
                {
                    IsWarping = true;
                    withHeight |= window.height;
                }
                step += delta;
                turn += yawDelta;
            }
            if (moved) receiver.ApplyRootMotion(step, turn, clock.Delta(), withHeight);
        }

        /// <summary>The movement of a stretch of a section, bent by its warp window if that has a target.</summary>
        /// <param name="span">What was played.</param>
        /// <param name="actor">Where the character is at its start.</param>
        /// <param name="targets">Targets by name.</param>
        /// <param name="dt">Seconds it took.</param>
        /// <param name="delta">Metres in world space.</param>
        /// <param name="yawDelta">Degrees.</param>
        /// <param name="size">Metres the character goes for one metre of the clip.</param>
        /// <returns>The window that bent it, or null.</returns>
        public static MotionWarpWindow Step(in MontageSpan span, Pose actor, IReadOnlyDictionary<string, WarpTarget> targets, float dt, out Vector3 delta, out float yawDelta, float size = 1f)
        {
            span.Clip.RootDelta(span.From, span.To, out var local, out yawDelta);
            delta = actor.rotation * local * size;
            var window = FindWindow(span);
            if (window == null || !targets.TryGetValue(window.target, out var target)) return null;
            span.Clip.RootDelta(span.From, window.End, out var localRest, out float yawRest);
            span.Clip.RootDelta(window.time, window.End, out var localWay, out _);
            float share = (span.To - span.From) / Mathf.Max(window.End - span.From, 1e-4f);
            Warp(window, target, actor, actor.rotation * localRest * size, LazyMath.Flat(localWay).magnitude * size, yawRest, share, dt, ref delta, ref yawDelta, Mathf.Clamp01((span.From - window.time) / window.duration));
            return window;
        }

        static MotionWarpWindow FindWindow(MontageSpan span)
        {
            foreach (var notify in span.Section.notifies)
                if (notify is MotionWarpWindow window && span.To > window.time && span.From < window.End - 1e-4f) return window;
            return null;
        }

        /// <summary>Bends one step.</summary>
        /// <param name="window">Settings.</param>
        /// <param name="target">Where to end.</param>
        /// <param name="actor">Where the character is now.</param>
        /// <param name="rest">Authored way left until the window closes, in world space.</param>
        /// <param name="way">Length of the authored way of the whole window over the ground.</param>
        /// <param name="yawRest">Authored turning left until then.</param>
        /// <param name="timeShare">Share of the time left that this step takes.</param>
        /// <param name="dt">Length of the step.</param>
        /// <param name="delta">The authored way of this step; gets the bent one.</param>
        /// <param name="yawDelta">The authored turning of this step; gets the bent one.</param>
        /// <param name="over">Share of the window that is over at the start of the step, for its curves.</param>
        public static void Warp(MotionWarpWindow window, in WarpTarget target, Pose actor, Vector3 rest, float way, float yawRest, float timeShare, float dt, ref Vector3 delta, ref float yawDelta, float over = 0f)
        {
            timeShare = Mathf.Clamp01(timeShare);
            float limit = target.maxDistance > 0f ? target.maxDistance : window.maxDistance;
            float then = over + (1f - over) * timeShare;   // share of the window that is over at the end of the step
            Vector3 toTarget = target.Position - actor.position;
            if (window.translation && MotionWarpWindow.HasKeys(window.progress))
            {
                float done = window.progress.Evaluate(over);
                delta = Reachable(LazyMath.Flat(toTarget), limit, window.duration, 1f - done, 1f, timeShare, dt) * ShareOfRest(window.progress, over, then) + Vector3.up * delta.y;
            }
            else if (window.translation) delta = Skew(LazyMath.Flat(delta), LazyMath.Flat(rest), Reachable(LazyMath.Flat(toTarget), limit, window.duration, LazyMath.Flat(rest).magnitude, way, timeShare, dt), timeShare) + Vector3.up * delta.y;
            if (window.height)
            {
                // The bow lies on top of the way, so what is left of the way is seen from below it.
                float bow = Bow(over) * window.arc, left = toTarget.y + window.above + bow;
                delta.y = MotionWarpWindow.HasKeys(window.climb) ? left * ShareOfRest(window.climb, over, then) : delta.y + (left - rest.y) * timeShare;
                delta.y += Bow(then) * window.arc - bow;
            }

            if (window.rotation == WarpRotation.Keep) return;
            float yaw = actor.rotation.eulerAngles.y, wanted = target.Rotation.eulerAngles.y;
            if (window.rotation == WarpRotation.FaceTarget)
            {
                if (LazyMath.Flat(toTarget).sqrMagnitude < 1e-6f) return;   // on top of it there is no direction
                wanted = LazyMath.Yaw(toTarget);
            }
            yawDelta += Mathf.DeltaAngle(yaw + yawRest, wanted) * timeShare;
            if (window.maxTurnRate > 0f) yawDelta = Mathf.Clamp(yawDelta, -window.maxTurnRate * dt, window.maxTurnRate * dt);
        }

        // A jump without a push on its way: fastest at both ends, and highest in the middle.
        static float Bow(float share) => 4f * share * (1f - share);

        // How much of what is left a step takes, so that the way also ends at a target that moved.
        static float ShareOfRest(AnimationCurve curve, float from, float to)
        {
            if (to >= 1f) return 1f;
            float done = curve.Evaluate(from), rest = 1f - done;
            return Mathf.Abs(rest) < 1e-4f ? 0f : (curve.Evaluate(to) - done) / rest;
        }

        // The limit counts for the whole window, so the rest of it only gets its share: of the authored way, or of the
        // time when the clip stands still.
        static Vector3 Reachable(Vector3 toTarget, float limit, float duration, float rest, float way, float timeShare, float dt)
        {
            if (limit <= 0f || timeShare <= 0f) return toTarget;
            float left = way > 1e-4f ? rest / way : dt / timeShare / duration;
            return Vector3.ClampMagnitude(toTarget, limit * Mathf.Clamp01(left));
        }

        static Vector3 Skew(Vector3 delta, Vector3 rest, Vector3 toTarget, float timeShare)
        {
            float total = rest.sqrMagnitude;
            if (total < 1e-8f) return toTarget * timeShare;   // nothing authored to bend: cover the way evenly
            // Share of the authored way done in this step; the sideways rest keeps the clip's own shape.
            float share = Mathf.Clamp01(Vector3.Dot(delta, rest) / total);
            return toTarget * share + (delta - rest * share);
        }
    }
}

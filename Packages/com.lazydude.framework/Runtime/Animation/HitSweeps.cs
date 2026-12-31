using System.Collections.Generic;
using UnityEngine;

namespace LazyDude.Animation
{
    /// <summary>What a blow does with something that its area touches.</summary>
    public enum SweepAnswer
    {
        /// <summary>Nothing: it is no target, an ally, or was hit by this blow before.</summary>
        GoesOn,
        /// <summary>Nothing, because nothing can hit it at this moment, for example in the middle of a dodge.</summary>
        PassesThrough,
        /// <summary>It is hit.</summary>
        Hits,
    }

    /// <summary>
    /// Decides what a hit window does to whom it touches. The sweep finds what the area touches; who is hit, how hard, and what
    /// becomes of it is up to the game. One is made for every window, so it can remember with what it was opened.
    /// </summary>
    public interface ISweepHandler
    {
        /// <summary>
        /// The area touches something. It is asked again for every step of the way, so remember in <see cref="SweepTouch.Blow"/> whom
        /// the blow has hit.
        /// </summary>
        SweepAnswer Touch(in SweepTouch touch);
    }

    /// <summary>Whom one blow has hit. Windows that are open at the same time, such as blade and arm, are one blow.</summary>
    public sealed class Blow
    {
        readonly HashSet<object> hit = new HashSet<object>();

        /// <summary>It has hit this target.</summary>
        public bool Has(object target) => hit.Contains(target);
        /// <summary>It hits this target.</summary>
        /// <returns>False when it had hit it before.</returns>
        public bool Add(object target) => hit.Add(target);
    }

    /// <summary>One thing that the area of a hit window touches at one place of its way.</summary>
    public readonly struct SweepTouch
    {
        readonly Pose pose, from, to;

        /// <summary>What it touches.</summary>
        public readonly Collider Collider;
        /// <summary>The blow it belongs to.</summary>
        public readonly Blow Blow;
        /// <summary>Middle of one end of the area.</summary>
        public readonly Vector3 Start;
        /// <summary>Middle of the other end.</summary>
        public readonly Vector3 End;

        internal SweepTouch(Collider collider, Blow blow, Vector3 start, Vector3 end, Pose pose, Pose from, Pose to)
            => (Collider, Blow, Start, End, this.pose, this.from, this.to) = (collider, blow, start, end, pose, from, to);

        /// <summary>Where it touches: the place of the collider that is nearest to the middle of the area.</summary>
        public Vector3 Point => Collider.ClosestPoint((Start + End) * 0.5f);

        /// <summary>The way that the area goes at a point; its length says nothing. Zero when it does not move.</summary>
        public Vector3 WayAt(Vector3 point)
        {
            Vector3 spot = Quaternion.Inverse(pose.rotation) * (point - pose.position);   // on the blade
            return to.position + to.rotation * spot - (from.position + from.rotation * spot);
        }
    }

    /// <summary>
    /// Finds what the hit windows of a character's montages touch. Weapon, fist and foot work the same way: a capsule is
    /// checked along the whole way it went since the last frame, so nothing is jumped over at a low frame rate.
    /// <para>Make one for a character, answer with it to <see cref="IHitOwner.Hits"/>, and call <see cref="Tick"/> when the pose
    /// of the frame is finished.</para>
    /// </summary>
    public class HitSweeps
    {
        const float PathSamplesPerSecond = 120f, DrawingStays = 2f;
        static readonly Color AreaColor = new Color(1f, 0.85f, 0.35f);

        /// <summary>One hit window that is open.</summary>
        public class Window
        {
            internal HitArea area;
            internal ISweepHandler handler;
            internal Blow blow;
            internal bool closing, swept;
            internal float from, to = 1f;
            internal Pose lastGrip;
        }

        /// <summary>
        /// Draws the areas and their way with <see cref="Debug.DrawLine(Vector3, Vector3)"/>: in the Scene view, and in the Game view
        /// when its Gizmos are on. Red where something is hit, yellow where something is passed through.
        /// </summary>
        public static bool Draw;

        readonly MontagePlayer montages;
        readonly LayerMask hits;
        readonly List<Window> windows = new List<Window>();
        readonly Collider[] touched = new Collider[32];
        Pose previousRoot;

        /// <summary>Those of one character.</summary>
        /// <param name="montages">What plays its montages.</param>
        /// <param name="hits">Layers that can be hit. Triggers count too.</param>
        public HitSweeps(MontagePlayer montages, LayerMask hits) => (this.montages, this.hits) = (montages, hits);

        /// <summary>A hit window is open.</summary>
        public bool IsOpen => windows.Count > 0;

        /// <summary>The blow of the windows that are open now; a new one when there are none. What is let fly while the blade can hit belongs to its blow, so that nobody is hit by both.</summary>
        public Blow CurrentBlow() => windows.Find(w => !w.closing)?.blow ?? new Blow();

        /// <summary>Opens a hit window.</summary>
        /// <param name="area">What strikes.</param>
        /// <param name="handler">Decides what becomes of those it touches.</param>
        /// <param name="frameFraction">Where in this frame the window opens: 0 is the last frame's pose, 1 is this one's.</param>
        public Window Begin(in HitArea area, ISweepHandler handler, float frameFraction)
        {
            var window = new Window { area = area, handler = handler, from = frameFraction, blow = CurrentBlow() };
            windows.Add(window);
            return window;
        }

        /// <summary>Closes a window after this frame's sweep, so a long frame cannot swallow the end of a swing.</summary>
        /// <param name="window">From <see cref="Begin"/>.</param>
        /// <param name="frameFraction">Where in this frame it closes.</param>
        public void End(Window window, float frameFraction) => (window.closing, window.to) = (true, frameFraction);

        /// <summary>The attack was cut short: nothing more is hit.</summary>
        public void Stop() => windows.Clear();

        /// <summary>Checks what the open windows touch in this frame. Call it when the pose of the frame is finished.</summary>
        /// <param name="dt">Seconds of the character. While its time stands still the body does not move, and what does not move strikes nobody.</param>
        public void Tick(float dt)
        {
            if (windows.Count > 0 && dt > 0f)
            {
                Physics.SyncTransforms();
                // A blow can end the attack, by a parry for example, and with it all its windows.
                for (int i = 0; i < windows.Count; i++) Sweep(windows[i]);
                windows.RemoveAll(w => w.closing);
            }
            if (Draw)
                foreach (var window in windows)
                {
                    var (area, carrier) = (window.area, window.area.Carrier);
                    DrawCapsule(carrier.position + carrier.rotation * area.Start, carrier.position + carrier.rotation * area.End, area.Radius, AreaColor, 0f);
                }
            previousRoot = montages.AnimatedRoot.WorldPose();
        }

        /// <summary>
        /// Follows the way of the bone since the last frame. The clip knows it: a fast swing turns more than half a circle
        /// in a slow frame. What the drawn pose adds to the clip (blending, look-at) is the difference at both ends of the
        /// frame, and is blended in between.
        /// </summary>
        void Sweep(Window window)
        {
            var area = window.area;
            Pose root = montages.AnimatedRoot.WorldPose();
            Pose Bone(float t) => montages.SampleBone(area.Bone, t);

            Pose grip = area.Carrier.WorldPose().RelativeTo(root).RelativeTo(Bone(1f));
            Pose gripFrom = window.swept ? window.lastGrip : grip;
            Pose At(float t) => gripFrom.To(grip, t).GetTransformedBy(Bone(t)).GetTransformedBy(previousRoot.To(root, t));

            int samples = Mathf.Max(1, Mathf.CeilToInt((window.to - window.from) * montages.PlayedTime * PathSamplesPerSecond));
            Pose last = At(window.from);
            for (int i = 1; i <= samples && windows.Contains(window); i++)
            {
                Pose next = At(Mathf.Lerp(window.from, window.to, (float)i / samples));
                Sweep(window, last, next);
                last = next;
            }
            (window.lastGrip, window.swept, window.from) = (grip, true, 0f);
        }

        void Sweep(Window window, Pose from, Pose to)
        {
            var area = window.area;
            float reach = Mathf.Max(area.Start.magnitude, area.End.magnitude);
            float way = Vector3.Distance(from.position, to.position) + Quaternion.Angle(from.rotation, to.rotation) * Mathf.Deg2Rad * reach;
            // One radius apart: between two checks the area is still 87 % as thick, so there is no gap.
            int steps = Mathf.Max(1, Mathf.CeilToInt(way / area.Radius));
            for (int i = 0; i <= steps && windows.Contains(window); i++) Check(window, from.To(to, (float)i / steps), from, to);
        }

        // The area at one place of its way between two others.
        void Check(Window window, Pose pose, Pose from, Pose to)
        {
            Vector3 start = pose.position + pose.rotation * window.area.Start, end = pose.position + pose.rotation * window.area.End;
            var answer = SweepAnswer.GoesOn;
            int count = Physics.OverlapCapsuleNonAlloc(start, end, window.area.Radius, touched, hits, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count && windows.Contains(window); i++)
            {
                var now = window.handler.Touch(new SweepTouch(touched[i], window.blow, start, end, pose, from, to));
                if (now > answer) answer = now;
            }
            if (!Draw) return;
            Debug.DrawLine(start, end, answer switch { SweepAnswer.Hits => Color.red, SweepAnswer.PassesThrough => Color.yellow, _ => Color.green }, DrawingStays);
            if (answer == SweepAnswer.Hits) DrawCapsule(start, end, window.area.Radius, Color.red, DrawingStays);
        }

        /// <summary>Draws a capsule in the way the areas are drawn, for example around a body that can be hit.</summary>
        /// <param name="start">Middle of one end.</param>
        /// <param name="end">Middle of the other end.</param>
        /// <param name="radius">Metres.</param>
        /// <param name="color">Of the lines.</param>
        /// <param name="seconds">How long it stays; 0 for one frame.</param>
        public static void DrawCapsule(Vector3 start, Vector3 end, float radius, Color color, float seconds)
        {
            var lines = CapsuleLines.Of(start, end, radius);
            for (int i = 0; i + 1 < lines.Count; i += 2) Debug.DrawLine(lines[i], lines[i + 1], color, seconds);
        }
    }
}

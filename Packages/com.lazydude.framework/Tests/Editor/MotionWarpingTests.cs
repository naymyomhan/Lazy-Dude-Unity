using LazyDude.Animation;
using NUnit.Framework;
using UnityEngine;

namespace LazyDude.Tests
{
    public class MotionWarpingTests
    {
        // A clip that walks 2 m ahead with a sway and turns 30 degrees, played over a window of 0.5 s.
        const float Length = 0.5f;
        static Vector3 Authored(float t) { t /= Length; return new Vector3(0.2f * Mathf.Sin(t * Mathf.PI), 0.1f * t, 2f * t * t); }
        static float AuthoredYaw(float t) => 30f * t / Length;

        static Pose Play(MotionWarpWindow window, System.Func<float, WarpTarget> target, int steps, bool still = false, System.Action<float, Vector3> watch = null, Pose? start = null)
        {
            window.time = 0f;
            window.duration = Length;
            var pose = start ?? new Pose(new Vector3(5f, 1f, 5f), Quaternion.Euler(0f, 40f, 0f));
            float startYaw = pose.rotation.eulerAngles.y, turned = 0f;
            for (int i = 0; i < steps; i++)
            {
                float from = Length * i / steps, to = Length * (i + 1) / steps, dt = to - from;
                Vector3 World(Vector3 v) => Quaternion.Euler(0f, startYaw + turned - AuthoredYaw(from), 0f) * v;
                Vector3 delta = still ? Vector3.zero : World(Authored(to) - Authored(from)), rest = still ? Vector3.zero : World(Authored(Length) - Authored(from));
                float yaw = AuthoredYaw(to) - AuthoredYaw(from);
                MotionWarping.Warp(window, target(from), pose, rest, still ? 0f : LazyMath.Flat(Authored(Length)).magnitude, AuthoredYaw(Length) - AuthoredYaw(from), dt / (Length - from), dt, ref delta, ref yaw, from / Length);
                turned += yaw;
                pose = new Pose(pose.position + delta, Quaternion.Euler(0f, startYaw + turned, 0f));
                watch?.Invoke(to / Length, pose.position);
            }
            return pose;
        }

        static WarpTarget At(float x, float y, float z, float yaw) => new WarpTarget { position = new Vector3(x, y, z), rotation = Quaternion.Euler(0f, yaw, 0f) };
        static float Flat(Vector3 a, Vector3 b) => LazyMath.Flat(a - b).magnitude;
        static float Yaw(Pose pose) => pose.rotation.eulerAngles.y;

        [Test] public void Arrives_at_the_target_at_any_frame_rate([Values(1, 7, 60)] int steps, [Values] bool still)
        {
            var end = Play(new MotionWarpWindow(), _ => At(3f, 9f, 6f, 200f), steps, still);
            Assert.AreEqual(0f, Flat(end.position, new Vector3(3f, 0f, 6f)), 1e-3f);
            Assert.AreEqual(0f, Mathf.DeltaAngle(Yaw(end), 200f), 1e-2f);
        }

        [Test] public void Height_only_when_asked()
        {
            var target = At(5f, 3f, 8f, 0f);
            Assert.AreEqual(1.1f, Play(new MotionWarpWindow(), _ => target, 30, false).position.y, 1e-3f);
            Assert.AreEqual(3f, Play(new MotionWarpWindow { height = true }, _ => target, 30).position.y, 1e-3f);
        }

        [Test] public void Follows_a_target_that_moves()
        {
            var end = Play(new MotionWarpWindow(), t => At(5f + t * 4f, 0f, 8f, 0f), 120);
            Assert.AreEqual(0f, Flat(end.position, new Vector3(7f, 0f, 8f)), 0.05f);
        }

        [Test] public void Faces_the_target_without_going_there()
        {
            var target = At(5f, 0f, -20f, 0f);
            var end = Play(new MotionWarpWindow { translation = false, rotation = WarpRotation.FaceTarget }, _ => target, 60);
            Assert.AreEqual(0f, Mathf.DeltaAngle(Yaw(end), LazyMath.Yaw(target.position - end.position)), 0.5f);
        }

        [Test] public void Turns_no_faster_than_the_limit()
        {
            var end = Play(new MotionWarpWindow { maxTurnRate = 90f }, _ => At(5f, 0f, 8f, 220f), 60);
            Assert.AreEqual(45f, Mathf.Abs(Mathf.DeltaAngle(40f, Yaw(end))), 0.1f);
        }

        [Test] public void Goes_as_far_as_the_limit([Values(1, 60)] int steps, [Values] bool still)
        {
            var end = Play(new MotionWarpWindow { maxDistance = 3f }, _ => At(5f, 0f, 25f, 0f), steps, still);
            Assert.AreEqual(3f, Flat(end.position, new Vector3(5f, 0f, 5f)), 0.1f);   // the clip keeps its sway, which costs a little
        }

        [Test] public void The_target_may_say_how_far([Values(1.2f, 4f)] float metres, [Values(1, 60)] int steps, [Values] bool still, [Values(0f, 2f)] float ofWindow)
        {
            var target = At(5f, 0f, 25f, 0f);
            target.maxDistance = metres;
            var end = Play(new MotionWarpWindow { maxDistance = ofWindow }, _ => target, steps, still);
            Assert.AreEqual(metres, Flat(end.position, new Vector3(5f, 0f, 5f)), 0.1f);
        }

        // A clip that walks 1 m ahead in a second, with a window over all of it.
        static Vector3 Walk(float size, bool warped)
        {
            var info = new ClipInfo { length = 1f, rootSampleRate = 1f, rootPositions = new[] { Vector3.zero, Vector3.forward }, rootYaw = new[] { 0f, 0f } };
            var section = new MontageSection { name = "A", end = 1f, notifies = new AnimNotify[] { new MotionWarpWindow { target = "T", duration = 1f } } };
            var targets = new System.Collections.Generic.Dictionary<string, WarpTarget>();
            if (warped) targets["T"] = At(1f, 0f, 3f, 0f);
            var pose = Pose.identity;
            for (int i = 0; i < 50; i++)
            {
                MotionWarping.Step(new MontageSpan(section, info, i / 50f, (i + 1) / 50f), pose, targets, 1f / 50f, out var delta, out float turn, size);
                pose = new Pose(pose.position + delta, Quaternion.Euler(0f, turn, 0f) * pose.rotation);
            }
            return pose.position;
        }

        [Test] public void The_way_of_a_clip_grows_with_the_character([Values(0.5f, 1f, 1.3f)] float size)
        {
            Assert.AreEqual(0f, Vector3.Distance(Walk(size, false), Vector3.forward * size), 1e-3f);
            Assert.AreEqual(0f, Vector3.Distance(Walk(size, true), new Vector3(1f, 0f, 3f)), 1e-3f, "a target is where it is");
        }

        [Test] public void Keep_leaves_the_turning()
        {
            Assert.AreEqual(70f, Yaw(Play(new MotionWarpWindow { rotation = WarpRotation.Keep }, _ => At(5f, 0f, 8f, 200f), 60)), 1e-2f);
        }

        [Test] public void A_jump_bows_upwards_and_lands_on_the_target([Values(1, 7, 60)] int steps, [Values] bool still)
        {
            float top = 0f;
            var end = Play(new MotionWarpWindow { height = true, arc = 1.5f }, _ => At(5f, 2f, 9f, 40f), steps, still, (_, place) => top = Mathf.Max(top, place.y));
            Assert.AreEqual(2f, end.position.y, 1e-3f);
            Assert.AreEqual(9f, end.position.z, 1e-3f);
            if (steps == 60) Assert.AreEqual(3.05f, top, 0.05f);   // half of the climb, the bow, and a little that lies behind the middle
        }

        [Test] public void Rises_hangs_and_comes_down_on_the_target([Values(1, 7, 60)] int steps, [Values] bool still)
        {
            // The target goes on over the ground, and up a step, until the last window.
            var feet = new Vector3(5f, 1f, 8f);
            var pose = new Pose(new Vector3(5f, 1f, 5f), Quaternion.identity);
            Pose Run(MotionWarpWindow window, System.Action<float, Vector3> watch = null)
            {
                (window.height, window.rotation) = (true, WarpRotation.Keep);
                return pose = Play(window, _ => new WarpTarget { position = feet, rotation = Quaternion.identity }, steps, still, watch, pose);
            }
            Assert.AreEqual(4f, Run(new MotionWarpWindow { translation = false, above = 3f }).position.y, 1e-3f, "up");
            Run(new MotionWarpWindow { translation = false, above = 3f }, (_, place) => Assert.AreEqual(4f, place.y, still ? 1e-3f : 0.11f, "it hangs"));
            feet = new Vector3(6f, 1.3f, 9f);
            Assert.AreEqual(4.3f, Run(new MotionWarpWindow { translation = false, above = 3f }).position.y, 1e-3f, "as high above a target that went up a step");
            Assert.AreEqual(0f, (Run(new MotionWarpWindow()).position - feet).magnitude, 1e-3f, "down");
        }

        // First up along the wall, then over the edge.
        static AnimationCurve Early => AnimationCurve.Linear(0f, 0f, 0.5f, 1f);
        static AnimationCurve Late => new AnimationCurve(new Keyframe(0f, 0f, 0f, 0f), new Keyframe(0.5f, 0f, 0f, 2f), new Keyframe(1f, 1f, 2f, 2f));

        [Test] public void Curves_shape_the_way([Values] bool still)
        {
            var end = Play(new MotionWarpWindow { height = true, progress = Late, climb = Early }, _ => At(5f, 3f, 7f, 40f), 60, still, (share, place) =>
            {
                Assert.AreEqual(1f + 2f * Mathf.Clamp01(share * 2f), place.y, 0.01f);
                Assert.AreEqual(5f + 2f * Mathf.Clamp01(share * 2f - 1f), place.z, 0.01f);
            });
            Assert.AreEqual(0f, (end.position - new Vector3(5f, 3f, 7f)).magnitude, 1e-3f);
        }

        [Test] public void Curves_keep_to_the_limit([Values(1, 60)] int steps)
        {
            var end = Play(new MotionWarpWindow { maxDistance = 3f, progress = Late }, _ => At(5f, 0f, 25f, 0f), steps);
            Assert.AreEqual(3f, Flat(end.position, new Vector3(5f, 0f, 5f)), 0.01f);
        }

        [Test] public void Tells_what_is_wrong_with_the_curves()
        {
            Assert.IsNull(new MotionWarpWindow { target = "T", height = true, arc = 1f, climb = Early }.Problem);
            Assert.IsNotNull(new MotionWarpWindow { target = "T", arc = 1f }.Problem);
            Assert.IsNotNull(new MotionWarpWindow { target = "T", above = 1f }.Problem);
            Assert.IsNotNull(new MotionWarpWindow { target = "T", progress = AnimationCurve.Linear(0f, 0f, 1f, 0.5f) }.Problem);
        }
    }
}

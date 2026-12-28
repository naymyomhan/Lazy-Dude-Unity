using System.Linq;
using LazyDude.Animation;
using LazyDude.Animation.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LazyDude.Tests
{
    public class LocomotionTests
    {
        GameObject body;

        [TearDown] public void Clean() { if (body) Object.DestroyImmediate(body); }

        // Slows down evenly over one second; the feet land at 0.2 (left), 0.5 (right) and 0.8 (left).
        static ClipInfo Stop(float distance, Foot first = Foot.Left)
        {
            var other = first == Foot.Left ? Foot.Right : Foot.Left;
            var curve = new AnimationCurve();
            for (int i = 0; i <= 20; i++) { float left = 1f - i / 20f; curve.AddKey(new Keyframe(i / 20f, distance * left * left, -2f * distance * left, -2f * distance * left)); }
            return new ClipInfo
            {
                name = "Stop", length = 1f, kind = ClipKind.Stop, remainingDistance = curve,
                markers = new[] { new SyncMarker { foot = first, time = 0.2f }, new SyncMarker { foot = other, time = 0.5f }, new SyncMarker { foot = first, time = 0.8f } },
            };
        }

        [Test] public void Distance_matching_finds_the_moment_with_that_distance_left()
        {
            var clip = Stop(2f);
            Assert.AreEqual(0.5f, DistanceMatching.MatchDistance(clip, 0f, 0.5f), 0.005f);
            Assert.AreEqual(1f, DistanceMatching.MatchDistance(clip, 0f, 0f), 0.02f);
            Assert.AreEqual(0.5f, DistanceMatching.MatchDistance(clip, 0f, 1f, 2f), 0.005f, "twice the size, twice the way");
        }

        [Test] public void Distance_matching_never_goes_back()
        {
            Assert.AreEqual(0.7f, DistanceMatching.MatchDistance(Stop(2f), 0.7f, 1.5f));
        }

        // A body whose feet follow their height, both side by side; the hips are 0.9 m above them on the ground.
        static Vector3[] Path(float seconds, System.Func<float, float> feet, System.Func<float, float> hips, System.Func<float, float> forward)
        {
            const float rate = 60f;
            int count = Mathf.RoundToInt(seconds * rate) + 1;
            var body = new Vector3[count];
            var foot = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / rate;
                body[i] = new Vector3(0f, hips(t), forward(t));
                foot[i] = new Vector3(0f, feet(t), forward(t));
            }
            return BodyPath.Find(body, new[] { new[] { foot }, new[] { foot } }, rate);
        }

        // Leaves the ground at 0.5 s and is back after 0.4 s, at another height.
        static float Leap(float t, float from, float to)
        {
            if (t <= 0.5f) return from;
            if (t >= 0.9f) return to;
            float s = t - 0.5f;
            return from + (to - from) * s / 0.4f + 4.9f * s * (0.4f - s);
        }

        [Test] public void A_body_path_goes_down_with_a_jump_to_a_lower_place()
        {
            var path = Path(1.4f, t => Leap(t, 0.8f, 0f), t => 0.9f + Leap(t, 0.8f, 0f), t => 2f * Mathf.Clamp(t - 0.5f, 0f, 0.4f));
            Assert.AreEqual(0.8f, path[10].y, 0.01f, "stands above");
            Assert.AreEqual(Leap(0.7f, 0.8f, 0f), path[42].y, 0.03f, "in the air");
            Assert.AreEqual(0f, path[70].y, 0.01f, "stands below");
            Assert.AreEqual(0.8f, path[^1].z, 0.01f, "follows the hips forward");
        }

        [Test] public void A_body_path_leaves_a_hop_on_level_ground_in_the_pose()
        {
            foreach (var place in Path(1.4f, t => Leap(t, 0f, 0f), t => 0.9f + Leap(t, 0f, 0f), _ => 0f)) Assert.AreEqual(0f, place.y, 0.01f);
        }

        [Test] public void A_body_path_begins_in_the_air_when_the_clip_does()
        {
            var path = Path(1f, t => Mathf.Max(0f, 1.2f - 4.9f * t * t), t => 0.9f + Mathf.Max(0f, 1.2f - 4.9f * t * t), _ => 0f);
            Assert.AreEqual(1.2f, path[0].y, 0.01f);
            Assert.AreEqual(1.2f - 4.9f * 0.09f, path[18].y, 0.03f);
            Assert.AreEqual(0f, path[^1].y, 0.01f);
        }

        [Test] public void A_body_path_does_not_follow_a_body_that_leans_or_crouches_over_its_feet()
        {
            var hips = new Vector3[61];
            for (int i = 0; i < hips.Length; i++) hips[i] = new Vector3(0f, 0.9f - 0.005f * i, 0.3f * Mathf.Sin(i * Mathf.PI / 60f));
            var feet = new[] { new[] { new Vector3[61] }, new[] { new Vector3[61] } };
            var path = BodyPath.Find(hips, feet, 60f);
            foreach (var place in path) Assert.AreEqual(path[0], place);
            Assert.AreEqual(0f, path[0].y);
        }

        [Test] public void A_body_path_never_jumps()
        {
            var path = Path(1.4f, t => Leap(t, 0.8f, 0f), t => 0.9f + Leap(t, 0.8f, 0f), t => 2f * Mathf.Clamp(t - 0.4f, 0f, 0.6f));
            for (int i = 1; i < path.Length; i++) Assert.Less((path[i] - path[i - 1]).magnitude, 0.12f, $"sample {i}");
        }

        const float Walk = 1.85f;

        [TestCase(1.85f)] [TestCase(3f)]
        public void At_the_speed_of_the_clip_and_above_nothing_changes(float goal)
        {
            var pace = new GaitPace();
            for (float speed = 0f; speed <= goal; speed += 0.05f)
            {
                pace.Tick(speed, goal, Walk, 0.05f);
                Assert.AreEqual((speed, 1f), (pace.Speed, pace.Rate));
            }
        }

        [Test] public void A_slower_walk_plays_the_whole_clip_slowly()
        {
            var pace = new GaitPace();
            pace.Tick(0f, 1.3f, Walk, 0.05f);
            Assert.AreEqual(0f, pace.Speed, "from standing it is mixed in");
            pace.Tick(0.65f, 1.3f, Walk, 0.05f);
            Assert.AreEqual(Walk / 2f, pace.Speed, 1e-4f, "half of it after half of the way");
            pace.Tick(1.3f, 1.3f, Walk, 0.05f);
            Assert.AreEqual(Walk, pace.Speed, 1e-4f);
            Assert.AreEqual(1.3f / Walk, pace.Rate, 1e-4f);
        }

        [Test] public void A_change_of_pace_does_not_mix_in_standing()
        {
            var pace = new GaitPace();
            pace.Tick(0f, 1.2f, Walk, 0.1f);
            float speed = 1.2f;
            foreach (float goal in new[] { 1.8f, 1.2f, 3f, 1.2f })
                while (Mathf.Abs(speed - goal) > 1e-4f)
                {
                    speed = Mathf.MoveTowards(speed, goal, 0.1f);
                    pace.Tick(speed, goal, Walk, 0.1f);
                    Assert.AreEqual(Mathf.Max(speed, Walk), pace.Speed, 1e-3f, $"at {speed} on the way to {goal}");
                }
        }

        [Test] public void A_slow_walk_stops_at_its_own_pace()
        {
            var pace = new GaitPace();
            pace.Tick(1.3f, 1.3f, Walk, 0.1f);
            pace.Tick(0.65f, 0f, Walk, 0.1f);
            Assert.AreEqual(1.3f / Walk, pace.Rate, 1e-4f);
            pace.Tick(0f, 0f, Walk, 0.1f);
            Assert.AreEqual(0f, pace.Speed);
        }

        [Test] public void Sync_lets_the_parameter_set_the_rate_once()
        {
            var controller = new UnityEditor.Animations.AnimatorController();
            var state = new UnityEditor.Animations.AnimatorState();
            BlendTreeSync.UseRate(controller, state);
            BlendTreeSync.UseRate(controller, state);
            Assert.AreEqual(1, controller.parameters.Length);
            Assert.AreEqual((SyncGroupPlayer.RateParameter, 1f), (controller.parameters[0].name, controller.parameters[0].defaultFloat), "the trees play as before until it is set");
            Assert.IsTrue(state.speedParameterActive && state.speedParameter == SyncGroupPlayer.RateParameter);
            Object.DestroyImmediate(state);
            Object.DestroyImmediate(controller);
        }

        [Test] public void Stop_plan_brakes_to_exactly_the_planned_place()
        {
            var matching = (body = new GameObject()).AddComponent<DistanceMatching>();
            var phase = new FootPhase { previous = Foot.Left, next = Foot.Right, between = 0.5f };
            Assert.IsTrue(matching.TryPlanStop(phase, 3f, 8f, Stop(2f), Stop(2f, Foot.Right), out var plan));
            Assert.AreEqual(plan.distance, DistanceMatching.StopDistance(3f, plan.deceleration), 1e-4f);
            Assert.That(plan.deceleration, Is.InRange(matching.stopBrakingMin, matching.stopBrakingMax));
            // The first clip has 0.845 m left at this foot phase, the other 0.245 m; the natural stop takes 0.56 m.
            Assert.AreEqual(0.845f, plan.distance, 0.01f);
        }

        [Test] public void Stop_plan_refuses_impossible_braking()
        {
            var matching = (body = new GameObject()).AddComponent<DistanceMatching>();
            var phase = new FootPhase { previous = Foot.Left, next = Foot.Right, between = 0f };
            Assert.IsFalse(matching.TryPlanStop(phase, 30f, 8f, Stop(0.5f), Stop(0.5f, Foot.Right), out _));
        }

        [Test] public void Bone_path_and_root_motion_are_read_between_samples()
        {
            var clip = new ClipInfo
            {
                length = 1f, rootSampleRate = 2f, rootPositions = new[] { Vector3.zero, Vector3.forward, Vector3.forward * 3f }, rootYaw = new[] { 0f, 90f, 90f },
                bonePaths = new[] { new BonePath { bone = HumanBodyBones.RightHand, poses = new[] { Pose.identity, new Pose(Vector3.up, Quaternion.identity), new Pose(Vector3.up * 2f, Quaternion.identity) } } },
            };
            clip.SampleRoot(0.25f, out var position, out float yaw);
            Assert.AreEqual(0.5f, position.z, 1e-4f);
            Assert.AreEqual(45f, yaw, 1e-3f);
            Assert.AreEqual(1.5f, clip.SampleBone(HumanBodyBones.RightHand, 0.75f).position.y, 1e-4f);
            Assert.IsFalse(clip.HasPath(HumanBodyBones.LeftHand));
            // From the middle on the character looks to the right, so the way ahead of the clip lies to its left.
            clip.RootDelta(0.5f, 1f, out var step, out float turn);
            Assert.AreEqual(2f, step.magnitude, 1e-3f);
            Assert.AreEqual(-2f, step.x, 1e-3f);
            Assert.AreEqual(0f, turn, 1e-3f);
        }

        // A thigh that swings 900 degrees per second is at 20 degrees when its clip changes to one that holds it still.
        const float Swing = 900f, Frame = 0.05f, Fade = 4.74f / 0.25f;

        static CarriedRotation SwingingThigh(out float angle)
        {
            var bone = new CarriedRotation();
            bone.Begin(Turned(20f - Swing * Frame));
            bone.Step(Turned(angle = 20f), 0f, 2000f, Frame);
            return bone;
        }

        static Quaternion Turned(float degrees) => Quaternion.AngleAxis(degrees, Vector3.right);

        [Test] public void A_change_of_clip_goes_on_from_the_old_pose_at_the_old_speed()
        {
            var bone = SwingingThigh(out float angle);
            bone.Change(Turned(-30f), 0f, 0.001f);
            Assert.AreEqual(angle + Swing * 0.001f, Quaternion.Angle(Quaternion.identity, bone.Output), 0.05f);
            float before = Quaternion.Angle(Turned(-30f), bone.Output);
            bone.Step(Turned(-30f), Fade, 2000f, 0.001f);
            Assert.AreEqual(Swing * 0.001f, Quaternion.Angle(Turned(-30f), bone.Output) - before, 0.1f);
        }

        [Test] public void The_old_pose_is_gone_after_the_duration()
        {
            var bone = SwingingThigh(out _);
            bone.Change(Turned(-30f), 0f, Frame);
            float start = bone.Distance;
            for (int i = 0; i < 10; i++) bone.Step(Turned(-30f), Fade, 2000f, Frame);
            Assert.Less(bone.Distance, start * 0.05f);
        }

        [Test] public void Changes_in_every_frame_do_not_carry_a_bone_away()
        {
            foreach (float frame in new[] { 1f / 60f, 1f / 30f, 1f / 20f })
            {
                var bone = SwingingThigh(out _);
                bone.Change(Turned(20f), 0f, frame);
                float furthest = 0f;
                for (int i = 0; i < 60; i++)
                {
                    bone.Change(Turned(i % 2 == 0 ? 0f : 20f), Fade, frame);
                    furthest = Mathf.Max(furthest, Quaternion.Angle(Turned(20f), bone.Output));
                }
                // One change with this speed overshoots by speed / (fade * e) = 17 degrees after its first frame.
                Assert.Less(furthest, Swing * frame + 20f, $"at {frame:0.000} s a frame");
                Assert.Less(Quaternion.Angle(Turned(10f), bone.Output), 15f, "it stays with the clips");
            }
        }

        [Test] public void A_carried_position_fades_through_changes_in_every_frame()
        {
            var hips = new CarriedPosition();
            hips.Begin(Vector3.zero);
            hips.Step(Vector3.up * 0.1f, 0f, Frame);   // 2 m/s
            hips.Change(Vector3.zero, 0f, Frame);
            for (int i = 0; i < 40; i++) hips.Change(Vector3.zero, Fade, Frame);
            Assert.Less(hips.Output.magnitude, 0.001f);
        }

        // A side step can be made with its root looking along the way and its body turned back.
        [Test] public void A_root_that_only_stands_turned_is_no_movement()
        {
            CollectionAssert.AreEqual(new[] { 0f, 0f, 0f }, RawClip.Turning(new[] { -90f, -89.9f, -90f }));
            CollectionAssert.AreEqual(new[] { 90f, 120f, 180f }, RawClip.Turning(new[] { 90f, 120f, 180f }));
        }

        // Walks to the left at 0.9 m/s without leaving its place: a foot is down for 60% of a cycle, then swings back over the ground.
        [Test] public void Footfalls_of_a_walk_on_the_spot_are_where_the_feet_land()
        {
            const float speed = 0.9f, down = 0.6f, length = 1.2f;
            const int samples = 144;
            FootTrack Track(Foot foot, float lands)
            {
                Vector3[] Path(float height) => Enumerable.Range(0, samples + 1).Select(i =>
                {
                    float t = Mathf.Repeat((float)i / samples - lands, 1f), half = speed * length * down / 2f;
                    if (t < down) return new Vector3(Mathf.Lerp(-half, half, t / down), height, 0f);
                    float swing = (t - down) / (1f - down);
                    return new Vector3(Mathf.Lerp(half, -half, Mathf.SmoothStep(0f, 1f, swing)), height + 0.12f * Mathf.Sin(swing * Mathf.PI), 0f);
                }).ToArray();
                return new FootTrack { foot = foot, heel = Path(0.08f), ball = Path(0f) };
            }
            var raw = new RawClip
            {
                length = length, rootRate = 1f / length, rootPositions = new Vector3[2], rootYaw = new float[2],
                feet = new[] { Track(Foot.Left, 0.2f), Track(Foot.Right, 0.7f) },
            };
            var info = new ClipInfo();
            ClipAnalyzer.Fill(info, raw, ClipKind.Cycle);
            CollectionAssert.AreEqual(new[] { Foot.Left, Foot.Right }, info.markers.Select(m => m.foot));
            Assert.AreEqual(0.2f * length, info.markers[0].time, 0.05f);
            Assert.AreEqual(0.7f * length, info.markers[1].time, 0.05f);
        }

        // Runs 6 units forward and turns to the right; the feet are where the body has them.
        [Test] public void Taking_out_the_movement_leaves_hands_and_feet_at_the_body()
        {
            var clip = new AnimationClip();
            void Set(string channel, float from, float to) => AnimationUtility.SetEditorCurve(clip,
                EditorCurveBinding.FloatCurve("", typeof(Animator), channel), AnimationCurve.Linear(0f, from, 1f, to));
            float Get(string channel, float time) => AnimationUtility.GetEditorCurve(clip,
                EditorCurveBinding.FloatCurve("", typeof(Animator), channel)).Evaluate(time);
            float half = 45f * Mathf.Deg2Rad;
            foreach (var (channel, from, to) in new[] { ("RootT.x", 0f, 0f), ("RootT.y", 1f, 1f), ("RootT.z", 0f, 6f),
                ("RootQ.x", 0f, 0f), ("RootQ.y", 0f, Mathf.Sin(half)), ("RootQ.z", 0f, 0f), ("RootQ.w", 1f, Mathf.Cos(half)) }) Set(channel, from, to);
            foreach (string limb in new[] { "LeftFoot", "RightFoot", "LeftHand", "RightHand" })
                foreach (var (channel, value) in new[] { ("T.x", 0.1f), ("T.y", -0.8f), ("T.z", 0.4f), ("Q.x", 0f), ("Q.y", 0f), ("Q.z", 0f), ("Q.w", 1f) })
                    Set(limb + channel, value, value);

            // Metres, for an avatar of scale 0.5.
            RootTrackStripper.Strip(clip, new RootTrackStripper.RootTrack { rate = 1f, humanScale = 0.5f, positions = new[] { Vector3.zero, Vector3.forward * 3f }, yaw = new[] { 0f, 90f } });

            Assert.AreEqual(0f, Get("RootT.z", 1f), 1e-3f, "the body stays in place");
            Assert.AreEqual(1f, Get("RootQ.w", 1f), 1e-3f, "and keeps its front");
            foreach (string limb in new[] { "LeftFoot", "RightFoot", "LeftHand", "RightHand" })
            {
                Assert.AreEqual(0.1f, Get(limb + "T.x", 1f), 1e-3f, limb);
                Assert.AreEqual(0.4f, Get(limb + "T.z", 1f), 1e-3f, limb);
                Assert.AreEqual(1f, Get(limb + "Q.w", 1f), 1e-3f, limb);
            }
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using LazyDude.Animation;
using LazyDude.Animation.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Playables;

namespace LazyDude.Tests
{
    public class HandPoseTests
    {
        readonly List<Object> made = new List<Object>();
        T Keep<T>(T item) where T : Object { made.Add(item); return item; }

        [TearDown] public void Clean()
        {
            foreach (var played in made.OfType<Animator>().Where(a => a).Select(a => a.GetComponent<AnimatorGraph>())) if (played && played.Graph.IsValid()) played.Graph.Destroy();
            foreach (var hands in made.OfType<Animator>().Where(a => a).Select(a => a.GetComponent<HandPoses>())) if (hands) hands.Call("OnDestroy");
            foreach (var item in made) if (item) Object.DestroyImmediate(item is Animator animator ? animator.gameObject : item);
            made.Clear();
        }

        // Somebody who moves everything, also his fingers and with Foot IK, and has a pose for each hand or not.
        class Fighter
        {
            public Animator body;
            public AnimatorGraph graph;
            public HandPoses hands;
            public MontagePlayer montages;
            public void Frame(float dt) { montages.Tick(dt); if (hands) hands.Step(dt); graph.Graph.Evaluate(dt); }
            public Quaternion Turn(HumanBodyBones bone) => body.GetBoneTransform(bone).localRotation;
        }

        static readonly HumanBodyBones[] Fingers = Enumerable.Range((int)HumanBodyBones.LeftThumbProximal, 30).Select(i => (HumanBodyBones)i).ToArray();
        static HumanBodyBones[] Rest(Fighter who) => Enumerable.Range(0, (int)HumanBodyBones.LastBone).Select(i => (HumanBodyBones)i).Where(b => !Fingers.Contains(b) && who.body.GetBoneTransform(b)).ToArray();

        Fighter Make(bool hands = true, bool fingers = true)
        {
            var controller = Keep(new AnimatorController());
            controller.AddLayer("Base");
            controller.layers[0].stateMachine.AddState("Idle").motion = Clip(1f, 0.1f);
            var body = Keep(TestHuman.Make(made, fingers: fingers));
            body.runtimeAnimatorController = controller;
            body.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var who = new Fighter { body = body, graph = body.gameObject.AddComponent<AnimatorGraph>(), montages = body.gameObject.AddComponent<MontagePlayer>() };
            var serialized = new SerializedObject(who.montages);
            serialized.FindProperty("graph").objectReferenceValue = who.graph;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            who.graph.Graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            if (hands) who.hands = body.gameObject.AddComponent<HandPoses>().Wake();
            return who;
        }

        AnimationClip Clip(float length, float amount)
        {
            var clip = Keep(new AnimationClip());
            void Curve(string channel, float from, float to) => clip.SetCurve("", typeof(Animator), channel, AnimationCurve.Linear(0f, from, length, to));
            Curve("RootT.y", 1f, 0.9f); Curve("RootQ.w", 1f, 1f);
            for (int i = 0; i < HumanTrait.MuscleCount; i++)
            {
                Curve(CurveOf(HumanTrait.MuscleName[i]), Mathf.Sin(i) * amount, Mathf.Cos(i) * amount);
            }
            foreach (var (foot, x) in new[] { ("LeftFoot", -0.12f), ("RightFoot", 0.12f) }) { Curve(foot + "T.x", x, x); Curve(foot + "T.y", -0.8f, -0.7f); Curve(foot + "T.z", 0f, 0.1f); Curve(foot + "Q.w", 1f, 1f); }
            return clip;
        }

        // A clip calls "Left Index 1 Stretched" LeftHand.Index.1 Stretched.
        static string CurveOf(string muscle)
        {
            var words = muscle.Split(' ');
            return new[] { "Thumb", "Index", "Middle", "Ring", "Little" }.Contains(words[1]) ? $"{words[0]}Hand.{words[1]}.{string.Join(" ", words.Skip(2))}" : muscle;
        }

        HandPose Pose(float bend)
        {
            var pose = Keep(ScriptableObject.CreateInstance<HandPose>());
            for (int i = 0; i < 5; i++) pose[i] = new HandPose.Finger { knuckle = bend, middle = bend * 0.8f, tip = bend * 0.5f, spread = 0.1f * i };
            return pose;
        }

        MontageAsset Montage(params AnimNotify[] notifies)
        {
            var montage = Keep(ScriptableObject.CreateInstance<MontageAsset>());
            montage.sections = new[] { new MontageSection { name = "Blow", clip = Clip(1f, 0.6f), end = 1f, notifies = notifies } };
            return montage;
        }

        static float Apart(Fighter a, Fighter b, IEnumerable<HumanBodyBones> bones) => bones.Max(x => Quaternion.Angle(a.Turn(x), b.Turn(x)));
        static IEnumerable<HumanBodyBones> Side(bool right) => Fingers.Skip(right ? 15 : 0).Take(15);
        // Two hands are in the same pose when each looks like that of somebody who only has this pose.
        Fighter Like(HandPose pose) { var who = Make(); (who.hands.Left, who.hands.Right) = (pose, pose); who.Frame(0f); return who; }

        [Test] public void The_fingers_have_the_pose_and_the_rest_of_the_body_the_clip()
        {
            Fighter plain = Make(false), armed = Make();
            HandPose grip = Pose(0.8f), open = Pose(-0.3f);
            (armed.hands.Right, armed.hands.Left) = (grip, open);
            Fighter gripped = Like(grip), opened = Like(open);
            var montage = Montage();
            plain.montages.Play(montage);
            armed.montages.Play(montage);   // a layer that is newer than the pose
            for (int i = 0; i < 30; i++)
            {
                plain.Frame(1f / 30f);
                armed.Frame(1f / 30f);
                Assert.Less(Apart(armed, gripped, Side(true)), 0.1f, $"right hand, frame {i}");
                Assert.Less(Apart(armed, opened, Side(false)), 0.1f, $"left hand, frame {i}");
                Assert.Less(Apart(armed, plain, Rest(plain)), 0.05f, $"body, frame {i}");
                foreach (var bone in Rest(plain)) Assert.Less((armed.body.GetBoneTransform(bone).position - plain.body.GetBoneTransform(bone).position).magnitude, 1e-4f, $"{bone}, frame {i}");
            }
            Assert.Greater(Apart(armed, plain, Fingers), 30f, "the clip has other fingers");
        }

        [Test] public void Without_a_pose_the_clip_stays_and_a_hand_without_fingers_is_no_error()
        {
            Fighter plain = Make(false), empty = Make(), stump = Make(fingers: false);
            stump.hands.Right = Pose(0.5f);
            foreach (var who in new[] { plain, empty, stump }) { who.montages.Play(Montage()); for (int i = 0; i < 5; i++) who.Frame(0.05f); }
            foreach (var bone in Fingers.Concat(Rest(plain))) Assert.IsTrue(empty.body.GetBoneTransform(bone));
            var same = Montage();
            plain.montages.Play(same); empty.montages.Play(same);
            for (int i = 0; i < 10; i++) { plain.Frame(0.05f); empty.Frame(0.05f); }
            Assert.Less(Apart(plain, empty, Fingers.Concat(Rest(plain))), 0.01f);
        }

        [Test] public void Goes_from_pose_to_pose_without_a_jump([Values(30f, 60f, 144f)] float fps, [Values(false, true)] bool changesItsMind)
        {
            HandPose first = Pose(-0.5f), second = Pose(0.8f), third = Pose(0.1f);
            var who = Make();
            who.hands.Right = first;
            who.Frame(1f / fps);
            Assert.Less(Apart(who, Like(first), Side(true)), 0.1f, "it appears with it");
            who.hands.Right = second;
            var goal = Like(changesItsMind ? third : second);
            var was = Side(true).ToDictionary(b => b, b => who.Turn(b));
            float fastest = 0f, took = 0f;
            for (float t = 0f; t < 0.6f; t += 1f / fps)
            {
                if (changesItsMind && t >= 0.07f) who.hands.Right = third;
                who.Frame(1f / fps);
                foreach (var bone in Side(true)) { fastest = Mathf.Max(fastest, Quaternion.Angle(was[bone], who.Turn(bone)) * fps); was[bone] = who.Turn(bone); }
                if (Apart(who, goal, Side(true)) > 0.5f) took = t + 1f / fps;
            }
            Debug.Log($"{fps} fps: there after {took:0.000} s, at most {fastest:0} deg/s");
            Assert.LessOrEqual(took, (changesItsMind ? 0.07f + 1f / fps : 0f) + 0.15f + 1f / fps);
            Assert.Less(fastest, 1000f, "a jump would be faster");
        }

        [Test] public void A_window_shows_the_fingers_of_the_clip_or_another_pose([Values(false, true)] bool interrupted, [Values(false, true)] bool fist)
        {
            HandPose grip = Pose(0.8f), closed = Pose(1f);
            Fighter plain = Make(false), who = Make();
            who.hands.Right = grip;
            var montage = Montage(new HandPoseWindow { hands = Hands.Right, pose = fist ? closed : null, time = 0.1f, duration = 0.4f });
            plain.montages.Play(montage);
            who.montages.Play(montage);
            who.hands.Step(0f);
            float fastest = 0f;
            void Run(float seconds)
            {
                for (int i = 0; i < Mathf.RoundToInt(seconds * 60f); i++)
                {
                    var was = Side(true).ToDictionary(b => b, b => who.Turn(b));
                    plain.Frame(1f / 60f);
                    who.Frame(1f / 60f);
                    if (i > 0) fastest = Mathf.Max(fastest, was.Max(b => Quaternion.Angle(b.Value, who.Turn(b.Key))) * 60f);
                }
            }
            Run(0.4f);
            Assert.Less(Apart(who, fist ? Like(closed) : plain, Side(true)), 0.2f, "in the window");
            if (interrupted) { who.montages.Play(Montage()); plain.montages.Play(Montage()); Run(0.2f); }
            else Run(0.3f);
            Assert.Less(Apart(who, Like(grip), Side(true)), 0.2f, "after it the grip again");
            Debug.Log($"window: at most {fastest:0} deg/s");
            Assert.Less(fastest, 1500f, "a jump would be faster");
        }

        [Test] public void Windows_that_follow_each_other_and_overlap_are_seen_in_order()
        {
            HandPose grip = Pose(0f), one = Pose(0.5f), two = Pose(1f);
            var who = Make();
            (who.hands.Left, who.hands.Right) = (grip, grip);
            void Wait() { for (int i = 0; i < 20; i++) who.Frame(0.02f); }
            var before = who.hands.Hold(Hands.Both, one);
            Wait();
            var stood = Fingers.ToDictionary(b => b, b => who.Turn(b));
            before.Release();
            who.Frame(0.03f);
            var first = who.hands.Hold(Hands.Both, one);
            who.Frame(0.03f);
            foreach (var bone in Fingers) Assert.Less(Quaternion.Angle(stood[bone], who.Turn(bone)), 0.05f, "one window ends with a frame, the next begins with the next frame");
            var second = who.hands.Hold(Hands.Left, two);
            Wait();
            Assert.Less(Apart(who, Like(two), Side(false)) + Apart(who, Like(one), Side(true)), 0.2f);
            first.Release();
            Wait();
            Assert.Less(Apart(who, Like(two), Side(false)) + Apart(who, Like(grip), Side(true)), 0.2f, "the newer one stays");
            second.Release();
            second.Release();
            Wait();
            Assert.Less(Apart(who, Like(grip), Fingers), 0.2f);
        }

        [Test] public void Waits_while_time_stands_still_and_follows_the_asset()
        {
            HandPose pose = Pose(0f), other = Pose(1f);
            var who = Make();
            who.hands.Right = pose;
            for (int i = 0; i < 3; i++) who.Frame(0.02f);
            who.hands.Right = other;
            var stood = Fingers.ToDictionary(b => b, b => who.Turn(b));
            for (int i = 0; i < 5; i++) who.Frame(0f);
            foreach (var bone in Side(true)) Assert.Less(Quaternion.Angle(stood[bone], who.Turn(bone)), 0.01f);
            for (int i = 0; i < 20; i++) who.Frame(0.02f);
            other.index.knuckle = -1f;
            who.Frame(0f);
            Assert.Less(Apart(who, Like(other), Side(true)), 0.1f, "tuned while it is seen");
        }

        [Test] public void Leaves_the_graph_as_it_was()
        {
            Fighter plain = Make(false), who = Make();
            who.hands.Right = Pose(1f);
            who.Frame(0.02f);
            who.hands.Call("OnDestroy");
            who.hands = null;
            for (int i = 0; i < 3; i++) who.Frame(0.02f);
            for (int i = 0; i < 4; i++) plain.Frame(0.02f);
            Assert.Less(Apart(plain, who, Fingers.Concat(Rest(plain))), 0.01f);
        }

        [Test] public void Takes_the_fingers_out_of_a_clip()
        {
            var clip = Clip(1f, 0.6f);
            var plain = Make(false);
            var montage = Montage();
            montage.sections[0].clip = clip;
            montage.blendIn = 0.01f;
            plain.montages.Play(montage);
            for (int i = 0; i < 10; i++) plain.Frame(0.05f);
            foreach (bool right in new[] { false, true })
            {
                Assert.IsTrue(HandPoseClips.Read(clip, right, 0.5f, out var muscles));
                var pose = Keep(ScriptableObject.CreateInstance<HandPose>());
                pose.Write(muscles);
                Assert.Less(Apart(plain, Like(pose), Side(right)), 0.2f, right ? "right" : "left");
            }
            Assert.IsFalse(HandPoseClips.Read(Keep(new AnimationClip()), true, 0f, out _));
            Assert.IsFalse(HandPoseClips.Read(null, true, 0f, out _));
        }

        [Test] public void Finds_an_avatar_that_begins_the_fingers_in_the_palm()
        {
            Assert.IsNull(HandPoses.AvatarProblem(Make().body));
            Assert.IsNull(HandPoses.AvatarProblem(Make(fingers: false).body), "no fingers at all");
            var body = Make().body;
            var index = body.GetBoneTransform(HumanBodyBones.LeftIndexProximal);
            index.position = Vector3.Lerp(body.GetBoneTransform(HumanBodyBones.LeftHand).position, index.position, 0.2f);
            body.GetBoneTransform(HumanBodyBones.LeftIndexIntermediate).position = index.position + Vector3.left * 0.07f;
            StringAssert.Contains("palm", HandPoses.AvatarProblem(body));
        }

        [Test] public void The_preview_knows_the_muscles_in_the_same_order()
        {
            foreach (bool right in new[] { false, true })
            {
                int first = HumanTrait.MuscleFromBone((int)(right ? HumanBodyBones.RightThumbProximal : HumanBodyBones.LeftThumbProximal), 2);
                for (int i = 0; i < HandPose.Muscles; i++)
                    Assert.AreEqual(CurveOf(HumanTrait.MuscleName[first + i]), HandPose.MuscleOf(right, i).name);
            }
        }
    }
}

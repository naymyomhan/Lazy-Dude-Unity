using System.Collections.Generic;
using System.Linq;
using LazyDude.Animation;
using NUnit.Framework;
using UnityEngine;

namespace LazyDude.Tests
{
    /// <summary>Hands and feet on targets, on a Humanoid of bare bones.</summary>
    public class LimbTests
    {
        const float Dt = 0.02f;

        readonly List<Object> made = new List<Object>();
        readonly Dictionary<Transform, (Vector3 place, Quaternion turn)> clip = new Dictionary<Transform, (Vector3, Quaternion)>();
        Animator human;
        LimbIK ik;

        [SetUp] public void Make() => Make(false);

        void Make(bool lying)
        {
            human = TestHuman.Make(made, lying);
            // Standing with the arms down and everything bent a little, as in any clip.
            Bone(HumanBodyBones.LeftUpperArm).Rotate(new Vector3(0f, 0f, 70f));
            Bone(HumanBodyBones.RightUpperArm).Rotate(new Vector3(0f, 0f, -70f));
            Bone(HumanBodyBones.LeftLowerArm).Rotate(new Vector3(0f, 30f, 0f));
            Bone(HumanBodyBones.RightLowerArm).Rotate(new Vector3(0f, -30f, 0f));
            foreach (var bone in human.GetComponentsInChildren<Transform>()) if (bone != human.transform) clip[bone] = (bone.localPosition, bone.localRotation);
            ik = human.gameObject.AddComponent<LimbIK>().Wake();
        }

        [TearDown] public void Clean()
        {
            foreach (var item in made) if (item) Object.DestroyImmediate(item);
            made.Clear();
            clip.Clear();
        }

        Transform Bone(HumanBodyBones bone) => human.GetBoneTransform(bone);
        Transform Hand => Bone(HumanBodyBones.RightHand);
        Transform Hips => Bone(HumanBodyBones.Hips);

        // The Animator writes the pose again in every frame.
        void Frame(float dt = Dt)
        {
            foreach (var (bone, (place, turn)) in clip.Select(c => (c.Key, c.Value))) (bone.localPosition, bone.localRotation) = (place, turn);
            ik.Call("Reach", dt);
        }

        void Frames(float seconds) { for (int i = 0, n = Mathf.RoundToInt(seconds / Dt); i < n; i++) Frame(); }

        // The palm, from the directions of the bones: in the T-pose the right hand points to the right.
        Vector3 Palm => Hand.position + Hand.rotation * new Vector3(0.08f, -0.03f, 0f);
        static void Near(Vector3 wanted, Vector3 is_, float within = 1e-3f) => Assert.Less((wanted - is_).magnitude, within, $"wanted {wanted:F3}, is {is_:F3}");

        [Test] public void The_palm_is_exactly_at_the_target([Values(0f, 130f)] float turned, [Values] bool withRotation, [Values] bool lying)
        {
            if (lying) { Clean(); Make(true); }
            human.transform.SetPositionAndRotation(new Vector3(3f, 1f, -2f), Quaternion.Euler(0f, turned, 0f));
            Vector3 place = human.transform.TransformPoint(new Vector3(0.25f, 1.5f, 0.35f));
            Quaternion rotation = human.transform.rotation * Quaternion.LookRotation(Vector3.up, Vector3.back);
            ik.Hold(Limb.RightHand, new LimbTarget(place, withRotation ? rotation : (Quaternion?)null));
            Frames(0.3f);
            Near(place, Palm);
            if (!withRotation) return;
            Near(rotation * Vector3.forward, Hand.right);   // the fingers
            Near(rotation * Vector3.up, Hand.up);           // the back of the hand
        }

        [Test] public void The_ball_of_the_foot_is_at_the_target([Values] bool lying)
        {
            if (lying) { Clean(); Make(true); }
            var place = new Vector3(0.12f, 0.3f, 0.2f);
            ik.Hold(Limb.RightFoot, new LimbTarget(place, Quaternion.identity));
            Frames(0.3f);
            var foot = Bone(HumanBodyBones.RightFoot);
            Near(place, foot.position + new Vector3(0f, -0.08f, 0.1f));
            Near(Vector3.up, foot.up);
            Assert.Greater(Bone(HumanBodyBones.RightLowerLeg).position.z, foot.position.z + 0.05f, "a knee bends forward");
        }

        [Test] public void Bones_keep_their_length()
        {
            float Length(HumanBodyBones a, HumanBodyBones b) => (Bone(a).position - Bone(b).position).magnitude;
            ik.Hold(Limb.RightHand, new LimbTarget(new Vector3(0.5f, 1.8f, 0.3f)));
            Frames(0.3f);
            Assert.AreEqual(0.27f, Length(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm), 1e-4f);
            Assert.AreEqual(0.25f, Length(HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand), 1e-4f);
        }

        [Test] public void The_elbow_points_where_it_should()
        {
            foreach (var direction in new[] { Vector3.down, Vector3.right, Vector3.up })
            {
                ik.Hold(Limb.RightHand, new LimbTarget(new Vector3(0.18f, 1.4f, 0.4f), Quaternion.identity, direction), 0f);
                Frame();
                Vector3 middle = (Bone(HumanBodyBones.RightUpperArm).position + Hand.position) / 2f;
                Assert.Less(Vector3.Angle(direction, Bone(HumanBodyBones.RightLowerArm).position - middle), 12f, direction.ToString());
            }
        }

        [Test] public void The_other_limbs_stay_in_the_clip()
        {
            Vector3 left = Bone(HumanBodyBones.LeftHand).position, foot = Bone(HumanBodyBones.LeftFoot).position;
            ik.Hold(Limb.RightHand, new LimbTarget(new Vector3(0.3f, 1.4f, 0.3f)));
            Frames(0.3f);
            Near(left, Bone(HumanBodyBones.LeftHand).position, 1e-5f);
            Near(foot, Bone(HumanBodyBones.LeftFoot).position, 1e-5f);
            Assert.AreEqual(Vector3.zero, ik.HipShift);
        }

        [Test] public void The_hips_help_when_it_is_too_far()
        {
            var place = new Vector3(0.2f, 2.15f, 0.1f);
            ik.Hold(Limb.RightHand, new LimbTarget(place));
            Frames(0.3f);
            Assert.Greater(ik.HipShift.y, 0.05f);
            Near(place, Palm, 2e-3f);
        }

        [Test] public void Beyond_that_the_arm_stretches_towards_it()
        {
            ik.Hold(Limb.RightHand, new LimbTarget(new Vector3(0.18f, 1.4f, 9f)));
            Frames(0.3f);
            Assert.AreEqual(0.35f, ik.HipShift.magnitude, 1e-3f);
            Assert.Less(Vector3.Angle(Vector3.forward, Hand.position - Bone(HumanBodyBones.RightUpperArm).position), 2f);
        }

        [Test] public void Comes_and_goes_without_a_jump()
        {
            Frame();
            Vector3 start = Hand.position, last = start;
            float most = 0f;
            void Watch(float seconds) { for (float t = 0f; t < seconds; t += Dt) { Frame(); most = Mathf.Max(most, (Hand.position - last).magnitude); last = Hand.position; } }
            var first = ik.Hold(Limb.RightHand, new LimbTarget(new Vector3(0.2f, 1.6f, 0.3f)), 0.3f);
            Watch(0.4f);
            // The next one takes over; the end of the first one, which comes later, means nothing.
            var second = ik.Hold(Limb.RightHand, new LimbTarget(new Vector3(0.3f, 1.2f, 0.3f)), 0.3f);
            Watch(0.1f);
            first.Release(0f);
            Assert.IsTrue(second.IsActive && !first.IsActive);
            Watch(0.3f);
            Near(new Vector3(0.3f, 1.2f, 0.3f), Palm);
            second.Release(0.3f);
            Watch(0.4f);
            Near(start, Hand.position, 1e-5f);
            Assert.Less(most, 0.14f);
        }

        [Test] public void From_hold_to_hold_it_does_not_go_by_way_of_the_clip()
        {
            ik.Hold(Limb.RightHand, new LimbTarget(new Vector3(0.2f, 1.7f, 0.2f)), 0f).Release(0.2f);
            ik.Hold(Limb.RightHand, new LimbTarget(new Vector3(0.2f, 1.7f, 0.2f)), 0f);
            Frame();
            ik.Hold(Limb.RightHand, new LimbTarget(new Vector3(-0.1f, 1.7f, 0.2f)), 0.3f);
            for (int i = 0; i < 20; i++) { Frame(); Assert.AreEqual(1.7f, Palm.y, 0.01f); }
        }

        [Test] public void Follows_a_named_target_on_an_object_that_moves()
        {
            var ledge = new GameObject("Ledge").transform;
            made.Add(ledge.gameObject);
            var hold = ik.Hold(Limb.RightHand, "Ledge", 0.1f);
            Frames(0.2f);
            Assert.AreEqual(0f, ik.ShareOf(Limb.RightHand));   // nobody named it yet
            ledge.position = new Vector3(0.2f, 1.5f, 0.3f);
            ik.SetTarget("Ledge", new LimbTarget(ledge, Vector3.zero, Quaternion.identity));
            Frames(0.2f);
            ledge.SetPositionAndRotation(new Vector3(0.25f, 1.45f, 0.25f), Quaternion.Euler(0f, 20f, 0f));
            Frame();
            Near(ledge.position, Palm);
            Near(ledge.forward, Hand.right);
            ik.RemoveTarget("Ledge");
            Frames(0.3f);
            Assert.AreEqual(0f, ik.ShareOf(Limb.RightHand));
            Assert.IsTrue(hold.IsActive);
            Assert.Throws<System.InvalidOperationException>(() => hold.Target = default);
        }

        #region The second hand on what the first one holds
        Transform stick;

        // The clip has the right hand there with a stick along its thumb, and the left palm beside the stick.
        void Grip(float beside, float below = 0.15f, float reach = 0.22f)
        {
            Vector3 right = Bone(HumanBodyBones.Chest).position + new Vector3(0.05f, -0.1f, reach);
            ik.Hold(Limb.RightHand, new LimbTarget(right, Quaternion.LookRotation(Vector3.left, Vector3.forward)), 0f);
            ik.Hold(Limb.LeftHand, new LimbTarget(right + new Vector3(-beside, -below, 0.02f), Quaternion.LookRotation(new Vector3(1f, 0f, 0.4f), Vector3.forward)), 0f);
            Frame();
            foreach (var bone in clip.Keys.ToList()) clip[bone] = (bone.localPosition, bone.localRotation);
            Clean(Limb.RightHand);
            Clean(Limb.LeftHand);
            if (!stick) stick = new GameObject("Stick").transform;
            made.Add(stick.gameObject);
            stick.SetPositionAndRotation(right + Vector3.back * 0.03f, Quaternion.identity);
            stick.SetParent(Hand, true);
            Frame();
            Aim();
            void Clean(Limb limb) { ik.Hold(limb, "nothing", 0f).Release(0f); Frame(); }
        }

        void Aim() => ik.SetTarget("Grip", ik.SecondHand(Limb.RightHand, stick, Vector3.down * 0.1f, Vector3.down * 0.2f, 0.25f));

        Vector3 LeftPalm => Bone(HumanBodyBones.LeftHand).position + Bone(HumanBodyBones.LeftHand).rotation * new Vector3(-0.08f, -0.03f, 0f);
        // Beside the axis of the stick, and below its middle.
        (float beside, float below) OnStick(Vector3 palm) { var at = stick.InverseTransformPoint(palm); return (new Vector2(at.x, at.z).magnitude, -at.y); }

        [Test] public void The_second_hand_lies_on_the_grip_as_the_first_one([Values(0f, 130f)] float turned)
        {
            human.transform.SetPositionAndRotation(new Vector3(3f, 1f, -2f), Quaternion.Euler(0f, turned, 0f));
            Grip(0.12f);
            Vector3 hips = Hips.position, right = Hand.position;
            var before = OnStick(LeftPalm);
            Assert.AreEqual(0.12f, before.beside, 0.02f);
            ik.Keep(Limb.LeftHand, "Grip");
            Frames(0.2f);
            var after = OnStick(LeftPalm);
            Assert.AreEqual(OnStick(Palm).beside, after.beside, 1e-3f, "as deep in the hand as in the other one");
            Assert.AreEqual(before.below, after.below, 1e-3f, "at the height at which the clip has it");
            Near(hips, Hips.position, 1e-5f);
            Near(right, Hand.position, 1e-5f);
            Assert.AreEqual(1f, ik.ShareOf(Limb.LeftHand));
        }

        [Test] public void On_the_stretch_that_may_be_held([Values(0.02f, 0.3f)] float below)
        {
            Grip(0.05f, below);
            ik.Keep(Limb.LeftHand, "Grip");
            Frames(0.2f);
            Assert.AreEqual(1f, ik.ShareOf(Limb.LeftHand));
            Assert.AreEqual(Mathf.Clamp(below, 0.1f, 0.2f), OnStick(LeftPalm).below, 2e-3f);
        }

        [Test] public void Where_the_clip_has_the_hand_elsewhere_it_stays()
        {
            Grip(0.45f);
            Vector3 was = LeftPalm;
            ik.Keep(Limb.LeftHand, "Grip");
            Frames(0.3f);
            Near(was, LeftPalm, 1e-5f);
            Assert.AreEqual(0f, ik.ShareOf(Limb.LeftHand));
        }

        [Test] public void The_hand_lets_go_of_what_the_arm_does_not_reach()
        {
            Grip(0.05f);
            ik.Keep(Limb.LeftHand, "Grip");
            Frames(0.2f);
            // The clip turns the right arm away, and the left one follows only so far.
            var arm = Bone(HumanBodyBones.RightUpperArm);
            var (place, turn) = clip[arm];
            Vector3 last = LeftPalm, hips = Hips.position;
            float most = 0f;
            bool left = false;
            for (float angle = 0f; angle < 90f; angle += 1f)
            {
                clip[arm] = (place, Quaternion.AngleAxis(-angle, Vector3.forward) * turn);
                Frame();
                most = Mathf.Max(most, (LeftPalm - last).magnitude);
                last = LeftPalm;
                left |= ik.ShareOf(Limb.LeftHand) <= 0f;
            }
            Assert.IsTrue(left);
            Assert.Less(most, 0.05f, "without a jump");
            Near(hips, Hips.position, 1e-5f);
        }

        [Test] public void The_hand_does_not_follow_what_falls_or_is_gone([Values] bool destroyed)
        {
            Grip(0.15f);
            ik.Keep(Limb.LeftHand, "Grip");
            Frames(0.2f);
            Vector3 held = LeftPalm, hips = Hips.position;
            if (destroyed) Object.DestroyImmediate(stick.gameObject);
            else
            {
                stick.SetParent(null, true);
                stick.position += Vector3.down * 5f;
                ik.RemoveTarget("Grip");
            }
            Vector3 last = held;
            for (int i = 0; i < 10; i++)
            {
                Frame();
                Assert.Less((LeftPalm - last).magnitude, 0.06f);
                last = LeftPalm;
                Near(hips, Hips.position, 1e-5f);
            }
            Assert.AreEqual(0f, ik.ShareOf(Limb.LeftHand));
        }

        [Test] public void The_wrist_is_not_turned_too_far()
        {
            Grip(0.05f);
            var hand = Bone(HumanBodyBones.LeftHand);
            var (place, turn) = clip[hand];
            clip[hand] = (place, turn * Quaternion.Euler(0f, 100f, 0f));
            Frame();
            Quaternion was = hand.rotation;
            float beside = OnStick(Palm).beside;
            ik.Keep(Limb.LeftHand, "Grip");
            Frames(0.2f);
            Assert.LessOrEqual(Quaternion.Angle(was, hand.rotation), 60.1f);
            Assert.AreEqual(beside, OnStick(LeftPalm).beside, 2e-3f, "the palm is on the grip all the same");
        }

        [Test] public void The_hand_slides_along_the_grip_without_a_jump()
        {
            Grip(0.05f, 0.1f);
            var arm = Bone(HumanBodyBones.LeftUpperArm);
            var there = clip[arm];
            Grip(0.05f, 0.2f);
            var here = clip[arm];
            ik.Keep(Limb.LeftHand, "Grip");
            Frames(0.2f);
            float was = OnStick(LeftPalm).below;
            clip[arm] = there;
            for (int i = 0; i < 15; i++)
            {
                Frame();
                float now = OnStick(LeftPalm).below;
                Assert.LessOrEqual(Mathf.Abs(now - was), 0.6f * Dt + 1e-3f);
                was = now;
            }
            Assert.AreNotEqual(here, there);
        }

        [Test] public void Another_hold_goes_first_and_then_the_hand_comes_back()
        {
            Grip(0.05f);
            var kept = ik.Keep(Limb.LeftHand, "Grip");
            Frames(0.2f);
            Vector3 grip = LeftPalm, place = grip + new Vector3(-0.1f, 0.1f, 0f);
            var other = ik.Hold(Limb.LeftHand, new LimbTarget(place));
            Frames(0.2f);
            Near(place, LeftPalm);
            Assert.IsFalse(kept.IsActive);
            other.Release();
            Assert.IsTrue(kept.IsActive);
            Frames(0.3f);
            Near(grip, LeftPalm);
            kept.Release();
            Frames(0.3f);
            Assert.AreEqual(0f, ik.ShareOf(Limb.LeftHand));
            Assert.AreEqual(0.05f, OnStick(LeftPalm).beside, 0.03f);
        }
        #endregion

        [Test] public void Without_weight_the_clip_stays()
        {
            Vector3 hand = Hand.position;
            ik.Weight = 0f;
            ik.Hold(Limb.RightHand, new LimbTarget(new Vector3(0.2f, 1.7f, 0.2f)), 0f);
            Frames(0.2f);
            Near(hand, Hand.position, 1e-5f);
        }

        [Test] public void A_window_needs_a_target()
        {
            Assert.IsNotNull(new LimbIKWindow().Problem);
            Assert.IsNull(new LimbIKWindow { target = "Ledge" }.Problem);
        }

        [Test] public void Windows_of_a_montage_hold_and_let_go()
        {
            T Keep<T>(T item) where T : Object { made.Add(item); return item; }
            var controller = Keep(new UnityEditor.Animations.AnimatorController());
            controller.AddLayer("Base");
            controller.layers[0].stateMachine.AddState("Idle").motion = Keep(new AnimationClip());
            human.runtimeAnimatorController = controller;
            var graph = human.gameObject.AddComponent<AnimatorGraph>();
            var player = Keep(new GameObject("Character")).AddComponent<MontagePlayer>();   // the model is a child of it
            human.transform.SetParent(player.transform);
            var serialized = new UnityEditor.SerializedObject(player);
            serialized.FindProperty("graph").objectReferenceValue = graph;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            MontageSection Section(string name, string next, params AnimNotify[] notifies) => new MontageSection { name = name, next = next, clip = Keep(new AnimationClip()), end = 0.4f, notifies = notifies };
            var montage = Keep(ScriptableObject.CreateInstance<MontageAsset>());
            montage.sections = new[]
            {
                Section("Reach", "Pull", new LimbIKWindow { limb = Limb.RightHand, target = "Ledge", time = 0.1f, duration = 0.3f }),
                Section("Pull", "", new LimbIKWindow { limb = Limb.RightHand, target = "Ledge", time = 0f, duration = 0.2f, blendOut = 0.1f }),
            };
            ik.SetTarget("Ledge", new LimbTarget(new Vector3(0.2f, 1.6f, 0.3f)));
            var share = new List<float>();
            player.Play(montage);
            for (int i = 0; i < 38; i++) { player.Tick(Dt); Frame(); share.Add(ik.ShareOf(Limb.RightHand)); }
            graph.Graph.Destroy();
            Assert.AreEqual(0f, share[3], "before the window");
            for (int i = 11; i < 29; i++) Assert.AreEqual(1f, share[i], 1e-3f, $"frame {i}: held, also from section to section");
            Assert.AreEqual(0f, share[37], "after it");
        }

        #region Climbing
        const float Spacing = 0.3f, Swing = 0.4f;

        static float Hold(float height, float phase, out float way, int rungs = 100) => LimbStepper.Height(1.5f, phase, Swing, Spacing, rungs, height, out way);

        [Test] public void Holds_rungs_and_stays_in_reach([Values(0f, 0.5f)] float phase)
        {
            int held = 0;
            for (float h = 3f; h < 6f; h += 0.01f)
            {
                float at = Hold(h, phase, out float way);
                Assert.AreEqual(h + 1.5f, at, 0.5f);
                if (way < 1f) continue;
                held++;
                Assert.AreEqual(0f, Mathf.Abs(Mathf.DeltaAngle(at / Spacing * 360f, 0f)), 0.5f, "between two rungs");
            }
            Assert.AreEqual(300f * (1f - Swing), held, 10f);
        }

        [Test] public void One_hand_always_holds_and_they_take_turns()
        {
            for (float h = 3f; h < 6f; h += 0.01f)
            {
                float left = Hold(h, 0f, out float l), right = Hold(h, 0.5f, out float r);
                Assert.IsTrue(l >= 1f || r >= 1f);
                if (l >= 1f && r >= 1f) Assert.AreEqual(Spacing, Mathf.Abs(left - right), 1e-3f);
            }
        }

        [Test] public void Steps_without_a_jump_and_only_on_rungs_that_exist()
        {
            float last = Hold(0f, 0f, out _, 8);
            for (float h = 0f; h < 4f; h += 0.005f)
            {
                float at = Hold(h, 0f, out _, 8);
                Assert.AreEqual(last, at, 0.05f);
                Assert.That(at, Is.InRange(0f, 7f * Spacing + 1e-3f));
                last = at;
            }
        }

        [Test] public void The_climber_holds_the_ladder_up_and_down()
        {
            var rail = new GameObject("Rail").transform;
            made.Add(rail.gameObject);
            rail.position = new Vector3(0f, 0.3f, 0.35f);
            var stepper = new LimbStepper(ik, new LimbGait());
            var landed = new List<Limb>();
            stepper.Landed += landed.Add;
            stepper.Begin(rail, Spacing, 20, 0f, 0f);
            var up = new List<Vector3>();
            void At(float h) { human.transform.position = Vector3.up * (0.3f + h); stepper.Climb(h); Frame(); }
            for (int i = 0; i <= 120; i++) { At(i * 0.01f); up.Add(Hand.position); }
            Assert.AreEqual(2, landed.Count(l => l == Limb.RightHand));   // a round is 0.6 m
            Assert.AreEqual(2, landed.Count(l => l == Limb.LeftHand));
            for (int i = 120; i >= 0; i--) { At(i * 0.01f); Near(up[i], Hand.position, 1e-3f); }
            stepper.End(0f);
            Frames(0.04f);
            Assert.IsFalse(stepper.IsActive);
            Assert.AreEqual(0f, ik.ShareOf(Limb.LeftFoot));
        }
        #endregion
    }
}

using System.Collections.Generic;
using LazyDude.Animation;
using LazyDude.Animation.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LazyDude.Tests
{
    /// <summary>Look at, hit reaction and ragdoll, on a Humanoid of bare bones.</summary>
    public class BodyTests
    {
        readonly List<Object> made = new List<Object>();
        Animator human;

        [SetUp] public void Make() => human = TestHuman.Make(made);

        [TearDown] public void Clean()
        {
            foreach (var item in made) if (item) Object.DestroyImmediate(item);
            made.Clear();
        }

        Transform Bone(HumanBodyBones bone) => human.GetBoneTransform(bone);
        Vector3 Eyes => Bone(HumanBodyBones.Head).forward;

        // The Animator writes the pose again in every frame.
        void Straighten() { foreach (var bone in human.GetComponentsInChildren<Transform>()) if (bone != human.transform) bone.localRotation = Quaternion.identity; }

        #region Look at
        LookAt Look(Vector3 at, float seconds = 2f, float dt = 0.02f, LookAt look = null)
        {
            if (!look) look = human.gameObject.AddComponent<LookAt>().Wake();
            look.Point = at;
            for (float t = 0f; t < seconds; t += dt) { Straighten(); look.Call("Turn", dt); }
            return look;
        }

        [Test] public void The_human_is_one() => Assert.IsTrue(human.isHuman && Bone(HumanBodyBones.Head));

        [Test] public void Looks_exactly_at_a_point([Values(0.01f, 0.05f)] float dt, [Values(0f, 130f)] float turned)
        {
            human.transform.rotation = Quaternion.Euler(0f, turned, 0f);
            Vector3 goal = Bone(HumanBodyBones.Head).position + human.transform.rotation * new Vector3(2f, 0.7f, 2f);
            Look(goal, 2f, dt);
            Assert.Less(Vector3.Angle(Eyes, goal - Bone(HumanBodyBones.Head).position), 3f);   // the spine moves the head a little
            Assert.Greater(Vector3.Angle(Bone(HumanBodyBones.Chest).forward, human.transform.forward), 3f);
        }

        [Test] public void Turns_no_farther_than_the_limit()
        {
            Look(human.transform.position + new Vector3(5f, 1.5f, -0.5f));   // 95 degrees to the right
            Assert.AreEqual(75f, LazyMath.Yaw(Eyes), 0.5f);
        }

        [Test] public void Gives_up_what_is_behind()
        {
            var look = Look(new Vector3(3f, 1.5f, 3f));
            Assert.IsTrue(look.IsLooking);
            Look(new Vector3(0.5f, 1.5f, -5f), look: look);
            Assert.IsFalse(look.IsLooking);
            Assert.AreEqual(0f, Vector3.Angle(Eyes, Vector3.forward), 0.1f);
        }

        [Test] public void Does_not_flicker_at_the_edge()
        {
            Vector3 At(float yaw) => human.transform.position + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 50f + Vector3.up * 1.55f;
            Assert.IsFalse(Look(At(105f)).IsLooking);
            var look = human.GetComponent<LookAt>();
            Assert.IsTrue(Look(At(95f), look: look).IsLooking);
            Assert.IsTrue(Look(At(105f), look: look).IsLooking);
            Assert.IsFalse(Look(At(115f), look: look).IsLooking);
        }

        [Test] public void Without_weight_the_clip_stays()
        {
            var look = human.gameObject.AddComponent<LookAt>().Wake();
            look.Weight = 0f;
            Look(new Vector3(3f, 1.5f, 3f), look: look);
            Assert.AreEqual(0f, Vector3.Angle(Eyes, Vector3.forward), 0.01f);
        }
        #endregion

        #region Hit reaction
        HitReaction Hit(Vector3 point, Vector3 impulse)
        {
            var hit = human.gameObject.AddComponent<HitReaction>().Wake();
            hit.AddHit(point, impulse);
            return hit;
        }

        void Swing(HitReaction hit, float seconds, float dt) { for (int i = 0, n = Mathf.RoundToInt(seconds / dt); i < n; i++) { Straighten(); hit.Call("Swing", dt); } }

        [Test] public void The_hit_part_gives_way_in_the_direction_of_the_blow()
        {
            var hit = Hit(new Vector3(0f, 1.6f, 0.1f), Vector3.back * 25f);
            Swing(hit, 0.08f, 0.01f);
            Assert.Less(Bone(HumanBodyBones.Head).position.z, -0.01f);
            Assert.Less(Vector3.Dot(Bone(HumanBodyBones.Head).up, Vector3.forward), -0.05f);
            Assert.AreEqual(0f, Bone(HumanBodyBones.LeftFoot).position.z, 1e-4f);
        }

        [Test] public void A_blow_on_the_side_turns_the_body()
        {
            Swing(Hit(new Vector3(0.18f, 1.35f, 0.1f), Vector3.back * 25f), 0.08f, 0.01f);
            Assert.Greater(LazyMath.Yaw(Bone(HumanBodyBones.Chest).forward), 1f);
        }

        [Test] public void The_trunk_leans_the_same_wherever_it_is_hit()
        {
            float usual = 0f;
            foreach (var push in new[] { Vector3.back, Vector3.right, new Vector3(-1f, 0f, 1f).normalized })
                foreach (var point in new[] { new Vector3(0f, 1.3f, 0.1f), new Vector3(0f, 0.7f, 0.1f), new Vector3(0.1f, 1.2f, -0.1f), new Vector3(-0.6f, 1.4f, 0.3f), new Vector3(0f, 1.7f, 0f) })
                {
                    var hit = human.GetComponent<HitReaction>();
                    if (!hit) hit = human.gameObject.AddComponent<HitReaction>().Wake();
                    hit.AddHit(point, push * 25f);
                    Swing(hit, 0.07f, 0.01f);
                    Vector3 up = Bone(HumanBodyBones.Chest).up;
                    float angle = Vector3.Angle(up, Vector3.up);
                    if (usual == 0f) usual = angle;
                    Assert.Greater(angle, 3f);
                    Assert.AreEqual(usual, angle, usual * 0.05f, $"hit at {point}, pushed to {push}");
                    Assert.Less(Vector3.Angle(LazyMath.Flat(up), push), 10f, $"hit at {point}, pushed to {push}");
                    hit.Call("OnDisable");
                    Straighten();
                }
        }

        [Test] public void A_blow_shakes_the_body_before_the_hands_take_hold()
        {
            static int Order<T>() => ((DefaultExecutionOrder)System.Attribute.GetCustomAttribute(typeof(T), typeof(DefaultExecutionOrder))).order;
            Assert.That(Order<HitReaction>(), Is.GreaterThan(Order<PoseInertializer>()).And.LessThan(Order<LimbIK>()));
        }

        [Test] public void Swings_the_same_at_any_frame_rate()
        {
            var hit = Hit(new Vector3(0f, 1.3f, 0.1f), Vector3.back * 20f);
            Swing(hit, 0.2f, 0.2f);
            var once = Bone(HumanBodyBones.Chest).rotation;
            hit.Call("OnDisable");
            hit.AddHit(new Vector3(0f, 1.3f, 0.1f), Vector3.back * 20f);
            Swing(hit, 0.2f, 0.01f);
            Assert.Less(Quaternion.Angle(once, Bone(HumanBodyBones.Chest).rotation), 0.2f);
        }

        [Test] public void A_stiffer_body_gives_way_less_and_sooner()
        {
            (float most, float when) Peak(float frequency)
            {
                var hit = human.GetComponent<HitReaction>();
                if (!hit) hit = human.gameObject.AddComponent<HitReaction>().Wake();
                hit.Frequency = frequency;
                hit.AddHit(new Vector3(0f, 1.3f, 0.1f), Vector3.back * 25f);
                float most = 0f, when = 0f;
                for (int i = 1; i <= 100; i++)
                {
                    Swing(hit, 0.005f, 0.005f);
                    float angle = Quaternion.Angle(Bone(HumanBodyBones.Chest).rotation, human.transform.rotation);
                    if (angle > most) (most, when) = (angle, i * 0.005f);
                }
                hit.Call("OnDisable");
                return (most, when);
            }
            var (soft, stiff) = (Peak(2.5f), Peak(5f));
            Assert.AreEqual(0.074f, soft.when, 0.006f);
            Assert.AreEqual(0.037f, stiff.when, 0.006f);
            Assert.AreEqual(soft.most / 2f, stiff.most, soft.most * 0.03f);
        }

        [Test] public void Comes_to_rest_and_never_breaks_the_neck()
        {
            var hit = Hit(new Vector3(0f, 1.6f, 0.1f), Vector3.back * 100000f);
            float most = 0f;
            for (int i = 0; i < 300; i++)
            {
                Swing(hit, 0.02f, 0.02f);
                most = Mathf.Max(most, Quaternion.Angle(Bone(HumanBodyBones.Head).localRotation, Quaternion.identity));
            }
            Assert.LessOrEqual(most, 30.1f);
            Assert.IsFalse(hit.IsActive);
        }
        #endregion

        #region Pose inertializer
        [Test] public void A_pose_change_waits_while_time_stands_still()
        {
            var smoother = human.gameObject.AddComponent<PoseInertializer>().Wake();
            var head = Bone(HumanBodyBones.Head);
            float Angle(float clip, float dt) { head.localRotation = Quaternion.Euler(0f, clip, 0f); smoother.Call("Smooth", dt); return Mathf.DeltaAngle(0f, head.localEulerAngles.y); }
            for (int i = 0; i < 3; i++) Angle(0f, 0.02f);

            smoother.Request(0.2f);
            for (int i = 0; i < 4; i++) Assert.AreEqual(0f, Angle(40f, 0f), 0.01f, "still the pose from before the change");
            Assert.AreEqual(0f, Angle(40f, 0.02f), 0.01f, "the change starts now");
            float half = 0f;
            for (int i = 0; i < 3; i++) half = Angle(40f, 0.02f);
            Assert.That(half, Is.InRange(5f, 35f));

            for (int i = 0; i < 4; i++) Assert.AreEqual(half, Angle(40f, 0f), 0.01f, "stands in the middle of the change");
            Assert.Greater(Angle(40f, 0.02f), half);
        }

        [Test] public void A_slow_bone_follows_its_clip_and_stands_exactly()
        {
            var smoother = human.gameObject.AddComponent<PoseInertializer>().Wake();
            Transform head = Bone(HumanBodyBones.Head), finger = Bone(HumanBodyBones.LeftHand);
            Quaternion Pose(float clip, float dt) { head.localRotation = Quaternion.Euler(0f, clip, 0f); smoother.Call("Smooth", dt); return head.localRotation; }
            float clip = 0f;
            for (int i = 0; i < 5; i++) Pose(clip += 0.05f, 0.02f);
            var drawn = Pose(clip += 0.05f, 0.02f);
            Assert.IsTrue(drawn.Equals(Pose(clip + 0.05f, 0f)), "nothing may move, not by a tenth of a degree");

            smoother.Request(0.1f);
            var still = finger.localRotation;
            for (int i = 0; i < 60; i++) Pose(clip += 0.05f, 0.02f);
            Assert.AreEqual(clip, head.localEulerAngles.y, 0.005f, "no steps on the way");
            Assert.Greater(Quaternion.Dot(still, finger.localRotation), 0.999999f, "a bone without a curve stays where it is");
        }

        [Test] public void A_stretched_leg_waits_too_and_changes_without_a_jump()
        {
            var smoother = human.gameObject.AddComponent<PoseInertializer>().Wake();
            Transform calf = Bone(HumanBodyBones.RightLowerLeg), foot = Bone(HumanBodyBones.RightFoot);
            Vector3 knee = calf.localPosition, ankle = foot.localPosition;
            // What a clip with Foot IK does: it writes the places of knee and ankle anew in every frame, a little farther apart.
            float Length(float stretch, float dt)
            {
                (calf.localPosition, foot.localPosition) = (knee * stretch, ankle * stretch);
                smoother.Call("Smooth", dt);
                return (calf.localPosition.magnitude + foot.localPosition.magnitude) / (knee.magnitude + ankle.magnitude);
            }
            for (int i = 0; i < 3; i++) Assert.AreEqual(1.04f, Length(1.04f, 0.02f), 1e-5f, "without a change it is the clip");

            Vector3 stood = foot.position;
            for (int i = 0; i < 3; i++) Length(1f, 0f);
            Assert.Less((foot.position - stood).magnitude, 1e-5f, "nothing may move while time stands still");
            smoother.Request(0.2f);
            Assert.AreEqual(1.04f, Length(1f, 0f), 1e-5f, "and the change waits");

            float last = 1.04f, largest = 0f;
            for (int i = 0; i < 40; i++)
            {
                float now = Length(1f, 0.02f);
                largest = Mathf.Max(largest, Mathf.Abs(now - last));
                last = now;
            }
            Assert.Less(largest, 0.012f, "no jump: of 4 % at most a third in one frame");
            Assert.AreEqual(1f, last, 1e-4f, "in the end it is the new pose");
        }

        [Test] public void Between_two_steps_a_foot_does_not_go_through_the_ground([Values(30f, 60f, 144f)] float fps, [Values(0f, 300f)] float speed)
        {
            var smoother = human.gameObject.AddComponent<PoseInertializer>().Wake();
            Transform thigh = Bone(HumanBodyBones.LeftUpperLeg), calf = Bone(HumanBodyBones.LeftLowerLeg), foot = Bone(HumanBodyBones.LeftFoot);
            // Halfway between a step to the front and one to the back the same leg is too long. At first it stands, or it swings up.
            void Pose(float angle) { Straighten(); thigh.localRotation = Quaternion.Euler(angle - 12f, 0f, 0f); calf.localRotation = Quaternion.Euler(24f, 0f, 0f); smoother.Call("Smooth", 1f / fps); }
            float Knee() => Vector3.Angle(calf.position - thigh.position, foot.position - calf.position);
            for (int i = 5; i >= 0; i--) Pose(-30f + speed * i / fps);
            float ground = foot.position.y, lowest = 0f, knee = Knee(), bend = 0f, push = 0f, most = 0f, forward = 1f;
            smoother.Request(0.3f);
            for (int i = 0; i < fps; i++)
            {
                Pose(30f);
                float now = Knee();
                lowest = Mathf.Min(lowest, foot.position.y - ground);
                forward = Mathf.Min(forward, Vector3.Dot(calf.position - Vector3.Lerp(thigh.position, foot.position, 0.5f), thigh.forward));
                push = Mathf.Max(push, Mathf.Abs(now - knee - bend) * fps);
                (bend, knee, most) = (now - knee, now, Mathf.Max(most, now));
            }
            Debug.Log($"{fps} fps, {speed} deg/s: lowest {lowest * 100f:0.0} cm, knee {most:0} deg, at most {push:0} deg/s from one frame to the next");
            Assert.Greater(lowest, -0.005f);
            Assert.Greater(most, 45f, "the knee makes room");
            Assert.Greater(forward, 0f, "and never bends to the back");
            Assert.AreEqual(0f, Quaternion.Angle(thigh.localRotation, Quaternion.Euler(18f, 0f, 0f)), 0.1f, "in the end it is the new pose");
        }
        #endregion

        #region Ragdoll
        [Test] public void Builds_a_body_with_the_right_weight()
        {
            var ragdoll = human.gameObject.AddComponent<Ragdoll>();
            RagdollBuilder.Build(ragdoll, 80f);
            RagdollBuilder.Build(ragdoll, 80f);   // building again leaves nothing behind
            float weight = 0f;
            foreach (var body in human.GetComponentsInChildren<Rigidbody>()) weight += body.mass;
            Assert.AreEqual(11, human.GetComponentsInChildren<Rigidbody>().Length);
            Assert.AreEqual(10, human.GetComponentsInChildren<CharacterJoint>().Length);
            Assert.AreEqual(80f, weight, 0.1f);
            RagdollBuilder.Remove(ragdoll);
            Assert.AreEqual(0, human.GetComponentsInChildren<Rigidbody>().Length + human.GetComponentsInChildren<Collider>().Length + human.GetComponentsInChildren<Joint>().Length);
        }

        // A world of its own, so the open scene is not touched.
        Ragdoll InWorld(Scene world)
        {
            SceneManager.MoveGameObjectToScene(human.gameObject, world);
            var ground = new GameObject("Ground");
            SceneManager.MoveGameObjectToScene(ground, world);
            ground.AddComponent<BoxCollider>().size = new Vector3(40f, 1f, 40f);
            ground.transform.position = Vector3.down * 0.5f;
            human.gameObject.AddComponent<CharacterController>().center = Vector3.up;   // the capsule that it has while it stands
            var ragdoll = human.gameObject.AddComponent<Ragdoll>();
            RagdollBuilder.Build(ragdoll, 75f);
            return ragdoll.Wake();
        }

        static void Simulate(Scene world, Ragdoll ragdoll, float seconds)
        {
            for (float t = 0f; t < seconds; t += 0.02f) { world.GetPhysicsScene().Simulate(0.02f); ragdoll.Call("Follow", 0.02f); }
        }

        [Test] public void Falls_to_the_ground_in_one_piece_and_rests([Values(-60f, 60f)] float push)
        {
            var world = EditorSceneManager.NewPreviewScene();
            try
            {
                var ragdoll = InWorld(world);
                float arm = Vector3.Distance(Bone(HumanBodyBones.LeftUpperArm).position, Bone(HumanBodyBones.LeftLowerArm).position);
                ragdoll.Fall(Vector3.forward * push, new Vector3(0f, 1.3f, 0f));
                Assert.AreEqual(RagdollState.Falling, ragdoll.State);
                Assert.IsFalse(human.enabled);
                Simulate(world, ragdoll, 8f);
                Assert.Less(Bone(HumanBodyBones.Head).position.y, 0.4f);
                Assert.Less(LazyMath.Flat(Bone(HumanBodyBones.Hips).position).magnitude, 1.2f, "something threw it");
                Assert.Greater(Bone(HumanBodyBones.Hips).position.y, 0f);
                Assert.AreEqual(arm, Vector3.Distance(Bone(HumanBodyBones.LeftUpperArm).position, Bone(HumanBodyBones.LeftLowerArm).position), 0.02f);
                Assert.IsTrue(ragdoll.IsAtRest, "it is still moving");
                Assert.AreEqual(push > 0f, ragdoll.IsFaceDown);
            }
            finally { EditorSceneManager.ClosePreviewScene(world); }
        }

        [Test] public void Goes_on_with_the_movement_it_had()
        {
            var world = EditorSceneManager.NewPreviewScene();
            try
            {
                var ragdoll = InWorld(world);
                for (int i = 0; i < 3; i++) { human.transform.position += Vector3.right * 0.1f; ragdoll.Call("Follow", 0.02f); }
                ragdoll.Fall();
                Assert.AreEqual(5f, ragdoll.Hips.linearVelocity.x, 0.01f);
            }
            finally { EditorSceneManager.ClosePreviewScene(world); }
        }

        [Test] public void Gets_up_where_it_lies_without_a_jump()
        {
            var world = EditorSceneManager.NewPreviewScene();
            try
            {
                var look = human.gameObject.AddComponent<LookAt>();
                var ragdoll = InWorld(world);
                ragdoll.Fall(Vector3.back * 60f, new Vector3(0f, 1.3f, 0f));
                Assert.IsFalse(look.enabled);
                Simulate(world, ragdoll, 6f);
                Vector3 head = Bone(HumanBodyBones.Head).position, hips = Bone(HumanBodyBones.Hips).position;
                ragdoll.GetUp(~0, pose => human.transform.SetPositionAndRotation(pose.position, pose.rotation));
                Assert.IsTrue(look.enabled && human.enabled);
                Assert.Less(LazyMath.Flat(human.transform.position - hips).magnitude, 0.01f);
                Assert.AreEqual(0f, human.transform.position.y, 0.01f);
                // On its back, it looks to its feet.
                Assert.Less(Vector3.Angle(human.transform.forward, LazyMath.Flat(hips - head)), 1f);
                Straighten();   // the Animator's pose
                ragdoll.Call("Follow", 0.001f);
                Assert.Less(Vector3.Distance(Bone(HumanBodyBones.Head).position, head), 0.02f);
                for (int i = 0; i < 40; i++) { Straighten(); ragdoll.Call("Follow", 0.02f); }
                Assert.AreEqual(RagdollState.Animated, ragdoll.State);
                Assert.Less(Vector3.Angle(Bone(HumanBodyBones.Head).up, Vector3.up), 1f);
            }
            finally { EditorSceneManager.ClosePreviewScene(world); }
        }
        #endregion
    }
}

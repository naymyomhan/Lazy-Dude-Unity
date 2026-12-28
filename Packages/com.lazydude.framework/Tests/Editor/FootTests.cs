using System.Collections.Generic;
using System.Linq;
using LazyDude.Animation;
using NUnit.Framework;
using UnityEngine;

namespace LazyDude.Tests
{
    /// <summary>Feet that a pose puts below the ground, on a Humanoid of bare bones.</summary>
    public class FootTests
    {
        const float Dt = 1f / 60f;

        // Far away from everything that the open scene may contain.
        static readonly Vector3 Origin = new Vector3(5000f, 0f, 5000f);
        readonly List<Object> made = new List<Object>();
        readonly Dictionary<Transform, (Vector3 place, Quaternion turn)> clip = new Dictionary<Transform, (Vector3, Quaternion)>();
        Animator human;
        FootClearance clearance;

        [SetUp] public void SetUp()
        {
            human = TestHuman.Make(made);
            human.transform.SetPositionAndRotation(Origin, Quaternion.Euler(0f, 130f, 0f));
            clearance = human.gameObject.AddComponent<FootClearance>().Wake();
            Pose();
        }

        [TearDown] public void TearDown()
        {
            foreach (var thing in made) if (thing) Object.DestroyImmediate(thing);
            made.Clear();
            clip.Clear();
        }

        Transform Bone(HumanBodyBones bone) => human.GetBoneTransform(bone);
        Transform Ankle => Bone(HumanBodyBones.LeftFoot);

        void Pose() { foreach (var bone in human.GetComponentsInChildren<Transform>()) if (bone != human.transform) clip[bone] = (bone.localPosition, bone.localRotation); }

        Transform Ground(float top = 0f, float ahead = 0f, float tilt = 0f)
        {
            var ground = new GameObject("ground").AddComponent<BoxCollider>();
            made.Add(ground.gameObject);
            ground.size = new Vector3(20f, 1f, 20f);
            ground.transform.rotation = Quaternion.AngleAxis(tilt, human.transform.right);
            ground.transform.position = Origin + Vector3.up * top + human.transform.forward * (ahead == 0f ? 0f : ahead + 10f) - ground.transform.up * 0.5f;
            Physics.SyncTransforms();
            return ground.transform;
        }

        // The Animator writes the pose again in every frame.
        void Frame(float dt = Dt)
        {
            foreach (var bone in clip) (bone.Key.localPosition, bone.Key.localRotation) = bone.Value;
            clearance.Call("Clear", dt);
        }

        // A shoe of 13 cm at the ball of the foot with edges that are round by 1.5 cm: balls that touch its sole from within.
        // The ankle of this model is 8 cm over its sole, and the ball of the foot 12 cm in front of it.
        const float Edge = 0.015f;
        IEnumerable<Vector3> Sole()
        {
            foreach (float side in new[] { -1f, 1f })
                foreach (var (half, ahead) in new[] { (0.03f, Edge - 0.055f), (0.065f, 0.12f), (0.042f, 0.19f - Edge) })
                    yield return Ankle.position + Ankle.rotation * new Vector3(side * (half - Edge), Edge - 0.08f, ahead);
        }

        float LowestOfSole() => Sole().Min(ball => ball.y) - Edge;

        [Test] public void On_or_above_the_ground_nothing_changes([Values(0f, -0.05f, -1f)] float ground)
        {
            Ground(ground);
            Vector3 foot = Ankle.position, knee = Bone(HumanBodyBones.LeftLowerLeg).position;
            Frame();
            Assert.That((Ankle.position - foot).magnitude, Is.LessThan(1e-4f));
            Assert.That((Bone(HumanBodyBones.LeftLowerLeg).position - knee).magnitude, Is.LessThan(1e-4f));
            Assert.That(clearance.LiftOf(Limb.LeftFoot), Is.LessThan(1e-3f));
        }

        [Test] public void A_foot_in_the_ground_is_put_on_it([Values(0f, 40f, -30f)] float pitch, [Values(0f, 35f, -60f)] float roll, [Values(0.02f, 0.12f)] float below)
        {
            Ground();
            Ankle.Rotate(new Vector3(pitch, 0f, roll));
            Bone(HumanBodyBones.Hips).position += Vector3.down * below;
            Pose();
            Assert.That(LowestOfSole(), Is.LessThan(-0.01f));
            Quaternion turn = Ankle.rotation;
            Vector3 hip = Bone(HumanBodyBones.LeftUpperLeg).position, place = Ankle.position;
            Frame();
            Assert.That(LowestOfSole(), Is.EqualTo(0f).Within(2e-3f));
            Assert.That(Quaternion.Angle(turn, Ankle.rotation), Is.LessThan(0.1f), "the foot keeps its angle");
            Assert.That(LazyMath.Flat(Ankle.position - place).magnitude, Is.LessThan(2e-3f), "straight up");
            Assert.That((Bone(HumanBodyBones.LeftUpperLeg).position - hip).magnitude, Is.LessThan(1e-4f), "the body stays where it is");
            Vector3 knee = Bone(HumanBodyBones.LeftLowerLeg).position - (hip + Ankle.position) * 0.5f;
            Assert.That(Vector3.Dot(knee, human.transform.forward), Is.GreaterThan(0.02f), "a knee bends forward");
        }

        [Test] public void A_knee_that_is_stretched_too_far_bends_to_the_front([Values(0f, -4f, -15f)] float knee, [Values(0f, 40f)] float turnedOut)
        {
            Ground();
            Transform thigh = Bone(HumanBodyBones.LeftUpperLeg), calf = Bone(HumanBodyBones.LeftLowerLeg);
            thigh.Rotate(new Vector3(0f, turnedOut, 0f));
            calf.Rotate(new Vector3(knee, 0f, 0f));
            Bone(HumanBodyBones.Hips).position += Vector3.down * 0.05f;
            Pose();
            Vector3 front = thigh.forward;
            Frame();
            Vector3 off = calf.position - (thigh.position + Ankle.position) * 0.5f;
            Assert.That(Vector3.Dot(off, human.transform.rotation * Quaternion.Euler(0f, turnedOut, 0f) * Vector3.forward), Is.GreaterThan(0.05f));
            Assert.That(Vector3.Angle(LazyMath.Flat(front), LazyMath.Flat(thigh.forward)), Is.LessThan(3f), "the thigh does not turn around itself");
        }

        [Test] public void Follows_a_slope([Values(-20f, 20f)] float tilt)
        {
            Ground(0f, 0f, tilt);
            Bone(HumanBodyBones.LeftUpperLeg).Rotate(new Vector3(-tilt * 2f, 0f, 0f));   // one leg up the slope
            Pose();
            Frame();
            foreach (var ball in Sole())
            {
                Physics.Raycast(ball + Vector3.up, Vector3.down, out var hit, 3f);
                Assert.That(new Plane(hit.normal, hit.point).GetDistanceToPoint(ball), Is.GreaterThan(Edge - 5e-3f));
            }
        }

        [Test] public void The_edge_of_a_step_does_not_throw_the_foot_up()
        {
            Ground();
            var step = Ground(0.2f, 0.05f);
            step.gameObject.SetActive(false);
            Physics.SyncTransforms();
            Bone(HumanBodyBones.LeftUpperLeg).Rotate(new Vector3(-15f, 0f, 0f));
            Pose();
            Frame();
            float before = Ankle.position.y, most = 0f;
            step.gameObject.SetActive(true);
            Physics.SyncTransforms();
            for (int i = 0; i < 20; i++) { Frame(); most = Mathf.Max(most, Ankle.position.y - before); before = Ankle.position.y; }
            Assert.That(most, Is.LessThan(0.08f), "in one frame");
            Assert.That(LowestOfSole(), Is.EqualTo(0.2f).Within(5e-3f), "but it gets there");
        }

        [Test] public void A_wall_is_no_ground()
        {
            Ground();
            Ground(1.5f, 0.05f);
            Bone(HumanBodyBones.LeftUpperLeg).Rotate(new Vector3(-25f, 0f, 0f));
            Pose();
            Frame();
            Assert.That(clearance.LiftOf(Limb.LeftFoot), Is.LessThan(1e-3f));
        }

        [Test] public void Doing_it_twice_changes_nothing_more()   // a body that lies still is not animated any more
        {
            Ground();
            Bone(HumanBodyBones.Hips).position += Vector3.down * 0.1f;
            Pose();
            Frame();
            Vector3 place = Ankle.position;
            clearance.Call("Clear", Dt);
            Assert.That((Ankle.position - place).magnitude, Is.LessThan(1e-3f));
        }
    }
}

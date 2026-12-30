using System.Collections.Generic;
using System.Linq;
using LazyDude.Animation;
using LazyDude.Animation.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LazyDude.Tests
{
    /// <summary>A hand that brings what it holds to the body of somebody else.</summary>
    public class ContactTests
    {
        const float Dt = 0.02f;

        class Blade : MonoBehaviour, IHeldLine
        {
            public void GetLine(out Vector3 from, out Vector3 to) => (from, to) = (transform.position + transform.up * 0.1f, transform.position + transform.up);
        }

        readonly List<Object> made = new List<Object>();
        PairedAnimation scene;
        PairedContact contact;

        [SetUp] public void Make()
        {
            scene = ScriptableObject.CreateInstance<PairedAnimation>();
            made.Add(scene);
            // The attacker stands behind the middle and looks at the victim, who looks back.
            scene.roles[1].yaw = 180f;
            contact = new PairedContact { offset = new Vector3(0f, 0f, 0.1f), slack = 0f, fromHand = 0.15f };
            scene.contacts.Add(contact);
            Record(new Vector3(0.2f, 1f, 0.4f), new Vector3(0f, 1.1f, 0f), new Vector3(0f, 1f, 2f));
        }

        [TearDown] public void Clean()
        {
            foreach (var item in made) if (item) Object.DestroyImmediate(item);
            made.Clear();
        }

        HeldLine held;

        // The clips have the wrist and the bone there, and the line points that way.
        void Record(Vector3 wrist, Vector3 bone, Vector3 way)
        {
            contact.hands = Enumerable.Range(0, 3).Select(i => new Pose(wrist + Vector3.forward * (0.01f * i), Quaternion.identity)).ToArray();
            contact.bones = Enumerable.Range(0, 3).Select(i => new Pose(bone + Vector3.back * (0.01f * i), Quaternion.identity)).ToArray();
            held = new HeldLine { way = way.normalized };
        }

        float Missed(float size, out float shifted, out float turned, float ownSize = 1f)
        {
            float SizeOf(int role) => role == 1 ? size : ownSize;
            return contact.Missed(scene.PlaceIn(0, SizeOf, _ => held), ownSize, held, scene.PlaceIn(1, SizeOf, _ => held), size, out shifted, out turned);
        }

        [Test] public void Whoever_comes_stands_where_the_line_goes_through_the_place([Values(1f, 1.1f, 1.3f, 2f)] float size, [Values(1f, 0.8f)] float own)
        {
            Record(new Vector3(0.2f, 1f, 0.4f), new Vector3(0f, 1.1f, 0f), new Vector3(0f, 2f, 1f));   // steep: it can go through any height
            Assert.Less(Missed(size, out float shifted, out _, own), 1e-3f);
            if (size <= 1.3f) Assert.Less(shifted, 0.08f, "the place does most of it");
        }

        [Test] public void The_place_does_not_depend_on_the_numbers_of_the_role()
        {
            var place = scene.PlaceIn(0, _ => 1f, _ => held);
            scene.roles[0].position = new Vector3(3f, 0f, 2f);
            Assert.Less(Vector3.Distance(place.position, scene.PlaceIn(0, _ => 1f, _ => held).position), 1e-3f);
        }

        [Test] public void It_is_the_same_whoever_stays()
        {
            Vector3 Apart() => scene.PlaceIn(0, _ => 1.2f, _ => held).position - scene.PlaceIn(1, _ => 1.2f, _ => held).position;
            Vector3 before = Apart();
            scene.anchor = 0;
            Assert.Less(Vector3.Distance(before, Apart()), 1e-3f);
        }

        [Test] public void The_part_of_the_line_that_should_be_there_is_there()
        {
            Record(new Vector3(0.2f, 1.1f, 0.4f), new Vector3(0f, 1.1f, 0f), Vector3.forward);   // level: only this says how near
            Pose own = scene.PlaceIn(0, _ => 1f, _ => held), other = scene.roles[1].Place;
            contact.PlaceAt(1, other, 1f, out var point, out _);
            Assert.Less(Vector3.Distance(contact.LineAt(1, own, 1f, held).at + Vector3.forward * 0.15f, point), 0.01f);
        }

        [Test] public void Without_what_was_read_the_numbers_of_the_role_count()
        {
            contact.hands = new Pose[0];
            Assert.AreEqual(scene.roles[0].position, scene.PlaceIn(0, _ => 1f, _ => held).position);
        }

        [Test] public void The_hand_goes_square_to_the_line_and_only_as_far_as_it_may()
        {
            var line = new HeldLine { at = Vector3.up, way = Vector3.forward };
            line.Reach(new Vector3(0.1f, 1f, 0.7f), Vector3.zero, 0f, 0.15f, 25f, out var shift, out var turn);
            Assert.Less(Vector3.Distance(shift, new Vector3(0.1f, 0f, 0f)), 1e-4f, "how deep it goes is for the clip");
            Assert.AreEqual(Quaternion.identity, turn);
            line.Reach(new Vector3(0.25f, 1f, 0.7f), Vector3.zero, 0f, 0.15f, 25f, out shift, out turn);
            Assert.AreEqual(0.15f, shift.magnitude, 1e-4f);
            Assert.Less(new HeldLine { at = line.at + shift, way = turn * line.way }.Miss(new Vector3(0.25f, 1f, 0.7f), Vector3.zero, 0f).magnitude, 1e-3f, "the rest is turned");
            line.Reach(new Vector3(2f, 1f, 0.7f), Vector3.zero, 0f, 0.15f, 25f, out shift, out turn);
            Assert.AreEqual(0.15f, shift.magnitude, 1e-4f);
            Assert.LessOrEqual(Quaternion.Angle(Quaternion.identity, turn), 25.01f);
        }

        [Test] public void The_hand_does_not_come_into_the_body()
        {
            var line = new HeldLine { at = Vector3.up, way = Vector3.forward };
            line.Reach(new Vector3(0f, 1f, -0.05f), Vector3.zero, 0.1f, 0.5f, 25f, out var shift, out _);
            Assert.Less(Vector3.Distance(shift, new Vector3(0f, 0f, -0.15f)), 1e-4f, "it draws back until the blade is there");
            // A place that may slide does so first: here to where the line is.
            line = new HeldLine { at = Vector3.up, way = new Vector3(0f, -1f, 1f).normalized };
            Assert.Less(line.Miss(new Vector3(0f, 1f, 0.2f), Vector3.up * 0.3f, 0.1f).magnitude, 1e-4f);
            Assert.Greater(line.Miss(new Vector3(0f, 1f, 0.2f), Vector3.up * 0.1f, 0.1f).magnitude, 0.05f);
        }

        [Test] public void A_tall_victim_is_not_touched_with_the_hand([Values(1f, 1.3f)] float size)
        {
            // From the side and downwards into the neck, which is as high as the hand when the victim is big.
            Record(new Vector3(0.25f, 1.18f, 0.6f), new Vector3(0f, 0.95f, 0f), new Vector3(-0.76f, -0.61f, 0.2f));
            (contact.offset, contact.slack, contact.fromHand) = (Vector3.zero, 0.08f, 0.35f);
            Assert.Less(Missed(size, out _, out _), 1e-3f);
        }

        [Test] public void It_finds_how_long_a_thrust_stays()
        {
            // At rest, a thrust of 0.2 s, 0.6 s inside while it is slowly drawn along itself, and out and away to the side.
            var line = new HeldLine { at = Vector3.zero, way = Vector3.forward };
            Vector3 Hand(int i) => i < 10 ? new Vector3(0f, 1f, -1f) : i < 16 ? new Vector3(0f, 1f, -1f + (i - 9) * 0.12f)
                : i < 34 ? new Vector3(0f, 1f, -0.28f - (i - 16) * 0.015f) : new Vector3((i - 33) * 0.1f, 1f, -0.55f);
            var hands = Enumerable.Range(0, 45).Select(i => new Pose(Hand(i), Quaternion.identity)).ToArray();
            var bones = Enumerable.Repeat<Pose?>(new Pose(Vector3.up, Quaternion.identity), 45).ToArray();
            var (from, to) = ContactFinder.Held(line, hands, bones).First();
            Assert.That(from, Is.InRange(11, 17));
            Assert.That(to, Is.InRange(32, 34));
            // One that sweeps through and never rests is not offered.
            hands = Enumerable.Range(0, 45).Select(i => new Pose(new Vector3(-1f + i * 0.08f, 1f, -0.5f), Quaternion.Euler(0f, i * 5f, 0f))).ToArray();
            Assert.IsEmpty(ContactFinder.Held(line, hands, bones));
        }

        [Test] public void Who_keeps_back_reaches_out()
        {
            Record(new Vector3(0.2f, 1f, 0.4f), new Vector3(0f, 1.1f, 0f), new Vector3(0f, 2f, 1f));
            float Apart() => Vector3.Distance(scene.PlaceIn(0, _ => 1f, _ => held).position, scene.roles[1].position);
            float before = Apart();
            contact.keepBack = 0.08f;
            Assert.AreEqual(before + 0.08f, Apart(), 1e-3f);
            Assert.Less(Missed(1f, out float shifted, out _), 1e-3f);
            Assert.Greater(shifted, 0.05f);
        }

        [Test] public void The_place_slides_before_the_hand_moves()
        {
            var line = new HeldLine { at = Vector3.up, way = Vector3.forward };
            Assert.Less(line.Miss(new Vector3(0f, 1.08f, 0.5f), Vector3.up * 0.1f, 0f).magnitude, 1e-4f);
            Assert.AreEqual(0.05f, line.Miss(new Vector3(0f, 1.15f, 0.5f), Vector3.up * 0.1f, 0f).magnitude, 1e-4f);
        }

        [Test] public void The_blade_in_the_hand_goes_through_the_target([Values(0f, 130f)] float turned, [Values(1f, 1.3f)] float size, [Values] bool lying)
        {
            var human = TestHuman.Make(made, lying);
            human.transform.localScale = Vector3.one * size;
            human.transform.SetPositionAndRotation(new Vector3(3f, 1f, -2f), Quaternion.Euler(0f, turned, 0f));
            Transform hand = human.GetBoneTransform(HumanBodyBones.RightHand), upper = human.GetBoneTransform(HumanBodyBones.RightUpperArm), lower = human.GetBoneTransform(HumanBodyBones.RightLowerArm);
            var blade = new GameObject("Blade").AddComponent<Blade>();
            blade.transform.SetParent(hand, false);
            blade.transform.rotation = human.transform.rotation * Quaternion.Euler(70f, 10f, 0f);
            lower.Rotate(human.transform.up, -70f, Space.World);
            var clip = new[] { upper, lower, hand }.Select(b => (b, b.localRotation)).ToArray();
            var ik = human.gameObject.AddComponent<LimbIK>().Wake();
            var body = new GameObject("Body of the other").transform;
            made.Add(body.gameObject);
            Vector3 hips = human.GetBoneTransform(HumanBodyBones.Hips).position, own = blade.transform.position;
            body.position = own + blade.transform.up * 0.5f + human.transform.rotation * new Vector3(-0.05f, 0.08f, 0f);
            Vector3 aside = Vector3.ProjectOnPlane(body.position - own, blade.transform.up);
            ik.Hold(Limb.RightHand, new LimbTarget(body, Vector3.zero) { isLine = true, line = ik.LineIn(Limb.RightHand), maxShift = 0.15f, maxTurn = 25f }, 0.1f);
            Quaternion before = blade.transform.rotation;
            float last = aside.magnitude;
            for (int i = 0; i < 10; i++)
            {
                foreach (var (bone, rotation) in clip) bone.localRotation = rotation;
                ik.Call("Reach", Dt);
                float now = Vector3.ProjectOnPlane(body.position - blade.transform.position, blade.transform.up).magnitude;
                Assert.LessOrEqual(now, last + 1e-4f, "it comes nearer all the time");
                last = now;
            }
            Assert.Less(last, 2e-3f);
            Assert.Less(Quaternion.Angle(before, blade.transform.rotation), 0.2f, "moving was enough");
            Assert.AreEqual(0f, Vector3.Dot(blade.transform.position - own, blade.transform.up), 2e-3f, "it went neither in nor out");
            Assert.Less(Vector3.Distance(hips, human.GetBoneTransform(HumanBodyBones.Hips).position), 1e-4f, "the body stays");
        }

        [Test] public void Says_what_a_contact_lacks()
        {
            var montage = ScriptableObject.CreateInstance<MontageAsset>();
            made.Add(montage);
            montage.sections = new[] { new MontageSection { name = "A", end = 1f } };
            foreach (var role in scene.roles) role.montage = montage;
            string Problems() { var found = new List<string>(); scene.Validate(found); return string.Join(" ", found); }
            StringAssert.Contains("nothing says when it touches", Problems());
            montage.sections[0].notifies = new AnimNotify[] { new LimbIKWindow { limb = Limb.RightHand, target = contact.name, time = 0.2f, duration = 0.5f } };
            Assert.IsEmpty(Problems());
            contact.hands = new Pose[0];
            StringAssert.Contains("not read yet", Problems());
            contact.other = 0;
            StringAssert.Contains("two different roles", Problems());
        }
    }
}

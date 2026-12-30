using System.Collections.Generic;
using LazyDude.Animation;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace LazyDude.Tests
{
    public class PairedTests
    {
        class Mover : MonoBehaviour, IRootMotionReceiver
        {
            public void ApplyRootMotion(Vector3 worldDelta, float yawDelta, float dt, bool withHeight)
            {
                if (!withHeight) worldDelta.y = 0f;
                transform.SetPositionAndRotation(transform.position + worldDelta, Quaternion.Euler(0f, transform.eulerAngles.y + yawDelta, 0f));
            }
        }

        readonly List<Object> made = new List<Object>();
        PairedAnimation scene;
        MontagePlayer attacker, victim;
        AnimationDatabase database;

        T Keep<T>(T item) where T : Object { made.Add(item); return item; }

        AnimationClip Clip()
        {
            var clip = Keep(new AnimationClip());
            clip.SetCurve("", typeof(Transform), "localScale.x", AnimationCurve.Constant(0f, 1f, 1f));
            return clip;
        }

        // One second long; walks and turns evenly.
        MontageAsset Montage(Vector3 walk, float turn, bool hold = false)
        {
            var clip = Clip();
            ArrayUtility.Add(ref database.clips, new ClipInfo { clip = clip, length = 1f, rootSampleRate = 1f, rootPositions = new[] { Vector3.zero, walk }, rootYaw = new[] { 0f, turn } });
            var montage = Keep(ScriptableObject.CreateInstance<MontageAsset>());
            montage.blendOut = 0.1f;
            montage.holdAtEnd = hold;
            montage.sections = new[] { new MontageSection { name = "A", clip = clip, end = 1f } };
            return montage;
        }

        MontagePlayer Actor(Vector3 position, float yaw)
        {
            var controller = Keep(new AnimatorController());
            controller.AddLayer("Base");
            controller.layers[0].stateMachine.AddState("Idle").motion = Clip();
            var body = Keep(new GameObject("Actor"));
            body.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            body.AddComponent<BoxCollider>();
            body.AddComponent<Mover>();
            body.AddComponent<ActorClock>();
            body.AddComponent<Animator>().runtimeAnimatorController = controller;
            var graph = body.AddComponent<AnimatorGraph>();
            var player = body.AddComponent<MontagePlayer>();
            Set(player, "graph", graph);
            Set(player, "database", database);
            Set(body.AddComponent<MotionWarping>(), "montages", player);
            return player;
        }

        static void Set(Component component, string field, Object value)
        {
            var serialized = new SerializedObject(component);
            serialized.FindProperty(field).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        [SetUp] public void Make()
        {
            database = Keep(ScriptableObject.CreateInstance<AnimationDatabase>());
            scene = Keep(ScriptableObject.CreateInstance<PairedAnimation>());
            scene.roles[0].montage = Montage(new Vector3(0f, 0f, 0.5f), 0f);
            scene.roles[1].montage = Montage(new Vector3(0f, 0.4f, 1f), 90f);
            attacker = Actor(new Vector3(5.2f, 0f, 3.6f), 25f);
            victim = Actor(new Vector3(5f, 0f, 5f), 0f);
            attacker.GetComponent<MotionWarping>().Wake();
            victim.GetComponent<MotionWarping>().Wake();
        }

        [TearDown] public void Clean()
        {
            foreach (var player in new[] { attacker, victim }) if (player && player.GetComponent<AnimatorGraph>().Graph.IsValid()) player.GetComponent<AnimatorGraph>().Graph.Destroy();
            foreach (var item in made) if (item) Object.DestroyImmediate(item);
            made.Clear();
        }

        static void Frame(MontagePlayer player, float dt) { player.Tick(dt); player.GetComponent<MotionWarping>().Call("OnAnimatorMove"); }

        [Test] public void Starts_only_when_everybody_stands_right()
        {
            Assert.IsTrue(scene.CanPlay(attacker, victim));
            attacker.transform.rotation = Quaternion.Euler(0f, 70f, 0f);
            Assert.IsFalse(scene.CanPlay(attacker, victim));
            attacker.transform.SetPositionAndRotation(new Vector3(5f, 0f, 2f), Quaternion.identity);
            Assert.IsFalse(scene.CanPlay(attacker, victim));
            Assert.IsFalse(scene.CanPlay(attacker));
        }

        [Test] public void A_scene_that_stands_still_goes_on_from_the_same_place()
        {
            scene.Play(attacker, victim);
            void Both(float dt) { Frame(attacker, dt); Frame(victim, dt); }
            for (int i = 0; i < 5; i++) Both(0.1f);
            Vector3 a = attacker.transform.position, v = victim.transform.position;
            // The Animator still updates while nobody moves the montages on.
            for (int i = 0; i < 6; i++) foreach (var player in new[] { attacker, victim }) player.GetComponent<MotionWarping>().Call("OnAnimatorMove");
            Assert.Less(Vector3.Distance(a, attacker.transform.position), 1e-4f);
            Assert.Less(Vector3.Distance(v, victim.transform.position), 1e-4f);
            Both(0.1f);
            Assert.AreEqual(0.05f, Vector3.Distance(a, attacker.transform.position), 1e-3f, "one step of its clip");
            Assert.AreEqual(0.1f, Vector3.Distance(v, victim.transform.position), 1e-2f, "one step of its clip");
        }

        [Test] public void A_warp_tells_where_it_carries_the_body_and_when()
        {
            var warping = attacker.GetComponent<MotionWarping>();
            var montage = Montage(Vector3.forward, 0f);
            montage.sections[0].notifies = new AnimNotify[] { new MotionWarpWindow { target = "Up", time = 0.2f, duration = 0.4f, height = true, above = 2f } };
            attacker.Play(montage);
            Frame(attacker, 0.3f);
            Assert.IsFalse(warping.TryGetGoal(out _, out _), "nobody said where to");
            warping.SetTarget("Up", new Vector3(6f, 1f, 7f), Quaternion.identity);
            Assert.IsTrue(warping.TryGetGoal(out var place, out float seconds));
            Assert.Less(Vector3.Distance(place, new Vector3(6f, 3f, 7f)), 1e-4f);
            Assert.AreEqual(0.3f, seconds, 1e-3f);
            for (int i = 0; i < 3; i++) Frame(attacker, 0.1f);
            Frame(attacker, 0.01f);
            Assert.IsFalse(warping.TryGetGoal(out _, out _), "the window is over");
        }

        [Test] public void Places_turn_with_the_anchor()
        {
            victim.transform.SetPositionAndRotation(new Vector3(5f, 0f, 5f), Quaternion.Euler(0f, 90f, 0f));
            var place = scene.PlaceOf(0, attacker, victim);
            Assert.Less(Vector3.Distance(place.position, new Vector3(4f, 0f, 5f)), 1e-4f);
            Assert.AreEqual(90f, place.rotation.eulerAngles.y, 1e-3f);
        }

        [Test] public void Everybody_ends_where_the_clips_say([Values(0.02f, 0.13f)] float dt, [Values] bool height)
        {
            scene.height = height;
            var run = scene.Play(attacker, victim);
            for (float t = 0f; t < 0.75f; t += dt) { Frame(attacker, dt); Frame(victim, dt); }
            float at = run.Time;
            Assert.Greater(at, 0.74f);   // before it blends out
            Assert.Less(Vector3.Distance(attacker.transform.position, new Vector3(5f, 0f, 4f + 0.5f * at)), 1e-3f);
            Assert.AreEqual(0f, Mathf.DeltaAngle(0f, attacker.transform.eulerAngles.y), 0.01f);
            Assert.AreEqual(height ? 0.4f * at : 0f, victim.transform.position.y, 1e-3f);
        }

        [Test] public void Each_goes_as_far_as_its_size()
        {
            victim.transform.localScale = Vector3.one * 2f;
            var run = scene.Play(attacker, victim);
            for (float t = 0f; t < 0.75f; t += 0.02f) { Frame(attacker, 0.02f); Frame(victim, 0.02f); }
            Assert.Less(Vector3.Distance(attacker.transform.position, new Vector3(5f, 0f, 4f + 0.5f * run.Time)), 1e-3f);
            Assert.AreEqual(2f * run.Time, Vector3.Distance(victim.transform.position, new Vector3(5f, 0f, 5f)), 0.15f);   // it turns on its way
            Assert.Greater(Vector3.Distance(victim.transform.position, new Vector3(5f, 0f, 5f)), 1.1f * run.Time);
        }

        [Test] public void Both_stay_in_step_while_one_is_slowed([Values] bool slowFirst)
        {
            var run = scene.Play(attacker, victim);
            typeof(ActorClock).GetProperty("Scale").SetValue(attacker.GetComponent<ActorClock>(), 0.5f);
            for (int i = 0; i < 20; i++)
            {
                if (slowFirst) { Frame(attacker, 0.01f); Frame(victim, 0.02f); }
                else { Frame(victim, 0.02f); Frame(attacker, 0.01f); }
                Assert.AreEqual(run.PlaybackOf(0).Time, run.PlaybackOf(1).Time, 1e-5f);
            }
            Assert.AreEqual(0.2f, run.Time, 1e-3f);
        }

        [Test] public void When_one_is_interrupted_it_ends_for_all()
        {
            var ends = new List<bool>();
            var run = scene.Play(attacker, victim);
            run.Ended += ends.Add;
            Frame(attacker, 0.1f); Frame(victim, 0.1f);
            victim.Stop(scene.roles[1].montage, 0.1f);
            Assert.IsTrue(run.PlaybackOf(0).IsBlendingOut);
            Assert.IsFalse(run.IsPlaying);
            Assert.AreEqual("True", string.Join(" ", ends));
        }

        [Test] public void They_pass_through_each_other_only_during_the_scene([Values] bool hold)
        {
            scene.roles[1].montage = Montage(Vector3.zero, 0f, hold);
            Collider a = attacker.GetComponent<Collider>(), b = victim.GetComponent<Collider>();
            var ends = new List<bool>();
            scene.Play(attacker, victim).Ended += ends.Add;
            Assert.IsTrue(Physics.GetIgnoreCollision(a, b));
            for (int i = 0; i < 30; i++) { Frame(attacker, 0.05f); Frame(victim, 0.05f); }
            Assert.IsFalse(Physics.GetIgnoreCollision(a, b));
            Assert.AreEqual("False", string.Join(" ", ends));
        }

        [Test] public void Says_what_is_missing()
        {
            var problems = new List<string>();
            scene.Validate(problems);
            Assert.IsEmpty(problems);
            scene.roles[0].montage = null;
            scene.roles[1].section = "B";
            scene.anchor = 4;
            scene.Validate(problems);
            Assert.AreEqual(3, problems.Count);
        }
    }
}

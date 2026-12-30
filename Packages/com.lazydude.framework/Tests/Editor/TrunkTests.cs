using System.Collections.Generic;
using System.Linq;
using LazyDude.Animation;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Playables;

namespace LazyDude.Tests
{
    public class TrunkTests
    {
        readonly List<Object> made = new List<Object>();
        T Keep<T>(T thing) where T : Object { made.Add(thing); return thing; }

        [TearDown] public void CleanUp()
        {
            foreach (var body in made.OfType<Animator>().Where(a => a).ToArray())
                if (body.GetComponent<AnimatorGraph>() is { } graph && graph) Object.DestroyImmediate(graph.gameObject);
            foreach (var thing in made) if (thing) Object.DestroyImmediate(thing is Component c ? c.gameObject : thing);
            made.Clear();
        }

        // The whole body turns to the left and right in a second, as hips do in a walk, and the spine a little against it.
        AnimationClip Walk(float size)
        {
            var clip = Still();
            clip.SetCurve("", typeof(Animator), "RootQ.y", Wave(Mathf.Sin(5f * size * Mathf.Deg2Rad)));
            clip.SetCurve("", typeof(Animator), "Spine Twist Left-Right", Wave(-0.1f * size));
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = settings.loopBlendOrientation = settings.keepOriginalOrientation = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            return clip;
        }

        static AnimationCurve Wave(float height) => new AnimationCurve(Enumerable.Range(0, 21).Select(i => new Keyframe(i / 20f, Mathf.Sin(i / 20f * 2f * Mathf.PI) * height)).ToArray());

        AnimationClip Still()
        {
            var clip = Keep(new AnimationClip());
            clip.SetCurve("", typeof(Animator), "RootT.y", AnimationCurve.Constant(0f, 1f, 1f));
            clip.SetCurve("", typeof(Animator), "RootQ.w", AnimationCurve.Constant(0f, 1f, 1f));
            // A clip that says nothing about a muscle leaves it to the layer below.
            foreach (string muscle in HumanTrait.MuscleName.Where(m => m.StartsWith("Spine") || m.StartsWith("Chest") || m.StartsWith("UpperChest") || m.StartsWith("Neck") || m.StartsWith("Head")))
                clip.SetCurve("", typeof(Animator), muscle, AnimationCurve.Constant(0f, 1f, 0f));
            return clip;
        }

        AvatarMask Trunk()
        {
            var mask = Keep(new AvatarMask());
            for (var part = AvatarMaskBodyPart.Root; part < AvatarMaskBodyPart.LastBodyPart; part++) mask.SetHumanoidBodyPartActive(part, part is AvatarMaskBodyPart.Body or AvatarMaskBodyPart.Head);
            return mask;
        }

        // Half the way that hips, chest and head turn in the third second.
        (float hips, float chest, float head) Swing(bool balanced, float weight, bool wholeBody = false, float size = 0.6f)
        {
            var controller = Keep(new AnimatorController());
            controller.AddLayer("Base");
            controller.layers[0].stateMachine.AddState("Walk").motion = Walk(size);
            var body = Keep(TestHuman.Make(made));
            body.runtimeAnimatorController = controller;
            body.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            body.transform.rotation = Quaternion.Euler(0f, 70f, 0f);
            var graph = body.gameObject.AddComponent<AnimatorGraph>();
            graph.Graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            TrunkBalance balance = balanced ? body.gameObject.AddComponent<TrunkBalance>().Wake() : null;
            if (weight > 0f) graph.AddLayer(ClipPose.Create(graph.Graph, Still()), wholeBody ? null : Trunk(), weight);
            var bones = new[] { HumanBodyBones.Hips, body.GetBoneTransform(HumanBodyBones.UpperChest) ? HumanBodyBones.UpperChest : HumanBodyBones.Chest, HumanBodyBones.Head }.Select(b => body.GetBoneTransform(b)).ToArray();
            var rest = bones.Select(b => Quaternion.Inverse(body.transform.rotation) * b.rotation).ToArray();
            var seen = bones.Select(_ => new List<float>()).ToArray();
            for (int i = 0; i < 180; i++)
            {
                graph.Graph.Evaluate(1f / 60f);
                if (balance) balance.Balance(1f / 60f);
                if (i < 120) continue;
                for (int k = 0; k < bones.Length; k++) seen[k].Add(Mathf.DeltaAngle(0f, (Quaternion.Inverse(body.transform.rotation) * bones[k].rotation * Quaternion.Inverse(rest[k])).eulerAngles.y));
            }
            float Half(int k) => (seen[k].Max() - seen[k].Min()) / 2f;
            return (Half(0), Half(1), Half(2));
        }

        [Test] public void A_trunk_with_a_clip_of_its_own_does_not_swing_with_the_hips()
        {
            var board = Swing(false, 1f);
            Assert.Greater(board.hips, 4f);
            Assert.AreEqual(board.hips, board.chest, 0.2f, "without it the chest goes along with the hips");
            Assert.AreEqual(board.hips, board.head, 0.2f);
            var held = Swing(true, 1f);
            Assert.AreEqual(board.hips, held.hips, 0.05f, "the hips go on as they were");
            Assert.Less(held.head, 0.2f, "the head is still");
        }

        [Test] public void The_chest_keeps_the_movement_that_it_has_in_the_walk()
        {
            var walk = Swing(false, 0f);
            Assert.AreEqual(walk.chest, Swing(true, 1f).chest, 0.35f);
        }

        [Test] public void What_is_more_than_a_step_does_not_turn_the_chest_along()
        {
            Assert.Greater(Swing(false, 0f, size: 1.5f).chest, 9f);
            Assert.AreEqual(6f, Swing(true, 1f, size: 1.5f).chest, 0.35f);
        }

        [Test] public void A_layer_that_is_half_seen_is_half_balanced()
        {
            float none = Swing(false, 0.5f).head, half = Swing(true, 0.5f).head;
            Assert.Less(half, none);
            Assert.Greater(half, 0.2f);
        }

        [Test] public void The_walk_and_what_plays_on_the_whole_body_stay_as_they_are()
        {
            Assert.AreEqual(Swing(false, 0f), Swing(true, 0f));
            Assert.AreEqual(Swing(false, 1f, true), Swing(true, 1f, true));
        }
    }
}

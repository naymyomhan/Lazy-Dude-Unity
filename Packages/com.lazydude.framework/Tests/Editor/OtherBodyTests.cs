using System.Collections.Generic;
using System.IO;
using LazyDude.Animation;
using LazyDude.Animation.EditorTools;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace LazyDude.Tests
{
    /// <summary>Clips that were made for a body with other limbs.</summary>
    public class OtherBodyTests
    {
        readonly List<Object> made = new List<Object>();

        GameObject Human(string name, float legs)
        {
            var human = TestHuman.Make(made, legs: legs, toes: true).gameObject;
            human.name = name;
            return human;
        }

        [TearDown] public void Clean()
        {
            foreach (var item in made) if (item) Object.DestroyImmediate(item);
            made.Clear();
        }

        [Test] public void AmongEqualNamesTheLengthOfTheLimbsTellsWhoseClipItIs()
        {
            GameObject small = Human("Small", 1f), tall = Human("Tall", 1.3f), clip = Human("Clip of the tall one", 1.3f);
            clip.transform.Find("File/Hips/LeftUpperLeg").localRotation = Quaternion.Euler(60f, 20f, 0f);   // a clip without a mesh stands in its first pose
            clip.transform.Find("File/Hips/LeftUpperLeg/LeftLowerLeg").localRotation = Quaternion.Euler(-80f, 0f, 0f);
            Assert.AreSame(tall, RawClip.SkeletonOf(clip, new[] { small, null, tall }));
            Assert.AreSame(small, RawClip.SkeletonOf(Human("Clip of the small one", 1f), new[] { tall, small }));
        }

        [Test] public void AClipOfAnUnknownBodyIsRefusedAndSaysWhy()
        {
            var error = Assert.Throws<InvalidDataException>(() => RawClip.SkeletonOf(Human("Giant clip", 1.3f), new[] { Human("Small", 1f) }));
            StringAssert.Contains("Giant clip", error.Message);
            StringAssert.Contains("Small", error.Message);
            var nobody = new GameObject("Nobody");
            Keep(nobody);
            Assert.IsNull(RawClip.SkeletonOf(nobody, new[] { Human("Other", 1f) }), "names that nobody has are no clip of another body");
        }

        [Test] public void ARootOfTheSameNameDoesNotMakeItAClipOfTheProject()
        {
            var human = Human("Clip", 1f);
            var settings = new ClipImportSettings { rootBone = "File", heels = new[] { "LeftFoot", "RightFoot" }, balls = new[] { "LeftToes", "RightToes" } };
            Assert.IsTrue(RawClip.IsOwn(human, settings));
            settings.heels = new[] { "foot_l", "foot_r" };
            Assert.IsFalse(RawClip.IsOwn(human, settings));
        }

        [Test] public void AnotherBodyMayUseAllTheNamesOfTheProject()
        {
            var settings = new ClipImportSettings { rootBone = "File", heels = new[] { "LeftFoot", "RightFoot" }, balls = new[] { "LeftToes", "RightToes" }, character = Human("Project", 1f), otherSkeletons = new[] { null, Human("Older", 1.1f) } };
            Assert.IsTrue(RawClip.IsOwn(Human("Clip of the project", 1f), settings));
            var older = Human("Clip of the older one", 1.1f);
            Assert.IsFalse(RawClip.IsOwn(older, settings));
            Assert.AreSame(settings.otherSkeletons[1], RawClip.SkeletonOf(older, settings.otherSkeletons));
            settings.otherSkeletons = new GameObject[0];
            Assert.IsTrue(RawClip.IsOwn(older, settings), "nobody else it could belong to");
        }

        void Keep(Object item) => made.Add(item);

        // Somebody without a root bone: his hips go so far in a second, sway while they do, and turn.
        static RawClip Body(float goes, float turns)
        {
            const int frames = 60;
            var hips = new Vector3[frames + 1];
            var yaw = new float[frames + 1];
            for (int i = 0; i <= frames; i++)
            {
                float t = (float)i / frames, sway = Mathf.Sin(t * 2f * Mathf.PI);
                hips[i] = new Vector3(0.05f * sway, 0.8f + 0.03f * sway, goes * t + 0.04f * sway);
                yaw[i] = turns * t * t;
            }
            return new RawClip { length = 1f, rootRate = frames, hips = hips, hipsYaw = yaw, rootPositions = new Vector3[frames + 1], rootYaw = new float[frames + 1] };
        }

        [Test] public void ACycleWithoutARootGoesEvenly()
        {
            var raw = Body(1.7f, 5f);
            raw.FindWay(ClipKind.Cycle);
            for (int i = 0; i <= 60; i++) Assert.Less(Vector3.Distance(new Vector3(0f, 0f, 1.7f * i / 60f), raw.rootPositions[i]), 1e-4f);
            Assert.AreEqual(0f, raw.rootYaw[^1], "the hips of a walker turn from side to side: that is no turn");
        }

        [Test] public void ATurnWithoutARootTurnsAsTheHipsDo()
        {
            var raw = Body(0f, -90f);
            raw.FindWay(ClipKind.Turn);
            Assert.AreEqual(-22.5f, raw.rootYaw[30], 1e-3f);
            Assert.AreEqual(-90f, raw.rootYaw[^1], 1e-3f);
            Assert.Less(raw.rootPositions[30].magnitude, 1e-4f, "on the spot, however it sways");
            var info = new ClipInfo();
            ClipAnalyzer.Fill(info, raw, ClipKind.Turn);
            Assert.AreEqual(-67.5f, info.remainingTurnYaw.Evaluate(0.5f), 0.05f);
        }

        [Test] public void OtherClipsStandWhereTheirFeetStand()
        {
            var raw = Body(1f, 40f);
            var before = raw.rootPositions;
            raw.FindWay(ClipKind.Action);
            Assert.AreSame(before, raw.rootPositions);
            var carried = new RawClip { rootPositions = before };   // a bone carries its movement
            carried.FindWay(ClipKind.Cycle);
            Assert.AreSame(before, carried.rootPositions);
        }

        [Test] public void TheKindIsGuessedFromTheHips()
        {
            Assert.AreEqual(ClipKind.Cycle, ClipAnalyzer.Guess(Body(1.7f, 0f), true));
            Assert.AreEqual(ClipKind.Pose, ClipAnalyzer.Guess(Body(0f, 0f), true));
            Assert.AreEqual(ClipKind.Turn, ClipAnalyzer.Guess(Body(0f, 90f), false));
            Assert.AreEqual(ClipKind.Action, ClipAnalyzer.Guess(Body(1f, 90f), false));
            Assert.AreEqual(ClipKind.Action, ClipAnalyzer.Guess(Body(0f, 5f), false));
        }

        [Test] public void AFootfallHasOneEventOfItsKind()
        {
            AnimationEvent At(float share, string tag, string function = ClipEvents.Function) => new AnimationEvent { time = share, stringParameter = tag, functionName = function };
            string Told(AnimationEvent[] events) => string.Join(" ", System.Linq.Enumerable.Select(events, e => $"{e.time * 2f:0.0}:{e.stringParameter}"));
            var step = new LazyDude.Tags.GameplayTag("Test.Step"); var soft = new LazyDude.Tags.GameplayTag("Test.Step.Soft");
            var footfalls = new[] { 0.5f, 1.5f };
            var events = new[] { At(0.1f, "Test.Step.Hard"), At(0.25f, "Test.Other"), At(0.25f, "Test.Step", "Else"), At(0.4f, "Test.Step") };
            events = ClipImporter.WithFootfalls(events, footfalls, 2f, step);
            Assert.AreEqual("0.2:Test.Step.Hard 0.5:Test.Other 0.5:Test.Step 0.5:Test.Step 1.5:Test.Step", Told(events), "an old footfall goes, what is no footfall stays");
            events = ClipImporter.WithFootfalls(events, footfalls, 2f, soft);
            Assert.AreEqual("0.2:Test.Step.Hard 0.5:Test.Other 0.5:Test.Step 0.5:Test.Step.Soft 1.5:Test.Step.Soft", Told(events), "a child takes the place of its parent; the event of another function stays");
            Assert.AreEqual(Told(events).Replace("Step.Soft", "Step"), Told(ClipImporter.WithFootfalls(events, footfalls, 2f, step)), "and back");
        }

        [Test] public void TheFeetStandWhereTheClipHadThem()
        {
            var human = TestHuman.Make(made);
            human.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var clip = new AnimationClip();
            Keep(clip);
            void Curve(string channel, float value) => clip.SetCurve("", typeof(Animator), channel, AnimationCurve.Constant(0f, 1f, value));
            Curve("RootT.y", 1f); Curve("RootQ.w", 1f);
            foreach (var (foot, height) in new[] { ("LeftFoot", -0.75f), ("RightFoot", -0.55f) })
            {
                Curve(foot + "T.x", foot == "LeftFoot" ? -0.1f : 0.1f); Curve(foot + "T.y", height); Curve(foot + "T.z", 0.05f);
                Curve(foot + "Q.w", 1f);
            }
            var graph = PlayableGraph.Create("Feet");
            try
            {
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                AnimationPlayableOutput.Create(graph, "Pose", human).SetSourcePlayable(ClipPose.Create(graph, clip));
                graph.Evaluate(0f);
                float left = human.GetBoneTransform(HumanBodyBones.LeftFoot).position.y, right = human.GetBoneTransform(HumanBodyBones.RightFoot).position.y;
                Assert.AreEqual(0.2f * human.humanScale, right - left, 0.01f);
            }
            finally { graph.Destroy(); }
        }
    }
}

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

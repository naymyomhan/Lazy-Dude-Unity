using System.Collections.Generic;
using System.Linq;
using LazyDude.Animation;
using LazyDude.Animation.EditorTools;
using LazyDude.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace LazyDude.Tests
{
    /// <summary>The Montage Editor shows sections that follow each other as one run: M26 to M30 of the spec of montages.</summary>
    public class MontageRunTests
    {
        readonly List<Object> made = new List<Object>();
        MontageAsset montage;

        [SetUp] public void SetUp()
        {
            made.Add(montage = ScriptableObject.CreateInstance<MontageAsset>());
            var clip = new AnimationClip { name = "Swing" };
            clip.SetCurve("", typeof(Transform), "localPosition.x", AnimationCurve.Linear(0f, 0f, 2f, 1f));
            made.Add(clip);
            MontageSection Part(string name, float start, float end, float rate, string next) => new MontageSection { name = name, clip = clip, start = start, end = end, rate = rate, next = next };
            montage.sections = new[] { Part("Raise", 0f, 0.5f, 0.5f, "Blow"), Part("Hold", 0.5f, 0.6f, 1f, "Blow"), Part("Blow", 1f, 2f, 2f, ""), Part("Circle", 0f, 1f, 1f, "Circle") };
            montage.sections[2].notifies = new AnimNotify[] { new TagWindowNotify { time = 1.2f, duration = 0.4f } };
        }

        [TearDown] public void TearDown()
        {
            foreach (var item in made) if (item) Object.DestroyImmediate(item);
            made.Clear();
        }

        static string Names(IEnumerable<PlayedSection> run) => string.Join(" ", run.Select(p => p.Section.name));

        [TestCase("Raise", null, "Raise Blow")]
        [TestCase("Blow", null, "Raise Blow")]
        [TestCase("Blow", "Hold", "Hold Blow")]
        [TestCase("Blow", "Circle", "Raise Blow")]
        [TestCase("Blow", "Blow", "Raise Blow")]
        [TestCase("Blow", "Gone", "Raise Blow")]
        [TestCase("Circle", null, "Circle")]
        public void ASectionIsShownInItsRun(string section, string last, string expected) => Assert.That(Names(MontageChecks.RunOf(montage, section, last)), Is.EqualTo(expected));   // M26

        [Test] public void SectionsThatLeadToEachOtherEnd()   // M26
        {
            montage.sections[2].next = "Raise";
            Assert.That(MontageChecks.RunOf(montage, "Blow").Count, Is.EqualTo(2));
        }

        MontageWindow Window(out TimelineView timeline)
        {
            var window = ScriptableObject.CreateInstance<MontageWindow>();
            made.Add(window);
            window.Show();
            window.Load(montage);
            timeline = window.rootVisualElement.Q<TimelineView>();
            return window;
        }

        static void Drag(TimelineView timeline, int index, float start, float duration)
        {
            Call(timeline, "Select", index);
            var moved = (System.Action<int, float, float, bool>)typeof(TimelineView).GetField("Moved", Any).GetValue(timeline);
            moved(index, start, duration, false);
            moved(index, start, duration, true);
        }

        const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
        static void Call(object on, string name, params object[] with) => on.GetType().GetMethod(name, Any).Invoke(on, with);

        [Test] public void TheTimelineShowsTheSecondsOfThePlayer()   // M27
        {
            var window = Window(out var timeline);
            Assert.That(timeline.Duration, Is.EqualTo(1.5f).Within(1e-4f), "0.5 s at half the speed, then 1 s at twice the speed");
            window.SelectSection(2);
            Assert.That(timeline.Duration, Is.EqualTo(1.5f).Within(1e-4f), "the same run");
            Assert.That(timeline.Time, Is.EqualTo(1f).Within(1e-4f), "where the section begins");
        }

        [Test] public void WhatIsDraggedIsWrittenInSecondsOfTheClip()   // M28
        {
            Window(out var timeline);
            var window = (AnimNotifyState)montage.sections[2].notifies[0];
            Drag(timeline, 2, 1.1f, 0.2f);   // the bars are Raise, Blow, and the window of Blow
            Assert.That((window.time, window.duration), Is.EqualTo((1.2f, 0.4f)), "a click changes nothing");
            Drag(timeline, 2, 1.25f, 0.2f);
            Assert.That(window.time, Is.EqualTo(1.5f).Within(1e-4f));
            Assert.That(window.duration, Is.EqualTo(0.4f).Within(1e-4f));
            Drag(timeline, 2, 0.2f, 0.2f);
            Assert.That(window.time, Is.EqualTo(1f).Within(1e-4f), "not before its section");
        }

        [Test] public void TheZoomStaysWhileItIsTheSameRun()   // M29
        {
            var window = Window(out var timeline);
            float Shown() => (float)typeof(TimelineView).GetField("viewLength", Any).GetValue(timeline);
            timeline.Zoom(0.5f);
            Assert.That(Shown(), Is.EqualTo(0.75f).Within(1e-4f));
            window.SelectSection(2);
            Assert.That(Shown(), Is.EqualTo(0.75f).Within(1e-4f));
            window.SelectSection(3);
            Assert.That(Shown(), Is.EqualTo(1f).Within(1e-4f), "another run is shown whole");
            for (int i = 0; i < 20; i++) timeline.Zoom(0.5f);
            Assert.That(Shown(), Is.EqualTo(0.1f).Within(1e-4f));
        }
    }
}

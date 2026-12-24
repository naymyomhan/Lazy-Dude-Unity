using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using LazyDude.Debugging;
using LazyDude.Debugging.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace LazyDude.Tests
{
    public class RecorderTests
    {
        class Talker : MonoBehaviour, IDebugInfo
        {
            public Action<DebugPage> say;
            public string DebugTitle => "Talker";
            public int DebugOrder => 0;
            public void Describe(DebugPage page) => say?.Invoke(page);
        }

        readonly List<GameObject> made = new List<GameObject>();
        Recorder recorder;
        Talker talker;
        Transform hand;

        GameObject Make(string name, Transform parent = null) { var made1 = new GameObject(name); made1.transform.SetParent(parent); made.Add(made1); return made1; }

        [SetUp] public void Begin()
        {
            talker = Make("Hero").AddComponent<Talker>();
            hand = Make("Hand", talker.transform).transform;
            recorder = Make("Recorder").AddComponent<Recorder>();
            Func<List<DebugTarget>> find = () => DebugTarget.FindAll().Where(t => t.Object && made.Contains(t.Object)).ToList();
            typeof(Recorder).GetField("find", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(recorder, find);
        }

        [TearDown] public void Clean() { foreach (var item in made) if (item) UnityEngine.Object.DestroyImmediate(item); made.Clear(); }

        void Record(int frames, Action<int> each = null, float dt = 0.1f)
        {
            for (int i = 0; i < frames; i++) { each?.Invoke(i); recorder.Call("Record", dt); }
        }

        List<RecordingRow> Rows => RecordingRows.Of(recorder.Moments, recorder.Characters[0]);

        [Test] public void Shows_the_past_and_gives_the_present_back()
        {
            Record(10, i => { talker.transform.position = Vector3.right * i; hand.localRotation = Quaternion.Euler(0f, 10f * i, 0f); });
            recorder.Show(recorder.Moments[3]);
            recorder.Show(recorder.Moments[4]);
            Assert.AreEqual(4f, talker.transform.position.x, 1e-4f);
            Assert.AreEqual(40f, hand.localEulerAngles.y, 1e-3f);
            recorder.Release();
            Assert.AreEqual(9f, talker.transform.position.x, 1e-4f);
            Assert.AreEqual(90f, hand.localEulerAngles.y, 1e-3f);
            Assert.IsNull(recorder.Shown);
        }

        [Test] public void Forgets_what_is_too_old()
        {
            recorder.Seconds = 2f;
            Record(100);
            Assert.AreEqual(2f, recorder.Moments[^1].Time - recorder.Moments[0].Time, 0.11f);
        }

        [Test] public void Somebody_who_was_not_there_yet_is_not_seen_there()
        {
            Record(5);
            var late = Make("Late").AddComponent<Talker>();
            var renderer = late.gameObject.AddComponent<MeshRenderer>();
            Record(10);
            recorder.Show(recorder.Moments[2]);
            Assert.IsTrue(renderer.forceRenderingOff);
            recorder.Show(recorder.Moments[14]);
            Assert.IsFalse(renderer.forceRenderingOff);
            recorder.Show(recorder.Moments[0]);
            recorder.Release();
            Assert.IsFalse(renderer.forceRenderingOff);
        }

        [Test] public void Somebody_who_is_gone_can_still_be_read()
        {
            var other = Make("Other").AddComponent<Talker>();
            other.say = page => page.Row("Mood", "angry");
            Record(5);
            UnityEngine.Object.DestroyImmediate(other.gameObject);
            Record(10);
            var gone = recorder.Characters.Single(c => !c.Object);
            Assert.AreEqual("Other", gone.Name);
            Assert.AreEqual("angry", recorder.Moments[2].Of(gone).Page.Lines[1].Value);
            Assert.DoesNotThrow(() => recorder.Show(recorder.Moments[2]));
            recorder.Seconds = 0.5f;
            Record(20);
            Assert.AreEqual(1, recorder.Characters.Count);
        }

        [Test] public void New_parts_of_the_body_are_recorded_too()
        {
            Record(3);
            var sword = Make("Sword", hand).transform;
            Record(3, i => sword.localPosition = Vector3.up * i);
            recorder.Show(recorder.Moments[4]);
            Assert.AreEqual(1f, sword.localPosition.y, 1e-4f);
            Assert.DoesNotThrow(() => recorder.Show(recorder.Moments[1]));
        }

        [Test] public void The_timeline_shows_what_came_and_went()
        {
            Record(20, i => talker.say = page =>
            {
                page.Row("Name", "Hero");                                        // never changes
                page.Row("Speed", $"{i * 0.37f:0.00} m/s");                      // only a number
                page.Row("Mood", i < 8 ? "calm" : "angry 3");
                if (i >= 5 && i < 9) page.Bar("Attack", i, 20f);
                page.Row("Playing", "nothing", DebugPage.Quiet);
            });
            Assert.AreEqual("Talker Mood Attack", string.Join(" ", Rows.Select(r => r.Name)));
            Assert.IsTrue(Rows[0].IsHeading);
            Assert.AreEqual("calm 0.0-0.8 angry 0.8-1.9", string.Join(" ", Rows[1].Items.Select(i => $"{i.label} {i.start:0.0}-{i.start + i.duration:0.0}")));
            Assert.AreEqual("0.5-0.9", string.Join(" ", Rows[2].Items.Select(i => $"{i.start:0.0}-{i.start + i.duration:0.0}")));
        }

        [Test] public void Something_that_happened_is_one_point()
        {
            float now = Time.time;
            Record(10, i => talker.say = page => { if (i >= 4) page.Event(now, "hit"); if (i >= 6) page.Event(now + 0.001f, "hit"); });
            Assert.AreEqual("Events", Rows[1].Name);
            Assert.AreEqual("0.4 0.6", string.Join(" ", Rows[1].Items.Select(i => $"{i.start:0.0}")));
        }

        [Test] public void Only_words_count([Values("sight, hearing|sight hearing", "1.2 s|", "5.0 m/s|", "100  (base 120)|base", "A > Attack_1|Attack_1")] string pair)
            => Assert.AreEqual(pair.Split('|')[1], typeof(RecordingRows).GetMethod("Words", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { pair.Split('|')[0] }));
    }
}

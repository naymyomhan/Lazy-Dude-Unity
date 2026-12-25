using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LazyDude.Tests
{
    /// <summary>Reasons for time to run slower or faster.</summary>
    public class TimeScaleTests
    {
        // T1
        [Test] public void OneReasonCountsForItsTime()
        {
            var stack = new TimeScaleStack();
            var stop = stack.Add(0f, 0.1f);
            stack.Advance(0.05f);
            Assert.That(stack.Value, Is.EqualTo(0f));
            stack.Advance(0.05f);
            stack.Advance(0.05f);
            Assert.That((stack.Value, stack.Count, stop.IsActive), Is.EqualTo((1f, 0, false)));
        }

        // T2
        [Test] public void SeveralReasonsDoNotAddUp()
        {
            var stack = new TimeScaleStack();
            stack.Add(0.1f);
            stack.Add(0.1f);
            stack.Add(0.5f);
            stack.Advance(0.01f);
            Assert.That(stack.Value, Is.EqualTo(0.1f));
            stack.Add(2f);
            stack.Advance(0.01f);
            Assert.That(stack.Value, Is.EqualTo(0.2f));
        }

        // T3
        [Test] public void ItBlendsBackToNormal()
        {
            var stack = new TimeScaleStack();
            stack.Add(0f, 1f, 0.5f);
            stack.Advance(0.75f);
            Assert.That(stack.Value, Is.EqualTo(0f));
            stack.Advance(0f);
            Assert.That(stack.Value, Is.EqualTo(0.5f).Within(1e-4f));
        }

        // T4
        [Test] public void AReasonCanBeStopped()
        {
            var stack = new TimeScaleStack();
            var slow = stack.Add(0.5f);
            stack.Advance(10f);
            Assert.That(stack.Value, Is.EqualTo(0.5f));
            ((IDisposable)slow).Dispose();
            stack.Advance(0f);
            Assert.That((stack.Value, slow.IsActive), Is.EqualTo((1f, false)));
        }

        // T5
        [UnityTest] public IEnumerator ACharacterThatKeepsNormalSpeedDoesNotNoticeSlowMotion()
        {
            const float frame = 0.02f;
            yield return new EnterPlayMode();
            Application.runInBackground = true;   // or no frame goes by while another window is in front
            Time.captureDeltaTime = frame;
            var kept = new GameObject("Kept").AddComponent<ActorClock>();
            var other = new GameObject("Other").AddComponent<ActorClock>();
            kept.KeepNormalSpeed(true);
            yield return null;
            yield return null;

            string wrong = "";
            void Check(string when)
            {
                if (Mathf.Abs(kept.DeltaTime - frame) > 1e-4f) wrong += $"{when}: {kept.DeltaTime * 1000f:F1} ms\n";
                if (Mathf.Abs(other.DeltaTime - Time.deltaTime) > 1e-6f) wrong += $"{when}: the other one {other.DeltaTime * 1000f:F1} ms\n";
            }

            var slow = WorldClock.Slow(0.1f, float.PositiveInfinity, 0.05f);
            for (int i = 0; i < 4; i++) { yield return null; Check($"slow, frame {i}"); }
            float slowWorld = Time.deltaTime;

            WorldClock.Paused = true;
            for (int i = 0; i < 3; i++) { yield return null; if (kept.DeltaTime != 0f) wrong += $"pause, frame {i}: {kept.DeltaTime * 1000f:F1} ms\n"; }
            WorldClock.Paused = false;
            for (int i = 0; i < 3; i++) { yield return null; Check($"after the pause, frame {i}"); }

            slow.Stop();
            for (int i = 0; i < 1000 && slow.IsActive; i++) { yield return null; Check($"back to normal, frame {i}"); }
            for (int i = 0; i < 3; i++) { yield return null; Check($"normal, frame {i}"); }

            Assert.That(wrong, Is.Empty);
            Assert.That(slowWorld, Is.EqualTo(frame * 0.1f).Within(1e-5f), "the world was slow");
            Assert.That(Time.deltaTime, Is.EqualTo(frame).Within(1e-5f), "the world is back");
        }

        [UnityTearDown] public IEnumerator LeavePlayMode()
        {
            Time.captureDeltaTime = 0f;
            if (Application.isPlaying) yield return new ExitPlayMode();
        }
    }
}

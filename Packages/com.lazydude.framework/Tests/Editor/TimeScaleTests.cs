using System;
using NUnit.Framework;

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
    }
}

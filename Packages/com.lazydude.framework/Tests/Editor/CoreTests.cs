using NUnit.Framework;
using UnityEngine;

namespace LazyDude.Tests
{
    public class CoreTests
    {
        [Test] public void InterpToNeverOvershoots()
        {
            Assert.That(LazyMath.InterpTo(0f, 10f, 0.1f, 5f), Is.EqualTo(5f).Within(1e-4f));
            Assert.That(LazyMath.InterpTo(0f, 10f, 1f, 5f), Is.EqualTo(10f));
        }

        [Test] public void InterpToWithoutSpeedArrivesAtOnce() => Assert.That(LazyMath.InterpTo(3f, 7f, 0.01f, 0f), Is.EqualTo(7f));

        [Test] public void AnglesTakeTheShortWay()
        {
            float next = LazyMath.InterpAngleTo(350f, 10f, 0.1f, 5f);
            Assert.That(Mathf.DeltaAngle(next, 0f), Is.EqualTo(0f).Within(1e-3f));
        }

        [Test] public void YawAndDirectionAreInverse([Values(-170f, -45f, 0f, 90f, 135f)] float yaw)
            => Assert.That(Mathf.DeltaAngle(LazyMath.Yaw(LazyMath.YawToDirection(yaw)), yaw), Is.EqualTo(0f).Within(1e-3f));

        [Test] public void RelativePoseGivesThePoseBack()
        {
            var parent = new Pose(new Vector3(3f, 1f, -2f), Quaternion.Euler(20f, 130f, 5f));
            var pose = new Pose(new Vector3(-1f, 4f, 2f), Quaternion.Euler(-60f, 10f, 80f));
            var back = pose.RelativeTo(parent).GetTransformedBy(parent);
            Assert.That(Vector3.Distance(back.position, pose.position), Is.LessThan(1e-4f));
            Assert.That(Quaternion.Angle(back.rotation, pose.rotation), Is.LessThan(0.1f));
        }

        [Test] public void EveryLineOfACapsuleLiesOnIt([Values(0f, 0.8f)] float length)
        {
            Vector3 start = new Vector3(1f, 2f, 3f), way = new Vector3(0.6f, 0f, 0.8f) * length;
            var lines = CapsuleLines.Of(start, start + way, 0.2f);
            Assert.That(lines.Count, Is.GreaterThan(0).And.Matches<int>(n => n % 2 == 0));
            float farthest = 0f;
            foreach (var point in lines)
            {
                float along = length > 0f ? Mathf.Clamp01(Vector3.Dot(point - start, way) / way.sqrMagnitude) : 0f;
                Assert.That(Vector3.Distance(point, start + way * along), Is.EqualTo(0.2f).Within(1e-3f));
                farthest = Mathf.Max(farthest, Vector3.Distance(point, start));
            }
            Assert.That(farthest, Is.EqualTo(length + 0.2f).Within(1e-3f), "it reaches to the pole");
        }
    }
}

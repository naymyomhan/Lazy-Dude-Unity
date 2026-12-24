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
    }
}

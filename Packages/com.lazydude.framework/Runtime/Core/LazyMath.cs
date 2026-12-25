using UnityEngine;

namespace LazyDude
{
    /// <summary>Smoothing, headings and ground-plane helpers. Angles are degrees, a yaw of 0 looks along +Z.</summary>
    public static class LazyMath
    {
        /// <summary>Moves a share of the remaining way every frame, so it slows down on arrival and never overshoots.</summary>
        /// <param name="speed">Share per second; 0 or less arrives at once.</param>
        public static float InterpTo(float current, float target, float dt, float speed) => current + (target - current) * Share(dt, speed);

        /// <inheritdoc cref="InterpTo(float, float, float, float)"/>
        public static Vector3 InterpTo(Vector3 current, Vector3 target, float dt, float speed) => current + (target - current) * Share(dt, speed);

        /// <summary><see cref="InterpTo(float, float, float, float)"/> for angles: goes the short way round.</summary>
        public static float InterpAngleTo(float current, float target, float dt, float speed)
            => NormalizeAngle(current + NormalizeAngle(target - current) * Share(dt, speed));

        static float Share(float dt, float speed) => speed <= 0f ? 1f : Mathf.Clamp01(dt * speed);

        /// <summary>Wraps an angle to (-180, 180].</summary>
        public static float NormalizeAngle(float angle) => Mathf.DeltaAngle(0f, angle);

        /// <summary>Heading of a direction: 0 is +Z, positive is clockwise seen from above.</summary>
        public static float Yaw(Vector3 direction) => Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;

        /// <summary>The unit direction of a heading; the inverse of <see cref="Yaw"/>.</summary>
        public static Vector3 YawToDirection(float yaw) => Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;

        /// <summary>The vector without its height.</summary>
        public static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}

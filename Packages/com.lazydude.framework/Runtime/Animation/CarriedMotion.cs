using System.Runtime.CompilerServices;
using UnityEngine;

[assembly: InternalsVisibleTo("LazyDude.Tests")]
[assembly: InternalsVisibleTo("LazyDude.Animation.Editor")]

namespace LazyDude.Animation
{
    /// <summary>
    /// How one bone turns from an old pose into a new one: the difference between them is a critically damped spring that
    /// starts with the bone's speed. A change that comes while an earlier one still fades adds to what is left of it.
    /// </summary>
    struct CarriedRotation
    {
        Quaternion raw;            // what the clip says
        Vector3 rawSpeed;          // rotation vector, degrees per second
        Vector3 offset, speed;     // what is added to the clip
        bool unknownSpeed;         // the clip is too new to know how fast it moves; the speed of the offset holds all of it

        /// <summary>The bone as it is drawn.</summary>
        public Quaternion Output { get; private set; }
        /// <summary>How far it still is from the clip, in degrees.</summary>
        public float Distance => offset.magnitude;

        /// <summary>
        /// The clip's rotation: a bone that no curve moves still holds what was drawn last frame. Equals, because == takes
        /// rotations for the same that differ by a tenth of a degree, and a slow bone would follow its clip in steps.
        /// </summary>
        public Quaternion Raw(Quaternion read) => read.Equals(Output) ? raw : read;

        /// <summary>Puts the pose on the bone and remembers it as the bone gives it back, for <see cref="Raw"/>.</summary>
        public void Draw(Transform bone)
        {
            bone.localRotation = Output;
            Output = bone.localRotation;
        }

        /// <summary>The first frame there is.</summary>
        public void Begin(Quaternion pose)
        {
            this = default;
            raw = Output = pose;
        }

        /// <summary>The first frame of a new clip.</summary>
        /// <param name="next">What the new clip says.</param>
        /// <param name="decay">Of the change that was fading until now.</param>
        /// <param name="dt">Seconds since the last frame.</param>
        public void Change(Quaternion next, float decay, float dt)
        {
            // Where the old clip and the rest of the old change are by now. A clip that lasted one frame has no known
            // speed; its motion is in the offset, so it fades too and changes in a row cannot carry the bone away.
            CarriedMotion.Decay(ref offset, ref speed, decay, dt);
            Quaternion left = CarriedMotion.ToRotation(offset);
            Quaternion old = left * CarriedMotion.ToRotation(rawSpeed * dt) * raw;
            speed += left * rawSpeed;
            offset = CarriedMotion.ToVector(old * Quaternion.Inverse(next));
            raw = next;
            rawSpeed = Vector3.zero;
            unknownSpeed = true;
            Output = old;
        }

        /// <summary>Every other frame.</summary>
        public void Step(Quaternion next, float decay, float maxSpeed, float dt)
        {
            rawSpeed = CarriedMotion.ToVector(next * Quaternion.Inverse(raw)) / dt;
            raw = next;
            if (unknownSpeed) speed = Vector3.ClampMagnitude(speed - CarriedMotion.ToRotation(offset) * rawSpeed, maxSpeed);
            unknownSpeed = false;
            CarriedMotion.Decay(ref offset, ref speed, decay, dt);
            Output = CarriedMotion.ToRotation(offset) * raw;
        }

        /// <summary>The change is over.</summary>
        public void Settle()
        {
            offset = speed = Vector3.zero;
            Output = raw;
        }
    }

    /// <summary>The same for a position.</summary>
    struct CarriedPosition
    {
        Vector3 raw, rawSpeed, offset, speed;
        bool unknownSpeed;

        /// <summary>The position as it is drawn.</summary>
        public Vector3 Output { get; private set; }
        /// <summary>How far it still is from the clip.</summary>
        public float Distance => offset.magnitude;

        public void Begin(Vector3 position)
        {
            this = default;
            raw = Output = position;
        }

        public void Change(Vector3 next, float decay, float dt)
        {
            CarriedMotion.Decay(ref offset, ref speed, decay, dt);
            Output = raw + rawSpeed * dt + offset;
            speed += rawSpeed;
            offset = Output - next;
            raw = next;
            rawSpeed = Vector3.zero;
            unknownSpeed = true;
        }

        public void Step(Vector3 next, float decay, float dt)
        {
            rawSpeed = (next - raw) / dt;
            raw = next;
            if (unknownSpeed) speed -= rawSpeed;
            unknownSpeed = false;
            CarriedMotion.Decay(ref offset, ref speed, decay, dt);
            Output = raw + offset;
        }

        public void Settle()
        {
            offset = speed = Vector3.zero;
            Output = raw;
        }
    }

    static class CarriedMotion
    {
        /// <summary>Exact step of a critically damped spring towards zero.</summary>
        public static void Decay(ref Vector3 offset, ref Vector3 speed, float decay, float dt)
        {
            Vector3 push = speed + decay * offset;
            float left = Mathf.Exp(-decay * dt);
            offset = (offset + push * dt) * left;
            speed = (speed - decay * dt * push) * left;
        }

        /// <summary>Axis times degrees, the short way round.</summary>
        public static Vector3 ToVector(Quaternion q)
        {
            if (q.w < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
            var axis = new Vector3(q.x, q.y, q.z);
            float sine = axis.magnitude;
            return sine < 1e-6f ? Vector3.zero : axis * (2f * Mathf.Atan2(sine, q.w) * Mathf.Rad2Deg / sine);
        }

        public static Quaternion ToRotation(Vector3 v)
        {
            float angle = v.magnitude;
            return angle < 1e-5f ? Quaternion.identity : Quaternion.AngleAxis(angle, v / angle);
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

namespace LazyDude
{
    /// <summary>One reason for time to run slower or faster. Ends by itself or with <see cref="Stop"/>.</summary>
    public sealed class TimeScaleSource : IDisposable
    {
        internal float scale, timeLeft, blendOut;

        /// <summary>It still counts.</summary>
        public bool IsActive { get; internal set; } = true;
        internal float Value => timeLeft >= blendOut ? scale : Mathf.Lerp(1f, scale, timeLeft / blendOut);

        /// <summary>Ends it now, still with its blend back to normal.</summary>
        public void Stop() => timeLeft = Mathf.Min(timeLeft, blendOut);
        void IDisposable.Dispose() => Stop();
    }

    /// <summary>
    /// Several reasons for time to run slower or faster at once: the slowest slow-down and the fastest speed-up count,
    /// multiplied. Two hit stops at the same moment are therefore not slower than one.
    /// </summary>
    public class TimeScaleStack
    {
        readonly List<TimeScaleSource> sources = new List<TimeScaleSource>();

        /// <summary>The speed of time now; 1 is normal.</summary>
        public float Value { get; private set; } = 1f;
        /// <summary>The reasons that count now.</summary>
        public int Count => sources.Count;

        /// <summary>Adds a reason.</summary>
        /// <param name="scale">Speed of time; 0 stands still.</param>
        /// <param name="seconds">How long; infinity until it is stopped.</param>
        /// <param name="blendOut">Seconds at the end in which time goes back to normal.</param>
        public TimeScaleSource Add(float scale, float seconds = float.PositiveInfinity, float blendOut = 0f)
        {
            var source = new TimeScaleSource { scale = Mathf.Max(0f, scale), timeLeft = seconds, blendOut = Mathf.Clamp(blendOut, 0f, seconds) };
            sources.Add(source);
            return source;
        }

        /// <summary>Lets the reasons run out and works out the new value.</summary>
        public void Advance(float dt)
        {
            float slowest = 1f, fastest = 1f;
            for (int i = sources.Count - 1; i >= 0; i--)
            {
                var source = sources[i];
                if (source.timeLeft <= 0f) { source.IsActive = false; sources.RemoveAt(i); continue; }
                float value = source.Value;
                slowest = Mathf.Min(slowest, value);
                fastest = Mathf.Max(fastest, value);
                source.timeLeft -= dt;
            }
            Value = slowest * fastest;
        }
    }
}

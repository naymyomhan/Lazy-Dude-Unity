using System;
using System.Collections.Generic;
using UnityEngine;

namespace LazyDude
{
    /// <summary>
    /// The time of one character. Slow it down for a hit stop, and its animation, movement, effects and timers slow
    /// down with it, while the rest of the world goes on. The parts of the package follow it by themselves; your own
    /// code uses <see cref="DeltaTime"/> and <see cref="Now"/> instead of those of Unity's Time.
    /// </summary>
    [DisallowMultipleComponent, DefaultExecutionOrder(-1000), AddComponentMenu("LazyDude/Actor Clock")]
    public class ActorClock : MonoBehaviour
    {
        readonly TimeScaleStack stack = new TimeScaleStack();
        readonly Dictionary<ParticleSystem, float> particles = new Dictionary<ParticleSystem, float>();
        int keepNormal;

        /// <summary>Speed of the character's time in this frame; 1 is normal.</summary>
        public float Scale { get; private set; } = 1f;
        /// <summary>Seconds that this frame lasts for the character.</summary>
        public float DeltaTime { get; private set; }
        /// <summary>Seconds that the character has lived through; for timers of its own.</summary>
        public float Now { get; private set; }
        /// <summary>The speed changed.</summary>
        public event Action<float> ScaleChanged;

        /// <summary>Slows the character down, or speeds it up, from the next frame on.</summary>
        /// <inheritdoc cref="TimeScaleStack.Add"/>
        public TimeScaleSource Slow(float scale, float seconds = float.PositiveInfinity, float blendOut = 0f) => stack.Add(scale, seconds, blendOut);

        /// <summary>
        /// While this is asked for, the slow motion of <see cref="WorldClock"/> does not touch the character. In a pause, or
        /// when the world stands still, it stands still too. Every true needs a false later.
        /// </summary>
        public void KeepNormalSpeed(bool keep) => keepNormal += keep ? 1 : -1;

        /// <summary>The clock of the object or its nearest parent; null when there is none.</summary>
        public static ActorClock Of(Component component) => component.GetComponentInParent<ActorClock>(true);

        void OnEnable() => DeltaTime = Time.deltaTime * Scale;

        void Update()
        {
            stack.Advance(Time.deltaTime);
            float scale = stack.Value;
            if (keepNormal > 0) scale /= WorldClock.FrameScale;
            DeltaTime = Time.deltaTime * scale;
            Now += DeltaTime;
            if (scale == Scale) return;
            Scale = scale;
            ScaleParticles();
            ScaleChanged?.Invoke(scale);
        }

        void OnDisable()
        {
            if (Scale == 1f) return;
            Scale = 1f;
            ScaleParticles();
            ScaleChanged?.Invoke(1f);
        }

        void ScaleParticles()
        {
            foreach (var system in GetComponentsInChildren<ParticleSystem>(true)) particles.TryAdd(system, system.main.simulationSpeed);
            foreach (var pair in particles)
            {
                if (!pair.Key) continue;
                var main = pair.Key.main;
                main.simulationSpeed = pair.Value * Scale;
            }
            if (Scale == 1f) particles.Clear();
        }
    }

    /// <summary>Asks a clock that may not be there.</summary>
    public static class ActorClockExtensions
    {
        /// <summary>Seconds that this frame lasts; those of the world without a clock.</summary>
        public static float Delta(this ActorClock clock) => clock ? clock.DeltaTime : Time.deltaTime;
    }
}

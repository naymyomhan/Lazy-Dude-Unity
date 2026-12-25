using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace LazyDude
{
    /// <summary>
    /// Slow motion and pause for the whole game. It owns <see cref="Time.timeScale"/>, so that a pause, a slow motion and
    /// a cheat do not overwrite each other: do not set it elsewhere.
    /// </summary>
    [DefaultExecutionOrder(-2000), AddComponentMenu("")]
    [NoAutoStaticsCleanup]
    public class WorldClock : MonoBehaviour
    {
        static WorldClock instance;
        static float normalStep;

        readonly TimeScaleStack stack = new TimeScaleStack();
        bool paused;

        /// <summary>Speed of the world without pause; 1 is normal.</summary>
        public static float Scale => instance ? instance.stack.Value : 1f;

        /// <summary>Everything that follows game time stands still.</summary>
        public static bool Paused
        {
            get => instance && instance.paused;
            set { if (value != Paused) { Instance.paused = value; Instance.Apply(); } }
        }

        /// <summary>Slows the world down, or speeds it up, from the next frame on. The seconds are real ones, but stand still in a pause.</summary>
        /// <inheritdoc cref="TimeScaleStack.Add"/>
        public static TimeScaleSource Slow(float scale, float seconds = float.PositiveInfinity, float blendOut = 0f) => Instance.stack.Add(scale, seconds, blendOut);

        static WorldClock Instance
        {
            get
            {
                if (instance) return instance;
                var holder = new GameObject("World Clock") { hideFlags = HideFlags.HideInHierarchy };
                DontDestroyOnLoad(holder);
                normalStep = Time.fixedDeltaTime;
                return instance = holder.AddComponent<WorldClock>();
            }
        }

        void Update()
        {
            if (!paused) stack.Advance(Time.unscaledDeltaTime);
            Apply();
        }

        void Apply()
        {
            Time.timeScale = paused ? 0f : stack.Value;
            // Physics steps as often per real second as before, or moving bodies would stutter in slow motion.
            Time.fixedDeltaTime = normalStep * Mathf.Clamp(stack.Value, 0.05f, 1f);
        }

        void OnDestroy() => (Time.timeScale, Time.fixedDeltaTime) = (1f, normalStep);
    }
}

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
        float frameScale = 1f;
        int frame = -1;

        /// <summary>Speed of the world without pause; 1 is normal.</summary>
        public static float Scale => instance ? instance.stack.Value : 1f;

        /// <summary>
        /// The speed that <see cref="Time.deltaTime"/> of this frame was made with. Unity uses a new time scale from the next
        /// frame on, so in the frame of a change this is not yet <see cref="Scale"/>. It keeps its value while time stands still.
        /// </summary>
        internal static float FrameScale
        {
            get
            {
                if (!instance) return 1f;
                instance.BeginFrame();
                return instance.frameScale;
            }
        }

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
            BeginFrame();
            if (!paused) stack.Advance(Time.unscaledDeltaTime);
            Apply();
        }

        /// <summary>Notes the time scale that the frame started with, before anything changes it.</summary>
        void BeginFrame()
        {
            if (frame == Time.frameCount) return;
            frame = Time.frameCount;
            if (Time.timeScale > 0f) frameScale = Time.timeScale;
        }

        void Apply()
        {
            BeginFrame();
            Time.timeScale = paused ? 0f : stack.Value;
            // Physics steps as often per real second as before, or moving bodies would stutter in slow motion.
            Time.fixedDeltaTime = normalStep * Mathf.Clamp(stack.Value, 0.05f, 1f);
        }

        void OnDestroy() => (Time.timeScale, Time.fixedDeltaTime) = (1f, normalStep);
    }
}

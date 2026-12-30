using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
#if LAZYDUDE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace LazyDude.Gameplay
{
    /// <summary>
    /// Lets the gamepad of a player tremble, for example when a blow lands. Sits on the character that he plays. Nothing goes
    /// on trembling when the game is paused, loses the focus or ends. Needs the Input System package; without it nothing
    /// trembles.
    /// </summary>
    [NoAutoStaticsCleanup]
    [DisallowMultipleComponent, AddComponentMenu("LazyDude/Rumble")]
    public class Rumble : MonoBehaviour
    {
        struct Tremor { public float low, high, left; }

        static readonly List<Rumble> all = new List<Rumble>();
        /// <summary>Those of every character that is there.</summary>
        public static IReadOnlyList<Rumble> All => all;

        readonly List<Tremor> tremors = new List<Tremor>();
        float scale = 1f;

        /// <summary>Makes all of it stronger or weaker. 0 turns it off, also what trembles now: for players who do not want it, and while one plays without a gamepad.</summary>
        public float Scale { get => scale; set { if (scale == value) return; scale = value; Drive(); } }
        /// <summary>How fast the heavy motor turns now, 0 to 1. It is felt as a thud.</summary>
        public float Low { get; private set; }
        /// <summary>How fast the light motor turns now, 0 to 1. It is felt as a buzz.</summary>
        public float High { get; private set; }

        void OnEnable() => all.Add(this);
        void OnDisable() { all.Remove(this); Stop(); }
        void OnApplicationPause(bool paused) { if (paused) Stop(); }
        void OnApplicationFocus(bool focused) { if (!focused) Stop(); }

        /// <summary>Lets the gamepad tremble. Several at the same time do not add up: each motor turns as fast as the strongest wants.</summary>
        /// <param name="low">The heavy motor, 0 to 1.</param>
        /// <param name="high">The light motor, 0 to 1.</param>
        /// <param name="seconds">How long. Motors need a moment to get going: less than 0.05 is hardly felt.</param>
        public void Tremble(float low, float high, float seconds)
        {
            if (!isActiveAndEnabled || seconds <= 0f || low <= 0f && high <= 0f) return;
            tremors.Add(new Tremor { low = low, high = high, left = seconds });
            Drive();
        }

        /// <summary>Stands still at once.</summary>
        public void Stop() { tremors.Clear(); Drive(); }

        void Update() => Go(Time.deltaTime);

        internal void Go(float dt)
        {
            if (tremors.Count == 0) return;
            if (Time.timeScale == 0f) { Stop(); return; }   // the game is paused
            for (int i = tremors.Count - 1; i >= 0; i--)
            {
                var tremor = tremors[i];
                tremor.left -= dt;
                if (tremor.left <= 0f) tremors.RemoveAt(i); else tremors[i] = tremor;
            }
            Drive();
        }

        void Drive()
        {
            float low = 0f, high = 0f;
            foreach (var tremor in tremors) (low, high) = (Mathf.Max(low, tremor.low), Mathf.Max(high, tremor.high));
            (low, high) = (Mathf.Clamp01(low * scale), Mathf.Clamp01(high * scale));
            if (low == Low && high == High) return;
            (Low, High) = (low, high);
            Send();
        }

#if LAZYDUDE_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
        Gamepad pad;

        // He can take another gamepad in the middle of it.
        void Send()
        {
            var now = Gamepad.current;
            if (pad != null && pad != now && pad.added) pad.SetMotorSpeeds(0f, 0f);
            pad = now;
            pad?.SetMotorSpeeds(Low, High);
        }
#else
        void Send() { }
#endif
    }
}

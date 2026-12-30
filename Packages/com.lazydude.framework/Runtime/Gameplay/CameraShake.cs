using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace LazyDude.Gameplay
{
    /// <summary>
    /// Shakes the picture of the camera it sits next to, for example when a blow lands. The camera only turns, so it never
    /// gets into a wall, and it is turned back before the next frame begins: whatever asks it for its direction in an Update
    /// gets the one without the shake. Scripts that place the camera do it in LateUpdate, before the order 75; what is drawn
    /// over the picture, such as a mark on a target, comes after it and shakes along.
    /// </summary>
    [DefaultExecutionOrder(75)]
    [NoAutoStaticsCleanup]
    [DisallowMultipleComponent, AddComponentMenu("LazyDude/Camera Shake")]
    public class CameraShake : MonoBehaviour
    {
        struct Swing
        {
            public float degrees, seconds, frequency, age, heading;

            // The first swing goes all the way; from there it dies away.
            float Rise => Mathf.Min(0.25f / frequency, seconds / 2f);
            /// <summary>Degrees it can still reach.</summary>
            public float Left => age <= Rise ? degrees : degrees * Mathf.Pow(Mathf.Clamp01((seconds - age) / (seconds - Rise)), 2f);
            /// <summary>Degrees up and sideways now. Its line turns while it swings, or it would look like a pendulum.</summary>
            public Vector2 Offset
            {
                get
                {
                    float line = heading + Mathf.PI * age / seconds;
                    return new Vector2(Mathf.Cos(line), Mathf.Sin(line)) * (Left * Mathf.Sin(Mathf.PI / 2f * age / Rise));
                }
            }
        }

        static readonly List<CameraShake> all = new List<CameraShake>();
        /// <summary>Those of every camera that is on.</summary>
        public static IReadOnlyList<CameraShake> All => all;

        readonly List<Swing> swings = new List<Swing>();
        Quaternion still, shaken;
        bool turned;

        /// <summary>The character whose player looks through this camera. It feels the cues that are meant for its eyes.</summary>
        public GameObject Owner { get; set; }
        /// <summary>Makes every shake stronger or weaker; 0 turns them off. Not everybody can bear them, so let the player choose.</summary>
        public float Scale { get; set; } = 1f;
        /// <summary>Degrees the picture is never turned beyond, however many shakes there are.</summary>
        public float Limit { get; set; } = 1f;
        /// <summary>Degrees the picture is turned by now.</summary>
        public float Angle { get; private set; }

        void Awake() => gameObject.AddComponent<CameraShakeReturn>().shake = this;

        void OnEnable() => all.Add(this);

        void OnDisable()
        {
            all.Remove(this);
            swings.Clear();
            TurnBack();
        }

        /// <summary>
        /// Shakes the picture. Several at the same time do not add up: together they reach as far as the strongest of them,
        /// so a blow into a crowd is still one blow.
        /// </summary>
        /// <param name="degrees">How far the first swing goes. 0.1 is just felt, 1 is a lot.</param>
        /// <param name="seconds">Until the picture stands still.</param>
        /// <param name="frequency">Swings per second: 12 for a blow, less for something huge.</param>
        public void Shake(float degrees, float seconds, float frequency = 12f)
        {
            if (!isActiveAndEnabled || degrees <= 0f || seconds <= 0f || frequency <= 0f) return;
            // What begins in the same frame is one shake, the strongest of them. Side by side they would swing against each other and get weaker.
            if (swings.Count > 0 && swings[^1] is { age: 0f } last)
            {
                if (degrees > last.degrees) (last.degrees, last.frequency) = (degrees, frequency);
                last.seconds = Mathf.Max(last.seconds, seconds);
                swings[^1] = last;
                return;
            }
            swings.Add(new Swing { degrees = degrees, seconds = seconds, frequency = frequency, heading = Random.Range(0f, 2f * Mathf.PI) });
        }

        void LateUpdate() => Turn(Time.deltaTime);

        internal void Turn(float dt)
        {
            TurnBack();
            Vector2 offset = Vector2.zero;
            float strongest = 0f;
            for (int i = swings.Count - 1; i >= 0; i--)
            {
                var swing = swings[i];
                swing.age += dt;
                if (swing.age >= swing.seconds) { swings.RemoveAt(i); continue; }
                swings[i] = swing;
                offset += swing.Offset;
                strongest = Mathf.Max(strongest, swing.Left);
            }
            offset = Vector2.ClampMagnitude(Vector2.ClampMagnitude(offset, strongest) * Scale, Limit);
            Angle = offset.magnitude;
            if (Angle < 1e-4f) return;
            still = transform.localRotation;
            transform.localRotation = still * Quaternion.Euler(offset.x, offset.y, 0f);
            shaken = transform.localRotation;
            turned = true;
        }

        internal void TurnBack()
        {
            Angle = 0f;
            if (!turned) return;
            turned = false;
            // Whoever turned the camera since then knows where it has to look.
            if (transform.localRotation.Equals(shaken)) transform.localRotation = still;
        }
    }
}

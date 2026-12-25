using System;
using UnityEngine;

namespace LazyDude.Animation
{
    /// <summary>How a character climbs from rung to rung.</summary>
    [Serializable] public class LimbGait
    {
        /// <summary>What one limb does.</summary>
        [Serializable] public struct Step
        {
            /// <summary>The limb.</summary>
            public Limb limb;
            /// <summary>Metres to the right of the middle of the rung.</summary>
            [Tooltip("Metres to the right of the middle of the rung.")] public float side;
            /// <summary>Height of the hold above the character's feet, in the middle between two steps.</summary>
            [Tooltip("Metres above the character's feet, in the middle between two steps.")] public float reach;
            /// <summary>When it steps: 0 to 1 of a round. Limbs with the same number step together.</summary>
            [Range(0f, 1f), Tooltip("When it steps, as a share of a round. Limbs with the same number step together.")] public float phase;
        }

        /// <summary>Share of a round that a limb is on its way; the rest of the time it holds.</summary>
        [Range(0.05f, 0.5f), Tooltip("Share of a round that a limb is on its way. The rest of the time it holds.")] public float swing = 0.4f;
        /// <summary>How far a limb leaves the rungs on its way, in metres.</summary>
        [Min(0f), Tooltip("How far a limb leaves the rungs on its way, in metres.")] public float lift = 0.08f;
        /// <summary>The limbs. Left hand and right foot step together, then the other two.</summary>
        public Step[] steps =
        {
            new Step { limb = Limb.LeftHand, side = -0.18f, reach = 1.5f, phase = 0f }, new Step { limb = Limb.RightFoot, side = 0.12f, reach = 0.2f, phase = 0f },
            new Step { limb = Limb.RightHand, side = 0.18f, reach = 1.5f, phase = 0.5f }, new Step { limb = Limb.LeftFoot, side = -0.12f, reach = 0.2f, phase = 0.5f },
        };
    }

    /// <summary>
    /// Climbs hand over hand with a <see cref="LimbIK"/>. The limbs step by the height that was climbed and not by time, so
    /// they stop with the character, go back with it, and never slide on a rung.
    /// </summary>
    public sealed class LimbStepper
    {
        readonly LimbIK ik;
        readonly LimbGait gait;
        readonly LimbHold[] holds;
        readonly bool[] stands;
        Transform rail;
        float spacing;
        int rungs;

        /// <summary>A limb came to rest on a rung, for example for a sound.</summary>
        public event Action<Limb> Landed;
        /// <summary>It holds on to rungs.</summary>
        public bool IsActive => rail;

        /// <summary>Makes the limbs of a character climb.</summary>
        public LimbStepper(LimbIK ik, LimbGait gait) => (this.ik, this.gait, holds, stands) = (ik, gait, new LimbHold[gait.steps.Length], new bool[gait.steps.Length]);

        /// <summary>Takes hold of the rungs.</summary>
        /// <param name="rail">Middle of the lowest rung. Up is the way up, forward where the climber looks.</param>
        /// <param name="spacing">Metres from rung to rung.</param>
        /// <param name="rungs">How many there are.</param>
        /// <param name="height">Height of the climber's feet above the lowest rung.</param>
        /// <param name="blendIn">Seconds until the limbs are there.</param>
        public void Begin(Transform rail, float spacing, int rungs, float height, float blendIn = 0.2f)
        {
            (this.rail, this.spacing, this.rungs) = (rail, Mathf.Max(spacing, 0.05f), Mathf.Max(rungs, 1));
            for (int i = 0; i < holds.Length; i++)
            {
                holds[i] = ik.Hold(gait.steps[i].limb, Target(gait.steps[i], height, out float way), blendIn);
                stands[i] = Rests(way);
            }
        }

        /// <summary>Moves the limbs to where they belong at a height. Call it in every frame.</summary>
        public void Climb(float height)
        {
            if (!rail) return;
            for (int i = 0; i < holds.Length; i++)
            {
                holds[i].Target = Target(gait.steps[i], height, out float way);
                bool lands = Rests(way);
                if (lands && !stands[i]) Landed?.Invoke(gait.steps[i].limb);
                stands[i] = lands;
            }
        }

        /// <summary>Lets go of all rungs.</summary>
        public void End(float blendOut = 0.2f)
        {
            rail = null;
            foreach (var hold in holds) hold?.Release(blendOut);
        }

        // Upwards a limb ends its way, downwards it is back at the start of it.
        static bool Rests(float way) => way >= 1f || way <= 0f;

        LimbTarget Target(in LimbGait.Step step, float height, out float way)
        {
            float up = Height(step.reach, step.phase, gait.swing, spacing, rungs, height, out way);
            bool hand = step.limb == Limb.LeftHand || step.limb == Limb.RightHand;
            // Fingers up and the back of the hand to the climber; toes forward.
            return new LimbTarget(rail, new Vector3(step.side, up, -gait.lift * Mathf.Sin(way * Mathf.PI)), hand ? Quaternion.LookRotation(Vector3.up, Vector3.back) : Quaternion.identity);
        }

        /// <summary>Where a limb is along the rail. It only depends on the height, so the way back is the same.</summary>
        /// <param name="reach">Height of the hold above the feet in the middle between two steps.</param>
        /// <param name="phase">When the limb steps, as a share of a round.</param>
        /// <param name="swing">Share of a round that the way takes.</param>
        /// <param name="spacing">Metres from rung to rung.</param>
        /// <param name="rungs">How many there are.</param>
        /// <param name="height">Height of the feet above the lowest rung.</param>
        /// <param name="way">How much of its way to the next rung is behind it; 1 while it holds.</param>
        internal static float Height(float reach, float phase, float swing, float spacing, int rungs, float height, out float way)
        {
            // In one round every limb climbs two rungs, so left and right take turns on them.
            float round = 2f * spacing, rounds = height / round - phase;
            int full = Mathf.FloorToInt(rounds);
            float share = rounds - full;
            // The hold that is just above the reach when the limb gets there, and just below when it leaves.
            int first = Mathf.RoundToInt((round * (0.5f + swing * 0.5f + phase) + reach) / spacing);
            int next = first + 2 * full, last = next - 2;
            way = last == next || Rung(last) == Rung(next) ? 1f : Mathf.Clamp01(share / swing);
            return Mathf.Lerp(Rung(last), Rung(next), Mathf.SmoothStep(0f, 1f, way)) * spacing;

            int Rung(int index) => Mathf.Clamp(index, 0, rungs - 1);
        }
    }
}

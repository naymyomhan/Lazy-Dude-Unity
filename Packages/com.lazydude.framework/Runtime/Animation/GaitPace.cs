using UnityEngine;

namespace LazyDude.Animation
{
    /// <summary>
    /// Lets a character walk slower than its slowest walking clip. A blend tree alone would mix that clip with standing: the
    /// feet no longer leave the ground and drag along. With this the clip plays as slowly as the character walks, and standing
    /// is mixed in only while it starts and stops. At the speed of the clip and above nothing changes.
    /// <para>Give <see cref="Speed"/> to the parameter of the blend tree and both values to <see cref="SyncGroupPlayer.Tick"/>.</para>
    /// </summary>
    public class GaitPace
    {
        float settled;

        /// <summary>What the blend tree has to show, m/s.</summary>
        public float Speed { get; private set; }
        /// <summary>How fast its clips have to play: 1 as they are, less for a slower walk.</summary>
        public float Rate { get; private set; } = 1f;

        /// <summary>Call once per frame.</summary>
        /// <param name="speed">m/s that the character shows now.</param>
        /// <param name="goal">m/s that it wants to walk at; 0 when it wants to stand.</param>
        /// <param name="slowestWalk">m/s of the slowest walking clip, see <see cref="SyncGroupPlayer.SlowestWalk"/>.</param>
        /// <param name="step">m/s that <paramref name="speed"/> may change by in this frame, so that both change together.</param>
        public void Tick(float speed, float goal, float slowestWalk, float step)
        {
            // While it stops it keeps the pace it had, and from standing it starts with the new one.
            if (goal > 0f) settled = speed > 0f && settled > 0f ? Mathf.MoveTowards(settled, goal, step) : goal;
            float pace = Mathf.Max(speed, settled);
            Rate = pace > 0f && slowestWalk > 0f ? Mathf.Min(1f, pace / slowestWalk) : 1f;
            Speed = speed / Rate;
        }
    }
}

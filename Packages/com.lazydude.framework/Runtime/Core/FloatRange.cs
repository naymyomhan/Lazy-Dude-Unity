using System;
using UnityEngine;

namespace LazyDude
{
    /// <summary>Two numbers and everything between them; for values that are drawn anew each time, such as 1 to 2 seconds.</summary>
    [Serializable] public struct FloatRange
    {
        /// <summary>The smallest.</summary>
        public float min;
        /// <summary>The largest.</summary>
        public float max;

        /// <summary>From one number to another.</summary>
        public FloatRange(float min, float max) => (this.min, this.max) = (min, max);

        /// <summary>One of them, by luck.</summary>
        public float Random() => max > min ? UnityEngine.Random.Range(min, max) : min;
        /// <summary>The first is not larger than the second.</summary>
        public bool IsSound => min <= max;
        /// <summary>As "1 to 2", or only "1" when both are the same.</summary>
        public override string ToString() => Mathf.Approximately(min, max) ? $"{min:0.##}" : $"{min:0.##} to {max:0.##}";
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

namespace LazyDude.AI
{
    /// <summary>How sure an AI is that somebody is there.</summary>
    public enum AwarenessLevel
    {
        /// <summary>It suspects nothing.</summary>
        Unaware,
        /// <summary>Something was there: it stops and looks.</summary>
        Suspicious,
        /// <summary>Somebody is there: it goes and looks for him.</summary>
        Search,
        /// <summary>It knows who and where he is.</summary>
        Alert,
    }

    /// <summary>
    /// How an AI becomes sure of somebody. Every sense fills a meter from 0 to 1 for each target, sight the faster the
    /// closer he is; only a full meter means that it knows him. Switched off, whoever is noticed is known at once.
    /// </summary>
    [Serializable] public class AwarenessSettings
    {
        /// <summary>It becomes sure little by little.</summary>
        [Tooltip("Becomes sure of somebody little by little, by a meter from 0 to 1. Off: whoever it notices is known at once.")]
        public bool gradual;
        /// <summary>From here on it is suspicious.</summary>
        [Tooltip("From here on the meter means Suspicious: it stops and looks.")]
        [Range(0f, 1f)] public float suspicious = 0.3f;
        /// <summary>From here on it searches.</summary>
        [Tooltip("From here on the meter means Search: it goes and looks. At 1 it is Alert.")]
        [Range(0f, 1f)] public float search = 0.7f;
        /// <summary>Seconds without noticing anything before the meter falls.</summary>
        [Tooltip("Seconds in which it notices nothing before the meter begins to fall.")]
        [Min(0f)] public float hold = 2f;
        /// <summary>What the meter loses in a second.</summary>
        [Tooltip("What the meter loses in a second after that.")]
        [Min(0f)] public float drain = 0.2f;
        /// <summary>How long it stays on its guard after it lost somebody it was sure of.</summary>
        [Tooltip("Seconds for which it stays on its guard after it lost somebody it was sure of.")]
        [Min(0f)] public float onGuardTime = 30f;
        /// <summary>How much faster the meter fills in that time.</summary>
        [Tooltip("So many times faster the meter fills while it is on its guard.")]
        [Min(1f)] public float onGuardPace = 2f;

        /// <summary>What a meter means.</summary>
        public AwarenessLevel LevelAt(float awareness) => awareness >= 1f ? AwarenessLevel.Alert : awareness >= search ? AwarenessLevel.Search
            : awareness >= suspicious ? AwarenessLevel.Suspicious : AwarenessLevel.Unaware;

        /// <summary>Adds one sentence per setting that makes no sense.</summary>
        public void Validate(List<string> problems)
        {
            if (!gradual) return;
            if (suspicious <= 0f) problems.Add("Awareness: Suspicious is 0, so it is suspicious of everybody at once. Set it higher.");
            if (search < suspicious) problems.Add("Awareness: Search is smaller than Suspicious, so it is never only suspicious.");
            if (drain <= 0f) problems.Add("Awareness: Drain is 0, so it never calms down again.");
        }
    }
}

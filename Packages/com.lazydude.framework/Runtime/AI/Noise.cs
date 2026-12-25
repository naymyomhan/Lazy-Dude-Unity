using System;
using LazyDude.Tags;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace LazyDude.AI
{
    /// <summary>A sound that an AI can hear. It has nothing to do with what the player hears.</summary>
    [NoAutoStaticsCleanup]
    public readonly struct Noise
    {
        /// <summary>Where it comes from.</summary>
        public readonly Vector3 Position;
        /// <summary>How far it is heard by ears of normal strength.</summary>
        public readonly float Radius;
        /// <summary>Who made it; null for a stone that was thrown.</summary>
        public readonly PerceptionTarget Source;
        /// <summary>What kind of sound it is.</summary>
        public readonly GameplayTag Tag;

        internal static event Action<Noise> Made;

        Noise(Vector3 position, float radius, PerceptionTarget source, GameplayTag tag) => (Position, Radius, Source, Tag) = (position, radius, source, tag);

        /// <summary>Makes a noise.</summary>
        public static void Make(Vector3 position, float radius, PerceptionTarget source = null, GameplayTag tag = default)
            => Made?.Invoke(new Noise(position, radius, source, tag));
    }
}

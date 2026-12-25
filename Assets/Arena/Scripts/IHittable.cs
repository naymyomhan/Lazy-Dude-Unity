using LazyDude.Abilities;
using UnityEngine;

namespace LazyDude.Samples
{
    /// <summary>One blow of a blade.</summary>
    public struct Blow
    {
        public Fighter attacker;
        public GameplayEffect effect;
        public float damage;
        public Vector3 point;
        /// <summary>Push in N·s.</summary>
        public Vector3 impulse;
        public bool knocksDown;
    }

    /// <summary>Something a blade can hit.</summary>
    public interface IHittable
    {
        /// <summary>Takes the blow. False when it went through, for example during a dodge.</summary>
        bool TakeHit(in Blow blow);
    }
}

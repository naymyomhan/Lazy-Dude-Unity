using System;
using UnityEngine;

namespace LazyDude
{
    /// <summary>Tells the pool of <see cref="OneShot"/> that an object has played to its end.</summary>
    [AddComponentMenu("")]
    class OneShotReturn : MonoBehaviour
    {
        public Action Stopped;
        AudioSource source;

        void Awake() => TryGetComponent(out source);
        void OnParticleSystemStopped() => Stopped?.Invoke();
        // A paused game pauses the sound too; it has not ended then.
        void LateUpdate() { if (source && !source.isPlaying && !AudioListener.pause) Stopped?.Invoke(); }
    }
}

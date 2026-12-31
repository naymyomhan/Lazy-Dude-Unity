using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Pool;

namespace LazyDude
{
    /// <summary>
    /// Plays effects and sounds that start, run and are gone. The objects are kept and used again, so a fight does not
    /// create garbage.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class OneShot
    {
        static readonly Dictionary<ParticleSystem, ObjectPool<ParticleSystem>> effects = new Dictionary<ParticleSystem, ObjectPool<ParticleSystem>>();
        static readonly Dictionary<float, AnimationCurve> rolloffs = new Dictionary<float, AnimationCurve>();
        static ObjectPool<AudioSource> sources;

        // Static fields outlive Play Mode when the domain is not reloaded.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { effects.Clear(); sources = null; }

        /// <summary>Plays a particle effect once. A looping effect plays until it is told to stop.</summary>
        /// <param name="parent">It moves with this object; null leaves it where it is.</param>
        public static ParticleSystem Play(ParticleSystem prefab, Vector3 position, Quaternion rotation, Transform parent = null)
        {
            if (!prefab) return null;
            if (!effects.TryGetValue(prefab, out var pool)) effects.Add(prefab, pool = new ObjectPool<ParticleSystem>(() => Create(prefab)));
            ParticleSystem effect;
            // One that was attached to something is destroyed together with it.
            do effect = pool.Get(); while (!effect);
            effect.transform.SetParent(parent, false);
            effect.transform.localScale = prefab.transform.localScale;   // it may have been stretched, or left something of another size
            effect.transform.SetPositionAndRotation(position, rotation);
            effect.gameObject.SetActive(true);
            effect.Play(true);
            return effect;
        }

        /// <summary>Lets an effect of <see cref="Play(ParticleSystem, Vector3, Quaternion, Transform)"/> fade out; it stays where it is.</summary>
        public static void Stop(ParticleSystem effect)
        {
            if (!effect) return;
            effect.transform.SetParent(null, true);
            effect.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        static ParticleSystem Create(ParticleSystem prefab)
        {
            var effect = UnityEngine.Object.Instantiate(prefab);
            effect.name = prefab.name;
            var main = effect.main;
            main.playOnAwake = false;
            main.stopAction = ParticleSystemStopAction.Callback;
            effect.gameObject.AddComponent<OneShotReturn>().Stopped = () => Return(prefab, effect);
            return effect;
        }

        static void Return(ParticleSystem prefab, ParticleSystem effect)
        {
            effect.gameObject.SetActive(false);
            if (effects.TryGetValue(prefab, out var pool)) pool.Release(effect);
        }

        /// <summary>Plays a clip once at a place.</summary>
        public static AudioSource Play(AudioClip clip, Vector3 position, float volume = 1f, float pitch = 1f, AudioMixerGroup output = null, float maxDistance = 40f)
        {
            if (!clip) return null;
            sources ??= new ObjectPool<AudioSource>(CreateSource);
            AudioSource source;
            do source = sources.Get(); while (!source);
            source.transform.position = position;
            source.gameObject.SetActive(true);
            (source.clip, source.volume, source.pitch, source.outputAudioMixerGroup, source.maxDistance) = (clip, volume, pitch, output, maxDistance);
            source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, Rolloff(maxDistance));
            source.Play();
            return source;
        }

        // Half as loud at twice the distance, as in nature, but fading to silence at the largest distance, where Unity's
        // own curve would stay at its last loudness.
        static AnimationCurve Rolloff(float maxDistance)
        {
            if (rolloffs.TryGetValue(maxDistance, out var curve)) return curve;
            curve = new AnimationCurve();
            const int keys = 24;
            for (int i = 0; i <= keys; i++)
            {
                float distance = Mathf.Pow(maxDistance, (float)i / keys), share = distance / maxDistance;
                curve.AddKey(new Keyframe(share, (1f - share * share) / distance));
            }
            for (int i = 0; i < curve.length; i++) curve.SmoothTangents(i, 0f);
            return rolloffs[maxDistance] = curve;
        }

        static AudioSource CreateSource()
        {
            var source = new GameObject("One Shot Sound").AddComponent<AudioSource>();
            UnityEngine.Object.DontDestroyOnLoad(source.gameObject);   // a sound goes on while a scene loads
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Custom;
            source.gameObject.AddComponent<OneShotReturn>().Stopped = () => { source.gameObject.SetActive(false); sources?.Release(source); };
            return source;
        }
    }

    /// <summary>One of several clips, played a little differently each time.</summary>
    [Serializable] public class OneShotSound
    {
        /// <summary>One of these is played.</summary>
        public AudioClip[] clips = Array.Empty<AudioClip>();
        /// <summary>Loudness.</summary>
        [Range(0f, 1f)] public float volume = 1f;
        /// <summary>Largest random change of the pitch; 0.05 is up to 5 % higher or lower.</summary>
        [Range(0f, 0.5f), Tooltip("Largest random change of the pitch, so repeats sound less alike.")]
        public float pitchVariation;
        /// <summary>Metres until it can no longer be heard.</summary>
        [Min(1f)] public float maxDistance = 40f;
        /// <summary>Mixer group; none plays it directly.</summary>
        public AudioMixerGroup output;

        /// <summary>Plays one of the clips.</summary>
        public AudioSource Play(Vector3 position) => clips.Length == 0 ? null
            : OneShot.Play(clips[UnityEngine.Random.Range(0, clips.Length)], position, volume, 1f + UnityEngine.Random.Range(-pitchVariation, pitchVariation), output, maxDistance);
    }
}

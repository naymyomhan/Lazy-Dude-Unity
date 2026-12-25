using UnityEngine;

namespace LazyDude.Samples
{
    /// <summary>Lets a light flicker like a fire.</summary>
    [RequireComponent(typeof(Light))]
    public class ArenaFlicker : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f)] float amount = 0.3f;
        [SerializeField, Min(0f)] float speed = 5f;

        Light source;
        float intensity, seed;

        void Awake()
        {
            source = GetComponent<Light>();
            intensity = source.intensity;
            seed = transform.position.x * 7.3f;
        }

        void Update() => source.intensity = intensity * (1f - amount * Mathf.PerlinNoise(Time.time * speed, seed));
    }
}

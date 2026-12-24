using LazyDude.Tags;
using UnityEngine;

namespace LazyDude.Gameplay
{
    /// <summary>Says what an object and everything below it is made of, whatever its physics material is. For example flesh on a character.</summary>
    [AddComponentMenu("LazyDude/Surface Override")]
    public class SurfaceOverride : MonoBehaviour
    {
        [SerializeField, TagFilter("Surface")] GameplayTag surface;

        /// <summary>What it is made of.</summary>
        public GameplayTag Surface { get => surface; set => surface = value; }
    }
}

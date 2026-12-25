using System;
using System.Collections.Generic;
using LazyDude.Tags;
using UnityEngine;

namespace LazyDude.Gameplay
{
    /// <summary>
    /// What the things of a level are made of, as gameplay tags: earth, stone, wood, flesh. A collider gets its surface
    /// from a <see cref="SurfaceOverride"/> on it or a parent, from its physics material, or, on a terrain, from the
    /// layer that covers the place most.
    /// </summary>
    [CreateAssetMenu(menuName = "LazyDude/Surface Library")]
    public class SurfaceLibrary : ScriptableObject, IValidated
    {
        /// <summary>One surface.</summary>
        [Serializable] public class Entry
        {
            /// <summary>Its tag.</summary>
            [TagFilter("Surface")] public GameplayTag tag;
            /// <summary>Physics materials made of it.</summary>
            [Tooltip("Colliders with one of these physics materials are made of it.")]
            public PhysicsMaterial[] materials = Array.Empty<PhysicsMaterial>();
            /// <summary>Terrain layers made of it.</summary>
            [Tooltip("Terrain painted with one of these layers is made of it.")]
            public TerrainLayer[] terrainLayers = Array.Empty<TerrainLayer>();
        }

        /// <summary>The surfaces.</summary>
        public Entry[] entries = Array.Empty<Entry>();
        /// <summary>The surface of everything that is not listed.</summary>
        [TagFilter("Surface"), Tooltip("The surface of everything that is not listed.")]
        public GameplayTag fallback;
        /// <summary>What a foot can stand on.</summary>
        [Tooltip("What a foot can stand on.")]
        public LayerMask groundLayers = 1;

        /// <summary>The surface of a physics material; none when it is not listed.</summary>
        public GameplayTag Find(PhysicsMaterial material)
        {
            if (material) foreach (var entry in entries) if (Array.IndexOf(entry.materials, material) >= 0) return entry.tag;
            return GameplayTag.None;
        }

        /// <summary>The surface of a terrain layer; none when it is not listed.</summary>
        public GameplayTag Find(TerrainLayer layer)
        {
            if (layer) foreach (var entry in entries) if (Array.IndexOf(entry.terrainLayers, layer) >= 0) return entry.tag;
            return GameplayTag.None;
        }

        /// <summary>What a collider is made of at a place.</summary>
        public GameplayTag At(Collider collider, Vector3 point)
        {
            if (!collider) return fallback;
            var marker = collider.GetComponentInParent<SurfaceOverride>();
            if (marker && marker.Surface.IsValid) return marker.Surface;
            var found = Find(collider.sharedMaterial);
            if (!found.IsValid && collider.TryGetComponent(out Terrain terrain)) found = Find(LayerAt(terrain, point));
            return found.IsValid ? found : fallback;
        }

        /// <summary>The ground below a place and what it is made of; false in the air.</summary>
        /// <param name="feet">Where the feet are.</param>
        /// <param name="hit">The ground.</param>
        /// <param name="surface">What it is made of.</param>
        /// <param name="reach">How far above and below the feet it is looked for.</param>
        public bool Below(Vector3 feet, out RaycastHit hit, out GameplayTag surface, float reach = 0.5f)
        {
            bool found = Physics.Raycast(feet + Vector3.up * reach, Vector3.down, out hit, reach * 2f, groundLayers, QueryTriggerInteraction.Ignore);
            surface = found ? At(hit.collider, hit.point) : GameplayTag.None;
            return found;
        }

        /// <inheritdoc/>
        public void Validate(List<string> problems)
        {
            var seen = new HashSet<UnityEngine.Object>();
            foreach (var entry in entries)
            {
                if (!entry.tag.IsValid) problems.Add("Choose the tag of every surface.");
                foreach (var material in entry.materials) if (material && !seen.Add(material)) problems.Add($"{material.name} belongs to more than one surface; only the first one counts.");
                foreach (var layer in entry.terrainLayers) if (layer && !seen.Add(layer)) problems.Add($"{layer.name} belongs to more than one surface; only the first one counts.");
            }
        }

        static TerrainLayer LayerAt(Terrain terrain, Vector3 point)
        {
            var data = terrain.terrainData;
            var layers = data.terrainLayers;
            if (layers.Length == 0) return null;
            Vector3 place = point - terrain.transform.position;
            int x = Cell(place.x / data.size.x, data.alphamapWidth), y = Cell(place.z / data.size.z, data.alphamapHeight);
            var weights = data.GetAlphamaps(x, y, 1, 1);
            int most = 0;
            for (int i = 1; i < layers.Length; i++) if (weights[0, 0, i] > weights[0, 0, most]) most = i;
            return layers[most];
        }

        static int Cell(float share, int count) => Mathf.Clamp(Mathf.FloorToInt(share * count), 0, count - 1);
    }
}

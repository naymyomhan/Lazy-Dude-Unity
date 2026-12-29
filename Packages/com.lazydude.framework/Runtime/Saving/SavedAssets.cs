using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using Object = UnityEngine.Object;

[assembly: InternalsVisibleTo("LazyDude.Saving.Editor")]
[assembly: InternalsVisibleTo("LazyDude.Tests")]

namespace LazyDude.Saving
{
    /// <summary>
    /// Save games can name it: a ScriptableObject of a class with this interface, or a prefab that has a component with it on
    /// its root. The editor keeps all of them in the <see cref="SavedAssets"/> of the project.
    /// </summary>
    public interface ISavedAsset { }

    /// <summary>
    /// The assets that save games can name, such as the weapon that a character carries into the next scene. A save game is
    /// text and cannot hold an asset, only its identity, and a built game cannot find an asset by that: this list can. The
    /// identity is that of Unity, so it stays when the asset is renamed or moved. The editor fills the list by itself.
    /// </summary>
    [CreateAssetMenu(menuName = "LazyDude/Saved Assets", fileName = "SavedAssets")]
    public class SavedAssets : ScriptableObject
    {
        [Serializable] internal struct Entry
        {
            public string id;
            public Object asset;
        }

        [SerializeField] List<Entry> entries = new List<Entry>();

        Dictionary<string, Object> byId;

        internal IReadOnlyList<Entry> Entries
        {
            get => entries;
            set => (entries, byId) = (new List<Entry>(value), null);
        }

        /// <summary>The identity to write into a save game; empty when the asset is not in the list.</summary>
        /// <param name="asset">Of a prefab its root, or a component there.</param>
        public string IdOf(Object asset)
        {
            var wanted = asset is Component part ? part.gameObject : asset;
            foreach (var entry in entries) if (entry.asset == wanted) return entry.id;
            return "";
        }

        /// <summary>The asset with this identity; null when the game has it no longer.</summary>
        /// <typeparam name="T">Of a prefab the GameObject, or a component on its root.</typeparam>
        public T Find<T>(string id) where T : Object
        {
            if (byId == null)
            {
                byId = new Dictionary<string, Object>();
                foreach (var entry in entries) if (entry.asset) byId[entry.id] = entry.asset;
            }
            if (!byId.TryGetValue(id, out var asset) || !asset) return null;
            if (asset is T found) return found;
            return typeof(Component).IsAssignableFrom(typeof(T)) && asset is GameObject prefab && prefab.TryGetComponent(out T part) ? part : null;
        }

        /// <summary>
        /// Makes a new one of the prefab with this identity. Its <see cref="SavedObject"/>, if it has one, knows from which
        /// prefab it is; to remember it is up to whoever makes it.
        /// </summary>
        /// <returns>The component on its root; null when the game has the prefab no longer.</returns>
        public T Make<T>(string id, Vector3 position, Quaternion rotation) where T : Component
        {
            var prefab = Find<T>(id);
            if (!prefab) return null;
            var made = Instantiate(prefab, position, rotation);
            if (made.TryGetComponent(out SavedObject saved)) saved.Prefab = id;
            return made;
        }
    }
}

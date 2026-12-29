using LazyDude.Saving;
using UnityEngine;

namespace LazyDude.Tests
{
    /// <summary>Makes a prefab one that save games can name. It is not in the editor's part, because no prefab can have such a component.</summary>
    [AddComponentMenu("")]
    public class SavedSample : MonoBehaviour, ISavedAsset { }
}

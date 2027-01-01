using UnityEngine;

namespace LazyDude.AI
{
    /// <summary>
    /// A box to hide in, for everything in the level that cannot say itself where it hides: a haystack, a bush, the dark under a
    /// bridge. It has no collider, so nothing bumps into it and no ray hits it.
    /// </summary>
    [AddComponentMenu("LazyDude/Concealment")]
    public class Concealment : MonoBehaviour, IHidingPlace
    {
        // Feet may be so far below the box, in metres, because the ground is not as flat as its bottom.
        const float Uneven = 0.25f;

        [Tooltip("Width, height and depth in metres. The box stands on the position of this object and turns with it; its scale does not count.")]
        [SerializeField] Vector3 size = new Vector3(3f, 1.5f, 3f);
        [Tooltip("How much there is to hide in: 1 is thick, less is thin.")]
        [SerializeField, Range(0f, 1f)] float amount = 1f;

        /// <summary>Width, height and depth in metres. The box stands on the position of this object.</summary>
        public Vector3 Size { get => size; set => size = Vector3.Max(value, Vector3.zero); }
        /// <summary>How much there is to hide in, from 0 to 1.</summary>
        public float Amount { get => amount; set => amount = Mathf.Clamp01(value); }

        /// <inheritdoc/>
        public float Around(Vector3 feet)
        {
            Vector3 inside = Quaternion.Inverse(transform.rotation) * (feet - transform.position);
            return Mathf.Abs(inside.x) <= size.x * 0.5f && Mathf.Abs(inside.z) <= size.z * 0.5f && inside.y >= -Uneven && inside.y <= size.y ? amount : 0f;
        }

        void OnEnable() => HidingPlaces.Add(this);

        void OnDisable() => HidingPlaces.Remove(this);

        void OnValidate() => Size = size;

        void OnDrawGizmos() => Draw(0.35f);

        void OnDrawGizmosSelected() => Draw(0.9f);

        void Draw(float strength)
        {
            Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
            Vector3 middle = Vector3.up * (size.y * 0.5f);
            Gizmos.color = new Color(0.3f, 0.85f, 0.45f, strength);
            Gizmos.DrawWireCube(middle, size);
            Gizmos.color = new Color(0.3f, 0.85f, 0.45f, strength * 0.15f);
            Gizmos.DrawCube(middle, size);
        }
    }
}

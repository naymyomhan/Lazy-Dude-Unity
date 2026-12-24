using System.Collections.Generic;
using LazyDude.Tags;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace LazyDude.AI
{
    /// <summary>Put it on everything that an AI should be able to notice.</summary>
    [DisallowMultipleComponent, AddComponentMenu("LazyDude/Perception Target")]
    [NoAutoStaticsCleanup]
    public class PerceptionTarget : MonoBehaviour
    {
        static readonly List<PerceptionTarget> all = new List<PerceptionTarget>();
        /// <summary>Every enabled target in the scene.</summary>
        public static IReadOnlyList<PerceptionTarget> All => all;

        [Tooltip("Points of the body, from its feet, that can be seen. It is seen when one of them is. The first one is its middle.")]
        [SerializeField] Vector3[] points = { Vector3.up };

        Vector3 lastPosition;
        IGameplayTagOwner tagOwner;

        /// <summary>The points that can be seen, from its feet.</summary>
        public Vector3[] Points { get => points; set => points = value; }
        /// <summary>The middle of its body.</summary>
        public Vector3 Center => points.Length > 0 ? transform.TransformPoint(points[0]) : transform.position;
        /// <summary>How fast it moves, in metres per second.</summary>
        public Vector3 Velocity { get; private set; }
        /// <summary>Its gameplay tags; null when it has none.</summary>
        public IGameplayTagged Tags => tagOwner?.Tags;

        void OnEnable()
        {
            tagOwner = GetComponentInParent<IGameplayTagOwner>();
            lastPosition = transform.position;
            all.Add(this);
        }

        void OnDisable() => all.Remove(this);

        void LateUpdate()
        {
            if (Time.deltaTime <= 0f) return;
            Velocity = (transform.position - lastPosition) / Time.deltaTime;
            lastPosition = transform.position;
        }
    }
}

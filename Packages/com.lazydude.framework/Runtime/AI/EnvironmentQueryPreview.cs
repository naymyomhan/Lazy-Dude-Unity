using System.Collections.Generic;
using UnityEngine;

namespace LazyDude.AI
{
    /// <summary>
    /// Shows in the Scene view what an <see cref="EnvironmentQuery"/> finds from here: move it and the target around.
    /// Green is good, yellow is worse, red is ruled out, and the ring marks the best point.
    /// </summary>
    [AddComponentMenu("LazyDude/Environment Query Preview")]
    public class EnvironmentQueryPreview : MonoBehaviour
    {
        [SerializeField, Required] EnvironmentQuery query;
        [SerializeField] Transform target;
        [Tooltip("Shows the points that were ruled out.")]
        [SerializeField] bool showFailed = true;

        /// <summary>The query.</summary>
        public EnvironmentQuery Query { get => query; set => query = value; }
        /// <summary>Whom it is about.</summary>
        public Transform Target { get => target; set => target = value; }
        /// <summary>Shows the points that were ruled out.</summary>
        public bool ShowFailed { get => showFailed; set => showFailed = value; }

#if UNITY_EDITOR
        static readonly Color Failed = new Color(0.9f, 0.25f, 0.2f, 0.5f);

        /// <summary>What the last look found, the best first.</summary>
        public IReadOnlyList<QueryPoint> Points { get; private set; } = new List<QueryPoint>();
        /// <summary>Milliseconds the game would need for the best point.</summary>
        public double Milliseconds { get; private set; }

        /// <summary>Asks the query again.</summary>
        public void Look()
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            query.FindBest(this, target, out _);
            Milliseconds = watch.Elapsed.TotalMilliseconds;
            Points = query.FindAll(this, target);
        }

        void OnDrawGizmos()
        {
            if (!query) return;
            Look();

            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(transform.position + Vector3.up, 0.3f);
            if (target) { Gizmos.color = Color.magenta; Gizmos.DrawWireSphere(target.position + Vector3.up, 0.3f); }
            foreach (var point in Points)
            {
                if (!point.IsGood && !showFailed) continue;
                Gizmos.color = point.IsGood ? Color.Lerp(Color.yellow, Color.green, point.Score) : Failed;
                Gizmos.DrawSphere(point.Position + Vector3.up * 0.1f, point.IsGood ? 0.16f : 0.08f);
                if (point.IsGood) UnityEditor.Handles.Label(point.Position + Vector3.up * 0.45f, point.Score.ToString("0.00"));
            }
            if (Points.Count == 0 || !Points[0].IsGood) return;
            UnityEditor.Handles.color = Color.green;
            UnityEditor.Handles.DrawWireDisc(Points[0].Position + Vector3.up * 0.05f, Vector3.up, 0.45f, 3f);
        }
#endif
    }
}

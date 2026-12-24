using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LazyDude.Debugging
{
    /// <summary>An object with components that can describe themselves.</summary>
    public class DebugTarget
    {
        /// <summary>The object.</summary>
        public GameObject Object { get; internal set; }
        /// <summary>Its parts, in order.</summary>
        public List<IDebugInfo> Parts { get; } = new List<IDebugInfo>();

        /// <summary>Writes every part to a page. Null shows all of them.</summary>
        public void Describe(DebugPage page, string onlyTitle = null)
        {
            page.Clear();
            foreach (var part in Parts)
                if (part is Component component && component && (onlyTitle == null || part.DebugTitle == onlyTitle)) page.Add(part);
        }

        /// <summary>Everything in the open scenes that can describe itself, by object.</summary>
        public static List<DebugTarget> FindAll()
        {
            var targets = new Dictionary<GameObject, DebugTarget>();
            foreach (var behaviour in UnityEngine.Object.FindObjectsByType<MonoBehaviour>())
            {
                if (behaviour is not IDebugInfo info) continue;
                // The parts of a character often sit on children; they belong to the topmost object with a part.
                var top = behaviour.gameObject;
                for (var parent = behaviour.transform.parent; parent; parent = parent.parent) if (parent.TryGetComponent<IDebugInfo>(out _)) top = parent.gameObject;
                if (!targets.TryGetValue(top, out var target)) targets.Add(top, target = new DebugTarget { Object = top });
                target.Parts.Add(info);
            }
            foreach (var target in targets.Values) target.Parts.Sort((a, b) => a.DebugOrder.CompareTo(b.DebugOrder));
            return targets.Values.OrderBy(t => t.Object.name).ToList();
        }
    }
}

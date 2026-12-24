using System;
using LazyDude.Tags;
using UnityEngine;

namespace LazyDude.Animation
{
    /// <summary>
    /// Receives the events inside animation clips, such as footfalls. Each carries a gameplay tag as its text. Sits next
    /// to the Animator, where Unity sends them. The Animation Import window writes footfall events.
    /// </summary>
    public class ClipEvents : MonoBehaviour
    {
        /// <summary>Function name an animation event needs to reach this component.</summary>
        public const string Function = nameof(ClipEvent);

        [Tooltip("Blended clips step at almost the same time. A second event with the same tag within this time is dropped.")]
        [SerializeField] float minInterval = 0.12f;

        AnimatorGraph graph;
        float lastTime = float.NegativeInfinity;
        string lastTag;

        /// <summary>A clip reached an event.</summary>
        public event Action<GameplayTag> Received;

        void Awake() => TryGetComponent(out graph);

        // Called by the Animator.
        void ClipEvent(AnimationEvent e)
        {
            // In a blend only the clip that is seen most counts.
            if (graph && graph.ControllerShare < 0.5f) return;   // a montage covers the clip
            if (e.animatorClipInfo.weight < 0.5f || (e.stringParameter == lastTag && Time.time - lastTime < minInterval)) return;
            lastTime = Time.time;
            lastTag = e.stringParameter;
            Received?.Invoke(new GameplayTag(e.stringParameter));
        }
    }
}

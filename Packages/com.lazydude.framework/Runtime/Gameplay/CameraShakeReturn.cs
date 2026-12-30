using UnityEngine;

namespace LazyDude.Gameplay
{
    /// <summary>Before anything else runs in a frame, it turns a shaken camera back.</summary>
    [DefaultExecutionOrder(-32000), AddComponentMenu("")]
    class CameraShakeReturn : MonoBehaviour
    {
        internal CameraShake shake;

        void FixedUpdate() => shake.TurnBack();
        void Update() => shake.TurnBack();
    }
}

using UnityEngine;

namespace LazyDude.Debugging
{
    /// <summary>Before anything else runs in a frame, it ends looking back, so the game goes on from the present.</summary>
    [DefaultExecutionOrder(-32000), AddComponentMenu("")]
    class RecorderGuard : MonoBehaviour
    {
        internal Recorder recorder;

        void FixedUpdate() => recorder.Release();
        void Update() => recorder.Release();
    }
}

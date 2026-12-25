using UnityEngine;

namespace LazyDude.Samples
{
    /// <summary>Looks over the shoulder of the player; mouse or right stick turn it.</summary>
    [DefaultExecutionOrder(200)]   // after the pose and the ragdoll
    public class ArenaCamera : MonoBehaviour
    {
        [SerializeField, Required] Fighter fighter;
        [SerializeField, Min(0.5f)] float distance = 4.6f;
        [SerializeField] float height = 0.45f;
        [SerializeField] LayerMask walls = 1;
        [SerializeField, Min(0f)] float smoothTime = 0.08f;

        float pitch = 14f;
        Vector3 focus, focusSpeed;

        /// <summary>Where it looks, in degrees around the vertical.</summary>
        public float Yaw { get; private set; }

        void Start() => Snap();

        void OnEnable() => SetMouse(true);
        void OnDisable() => SetMouse(false);

        static void SetMouse(bool caught) => (Cursor.lockState, Cursor.visible) = (caught ? CursorLockMode.Locked : CursorLockMode.None, !caught);

        /// <summary>Goes behind the player at once.</summary>
        public void Snap()
        {
            Yaw = fighter.transform.eulerAngles.y;
            focus = fighter.Center;
            focusSpeed = Vector3.zero;
        }

        void LateUpdate()
        {
            if (ArenaInput.FreeMouse) SetMouse(false);
            else if (ArenaInput.Attack) SetMouse(true);

            var turn = ArenaInput.Look;
            Yaw = Mathf.Repeat(Yaw + turn.x, 360f);
            pitch = Mathf.Clamp(pitch - turn.y, -25f, 65f);
            focus = Vector3.SmoothDamp(focus, fighter.Center, ref focusSpeed, smoothTime);

            var rotation = Quaternion.Euler(pitch, Yaw, 0f);
            Vector3 from = focus + Vector3.up * height, back = rotation * Vector3.back;
            float free = Physics.SphereCast(from, 0.2f, back, out var hit, distance, walls, QueryTriggerInteraction.Ignore) ? hit.distance : distance;
            transform.SetPositionAndRotation(from + back * free, rotation);
        }
    }
}

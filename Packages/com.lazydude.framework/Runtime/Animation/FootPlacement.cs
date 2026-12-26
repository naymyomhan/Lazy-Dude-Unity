using UnityEngine;

namespace LazyDude.Animation
{
    /// <summary>
    /// Puts the feet on slopes and steps. Sits next to the Animator of a Humanoid; the Animator Controller's base layer
    /// needs IK Pass.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class FootPlacement : MonoBehaviour, IPoseModifier
    {
        [Tooltip("The object that stands on the ground.")]
        [SerializeField] Transform character;
        [SerializeField] LayerMask ground = 1;
        [Tooltip("Metres, for a character of size 1.")]
        [SerializeField] float maxFootOffset = 0.3f;
        [SerializeField] float footOffsetSpeed = 12f;

        Animator animator;
        float leftOffset, rightOffset;

        /// <summary>Off in the air and during montages; the feet then ease back to the clip.</summary>
        public bool PlaceFeet { get; set; } = true;

        ActorClock clock;

        void Awake()
        {
            clock = ActorClock.Of(this);
            animator = GetComponent<Animator>();
            if (!character) character = transform;
        }

        void OnAnimatorIK(int layerIndex)
        {
            if (layerIndex != 0) return;
            Vector3 left = animator.GetIKPosition(AvatarIKGoal.LeftFoot), right = animator.GetIKPosition(AvatarIKGoal.RightFoot);
            leftOffset = GroundOffset(left, leftOffset);
            rightOffset = GroundOffset(right, rightOffset);

            // On flat ground the clip is left untouched.
            float weight = Mathf.Clamp01(Mathf.Max(Mathf.Abs(leftOffset), Mathf.Abs(rightOffset)) / 0.02f);
            PlaceFoot(AvatarIKGoal.LeftFoot, left + Vector3.up * leftOffset, weight);
            PlaceFoot(AvatarIKGoal.RightFoot, right + Vector3.up * rightOffset, weight);
            animator.bodyPosition += Vector3.up * Mathf.Min(leftOffset, rightOffset, 0f);
        }

        void PlaceFoot(AvatarIKGoal goal, Vector3 position, float weight)
        {
            animator.SetIKPositionWeight(goal, weight);
            animator.SetIKPosition(goal, position);
        }

        /// <summary>Height of the ground under the foot relative to the character's own ground.</summary>
        float GroundOffset(Vector3 foot, float offset)
        {
            float wanted = 0f;
            if (PlaceFeet)
            {
                float level = character.position.y, most = maxFootOffset * transform.lossyScale.y;
                Vector3 origin = new Vector3(foot.x, level + most + 0.1f, foot.z);
                if (Physics.Raycast(origin, Vector3.down, out var hit, 2f * most + 0.1f, ground, QueryTriggerInteraction.Ignore))
                    wanted = hit.point.y - level;
            }
            return LazyMath.InterpTo(offset, wanted, clock.Delta(), footOffsetSpeed);
        }
    }
}

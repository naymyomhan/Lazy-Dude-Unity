using UnityEngine;

namespace LazyDude.Animation
{
    /// <summary>
    /// Puts the feet on slopes and steps, and turns their soles with the ground. A foot follows the ground exactly where it goes
    /// on without a break, however fast the character runs, and eases over the edge of a step. Sits next to the Animator of a
    /// Humanoid; the Animator Controller's base layer needs IK Pass.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class FootPlacement : MonoBehaviour, IPoseModifier
    {
        [Tooltip("The object that stands on the ground.")]
        [SerializeField] Transform character;
        [SerializeField] LayerMask ground = 1;
        [Tooltip("Metres, for a character of size 1.")]
        [SerializeField] float maxFootOffset = 0.3f;
        [Tooltip("How fast a foot eases to ground that is suddenly higher or lower, and a sole to ground that is tilted otherwise.")]
        [SerializeField] float footOffsetSpeed = 12f;

        // An ankle turns no further than this.
        const float MostTilt = 35f;
        // Up of the normal at 50 degrees: what is steeper is the side of something, and a foot eases up or down there as at an edge.
        const float Steepest = 0.64f;

        struct Foot
        {
            public float offset, height;
            public Quaternion tilt;
            public bool wasOnGround;
            public Plane under;

            /// <summary>1 from 2 cm or 2 degrees on.</summary>
            public float Change => Mathf.Clamp01(Mathf.Max(Mathf.Abs(offset) / 0.02f, Quaternion.Angle(tilt, Quaternion.identity) / 2f));
        }

        Animator animator;
        Foot leftFoot = new Foot { tilt = Quaternion.identity }, rightFoot = new Foot { tilt = Quaternion.identity };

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
            Follow(AvatarIKGoal.LeftFoot, ref leftFoot);
            Follow(AvatarIKGoal.RightFoot, ref rightFoot);

            // On flat ground the clip is left untouched.
            float weight = Mathf.Max(leftFoot.Change, rightFoot.Change);
            Place(AvatarIKGoal.LeftFoot, leftFoot, weight);
            Place(AvatarIKGoal.RightFoot, rightFoot, weight);
            animator.bodyPosition += Vector3.up * Mathf.Min(leftFoot.offset, rightFoot.offset, 0f);
        }

        void Place(AvatarIKGoal goal, in Foot foot, float weight)
        {
            animator.SetIKPositionWeight(goal, weight);
            animator.SetIKPosition(goal, animator.GetIKPosition(goal) + Vector3.up * foot.offset);
            // Also on a flat step: a knee that bends would turn the foot with it.
            animator.SetIKRotationWeight(goal, weight);
            animator.SetIKRotation(goal, foot.tilt * animator.GetIKRotation(goal));
        }

        // Height of the ground under a foot relative to the character's own ground, and how it is tilted there.
        void Follow(AvatarIKGoal goal, ref Foot foot)
        {
            float height = 0f;
            Quaternion tilt = Quaternion.identity;
            bool onGround = false;
            if (PlaceFeet)
            {
                Vector3 place = animator.GetIKPosition(goal);
                float level = character.position.y, most = maxFootOffset * transform.lossyScale.y;
                Vector3 origin = new Vector3(place.x, level + most + 0.1f, place.z);
                if (Physics.Raycast(origin, Vector3.down, out var hit, 2f * most + 0.1f, ground, QueryTriggerInteraction.Ignore))
                {
                    height = hit.point.y - level;
                    // Without this the feet of somebody who runs down a slope would be in it, by the time that easing takes.
                    float step = FootClearance.StepOf(foot.under, place, hit.point.y);
                    onGround = hit.normal.y > Steepest;
                    if (onGround && foot.wasOnGround) foot.offset += height - foot.height - step;
                    (foot.under, foot.height) = (new Plane(hit.normal, hit.point), height);
                    tilt = Quaternion.RotateTowards(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, hit.normal), MostTilt);
                }
            }
            foot.wasOnGround = onGround;
            float dt = clock.Delta();
            foot.offset = LazyMath.InterpTo(foot.offset, height, dt, footOffsetSpeed);
            foot.tilt = Quaternion.Slerp(foot.tilt, tilt, LazyMath.InterpTo(0f, 1f, dt, footOffsetSpeed));
        }
    }
}

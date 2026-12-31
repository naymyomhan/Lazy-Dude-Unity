using System.Collections.Generic;
using UnityEngine;

namespace LazyDude.Gameplay
{
    /// <summary>
    /// Something that flies: an arrow, a bolt, a blade of air. It says how it looks and how it moves; what it does to whoever
    /// it touches is up to the <see cref="IProjectileHandler"/> it is launched with.
    /// </summary>
    [CreateAssetMenu(menuName = "LazyDude/Projectile", fileName = "PJ_New")]
    public class ProjectileAsset : ScriptableObject, IValidated
    {
        /// <summary>What is seen. It looks along its Z axis, and a wide one lies along its X axis.</summary>
        [Required, Tooltip("What is seen, without colliders. It looks along its Z axis, and a wide one lies along its X axis.")]
        public GameObject look;

        /// <summary>Metres per second when it starts.</summary>
        [Header("Way"), Min(0.1f), Tooltip("Metres per second when it starts.")]
        public float speed = 16f;
        /// <summary>How fast it falls, in m/s². 0: straight on. An arrow is aimed higher by itself, so that it comes down on its target.</summary>
        [Min(0f), Tooltip("How fast it falls, in m/s²; things around us fall with 9.8. 0: it flies straight on. One that falls is aimed higher by itself, so that it comes down on its target.")]
        public float gravity;
        /// <summary>Degrees per second that it can turn after its target. 0: it does not follow.</summary>
        [Min(0f), Tooltip("Degrees per second that it can turn after its target. Once it has passed the target it never turns back. 0: it flies to where the target was when it started.")]
        public float turnRate;
        /// <summary>Seconds before it arrives when it stops following: from there on it flies straight. 0: it follows until it has passed.</summary>
        [Min(0f), Tooltip("Seconds before it arrives when it stops following: from there on it flies straight, so whoever gets out of its way then is safe. The same from near and far. 0: it follows until it has passed.")]
        public float commitsBefore;
        /// <summary>How far ahead of a target that moves it aims: 0 at where it is, 1 at where it will be when it arrives.</summary>
        [Range(0f, 1f), Tooltip("How far ahead of a target that moves it aims. 0: at where the target is, so running aside is enough to get away. 1: at where the target will be if it goes on like this.")]
        public float aimsAhead;
        /// <summary>Seconds until it is gone, if it meets nothing.</summary>
        [Min(0.1f), Tooltip("Seconds until it is gone, if it meets nothing.")]
        public float lifetime = 4f;

        /// <summary>Metres around its middle that touch.</summary>
        [Header("Touch"), Min(0.01f), Tooltip("Metres around its middle that touch.")]
        public float radius = 0.2f;
        /// <summary>Metres from one side to the other, for something flat and wide. Walls only stop its middle.</summary>
        [Min(0f), Tooltip("Metres from one side to the other, for something flat and wide such as a blade of air. Walls only stop its middle. 0: it is round.")]
        public float width;
        /// <summary>Layers of what it can touch, such as the bodies of the characters.</summary>
        [Tooltip("Layers of what it can touch, such as the bodies of the characters.")]
        public LayerMask touches;
        /// <summary>Layers of what stops it, such as the walls and the ground.</summary>
        [Tooltip("Layers of what stops it, such as walls and the ground.")]
        public LayerMask stoppedBy = 1;

        /// <summary>Played where something stops it.</summary>
        [Header("End"), Tooltip("Played where something stops it.")]
        public ParticleSystem impact;
        /// <summary>Heard where something stops it.</summary>
        [Tooltip("Heard where something stops it.")]
        public OneShotSound impactSound = new OneShotSound();
        /// <summary>An area that begins where it ends, such as an explosion. Its handler has to be an <see cref="IAreaSource"/> too.</summary>
        [Tooltip("An area that begins where it ends, for example an explosion or burning ground. The Place of the area does not count.")]
        public AreaAsset area;

        /// <summary>The direction to start in, so that it gets from one place to another: straight, or higher when it falls on its way. What is too far away is aimed at with the longest shot.</summary>
        public Vector3 Aim(Vector3 from, Vector3 to)
        {
            Vector3 way = to - from, flat = LazyMath.Flat(way);
            float far = flat.magnitude;
            if (gravity <= 0f || far < 0.01f) return way.sqrMagnitude > 1e-8f ? way.normalized : Vector3.forward;
            // The lower one of the two shots that get there.
            float square = speed * speed, root = square * square - gravity * (gravity * far * far + 2f * way.y * square);
            float slope = root > 0f ? (square - Mathf.Sqrt(root)) / (gravity * far) : 1f;
            return (flat / far + Vector3.up * slope).normalized;
        }

        /// <summary>Where to aim at a target that moves: as far ahead of it as <see cref="aimsAhead"/> says.</summary>
        /// <param name="velocity">Of the target, in metres per second.</param>
        public Vector3 Ahead(Vector3 from, Vector3 target, Vector3 velocity)
        {
            Vector3 ahead = target;
            // The farther ahead it aims, the longer it flies. What outruns it is never met, so this has an end.
            for (int i = 0; i < 4 && aimsAhead > 0f; i++) ahead = target + velocity * (aimsAhead * Mathf.Min(Vector3.Distance(from, ahead) / speed, lifetime));
            return ahead;
        }

        void IValidated.Validate(List<string> problems)
        {
            if (look && look.GetComponentInChildren<Collider>(true)) problems.Add($"{look.name} has a collider. Remove it: Radius and Width say what touches, and a collider would push the characters.");
            if (touches == 0) problems.Add("Touches is empty, so it flies through everybody. Choose the layers of the bodies.");
            if (commitsBefore > 0f && turnRate <= 0f) problems.Add("Commits Before does nothing: with a Turn Rate of 0 it never follows. Give it a Turn Rate, or set Commits Before to 0.");
            if ((touches & stoppedBy) != 0) problems.Add("A layer is in Touches and in Stopped By. Keep it in one of them.");
        }
    }
}

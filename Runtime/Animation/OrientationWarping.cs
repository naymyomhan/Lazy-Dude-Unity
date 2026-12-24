using System;
using UnityEngine;

namespace LazyDude.Animation
{
    /// <summary>
    /// Turns hips and legs to the real travel direction and the spine back again, so a clip that runs forward also
    /// fits a run at an angle. Sits next to the Animator; the character's code sets <see cref="Angle"/> every frame.
    /// </summary>
    [DefaultExecutionOrder(-50)]   // before the inertializer, and before weapons read the hand position
    [RequireComponent(typeof(Animator))]
    public class OrientationWarping : MonoBehaviour, IPoseModifier
    {
        [Tooltip("Spine bones that share turning the upper body back.")]
        [SerializeField] Transform[] spine = Array.Empty<Transform>();

        Transform pelvis;

        /// <summary>Degrees between the clip's travel direction and the real one.</summary>
        public float Angle { get; set; }

        void Awake() => pelvis = GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Hips);

        void LateUpdate()
        {
            if (Mathf.Abs(Angle) < 0.1f) return;
            pelvis.RotateAround(transform.position, Vector3.up, Angle);
            foreach (var bone in spine) bone.rotation = Quaternion.AngleAxis(-Angle / spine.Length, Vector3.up) * bone.rotation;
        }
    }
}

using System;
using UnityEngine;
using UnityEngine.Animations;

namespace LazyDude.Animation
{
    /// <summary>
    /// How the fingers of one hand are bent, for example around the grip of a sword. It fits the left and the right hand of
    /// every Humanoid. <see cref="HandPoses"/> puts it on a character.
    /// </summary>
    [CreateAssetMenu(menuName = "LazyDude/Hand Pose", fileName = "HP_New")]
    public class HandPose : ScriptableObject
    {
        /// <summary>One finger. Bend: 1 is closed and -1 stretched, as far as the avatar lets it; 0 is in the middle.</summary>
        [Serializable] public struct Finger
        {
            /// <summary>Bend of the joint at the palm.</summary>
            [Range(-Most, Most)] public float knuckle;
            /// <summary>Bend of the middle joint.</summary>
            [Range(-Most, Most)] public float middle;
            /// <summary>Bend of the last joint.</summary>
            [Range(-Most, Most)] public float tip;
            /// <summary>To the side: above 0 away from the others.</summary>
            [Range(-Most, Most)] public float spread;
        }

        /// <summary>A joint of a clip may go farther than the avatar says, and so may one of a pose.</summary>
        internal const float Most = 3f;
        /// <summary>Muscles of one hand: four of every finger.</summary>
        internal const int Muscles = 20;

        /// <summary>The thumb.</summary>
        public Finger thumb;
        /// <summary>The finger next to it.</summary>
        public Finger index;
        /// <summary>The longest finger.</summary>
        public Finger middle;
        /// <summary>The finger after that.</summary>
        public Finger ring;
        /// <summary>The smallest finger.</summary>
        public Finger little;

#if UNITY_EDITOR
        /// <summary>Who shows the pose in the Inspector.</summary>
        [Tooltip("Who shows the pose in the Inspector. Empty: the character of the Animation Database.")]
        public GameObject previewCharacter;
        /// <summary>What the hand holds there.</summary>
        [Tooltip("What the hand holds in the picture, for example the prefab of a weapon.")]
        public GameObject previewItem;
        /// <summary>Where it holds it: the name of an object below the hand.</summary>
        [Tooltip("Name of the object on the character that the item sits on.")]
        public string previewSocket = "";
#endif

        /// <summary>One of the fingers: 0 is the thumb, 4 the smallest.</summary>
        public Finger this[int finger]
        {
            get => finger switch { 0 => thumb, 1 => index, 2 => middle, 3 => ring, 4 => little, _ => throw new IndexOutOfRangeException() };
            set
            {
                switch (finger)
                {
                    case 0: thumb = value; break;
                    case 1: index = value; break;
                    case 2: middle = value; break;
                    case 3: ring = value; break;
                    case 4: little = value; break;
                    default: throw new IndexOutOfRangeException();
                }
            }
        }

        // The muscles in the order of MuscleOf. Unity counts a stretched finger as 1 and a closed one as -1.
        internal void Read(float[] muscles)
        {
            for (int i = 0; i < 5; i++)
            {
                var finger = this[i];
                muscles[i * 4 + (int)FingerDof.ProximalDownUp] = -finger.knuckle;
                muscles[i * 4 + (int)FingerDof.ProximalInOut] = finger.spread;
                muscles[i * 4 + (int)FingerDof.IntermediateCloseOpen] = -finger.middle;
                muscles[i * 4 + (int)FingerDof.DistalCloseOpen] = -finger.tip;
            }
        }

        internal void Write(float[] muscles)
        {
            for (int i = 0; i < 5; i++)
                this[i] = new Finger
                {
                    knuckle = -muscles[i * 4 + (int)FingerDof.ProximalDownUp], spread = muscles[i * 4 + (int)FingerDof.ProximalInOut],
                    middle = -muscles[i * 4 + (int)FingerDof.IntermediateCloseOpen], tip = -muscles[i * 4 + (int)FingerDof.DistalCloseOpen],
                };
        }

        internal static MuscleHandle MuscleOf(bool right, int muscle)
            => new MuscleHandle((HumanPartDof)((int)(right ? HumanPartDof.RightThumb : HumanPartDof.LeftThumb) + muscle / 4), (FingerDof)(muscle % 4));
    }
}

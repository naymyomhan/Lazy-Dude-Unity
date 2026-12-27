using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace LazyDude.Animation
{
    /// <summary>A stretch of a clip with its notifies. All its times are seconds of the clip.</summary>
    [Serializable] public class MontageSection
    {
        /// <summary>Name that code plays it by.</summary>
        public string name;
        /// <summary>The clip.</summary>
        public AnimationClip clip;
        /// <summary>Seconds of the clip where the section begins.</summary>
        public float start;
        /// <summary>Seconds of the clip where the section ends.</summary>
        [FormerlySerializedAs("length")] public float end;
        /// <summary>Playback speed.</summary>
        public float rate = 1f;
        /// <summary>Section that follows by itself: empty ends the montage, its own name repeats it.</summary>
        [Tooltip("Section that follows by itself. Empty ends the montage, its own name repeats the section.")]
        public string next = "";
        /// <summary>The pose changes to this section with <see cref="blendIn"/> instead of the blend of the montage.</summary>
        public bool ownBlend;
        /// <summary>Seconds, when <see cref="ownBlend"/> is on.</summary>
        public float blendIn;
        /// <summary>What happens during the section.</summary>
        [SerializeReference] public AnimNotify[] notifies = Array.Empty<AnimNotify>();

        /// <summary>Seconds of the clip that are played.</summary>
        public float Length => end - start;
    }

    /// <summary>
    /// A section where it lies in a run of its montage. The times of a section are those of its clip; how long the player
    /// waits for something also depends on the speeds and on the sections before.
    /// </summary>
    public readonly struct PlayedSection
    {
        /// <summary>The section.</summary>
        public readonly MontageSection Section;
        /// <summary>Seconds after the start of the run.</summary>
        public readonly float Begins;

        /// <summary>Describes a section of a run.</summary>
        public PlayedSection(MontageSection section, float begins) => (Section, Begins) = (section, begins);

        /// <summary>Seconds after the start of the run.</summary>
        public float Ends => Begins + Section.Length / Section.rate;
        /// <summary>When in the run a moment of the clip is shown.</summary>
        /// <param name="clipTime">Seconds of the clip, as the notifies of the section have them.</param>
        public float TimeOf(float clipTime) => Begins + (clipTime - Section.start) / Section.rate;
        /// <summary>Which moment of the clip is shown then.</summary>
        /// <param name="time">Seconds after the start of the run.</param>
        public float ClipTimeAt(float time) => Section.start + (time - Begins) * Section.rate;
    }

    /// <summary>
    /// Named sections, each a clip with timed notifies. Played by a <see cref="MontagePlayer"/> on top of the Animator
    /// Controller, which needs no states for it. Edited in the Montage Editor (double-click the asset).
    /// </summary>
    [CreateAssetMenu(menuName = "LazyDude/Montage")]
    public class MontageAsset : ScriptableObject
    {
        /// <summary>The part of the body that is animated; none for the whole body.</summary>
        [Tooltip("The part of the body that is animated. None: the whole body, which then also moves by the clip's root motion.")]
        public AvatarMask mask;
        /// <summary>Seconds to blend in.</summary>
        public float blendIn = 0.25f;
        /// <summary>Seconds to blend out; the blend begins this long before the end.</summary>
        public float blendOut = 0.25f;
        /// <summary>Keeps the last pose instead of blending out, for example for a death.</summary>
        [Tooltip("Keeps the last pose instead of blending out, for example for a death.")]
        public bool holdAtEnd;
        /// <summary>The sections.</summary>
        public MontageSection[] sections = Array.Empty<MontageSection>();

#if UNITY_EDITOR
        /// <summary>Character of the Montage Editor's picture; none finds a prefab that uses the montage.</summary>
        [Tooltip("Character of the picture. None: a prefab that uses the montage.")]
        public GameObject previewCharacter;
        /// <summary>Object in the character's hand in the picture.</summary>
        [Tooltip("Object that the character holds in the picture, for example a weapon.")]
        public GameObject previewItem;
        /// <summary>Name of the bone or socket that holds it.</summary>
        [Tooltip("Name of the bone or socket that holds the item.")]
        public string previewSocket = "";
#endif

        /// <summary>True without a mask.</summary>
        public bool IsFullBody => !mask;
        /// <summary>A section by name, or null.</summary>
        public MontageSection Section(string sectionName) => Array.Find(sections, s => s.name == sectionName);

        /// <summary>
        /// What a run goes through by itself: this section and those that follow, in order. One that repeats comes once.
        /// Empty when there is no such section.
        /// </summary>
        public List<PlayedSection> PlayedFrom(string sectionName)
        {
            var played = new List<PlayedSection>();
            float time = 0f;
            for (var section = Section(sectionName); section != null && !played.Exists(p => p.Section == section); section = string.IsNullOrEmpty(section.next) ? null : Section(section.next))
            {
                played.Add(new PlayedSection(section, time));
                time = played[^1].Ends;
            }
            return played;
        }

        void OnValidate()
        {
            foreach (var section in sections)
            {
                if (section.rate <= 0f) section.rate = 1f;
                foreach (var notify in section.notifies)
                    if (notify is AnimNotifyState window) window.duration = Mathf.Max(window.duration, AnimNotifyState.Shortest);
            }
        }
    }
}

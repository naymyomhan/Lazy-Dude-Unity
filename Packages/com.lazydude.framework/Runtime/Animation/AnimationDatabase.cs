using System;
using System.Collections.Generic;
using UnityEngine;

namespace LazyDude.Animation
{
    /// <summary>Which foot.</summary>
    public enum Foot
    {
        /// <summary>The left one.</summary>
        Left,
        /// <summary>The right one.</summary>
        Right
    }

    /// <summary>The moment a foot lands.</summary>
    [Serializable] public struct SyncMarker
    {
        /// <summary>The foot that lands.</summary>
        public Foot foot;
        /// <summary>Seconds from the start of the clip.</summary>
        public float time;
    }

    /// <summary>How gameplay uses a clip; decides which data the import works out.</summary>
    public enum ClipKind
    {
        /// <summary>Plays where the character stands; any root movement stays part of the pose.</summary>
        [Tooltip("Plays where the character stands; any root movement stays part of the pose.")] Pose,
        /// <summary>A looping walk or run: footfalls.</summary>
        [Tooltip("A looping walk or run: footfalls.")] Cycle,
        /// <summary>Comes to a stand: remaining distance and footfalls.</summary>
        [Tooltip("Comes to a stand: remaining distance and footfalls.")] Stop,
        /// <summary>Turns on the spot: remaining turn angle.</summary>
        [Tooltip("Turns on the spot: remaining turn angle.")] Turn,
        /// <summary>Moves the character with its root motion (attack, dodge, hit).</summary>
        [Tooltip("Moves the character with its root motion (attack, dodge, hit).")] Action,
    }

    /// <summary>Where a bone goes during a clip, as seen from the character.</summary>
    [Serializable] public class BonePath
    {
        /// <summary>The bone.</summary>
        public HumanBodyBones bone;
        /// <summary>Its poses, at the clip's root sample rate.</summary>
        public Pose[] poses = Array.Empty<Pose>();
    }

    /// <summary>Everything gameplay needs to know about a clip that Unity's importer drops.</summary>
    [Serializable] public class ClipInfo
    {
        /// <summary>Name of the clip and of its FBX.</summary>
        public string name;
        /// <summary>The imported clip.</summary>
        public AnimationClip clip;
        /// <summary>Seconds.</summary>
        public float length;
        /// <summary>Whether the clip repeats.</summary>
        public bool loop;
        /// <summary>How gameplay uses it.</summary>
        public ClipKind kind;
        /// <summary>The footfalls were set by hand: importing the clip again keeps them.</summary>
        [Tooltip("The footfalls were set by hand: importing the clip again keeps them.")]
        public bool handMadeMarkers;
        /// <summary>Footfalls in the order of time.</summary>
        public SyncMarker[] markers = Array.Empty<SyncMarker>();
        /// <summary>Metres left until the character stands still (stop clips).</summary>
        [Tooltip("Metres left until the character stands still (stop clips).")]
        public AnimationCurve remainingDistance = new AnimationCurve();
        /// <summary>Degrees left to turn, positive to the right (turn clips).</summary>
        [Tooltip("Degrees left to turn, positive to the right (turn clips).")]
        public AnimationCurve remainingTurnYaw = new AnimationCurve();
        /// <summary>Samples per second of the root motion.</summary>
        public float rootSampleRate = 30f;
        /// <summary>Path of the root.</summary>
        public Vector3[] rootPositions = Array.Empty<Vector3>();
        /// <summary>Heading of the root in degrees.</summary>
        public float[] rootYaw = Array.Empty<float>();
        /// <summary>Paths of the bones that gameplay follows (Action clips), for example the hand that holds a blade.</summary>
        [Tooltip("Paths of the bones that gameplay follows (Action clips), for example the hand that holds a blade.")]
        public BonePath[] bonePaths = Array.Empty<BonePath>();

        /// <summary>Place and heading of the root at a time.</summary>
        public void SampleRoot(float time, out Vector3 position, out float yaw)
        {
            position = Vector3.zero;
            yaw = 0f;
            if (rootPositions.Length == 0) return;
            float frame = Mathf.Clamp(time * rootSampleRate, 0f, rootPositions.Length - 1);
            int a = (int)frame, b = Mathf.Min(a + 1, rootPositions.Length - 1);
            position = Vector3.Lerp(rootPositions[a], rootPositions[b], frame - a);
            yaw = Mathf.LerpAngle(rootYaw[a], rootYaw[b], frame - a);
        }

        /// <summary>Whether the import recorded this bone.</summary>
        public bool HasPath(HumanBodyBones bone) => Array.Exists(bonePaths, p => p.bone == bone && p.poses.Length > 0);

        /// <summary>The bone's authored pose as seen from the character, or the identity when it was not recorded.</summary>
        public Pose SampleBone(HumanBodyBones bone, float time)
        {
            foreach (var path in bonePaths)
            {
                if (path.bone != bone || path.poses.Length == 0) continue;
                float frame = Mathf.Clamp(time * rootSampleRate, 0f, path.poses.Length - 1);
                int a = (int)frame, b = Mathf.Min(a + 1, path.poses.Length - 1);
                return path.poses[a].To(path.poses[b], frame - a);
            }
            return Pose.identity;
        }

        /// <summary>Root motion between two times, in the character space of <paramref name="from"/>.</summary>
        public void RootDelta(float from, float to, out Vector3 translation, out float yaw)
        {
            SampleRoot(from, out var p0, out var y0);
            SampleRoot(to, out var p1, out var y1);
            translation = Quaternion.Euler(0f, -y0, 0f) * (p1 - p0);
            yaw = Mathf.DeltaAngle(y0, y1);
        }
    }

    /// <summary>One clip of a blend tree.</summary>
    [Serializable] public struct TreeSample
    {
        /// <summary>Threshold at which only this clip plays.</summary>
        public float speed;
        /// <summary>Name of the clip.</summary>
        public string clip;
        /// <summary>Playback rate.</summary>
        public float rate;
        /// <summary>Puts all cycles of the tree in step.</summary>
        public float cycleOffset;
    }

    /// <summary>A blend tree of an Animator Controller, as the runtime needs it.</summary>
    [Serializable] public class TreeInfo
    {
        /// <summary>Name of the state.</summary>
        public string name;
        /// <summary>Its clips by rising speed.</summary>
        public TreeSample[] samples;
    }

    /// <summary>How the import reads the FBX files of this skeleton.</summary>
    [Serializable] public class ClipImportSettings
    {
        /// <summary>The model whose avatar and bind pose the clips use.</summary>
        [Tooltip("The model whose avatar and bind pose the clips use.")] public GameObject character;
        /// <summary>Characters whose clips are used too although their skeleton is another one. Among those whose bones have the same names the length of arms and legs decides.</summary>
        [Tooltip("Characters whose clips are used too although their skeleton is another one, for example one from Mixamo. In T-pose and with the Humanoid rig. Their clips need no root bone. Add every character that clips were made for, also when the bones of several have the same names: the import tells them apart by the length of arms and legs.")]
        public GameObject[] otherSkeletons = Array.Empty<GameObject>();
        /// <summary>Folder with one FBX per clip.</summary>
        [Tooltip("Folder with one FBX per clip.")] public string clipFolder = "";
        /// <summary>The bone at the character's feet that carries the movement.</summary>
        [Tooltip("The bone at the character's feet that carries the movement.")] public string rootBone = "root";
        /// <summary>The ankles, left then right.</summary>
        [Tooltip("The ankles, left then right.")] public string[] heels = { "foot_l", "foot_r" };
        /// <summary>The balls of the feet, left then right.</summary>
        [Tooltip("The balls of the feet, left then right.")] public string[] balls = { "ball_l", "ball_r" };
        /// <summary>Bones outside the Humanoid muscles whose curves are kept, for example twist bones.</summary>
        [Tooltip("Bones outside the Humanoid muscles whose curves are kept, for example twist bones and metacarpals.")] public string[] extraBones = Array.Empty<string>();
        /// <summary>Bones whose path is recorded for Action clips.</summary>
        [Tooltip("Bones whose path is recorded for Action clips. A weapon in the right hand sweeps along the right hand's path.")]
        public HumanBodyBones[] recordedBones = { HumanBodyBones.RightHand };
    }

    /// <summary>Gameplay data of one skeleton's clips. Written by Tools > LazyDude > Animation Import.</summary>
    [CreateAssetMenu(menuName = "LazyDude/Animation Database")]
    public class AnimationDatabase : ScriptableObject
    {
        /// <summary>How FBX files are read.</summary>
        public ClipImportSettings import = new ClipImportSettings();
        /// <summary>The imported clips.</summary>
        public ClipInfo[] clips = Array.Empty<ClipInfo>();
        /// <summary>The blend trees of the project's Animator Controllers that use these clips.</summary>
        public TreeInfo[] trees = Array.Empty<TreeInfo>();
        /// <summary>Other databases whose clips <see cref="Find"/> knows too; a place whose database is gone is skipped.</summary>
        [Tooltip("Other databases whose clips montages may use too, for example one in the folder of a pack, or of clips that only fill in until your own are made. One that is gone is skipped.")]
        public AnimationDatabase[] more = Array.Empty<AnimationDatabase>();

        Dictionary<string, ClipInfo> clipLookup;
        Dictionary<string, TreeInfo> treeLookup;

        /// <summary>Data of a clip by its name; the clip has to exist.</summary>
        public ClipInfo Clip(string name)
        {
            if (clipLookup == null || clipLookup.Count != clips.Length)
            {
                clipLookup = new Dictionary<string, ClipInfo>();
                foreach (var c in clips) clipLookup[c.name] = c;
            }
            return clipLookup.TryGetValue(name, out var info) ? info : throw new KeyNotFoundException($"Clip '{name}' is not in {this.name}");
        }

        /// <summary>Data of a clip, from here or from one of the other databases (<see cref="more"/>); null when it was never imported.</summary>
        public ClipInfo Find(AnimationClip clip)
        {
            if (!clip) return null;
            var info = FindHere(clip);
            for (int i = 0; info == null && i < more.Length; i++) if (more[i]) info = more[i].FindHere(clip);
            return info;
        }

        ClipInfo FindHere(AnimationClip clip)
        {
            foreach (var info in clips) if (info.clip == clip) return info;
            return null;
        }

        /// <summary>Data of a blend tree by the name of its state; it has to exist.</summary>
        public TreeInfo Tree(string name)
        {
            if (treeLookup == null || treeLookup.Count != trees.Length)
            {
                treeLookup = new Dictionary<string, TreeInfo>();
                foreach (var t in trees) treeLookup[t.name] = t;
            }
            return treeLookup.TryGetValue(name, out var info) ? info : throw new KeyNotFoundException($"Blend tree '{name}' is not in {this.name}");
        }
    }
}

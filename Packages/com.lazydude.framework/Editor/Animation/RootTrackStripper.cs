using System;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityEngine;

[assembly: InternalsVisibleTo("LazyDude.Tests")]
[assembly: InternalsVisibleTo("LazyDude.AI.Editor")]

namespace LazyDude.Animation.EditorTools
{
    /// <summary>
    /// Takes the root bone's movement out of an imported Humanoid clip, so the clip plays in place and gameplay
    /// alone moves the character. Unity can only extract the movement of the body centre by itself, which would also
    /// take the sway and lean of the hips.
    /// </summary>
    public class RootTrackStripper : AssetPostprocessor
    {
        /// <summary>
        /// The movement to take out. It is stored with the FBX import settings, because an import may not
        /// depend on another asset being imported first.
        /// </summary>
        [Serializable] internal class RootTrack
        {
            public float rate, humanScale;
            public Vector3[] positions;
            public float[] yaw;

            public void Sample(float time, out Vector3 position, out Quaternion rotation)
            {
                float frame = Mathf.Clamp(time * rate, 0f, positions.Length - 1);
                int a = (int)frame, b = Mathf.Min(a + 1, positions.Length - 1);
                position = Vector3.Lerp(positions[a], positions[b], frame - a);
                rotation = Quaternion.Euler(0f, Mathf.Lerp(yaw[a], yaw[b], frame - a), 0f);
            }
        }

        // The Humanoid body, in units of the avatar's scale. The IK goals of hands and feet (LeftFootT and so on) are stored
        // relative to this body, so they already go where it goes and have to stay as they are.
        static readonly string[] Channels = { "RootT.x", "RootT.y", "RootT.z", "RootQ.x", "RootQ.y", "RootQ.z", "RootQ.w" };

        const string Mark = "LazyDude.RootTrack ";

        /// <inheritdoc/>
        public override uint GetVersion() => 2;

        /// <summary>Keeps the movement with the FBX; the next import takes it out.</summary>
        public static void Store(ModelImporter importer, RawClip raw, float humanScale)
            => importer.userData = Mark + JsonUtility.ToJson(new RootTrack { rate = raw.rootRate, humanScale = humanScale, positions = raw.rootPositions, yaw = raw.rootYaw });

        /// <summary>The clip keeps its movement.</summary>
        public static void Clear(ModelImporter importer) { if (importer.userData.StartsWith(Mark)) importer.userData = ""; }

        void OnPostprocessAnimation(GameObject model, AnimationClip clip)
        {
            if (!assetImporter.userData.StartsWith(Mark)) return;
            Strip(clip, JsonUtility.FromJson<RootTrack>(assetImporter.userData.Substring(Mark.Length)));
        }

        internal static void Strip(AnimationClip clip, RootTrack root)
        {
            var bindings = Channels.Select(c => EditorCurveBinding.FloatCurve("", typeof(Animator), c)).ToArray();
            var source = bindings.Select(b => AnimationUtility.GetEditorCurve(clip, b)).ToArray();
            if (source.Any(c => c == null)) return;   // not a Humanoid clip

            var result = Channels.Select(_ => new AnimationCurve()).ToArray();
            var previous = Quaternion.identity;
            foreach (float time in source.SelectMany(c => c.keys).Select(k => k.time).Distinct().OrderBy(t => t))
            {
                var v = source.Select(c => c.Evaluate(time)).ToArray();
                root.Sample(time, out var rootPosition, out var rootRotation);
                var inverse = Quaternion.Inverse(rootRotation);
                Vector3 position = inverse * (new Vector3(v[0], v[1], v[2]) - rootPosition / root.humanScale);
                Quaternion rotation = inverse * new Quaternion(v[3], v[4], v[5], v[6]);
                // q and -q are the same rotation, but a curve between them would spin.
                if (Quaternion.Dot(rotation, previous) < 0f) rotation = new Quaternion(-rotation.x, -rotation.y, -rotation.z, -rotation.w);
                previous = rotation;
                var values = new[] { position.x, position.y, position.z, rotation.x, rotation.y, rotation.z, rotation.w };
                for (int i = 0; i < values.Length; i++) result[i].AddKey(new Keyframe(time, values[i]));
            }
            for (int i = 0; i < result.Length; i++)
            {
                for (int key = 0; key < result[i].length; key++) result[i].SmoothTangents(key, 0f);
                AnimationUtility.SetEditorCurve(clip, bindings[i], result[i]);
            }
        }
    }
}

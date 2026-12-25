using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace LazyDude.Animation.EditorTools
{
    /// <summary>Path of the two bones that touch the ground.</summary>
    public class FootTrack
    {
        /// <summary>Which foot.</summary>
        public Foot foot;
        /// <summary>Places of ankle and ball.</summary>
        public Vector3[] heel, ball;
    }

    /// <summary>
    /// The bone movement exactly as it is stored in an FBX: root bone and feet in metres, before Humanoid retargeting.
    /// </summary>
    public class RawClip
    {
        /// <summary>Feet are sampled densely: a footfall is found from the foot's speed.</summary>
        public const float FootRate = 120f;
        const string TempFolder = "Assets" + "/_ClipAnalysis";

        /// <summary>Seconds, and samples per second of the root.</summary>
        public float length, rootRate;
        /// <summary>Path of the root bone.</summary>
        public Vector3[] rootPositions;
        /// <summary>Its heading in unwrapped degrees.</summary>
        public float[] rootYaw;
        /// <summary>Both feet.</summary>
        public FootTrack[] feet;

        /// <summary>Seconds between two foot samples.</summary>
        public float FootStep => length / (feet[0].heel.Length - 1);

        /// <summary>Reads an FBX file.</summary>
        /// <param name="settings">Names of the bones, and the character whose bind pose defines "root not turned".</param>
        public static RawClip Read(string fbxPath, ClipImportSettings settings)
        {
            // Read from a copy imported as Generic, so the clip's own import settings cannot change the result.
            string copy = $"{TempFolder}/{Path.GetFileName(fbxPath)}";
            Directory.CreateDirectory(TempFolder);
            try
            {
                File.Copy(fbxPath, copy, true);
                AssetDatabase.ImportAsset(copy, ImportAssetOptions.ForceSynchronousImport);
                var importer = (ModelImporter)AssetImporter.GetAtPath(copy);
                ClipImporter.ApplyModelDefaults(importer);
                importer.animationType = ModelImporterAnimationType.Generic;
                importer.animationCompression = ModelImporterAnimationCompression.Off;
                importer.resampleCurves = true;
                importer.SaveAndReimport();
                return Sample(copy, settings);
            }
            finally { AssetDatabase.DeleteAsset(TempFolder); }
        }

        static RawClip Sample(string path, ClipImportSettings settings)
        {
            var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            if (!clip) throw new InvalidDataException(path + " has no animation");

            var model = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            model.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                model.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                Transform root = Bone(model, settings.rootBone);
                Quaternion toYaw = Quaternion.Inverse(Bone(settings.character, settings.rootBone).rotation);

                float rate = clip.frameRate;
                int frames = Mathf.Max(1, Mathf.RoundToInt(clip.length * rate));
                int steps = Mathf.Max(1, Mathf.RoundToInt(clip.length * FootRate));
                var raw = new RawClip
                {
                    length = clip.length, rootRate = frames / clip.length,
                    rootPositions = new Vector3[frames + 1], rootYaw = new float[frames + 1],
                    feet = new[]
                    {
                        new FootTrack { foot = Foot.Left, heel = new Vector3[steps + 1], ball = new Vector3[steps + 1] },
                        new FootTrack { foot = Foot.Right, heel = new Vector3[steps + 1], ball = new Vector3[steps + 1] },
                    },
                };
                for (int i = 0; i <= frames; i++)
                {
                    clip.SampleAnimation(model, clip.length * i / frames);
                    raw.rootPositions[i] = root.position;
                    float yaw = (root.rotation * toYaw).eulerAngles.y;
                    raw.rootYaw[i] = i == 0 ? Mathf.DeltaAngle(0f, yaw) : raw.rootYaw[i - 1] + Mathf.DeltaAngle(raw.rootYaw[i - 1], yaw);
                }
                var heels = settings.heels.Select(name => Bone(model, name)).ToArray();
                var balls = settings.balls.Select(name => Bone(model, name)).ToArray();
                for (int i = 0; i <= steps; i++)
                {
                    clip.SampleAnimation(model, clip.length * i / steps);
                    for (int f = 0; f < 2; f++)
                    {
                        raw.feet[f].heel[i] = heels[f].position;
                        raw.feet[f].ball[i] = balls[f].position;
                    }
                }
                return raw;
            }
            finally { UnityEngine.Object.DestroyImmediate(model); }
        }

        static Transform Bone(GameObject model, string name)
        {
            var bone = model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);
            return bone ? bone : throw new InvalidDataException($"{model.name} has no bone '{name}'");
        }
    }
}

using System;
using System.Collections.Generic;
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
    /// A clip that was made for another skeleton is read by that one's bones: the bone above the hips carries the movement when
    /// the clip moves it. Mixamo has none: the way is then worked out from the body (<see cref="BodyPath"/>, <see cref="FindWay"/>).
    /// Among characters with the same names of bones it is the one whose arms and legs are as long as those in the file.
    /// </summary>
    public class RawClip
    {
        /// <summary>Feet are sampled densely: a footfall is found from the foot's speed.</summary>
        public const float FootRate = 120f;
        const float StillAngle = 1f;   // degrees
        const float SameLength = 0.02f;   // share of a bone's length
        const string TempFolder = "Assets" + "/_ClipAnalysis";

        /// <summary>Seconds, and samples per second of the root.</summary>
        public float length, rootRate;
        /// <summary>Path of the root bone.</summary>
        public Vector3[] rootPositions;
        /// <summary>
        /// Its heading in unwrapped degrees. 0 throughout when the clip never turns: some side steps are made with the root
        /// looking along the way and the body turned back, and that is how they look, not a movement of the character.
        /// </summary>
        public float[] rootYaw;
        /// <summary>Both feet.</summary>
        public FootTrack[] feet;
        /// <summary>The character the clip was made for when it is not the project's; null when it is.</summary>
        public Animator skeleton;

        // Of a clip without a bone that carries the movement: the middle of the body at every sample, and how far it has turned.
        internal Vector3[] hips;
        internal float[] hipsYaw;

        /// <summary>
        /// Works out the way of a clip without a root bone for what it is used as. A cycle ends where the next one begins,
        /// and whoever turns on the spot ends as he began, so both go evenly from the first place of the hips to the last one:
        /// what the hips sway beside that is part of the pose. A turn turns as the hips do. Any other clip stands where its
        /// feet stand, and nothing tells how it turns. A clip whose root bone carries the movement stays as it is.
        /// </summary>
        public void FindWay(ClipKind kind)
        {
            if (hips == null || kind is not (ClipKind.Cycle or ClipKind.Turn)) return;
            int last = hips.Length - 1;
            rootPositions = hips.Select((_, i) => LazyMath.Flat(Vector3.Lerp(hips[0], hips[last], (float)i / last))).ToArray();
            rootYaw = kind == ClipKind.Turn ? hipsYaw.ToArray() : new float[hips.Length];
        }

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
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(copy);
                if (IsOwn(model, settings)) return Sample(copy, settings.character, null, settings.rootBone, settings.heels, settings.balls);
                var skeleton = SkeletonOf(model, settings.otherSkeletons);
                if (skeleton && CarrierOf(copy, skeleton) is { } carrier) return SampleCarried(copy, skeleton, carrier);
                return skeleton ? SampleBody(copy, skeleton) : throw new InvalidDataException(
                    $"The bones of {Path.GetFileName(fbxPath)} are neither those of the project's character, such as '{settings.rootBone}', nor those of one of the Other Skeletons. Add the character it was made for, in T-pose and with the Humanoid rig, in Settings.");
            }
            finally { AssetDatabase.DeleteAsset(TempFolder); }
        }

        // It has all the bones that the import asks for. A root alone says nothing: many skeletons call theirs the same. One of
        // the other skeletons may use all the names of the project's, for example an older version of it: the limbs decide.
        internal static bool IsOwn(GameObject model, ClipImportSettings settings)
        {
            if (!settings.heels.Concat(settings.balls).Append(settings.rootBone).All(name => Find(model, name))) return false;
            if (!settings.character || !Fits(model, settings.character)) return true;
            float off = Difference(model, settings.character);
            return !settings.otherSkeletons.Any(other => other && Fits(model, other) && Difference(model, other) < off);
        }

        // The bone above the hips, when the clip moves it.
        static string CarrierOf(string path, GameObject skeleton)
        {
            var above = skeleton.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Hips).parent;
            if (!above || above == skeleton.transform) return null;
            return AnimationUtility.GetCurveBindings(Clip(path)).Any(b => b.type == typeof(Transform) && b.propertyName.StartsWith("m_LocalPosition") && b.path.Split('/').Last() == above.name) ? above.name : null;
        }

        static RawClip SampleCarried(string path, GameObject skeleton, string carrier)
        {
            var body = skeleton.GetComponent<Animator>();
            string Name(HumanBodyBones bone) => body.GetBoneTransform(bone).name;
            return Sample(path, skeleton, body, carrier, new[] { Name(HumanBodyBones.LeftFoot), Name(HumanBodyBones.RightFoot) }, new[] { Name(HumanBodyBones.LeftToes), Name(HumanBodyBones.RightToes) });
        }

        static RawClip Sample(string path, GameObject character, Animator skeleton, string rootBone, string[] heelBones, string[] ballBones)
        {
            var clip = Clip(path);
            var model = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            model.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                model.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                Transform root = Bone(model, rootBone);
                Quaternion toYaw = Quaternion.Inverse(Bone(character, rootBone).rotation);

                float rate = clip.frameRate;
                int frames = Mathf.Max(1, Mathf.RoundToInt(clip.length * rate));
                int steps = Mathf.Max(1, Mathf.RoundToInt(clip.length * FootRate));
                var raw = new RawClip
                {
                    skeleton = skeleton,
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
                raw.rootYaw = Turning(raw.rootYaw);
                var heels = heelBones.Select(name => Bone(model, name)).ToArray();
                var balls = ballBones.Select(name => Bone(model, name)).ToArray();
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

        /// <summary>The headings of a root that turns, or 0 throughout for one that only stands turned.</summary>
        internal static float[] Turning(float[] yaw) => yaw.Max() - yaw.Min() < StillAngle ? new float[yaw.Length] : yaw;

        static readonly HumanBodyBones[] FootBones = { HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes, HumanBodyBones.RightFoot, HumanBodyBones.RightToes };

        static bool Fits(GameObject model, GameObject skeleton)
            => skeleton.GetComponent<Animator>() is { isHuman: true } animator
               && FootBones.Append(HumanBodyBones.Hips).Select(animator.GetBoneTransform).All(bone => bone && Find(model, bone.name));

        /// <summary>
        /// The character that a clip was made for, null when none has bones of these names. Characters of one maker often
        /// share the names and still differ in size and in the length of their legs. With the avatar of the wrong one the
        /// body hangs above the ground or sinks into it, so the lengths of the limbs decide.
        /// </summary>
        internal static GameObject SkeletonOf(GameObject model, IEnumerable<GameObject> others)
        {
            var named = others.Where(other => other && Fits(model, other)).Select(other => (other, off: Difference(model, other))).OrderBy(o => o.off).ToArray();
            if (named.Length == 0) return null;
            var (closest, difference) = named[0];
            return difference <= SameLength ? closest : throw new InvalidDataException(
                $"{model.name} was made for a character whose bones are called like those of {string.Join(", ", named.Select(o => o.other.name))}, but its arms or legs are {difference:P0} longer or shorter. Add the character it was made for, in T-pose and with the Humanoid rig, in Settings > Other Skeletons.");
        }

        static readonly (HumanBodyBones upper, HumanBodyBones lower)[] Limbs =
        {
            (HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg), (HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot),
            (HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm), (HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand),
        };

        // The limb that differs most, as a share of its length. How the model is posed does not matter.
        static float Difference(GameObject model, GameObject skeleton)
        {
            var animator = skeleton.GetComponent<Animator>();
            return Limbs.Max(limb =>
            {
                Transform upper = animator.GetBoneTransform(limb.upper), lower = animator.GetBoneTransform(limb.lower);
                float own = Vector3.Distance(upper.position, lower.position);
                return Mathf.Abs(Vector3.Distance(Bone(model, upper.name).position, Bone(model, lower.name).position) / own - 1f);
            });
        }

        static RawClip SampleBody(string path, GameObject skeleton)
        {
            var clip = Clip(path);
            var body = skeleton.GetComponent<Animator>();
            var model = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            model.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                model.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var hips = Bone(model, body.GetBoneTransform(HumanBodyBones.Hips).name);
                var parts = FootBones.Select(bone => Bone(model, body.GetBoneTransform(bone).name)).ToArray();
                // The skeleton stands on the ground; the model of the clip takes the pose of its first frame instead.
                Vector3 Standing(HumanBodyBones bone) => skeleton.transform.InverseTransformPoint(body.GetBoneTransform(bone).position);
                var standing = FootBones.Select(Standing).ToArray();
                Vector3 between = LazyMath.Flat(standing.Aggregate((a, b) => a + b) / standing.Length - Standing(HumanBodyBones.Hips));

                int frames = Mathf.Max(1, Mathf.RoundToInt(clip.length * clip.frameRate));
                var middle = new Vector3[frames + 1];
                var turned = new float[frames + 1];
                var start = Quaternion.identity;
                var tracks = parts.Select(_ => new Vector3[frames + 1]).ToArray();
                for (int i = 0; i <= frames; i++)
                {
                    clip.SampleAnimation(model, clip.length * i / frames);
                    middle[i] = hips.position;
                    if (i == 0) start = Quaternion.Inverse(hips.rotation);
                    else turned[i] = turned[i - 1] + Mathf.DeltaAngle(turned[i - 1], LazyMath.Yaw(hips.rotation * start * Vector3.forward));
                    for (int p = 0; p < parts.Length; p++) tracks[p][i] = parts[p].position - between - Vector3.up * standing[p].y;
                }
                return new RawClip
                {
                    skeleton = body, hips = middle, hipsYaw = turned,
                    length = clip.length, rootRate = frames / clip.length,
                    rootPositions = BodyPath.Find(middle, new[] { tracks[..2], tracks[2..] }, frames / clip.length), rootYaw = new float[frames + 1],
                    feet = new[]
                    {
                        new FootTrack { foot = Foot.Left, heel = tracks[0], ball = tracks[1] },
                        new FootTrack { foot = Foot.Right, heel = tracks[2], ball = tracks[3] },
                    },
                };
            }
            finally { UnityEngine.Object.DestroyImmediate(model); }
        }

        static AnimationClip Clip(string path)
        {
            var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            return clip ? clip : throw new InvalidDataException(path + " has no animation");
        }

        static Transform Find(GameObject model, string name) => model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        static Transform Bone(GameObject model, string name)
        {
            var bone = Find(model, name);
            return bone ? bone : throw new InvalidDataException($"{model.name} has no bone '{name}'");
        }
    }
}

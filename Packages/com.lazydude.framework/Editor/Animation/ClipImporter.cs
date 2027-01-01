using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LazyDude.Tags;
using UnityEditor;
using UnityEngine;

namespace LazyDude.Animation.EditorTools
{
    /// <summary>
    /// Brings an animation FBX into the game: import settings, then its gameplay data in the AnimationDatabase. An FBX of
    /// the project skeleton must keep its root track. A clip for one of the other skeletons in the settings, for example
    /// that of Mixamo, needs none: its way is worked out from the body, and it can be anything but a Stop.
    /// </summary>
    public static class ClipImporter
    {
        /// <summary>Every animation database of the project.</summary>
        public static List<AnimationDatabase> Databases()
            => AssetDatabase.FindAssets("t:" + nameof(AnimationDatabase)).Select(g => AssetDatabase.LoadAssetAtPath<AnimationDatabase>(AssetDatabase.GUIDToAssetPath(g))).ToList();

        /// <summary>What has to be set on the database before clips can be read; null when all is there.</summary>
        public static string Missing(AnimationDatabase database)
        {
            var settings = database.import;
            if (!settings.character) return "Choose the character model whose skeleton the clips use.";
            if (settings.character.GetComponent<Animator>() is not { isHuman: true }) return "The character model has to be imported with the Humanoid rig.";
            if (!AssetDatabase.IsValidFolder(settings.clipFolder.TrimEnd('/'))) return "Choose the folder with the clips' FBX files.";
            return null;
        }

        /// <summary>The FBX of a clip.</summary>
        public static string PathOf(AnimationDatabase database, string clip) => $"{database.import.clipFolder.TrimEnd('/')}/{clip}.fbx";

        static AnimationClip LoadClip(AnimationDatabase database, string name)
            => AssetDatabase.LoadAllAssetsAtPath(PathOf(database, name)).OfType<AnimationClip>().FirstOrDefault(c => c.name == name);

        /// <summary>The bone movement of a clip's FBX.</summary>
        public static RawClip Read(AnimationDatabase database, string name) => RawClip.Read(PathOf(database, name), database.import);

        /// <summary>Configures the FBX and writes (or rewrites) its database entry.</summary>
        public static ClipInfo Import(AnimationDatabase database, string name, ClipKind kind, bool loop)
        {
            var raw = Read(database, name);
            if (raw.hips != null && kind == ClipKind.Stop)
                throw new InvalidDataException($"{name} was made for a skeleton without a root bone, so nothing tells how far it still goes until it stands. It can be anything but a Stop.");
            raw.FindWay(kind);
            Configure(database, name, raw, kind, loop);

            Undo.RecordObject(database, "Import " + name);
            var info = database.clips.FirstOrDefault(c => c.name == name);
            if (info == null)
            {
                info = new ClipInfo { name = name };
                database.clips = database.clips.Append(info).ToArray();
            }
            info.clip = LoadClip(database, name);
            info.loop = loop;
            ClipAnalyzer.Fill(info, raw, kind);
            // The way of a taller body, for a body of this size.
            if (raw.skeleton) info.rootPositions = info.rootPositions.Select(p => p * (Character(database).humanScale / raw.skeleton.humanScale)).ToArray();
            info.bonePaths = kind == ClipKind.Action ? BonePathBaker.Bake(database.import, info) : Array.Empty<BonePath>();
            EditorUtility.SetDirty(database);
            AssetDatabase.SaveAssetIfDirty(database);
            return info;
        }

        /// <summary>
        /// Sends an event to <see cref="ClipEvents"/> at every footfall. A footfall has one event of its kind: a parent or child
        /// of the tag that was written there before is replaced. Other events of the clip stay.
        /// </summary>
        public static void WriteFootfalls(AnimationDatabase database, string name, GameplayTag tag)
        {
            var info = database.Clip(name);
            var importer = (ModelImporter)AssetImporter.GetAtPath(PathOf(database, name));
            var clips = importer.clipAnimations;
            clips[0].events = WithFootfalls(clips[0].events, info.markers.Select(m => m.time).ToArray(), info.length, tag);
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }

        /// <param name="events">As the importer holds them: their time is a share of the clip.</param>
        /// <param name="footfalls">Seconds.</param>
        internal static AnimationEvent[] WithFootfalls(AnimationEvent[] events, float[] footfalls, float length, GameplayTag tag)
        {
            const float SameMoment = 1f / 60f;
            bool IsReplaced(AnimationEvent e)
            {
                if (e.functionName != ClipEvents.Function) return false;
                if (e.stringParameter == tag.Name) return true;
                var other = new GameplayTag(e.stringParameter);
                return (other.Matches(tag) || tag.Matches(other)) && footfalls.Any(t => Mathf.Abs(t - e.time * length) < SameMoment);
            }
            return events.Where(e => !IsReplaced(e)).Concat(footfalls.Select(t => new AnimationEvent
            {
                functionName = ClipEvents.Function, stringParameter = tag.Name, time = t / length,
                messageOptions = SendMessageOptions.DontRequireReceiver,
            })).OrderBy(e => e.time).ToArray();
        }

        /// <summary>Import settings that every model of the skeleton shares.</summary>
        public static void ApplyModelDefaults(ModelImporter importer)
        {
            importer.globalScale = 1f;
            importer.useFileUnits = true;         // the FBX is in centimetres, Unity converts to metres
            importer.useFileScale = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importVisibility = false;
            importer.importBlendShapes = false;
            importer.bakeAxisConversion = false;  // skinned rigs keep the conversion on the node under the root
            importer.preserveHierarchy = true;    // always keep an identity root above that Z-up to Y-up node
        }

        static void Configure(AnimationDatabase database, string name, RawClip raw, ClipKind kind, bool loop)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(PathOf(database, name));
            if (!importer) throw new FileNotFoundException("No FBX at " + PathOf(database, name));
            var events = importer.clipAnimations.Length > 0 ? importer.clipAnimations[0].events : Array.Empty<AnimationEvent>();

            ApplyModelDefaults(importer);
            importer.importAnimation = true;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
            var madeFor = raw.skeleton ? raw.skeleton : Character(database);
            importer.sourceAvatar = madeFor.avatar;
            importer.resampleCurves = true;
            importer.animationCompression = ModelImporterAnimationCompression.Off;
            importer.motionNodeName = "";
            importer.SaveAndReimport();

            // The root bone's movement leaves the pose; gameplay applies it from the AnimationDatabase
            // (MotionWarping). A Pose clip keeps it, so it stays part of what is seen.
            if (kind == ClipKind.Pose) RootTrackStripper.Clear(importer);
            else RootTrackStripper.Store(importer, raw, madeFor.humanScale);

            var take = importer.defaultClipAnimations[0];
            take.name = name;
            take.loopTime = loop;
            take.loopPose = false;
            take.cycleOffset = 0f;                // foot phase offsets live in the blend trees (BlendTreeSync)
            take.lockRootRotation = take.lockRootHeightY = take.lockRootPositionXZ = true;
            take.keepOriginalOrientation = take.keepOriginalPositionY = take.keepOriginalPositionXZ = true;
            take.events = events;
            importer.clipAnimations = new[] { take };
            if (raw.skeleton) importer.SaveAndReimport();   // its other bones are not the project's
            else KeepExtraBoneCurves(importer, database.import.extraBones);
        }

        static Animator Character(AnimationDatabase database) => database.import.character.GetComponent<Animator>();

        // Curves outside the Humanoid muscles, so for example a five-joint spine and twist bones keep moving.
        static void KeepExtraBoneCurves(ModelImporter importer, string[] bones)
        {
            var clips = importer.clipAnimations;
            var paths = importer.transformPaths;
            var mask = new AvatarMask { transformCount = paths.Length };
            for (int i = 0; i < paths.Length; i++)
            {
                mask.SetTransformPath(i, paths[i]);
                mask.SetTransformActive(i, bones.Contains(paths[i].Split('/').Last()));
            }
            clips[0].maskType = ClipAnimationMaskType.CreateFromThisModel;
            clips[0].ConfigureClipFromMask(mask);
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
            UnityEngine.Object.DestroyImmediate(mask);
        }
    }
}

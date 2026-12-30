using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Object = UnityEngine.Object;

namespace LazyDude.Animation.EditorTools
{
    /// <summary>A character that shows what one role of a <see cref="PairedAnimation"/> does, moment by moment.</summary>
    sealed class PairedActor : IDisposable
    {
        readonly AnimationDatabase database;
        readonly PlayableGraph graph;
        readonly AnimationPlayableOutput output;
        readonly RestPose rest;
        AnimationClipPlayable playable;

        /// <param name="role">What it plays.</param>
        /// <param name="add">Makes a copy of a prefab where the character should be.</param>
        /// <param name="ownBody">The character of the montage's picture; otherwise the one that the clips were imported for.</param>
        public static PairedActor Make(PairedRole role, Func<GameObject, GameObject> add, bool ownBody)
        {
            if (role.FirstSection == null) return null;
            var prefab = !ownBody ? null : role.montage.previewCharacter ? role.montage.previewCharacter : MontageChecks.Users(role.montage).FirstOrDefault();
            var database = MontageChecks.DatabaseOf(role.montage, prefab);
            if (!prefab && database) prefab = database.import.character;
            return prefab ? new PairedActor(role, add(prefab), database, add) : null;
        }

        PairedActor(PairedRole role, GameObject body, AnimationDatabase database, Func<GameObject, GameObject> add)
        {
            (Role, Body, this.database) = (role, body, database);
            Animator = body.GetComponentInChildren<Animator>();
            Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (Animator.isHuman) rest = new RestPose(Animator);
            var hand = string.IsNullOrEmpty(role.montage.previewSocket) ? null : body.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == role.montage.previewSocket);
            if (hand && role.montage.previewItem)
            {
                var item = add(role.montage.previewItem).transform;
                item.SetParent(hand, false);
                item.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            }
            graph = PlayableGraph.Create("PairedActor");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            output = AnimationPlayableOutput.Create(graph, "Pose", Animator);
        }

        public PairedRole Role { get; }
        public GameObject Body { get; }
        public Animator Animator { get; }

        /// <summary>The sections that a role plays one after the other.</summary>
        public static IEnumerable<MontageSection> Sections(PairedRole role)
            => role.FirstSection is { } first ? role.montage.PlayedFrom(first.name).Select(p => p.Section) : Enumerable.Empty<MontageSection>();

        /// <summary>Shows a moment of the run of a character that starts there and is so big. Gives where it has come to.</summary>
        public Pose Show(float moment, Pose start, float size = 1f)
        {
            var path = Pose.identity;
            float left = moment;
            var sections = Sections(Role).ToArray();
            foreach (var section in sections)
            {
                bool last = left <= section.Length / section.rate || section == sections[^1];
                float at = Mathf.Clamp(section.start + left * section.rate, section.start, section.end);
                var info = database ? database.Find(section.clip) : null;
                if (info != null)
                {
                    info.RootDelta(section.start, at, out var step, out float turn);
                    path = new Pose(path.position + path.rotation * step, path.rotation * Quaternion.Euler(0f, turn, 0f));
                }
                left -= section.Length / section.rate;
                if (!last) continue;
                ShowClip(section.clip, at);
                break;
            }
            var now = new Pose(start.position + start.rotation * path.position * size, start.rotation * path.rotation);
            Body.transform.localScale = Vector3.one * size;
            Body.transform.SetPositionAndRotation(now.position, now.rotation);
            Animator.transform.SetPositionAndRotation(now.position, now.rotation);
            return now;
        }

        void ShowClip(AnimationClip clip, float at)
        {
            if (!playable.IsValid() || playable.GetAnimationClip() != clip)
            {
                if (playable.IsValid()) playable.Destroy();
                playable = ClipPose.Create(graph, clip);
                output.SetSourcePlayable(playable);
            }
            // Setting the time twice leaves no time step, so nothing is extracted as movement.
            playable.SetTime(at);
            playable.SetTime(at);
            graph.Evaluate(0f);
        }

        /// <summary>The wrist now, turned as a <see cref="LimbTarget"/> is.</summary>
        public Pose Wrist(Limb limb)
        {
            bool left = limb == Limb.LeftHand;
            Transform end = Bone(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand), lower = Bone(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            return new Pose(end.position, end.rotation * Quaternion.Inverse(LimbIK.ToBone(rest, lower, end, true)));
        }

        /// <summary>A bone now, turned as the body of a character that stands straight; null when the model does not have it.</summary>
        public Pose? Place(HumanBodyBones bone) => Bone(bone) is { } found && found ? new Pose(found.position, found.rotation * Quaternion.Inverse(rest.Of(found).rotation)) : (Pose?)null;

        /// <summary>What the hand holds.</summary>
        public HeldLine Held(Limb limb)
        {
            var wrist = Wrist(limb);
            var palm = Animator.TryGetComponent(out LimbIK limbs) ? limbs.Palm : LimbIK.UsualPalm;
            return HeldLine.In(Bone(limb == Limb.LeftHand ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand), new Pose(wrist.position + wrist.rotation * palm * Animator.transform.lossyScale.y, wrist.rotation));
        }

        Transform Bone(HumanBodyBones bone) => rest == null ? null : Animator.GetBoneTransform(bone);

        public void Dispose()
        {
            if (graph.IsValid()) graph.Destroy();
            if (Body) Object.DestroyImmediate(Body);
        }
    }
}

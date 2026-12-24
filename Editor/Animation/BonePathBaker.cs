using System.Linq;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace LazyDude.Animation.EditorTools
{
    /// <summary>
    /// Records where bones are during a clip. A fast swing turns more than half a circle within one slow
    /// frame, so the drawn poses alone cannot tell the way the blade went; this path can.
    /// </summary>
    public static class BonePathBaker
    {
        /// <summary>Paths of the recorded bones, at the clip's root sample rate.</summary>
        public static BonePath[] Bake(ClipImportSettings settings, ClipInfo info)
        {
            var character = Object.Instantiate(settings.character);
            character.hideFlags = HideFlags.HideAndDontSave;
            var graph = PlayableGraph.Create("BonePathBaker");
            try
            {
                var animator = character.GetComponentInChildren<Animator>();
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var bones = settings.recordedBones.Where(b => animator.GetBoneTransform(b)).ToArray();
                var paths = bones.Select(b => new BonePath { bone = b, poses = new Pose[info.rootPositions.Length] }).ToArray();
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                var playable = AnimationClipPlayable.Create(graph, info.clip);
                playable.SetApplyFootIK(false);
                AnimationPlayableOutput.Create(graph, "Pose", animator).SetSourcePlayable(playable);

                for (int i = 0; i < info.rootPositions.Length; i++)
                {
                    // Setting the time twice leaves no time step, so nothing is extracted as movement.
                    playable.SetTime(i / info.rootSampleRate);
                    playable.SetTime(i / info.rootSampleRate);
                    graph.Evaluate(0f);
                    foreach (var path in paths) path.poses[i] = animator.GetBoneTransform(path.bone).WorldPose().RelativeTo(animator.transform.WorldPose());
                }
                return paths;
            }
            finally
            {
                graph.Destroy();
                Object.DestroyImmediate(character);
            }
        }
    }
}

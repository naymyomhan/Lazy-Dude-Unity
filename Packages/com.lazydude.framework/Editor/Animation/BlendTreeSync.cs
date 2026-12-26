using System.Collections.Generic;
using System.Linq;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace LazyDude.Animation.EditorTools
{
    /// <summary>
    /// The blend trees in the Animator Controllers are the source: this puts every cycle in step (cycle offset from
    /// its first left footfall), lets <see cref="SyncGroupPlayer.RateParameter"/> set how fast the trees play, and copies
    /// speeds and rates to the AnimationDatabase, where the runtime reads them.
    /// </summary>
    public static class BlendTreeSync
    {
        [MenuItem(EditorUi.Menu + "Sync Blend Trees", false, 21)]
        static void RunAll() { foreach (var database in ClipImporter.Databases()) Run(database); }

        /// <summary>Syncs every blend tree whose clips are all in the database.</summary>
        public static void Run(AnimationDatabase database)
        {
            var trees = new List<TreeInfo>();
            foreach (var controller in Controllers())
            foreach (var layer in controller.layers)
            foreach (var state in layer.stateMachine.states.Select(s => s.state))
            {
                if (state.motion is not BlendTree tree || tree.children.Any(c => database.Find(c.motion as AnimationClip) == null)) continue;
                trees.Add(Sync(state.name, tree, database));
                UseRate(controller, state);
                EditorUtility.SetDirty(controller);
            }
            Undo.RecordObject(database, "Sync Blend Trees");
            database.trees = trees.ToArray();
            EditorUtility.SetDirty(database);
            AssetDatabase.SaveAssets();
        }

        /// <summary>The parameter sets how fast a state plays; the controller gets it when it has none.</summary>
        public static void UseRate(AnimatorController controller, AnimatorState state)
        {
            if (controller.parameters.All(p => p.name != SyncGroupPlayer.RateParameter))
                controller.AddParameter(new AnimatorControllerParameter { name = SyncGroupPlayer.RateParameter, type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            state.speedParameter = SyncGroupPlayer.RateParameter;
            state.speedParameterActive = true;
        }

        static IEnumerable<AnimatorController> Controllers()
            => AssetDatabase.FindAssets("t:AnimatorController", new[] { "Assets" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<AnimatorController>(AssetDatabase.GUIDToAssetPath(guid)));

        static TreeInfo Sync(string name, BlendTree tree, AnimationDatabase database)
        {
            var children = tree.children;
            var samples = new TreeSample[children.Length];
            for (int i = 0; i < children.Length; i++)
            {
                var info = database.Find((AnimationClip)children[i].motion);
                int left = System.Array.FindIndex(info.markers, m => m.foot == Foot.Left);
                children[i].cycleOffset = left < 0 ? 0f : info.markers[left].time / info.length;
                samples[i] = new TreeSample { speed = children[i].threshold, clip = info.name, rate = children[i].timeScale, cycleOffset = children[i].cycleOffset };
            }
            tree.children = children;
            return new TreeInfo { name = name, samples = samples };
        }
    }
}

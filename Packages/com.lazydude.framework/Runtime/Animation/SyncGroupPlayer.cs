using UnityEngine;

namespace LazyDude.Animation
{
    /// <summary>Where a walk cycle is between two footfalls.</summary>
    public struct FootPhase
    {
        /// <summary>The foot that landed last.</summary>
        public Foot previous;
        /// <summary>The foot that lands next.</summary>
        public Foot next;
        /// <summary>0 at the last footfall, 1 at the next one.</summary>
        public float between;
    }

    /// <summary>
    /// Keeps the feet in step while locomotion changes its blend tree. Every looping clip has the same number of steps and its
    /// blend tree child has a cycle offset that puts the first left footfall at the same normalized time, so clips
    /// inside one tree always step together. Between trees this component hands the normalized time over.
    /// </summary>
    public class SyncGroupPlayer : MonoBehaviour
    {
        /// <summary>Float parameter of the Animator Controller that sets how fast the blend trees play. Tools > LazyDude > Sync Blend Trees adds it.</summary>
        public const string RateParameter = "GaitRate";
        static readonly int RateId = Animator.StringToHash(RateParameter);

        [SerializeField] AnimatorGraph graph;
        [SerializeField] AnimationDatabase database;
        [Tooltip("Animator layer of the blend trees.")]
        [SerializeField] int layer;

        string activeTree;
        int activeHash;
        float activeSpeed;
        bool searched, hasRate;

        /// <summary>State name of the tree that plays, or null.</summary>
        public string ActiveTree => activeTree;

        /// <summary>Switches to a locomotion tree. Coming from another tree, the foot phase is kept.</summary>
        public void PlayTree(string tree, float speed)
        {
            float normalizedTime = TryGetNormalizedTime(out float n) ? n : 0f;
            bool hasPhase = TryGetPhase(out var phase);
            activeTree = tree;
            activeHash = Animator.StringToHash(tree);
            activeSpeed = speed;
            if (hasPhase) normalizedTime = MatchPhase(phase, normalizedTime);
            graph.Controller.Play(activeHash, layer, normalizedTime);
        }

        /// <summary>Time in the new tree at which its leading clip is just as far between the same two footfalls.</summary>
        float MatchPhase(FootPhase phase, float wanted)
        {
            var leader = Leader();
            var clip = database.Clip(leader.clip);
            float best = wanted, bestDistance = float.MaxValue;
            for (int a = 0; a < clip.markers.Length; a++)
            {
                if (clip.markers[a].foot != phase.previous) continue;
                float start = clip.markers[a].time, end = clip.markers[(a + 1) % clip.markers.Length].time;
                if (end <= start) end += clip.length;
                float time = Mathf.Repeat(Mathf.Lerp(start, end, phase.between) / clip.length - leader.cycleOffset, 1f);
                float distance = Mathf.Abs(Mathf.Repeat(time - wanted + 0.5f, 1f) - 0.5f);
                if (distance >= bestDistance) continue;
                best = time;
                bestDistance = distance;
            }
            return best;
        }

        /// <summary>Another kind of state (stop, turn, montage) took the base layer.</summary>
        public void Leave() => activeTree = null;

        /// <summary>Call once per frame.</summary>
        /// <param name="speed">The speed that drives the tree.</param>
        /// <param name="rate">How fast its clips play; less than 1 for a walk that is slower than the slowest clip, see <see cref="GaitPace"/>.</param>
        public void Tick(float speed, float rate = 1f)
        {
            activeSpeed = speed;
            if (!searched) FindRate();
            if (hasRate) graph.Controller.SetFloat(RateId, rate);
        }

        void FindRate()
        {
            searched = true;
            var controller = graph.Controller;
            for (int i = 0; i < controller.GetParameterCount() && !hasRate; i++) hasRate = controller.GetParameter(i).nameHash == RateId;
            if (!hasRate) Debug.LogWarning($"{name}: the Animator Controller has no parameter {RateParameter}, so the feet drag when it walks slowly. Choose Tools > LazyDude > Sync Blend Trees.", this);
        }

        /// <summary>Speed of the slowest clip in a tree that is not standing; 0 when there is none.</summary>
        public float SlowestWalk(string tree)
        {
            foreach (var sample in database.Tree(tree).samples) if (sample.speed > 0f) return sample.speed;
            return 0f;
        }

        /// <summary>Where the feet are now; false when no tree with footfalls plays.</summary>
        public bool TryGetPhase(out FootPhase phase)
        {
            phase = default;
            if (!TryGetLeader(out var clip, out float time)) return false;
            int a = PreviousMarker(clip, time), b = (a + 1) % clip.markers.Length;
            float start = clip.markers[a].time, end = clip.markers[b].time;
            if (end <= start) end += clip.length;
            if (time < start) time += clip.length;
            phase = new FootPhase { previous = clip.markers[a].foot, next = clip.markers[b].foot, between = Mathf.Clamp01((time - start) / (end - start)) };
            return true;
        }

        bool TryGetNormalizedTime(out float normalizedTime)
        {
            normalizedTime = 0f;
            if (activeTree == null) return false;
            var info = graph.Controller.GetCurrentAnimatorStateInfo(layer);
            if (info.shortNameHash != activeHash) return false;
            normalizedTime = Mathf.Repeat(info.normalizedTime, 1f);
            return true;
        }

        bool TryGetLeader(out ClipInfo clip, out float time)
        {
            clip = null; time = 0f;
            if (!TryGetNormalizedTime(out float n)) return false;
            var leader = Leader();
            clip = database.Clip(leader.clip);
            if (clip.markers.Length < 2) return false;
            time = Mathf.Repeat(n + leader.cycleOffset, 1f) * clip.length;
            return true;
        }

        /// <summary>The heaviest clip leads the group.</summary>
        TreeSample Leader()
        {
            var samples = database.Tree(activeTree).samples;
            int upper = 0;
            while (upper < samples.Length - 1 && samples[upper].speed < activeSpeed) upper++;
            int lower = Mathf.Max(0, upper - 1);
            float span = samples[upper].speed - samples[lower].speed;
            float weight = span > 0f ? Mathf.Clamp01((activeSpeed - samples[lower].speed) / span) : 1f;
            return samples[weight >= 0.5f ? upper : lower];
        }

        static int PreviousMarker(ClipInfo clip, float time)
        {
            for (int i = clip.markers.Length - 1; i >= 0; i--)
                if (clip.markers[i].time <= time) return i;
            return clip.markers.Length - 1;
        }
    }
}

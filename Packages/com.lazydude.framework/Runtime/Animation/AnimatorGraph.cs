using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace LazyDude.Animation
{
    /// <summary>
    /// Runs the Animator Controller as the lowest layer of a playable graph, so montages and other systems can put
    /// clips on top of it without states in the controller. Sits next to the Animator.
    /// <para>The Animator itself no longer has a controller while the game runs: use <see cref="Controller"/> to play
    /// states and to set layer weights and parameters.</para>
    /// </summary>
    [RequireComponent(typeof(Animator))]
    [NoAutoStaticsCleanup]
    public class AnimatorGraph : MonoBehaviour
    {
        /// <summary>Something that plays on top of the controller.</summary>
        public class Layer
        {
            internal Playable source;
            internal AvatarMask mask;
            internal float weight;
            internal AnimatorGraph graph;

            /// <summary>Share of the pose, 0 to 1.</summary>
            public float Weight
            {
                get => weight;
                set
                {
                    weight = Mathf.Clamp01(value);
                    int index = graph.layers.IndexOf(this);
                    if (index >= 0) graph.mixer.SetInputWeight(index + 1, weight);
                }
            }

            /// <summary>What plays. Setting it destroys the old one.</summary>
            public Playable Source
            {
                get => source;
                set
                {
                    var old = source;
                    source = value;
                    graph.Connect();
                    if (old.IsValid()) old.Destroy();
                }
            }
        }

        static AvatarMask wholeBody;

        // Saved, so that a copy of a running character has it too: the Animator it is copied from has no controller any more.
        [SerializeField, HideInInspector] RuntimeAnimatorController playedController;

        readonly List<Layer> layers = new List<Layer>();
        Animator animator;
        PlayableGraph graph;
        AnimatorControllerPlayable controller;
        AnimationLayerMixerPlayable mixer;
        AnimationPlayableOutput output;
        readonly List<AnimationScriptPlayable> jobs = new List<AnimationScriptPlayable>();

        /// <summary>The Animator.</summary>
        public Animator Animator { get { Build(); return animator; } }
        /// <summary>The running Animator Controller.</summary>
        public AnimatorControllerPlayable Controller { get { Build(); return controller; } }
        /// <summary>The graph, to create playables in.</summary>
        public PlayableGraph Graph { get { Build(); return graph; } }

        /// <summary>How much of the controller's pose is still seen below the layers that cover the whole body.</summary>
        public float ControllerShare
        {
            get
            {
                float share = 1f;
                foreach (var layer in layers) if (!layer.mask) share *= 1f - layer.weight;
                return share;
            }
        }

        void Awake()
        {
            Build();
            var clock = ActorClock.Of(this);
            if (clock) clock.ScaleChanged += scale => { if (graph.IsValid()) mixer.SetSpeed(scale); };
        }

        void OnDestroy() { if (graph.IsValid()) graph.Destroy(); }

        // Other components may ask before this one's Awake.
        void Build()
        {
            if (graph.IsValid()) return;
            animator = GetComponent<Animator>();
            graph = PlayableGraph.Create(name);
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            if (animator.runtimeAnimatorController) playedController = animator.runtimeAnimatorController;
            controller = AnimatorControllerPlayable.Create(graph, playedController);
            animator.runtimeAnimatorController = null;   // it would run a second time
            mixer = AnimationLayerMixerPlayable.Create(graph, 1);
            graph.Connect(controller, 0, mixer, 0);
            mixer.SetInputWeight(0, 1f);
            output = AnimationPlayableOutput.Create(graph, "Pose", animator);
            output.SetSourcePlayable(mixer);
            graph.Play();
        }

        /// <summary>Puts a playable on top of everything else, or right on top of the controller.</summary>
        /// <param name="source">Made in <see cref="Graph"/>.</param>
        /// <param name="mask">Part of the body; null for all of it.</param>
        /// <param name="weight">Share of the pose at the start.</param>
        /// <param name="lowest">Under all other layers, for what belongs to the locomotion, such as arms that carry something: a montage covers it, whichever began first.</param>
        public Layer AddLayer(Playable source, AvatarMask mask, float weight, bool lowest = false)
        {
            Build();
            var layer = new Layer { graph = this, source = source, mask = mask, weight = weight };
            layers.Insert(lowest ? 0 : layers.Count, layer);
            Connect();
            return layer;
        }

        /// <summary>Takes a layer away and destroys what it played.</summary>
        public void RemoveLayer(Layer layer)
        {
            if (!layers.Remove(layer) || !graph.IsValid()) return;
            Connect();
            if (layer.source.IsValid()) layer.source.Destroy();
        }

        /// <summary>
        /// Runs a job on the pose when all layers are in it, also those that are added later. Take it away with
        /// <see cref="RemoveJob"/> before the memory it uses is freed.
        /// </summary>
        public AnimationScriptPlayable AddJob<T>(T job) where T : struct, IAnimationJob
        {
            Build();
            var playable = AnimationScriptPlayable.Create(graph, job, 1);
            playable.SetInputWeight(0, 1f);
            jobs.Add(playable);
            ConnectJobs();
            return playable;
        }

        /// <summary>Takes a job away.</summary>
        public void RemoveJob(AnimationScriptPlayable job)
        {
            if (!jobs.Remove(job) || !graph.IsValid()) return;
            ConnectJobs();
            job.Destroy();
        }

        void ConnectJobs()
        {
            foreach (var job in jobs) graph.Disconnect(job, 0);
            Playable last = mixer;
            foreach (var job in jobs)
            {
                graph.Connect(last, 0, job, 0);
                last = job;
            }
            output.SetSourcePlayable(last);
        }

        void Connect()
        {
            if (!wholeBody) wholeBody = new AvatarMask { hideFlags = HideFlags.HideAndDontSave };
            for (int i = 1; i < mixer.GetInputCount(); i++) graph.Disconnect(mixer, i);
            mixer.SetInputCount(layers.Count + 1);
            for (int i = 0; i < layers.Count; i++)
            {
                graph.Connect(layers[i].source, 0, mixer, i + 1);
                mixer.SetInputWeight(i + 1, layers[i].weight);
                mixer.SetLayerMaskFromAvatarMask((uint)(i + 1), layers[i].mask ? layers[i].mask : wholeBody);
            }
        }
    }
}

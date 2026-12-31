using System;
using System.Collections.Generic;
using UnityEngine;

namespace LazyDude.Gameplay
{
    /// <summary>
    /// How an area looks: the mark before it strikes, the wave, what is thrown up, spikes that come out of the ground, and what is
    /// left behind. It holds no sizes of the area: those come from the <see cref="AreaAsset"/>, so many areas can share one look.
    /// Every part that is left empty is not there.
    /// </summary>
    [CreateAssetMenu(menuName = "LazyDude/Area Look", fileName = "AL_New")]
    public class AreaLook : ScriptableObject, IValidated
    {
        /// <summary>Lies on the ground until it strikes.</summary>
        [Header("Mark, before it strikes"), Tooltip("Lies on the ground until it strikes: a material with the shader LazyDude/Area Mark. Empty, or when the area does not warn: there is only the animation.")]
        public Material mark;
        /// <summary>The mark is filled from its middle; it is full when the area strikes.</summary>
        [Tooltip("The mark is filled from its middle, and is full at the moment it strikes.")]
        public bool markFills = true;
        /// <summary>Heard when it is there.</summary>
        [Tooltip("Heard when the mark is there.")]
        public OneShotSound startSound = new OneShotSound();

        /// <summary>The wave of an area that grows.</summary>
        [Header("Wave, while it grows"), Tooltip("The wave of an area that grows: a material with the shader LazyDude/Glow. It is as thick and as high as what strikes.")]
        public Material wave;

        /// <summary>Thrown up where it strikes.</summary>
        [Header("When it strikes"), Tooltip("Thrown up all over the ground at the moment it is struck: dust, sparks. Its own emission and shape do not count.")]
        public ParticleSystem dust;
        /// <summary>Particles of it for every square metre.</summary>
        [Min(0f), Tooltip("Particles of it for every square metre.")]
        public float dustPerSquareMetre = 4f;
        /// <summary>Played once in the middle.</summary>
        [Tooltip("Played once in the middle.")]
        public ParticleSystem burst;
        /// <summary>Heard in the middle.</summary>
        [Tooltip("Heard in the middle when it strikes.")]
        public OneShotSound strikeSound = new OneShotSound();
        /// <summary>Its light.</summary>
        [ColorUsage(false), Tooltip("Colour of its light.")]
        public Color light = Color.white;
        /// <summary>How bright. 0: no light.</summary>
        [Min(0f), Tooltip("How bright its light is at first. 0: none.")]
        public float lightIntensity;
        /// <summary>Seconds until the light is out.</summary>
        [Min(0.01f), Tooltip("Seconds until the light is out.")]
        public float lightFades = 0.35f;
        /// <summary>Degrees that the cameras shake.</summary>
        [Range(0f, 3f), Tooltip("Degrees that a camera beside it shakes: 0.1 is just felt, 1 is a lot. It is half as strong 10 m away.")]
        public float shakes;
        /// <summary>Seconds that the cameras shake.</summary>
        [Min(0f), Tooltip("Seconds until the picture stands still.")]
        public float shakesFor = 0.35f;

        /// <summary>What comes out of the ground; one of them each time.</summary>
        [Header("Spikes, out of the ground"), Tooltip("What comes out of the ground, one of these each time. They stand on their origin, 1 m high at size 1. Nobody bumps into them.")]
        public Mesh[] spikes = Array.Empty<Mesh>();
        /// <summary>Material of the spikes.</summary>
        [Tooltip("Their material. Enable GPU Instancing on it.")]
        public Material spikeMaterial;
        /// <summary>Spikes for every square metre.</summary>
        [Min(0f), Tooltip("How many for every square metre, at most 200 together.")]
        public float spikesPerSquareMetre = 1.5f;
        /// <summary>They only stand at the edge.</summary>
        [Tooltip("They only stand at the outer edge.")]
        public bool spikesAtEdge;
        /// <summary>Metres that they are high.</summary>
        [Tooltip("Metres that the smallest and the biggest one are high.")]
        public FloatRange spikeHeight = new FloatRange(0.7f, 1.4f);
        /// <summary>Degrees that they lean outward at most.</summary>
        [Range(0f, 60f), Tooltip("Degrees that they lean at most, away from the middle.")]
        public float spikesLean = 20f;
        /// <summary>Seconds until they are out.</summary>
        [Min(0.01f), Tooltip("Seconds that one needs to come out. It begins when it is struck there.")]
        public float spikesRise = 0.08f;
        /// <summary>Seconds that they stand.</summary>
        [Min(0f), Tooltip("Seconds that they stand.")]
        public float spikesStay = 1f;
        /// <summary>Seconds until they are gone again.</summary>
        [Min(0.01f), Tooltip("Seconds that they need to go back into the ground.")]
        public float spikesSink = 0.5f;

        /// <summary>What is left on the ground.</summary>
        [Header("Left behind"), Tooltip("What is left on the ground, such as cracks: a material with the shader LazyDude/Area Mark.")]
        public Material leftover;
        /// <summary>Seconds that it stays.</summary>
        [Min(0f), Tooltip("Seconds that it stays as it is.")]
        public float leftoverStays = 4f;
        /// <summary>Seconds until it is gone.</summary>
        [Min(0.01f), Tooltip("Seconds that it needs to fade then.")]
        public float leftoverFades = 2f;

        /// <summary>It has spikes.</summary>
        public bool HasSpikes => spikes.Length > 0 && spikeMaterial && spikesPerSquareMetre > 0f;

        void IValidated.Validate(List<string> problems)
        {
            if (spikes.Length > 0 && !spikeMaterial) problems.Add("The spikes have no material, so nobody sees them. Choose Spike Material.");
            if (spikeMaterial && !spikeMaterial.enableInstancing) problems.Add($"{spikeMaterial.name} draws no spikes: turn on Enable GPU Instancing in that material.");
            if (Array.Exists(spikes, s => !s)) problems.Add("One of the Spikes is empty. Choose a mesh or remove it.");
            if (!spikeHeight.IsSound || spikeHeight.min <= 0f) problems.Add("Spike Height: both numbers have to be above 0 and the first one the smaller.");
            foreach (var material in new[] { mark, leftover })
                if (material && material.shader.name != AreaView.MarkShader) problems.Add($"{material.name} does not know the shape of the area. Give it the shader {AreaView.MarkShader}.");
        }
    }
}

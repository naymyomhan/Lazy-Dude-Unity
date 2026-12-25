using System;
using System.Collections.Generic;
using LazyDude.Tags;
using UnityEngine;

namespace LazyDude.Abilities
{
    /// <summary>Where and why a cue is shown.</summary>
    public readonly struct CueContext
    {
        /// <summary>The cue.</summary>
        public readonly GameplayTag Tag;
        /// <summary>The character it is shown on.</summary>
        public readonly AbilitySystemComponent Target;
        /// <summary>Who caused it and where; never null.</summary>
        public readonly EffectContext Effect;

        /// <summary>Describes one showing.</summary>
        public CueContext(GameplayTag tag, AbilitySystemComponent target, EffectContext effect)
            => (Tag, Target, Effect) = (tag, target, effect ?? new EffectContext());

        /// <summary>Where it hit; the character's position when it hit nowhere in particular.</summary>
        public Vector3 Position => Effect.point ?? Target.transform.position;
        /// <summary>Looks out of the surface that was hit.</summary>
        public Quaternion Rotation => Effect.point.HasValue && Effect.normal != Vector3.zero ? Quaternion.LookRotation(Effect.normal) : Target.transform.rotation;
    }

    /// <summary>
    /// One thing that a cue shows or plays. Derive from it and mark the class [Serializable]; it then appears in the
    /// cue library. All characters share the object, so it must not remember anything about one of them.
    /// </summary>
    [Serializable] public abstract class CueAction
    {
        /// <summary>Something happened once: a hit, or one tick of a burning effect.</summary>
        public virtual void OnExecute(in CueContext context) { }
        /// <summary>Something lasting begins. What is returned comes back in <see cref="OnRemove"/>.</summary>
        public virtual object OnAdd(in CueContext context) => null;
        /// <summary>Something lasting is over.</summary>
        public virtual void OnRemove(in CueContext context, object state) { }
    }

    /// <summary>Plays a sound.</summary>
    [Serializable] public class SoundCue : CueAction
    {
        /// <summary>When it plays.</summary>
        public CueMoment when;
        /// <summary>What is played.</summary>
        public OneShotSound sound = new OneShotSound();

        /// <inheritdoc/>
        public override void OnExecute(in CueContext context) { if (when == CueMoment.Execute) sound.Play(context.Position); }
        /// <inheritdoc/>
        public override object OnAdd(in CueContext context) { if (when == CueMoment.Begin) sound.Play(context.Position); return null; }
        /// <inheritdoc/>
        public override void OnRemove(in CueContext context, object state) { if (when == CueMoment.End && context.Target) sound.Play(context.Position); }
    }

    /// <summary>Which moment of a cue an action belongs to.</summary>
    public enum CueMoment
    {
        /// <summary>A single event, or one tick of a periodic effect.</summary>
        Execute,
        /// <summary>A lasting effect begins.</summary>
        Begin,
        /// <summary>A lasting effect is over.</summary>
        End,
    }

    /// <summary>Shows a particle effect: once, or as long as a lasting effect stays.</summary>
    [Serializable] public class ParticleCue : CueAction
    {
        /// <summary>The effect.</summary>
        public ParticleSystem effect;
        /// <summary>Shown while a lasting effect stays, instead of once.</summary>
        [Tooltip("Shown as long as a lasting effect stays; use a looping effect. Off: shown once, where it hit.")]
        public bool lasting;
        /// <summary>Bone it is attached to while it lasts.</summary>
        [Tooltip("Bone it is attached to while it lasts, on humanoid characters.")]
        public HumanBodyBones bone = HumanBodyBones.Spine;

        /// <inheritdoc/>
        public override void OnExecute(in CueContext context) { if (!lasting) OneShot.Play(effect, context.Position, context.Rotation); }

        /// <inheritdoc/>
        public override object OnAdd(in CueContext context)
        {
            if (!lasting) return null;
            var animator = context.Target.GetComponentInChildren<Animator>();
            var place = animator && animator.isHuman ? animator.GetBoneTransform(bone) : null;
            if (!place) place = context.Target.transform;
            return OneShot.Play(effect, place.position, context.Target.transform.rotation, place);
        }

        /// <inheritdoc/>
        public override void OnRemove(in CueContext context, object state) => OneShot.Stop(state as ParticleSystem);
    }

    /// <summary>A lasting cue that is shown now.</summary>
    public class ActiveCue
    {
        internal readonly List<(CueAction action, object state)> running = new List<(CueAction, object)>();
        /// <summary>Where and why.</summary>
        public CueContext Context { get; internal set; }
    }
}

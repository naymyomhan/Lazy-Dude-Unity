using System;
using System.Collections.Generic;
using LazyDude.Animation;
using LazyDude.Gameplay;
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

    /// <summary>What a lasting particle effect is attached to.</summary>
    public enum CuePlace
    {
        /// <summary>A bone.</summary>
        Bone,
        /// <summary>Along what the character holds, such as a blade (<see cref="IHeldLine"/>). Without one it is the bone.</summary>
        HeldItem,
    }

    /// <summary>Shows a particle effect: once, or as long as a lasting effect stays.</summary>
    [Serializable] public class ParticleCue : CueAction
    {
        /// <summary>The effect.</summary>
        public ParticleSystem effect;
        /// <summary>Shown while a lasting effect stays, instead of once.</summary>
        [Tooltip("Shown as long as a lasting effect stays; use a looping effect. Off: shown once, where it hit.")]
        public bool lasting;
        /// <summary>What it is attached to while it lasts.</summary>
        [Tooltip("What it is attached to while it lasts. Held Item: in the middle of the blade or shaft, with its Z axis along it and scaled in Z to its length in metres. Give the effect a shape that is 1 m long in Z and the Scaling Mode Shape, so that it fits every weapon.")]
        public CuePlace on;
        /// <summary>Bone it is attached to while it lasts.</summary>
        [Tooltip("Bone it is attached to while it lasts, on humanoid characters.")]
        public HumanBodyBones bone = HumanBodyBones.Spine;

        /// <inheritdoc/>
        public override void OnExecute(in CueContext context) { if (!lasting) OneShot.Play(effect, context.Position, context.Rotation); }

        /// <inheritdoc/>
        public override object OnAdd(in CueContext context)
        {
            if (!lasting) return null;
            if (on == CuePlace.HeldItem && context.Target.GetComponentInChildren<IHeldLine>() is Component held)
            {
                ((IHeldLine)held).GetLine(out var from, out var to);
                if (to == from) return OneShot.Play(effect, from, held.transform.rotation, held.transform);
                var along = OneShot.Play(effect, (from + to) * 0.5f, Quaternion.LookRotation(to - from), held.transform);
                if (!along) return null;
                var size = along.transform.localScale;
                along.transform.localScale = new Vector3(size.x, size.y, size.z * Vector3.Distance(from, to) / held.transform.lossyScale.y);
                return along;
            }
            var animator = context.Target.GetComponentInChildren<Animator>();
            var place = animator && animator.isHuman ? animator.GetBoneTransform(bone) : null;
            if (!place) place = context.Target.transform;
            return OneShot.Play(effect, place.position, context.Target.transform.rotation, place);
        }

        /// <inheritdoc/>
        public override void OnRemove(in CueContext context, object state) => OneShot.Stop(state as ParticleSystem);
    }

    /// <summary>Whom a cue is meant for that goes to the eyes or the hands of a player.</summary>
    public enum CueFeeler
    {
        /// <summary>The one it is shown on, for example who is hit.</summary>
        Target,
        /// <summary>The one who caused it, for example who strikes.</summary>
        Instigator,
        /// <summary>Both of them.</summary>
        Both,
        /// <summary>Everybody who is near, for example when something huge stamps on the ground.</summary>
        Near,
    }

    /// <summary>What a player does not see or hear, but feels.</summary>
    [Serializable] public abstract class FeltCue : CueAction
    {
        /// <summary>Who feels it.</summary>
        public CueFeeler who;
        /// <summary>For those who are near.</summary>
        [Tooltip("Only for Near. Metres from the place: full up to the first number, nothing any more from the second on.")]
        public FloatRange fade = new FloatRange(4f, 12f);

        /// <summary>How much of it somebody feels: 0 nothing, 1 all of it.</summary>
        /// <param name="feeler">The character.</param>
        /// <param name="place">Where he is, or his camera.</param>
        protected float ShareOf(in CueContext context, GameObject feeler, Vector3 place)
        {
            if (who == CueFeeler.Near) return 1f - Mathf.InverseLerp(fade.min, fade.max, Vector3.Distance(place, context.Position));
            if (!feeler) return 0f;
            bool target = context.Target && context.Target.gameObject == feeler, instigator = context.Effect.instigator && context.Effect.instigator.gameObject == feeler;
            return who != CueFeeler.Instigator && target || who != CueFeeler.Target && instigator ? 1f : 0f;
        }
    }

    /// <summary>Shakes the picture of whoever feels it. His camera needs a <see cref="CameraShake"/>.</summary>
    [Serializable] public class ShakeCue : FeltCue
    {
        /// <summary>How far.</summary>
        [Tooltip("Degrees the first swing goes, for every Strength of the context. 0.1 is just felt, 1 is a lot.")]
        public AnimationCurve degrees = AnimationCurve.Constant(0f, 1f, 0.3f);
        /// <summary>How long.</summary>
        [Tooltip("Seconds until the picture stands still, for every Strength of the context.")]
        public AnimationCurve seconds = AnimationCurve.Constant(0f, 1f, 0.2f);
        /// <summary>How fast.</summary>
        [Tooltip("Swings per second: 12 for a blow, less for something huge.")]
        [Range(2f, 30f)] public float frequency = 12f;

        /// <inheritdoc/>
        public override void OnExecute(in CueContext context)
        {
            float strength = context.Effect.strength;
            foreach (var camera in CameraShake.All)
                camera.Shake(degrees.Evaluate(strength) * ShareOf(context, camera.Owner, camera.transform.position), seconds.Evaluate(strength), frequency);
        }
    }

    /// <summary>Lets the gamepad of whoever feels it tremble. The character needs a <see cref="Rumble"/>.</summary>
    [Serializable] public class RumbleCue : FeltCue
    {
        /// <summary>The heavy motor.</summary>
        [Tooltip("The heavy motor, 0 to 1, for every Strength of the context. It is felt as a thud.")]
        public AnimationCurve low = AnimationCurve.Constant(0f, 1f, 0.5f);
        /// <summary>The light motor.</summary>
        [Tooltip("The light motor, 0 to 1, for every Strength of the context. It is felt as a buzz.")]
        public AnimationCurve high = AnimationCurve.Constant(0f, 1f, 0.3f);
        /// <summary>How long.</summary>
        [Tooltip("Seconds, for every Strength of the context. Less than 0.05 is hardly felt.")]
        public AnimationCurve seconds = AnimationCurve.Constant(0f, 1f, 0.1f);

        /// <inheritdoc/>
        public override void OnExecute(in CueContext context)
        {
            float strength = context.Effect.strength;
            foreach (var hand in Rumble.All)
            {
                float share = ShareOf(context, hand.gameObject, hand.transform.position);
                hand.Tremble(low.Evaluate(strength) * share, high.Evaluate(strength) * share, seconds.Evaluate(strength));
            }
        }
    }

    /// <summary>A lasting cue that is shown now.</summary>
    public class ActiveCue
    {
        internal readonly List<(CueAction action, object state)> running = new List<(CueAction, object)>();
        /// <summary>Where and why.</summary>
        public CueContext Context { get; internal set; }
    }
}

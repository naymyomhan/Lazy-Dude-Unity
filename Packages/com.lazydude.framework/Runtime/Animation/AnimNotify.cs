using System;
using LazyDude.Tags;
using UnityEngine;

namespace LazyDude.Animation
{
    /// <summary>Where and when a notify of a montage fires.</summary>
    public readonly struct NotifyContext
    {
        /// <summary>The player of the character.</summary>
        public readonly MontagePlayer Player;
        /// <summary>This run of the montage.</summary>
        public readonly MontagePlayback Playback;
        /// <summary>Where in this frame the notify lies: 0 at its start, 1 at its end.</summary>
        public readonly float FrameFraction;
        /// <summary>In <see cref="AnimNotifyState.OnTick"/>: how long the window was open since the tick before, in seconds of the character. All ticks together make the whole window, at any frame rate.</summary>
        public readonly float Seconds;

        /// <summary>Describes one moment of a montage.</summary>
        public NotifyContext(MontagePlayer player, MontagePlayback playback, float frameFraction, float seconds = 0f)
            => (Player, Playback, FrameFraction, Seconds) = (player, playback, frameFraction, seconds);

        /// <summary>The character's object.</summary>
        public GameObject Owner => Player.gameObject;
        /// <summary>A component or interface of the character; false when it has none.</summary>
        public bool TryGet<T>(out T component) => Player.TryGetComponent(out component);
    }

    /// <summary>
    /// Something that happens at a moment of a montage. Derive from it to add your own kind; it then appears in the
    /// Montage Editor. All characters share the object, so it must not remember anything about one of them.
    /// </summary>
    [Serializable] public abstract class AnimNotify
    {
        /// <summary>Seconds of the clip of the section.</summary>
        public float time;

        /// <summary>Text on the timeline; null shows the name of the kind.</summary>
        public virtual string Label => null;
        /// <summary>What is wrong with the settings, for the editor; null when nothing is.</summary>
        public virtual string Problem => null;
        /// <summary>The montage reached the time.</summary>
        public virtual void OnNotify(in NotifyContext context) { }
    }

    /// <summary>Something that lasts for a while of a montage. The end always comes, also when the montage is interrupted.</summary>
    [Serializable] public abstract class AnimNotifyState : AnimNotify
    {
        /// <summary>Shortest window; one without length would open and never close.</summary>
        public const float Shortest = 1f / 60f;

        /// <summary>Seconds.</summary>
        public float duration = 0.2f;

        /// <summary>Seconds of the clip at the end of the window.</summary>
        public float End => time + duration;

        /// <summary>The window opens. What is returned comes back in the other calls.</summary>
        public virtual object OnBegin(in NotifyContext context) => null;
        /// <summary>Every frame between opening and closing.</summary>
        public virtual void OnTick(in NotifyContext context, object state) { }
        /// <summary>The window closes, by itself or because the montage was interrupted.</summary>
        public virtual void OnEnd(in NotifyContext context, object state) { }
    }

    /// <summary>
    /// A window during which an edge sweeps through space, such as a blade or a fist. The Montage Editor draws its path,
    /// and how thick it is at the moment that is shown.
    /// </summary>
    public interface ISweepNotify
    {
        /// <summary>
        /// The two ends of the edge: names of objects on the character or the item it holds, or of
        /// <see cref="HumanBodyBones"/> such as "LeftHand".
        /// </summary>
        (string start, string end) Edge { get; }

        /// <summary>Metres around the edge that belong to it. 0: a line.</summary>
        /// <param name="item">What the character of the picture holds; null when it holds nothing.</param>
        float RadiusWith(GameObject item) => 0f;
    }

    /// <summary>How the Montage Editor shows a kind of notify.</summary>
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class AnimNotifyInfoAttribute : Attribute
    {
        /// <summary>Name in the menus.</summary>
        public string Name { get; }
        /// <summary>Track it lies on; notifies with the same track share a row.</summary>
        public string Track { get; set; }
        /// <summary>Bar colour as #RRGGBB.</summary>
        public string Color { get; set; } = "#468C64";
        /// <summary>What it does.</summary>
        public string Description { get; set; } = "";
        /// <summary>Names the kind.</summary>
        public AnimNotifyInfoAttribute(string name) => Name = Track = name;
    }

    /// <summary>Tells the character something as a tag: <see cref="MontagePlayer.EventReceived"/>.</summary>
    [Serializable, AnimNotifyInfo("Event", Track = "Events", Color = "#468C64", Description = "Sends a tag to the character's code.")]
    public class EventNotify : AnimNotify
    {
        /// <summary>The event.</summary>
        [TagFilter("Event")] public GameplayTag tag;

        /// <inheritdoc/>
        public override string Label => tag.IsValid ? tag.ShortName : null;
        /// <inheritdoc/>
        public override string Problem => tag.IsValid ? null : "Choose the event's tag.";
        /// <inheritdoc/>
        public override void OnNotify(in NotifyContext context) => context.Player.SendEvent(tag);
    }

    /// <summary>Gives the character tags while it is open. Needs an <see cref="IGameplayTagOwner"/> on the character.</summary>
    [Serializable, AnimNotifyInfo("Tag Window", Track = "Tags", Color = "#AA8C28", Description = "The character has these tags while the window is open.")]
    public class TagWindowNotify : AnimNotifyState
    {
        /// <summary>The tags.</summary>
        public GameplayTagContainer tags = new GameplayTagContainer();

        /// <inheritdoc/>
        public override string Label => tags.IsEmpty ? null : tags.ToString();
        /// <inheritdoc/>
        public override string Problem => tags.IsEmpty ? "Add the tags the character gets." : null;
        /// <inheritdoc/>
        public override object OnBegin(in NotifyContext context)
        {
            if (!context.TryGet(out IGameplayTagOwner owner)) return null;
            owner.Tags.Add(tags);
            return owner;
        }
        /// <inheritdoc/>
        public override void OnEnd(in NotifyContext context, object state) => (state as IGameplayTagOwner)?.Tags.Remove(tags);
    }

    /// <summary>Plays one of several clips at the character.</summary>
    [Serializable, AnimNotifyInfo("Sound", Track = "Sound", Color = "#5678A0", Description = "Plays one of the clips, chosen at random.")]
    public class SoundNotify : AnimNotify
    {
        /// <summary>What is played.</summary>
        public OneShotSound sound = new OneShotSound();

        /// <inheritdoc/>
        public override string Label => sound.clips.Length > 0 && sound.clips[0] ? sound.clips[0].name : null;
        /// <inheritdoc/>
        public override string Problem => sound.clips.Length == 0 || Array.Exists(sound.clips, c => !c) ? "Add an audio clip." : null;
        /// <inheritdoc/>
        public override void OnNotify(in NotifyContext context) => sound.Play(context.Owner.transform.position);
    }

    /// <summary>Spawns a particle effect at a bone.</summary>
    [Serializable, AnimNotifyInfo("Effect", Track = "Effects", Color = "#A0567E", Description = "Spawns a particle effect at a bone.")]
    public class EffectNotify : AnimNotify
    {
        /// <summary>The effect; it is taken away once it has played.</summary>
        public ParticleSystem effect;
        /// <summary>Where it starts.</summary>
        public HumanBodyBones bone = HumanBodyBones.Hips;
        /// <summary>Offset from the bone, in the character's directions.</summary>
        public Vector3 offset;
        /// <summary>Whether it moves with the bone.</summary>
        public bool attached;

        /// <inheritdoc/>
        public override string Label => effect ? effect.name : null;
        /// <inheritdoc/>
        public override string Problem => effect ? null : "Choose the effect.";
        /// <inheritdoc/>
        public override void OnNotify(in NotifyContext context)
        {
            var root = context.Player.AnimatedRoot;
            var place = context.Player.Animator.isHuman ? context.Player.Animator.GetBoneTransform(bone) : root;
            if (!place) place = root;
            OneShot.Play(effect, place.position + root.rotation * offset, root.rotation, attached ? place : null);
        }
    }
}

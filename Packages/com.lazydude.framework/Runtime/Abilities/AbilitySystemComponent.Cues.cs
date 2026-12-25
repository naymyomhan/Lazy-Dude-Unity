using System;
using System.Collections.Generic;
using LazyDude.Gameplay;
using LazyDude.Tags;
using UnityEngine;

namespace LazyDude.Abilities
{
    // The cues of the character.
    public partial class AbilitySystemComponent
    {
        [Tooltip("What the cues of the effects look and sound like.")]
        [SerializeField] GameplayCueLibrary cueLibrary;

        readonly List<ActiveCue> activeCues = new List<ActiveCue>();

        /// <summary>What the cues look and sound like.</summary>
        public GameplayCueLibrary CueLibrary { get => cueLibrary; set => cueLibrary = value; }
        /// <summary>The lasting cues that are shown now.</summary>
        public IReadOnlyList<ActiveCue> ActiveCues => activeCues;
        /// <summary>A cue was shown once; also when the library has nothing for it.</summary>
        public event Action<CueContext> CueExecuted;

        /// <summary>Shows a cue once.</summary>
        public void ExecuteCue(GameplayTag tag, EffectContext context = null)
        {
            var cue = new CueContext(tag, this, context);
            CueExecuted?.Invoke(cue);
            if (Entry(cue) is not { } entry) return;
            foreach (var action in entry.actions) action?.OnExecute(cue);
        }

        /// <summary>Shows a cue until <see cref="RemoveCue"/>.</summary>
        public ActiveCue AddCue(GameplayTag tag, EffectContext context = null)
        {
            var cue = new ActiveCue { Context = new CueContext(tag, this, context) };
            activeCues.Add(cue);
            if (Entry(cue.Context) is { } entry)
                foreach (var action in entry.actions) if (action != null) cue.running.Add((action, action.OnAdd(cue.Context)));
            return cue;
        }

        /// <summary>Takes a lasting cue away.</summary>
        public void RemoveCue(ActiveCue cue)
        {
            if (!activeCues.Remove(cue)) return;
            foreach (var (action, state) in cue.running) action.OnRemove(cue.Context, state);
        }

        /// <summary>Shows a cue once where the character stands, for the surface below it. In the air there is none.</summary>
        public void ExecuteCueOnGround(GameplayTag tag)
        {
            var context = new EffectContext { instigator = this, point = transform.position };
            if (cueLibrary && cueLibrary.surfaces && cueLibrary.surfaces.Below(transform.position, out var hit, out context.surface))
                (context.point, context.normal, context.collider) = (hit.point, hit.normal, hit.collider);
            ExecuteCue(tag, context);
        }

        GameplayCueLibrary.Entry Entry(in CueContext cue)
        {
            if (!cueLibrary) return null;
            var hit = cue.Effect;
            if (!hit.surface.IsValid)
            {
                if (hit.collider && cueLibrary.surfaces) hit.surface = cueLibrary.surfaces.At(hit.collider, cue.Position);
                else if (GetComponentInParent<SurfaceOverride>() is { } own) hit.surface = own.Surface;
            }
            return cueLibrary.Find(cue.Tag, hit.surface);
        }
    }
}

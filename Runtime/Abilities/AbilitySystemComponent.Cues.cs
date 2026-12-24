using System;
using System.Collections.Generic;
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
            if (Entry(tag) is not { } entry) return;
            foreach (var action in entry.actions) action?.OnExecute(cue);
        }

        /// <summary>Shows a cue until <see cref="RemoveCue"/>.</summary>
        public ActiveCue AddCue(GameplayTag tag, EffectContext context = null)
        {
            var cue = new ActiveCue { Context = new CueContext(tag, this, context) };
            activeCues.Add(cue);
            if (Entry(tag) is { } entry)
                foreach (var action in entry.actions) if (action != null) cue.running.Add((action, action.OnAdd(cue.Context)));
            return cue;
        }

        /// <summary>Takes a lasting cue away.</summary>
        public void RemoveCue(ActiveCue cue)
        {
            if (!activeCues.Remove(cue)) return;
            foreach (var (action, state) in cue.running) action.OnRemove(cue.Context, state);
        }

        GameplayCueLibrary.Entry Entry(GameplayTag tag) => cueLibrary ? cueLibrary.Find(tag) : null;
    }
}

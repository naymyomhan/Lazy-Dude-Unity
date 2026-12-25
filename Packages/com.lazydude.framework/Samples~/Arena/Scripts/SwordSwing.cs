using System;
using System.Collections.Generic;
using LazyDude.Abilities;
using LazyDude.Animation;
using UnityEngine;

namespace LazyDude.Samples
{
    /// <summary>
    /// A montage event of this sample: while it is open, the sword hits what it touches. Every class like this one shows
    /// up in the Montage Editor by itself.
    /// </summary>
    [Serializable, AnimNotifyInfo("Sword Swing", Color = "#AA4641", Description = "The sword hits everything it touches, once each.")]
    public class SwordSwing : AnimNotifyState
    {
        [Tooltip("What a hit does. It gets the damage below as Data.Damage.")] public GameplayEffect effect;
        [Min(0f)] public float damage = 20f;
        [Tooltip("Push of a hit in N·s.")] [Min(0f)] public float impulse = 45f;
        [Tooltip("Whoever is hit falls to the ground.")] public bool knocksDown;

        public override string Label => $"{damage:0} damage";
        public override string Problem => effect ? null : "Choose the effect of a hit.";

        public override object OnBegin(in NotifyContext context) => new HashSet<IHittable>();

        public override void OnTick(in NotifyContext context, object state)
        {
            if (context.TryGet(out Fighter fighter)) fighter.Sweep(this, (HashSet<IHittable>)state);
        }
    }
}

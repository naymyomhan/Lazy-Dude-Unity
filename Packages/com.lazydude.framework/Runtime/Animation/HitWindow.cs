using System;
using LazyDude.Gameplay;
using UnityEngine;

namespace LazyDude.Animation
{
    /// <summary>Somebody whose blows hit what they touch. A component of the character; the hit windows of its montages need it.</summary>
    public interface IHitOwner
    {
        /// <summary>Finds what its windows touch.</summary>
        HitSweeps Hits { get; }
        /// <summary>How big it is, 1 as its clips were made. The areas grow with it.</summary>
        float Size { get; }
        /// <summary>What it holds in its hand; null when that is nothing.</summary>
        IHitWeapon Weapon { get; }
        /// <summary>A hit window opens.</summary>
        /// <returns>Decides what becomes of those it touches; null: it hits nobody now.</returns>
        ISweepHandler Strike();
        /// <summary>How the way of the weapon is drawn during the window that opens now; null: not at all.</summary>
        TrailLook Trail => null;
    }

    /// <summary>Something in a hand that strikes, such as a sword. A component of what is held.</summary>
    public interface IHitWeapon
    {
        /// <summary>The object.</summary>
        GameObject Object { get; }
        /// <summary>The end of its edge near the hand. Call the object TraceStart, so that the Montage Editor finds it.</summary>
        Transform EdgeStart { get; }
        /// <summary>The far end of its edge. Call the object TraceEnd, so that the Montage Editor finds it.</summary>
        Transform EdgeEnd { get; }
        /// <summary>Metres around the edge that hit, for a character of size 1.</summary>
        float HitRadius { get; }
    }

    /// <summary>
    /// A window in which an attack hits what its area touches. A new window can hit the same target again; windows that overlap
    /// are one <see cref="Blow"/>. The character needs an <see cref="IHitOwner"/>, which says what a hit does.
    /// </summary>
    [Serializable] public abstract class HitWindowNotify : AnimNotifyState, ISweepNotify
    {
        /// <inheritdoc/>
        public abstract (string start, string end) Edge { get; }
        /// <inheritdoc/>
        public abstract float RadiusWith(GameObject item);
        /// <summary>What strikes, as it is now; null: nothing.</summary>
        protected abstract HitArea? AreaOf(IHitOwner owner, in NotifyContext context);

        /// <inheritdoc/>
        public override object OnBegin(in NotifyContext context)
            => context.TryGet(out IHitOwner owner) && owner.Strike() is { } handler && AreaOf(owner, context) is { } area ? owner.Hits.Begin(area, handler, context.FrameFraction) : null;

        /// <inheritdoc/>
        public override void OnEnd(in NotifyContext context, object state)
        {
            if (state is HitSweeps.Window window && context.TryGet(out IHitOwner owner)) owner.Hits.End(window, context.FrameFraction);
        }
    }

    /// <summary>The weapon in the right hand hits what its area touches.</summary>
    [Serializable, AnimNotifyInfo("Weapon Trace", Color = "#AA4641", Description = "The weapon in the hand hits. A new window can hit the same target again; windows that overlap are one blow.")]
    public class WeaponTraceNotify : HitWindowNotify
    {
        /// <summary>Metres around the edge that hit, for a character of size 1; 0 for what the weapon says.</summary>
        [Tooltip("Metres around the blade that hit, for a character of size 1. 0: the Hit Radius of the weapon.")]
        [Min(0f)] public float radius;

        /// <inheritdoc/>
        public override (string start, string end) Edge => ("TraceStart", "TraceEnd");
        /// <inheritdoc/>
        public override float RadiusWith(GameObject item) => radius > 0f ? radius : item && item.TryGetComponent(out IHitWeapon weapon) ? weapon.HitRadius : 0f;
        /// <inheritdoc/>
        protected override HitArea? AreaOf(IHitOwner owner, in NotifyContext context)
            => owner.Weapon is { } weapon ? new HitArea(HumanBodyBones.RightHand, weapon.Object.transform, weapon.EdgeStart.position, weapon.EdgeEnd.position, radius > 0f ? radius : weapon.HitRadius, owner.Size) : null;

        /// <inheritdoc/>
        public override object OnBegin(in NotifyContext context)
        {
            object window = base.OnBegin(context);
            if (window != null && context.TryGet(out IHitOwner owner) && owner.Trail is { } look && look) WeaponTrail.Of(owner.Weapon.Object, owner.Weapon.EdgeStart, owner.Weapon.EdgeEnd).Open(look);
            return window;
        }

        /// <inheritdoc/>
        public override void OnEnd(in NotifyContext context, object state)
        {
            base.OnEnd(context, state);
            if (context.TryGet(out IHitOwner owner) && owner.Weapon is { } weapon && weapon.Object.TryGetComponent(out WeaponTrail trail)) trail.Close();
        }
    }

    /// <summary>A part of a body that strikes by itself.</summary>
    public enum StrikingLimb
    {
        /// <summary>The left fist.</summary>
        LeftHand,
        /// <summary>The right fist.</summary>
        RightHand,
        /// <summary>The left foot.</summary>
        LeftFoot,
        /// <summary>The right foot.</summary>
        RightFoot,
    }

    /// <summary>A fist or a foot hits what its area touches.</summary>
    [Serializable, AnimNotifyInfo("Body Trace", Color = "#C0683C", Description = "A fist or a foot hits. Choose the part of the body that strikes in the clip. A new window can hit the same target again; windows that overlap are one blow.")]
    public class BodyTraceNotify : HitWindowNotify
    {
        /// <summary>What strikes.</summary>
        public StrikingLimb limb;
        /// <summary>Metres around it that hit, for a character of size 1.</summary>
        [Tooltip("Metres around the fist or the foot that hit, for a character of size 1.")]
        [Min(0.01f)] public float radius = 0.2f;

        /// <summary>The bone that strikes. The import of the clip records its path (Recorded Bones of the Animation Database).</summary>
        public HumanBodyBones Bone => limb switch
        {
            StrikingLimb.LeftHand => HumanBodyBones.LeftHand,
            StrikingLimb.RightHand => HumanBodyBones.RightHand,
            StrikingLimb.LeftFoot => HumanBodyBones.LeftFoot,
            _ => HumanBodyBones.RightFoot,
        };

        // From the wrist to the knuckles, from the ankle to the toes.
        HumanBodyBones Tip => limb switch
        {
            StrikingLimb.LeftHand => HumanBodyBones.LeftMiddleProximal,
            StrikingLimb.RightHand => HumanBodyBones.RightMiddleProximal,
            StrikingLimb.LeftFoot => HumanBodyBones.LeftToes,
            _ => HumanBodyBones.RightToes,
        };

        /// <inheritdoc/>
        public override (string start, string end) Edge => (Bone.ToString(), Tip.ToString());
        /// <inheritdoc/>
        public override float RadiusWith(GameObject item) => radius;

        /// <inheritdoc/>
        protected override HitArea? AreaOf(IHitOwner owner, in NotifyContext context)
        {
            var animator = context.Player.Animator;
            Transform bone = animator.GetBoneTransform(Bone), tip = animator.GetBoneTransform(Tip);
            return new HitArea(Bone, bone, bone.position, (tip ? tip : bone).position, radius, owner.Size);
        }
    }
}

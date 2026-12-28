using System;
using LazyDude.Gameplay;
using UnityEngine;

namespace LazyDude.Animation
{
    /// <summary>
    /// Lets projectiles go: the first one where it opens, the others evenly until it closes. When the montage is cut short, those
    /// that are still to come do not. The character needs an <see cref="ILauncher"/>.
    /// </summary>
    [Serializable, AnimNotifyInfo("Launch", Color = "#3F8FB0", Description = "Lets projectiles go: the first one where the window opens, the others evenly until it closes. The character needs an ILauncher, which says whom at.")]
    public class LaunchWindow : AnimNotifyState
    {
        /// <summary>What flies.</summary>
        public ProjectileAsset projectile;
        /// <summary>Where it starts.</summary>
        public HumanBodyBones bone = HumanBodyBones.RightHand;
        /// <summary>Offset from the bone, in the character's directions.</summary>
        [Tooltip("Offset from the bone, in the character's directions.")]
        public Vector3 offset;
        /// <summary>How many.</summary>
        [Min(1)] public int count = 1;
        /// <summary>Degrees between the way of the first one and that of the last one.</summary>
        [Range(-180f, 180f), Tooltip("Degrees between the way of the first one and that of the last one, from left to right; below 0 from right to left.")]
        public float spread;
        /// <summary>Degrees that a wide one is tilted, as the blade that sends it.</summary>
        [Range(-90f, 90f), Tooltip("Degrees that a wide one is tilted, as the blade that sends it. Above 0 its right end is up.")]
        public float roll;

        class Volley { public int gone; }

        /// <inheritdoc/>
        public override string Label => projectile ? count > 1 ? $"{projectile.name} x{count}" : projectile.name : null;
        /// <inheritdoc/>
        public override string Problem => projectile ? null : "Choose the projectile.";

        /// <summary>Seconds of the clip when one of them goes.</summary>
        public float TimeOf(int index) => time + duration * index / count;

        /// <inheritdoc/>
        public override object OnBegin(in NotifyContext context)
        {
            var volley = new Volley();
            LetGo(context, volley);
            return volley;
        }
        /// <inheritdoc/>
        public override void OnTick(in NotifyContext context, object state) => LetGo(context, (Volley)state);
        /// <inheritdoc/>
        public override void OnEnd(in NotifyContext context, object state) => LetGo(context, (Volley)state);

        void LetGo(in NotifyContext context, Volley volley)
        {
            var playback = context.Playback;
            if (!projectile || playback.WasInterrupted || !context.TryGet(out ILauncher launcher)) return;
            for (; volley.gone < count && TimeOf(volley.gone) <= playback.Time; volley.gone++)
            {
                float speed = playback.Section.rate * playback.Rate;
                var launch = new ProjectileLaunch
                {
                    asset = projectile,
                    from = Start(context.Player),
                    aside = count > 1 ? spread * ((float)volley.gone / (count - 1) - 0.5f) : 0f,
                    roll = roll,
                    late = speed > 0f ? (playback.Time - TimeOf(volley.gone)) / speed : 0f,
                };
                if (launcher.Aim(ref launch)) Projectile.Launch(launch);
            }
        }

        Vector3 Start(MontagePlayer player)
        {
            var root = player.AnimatedRoot;
            var place = player.Animator.isHuman ? player.Animator.GetBoneTransform(bone) : root;
            return (place ? place : root).position + root.rotation * offset;
        }
    }
}

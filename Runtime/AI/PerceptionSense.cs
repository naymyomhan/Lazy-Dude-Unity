using System;
using System.Collections.Generic;
using UnityEngine;

namespace LazyDude.AI
{
    /// <summary>One way to notice others. Derive from it for senses of your own and mark the class [Serializable].</summary>
    [Serializable] public abstract class PerceptionSense
    {
        /// <summary>Seconds that the target stays known after this sense last noticed it.</summary>
        [Tooltip("Seconds that the target stays known after this sense last noticed it.")]
        [Min(0f)] public float memory = 5f;

        /// <summary>Notices the target in this moment. Senses for single events, such as damage, always say no.</summary>
        /// <param name="known">What is known of the target; null when it is not known.</param>
        protected internal virtual bool Notices(Perception self, PerceptionTarget target, PerceivedTarget known) => false;
        /// <summary>Draws its reach for the Gameplay Debugger.</summary>
        protected internal virtual void Draw(Perception self, DebugPage page) { }
        /// <summary>What it notices, in words.</summary>
        public virtual string Describe() => StateTreePart.Words(GetType().Name).ToLowerInvariant();
        /// <summary>Adds one sentence per setting that makes no sense.</summary>
        public virtual void Validate(List<string> problems) { }
    }

    /// <summary>Sees whoever is inside a cone and not hidden behind a wall.</summary>
    [Serializable] public class SightSense : PerceptionSense
    {
        /// <summary>How far it sees.</summary>
        [Min(0f)] public float radius = 20f;
        /// <summary>How far it still sees somebody it already sees; a little more than the radius.</summary>
        [Tooltip("How far it still sees somebody it already sees. A little more than the radius, so that it does not flicker at the edge.")]
        [Min(0f)] public float loseRadius = 25f;
        /// <summary>Half of the angle it sees.</summary>
        [Range(0f, 180f)] public float halfAngle = 60f;
        /// <summary>Moves the tip of the cone behind the eyes, so that somebody right beside is seen.</summary>
        [Tooltip("Moves the tip of the cone behind the eyes, so that somebody right beside is seen.")]
        [Min(0f)] public float backwardOffset = 1f;
        /// <summary>Blind zone around the moved tip: straight behind the back.</summary>
        [Tooltip("Blind zone around the moved tip: straight behind the back.")]
        [Min(0f)] public float blindRadius = 0.75f;

        /// <inheritdoc/>
        protected internal override bool Notices(Perception self, PerceptionTarget target, PerceivedTarget known)
        {
            float range = (known != null && known.IsNoticedBy(this) ? loseRadius : radius) + backwardOffset;
            Vector3 tip = self.EyePosition - self.transform.forward * backwardOffset;
            Vector3 toTarget = target.Center - tip;
            if (toTarget.magnitude > range || toTarget.magnitude < blindRadius) return false;
            return Vector3.Angle(self.transform.forward, toTarget) <= halfAngle && self.HasLineOfSight(target);
        }

        /// <inheritdoc/>
        protected internal override void Draw(Perception self, DebugPage page)
        {
            bool sees = false;
            foreach (var target in self.Targets) sees |= target.IsNoticedBy(this);
            page.Arc(self.EyePosition, self.transform.forward, halfAngle * 2f, sees ? loseRadius : radius, sees ? DebugPage.Bad : DebugPage.Good);
        }

        /// <inheritdoc/>
        public override string Describe() => $"sees {radius:0.#} m far, {halfAngle * 2f:0}° wide";

        /// <inheritdoc/>
        public override void Validate(List<string> problems)
        {
            if (loseRadius < radius) problems.Add("Sight: Lose Radius is smaller than Radius, so somebody at the edge flickers in and out.");
            if (blindRadius > backwardOffset) problems.Add("Sight: Blind Radius is larger than Backward Offset, so somebody close in front is not seen.");
        }
    }

    /// <summary>Hears what is reported with <see cref="Noise.Make"/>.</summary>
    [Serializable] public class HearingSense : PerceptionSense
    {
        /// <summary>1 hears a noise as far as it carries, 2 twice as far.</summary>
        [Tooltip("1 hears a noise as far as it carries, 2 twice as far.")]
        [Min(0f)] public float strength = 1f;
        /// <summary>Share of the distance that is left when a wall is between.</summary>
        [Tooltip("How far it hears through a wall: 0 not at all, 1 as if there were none.")]
        [Range(0f, 1f)] public float throughWalls = 0.5f;

        /// <inheritdoc/>
        public override string Describe() => strength == 1f ? "hears noises" : $"hears noises {strength:0.##} times as far as they carry";

        internal bool Hears(Perception self, Noise noise)
        {
            float distance = Vector3.Distance(self.EyePosition, noise.Position), reach = noise.Radius * strength;
            return distance <= reach && (distance <= reach * throughWalls || self.HasLineOfSight(noise.Position));
        }
    }

    /// <summary>Notices who hurts it. Your damage code calls <see cref="Perception.ReportDamage"/>.</summary>
    [Serializable] public class DamageSense : PerceptionSense
    {
        /// <inheritdoc/>
        public override string Describe() => "feels who hurts it";
    }

    /// <summary>Notices whoever is close, on every side and through walls.</summary>
    [Serializable] public class ProximitySense : PerceptionSense
    {
        /// <summary>How close.</summary>
        [Min(0f)] public float radius = 2f;
        /// <summary>Only keeps track of somebody who is known already.</summary>
        [Tooltip("Only keeps track of somebody who is known already, and does not discover anybody.")]
        public bool onlyKnown;

        /// <inheritdoc/>
        protected internal override bool Notices(Perception self, PerceptionTarget target, PerceivedTarget known)
            => (known != null || !onlyKnown) && Vector3.Distance(self.Center, target.Center) <= radius;

        /// <inheritdoc/>
        public override string Describe() => $"feels {(onlyKnown ? "whom it knows" : "everybody")} within {radius:0.#} m";

        /// <inheritdoc/>
        protected internal override void Draw(Perception self, DebugPage page) => page.Circle(self.transform.position, radius, DebugPage.Quiet);
    }
}

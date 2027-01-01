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
        /// <summary>
        /// Seconds after which it is sure of a target that it notices all the time; 0: at once. Only asked when the AI becomes
        /// aware gradually (<see cref="AwarenessSettings"/>), and only while the sense notices the target.
        /// </summary>
        /// <param name="known">What is known of the target; null when it is not known.</param>
        protected internal virtual float SecondsToBeSure(Perception self, PerceptionTarget target, PerceivedTarget known) => 0f;
        /// <summary>Draws its reach for the Gameplay Debugger.</summary>
        protected internal virtual void Draw(Perception self, DebugPage page) { }
        /// <summary>What it notices, in words.</summary>
        public virtual string Describe() => StateTreePart.Words(GetType().Name).ToLowerInvariant();
        /// <summary>Adds one sentence per setting that makes no sense.</summary>
        public virtual void Validate(List<string> problems) { }
    }

    /// <summary>
    /// Sees whoever is inside a cone and not hidden behind a wall. Somebody who is hard to see
    /// (<see cref="PerceptionTarget.Visibility"/>) looks to it as if he were farther away. Once it is sure of him, that helps him no more.
    /// </summary>
    [Serializable] public class SightSense : PerceptionSense
    {
        /// <summary>How far it sees.</summary>
        [Min(0f)] public float radius = 20f;
        /// <summary>How far it still sees somebody it already sees; a little more than the radius.</summary>
        [Tooltip("How far it still sees somebody it already sees. A little more than the radius, so that it does not flicker at the edge.")]
        [Min(0f)] public float loseRadius = 25f;
        /// <summary>Half of the angle it sees.</summary>
        [Tooltip("Half of the angle it sees, right in front of it.")]
        [Range(0f, 180f)] public float halfAngle = 60f;
        /// <summary>The same at the far end.</summary>
        [Tooltip("The same as far away as it sees; in between it narrows evenly. Not less than Half Angle: as wide everywhere. Whom it is sure of it sees as wide as close by.")]
        [Range(0f, 180f)] public float farHalfAngle = 180f;
        /// <summary>Moves the tip of the cone behind the eyes, so that somebody right beside is seen.</summary>
        [Tooltip("Moves the tip of the cone behind the eyes, so that somebody right beside is seen.")]
        [Min(0f)] public float backwardOffset = 1f;
        /// <summary>Blind zone around the moved tip: straight behind the back.</summary>
        [Tooltip("Blind zone around the moved tip: straight behind the back.")]
        [Min(0f)] public float blindRadius = 0.75f;
        /// <summary>Closer than this it is sure at once.</summary>
        [Tooltip("Metres. Closer than this it is sure of somebody at once. Only when it becomes aware gradually.")]
        [Min(0f)] public float sureAtOnce = 3f;
        /// <summary>How long it takes at the far end.</summary>
        [Tooltip("Seconds until it is sure of somebody as far away as it sees. Closer it takes less, evenly down to 0 at Sure At Once. Only when it becomes aware gradually.")]
        [Min(0f)] public float secondsToBeSure = 2.5f;
        /// <summary>How much longer it takes at the edge.</summary>
        [Tooltip("So many times longer it takes at the edge of its view. In the inner half nothing changes.")]
        [Min(1f)] public float edgeFactor = 2f;

        /// <inheritdoc/>
        protected internal override bool Notices(Perception self, PerceptionTarget target, PerceivedTarget known)
        {
            bool sure = IsSure(known);
            Vector3 toTarget = target.Center - Tip(self);
            if (toTarget.magnitude < blindRadius) return false;
            float distance = Seems(toTarget.magnitude, target, sure);
            if (distance > (sure && known.IsNoticedBy(this) ? loseRadius : radius)) return false;
            return Vector3.Angle(self.transform.forward, toTarget) <= HalfAngleAt(distance, sure) && self.HasLineOfSight(target);
        }

        /// <inheritdoc/>
        protected internal override float SecondsToBeSure(Perception self, PerceptionTarget target, PerceivedTarget known)
        {
            bool sure = IsSure(known);
            Vector3 toTarget = target.Center - Tip(self);
            float distance = Seems(toTarget.magnitude, target, sure);
            if (distance <= sureAtOnce) return 0f;
            float aside = Vector3.Angle(self.transform.forward, toTarget) / Mathf.Max(HalfAngleAt(distance, sure), 0.01f);
            return secondsToBeSure * Mathf.InverseLerp(sureAtOnce, radius, distance) * Mathf.Lerp(1f, edgeFactor, Mathf.InverseLerp(0.5f, 1f, aside));
        }

        static bool IsSure(PerceivedTarget known) => known is { Level: AwarenessLevel.Alert };
        Vector3 Tip(Perception self) => self.EyePosition - self.transform.forward * backwardOffset;

        // How far away somebody seems to be, from the eyes.
        float Seems(float fromTip, PerceptionTarget target, bool sure)
        {
            float distance = Mathf.Max(0f, fromTip - backwardOffset);
            return sure ? distance : target.Visibility > 0f ? distance / target.Visibility : float.PositiveInfinity;
        }

        float HalfAngleAt(float distance, bool sure)
            => sure || farHalfAngle >= halfAngle ? halfAngle : Mathf.Lerp(halfAngle, farHalfAngle, radius > 0f ? distance / radius : 0f);

        /// <summary>The edge of what it sees, level with its eyes: from its eyes around and back to them.</summary>
        /// <param name="visibility">How well somebody is to be seen.</param>
        public Vector3[] Outline(Perception self, float visibility = 1f)
        {
            const int Steps = 12;
            Vector3 tip = Tip(self);
            var edge = new List<Vector3> { tip };
            Vector3 At(float share, float angle) => tip + Quaternion.AngleAxis(angle, Vector3.up) * self.transform.forward * (radius * visibility * share + backwardOffset);
            for (int i = 0; i <= Steps; i++) edge.Add(At((float)i / Steps, -HalfAngleAt(radius * i / Steps, false)));
            float far = HalfAngleAt(radius, false);
            for (int i = 1; i <= Steps; i++) edge.Add(At(1f, Mathf.Lerp(-far, far, (float)i / Steps)));
            for (int i = Steps - 1; i >= 0; i--) edge.Add(At((float)i / Steps, HalfAngleAt(radius * i / Steps, false)));
            edge.Add(tip);
            return edge.ToArray();
        }

        /// <inheritdoc/>
        protected internal override void Draw(Perception self, DebugPage page)
        {
            bool sees = false;
            foreach (var target in self.Targets) sees |= target.IsNoticedBy(this);
            if (sees) page.Arc(self.EyePosition, self.transform.forward, halfAngle * 2f, loseRadius, DebugPage.Bad);
            else page.Path(DebugPage.Good, Outline(self));
        }

        /// <inheritdoc/>
        public override string Describe() => $"sees {radius:0.#} m far, {halfAngle * 2f:0}° wide{(farHalfAngle < halfAngle ? $" and {farHalfAngle * 2f:0}° at the far end" : "")}";

        /// <inheritdoc/>
        public override void Validate(List<string> problems)
        {
            if (loseRadius < radius) problems.Add("Sight: Lose Radius is smaller than Radius, so somebody at the edge flickers in and out.");
            if (blindRadius > backwardOffset) problems.Add("Sight: Blind Radius is larger than Backward Offset, so somebody close in front is not seen.");
            if (sureAtOnce > radius) problems.Add("Sight: Sure At Once is larger than Radius, so it is sure of everybody at once.");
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
        /// <summary>What a noise adds to the awareness where it is only just heard.</summary>
        [Tooltip("What one noise adds to the awareness (0 to 1) where it is only just heard. Only when it becomes aware gradually.")]
        [Range(0f, 1f)] public float faint = 0.35f;
        /// <summary>What a noise adds right beside it.</summary>
        [Tooltip("What one noise adds right beside the ear; in between evenly less.")]
        [Range(0f, 1f)] public float loud = 0.7f;
        /// <summary>So aware at most it becomes by noises alone.</summary>
        [Tooltip("So aware at most it becomes by noises alone. Below 1 it comes to look, but has to see somebody to be sure.")]
        [Range(0f, 1f)] public float upTo = 0.99f;

        /// <inheritdoc/>
        public override string Describe() => strength == 1f ? "hears noises" : $"hears noises {strength:0.##} times as far as they carry";

        /// <param name="gain">What it adds to the awareness.</param>
        internal bool Hears(Perception self, Noise noise, out float gain)
        {
            float distance = Vector3.Distance(self.EyePosition, noise.Position), reach = noise.Radius * strength;
            if (!self.HasLineOfSight(noise.Position)) reach *= throughWalls;
            gain = Mathf.Lerp(loud, faint, reach > 0f ? distance / reach : 1f);
            return distance <= reach;
        }

        /// <inheritdoc/>
        public override void Validate(List<string> problems)
        {
            if (loud < faint) problems.Add("Hearing: Loud is smaller than Faint, so it heeds a noise the less the closer it is.");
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
            => (!onlyKnown || known is { Level: AwarenessLevel.Alert }) && Vector3.Distance(self.Center, target.Center) <= radius;

        /// <inheritdoc/>
        public override string Describe() => $"feels {(onlyKnown ? "whom it knows" : "everybody")} within {radius:0.#} m";

        /// <inheritdoc/>
        protected internal override void Draw(Perception self, DebugPage page) => page.Circle(self.transform.position, radius, DebugPage.Quiet);
    }
}

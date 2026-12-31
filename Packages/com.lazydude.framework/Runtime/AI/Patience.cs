using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace LazyDude.AI
{
    /// <summary>
    /// It bides its time: after each attack it does not ask for its next turn before it sees an opening or loses patience.
    /// Then it goes before the others. Being hit and answering to something end the wait too.
    /// </summary>
    [Serializable] public class PatienceSettings
    {
        /// <summary>Seconds it looks for an opening, at least.</summary>
        [Tooltip("Seconds it looks for an opening, at random between the two. Then it attacks without one. Both 0: it does not wait.")]
        [Min(0f)] public float minTime;
        /// <summary>Seconds it looks for an opening, at most.</summary>
        [Min(0f)] public float maxTime;
        /// <summary>Per cent of the attacks that miss it from far away that it takes for an opening.</summary>
        [Tooltip("Per cent, every time the target starts an attack that cannot reach it. 0: that is no opening.")]
        [Range(0f, 100f)] public float swingChance = 60f;
        /// <summary>Metres between the bodies from which on an attack of the target cannot reach it.</summary>
        [Tooltip("The target cannot reach it from farther away than this.")]
        [Min(0f)] public float swingDistance = 2f;
        /// <summary>Per cent of its stamina below which the target is tired.</summary>
        [Tooltip("The stamina of the target falls below so many per cent: an opening, once until it is above again. 0: never.")]
        [Range(0f, 100f)] public float staminaBelow = 25f;
        /// <summary>Seconds from the opening until it acts.</summary>
        [Tooltip("Seconds from the opening until it acts.")]
        [Min(0f)] public float reactionTime = 0.25f;

        /// <summary>It waits at all.</summary>
        public bool IsOn => maxTime > 0f;

        /// <summary>Adds one sentence per setting that makes no sense.</summary>
        public void Validate(List<string> problems)
        {
            if (minTime > maxTime) problems.Add("Patience: Min Time must not be longer than Max Time.");
        }
    }

    /// <summary>Somebody who can wait for an opening. Implement it in the AI, which has a <see cref="Patience"/> then.</summary>
    public interface IPatient : IFighter
    {
        /// <summary>Its patience.</summary>
        Patience Patience { get; }
        /// <summary>How patient it is.</summary>
        PatienceSettings PatienceSettings { get; }
        /// <summary>It waits for an opening now and does not ask for its turn, unless it has another reason to act.</summary>
        bool BidesItsTime => Patience.Bides;
        /// <summary>It has its target in sight.</summary>
        bool SeesTarget { get; }
        /// <summary>What the target has left of its stamina, 1 when it is full; 1 without a target, or when it has none.</summary>
        float TargetStamina { get; }
    }

    /// <summary>
    /// Whether somebody bides its time: after each attack it does not ask for its next turn before it sees an opening or loses
    /// patience. The AI has one and tells it what happens; an <see cref="AwaitOpeningMove"/> looks for the opening.
    /// </summary>
    public class Patience
    {
        readonly IPatient who;
        readonly ActorClock clock;
        float left, actsAt;
        bool watches, knowsTired;

        /// <summary>That of one fighter.</summary>
        /// <param name="who">The AI.</param>
        /// <param name="clock">Its time.</param>
        public Patience(IPatient who, ActorClock clock) => (this.who, this.clock) = (who, clock);

        PatienceSettings Settings => who.PatienceSettings;

        /// <summary>It does not ask for its turn.</summary>
        public bool Bides { get; private set; }
        /// <summary>Seconds it goes on waiting without an opening.</summary>
        public float Left => Mathf.Max(0f, left);

        /// <summary>Its attack is over, or a fight begins: from now on it waits for an opening, if it is one that does.</summary>
        public void StartBiding()
        {
            StopWatching();
            Bides = Settings.IsOn;
            if (Bides) left = Random.Range(Settings.minTime, Settings.maxTime);
        }

        /// <summary>It has a reason to act.</summary>
        public void StopBiding() => Bides = false;

        /// <summary>It looks for an opening. Ask in every tick; only this time counts as waiting.</summary>
        /// <returns>It saw one a moment ago, lost patience, or does not wait at all.</returns>
        public bool FindsItsMoment(float dt)
        {
            if (!Bides) return true;
            watches = true;
            if (!knowsTired && who.SeesTarget && IsTired) { knowsTired = true; SeeOpening(); }
            if ((left -= dt) <= 0f || clock.Now >= actsAt) Bides = false;
            return !Bides;
        }

        /// <summary>It turned to something else: an opening it has not used is gone.</summary>
        public void StopWatching() => (watches, actsAt) = (false, float.PositiveInfinity);

        /// <summary>The target begins an attack: one that cannot reach it is an opening.</summary>
        public void SeeAttack()
        {
            if (watches && Bides && who.SeesTarget && who.TargetGap > Settings.swingDistance && Settings.swingChance > 0f && Random.value * 100f <= Settings.swingChance) SeeOpening();
        }

        /// <summary>Call it in every tick: somebody who has recovered can get tired again.</summary>
        public void Tick() { if (!IsTired) knowsTired = false; }

        bool IsTired => Settings.staminaBelow > 0f && who.TargetStamina < Settings.staminaBelow * 0.01f;
        void SeeOpening() => actsAt = Mathf.Min(actsAt, clock.Now + Settings.reactionTime);
    }
}

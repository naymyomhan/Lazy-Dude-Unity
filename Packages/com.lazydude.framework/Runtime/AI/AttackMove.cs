using System;
using System.Collections.Generic;
using LazyDude.Animation;
using UnityEngine;

namespace LazyDude.AI
{
    /// <summary>One more attack of a combo, and when it comes.</summary>
    [Serializable] public class FollowUpAttack : ComboBranch
    {
        /// <summary>The attack that it follows; null: the one above it in the list.</summary>
        [Tooltip("The attack that it follows. None: the one above it in the list, so that a plain list is one attack after the other. Several that follow the same one are different ways to go on.")]
        public AttackAsset after;
        /// <summary>What it does.</summary>
        [Required] public AttackAsset attack;
    }

    /// <summary>
    /// Move: walks or runs up to the target until the attack reaches it, turns to it, strikes, and goes on with the
    /// attacks that may follow, chosen by where the target is at that moment. It needs its turn from the first step to the last
    /// blow. While its blow would land too close to that of somebody else, or somebody else of its side stands in between, it
    /// goes around the target, ready to strike. Until the blade swings anything can cut it short, afterwards nothing does. An attack that shoots needs a clear line to the target,
    /// but nobody of its side is in its way. The AI has to be an <see cref="IAttacker"/>.
    /// All distances are the gap between the two bodies.
    /// A combo that Presses On is a string that has to be answered blow by blow: nothing from the front stops it but a stance
    /// that breaks, only its last blow can be thrown back, and it stops by itself when enough of its blows hit the body.
    /// </summary>
    [Serializable] public class AttackMove : FighterTask, IMoveTask, IMoveNeeds
    {
        /// <summary>What it does.</summary>
        [Required] public AttackAsset attack;
        /// <summary>Metres between the bodies from which it strikes.</summary>
        [Tooltip("Comes this close before it strikes: the gap between the two bodies. The attack itself carries it the rest of the way.")]
        [Min(0f)] public float range = 1.5f;
        /// <summary>Not while the target is nearer than this.</summary>
        [Tooltip("Does not choose it while the target is nearer than this. 0: from any place.")]
        [Min(0f)] public float minRange;
        /// <summary>Degrees off its front that the target may be.</summary>
        [Tooltip("Strikes when the target is at most so many degrees off its front.")]
        [Range(1f, 180f)] public float facingAngle = 30f;
        /// <summary>Seconds it walks up at most.</summary>
        [Tooltip("Seconds it walks up to the target at most. Then it chooses anew, and somebody else who waits has the next turn. 0: only when it is in range already.")]
        [Min(0f)] public float walksUpFor = 3f;
        /// <summary>How it walks.</summary>
        [Tooltip("How it walks up, and around the target while somebody else of its side is in its way.")]
        public WalkPace pace = new WalkPace(1.2f, 1.6f);
        /// <summary>When it runs up instead.</summary>
        [Tooltip("When it runs up instead.")]
        public RunUp runUp = new RunUp();
        /// <summary>How many <see cref="AttackTokens"/> it needs.</summary>
        [Tooltip("How many attack tokens of the target it needs. With 2, and 2 tokens in the Crowd Settings of the target, it is only chosen while nobody else attacks, and nobody else attacks at the same time.")]
        [Min(1)] public int tokens = 1;
        /// <summary>The attacks that may follow.</summary>
        [Tooltip("A combo: the attacks that may follow, and when. The montage of the attack before has to say where the next one starts.")]
        public FollowUpAttack[] followUps = Array.Empty<FollowUpAttack>();
        /// <summary>Nothing from the front stops the combo while one more blow may follow.</summary>
        [Tooltip("While one more blow may follow, neither a guard nor a deflect nor a blow from the front stops the combo; the last blow can be thrown back as usual. Its stance still breaks, and a blow from behind makes it reel.")]
        public bool pressesOn;
        /// <summary>The combo stops after so many blows in a row that hit the body.</summary>
        [Tooltip("The combo stops after so many of its blows in a row that hit the body, not the guard: whoever reels cannot get out of the way of the next one. 0: it goes on.")]
        [Min(0)] public int stopsAfterHits;

        // Ready to strike, it walks between these shares of its range, so that it neither leaves it nor stands on its toes.
        const float ReadyFrom = 0.5f, ReadyTo = 0.9f;

        readonly List<FollowUpAttack> open = new List<FollowUpAttack>();
        AttackAsset waiting;      // the attack that starts as soon as it can
        AttackAsset struck;       // the last one that did
        CircleWalk circling;      // while somebody else is in its way
        bool first, begun, presses;
        float left;
        int bodiesHit, inARow;   // of the target, by the blows of this combo

        IAttacker Ai { get; set; }

        /// <inheritdoc/>
        public MoveKind Kind => MoveKind.Attack;
        /// <inheritdoc/>
        public bool IsCommitted => begun;

        /// <inheritdoc/>
        public string WhyNot()
        {
            if (Ai == null) return "cannot attack";
            if (!Ai.IsTargetUnreachable)
            {
                float gap = Ai.TargetGap;
                if (gap < minRange) return $"too near, needs {minRange:0.#} m";
                if (gap > range && walksUpFor <= 0f) return "too far away";
                if (gap <= range && (!Ai.HasRoomFor(attack) || !Ai.HasClearShot(attack) || Ai.IsSomebodyInWayOf(attack))) return "no ground, no room or no clear shot on the way, or somebody else";
            }
            if (!Ai.AskForTurn(Reacts)) return "not its turn";
            return Ai.CanAfford(tokens) ? null : $"needs {tokens} tokens";
        }

        /// <inheritdoc/>
        public string Missing(UnityEngine.Object entry)
        {
            if (PartOf<IAttacker>(entry) is not { } who) return null;
            if (who.Lacks(attack) is { } lacks) return lacks;
            foreach (var next in followUps) if (who.Lacks(next.attack) is { } more) return more;
            return null;
        }

        // It answers to something and goes before the others.
        bool Reacts => Tree.Moves is { Reacts: true };

        /// <inheritdoc/>
        protected override void OnBound()
        {
            base.OnBound();
            Ai = Agent as IAttacker;
            foreach (var next in followUps) next.Bind(this);
        }

        /// <inheritdoc/>
        protected internal override TaskResult OnEnter()
        {
            if (Ai == null) return TaskResult.Failed;
            (waiting, struck, circling, begun, first, left, inARow) = (attack, null, null, false, Reacts, walksUpFor, 0);
            Ai.TurnsWithin = facingAngle;
            runUp.Begin(Ai, pace, Reacts);
            if (!Ai.PayForAttack(tokens)) return TaskResult.Failed;
            return OnTick(0f);
        }

        /// <inheritdoc/>
        protected internal override TaskResult OnTick(float dt)
        {
            bool itsTurn = Ai.AskForTurn(first);
            if (begun)
            {
                Ai.LookAt = Ai.Target.position;
                if (Ai.IsAttacking) return TaskResult.Running;
                if (Ai.IsBusy) return TaskResult.Succeeded;   // a blow cut it short, and it reels: its turn is over
                return waiting && itsTurn && Ai.CanStrike(waiting) ? Strike() : TaskResult.Succeeded;
            }
            if (!itsTurn) return TaskResult.Failed;
            if (!Ai.IsTargetUnreachable)
            {
                if (Ai.TargetGap < minRange) return TaskResult.Failed;
                if (!Ai.IsInRange(range) || !Ai.HasRoomFor(attack)) return WalkUp(dt, range);   // a gap in the ground, or a roof: it walks around it
                if (!Ai.HasClearShot(attack)) return WalkUp(dt, 0f);   // towards the target, until the wall is not between them any more
                if (Ai.IsSomebodyInWayOf(attack)) return (left -= dt) > 0f ? Circle(dt) : GiveWay();
            }
            if (!Ai.CanStrike(attack)) return Circle(dt);
            Ai.Mover.Stop();
            Ai.LookAt = Ai.Target.position;
            Vector3 toTarget = LazyMath.Flat(Ai.Target.position - Owner.transform.position);
            bool ready = Vector3.Angle(Owner.transform.forward, toTarget) <= facingAngle && Ai.IsReadyToStrike;
            return ready ? Strike() : TaskResult.Running;
        }

        // It stays where its attack reaches the target and keeps moving, so that nobody knows when it comes.
        TaskResult Circle(float dt)
        {
            if (circling == null)
            {
                circling = new CircleWalk(Owner, Ai);
                runUp.End(Ai);
                pace.Begin(Ai);
            }
            pace.Tick(Ai, dt);
            float bodies = Footwork.Bodies(Owner, Ai), max = range * ReadyTo, min = Mathf.Min(Mathf.Max(range * ReadyFrom, minRange), max);
            if (circling.Step(min + bodies, max + bodies)) Tree.Moves?.WentTo(circling.Side); else Ai.Mover.Stop();
            return TaskResult.Running;
        }

        TaskResult WalkUp(float dt, float gap)
        {
            circling = null;
            if ((left -= dt) <= 0f || !Footwork.WalkUp(Owner, Ai, gap)) return GiveWay();
            runUp.Tick(Ai, pace, dt);
            Ai.LookAt = Footwork.GoesStraight(Ai) ? Ai.Target.position : null;
            return TaskResult.Running;
        }

        // It took too long, or there is no way for it now, but perhaps for the others.
        TaskResult GiveWay()
        {
            Ai.LetOthersGoFirst();
            return TaskResult.Failed;
        }

        TaskResult Strike()
        {
            if (!Ai.Strike(waiting, GoesOn)) return begun ? TaskResult.Succeeded : TaskResult.Running;
            if (!begun) Tree.Moves?.Use();
            (struck, waiting, begun, bodiesHit) = (waiting, null, true, Ai.BodiesHit);
            Press(pressesOn && MayFollow(struck));
            return TaskResult.Running;
        }

        // Asked where the montage lets the next attack start.
        bool GoesOn()
        {
            open.Clear();
            inARow = Ai.BodiesHit > bodiesHit ? inARow + 1 : 0;
            if (!Ai.Target || stopsAfterHits > 0 && inARow >= stopsAfterHits) { Press(false); return false; }
            var side = Tree.Moves?.SideOfTarget ?? TargetSides.Front;
            for (int i = 0; i < followUps.Length; i++)
            {
                var next = followUps[i];
                if (Before(i) == struck && Ai.IsInRange(next.range) && next.IsOpen(Ai.TargetGap, side) && Ai.CanStrike(next.attack) && Ai.HasRoomFor(next.attack) && Ai.HasClearShot(next.attack)) open.Add(next);
            }
            waiting = ComboBranch.Draw(open)?.attack;
            if (!waiting) Press(false);
            return waiting;
        }

        bool MayFollow(AttackAsset blow)
        {
            for (int i = 0; i < followUps.Length; i++) if (Before(i) == blow) return true;
            return false;
        }

        void Press(bool value)
        {
            if (value == presses) return;
            presses = value;
            Ai.PressesOn = value;
        }

        /// <summary>The attack that one of the <see cref="followUps"/> comes after; null when that one is missing.</summary>
        public AttackAsset Before(int followUp) => followUps[followUp].after ? followUps[followUp].after : followUp == 0 ? attack : followUps[followUp - 1].attack;

        /// <inheritdoc/>
        protected internal override void OnExit()
        {
            if (Ai == null) return;
            Press(false);
            Ai.Mover.Stop();
            runUp.End(Ai);
            (Ai.LookAt, Ai.TurnsWithin) = (null, null);
            if (begun) Ai.EndRound();
            Ai.EndTurn();
        }

        /// <inheritdoc/>
        public override string Describe() => (attack ? $"attack with {attack.name}" : "attack") + (runUp.Describe() is { Length: > 0 } runs ? ", " + runs : "");

        /// <inheritdoc/>
        public override void Validate(List<string> problems)
        {
            if (!attack) { problems.Add("Attack: choose one."); return; }
            if (minRange >= range) problems.Add($"Min Range ({minRange:0.##} m) has to be shorter than Range ({range:0.##} m).");
            pace.Validate(problems);
            runUp.Validate(problems);
            if (pressesOn && followUps.Length == 0) problems.Add("Presses On does nothing without attacks that follow.");
            var struck = new HashSet<AttackAsset> { attack };
            foreach (var next in followUps) if (next.attack) struck.Add(next.attack);
            for (int i = 0; i < followUps.Length; i++)
            {
                if (!followUps[i].attack || Before(i) is not { } before) { problems.Add("A follow-up has no attack."); break; }
                if (!struck.Contains(before)) problems.Add($"{followUps[i].attack.name} never comes: {before.name}, which it follows, is no part of this combo.");
                else if (before.WhyNothingFollows is { } lacks) problems.Add($"Nothing can follow {before.name}. {lacks}");
                followUps[i].Validate(problems);
            }
        }
    }
}

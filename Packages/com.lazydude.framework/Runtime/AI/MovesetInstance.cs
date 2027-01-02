using System.Collections.Generic;
using LazyDude.Tags;
using UnityEngine;

namespace LazyDude.AI
{
    /// <summary>How a move came to its end.</summary>
    public enum MoveEnd
    {
        /// <summary>It goes on.</summary>
        None,
        /// <summary>It has done what it should.</summary>
        Done,
        /// <summary>It could not.</summary>
        Failed,
        /// <summary>The target came into the personal space.</summary>
        TargetCameClose,
        /// <summary>The target went too far away for it.</summary>
        TargetWentAway,
        /// <summary>The situation it was chosen in does not hold any more.</summary>
        SituationOver,
        /// <summary>The character was hit, or something else kept it busy.</summary>
        Interrupted,
        /// <summary>An event asked for something else.</summary>
        Event,
        /// <summary>The state of the tree ended.</summary>
        Stopped,
        /// <summary>It had rested long enough beside its target, and an attack could be done.</summary>
        RestIsOver,
        /// <summary>Another phase of the fight began.</summary>
        NextPhase,
    }

    /// <summary>A move that could have been chosen, and what spoke against it.</summary>
    public readonly struct MoveOption
    {
        /// <summary>Name of the move.</summary>
        public readonly string move;
        /// <summary>What it does, in one word.</summary>
        public readonly MoveKind kind;
        /// <summary>The weight that counted: less while it cools down, 0 when something spoke against it.</summary>
        public readonly float weight;
        /// <summary>What spoke against it; null when nothing did.</summary>
        public readonly string whyNot;

        internal MoveOption(string move, MoveKind kind, float weight, string whyNot) => (this.move, this.kind, this.weight, this.whyNot) = (move, kind, weight, whyNot);
    }

    /// <summary>One choice that was made: for the Moveset window and for tuning.</summary>
    public class MoveDecision
    {
        /// <summary>Seconds the tree had run.</summary>
        public float Time { get; internal set; }
        /// <summary>How far away the target was.</summary>
        public float Gap { get; internal set; }
        /// <summary>Name of the situation that decided.</summary>
        public string Situation { get; internal set; }
        /// <summary>Which of its bands.</summary>
        public int Band { get; internal set; }
        /// <summary>The move that was chosen.</summary>
        public string Move { get; internal set; }
        /// <summary>What that one does, in one word.</summary>
        public MoveKind Kind { get; internal set; }
        /// <summary>Everything it chose from.</summary>
        public IReadOnlyList<MoveOption> Options { get; internal set; }
        /// <summary>How the move ended; <see cref="MoveEnd.None"/> while it goes on.</summary>
        public MoveEnd End { get; internal set; }
        /// <summary>Seconds it took.</summary>
        public float Seconds { get; internal set; }

        /// <summary>The situation that decided; null when none did.</summary>
        internal Situation From { get; set; }

        /// <summary>In a few words: how long the move took and why it ended, for example "1.2 s, the target came close"; "now" while it goes on.</summary>
        public string Outcome => End switch
        {
            MoveEnd.None => "now",
            MoveEnd.Done => $"{Seconds:0.0} s",
            MoveEnd.Failed => $"{Seconds:0.0} s, could not go on",
            MoveEnd.TargetCameClose => $"{Seconds:0.0} s, the target came close",
            MoveEnd.TargetWentAway => $"{Seconds:0.0} s, the target went away",
            MoveEnd.SituationOver => $"{Seconds:0.0} s, its situation was over",
            MoveEnd.Interrupted => $"{Seconds:0.0} s, it was hit or kept busy",
            MoveEnd.Event => $"{Seconds:0.0} s, it answered an event",
            MoveEnd.RestIsOver => $"{Seconds:0.0} s, it had rested enough",
            MoveEnd.NextPhase => $"{Seconds:0.0} s, the next phase began",
            _ => $"{Seconds:0.0} s, the fight was over",
        };

        /// <summary>Per cent of the times that this one is chosen from these options.</summary>
        public float Share
        {
            get
            {
                float total = 0f, own = 0f;
                foreach (var option in Options) { total += option.weight; if (option.move == Move) own += option.weight; }
                return total > 0f ? own / total * 100f : 0f;
            }
        }
    }

    /// <summary>When a character used its moves and answered to events, and how far the fight has come. It outlives a state, and a change of the moveset.</summary>
    class MoveMemory
    {
        /// <summary>How many phases have come after the first one.</summary>
        public int Phase;
        /// <summary>The fight has begun.</summary>
        public bool HasBegun;
        /// <summary>The move that announces the phase, or that begins the fight, is still to come.</summary>
        public bool Announces;
        /// <summary>The next phase comes whatever it says about when.</summary>
        public bool GoesOn;

        /// <summary>As if it had never fought.</summary>
        public void Clear()
        {
            (Phase, HasBegun, Announces, GoesOn) = (0, false, false, false);
            movesReadyAt.Clear();
            situationsReadyAt.Clear();
            passed.Clear();
        }

        readonly Dictionary<string, float> movesReadyAt = new Dictionary<string, float>(), situationsReadyAt = new Dictionary<string, float>();
        readonly Dictionary<string, (int times, float at)> passed = new Dictionary<string, (int, float)>();   // how often in a row it did not answer, and when that was

        public float CooldownLeft(string move, float now) => movesReadyAt.TryGetValue(move, out float at) ? Mathf.Max(0f, at - now) : 0f;
        public void Use(Move move, float now) => movesReadyAt[move.name] = now + move.cooldown + Random.value * move.cooldownExtra;
        public bool IsReady(Situation situation, float now) => !situationsReadyAt.TryGetValue(situation.name, out float at) || now >= at;

        /// <summary>It has answered: its cooldown begins, and its chance begins anew.</summary>
        public void Use(Situation situation, float now)
        {
            situationsReadyAt[situation.name] = now + situation.cooldown;
            passed.Remove(situation.name);
        }

        /// <summary>It answers this time, by its chance and by how often it did not. Say with <see cref="Use(Situation, float)"/> when it has.</summary>
        public bool Answers(Situation situation, float now)
        {
            passed.TryGetValue(situation.name, out var before);
            if (situation.forgetsAfter > 0f && now - before.at >= situation.forgetsAfter) before.times = 0;
            float chance = situation.chance + before.times * situation.moreEachTime;
            bool answers = chance > 0f && Random.value * 100f <= chance;
            if (!answers) passed[situation.name] = (before.times + 1, now);
            return answers;
        }
    }

    /// <summary>
    /// A <see cref="Moveset"/> that one character fights by. It chooses a move, lets it work until it is over or cut short, and
    /// chooses the next one in the same frame. What the table says is read when it chooses, so a change counts from the next
    /// move on, also while the game runs.
    /// </summary>
    public class MovesetInstance
    {
        // So far outside its personal space the target has to have been before stepping in counts, and so far behind the end of
        // its stretch of distance before a move is given up: or a target at the limit would make it choose without end.
        const float SpaceMargin = 0.3f, AwayMargin = 1f;
        // Moves that end at once are not tried without end in one frame, and when nothing at all can be done it looks again after a moment.
        const int Tries = 6;
        const float LooksAgain = 0.15f;
        const int Remembered = 8;

        readonly StateTreeInstance tree;
        readonly StateTreeState state;
        readonly IFighter fighter;
        readonly MoveMemory memory;
        readonly List<Object> copies = new List<Object>();
        readonly List<MoveOption> options = new List<MoveOption>();
        readonly List<(Move move, float weight)> hat = new List<(Move, float)>();
        readonly HashSet<string> barred = new HashSet<string>();
        readonly List<MoveDecision> decisions = new List<MoveDecision>();

        Moveset copy, whole;   // of the one it fights by now, and of the one that holds the phases
        int builtFor;
        Move current, announcement;   // the announcement while it runs
        MoveDecision decision;
        float endOfBand, begunAt, lookAgainAt, wideness, changesSpaceAt, strikesAgainAt;
        bool onlyAttacks, couldRest;   // while it chooses: nothing else counts, and there would have been something else
        bool spaceArmed, interrupted, accompanied, wasCommitted;
        Sequel afterAttack, afterMove;   // what follows a move that is no attack comes first, then the rest of what follows the attack before it
        Situation pending;
        float pendingAt, pendingUntil;

        /// <summary>The asset it fights by; it holds the phases.</summary>
        public Moveset Asset { get; private set; }
        /// <summary>The asset that says what it does now: that of its phase, or <see cref="Asset"/> itself in the first one.</summary>
        public Moveset InUse => Asset && memory.Phase > 0 && Asset.Phases is var all && memory.Phase <= all.Count && all[memory.Phase - 1].moveset is var later && later ? later : Asset;
        /// <summary>Which phase of the fight it is in: 1 is the first one.</summary>
        public int Phase => memory.Phase + 1;
        /// <summary>Its last choices, the newest at the end.</summary>
        public IReadOnlyList<MoveDecision> Decisions => decisions;
        /// <summary>Name of the move that runs now; null for none.</summary>
        public string Current => current?.name;
        /// <summary>What it does, in one word.</summary>
        public MoveKind CurrentKind => current?.Kind ?? MoveKind.Other;
        /// <summary>The move that runs now is past the point where it could be cut short: the blade swings.</summary>
        public bool IsCommitted => current is { IsCommitted: true };
        /// <summary>The choice that led to the move that runs now; null for none.</summary>
        public MoveDecision Decision => current == null ? null : decision;
        /// <summary>It answers to an event or to a target that came close: with the move that runs now, or with the one that it chooses at this moment.</summary>
        public bool Reacts { get; private set; }
        /// <summary>How the last move ended.</summary>
        public MoveEnd LastEnd { get; private set; }
        /// <summary>Name of the last move that ended.</summary>
        public string LastMove { get; private set; }
        /// <summary>Seconds it has gone without an attack while its target was near; see <see cref="Moveset.longestRest"/>.</summary>
        public float Rested { get; private set; }
        /// <summary>The side it went to last in this fight, around its target or beside it: 1 its own right, -1 its left, 0 none yet. For <see cref="SideChoice"/>.</summary>
        public int LastSide { get; private set; }

        internal MovesetInstance(StateTreeInstance tree, StateTreeState state, IFighter fighter, MoveMemory memory)
            => (this.tree, this.state, this.fighter, this.memory) = (tree, state, fighter, memory);

        /// <summary>Seconds until a move is chosen as often as before.</summary>
        public float CooldownLeft(string move) => memory.CooldownLeft(move, tree.Time);

        /// <summary>The move that runs now is used from this moment on: its cooldown begins. An attack says so when it swings; everything else is used from its start.</summary>
        public void Use() { if (current != null) memory.Use(current, tree.Time); }

        /// <summary>It goes to a side, and the next move may go on to it or back. Tasks of your own that go aside say it here.</summary>
        /// <param name="side">1 its own right, -1 its left.</param>
        public void WentTo(int side) => LastSide = System.Math.Sign(side);

        #region Ordering
        string ordered;
        float orderFor;
        float? orderUntil;   // from the first moment on at which it was free to begin

        /// <summary>
        /// The next thing that it does is this move, whatever its share, its cooldown and the situation say: to try something
        /// out while the game runs. It cuts a walk short, but no attack. What the move itself has against it, such as a target
        /// that is too near, is waited for; meanwhile it goes on as usual.
        /// </summary>
        /// <param name="move">Name of the move.</param>
        /// <param name="seconds">When it was free to begin for so long and something still speaks against it, it gives up.</param>
        public void Order(string move, float seconds = 5f)
        {
            (ordered, OrderWaitsFor, orderFor, orderUntil) = (move, null, seconds, null);
            lookAgainAt = 0f;
        }

        /// <summary>The move that was ordered and has not begun yet; null for none.</summary>
        public string Ordered => ordered;
        /// <summary>Why the move that was ordered last did not begin yet, or was given up; null when nothing was against it.</summary>
        public string OrderWaitsFor { get; private set; }

        // Whether what was ordered has begun now.
        bool Obey()
        {
            if (ordered == null || fighter.IsBusy || current is { Kind: MoveKind.Attack } or { IsCommitted: true }) return false;
            TakeOver();
            if (copy.FindMove(ordered) is not { does: { } } move) { (ordered, OrderWaitsFor) = (null, "it has no such move"); return false; }
            OrderWaitsFor = (move.does as IMoveTask)?.WhyNot();
            if (OrderWaitsFor != null)
            {
                if (tree.Time >= (orderUntil ??= tree.Time + orderFor)) ordered = null;
                return false;
            }
            End(MoveEnd.Event);
            ordered = null;
            Take(move, "Ordered");
            return Begin();
        }

        // Without a choice: there is only this one.
        void Take(Move move, string because)
        {
            (current, endOfBand) = (move, float.PositiveInfinity);
            decision = new MoveDecision { Time = tree.Time, Gap = fighter.TargetGap, Situation = because, Move = move.name, Kind = move.Kind, Options = new[] { new MoveOption(move.name, move.Kind, 1f, null) } };
            Remember(decision);
        }
        #endregion

        #region Phases
        /// <summary>Lets the next phase come as soon as it is free, whatever that one says about when: to try something out while the game runs.</summary>
        /// <returns>False when there is none any more.</returns>
        public bool GoOn() => memory.GoesOn = Asset && memory.Phase < Asset.Phases.Count;

        // Whether the move that announces a phase, or begins the fight, has begun now. A phase cuts a walk short, but no attack,
        // and what it knew about its moves before goes on.
        bool Announce()
        {
            var all = Asset.Phases;
            if (!memory.HasBegun) (memory.HasBegun, memory.Announces) = (true, Asset.Opening != "");
            if (all.Count == 0 && !memory.Announces || fighter.IsBusy || current is { Kind: MoveKind.Attack } or { IsCommitted: true } || current != null && current == announcement) return false;
            TakeOver();
            if (!memory.Announces && memory.Phase < all.Count && (memory.GoesOn || whole.Phases[memory.Phase].when is { Count: > 0 } when && AllHold(when)))
            {
                End(MoveEnd.NextPhase);
                (memory.Phase, memory.Announces, memory.GoesOn) = (memory.Phase + 1, true, false);
                (pending, lookAgainAt) = (null, 0f);
                TakeOver();
            }
            if (!memory.Announces) return false;
            bool opens = memory.Phase == 0;
            var phase = !opens && memory.Phase <= all.Count ? all[memory.Phase - 1] : null;
            if (copy.FindMove(opens ? Asset.Opening : phase?.beginsWith ?? "") is not { does: { } } move) { memory.Announces = false; return false; }
            if ((move.does as IMoveTask)?.WhyNot() != null)
            {
                // A beginning that comes later is none.
                if (opens) memory.Announces = false;
                return false;
            }
            End(MoveEnd.NextPhase);
            announcement = move;
            Take(move, opens ? "The fight begins" : phase.name);
            return Begin();
        }
        #endregion

        #region Running
        internal void Start(Moveset asset)
        {
            Asset = asset;
            (changesSpaceAt, strikesAgainAt, Rested, LastSide) = (0f, 0f, 0f, 0);
            (current, decision, pending, announcement) = (null, null, null, null);
            (afterAttack, afterMove, Reacts, interrupted) = (default, default, false, false);
            lookAgainAt = 0f;
            (ordered, OrderWaitsFor) = (null, null);
        }

        internal void Stop()
        {
            if (ordered != null) (ordered, OrderWaitsFor) = (null, "the fight was over");
            End(MoveEnd.Stopped);
            (pending, Reacts, fighter.LookAt) = (null, false, null);
        }

        internal void Dispose()
        {
            foreach (var set in copies)
                if (Application.isPlaying) Object.Destroy(set); else Object.DestroyImmediate(set);
            copies.Clear();
            copy = whole = null;
        }

        /// <summary>Lets the move work, and goes on with the next one.</summary>
        /// <param name="oneAttack">Waits for one of its attacks that can be done from here, does it, and is over.</param>
        internal TaskResult Tick(float dt, Moveset asset, bool oneAttack)
        {
            Asset = asset;
            if (!fighter.Target) return TaskResult.Failed;
            barred.Clear();
            ChangeSpace();
            CountRest(dt);
            var why = current == null ? MoveEnd.None : WhyOver();
            bool cameClose = why == MoveEnd.TargetCameClose;
            // Something that could not be cut short until now is perhaps done, whatever happened meanwhile: it is asked first.
            if (why != MoveEnd.None && !wasCommitted) End(why);
            if (pending != null && TryToReact()) (why, cameClose) = (MoveEnd.None, false);
            if (!oneAttack && (GoesFirst() || TryToStrike())) return TaskResult.Running;
            if (current != null)
            {
                if (fighter.IsBusy && !current.IsCommitted) { interrupted = true; return TaskResult.Running; }
                var result = current.does.OnTick(dt);
                current.does.Result = result;
                if (result == TaskResult.Running && why == MoveEnd.None)
                {
                    wasCommitted = current.IsCommitted;
                    Accompany(dt);
                    return TaskResult.Running;
                }
                End(result == TaskResult.Running ? why : result == TaskResult.Succeeded ? MoveEnd.Done : MoveEnd.Failed, cameClose);
                if (oneAttack) return result;
                // What ended now can lead straight into the next attack: what had to wait for it comes before that.
                if (GoesFirst()) return TaskResult.Running;
            }
            if (fighter.IsBusy || tree.Time < lookAgainAt) return TaskResult.Running;
            for (int i = 0; i < Tries && fighter.Target; i++)
            {
                Reacts = cameClose;
                if (!(oneAttack ? ChooseAttack() : ChooseNext())) break;
                if (Begin()) return TaskResult.Running;
            }
            Reacts = false;
            if (!fighter.Target) return TaskResult.Failed;
            if (!oneAttack) lookAgainAt = tree.Time + LooksAgain;   // that one waits for a single thing, perhaps in a queue
            fighter.LookAt = fighter.Target.position;
            return TaskResult.Running;
        }

        // True: what comes before everything that it would choose itself has begun now.
        bool GoesFirst() => Obey() || Announce();

        // Something other than its own task ends the move.
        MoveEnd WhyOver()
        {
            if (interrupted && !fighter.IsBusy) return MoveEnd.Interrupted;
            if (current.IsCommitted || current.Kind == MoveKind.Attack || fighter.IsBusy) return MoveEnd.None;
            if (decision.From is { breaksOff: true } from && !AllHold(from.conditions)) return MoveEnd.SituationOver;
            float gap = fighter.TargetGap, space = Space;
            if (gap >= space + SpaceMargin) spaceArmed = true;
            if (spaceArmed && gap < space && current.Kind != MoveKind.Defend) return MoveEnd.TargetCameClose;
            return gap > Mathf.Max(endOfBand, (current.does as IMoveTask)?.LeadsTo ?? 0f) + AwayMargin ? MoveEnd.TargetWentAway : MoveEnd.None;
        }

        /// <summary>Metres: the personal space that counts at this moment.</summary>
        public float Space => copy && copy.WithSpace is var set ? Mathf.Lerp(set.personalSpace, Mathf.Max(set.personalSpace, set.widerSpace), wideness) : 0f;

        void ChangeSpace()
        {
            if (!copy || tree.Time < changesSpaceAt) return;
            bool wasOutside = fighter.TargetGap >= Space;
            (wideness, changesSpaceAt) = (Random.value, tree.Time + copy.WithSpace.spaceKeeps.Random());
            if (wasOutside && fighter.TargetGap < Space) spaceArmed = false;   // it grew over the target, who did not come close
        }

        void CountRest(float dt)
        {
            if (current is { Kind: MoveKind.Attack, IsCommitted: true }) Rested = 0f;
            else if (copy && !fighter.IsBusy && fighter.TargetGap <= copy.WithRest.restWithin) Rested += dt;
        }

        bool HasRestedEnough => copy.WithRest is var set && set.longestRest > 0f && Rested >= set.longestRest && fighter.TargetGap <= set.restWithin;

        // True: it has rested enough, and an attack has begun in the place of what it did.
        bool TryToStrike()
        {
            if (current == null || current.Kind is MoveKind.Attack or MoveKind.Defend || current.announces || current.IsCommitted || fighter.IsBusy || tree.Time < strikesAgainAt || !HasRestedEnough) return false;
            strikesAgainAt = tree.Time + LooksAgain;
            var (running, choice, end) = (current, decision, endOfBand);
            if (!ChooseStrike(fighter.TargetGap)) return false;
            var (next, why, nextEnd) = (current, decision, endOfBand);
            (current, decision, endOfBand) = (running, choice, end);
            End(MoveEnd.RestIsOver);
            (current, decision, endOfBand) = (next, why, nextEnd);
            return Begin();
        }

        // False: it was over as soon as it began, and the next one is looked for at once.
        bool Begin()
        {
            float gap = fighter.TargetGap;
            (begunAt, interrupted, wasCommitted, spaceArmed) = (tree.Time, false, false, gap >= Space);
            if (current.Kind != MoveKind.Attack) Use();
            fighter.LookAt = null;
            current.does.Result = TaskResult.Running;
            var result = current.does.OnEnter();
            current.does.Result = result;
            if (result == TaskResult.Running)
            {
                foreach (var task in current.beside) if (task != null) task.Result = task.OnEnter();
                accompanied = true;
                return true;
            }
            barred.Add(current.name);
            End(result == TaskResult.Succeeded ? MoveEnd.Done : MoveEnd.Failed);
            return false;
        }

        void Accompany(float dt)
        {
            foreach (var task in current.beside) if (task is { Result: TaskResult.Running }) task.Result = task.OnTick(dt);
        }

        void End(MoveEnd why, bool cameClose = false)
        {
            if (why is MoveEnd.Event or MoveEnd.NextPhase) (afterAttack, afterMove) = (default, default);   // also when what they follow was over already
            if (current == null) return;
            var over = current;
            // Something that stopped it takes nothing away from it: it comes again.
            if (over == announcement) (announcement, memory.Announces) = (null, memory.Phase > 0 && why != MoveEnd.Done && !(over.Kind == MoveKind.Attack && over.IsCommitted) && !(over.does is IMoveTask { WasDone: true }));
            // Nothing follows an attack that never swung, or another move that was not done to its end. What still was to follow
            // is off as soon as something comes in between.
            if (over.Kind == MoveKind.Attack) (afterAttack, afterMove) = (over.IsCommitted || why == MoveEnd.Done ? new Sequel(over) : default, default);
            else
            {
                if (cameClose || why is not (MoveEnd.Done or MoveEnd.Failed or MoveEnd.TargetWentAway)) (afterAttack, afterMove) = (default, default);
                if (why == MoveEnd.Done && IsNamed(over)) afterMove = new Sequel(over);
            }
            if (accompanied) foreach (var task in over.beside) task?.OnExit();
            accompanied = false;
            over.does.OnExit();
            current = null;
            (decision.End, decision.Seconds) = (why, tree.Time - begunAt);
            (LastEnd, LastMove, Reacts) = (why, over.name, false);
        }
        #endregion

        #region Choosing
        // The parts keep their state in fields, so every character needs its own copy of the assets, and a new one when they change.
        void TakeOver()
        {
            var now = InUse;
            int stamp = now == Asset ? Asset.Stamp : unchecked(Asset.Stamp * 397 + now.Stamp);
            if (copy && builtFor == stamp) return;
            Dispose();
            builtFor = stamp;
            whole = Copy(Asset, 0);
            copy = now == Asset ? whole : Copy(now, 0);
            foreach (var phase in whole.Phases) foreach (var condition in phase.when) condition?.Bind(tree, state);
            foreach (var move in copy.AllMoves)
            {
                move.does?.Bind(tree, state);
                foreach (var task in move.beside) task?.Bind(tree, state);
            }
            foreach (var situation in copy.AllSituations) foreach (var condition in situation.conditions) condition?.Bind(tree, state);
        }

        Moveset Copy(Moveset asset, int depth)
        {
            var own = Object.Instantiate(asset);
            copies.Add(own);
            if (own.basedOn) own.basedOn = depth > 16 ? null : Copy(asset.basedOn, depth + 1);
            return own;
        }

        bool ChooseNext()
        {
            TakeOver();
            float gap = fighter.TargetGap;
            if (HasRestedEnough && !afterMove.Announces && ChooseStrike(gap)) return true;
            if (Follow(ref afterMove, gap) || Follow(ref afterAttack, gap)) return true;
            foreach (var situation in copy.AllSituations)
                if (situation.when == SituationTrigger.NextMove && Holds(situation, gap) && Draw(situation, gap)) return true;
            return false;
        }

        // One of the attacks of the situation that decides now. When that one only has other things to do, it is not the time for one.
        bool ChooseStrike(float gap)
        {
            (onlyAttacks, couldRest) = (true, false);
            bool chosen = false;
            foreach (var situation in copy.AllSituations)
            {
                if (situation.when != SituationTrigger.NextMove || !Holds(situation, gap)) continue;
                chosen = Draw(situation, gap);
                if (chosen || couldRest) break;
            }
            onlyAttacks = false;
            return chosen;
        }

        // The situations that follow a move, one after the other.
        struct Sequel
        {
            readonly Move over;   // null: nothing follows any more
            int next;

            public Sequel(Move over) => (this.over, next) = (over, 0);

            /// <summary>What follows is the attack that the move announced.</summary>
            public bool Announces => over is { announces: true };

            public Situation Next(IReadOnlyList<Situation> all)
            {
                while (over != null && next < all.Count) if (all[next++] is var situation && Follows(situation, over)) return situation;
                this = default;
                return null;
            }
        }

        static bool Follows(Situation situation, Move over)
            => situation.when == SituationTrigger.AfterMove && (situation.afterMoves.Count == 0 ? over.Kind == MoveKind.Attack : situation.afterMoves.Contains(over.name));

        bool IsNamed(Move over)
        {
            foreach (var situation in copy.AllSituations) if (Follows(situation, over)) return true;
            return false;
        }

        bool Follow(ref Sequel sequel, float gap)
        {
            while (sequel.Next(copy.AllSituations) is { } situation)
            {
                if (!memory.IsReady(situation, tree.Time) || !Holds(situation, gap) || !memory.Answers(situation, tree.Time) || !Draw(situation, gap)) continue;
                memory.Use(situation, tree.Time);
                return true;
            }
            return false;
        }

        // From a place where it cannot walk to the target, the distances of the table say nothing: every attack counts with its
        // largest weight, and one that cools down is waited for.
        bool ChooseAttack()
        {
            TakeOver();
            options.Clear();
            hat.Clear();
            foreach (var move in copy.AllMoves)
            {
                if (move.Kind != MoveKind.Attack) continue;
                float weight = 0f;
                foreach (var situation in copy.AllSituations)
                    if (situation.when == SituationTrigger.NextMove)
                        foreach (var band in situation.bands)
                            foreach (var choice in band.choices) if (choice.move == move.name) weight = Mathf.Max(weight, choice.weight);
                Consider(move, weight, 0f);
            }
            return Pick(null, "One attack", 0, float.PositiveInfinity, fighter.TargetGap);
        }

        bool Holds(Situation situation, float gap)
        {
            if (situation.BandAt(gap) < 0 || (situation.sides & SideOfTarget) == 0) return false;
            return AllHold(situation.conditions);
        }

        static bool AllHold(List<StateCondition> conditions)
        {
            foreach (var condition in conditions) if (condition != null && !condition.Holds) return false;
            return true;
        }

        /// <summary>Where the target is, seen from the character.</summary>
        public TargetSides SideOfTarget
        {
            get
            {
                var body = tree.Owner.transform;
                if (!fighter.Target) return TargetSides.Front;
                float angle = Mathf.DeltaAngle(body.eulerAngles.y, LazyMath.Yaw(fighter.Target.position - body.position));
                return Mathf.Abs(angle) <= 45f ? TargetSides.Front : Mathf.Abs(angle) > 135f ? TargetSides.Behind : angle > 0f ? TargetSides.Right : TargetSides.Left;
            }
        }

        bool Draw(Situation situation, float gap)
        {
            int band = situation.BandAt(gap);
            if (band < 0) return false;
            options.Clear();
            hat.Clear();
            foreach (var choice in situation.bands[band].choices) if (copy.FindMove(choice.move) is { does: { } } move) Consider(move, choice.weight, move.whileCooling);
            return Pick(situation, situation.name, band, situation.EndOf(band), gap);
        }

        void Consider(Move move, float weight, float whileCooling)
        {
            if (weight <= 0f) return;
            if (memory.CooldownLeft(move.name, tree.Time) > 0f) weight *= whileCooling * 0.01f;
            string whyNot = weight <= 0f ? "cools down" : barred.Contains(move.name) ? "was over at once" : (move.does as IMoveTask)?.WhyNot();
            if (onlyAttacks && whyNot == null && move.Kind != MoveKind.Attack && !move.announces) (couldRest, whyNot) = (true, "it has rested enough");
            options.Add(new MoveOption(move.name, move.Kind, whyNot == null ? weight : 0f, whyNot));
            if (whyNot == null) hat.Add((move, weight));
        }

        bool Pick(Situation from, string situation, int band, float end, float gap)
        {
            if (hat.Count == 0) return false;
            float total = 0f;
            foreach (var (_, weight) in hat) total += weight;
            float roll = Random.value * total;
            var chosen = hat[hat.Count - 1].move;
            foreach (var (move, weight) in hat) if ((roll -= weight) < 0f) { chosen = move; break; }
            (current, endOfBand) = (chosen, end);
            decision = new MoveDecision { Time = tree.Time, Gap = gap, From = from, Situation = situation, Band = band, Move = chosen.name, Kind = chosen.Kind, Options = options.ToArray() };
            Remember(decision);
            return true;
        }

        void Remember(MoveDecision choice)
        {
            if (decisions.Count == Remembered) decisions.RemoveAt(0);
            decisions.Add(choice);
        }

        #endregion

        #region Reacting
        /// <summary>Something happened. The first situation that waits for it and holds now decides whether it answers. Those below one that is about to answer already are not asked.</summary>
        internal void Hear(GameplayTag tag)
        {
            if (current != null)
            {
                current.does.OnEvent(tag);
                foreach (var task in current.beside) if (task is { Result: TaskResult.Running }) task.OnEvent(tag);
            }
            if (!fighter.Target) return;
            bool committed = current is { IsCommitted: true }, busy = fighter.IsBusy || committed;
            TakeOver();
            float gap = fighter.TargetGap;
            foreach (var situation in copy.AllSituations)
            {
                if (situation.when != SituationTrigger.Event || busy && !situation.evenWhileBusy && (committed || !situation.breaksFree) || !tag.Matches(situation.eventTag) || !memory.IsReady(situation, tree.Time) || !Holds(situation, gap))
                {
                    if (situation == pending) return;
                    continue;
                }
                if (!memory.Answers(situation, tree.Time)) return;
                memory.Use(situation, tree.Time);
                (pending, pendingAt) = (situation, tree.Time + situation.delay);
                pendingUntil = pendingAt + situation.triesFor;
                return;
            }
        }

        // True: it does, with the move that has begun now.
        bool TryToReact()
        {
            if (tree.Time < pendingAt) return false;
            bool free = (pending.breaksFree || !fighter.IsBusy) && !(current is { IsCommitted: true });
            var (running, choice, end) = (current, decision, endOfBand);
            Reacts = true;
            if (free && Holds(pending, fighter.TargetGap) && Draw(pending, fighter.TargetGap))
            {
                var (next, why, nextEnd) = (current, decision, endOfBand);
                (current, decision, endOfBand) = (running, choice, end);
                End(MoveEnd.Event);
                (current, decision, endOfBand, Reacts, pending) = (next, why, nextEnd, true, null);
                Begin();
                return true;
            }
            Reacts = false;
            if (tree.Time >= pendingUntil) pending = null;
            return false;
        }
        #endregion
    }
}

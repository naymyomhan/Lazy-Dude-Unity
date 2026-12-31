using System;
using System.Collections.Generic;
using LazyDude.Tags;
using UnityEngine;
using Random = UnityEngine.Random;

namespace LazyDude.AI
{
    /// <summary>
    /// Fights by a <see cref="Moveset"/>: it chooses a move by the situation, lets it work, and chooses the next one. It never
    /// ends the state by itself, unless there is no target; the State Tree says when the fight is over. The AI has to
    /// implement <see cref="IFighter"/>.
    /// </summary>
    [Serializable] public class MovesetTask : StateTask
    {
        /// <summary>The moveset; none for the one of the character, so that one tree serves every kind of them.</summary>
        [Tooltip("None: the one that the character brings along, so that one tree serves every kind of them.")]
        public Moveset moveset;
        /// <summary>Does one attack instead of going on.</summary>
        [Tooltip("Stands and waits for one of its attacks that can be done from here, whatever the distance, does it and is done. For a place from where it cannot walk to the target.")]
        public bool oneAttack;

        IFighter fighter;
        MovesetInstance run;

        Moveset Asset => moveset ? moveset : fighter?.Moveset;

        /// <inheritdoc/>
        protected override void OnBound()
        {
            fighter = Agent as IFighter;
            if (fighter == null) return;
            run = new MovesetInstance(Tree, State, fighter, Tree.MoveMemory);
            Tree.Disposed += run.Dispose;
        }

        /// <inheritdoc/>
        protected internal override TaskResult OnEnter()
        {
            if (!Asset) return TaskResult.Failed;
            Tree.Moves = run;
            run.Start(Asset);
            return TaskResult.Running;
        }

        /// <inheritdoc/>
        protected internal override TaskResult OnTick(float dt) => Asset ? run.Tick(dt, Asset, oneAttack) : TaskResult.Failed;
        /// <inheritdoc/>
        protected internal override void OnEvent(GameplayTag tag) => run?.Hear(tag);

        /// <inheritdoc/>
        protected internal override void OnExit()
        {
            if (Tree.Moves != run || run == null) return;
            run.Stop();
            Tree.Moves = null;
        }

        /// <inheritdoc/>
        public override string Describe() => (oneAttack ? "one attack of " : "fight by ") + (moveset ? moveset.name : "its own moveset");
        /// <inheritdoc/>
        public override void Validate(List<string> problems) { }
    }

    /// <summary>How fast somebody walks: not always the same, or it looks like a machine.</summary>
    [Serializable] public class WalkPace
    {
        /// <summary>Metres per second; both 0 for its usual speed.</summary>
        [Tooltip("Metres per second, at random between the two. Both 0: its usual speed.")]
        public FloatRange speed = new FloatRange(1.2f, 2f);
        /// <summary>Seconds it keeps a speed before it takes another.</summary>
        [Tooltip("Seconds it keeps a speed before it takes another.")]
        public FloatRange keeps = new FloatRange(1f, 2f);

        float left;

        /// <summary>From one speed to another.</summary>
        public WalkPace() { }
        /// <summary>From one speed to another.</summary>
        public WalkPace(float min, float max) => speed = new FloatRange(min, max);

        /// <summary>The walk begins.</summary>
        public void Begin(IFighter fighter) { left = 0f; Tick(fighter, 0f); }
        /// <summary>Call it in every tick of the walk.</summary>
        public void Tick(IFighter fighter, float dt)
        {
            if ((left -= dt) > 0f) return;
            fighter.WalkSpeed = speed.max > 0f ? speed.Random() : null;
            left = Mathf.Max(0.1f, keeps.Random());
        }
        /// <summary>The walk is over: back to its usual speed.</summary>
        public void End(IFighter fighter) => fighter.WalkSpeed = null;

        /// <summary>Adds one sentence per setting that makes no sense.</summary>
        public void Validate(List<string> problems)
        {
            if (!speed.IsSound) problems.Add("Speed: the first number must not be larger than the second.");
            if (!keeps.IsSound) problems.Add("Keeps: the first number must not be larger than the second.");
        }
    }

    /// <summary>
    /// Whether somebody who goes up to its target walks there with care or runs. How fast it goes tells the player what it
    /// wants: let whatever only waits and watches walk, and give this to what strikes at the end. It is decided once, where
    /// the way begins; one that walks starts to run when the target gets too far away or keeps away from it, one that runs goes on
    /// running.
    /// <para>Call <see cref="Begin"/>, <see cref="Tick"/> and <see cref="End"/> instead of those of the <see cref="WalkPace"/>.</para>
    /// </summary>
    [Serializable] public class RunUp
    {
        /// <summary>Per cent of the times that it runs.</summary>
        [Tooltip("Per cent of the times that it runs up instead of walking. 0: it only runs when it answers to something, such as a target that drinks.")]
        [Range(0f, 100f)] public float chance;
        /// <summary>From how far away.</summary>
        [Tooltip("Metres between the two bodies. Nearer than the first number it walks, farther away than the second it always runs, in between the chance decides.")]
        public FloatRange from = new FloatRange(2.5f, 6f);
        /// <summary>Metres per second; both 0 for its usual speed.</summary>
        [Tooltip("Metres per second, at random between the two. Both 0: its usual speed.")]
        public FloatRange speed;
        /// <summary>Seconds that it walks without getting nearer until it runs; 0: it walks on.</summary>
        [Tooltip("Seconds that it walks without getting nearer, because the target backs off or goes around it, until it runs. This counts whatever the chance is. 0: it walks on.")]
        [Min(0f)] public float losesPatience;

        const float Nearer = 0.25f;   // metres that count as getting nearer
        float nearest, waited;

        /// <summary>It never runs by itself.</summary>
        public RunUp() { }
        /// <summary>It runs so often, between these distances, at such a speed.</summary>
        public RunUp(float chance, FloatRange from, FloatRange speed) => (this.chance, this.from, this.speed) = (chance, from, speed);

        /// <summary>It runs on this way.</summary>
        public bool IsRunning { get; private set; }

        /// <summary>Whether it runs from so far away.</summary>
        /// <param name="gap">Metres between the two bodies.</param>
        /// <param name="luck">0 to 1; it runs when this is less than its chance.</param>
        public bool RunsFrom(float gap, float luck) => chance > 0f && (gap > from.max || gap >= from.min && luck * 100f < chance);

        /// <summary>The way begins: decides whether it walks or runs.</summary>
        /// <param name="fighter">Who goes.</param>
        /// <param name="pace">How fast it walks when it does not run.</param>
        /// <param name="answers">It answers to something and has no time to lose: it runs whatever the numbers say, see <see cref="MovesetInstance.Reacts"/>.</param>
        public void Begin(IFighter fighter, WalkPace pace, bool answers = false)
        {
            IsRunning = answers || RunsFrom(fighter.TargetGap, Random.value);
            if (IsRunning) Run(fighter);
            else pace.Begin(fighter);
            (nearest, waited) = (fighter.TargetGap, 0f);
        }

        /// <summary>Call it in every tick of the way.</summary>
        public void Tick(IFighter fighter, WalkPace pace, float dt)
        {
            if (IsRunning) return;
            if (chance > 0f && fighter.TargetGap > from.max || KeepsAway(fighter.TargetGap, dt)) Run(fighter);
            else pace.Tick(fighter, dt);
        }

        bool KeepsAway(float gap, float dt)
        {
            if (gap <= nearest - Nearer) (nearest, waited) = (gap, 0f);
            else waited += dt;
            return losesPatience > 0f && waited >= losesPatience;
        }

        /// <summary>The way is over: back to its usual speed.</summary>
        public void End(IFighter fighter) => (IsRunning, fighter.WalkSpeed) = (false, null);

        void Run(IFighter fighter) => (IsRunning, fighter.WalkSpeed) = (true, speed.max > 0f ? speed.Random() : null);

        /// <summary>In a few words, such as "runs 50 % of the times from 2.5 m on, always from 6 m on"; empty when it never runs by itself.</summary>
        public string Describe()
            => chance <= 0f ? "" : chance >= 100f ? $"runs from {from.min:0.##} m on" : $"runs {chance:0.#} % of the times from {from.min:0.##} m on, always from {from.max:0.##} m on";

        /// <summary>Adds one sentence per setting that makes no sense.</summary>
        public void Validate(List<string> problems)
        {
            if (!from.IsSound) problems.Add("Run Up, From: the first number must not be larger than the second.");
            if (!speed.IsSound) problems.Add("Run Up, Speed: the first number must not be larger than the second.");
        }
    }

    /// <summary>
    /// Goes around the target for a while, looks at it and keeps its distance, now faster, now slower. All distances are the
    /// room between the two bodies.
    /// </summary>
    [Serializable] public class WalkAroundTask : CircleTask, IMoveTask
    {
        /// <summary>Metres it keeps between the bodies.</summary>
        [Tooltip("Metres between the two bodies. Nearer it steps back, farther away it comes closer.")]
        public FloatRange distance = new FloatRange(2f, 3f);
        /// <summary>To which side it goes. A wall, an edge and its place in a crowd come first.</summary>
        [Tooltip("To which side it goes, seen from itself. Same As Before goes on to where its last walk or hop in this fight went. A wall, an edge and its place in a crowd come first: there it turns back.")]
        public SideChoice side;
        /// <summary>How long.</summary>
        [Tooltip("Seconds, at random between the two. Both 0: without end.")]
        public FloatRange seconds = new FloatRange(1f, 2f);
        /// <summary>How fast.</summary>
        public WalkPace pace = new WalkPace();

        float left;

        /// <summary>The AI as a fighter; null when it is none.</summary>
        protected IFighter Fighter { get; private set; }
        /// <inheritdoc/>
        protected override void OnBound() => Fighter = Agent as IFighter;
        /// <inheritdoc/>
        protected override SideChoice? Begins => side;
        /// <inheritdoc/>
        protected override (float min, float max) Distance { get { float bodies = Footwork.Bodies(Owner, Fighter); return (distance.min + bodies, distance.max + bodies); } }

        /// <inheritdoc/>
        protected internal override TaskResult OnEnter()
        {
            if (Fighter == null) return TaskResult.Failed;
            left = seconds.max > 0f ? seconds.Random() : float.PositiveInfinity;
            pace.Begin(Fighter);
            return base.OnEnter();
        }

        /// <inheritdoc/>
        protected internal override TaskResult OnTick(float dt)
        {
            if ((left -= dt) <= 0f) return TaskResult.Succeeded;
            pace.Tick(Fighter, dt);
            return base.OnTick(dt);
        }

        /// <inheritdoc/>
        protected internal override void OnExit()
        {
            if (Fighter != null) pace.End(Fighter);
            base.OnExit();
        }

        /// <inheritdoc/>
        public virtual MoveKind Kind => MoveKind.Circle;
        bool IMoveTask.IsCommitted => false;
        float IMoveTask.LeadsTo => distance.max;
        /// <inheritdoc/>
        public virtual string WhyNot() => null;
        /// <inheritdoc/>
        public override string Describe() => $"walk around the target at {distance} m{(side == SideChoice.Either ? "" : " " + side.InWords())}{(seconds.max > 0f ? $" for {seconds} s" : "")}";
        /// <inheritdoc/>
        public override void Validate(List<string> problems)
        {
            if (!distance.IsSound || distance.max <= 0f) problems.Add("Distance: the first number must not be larger than the second, and that one has to be more than 0.");
            if (!seconds.IsSound) problems.Add("Seconds: the first number must not be larger than the second.");
            pace.Validate(problems);
        }
    }

    /// <summary>
    /// Goes up to the target. It keeps looking at it and walks with care, or runs, as its <see cref="RunUp"/> says. Around a target with a
    /// <see cref="CrowdRing"/> it comes from its own side.
    /// </summary>
    [Serializable] public class ApproachTargetTask : StateTask, IMoveTask
    {
        /// <summary>It is there when so much room is left between the bodies.</summary>
        [Tooltip("Metres between the two bodies where it stops.")]
        [Min(0f)] public float until = 1.2f;
        /// <summary>Gives up after so long.</summary>
        [Tooltip("Seconds it walks at most, at random between the two. Both 0: until it is there.")]
        public FloatRange seconds = new FloatRange(1f, 2f);
        /// <summary>How fast.</summary>
        public WalkPace pace = new WalkPace();
        /// <summary>When it runs instead.</summary>
        [Tooltip("When it runs instead of walking.")]
        public RunUp runUp = new RunUp();
        /// <summary>Keeps looking at the target instead of where it goes.</summary>
        [Tooltip("Keeps looking at the target, as long as nothing is in the way. Off: it looks where it goes, for one that runs.")]
        public bool looksAtTarget = true;

        IFighter fighter;
        float left;

        /// <inheritdoc/>
        protected override void OnBound() => fighter = Agent as IFighter;

        /// <inheritdoc/>
        protected internal override TaskResult OnEnter()
        {
            if (fighter == null || !fighter.Target) return TaskResult.Failed;
            if (fighter.TargetGap <= until) return TaskResult.Succeeded;
            left = seconds.max > 0f ? seconds.Random() : float.PositiveInfinity;
            runUp.Begin(fighter, pace, Tree.Moves is { Reacts: true });
            Footwork.WalkUp(Owner, fighter, until);
            if (looksAtTarget) fighter.LookAt = fighter.Target.position;
            return TaskResult.Running;
        }

        /// <inheritdoc/>
        protected internal override TaskResult OnTick(float dt)
        {
            if (!fighter.Target) return TaskResult.Failed;
            if (fighter.TargetGap <= until || (left -= dt) <= 0f) return TaskResult.Succeeded;
            runUp.Tick(fighter, pace, dt);
            bool isWay = Footwork.WalkUp(Owner, fighter, until);
            fighter.LookAt = looksAtTarget && Footwork.GoesStraight(fighter) ? fighter.Target.position : null;
            return isWay ? TaskResult.Running : TaskResult.Failed;
        }

        /// <inheritdoc/>
        protected internal override void OnExit()
        {
            if (fighter == null) return;
            fighter.Mover.Stop();
            fighter.LookAt = null;
            runUp.End(fighter);
        }

        /// <inheritdoc/>
        public MoveKind Kind => MoveKind.Approach;
        bool IMoveTask.IsCommitted => false;
        string IMoveTask.WhyNot() => fighter != null && fighter.TargetGap <= until ? "is there already" : null;
        /// <inheritdoc/>
        public override string Describe() => $"go up to {until:0.##} m{(runUp.Describe() is { Length: > 0 } runs ? ", " + runs : "")}";
        /// <inheritdoc/>
        public override void Validate(List<string> problems)
        {
            if (!seconds.IsSound) problems.Add("Seconds: the first number must not be larger than the second.");
            pace.Validate(problems);
            runUp.Validate(problems);
        }
    }

    /// <summary>Walks backwards away from the target and keeps looking at it, until there is enough room or nothing behind it is free.</summary>
    [Serializable] public class BackOffTask : CircleTask, IMoveTask
    {
        // Moving less than this in this time it stands at a wall or at an edge.
        const float Stands = 0.05f, StandsFor = 0.4f;
        // Aimed at so far behind the goal, it goes straight back up to the end.
        const float Beyond = 3f;

        /// <summary>Metres between the bodies that it wants.</summary>
        [Tooltip("Metres between the two bodies where it stops.")]
        [Min(0f)] public float until = 3f;
        /// <summary>Stops after so long.</summary>
        [Tooltip("Seconds it walks at most, at random between the two.")]
        public FloatRange seconds = new FloatRange(0.8f, 1.6f);
        /// <summary>How fast.</summary>
        public WalkPace pace = new WalkPace();

        IFighter fighter;
        float left, untilCheck;
        Vector3 before;

        /// <inheritdoc/>
        protected override void OnBound() => fighter = Agent as IFighter;
        /// <inheritdoc/>
        protected override SideChoice? Begins => null;
        /// <inheritdoc/>
        protected override (float min, float max) Distance { get { float bodies = Footwork.Bodies(Owner, fighter); return (until + bodies, until + bodies + Beyond); } }

        /// <inheritdoc/>
        protected internal override TaskResult OnEnter()
        {
            if (fighter == null || !fighter.Target) return TaskResult.Failed;
            (left, untilCheck, before) = (seconds.Random(), StandsFor, Owner.transform.position);
            pace.Begin(fighter);
            return base.OnEnter();
        }

        /// <inheritdoc/>
        protected internal override TaskResult OnTick(float dt)
        {
            if (fighter.TargetGap >= until || (left -= dt) <= 0f) return TaskResult.Succeeded;
            if ((untilCheck -= dt) <= 0f)
            {
                Vector3 now = Owner.transform.position;
                if ((now - before).magnitude < Stands) return TaskResult.Failed;
                (untilCheck, before) = (StandsFor, now);
            }
            pace.Tick(fighter, dt);
            return base.OnTick(dt);
        }

        /// <inheritdoc/>
        protected internal override void OnExit()
        {
            if (fighter != null) pace.End(fighter);
            base.OnExit();
        }

        /// <inheritdoc/>
        public MoveKind Kind => MoveKind.Retreat;
        bool IMoveTask.IsCommitted => false;
        float IMoveTask.LeadsTo => until;
        string IMoveTask.WhyNot() => fighter != null && fighter.TargetGap >= until ? "far enough away" : null;
        /// <inheritdoc/>
        public override string Describe() => $"back off to {until:0.##} m";
        /// <inheritdoc/>
        public override void Validate(List<string> problems)
        {
            if (!seconds.IsSound || seconds.max <= 0f) problems.Add("Seconds: the first number must not be larger than the second, and that one has to be more than 0.");
            pace.Validate(problems);
        }
    }

    /// <summary>What walks in a fight have in common.</summary>
    public static class Footwork
    {
        /// <summary>From the middle of the character and that of its target to their edges, together.</summary>
        public static float Bodies(GameObject owner, IFighter fighter)
            => fighter.Target ? Mathf.Max(0f, LazyMath.Flat(owner.transform.position - fighter.Target.position).magnitude - fighter.TargetGap) : 0f;

        /// <summary>It walks straight to where it wants to be; false while it has to go around something.</summary>
        public static bool GoesStraight(IFighter fighter) => fighter.Mover.Corners is not { Length: > 2 };

        /// <summary>Walks to a place so near to the target, from its own side when several are around it. Call it in every tick.</summary>
        /// <param name="owner">The character.</param>
        /// <param name="fighter">Its AI.</param>
        /// <param name="gap">Metres between the two bodies; it aims a little nearer, so that it gets there while the target moves away.</param>
        /// <returns>There is a way.</returns>
        public static bool WalkUp(GameObject owner, IFighter fighter, float gap)
        {
            Vector3 goal = CrowdRing.PlaceAround(fighter.Target, owner, gap * 0.5f + Bodies(owner, fighter));
            if (fighter.Mover.IsMoving) fighter.Mover.UpdateGoal(goal);
            else fighter.Mover.MoveTo(goal, 0f);
            return fighter.Mover.Status != MoveStatus.Failed;
        }
    }
}

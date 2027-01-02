using System;
using System.Collections.Generic;
using System.Linq;
using LazyDude.AI;
using LazyDude.AI.EditorTools;
using LazyDude.Tags;
using NUnit.Framework;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace LazyDude.Tests
{
    /// <summary>Movesets: M1 to M61 and FP1 to FP16 of the test tables.</summary>
    [NoAutoStaticsCleanup]
    public class MovesetTests
    {
        class Fighter : MonoBehaviour, IFighter, IPathMover
        {
            public Transform target;
            public Moveset moveset;
            public float? gap;   // null: measured
            public float speed = 2f;
            public Vector3 lastStep;
            public Transform Target => target;
            public Moveset Moveset => moveset;
            public float TargetGap => !target ? float.PositiveInfinity : gap ?? Mathf.Max(0f, LazyMath.Flat(target.position - transform.position).magnitude - 0.8f);
            public bool IsBusy { get; set; }
            public float? WalkSpeed { get; set; }
            public PathFollower Mover { get; private set; }
            public Vector3? LookAt { get; set; }
            public Vector3 Feet => transform.position;
            public float Radius => 0.4f;
            public float Height => 1.8f;
            public void Walk(Vector3 direction) => transform.position += lastStep = direction * ((WalkSpeed ?? speed) / 60f);
            public void Prepare() => Mover = new PathFollower(this);
        }

        // A move whose result, objections and point of no return the test decides.
        [Serializable] class Act : StateTask, IMoveTask
        {
            public string label;
            public MoveKind kind;
            public int number;
            protected override TaskResult OnEnter() { Log.Add("+" + label); Numbers[label] = number; return Results.TryGetValue(label + "!", out var result) ? result : TaskResult.Running; }
            protected override TaskResult OnTick(float dt) => Results.TryGetValue(label, out var result) ? result : TaskResult.Running;
            protected override void OnEvent(GameplayTag tag) => Log.Add(label + " hears " + tag.ShortName);
            protected override void OnExit() => Log.Add("-" + label);
            public MoveKind Kind => kind;
            public bool IsCommitted => Committed.Contains(label);
            public bool WasDone => Flags.Contains(label + " was done");
            public string WhyNot() => Objections.TryGetValue(label, out string why) ? why : null;
        }

        [Serializable] class Flag : StateCondition
        {
            public string flag;
            protected override bool Test() => Flags.Contains(flag);
        }

        static readonly List<string> Log = new List<string>();
        static readonly Dictionary<string, TaskResult> Results = new Dictionary<string, TaskResult>();
        static readonly Dictionary<string, string> Objections = new Dictionary<string, string>();
        static readonly Dictionary<string, int> Numbers = new Dictionary<string, int>();
        static readonly HashSet<string> Committed = new HashSet<string>(), Flags = new HashSet<string>();
        static readonly GameplayTag Drinks = new GameplayTag("Event.Drinks"), Swings = new GameplayTag("Event.Swings");
        static readonly Vector3 Origin = new Vector3(9000f, 0f, 9000f);
        const float Frame = 1f / 60f;

        readonly List<Object> made = new List<Object>();
        Moveset set;
        Fighter fighter;
        StateTreeInstance run;
        NavMeshDataInstance navMesh;

        [SetUp] public void SetUp()
        {
            Log.Clear(); Results.Clear(); Objections.Clear(); Numbers.Clear(); Committed.Clear(); Flags.Clear();
            UnityEngine.Random.InitState(7);
            set = NewSet();
            fighter = Make("fighter", Vector3.zero).AddComponent<Fighter>();
            fighter.target = Make("target", Vector3.forward * 5f).transform;
            fighter.moveset = set;
            fighter.gap = 3f;
            fighter.Prepare();
        }

        [TearDown] public void TearDown()
        {
            run?.Dispose();
            run = null;
            navMesh.Remove();
            foreach (var thing in made) if (thing) Object.DestroyImmediate(thing);
            made.Clear();
        }

        GameObject Make(string name, Vector3 at)
        {
            var thing = new GameObject(name);
            thing.transform.position = Origin + at;
            made.Add(thing);
            return thing;
        }

        Moveset NewSet(Moveset basedOn = null)
        {
            var asset = ScriptableObject.CreateInstance<Moveset>();
            asset.basedOn = basedOn;
            made.Add(asset);
            return asset;
        }

        static Move Add(Moveset to, string name, MoveKind kind = MoveKind.Circle, float cooldown = 0f, float whileCooling = 0f, int number = 0)
        {
            var move = new Move { name = name, cooldown = cooldown, whileCooling = whileCooling, does = new Act { label = name, kind = kind, number = number } };
            to.moves.Add(move);
            to.Changed();
            return move;
        }

        static MoveBand Band(float until, params (string move, float weight)[] choices)
            => new MoveBand { until = until, choices = choices.Select(c => new MoveChoice { move = c.move, weight = c.weight }).ToList() };

        static Situation When(Moveset to, string name, params MoveBand[] bands)
        {
            var situation = new Situation { name = name, bands = bands.ToList(), endless = true };
            to.situations.Add(situation);
            to.Changed();
            return situation;
        }

        void Begin(bool oneAttack = false)
        {
            var tree = ScriptableObject.CreateInstance<StateTree>();
            tree.Add("Fight").tasks.Add(new MovesetTask { oneAttack = oneAttack });
            run = new StateTreeInstance(tree, fighter.gameObject);
            Object.DestroyImmediate(tree);
            run.Start();
        }

        void Step() { run.Tick(Frame); fighter.Mover.Tick(); }
        void Play(float seconds) { for (float t = 0f; t < seconds - 0.001f; t += Frame) Step(); }
        string Now => run.Moves?.Current;
        static string Heard { get { string log = string.Join(" ", Log); Log.Clear(); return log; } }

        [Test] public void ChoosesByDistance([Values(0f, 1.49f, 1.5f, 3.99f, 4f, 50f)] float gap)   // M1
        {
            foreach (string move in new[] { "Near", "Middle", "Far" }) Add(set, move);
            When(set, "Usual", Band(1.5f, ("Near", 1f)), Band(4f, ("Middle", 1f)), Band(8f, ("Far", 1f)));
            fighter.gap = gap;
            Begin();
            run.Tick(Frame);
            Assert.That(Now, Is.EqualTo(gap < 1.5f ? "Near" : gap < 4f ? "Middle" : "Far"));
        }

        [Test] public void FollowsTheWeights()   // M2
        {
            Add(set, "Often"); Add(set, "Seldom"); Add(set, "Never"); Add(set, "Cannot");
            When(set, "Usual", Band(1f, ("Often", 60f), ("Seldom", 20f), ("Never", 0f), ("Cannot", 500f)));
            Objections["Cannot"] = "too far";
            Results["Often"] = Results["Seldom"] = TaskResult.Succeeded;
            Begin();
            for (int i = 0; i < 4000; i++) run.Tick(Frame);
            int often = Log.Count(l => l == "+Often"), seldom = Log.Count(l => l == "+Seldom");
            Assert.That(often + seldom, Is.GreaterThan(3000), "the next one begins without a pause");
            Assert.That(often / (float)(often + seldom), Is.EqualTo(0.75f).Within(0.03f));
            Assert.That(Log, Has.None.EqualTo("+Never").And.None.EqualTo("+Cannot"));
            var last = run.Moves.Decisions[^1];
            Assert.That(last.Options.Single(o => o.move == "Cannot").whyNot, Is.EqualTo("too far"));
            Assert.That(last.Share, Is.EqualTo(75f).Or.EqualTo(25f));
        }

        [Test] public void TheFirstSituationThatHoldsDecides()   // M3
        {
            Add(set, "Turn"); Add(set, "Rage"); Add(set, "Walk");
            var behind = When(set, "Behind", Band(1f, ("Turn", 1f)));
            behind.sides = TargetSides.Behind;
            When(set, "Angry", Band(1f, ("Rage", 1f))).conditions.Add(new Flag { flag = "angry" });
            When(set, "Usual", Band(1f, ("Walk", 1f)));
            Begin();
            run.Tick(Frame);
            Assert.That(Now, Is.EqualTo("Walk"));
            Assert.That(run.Moves.SideOfTarget, Is.EqualTo(TargetSides.Front));

            Flags.Add("angry");
            Results["Walk"] = TaskResult.Succeeded;
            run.Tick(Frame);
            Assert.That(Now, Is.EqualTo("Rage"));
            fighter.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            Results["Rage"] = TaskResult.Succeeded;
            run.Tick(Frame);
            Assert.That(Now, Is.EqualTo("Turn"));
            Assert.That(run.Moves.Decision.Situation, Is.EqualTo("Behind"));
            fighter.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            Assert.That(run.Moves.SideOfTarget, Is.EqualTo(TargetSides.Left));
        }

        [Test] public void ASituationThatHasNothingToDoIsPassed()   // M4
        {
            Add(set, "Strike", MoveKind.Attack); Add(set, "Walk");
            var close = When(set, "Close", Band(2f, ("Strike", 1f)));
            close.endless = false;
            When(set, "Usual", Band(1f, ("Walk", 1f)));
            fighter.gap = 1f;
            Objections["Strike"] = "no stamina";
            Begin();
            run.Tick(Frame);
            Assert.That(Now, Is.EqualTo("Walk"));
        }

        [Test] public void AMoveCoolsDown([Values(0f, 20f)] float share)   // M5
        {
            Add(set, "Slash", MoveKind.Attack, cooldown: 4f, whileCooling: share); Add(set, "Walk");
            When(set, "Usual", Band(1f, ("Slash", 100f), ("Walk", 20f)));
            Results["Slash"] = Results["Walk"] = TaskResult.Succeeded;
            Objections["Walk"] = "first the slash";
            Begin();
            run.Tick(Frame);
            Assert.That(Heard, Does.StartWith("+Slash"));
            Assert.That(run.Moves.CooldownLeft("Slash"), Is.EqualTo(0f), "an attack is used when it strikes, and this one never did");
            Results.Remove("Slash");
            run.Tick(Frame);
            run.Moves.Use();
            Objections.Clear();
            Assert.That(run.Moves.CooldownLeft("Slash"), Is.EqualTo(4f).Within(0.001f));
            Results["Slash"] = TaskResult.Succeeded;
            Play(3.9f);
            int slashes = Log.Count(l => l == "+Slash"), walks = Log.Count(l => l == "+Walk");
            if (share == 0f) Assert.That(slashes, Is.EqualTo(0));
            else Assert.That(slashes / (float)(slashes + walks), Is.EqualTo(0.5f).Within(0.12f));
            Play(0.2f);
            Log.Clear();
            Play(4f);
            slashes = Log.Count(l => l == "+Slash");
            Assert.That(slashes / (float)(slashes + Log.Count(l => l == "+Walk")), Is.EqualTo(100f / 120f).Within(0.09f), "as often as before");
        }

        [Test] public void WalkingIsOverWhenTheTargetComesClose()   // M6
        {
            Add(set, "Walk"); Add(set, "Strike", MoveKind.Attack);
            When(set, "Usual", Band(1.5f, ("Strike", 1f)), Band(4f, ("Walk", 1f)));
            Begin();
            Play(0.5f);
            Assert.That(Now, Is.EqualTo("Walk"));
            fighter.gap = 1.4f;
            run.Tick(Frame);
            Assert.That(Now, Is.EqualTo("Strike"), "in the same frame");
            Assert.That(run.Moves.LastEnd, Is.EqualTo(MoveEnd.TargetCameClose));
            Assert.That(run.Moves.Decisions[0].End, Is.EqualTo(MoveEnd.TargetCameClose));
        }

        [Test] public void ATargetThatComesCloseIsAnswered()   // M27
        {
            bool reacts = false;
            Add(set, "Walk"); Add(set, "Strike", MoveKind.Attack);
            When(set, "Usual", Band(1.5f, ("Strike", 1f)), Band(4f, ("Walk", 1f)));
            Begin();
            Play(0.5f);
            Assert.That(run.Moves.Reacts, Is.False);
            fighter.gap = 1.4f;
            run.Tick(Frame);
            reacts = run.Moves.Reacts;
            Assert.That(reacts, Is.True, "so its attack goes before those of the others");
            Results["Strike"] = TaskResult.Succeeded;
            run.Tick(Frame);
            Assert.That(run.Moves.Reacts, Is.False, "the next one is an attack like any other");
        }

        [Test] public void AWalkEndsWithItsSituation([Values(false, true)] bool breaksOff)   // M28
        {
            Add(set, "Wait"); Add(set, "Walk"); Add(set, "Strike", MoveKind.Attack);
            var waits = When(set, "Waits", Band(8f, ("Wait", 1f)));
            waits.conditions.Add(new Flag { flag = "waits" });
            waits.breaksOff = breaksOff;
            When(set, "Usual", Band(8f, ("Walk", 1f)));
            Flags.Add("waits");
            Begin();
            Play(1f);
            Assert.That(Now, Is.EqualTo("Wait"));
            Flags.Clear();
            run.Tick(Frame);
            Assert.That(Now, Is.EqualTo(breaksOff ? "Walk" : "Wait"), "in the same frame");
            if (!breaksOff) return;
            Assert.That(run.Moves.LastEnd, Is.EqualTo(MoveEnd.SituationOver));
            Flags.Add("waits");
            Play(1f);
            Assert.That(Now, Is.EqualTo("Walk"), "a situation that begins to hold cuts nothing short");
        }

        [Test] public void AnAttackDoesNotEndWithItsSituation()   // M28
        {
            Add(set, "Walk"); Add(set, "Strike", MoveKind.Attack);
            var row = When(set, "Row", Band(8f, ("Strike", 1f)));
            row.conditions.Add(new Flag { flag = "holds" });
            row.breaksOff = true;
            When(set, "Usual", Band(8f, ("Walk", 1f)));
            Flags.Add("holds");
            Begin();
            Play(0.1f);
            Flags.Clear();
            Play(0.5f);
            Assert.That(Now, Is.EqualTo("Strike"));
        }

        [Test] public void ATargetAtTheLimitDoesNotMakeItRestless()   // M7
        {
            Add(set, "Walk"); Add(set, "Far");
            When(set, "Usual", Band(4f, ("Walk", 1f)), Band(8f, ("Far", 1f)));
            Begin();
            for (int i = 0; i < 600; i++) { fighter.gap = i % 2 == 0 ? 1.45f : 1.55f; run.Tick(Frame); }
            Assert.That(run.Moves.Decisions.Count, Is.LessThanOrEqualTo(2));
            int before = Log.Count;
            for (int i = 0; i < 600; i++) { fighter.gap = i % 2 == 0 ? 3.9f : 4.4f; run.Tick(Frame); }
            Assert.That(Log.Count, Is.EqualTo(before));
            fighter.gap = 5.1f;
            run.Tick(Frame);
            Assert.That(Now, Is.EqualTo("Far"));
            Assert.That(run.Moves.LastEnd, Is.EqualTo(MoveEnd.TargetWentAway));
        }

        [Test] public void AnAttackIsNotCutShort()   // M8
        {
            Add(set, "Strike", MoveKind.Attack); Add(set, "Shout", MoveKind.Other); Add(set, "Walk");
            When(set, "Usual", Band(1f, ("Walk", 1f)), Band(9f, ("Strike", 1f)));
            Begin();
            run.Tick(Frame);
            foreach (float gap in new[] { 0.5f, 20f, 3f }) { fighter.gap = gap; Play(0.2f); Assert.That(Now, Is.EqualTo("Strike")); }
            set.situations[0].bands[1].choices[0].move = "Shout";
            set.Changed();
            Results["Strike"] = TaskResult.Succeeded;
            run.Tick(Frame);
            Assert.That(Now, Is.EqualTo("Shout"));
            Committed.Add("Shout");
            fighter.gap = 0.5f;
            Play(0.2f);
            Assert.That(Now, Is.EqualTo("Shout"), "nor is anything else that is past its point");
            Committed.Clear();
            run.Tick(Frame);
            Assert.That(Now, Is.EqualTo("Walk"));
        }

        [Test] public void AfterAnAttack()   // M9
        {
            Add(set, "Strike", MoveKind.Attack); Add(set, "Back", MoveKind.Retreat); Add(set, "Walk");
            var after = When(set, "Makes room", Band(4f, ("Back", 1f)));
            after.when = SituationTrigger.AfterMove;
            When(set, "Usual", Band(1f, ("Strike", 1f)));
            Results["Strike"] = Results["Back"] = TaskResult.Succeeded;
            Begin();
            Play(1f);
            string log = Heard;
            Assert.That(log, Does.StartWith("+Strike -Strike +Back -Back +Strike -Strike +Back"));
            after.chance = 25f;
            set.Changed();
            Play(20f);
            float share = Log.Count(l => l == "+Back") / (float)Log.Count(l => l == "+Strike");
            Assert.That(share, Is.EqualTo(0.25f).Within(0.05f));
            // One that was hit before its blade swung made no attack.
            Results.Clear();
            after.chance = 100f;
            set.Changed();
            Play(0.1f);
            while (Now != "Strike") { Results["Back"] = TaskResult.Succeeded; run.Tick(Frame); }
            fighter.IsBusy = true;
            Play(0.1f);
            fighter.IsBusy = false;
            Log.Clear();
            run.Tick(Frame);
            Assert.That(Heard, Is.EqualTo("-Strike +Strike"));
            Assert.That(run.Moves.LastEnd, Is.EqualTo(MoveEnd.Interrupted));
        }

        [Test] public void OneAfterTheOtherAfterAnAttack()   // M21
        {
            Add(set, "Strike", MoveKind.Attack); Add(set, "Hop", MoveKind.Retreat); Add(set, "Back", MoveKind.Retreat); Add(set, "Walk");
            Situation After(string name, string move) { var after = When(set, name, Band(4f, (move, 1f))); after.when = SituationTrigger.AfterMove; return after; }
            var hops = After("Hops away", "Hop");
            After("Makes room", "Back");
            When(set, "Usual", Band(1f, ("Strike", 1f)));
            Results["Strike"] = Results["Hop"] = Results["Back"] = TaskResult.Succeeded;
            Begin();
            Play(1f);
            Assert.That(Heard, Does.StartWith("+Strike -Strike +Hop -Hop +Back -Back +Strike -Strike +Hop"));
            // One that has to wait, that cannot be done or that is out of luck is left out, and the next one follows.
            hops.cooldown = 60f;
            set.Changed();
            Play(1f);
            Log.Clear();
            Play(1f);
            Assert.That(Log, Has.No.Member("+Hop"));
            Assert.That(Log, Has.Member("+Back"));
            // The target comes close: what was still to follow is off.
            hops.cooldown = 0f;
            (set.ownSpace, set.personalSpace) = (true, 1.5f);
            set.Changed();
            Results.Remove("Hop");
            while (Now != "Hop") Play(Frame);
            Log.Clear();
            fighter.gap = 1f;
            Play(Frame * 2f);
            Assert.That(Heard, Does.StartWith("-Hop +Strike"));
        }

        [Test] public void DoesSomethingAtTheSameTime()   // M22
        {
            var walk = Add(set, "Walk");
            walk.beside.Add(new Act { label = "Guard" });
            walk.beside.Add(new Act { label = "Shout" });
            Add(set, "Strike", MoveKind.Attack);
            When(set, "Usual", Band(1f, ("Strike", 1f)), Band(9f, ("Walk", 1f)));
            Begin();
            run.Tick(Frame);
            Assert.That(Heard, Is.EqualTo("+Walk +Guard +Shout"));
            Results["Shout"] = TaskResult.Succeeded;
            run.Tick(Frame);
            run.SendEvent(Drinks);
            run.Tick(Frame);
            Assert.That(Heard, Is.EqualTo("Walk hears Drinks Guard hears Drinks"), "none of them ends the move");
            Log.Clear();
            Results["Walk"] = TaskResult.Succeeded;
            fighter.gap = 0.5f;
            Play(Frame * 2f);
            Assert.That(Heard, Is.EqualTo("-Guard -Shout -Walk +Strike"));
        }

        [Test] public void AnswersAnEvent()   // M10
        {
            Add(set, "Walk"); Add(set, "Punish", MoveKind.Attack);
            var drinks = When(set, "Drinks", Band(4f, ("Punish", 1f)));
            (drinks.when, drinks.eventTag, drinks.delay, drinks.cooldown, drinks.endless) = (SituationTrigger.Event, new GameplayTag("Event"), 0.3f, 6f, false);
            When(set, "Usual", Band(4f, ("Walk", 1f)));
            Begin();
            run.Tick(Frame);
            Log.Clear();
            run.SendEvent(Drinks);
            Play(0.25f);
            Assert.That(Now, Is.EqualTo("Walk"), "it has to see it first");
            Assert.That(Heard, Is.EqualTo("Walk hears Drinks"));
            Play(0.1f);
            Assert.That(Now, Is.EqualTo("Punish"));
            Assert.That(run.Moves.Reacts);
            Assert.That(run.Moves.Decision.Situation, Is.EqualTo("Drinks"));
            Results["Punish"] = TaskResult.Succeeded;
            run.Tick(Frame);
            Assert.That(run.Moves.Reacts, Is.False);
            run.SendEvent(Drinks);
            Play(1f);
            Assert.That(Now, Is.EqualTo("Walk"), "not again so soon");
            Results.Clear();
            Play(6f);
            fighter.gap = 4.5f;
            run.SendEvent(Drinks);
            Play(1f);
            Assert.That(Now, Is.EqualTo("Walk"), "too far away");
        }

        [Test] public void AnswersSoManyTimesOfAHundred()   // M11
        {
            Add(set, "Walk"); Add(set, "Hop", MoveKind.Retreat);
            var swings = When(set, "Swings", Band(4f, ("Hop", 1f)));
            (swings.when, swings.eventTag, swings.chance) = (SituationTrigger.Event, Swings, 30f);
            var never = When(set, "Swings too", Band(4f, ("Hop", 1f)));
            (never.when, never.eventTag) = (SituationTrigger.Event, Swings);
            When(set, "Usual", Band(4f, ("Walk", 1f)));
            Results["Hop"] = TaskResult.Succeeded;
            Begin();
            run.Tick(Frame);
            for (int i = 0; i < 2000; i++) { run.SendEvent(Swings); run.Tick(Frame); run.Tick(Frame); }
            Assert.That(Log.Count(l => l == "+Hop") / 2000f, Is.EqualTo(0.3f).Within(0.04f), "one draw per event, however many wait for it");
        }

        [Test] public void AnEventWaitsUntilItCanBeAnswered()   // M12
        {
            Add(set, "Walk"); Add(set, "Counter", MoveKind.Attack); Add(set, "Strike", MoveKind.Attack);
            var held = When(set, "Held", Band(4f, ("Counter", 1f)));
            (held.when, held.eventTag, held.triesFor) = (SituationTrigger.Event, Swings, 0.5f);
            When(set, "Usual", Band(4f, ("Walk", 1f)));
            Objections["Counter"] = "the shield shakes";
            Begin();
            run.Tick(Frame);
            run.SendEvent(Swings);
            Play(0.3f);
            Assert.That(Now, Is.EqualTo("Walk"));
            Objections.Clear();
            run.Tick(Frame);
            Assert.That(Now, Is.EqualTo("Counter"));

            Committed.Add("Counter");
            run.SendEvent(Swings);
            Results["Counter"] = TaskResult.Succeeded;
            run.Tick(Frame);
            Committed.Clear();
            run.Tick(Frame);
            Assert.That(Now, Is.EqualTo("Walk"), "while it strikes it hears nothing");
            Objections["Counter"] = "the shield shakes";
            run.SendEvent(Swings);
            Play(0.6f);
            Objections.Clear();
            Play(0.2f);
            Assert.That(Now, Is.EqualTo("Walk"), "too late");
        }

        [Test] public void AChildHasOnlyWhatIsDifferent()   // M13
        {
            Add(set, "Walk", number: 1); Add(set, "Slash", MoveKind.Attack, number: 1); Add(set, "Shout", number: 1);
            When(set, "Behind", Band(1f, ("Shout", 1f)));
            When(set, "Usual", Band(1f, ("Walk", 1f)));
            set.personalSpace = 2f;
            var child = NewSet(set);
            var grandchild = NewSet(child);
            Add(child, "Walk", number: 2);
            Add(grandchild, "Leap", MoveKind.Attack);
            child.without.Add("Shout");
            child.without.Add("Behind");
            var angry = When(grandchild, "Angry", Band(1f, ("Leap", 1f)));
            var late = When(grandchild, "Late", Band(1f, ("Walk", 1f)));
            Assert.That(grandchild.AllMoves.Select(m => m.name), Is.EqualTo(new[] { "Walk", "Slash", "Leap" }));
            Assert.That(((Act)grandchild.FindMove("Walk").does).number, Is.EqualTo(2));
            Assert.That(((Act)set.FindMove("Walk").does).number, Is.EqualTo(1));
            Assert.That(grandchild.AllSituations.Select(s => s.name), Is.EqualTo(new[] { "Angry", "Late", "Usual" }), "its own ones are asked first");
            Assert.That(grandchild.Space, Is.EqualTo(2f));

            child.without.Remove("Behind");
            late.before = "Usual";
            child.Changed();
            Assert.That(grandchild.AllSituations.Select(s => s.name), Is.EqualTo(new[] { "Angry", "Behind", "Late", "Usual" }));
            (grandchild.ownSpace, grandchild.personalSpace) = (true, 0.5f);
            Assert.That(grandchild.Space, Is.EqualTo(0.5f));

            // What the parent learns, everyone knows.
            Add(set, "Kick", MoveKind.Attack);
            Assert.That(grandchild.FindMove("Kick"), Is.Not.Null);
            fighter.moveset = grandchild;
            Begin();
            run.Tick(Frame);
            Assert.That(Now, Is.EqualTo("Leap"));
            Assert.That(angry.bands[0].choices[0].move, Is.EqualTo("Leap"), "the asset itself is never touched");
        }

        [Test] public void AChangeCountsFromTheNextMoveOn()   // M14
        {
            Add(set, "Walk", number: 1); Add(set, "Slash", MoveKind.Attack, cooldown: 5f);
            When(set, "Usual", Band(1f, ("Slash", 1f), ("Walk", 0.001f)));
            Begin();
            run.Tick(Frame);
            run.Moves.Use();
            Results["Slash"] = TaskResult.Succeeded;
            run.Tick(Frame);
            Assert.That(Now, Is.EqualTo("Walk"));
            ((Act)set.moves[0].does).number = 2;
            set.Changed();
            Play(0.1f);
            Assert.That(Numbers["Walk"], Is.EqualTo(1), "the one that runs goes on as it was");
            Results["Walk"] = TaskResult.Succeeded;
            run.Tick(Frame);
            Assert.That(Numbers["Walk"], Is.EqualTo(2));
            Assert.That(run.Moves.CooldownLeft("Slash"), Is.GreaterThan(4f), "nothing is forgotten");

            var other = NewSet();
            Add(other, "Fly");
            When(other, "Usual", Band(1f, ("Fly", 1f)));
            fighter.moveset = other;
            run.Tick(Frame);
            run.Tick(Frame);
            Assert.That(Now, Is.EqualTo("Fly"), "another phase, another moveset");
        }

        [Test] public void EveryFighterHasItsOwnParts()   // M15
        {
            Add(set, "Around").does = new WalkAroundTask { seconds = new FloatRange(1f, 1f) };
            set.moves[0].cooldown = 1.5f;
            Add(set, "Wait").does = new FaceTargetTask { keepLooking = true };
            When(set, "Usual", Band(1f, ("Around", 1f)));
            When(set, "Else", Band(1f, ("Wait", 1f)));
            Begin();
            var first = run;
            var other = Make("other", Vector3.right).AddComponent<Fighter>();
            (other.target, other.moveset, other.gap) = (fighter.target, set, 3f);
            other.Prepare();
            fighter = other;
            Play(0.5f);
            Begin();
            Play(0.7f);
            for (int i = 0; i < 42; i++) first.Tick(Frame);
            Assert.That(first.Moves.Current, Is.EqualTo("Wait"));
            Assert.That(Now, Is.EqualTo("Around"));
            first.Dispose();
        }

        [Test] public void BusyAndIdle()   // M16
        {
            Add(set, "Walk");
            When(set, "Usual", Band(1f, ("Walk", 1f)));
            Objections["Walk"] = "no";
            Begin();
            Play(1f);
            Assert.That(Now, Is.Null);
            Assert.That(fighter.LookAt, Is.EqualTo(fighter.target.position), "with nothing to do it still looks at him");
            Objections.Clear();
            fighter.IsBusy = true;
            Play(1f);
            Assert.That(Now, Is.Null);
            fighter.IsBusy = false;
            run.Tick(Frame);
            Assert.That(Now, Is.EqualTo("Walk"));
            fighter.target = null;
            run.Tick(Frame);
            Assert.That(run.Moves?.Current, Is.Null);
            Assert.That(Heard, Is.EqualTo("+Walk -Walk"));
        }

        [Test] public void MovesThatEndAtOnceDoNotHangTheGame()   // M17
        {
            Add(set, "Here already"); Add(set, "Walk");
            When(set, "Usual", Band(1f, ("Here already", 1000f), ("Walk", 1f)));
            Results["Here already!"] = TaskResult.Succeeded;
            Begin();
            run.Tick(Frame);
            Assert.That(Heard, Is.EqualTo("+Here already -Here already +Walk"));
            Results["Walk!"] = Results["Walk"] = TaskResult.Failed;
            run.Tick(Frame);
            Play(1f);
            Assert.That(Log.Count, Is.LessThan(60));
        }

        [Test] public void OneAttackFromHere()   // M18
        {
            Add(set, "Slash", MoveKind.Attack); Add(set, "Leap", MoveKind.Attack); Add(set, "Walk");
            When(set, "Usual", Band(1.5f, ("Slash", 3f)), Band(4f, ("Leap", 1f), ("Walk", 5f)));
            Objections["Slash"] = "too far";
            Begin(true);
            run.Tick(Frame);
            Assert.That(Now, Is.EqualTo("Leap"));
            Assert.That(run.Current.tasks[0].Result, Is.EqualTo(TaskResult.Running));
            Results["Leap"] = TaskResult.Succeeded;
            run.Tick(Frame);
            Assert.That(Heard, Does.StartWith("+Leap -Leap"), "and the state is over");
            Assert.That((run.Moves.LastMove, run.Moves.LastEnd), Is.EqualTo(("Leap", MoveEnd.Done)));

            // It waits for one that cools down, also when the table would let it be chosen meanwhile.
            Log.Clear();
            Results.Clear();
            (set.moves[1].cooldown, set.moves[1].whileCooling) = (2f, 50f);
            set.Changed();
            while (Now != "Leap") Step();
            run.Moves.Use();
            Results["Leap"] = TaskResult.Succeeded;
            Step();
            Log.Clear();
            Play(1.9f);
            Assert.That(Log, Is.Empty);
            Assert.That(fighter.LookAt, Is.EqualTo(fighter.target.position));
            Play(0.3f);
            Assert.That(Log, Has.Member("+Leap"));
        }

        [Test] public void OneThatIsSwitchedOffIsNotAsked()   // M37
        {
            foreach (string move in new[] { "Shout", "Walk" }) Add(set, move);
            When(set, "Angry", Band(1f, ("Shout", 1f)));
            When(set, "Usual", Band(1f, ("Walk", 1f)));
            string First() { Begin(); run.Tick(Frame); return Now; }
            Assert.That(First(), Is.EqualTo("Shout"));
            set.off.Add("Angry");
            set.Changed();
            Assert.That(First(), Is.EqualTo("Walk"));
            Assert.That((set.IsOff("Angry"), set.IsOff("Usual")), Is.EqualTo((true, false)));
            Assert.That(set.AllSituations.Select(s => s.name), Is.EqualTo(new[] { "Usual" }));
            Assert.That(set.KnownSituations.Select(s => s.name), Is.EqualTo(new[] { "Angry", "Usual" }));
            Assert.That(set.FindSituation("Angry").bands[0].choices[0].move, Is.EqualTo("Shout"), "it keeps what it says");
            set.off.Clear();
            set.Changed();
            Assert.That(First(), Is.EqualTo("Shout"));
        }

        [Test] public void SwitchingOffIsAMatterOfTheChild()   // M38
        {
            Add(set, "Walk"); Add(set, "Shout");
            When(set, "Angry", Band(1f, ("Shout", 1f)));
            When(set, "Usual", Band(1f, ("Walk", 1f)));
            var child = NewSet(set);
            var grandchild = NewSet(child);
            string Asked(Moveset of) => string.Join(" ", of.AllSituations.Select(s => s.name));
            child.off.Add("Angry");
            child.Changed();
            Assert.That((Asked(set), Asked(child), Asked(grandchild)), Is.EqualTo(("Angry Usual", "Usual", "Usual")));
            Assert.That(grandchild.IsOff("Angry"), "what the parent switched off is off");

            // One of its own that takes the place of the inherited one: neither of them is asked, or its own one alone.
            var own = When(child, "Angry", Band(1f, ("Walk", 1f)));
            Assert.That(Asked(child), Is.EqualTo("Usual"));
            child.off.Clear();
            child.Changed();
            Assert.That(child.AllSituations[0], Is.SameAs(own));
            child.situations.Clear();
            set.off.Add("Angry");
            set.Changed();
            Assert.That(Asked(child), Is.EqualTo("Usual"));
            own = When(child, "Angry", Band(1f, ("Walk", 1f)));
            Assert.That(child.AllSituations[0], Is.SameAs(own), "its own one is on, although that of the parent is off");
        }

        [Test] public void SwitchingOffDoesNotChangeTheOrder()   // M39
        {
            Add(set, "Walk");
            foreach (string name in new[] { "Behind", "Hurt", "Usual" }) When(set, name, Band(1f, ("Walk", 1f)));
            var child = NewSet(set);
            When(child, "Tired", Band(1f, ("Walk", 1f))).before = "Hurt";
            child.off.Add("Hurt");
            child.Changed();
            Assert.That(child.AllSituations.Select(s => s.name), Is.EqualTo(new[] { "Behind", "Tired", "Usual" }));
            Assert.That(child.KnownSituations.Select(s => s.name), Is.EqualTo(new[] { "Behind", "Tired", "Hurt", "Usual" }));
        }

        [Test] public void FindsWhatIsMissingWhenOneIsOff()   // M40
        {
            List<string> Problems() { var list = new List<string>(); set.Validate(list); return list; }
            Add(set, "Walk");
            When(set, "Near", Band(3f, ("Walk", 1f))).endless = false;
            When(set, "Usual", Band(4f, ("Walk", 1f)));
            Assert.That(Problems(), Is.Empty);
            set.off.Add("Usual");
            set.Changed();
            Assert.That(Problems().Single(), Does.Contain("At 3 m").And.Contain("Switch 'Usual' on again"));
            set.off[0] = "Usul";
            set.Changed();
            Assert.That(Problems().Single(), Does.Contain("'Usul'"));
        }

        [Test] public void FindsMistakes()   // M19
        {
            List<string> Problems() { var list = new List<string>(); set.Validate(list); return list; }
            Add(set, "Walk"); Add(set, "Slash", MoveKind.Attack);
            var usual = When(set, "Usual", Band(4f, ("Walk", 1f), ("Slash", 1f)), Band(8f, ("Walk", 1f)));
            Assert.That(Problems(), Is.Empty);
            usual.endless = false;
            Assert.That(Problems().Single(), Does.Contain("At 8 m it may find nothing to do"));
            usual.endless = true;
            usual.bands[1].choices[0].move = "Slash";
            Assert.That(Problems().Single(), Does.Contain("At 4 m it may find nothing to do"));
            usual.bands[1].choices[0].move = "Wlak";
            Assert.That(Problems(), Has.Some.Contains("'Wlak'"));
            usual.bands[1] = Band(8f, ("Walk", 1f));
            Add(set, "Walk");
            Assert.That(Problems().Single(), Does.Contain("another one with that name"));
            set.moves.RemoveAt(2);
            set.moves[1].does = null;
            Assert.That(Problems().Single(), Does.Contain("choose what it does"));
            set.moves[1].does = new Act();
            usual.bands[0].until = 9f;
            Assert.That(Problems(), Has.None.Contains("before it begins"), "the last one has no end");
            usual.bands.Insert(1, Band(5f, ("Walk", 1f)));
            Assert.That(Problems(), Has.Some.Contains("before it begins"));
            usual.bands.RemoveAt(1);
            var parent = NewSet(set);
            set.basedOn = parent;
            Assert.That(Problems().Single(), Does.Contain("based on itself"));
            Assert.That(set.AllMoves.Count, Is.EqualTo(2), "and it does not hang");
            set.basedOn = null;
            set.without.Add("Leap");
            Assert.That(Problems().Single(), Does.Contain("inherits nothing"));
        }

        #region Footwork
        void Floor(float half)
        {
            var sources = new List<NavMeshBuildSource> { new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Box, size = new Vector3(half * 2f, 0.2f, half * 2f), transform = Matrix4x4.Translate(Origin + Vector3.down * 0.1f) } };
            navMesh = NavMesh.AddNavMeshData(NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(0), sources, new Bounds(Origin, new Vector3(half * 3f, 10f, half * 3f)), Vector3.zero, Quaternion.identity));
        }

        void Walks(StateTask how, float from)
        {
            Floor(20f);
            Add(set, "Walk").does = how;
            Add(set, "Stand", MoveKind.Other);
            When(set, "Usual", Band(1f, ("Walk", 1f)));
            When(set, "Else", Band(1f, ("Stand", 1f)));
            set.moves[0].cooldown = 100f;
            (set.personalSpace, fighter.gap) = (0f, null);
            fighter.target.position = Origin + Vector3.forward * (from + 0.8f);
            Begin();
        }

        [Test] public void GoesUpToTheTarget([Values(true, false)] bool looks)   // M20
        {
            Walks(new ApproachTargetTask { until = 1.2f, seconds = default, pace = new WalkPace(1f, 2f), looksAtTarget = looks }, 6f);
            run.Tick(Frame);
            var speeds = new HashSet<float>();
            float took = 0f;
            for (; Now == "Walk" && took < 20f; took += Frame)
            {
                speeds.Add(fighter.WalkSpeed.Value);
                Assert.That(fighter.WalkSpeed.Value, Is.InRange(1f, 2f));
                Assert.That(fighter.LookAt.HasValue, Is.EqualTo(looks));
                Step();
            }
            Assert.That(took, Is.InRange(4.8f / 2f, 4.8f + 0.2f));
            Assert.That(speeds.Count, Is.InRange(2, 5), "now and then another speed");
            Assert.That(fighter.TargetGap, Is.EqualTo(1.2f).Within(0.05f));
            Assert.That(run.Moves.LastEnd, Is.EqualTo(MoveEnd.Done));
            Assert.That(fighter.WalkSpeed, Is.Null);
        }

        static RunUp Runs(float chance) => new RunUp(chance, new FloatRange(2.5f, 6f), new FloatRange(3.5f, 3.5f));

        [Test] public void RunsUpByDistanceAndChance()   // M25
        {
            int Of1000(RunUp how, float gap, bool answers = false)
            {
                fighter.gap = gap;
                int runs = 0;
                for (int i = 0; i < 1000; i++) { how.Begin(fighter, new WalkPace(1f, 1f), answers); if (how.IsRunning) runs++; Assert.That(fighter.WalkSpeed, Is.EqualTo(how.IsRunning ? 3.5f : 1f)); how.End(fighter); }
                Assert.That(fighter.WalkSpeed, Is.Null);
                return runs;
            }
            Assert.That(Of1000(Runs(30f), 2.4f), Is.Zero, "near");
            Assert.That(Of1000(Runs(30f), 4f), Is.EqualTo(300).Within(50));
            Assert.That(Of1000(Runs(30f), 6.1f), Is.EqualTo(1000), "far away");
            Assert.That(Of1000(Runs(100f), 2.5f), Is.EqualTo(1000));
            Assert.That(Of1000(Runs(0f), 20f), Is.Zero, "never by itself");
            Assert.That(Of1000(Runs(0f), 1f, true), Is.EqualTo(1000), "but as an answer");

            var usual = new RunUp(100f, new FloatRange(0f, 0f), default);
            usual.Begin(fighter, new WalkPace(1f, 1f));
            Assert.That(usual.IsRunning && fighter.WalkSpeed == null, "at its usual speed");
        }

        [Test] public void DecidesOnceWhetherItRuns()   // M26
        {
            var how = Runs(50f);
            fighter.gap = 2f;
            how.Begin(fighter, new WalkPace(1f, 1f));
            fighter.gap = 5f;
            for (int i = 0; i < 1000; i++) how.Tick(fighter, new WalkPace(1f, 1f), Frame);
            Assert.That(how.IsRunning, Is.False, "it walks on");
            fighter.gap = 6.1f;
            how.Tick(fighter, new WalkPace(1f, 1f), Frame);
            Assert.That(how.IsRunning && fighter.WalkSpeed == 3.5f, "the target gets away");
            fighter.gap = 1f;
            how.Tick(fighter, new WalkPace(1f, 1f), Frame);
            Assert.That(how.IsRunning && fighter.WalkSpeed == 3.5f, "it runs until it is there");
        }

        [Test] public void LosesPatienceWithOneWhoKeepsAway()   // M36
        {
            var pace = new WalkPace(1f, 1f);
            float RunsAfter(RunUp how, float gapPerSecond, float most = 5f)
            {
                fighter.gap = 5f;
                how.Begin(fighter, pace);
                float took = 0f;
                for (; took < most && !how.IsRunning; took += Frame) { fighter.gap += gapPerSecond * Frame; how.Tick(fighter, pace, Frame); }
                how.End(fighter);
                return took;
            }
            var how = Runs(0f);
            Assert.That(RunsAfter(how, 0.2f), Is.GreaterThanOrEqualTo(5f), "it walks on when nothing is set");
            how.losesPatience = 1f;
            Assert.That(RunsAfter(how, 0.2f), Is.EqualTo(1f).Within(0.05f), "he backs off");
            Assert.That(RunsAfter(how, 0f), Is.EqualTo(1f).Within(0.05f), "he goes around it");
            Assert.That(RunsAfter(how, -1f, 4.5f), Is.GreaterThanOrEqualTo(4.5f), "it gets nearer");
        }

        [Test] public void GoesUpAtARun([Values(true, false)] bool answers)   // M26
        {
            Walks(new ApproachTargetTask { until = 1.2f, seconds = default, pace = new WalkPace(1f, 1f), runUp = Runs(answers ? 0f : 100f) }, 5f);
            if (answers)
            {
                When(set, "It drinks", Band(9f, ("Walk", 1f)));
                var drinks = set.situations[2];
                (drinks.when, drinks.eventTag) = (SituationTrigger.Event, Drinks);
                set.moves[0].cooldown = 0f;
                set.situations.RemoveAt(0);
                set.Changed();
            }
            run.Tick(Frame);
            if (answers) { Assert.That(Now, Is.EqualTo("Stand")); run.SendEvent(Drinks); Step(); }
            float took = 0f;
            for (; Now == "Walk" && took < 9f; took += Frame) { Assert.That(fighter.WalkSpeed, Is.EqualTo(3.5f)); Step(); }
            Assert.That(took, Is.EqualTo(3.8f / 3.5f).Within(0.1f));
            Assert.That(fighter.TargetGap, Is.EqualTo(1.2f).Within(0.1f));
            Assert.That(fighter.WalkSpeed, Is.Null);
        }

        [Test] public void BacksOffAndLooks()   // M20
        {
            Walks(new BackOffTask { until = 3f, seconds = new FloatRange(9f, 9f), pace = new WalkPace(1.5f, 1.5f) }, 0.5f);
            Vector3 before = fighter.Feet;
            Play(0.5f);
            Assert.That(fighter.LookAt, Is.EqualTo(fighter.target.position));
            Assert.That(Vector3.Angle(fighter.Feet - before, Vector3.back), Is.LessThan(15f), "straight back");
            Play(3f);
            Assert.That(Now, Is.EqualTo("Stand"));
            Assert.That(fighter.TargetGap, Is.EqualTo(3f).Within(0.1f));
        }

        [Test] public void ACooldownCountsOnWhenTheTreeStartsAgain()   // M24
        {
            Add(set, "Walk"); Add(set, "Slash", MoveKind.Attack, cooldown: 4f);
            When(set, "Usual", Band(1f, ("Slash", 1f), ("Walk", 0.001f)));
            Begin();
            Play(50f);
            run.Moves.Use();
            run.Stop();
            run.Start();
            run.Tick(Frame);
            Assert.That(run.Moves.CooldownLeft("Slash"), Is.EqualTo(4f).Within(0.1f), "it is neither forgotten nor longer");
        }

        [Test] public void AMoveMayLeadOutOfItsStretch()   // M23
        {
            Walks(new BackOffTask { until = 3f, seconds = new FloatRange(9f, 9f), pace = new WalkPace(1.5f, 1.5f) }, 0.5f);
            set.situations[0].endless = false;   // chosen up to 1 m, and it leads to 3 m
            Play(3f);
            Assert.That(Now, Is.EqualTo("Stand"));
            Assert.That(run.Moves.LastEnd, Is.EqualTo(MoveEnd.Done));
            Assert.That(fighter.TargetGap, Is.EqualTo(3f).Within(0.1f));

            run.Dispose();
            set.moves[0].does = new WalkAroundTask { distance = new FloatRange(2f, 3f), seconds = default };
            fighter.target.position = fighter.Feet + Vector3.forward * 1.3f;
            Begin();
            Play(3f);
            Assert.That(Now, Is.EqualTo("Walk"), "it is where it wants to be");
            fighter.target.position += Vector3.forward * 4f;
            Step();
            Assert.That(run.Moves.LastEnd, Is.EqualTo(MoveEnd.TargetWentAway));
        }

        [Test] public void BacksOffOnlyAsFarAsThereIsGround()   // M20
        {
            Walks(new BackOffTask { until = 30f, seconds = new FloatRange(60f, 60f), pace = new WalkPace(4f, 4f) }, 0.5f);
            Play(20f);
            Assert.That(Now, Is.EqualTo("Stand").Or.EqualTo("Walk"));
            Assert.That(Mathf.Abs(fighter.Feet.z - Origin.z), Is.LessThan(20f));
        }

        [Test] public void GoesAroundTheTarget()   // M20
        {
            Walks(new WalkAroundTask { distance = new FloatRange(2f, 3f), seconds = new FloatRange(5f, 5f) }, 2.5f);
            for (int i = 0; i < 290; i++)
            {
                run.Tick(Frame);
                Assert.That(fighter.TargetGap, Is.InRange(1.9f, 3.1f));
            }
            Assert.That(Now, Is.EqualTo("Walk"));
            Assert.That(Vector3.Distance(fighter.Feet, Origin), Is.GreaterThan(1.5f));
            Play(0.3f);
            Assert.That(Now, Is.EqualTo("Stand"));
        }

        // Which way around the target it went: 1 to its own right, which is against the clock seen from above.
        int WentAround(Action walk)
        {
            Vector3 before = fighter.Feet - fighter.target.position;
            walk();
            return -(int)Mathf.Sign(Vector3.SignedAngle(before, fighter.Feet - fighter.target.position, Vector3.up));
        }

        [Test] public void GoesToTheSideThatItIsTold([Values(SideChoice.Left, SideChoice.Right)] SideChoice side, [NUnit.Framework.Range(1, 6)] int seed)   // M58
        {
            UnityEngine.Random.InitState(seed);
            Walks(new WalkAroundTask { distance = new FloatRange(2f, 3f), side = side, seconds = new FloatRange(5f, 5f) }, 2.5f);
            int told = side == SideChoice.Right ? 1 : -1;
            Assert.That(WentAround(() => Play(1f)), Is.EqualTo(told));
            Assert.That(run.Moves.LastSide, Is.EqualTo(told));
        }

        [Test] public void GoesOnToTheSideOfBefore([Values(SideChoice.SameAsBefore, SideChoice.OtherThanBefore)] SideChoice side, [Values(1, -1)] int before, [NUnit.Framework.Range(1, 6)] int seed)   // M59
        {
            UnityEngine.Random.InitState(seed);
            Walks(new WalkAroundTask { distance = new FloatRange(2f, 3f), side = side, seconds = new FloatRange(5f, 5f) }, 2.5f);
            set.situations[0].conditions.Add(new Flag { flag = "may walk" });
            set.Changed();
            run.Dispose();
            Begin();
            Step();
            Assert.That(Now, Is.EqualTo("Stand"));
            Assert.That(run.Moves.LastSide, Is.Zero, "a new fight");
            run.Moves.WentTo(before);   // a hop, for example
            Flags.Add("may walk");
            Results["Stand"] = TaskResult.Succeeded;
            Assert.That(WentAround(() => Play(1f)), Is.EqualTo(side == SideChoice.SameAsBefore ? before : -before));
            Assert.That(Now, Is.EqualTo("Walk"));
        }

        [Test] public void AWalkBackIsNoSide()   // M60
        {
            Walks(new BackOffTask { until = 3f, seconds = new FloatRange(9f, 9f), pace = new WalkPace(1.5f, 1.5f) }, 0.5f);
            Play(1f);
            Assert.That(run.Moves.LastSide, Is.Zero);
            run.Moves.WentTo(-1);
            Play(1f);
            Assert.That(run.Moves.LastSide, Is.EqualTo(-1), "it stays as it was");
        }

        [Test] public void ASideComesToThis()   // M61
        {
            foreach (int before in new[] { -1, 0, 1 })
            {
                Assert.That(SideChoice.Either.After(before), Is.Zero);
                Assert.That(SideChoice.Left.After(before), Is.EqualTo(-1));
                Assert.That(SideChoice.Right.After(before), Is.EqualTo(1));
                Assert.That(SideChoice.SameAsBefore.After(before), Is.EqualTo(before));
                Assert.That(SideChoice.OtherThanBefore.After(before), Is.EqualTo(-before));
            }
        }
        #endregion

        [Test] public void AfterSomeAttacksOnly()   // M32
        {
            foreach (string attack in new[] { "Quick", "Heavy" }) Add(set, attack, MoveKind.Attack);
            Add(set, "Back", MoveKind.Retreat); Add(set, "Walk");
            var after = When(set, "Makes room", Band(4f, ("Back", 1f)));
            (after.when, after.afterMoves) = (SituationTrigger.AfterMove, new List<string> { "Heavy" });
            When(set, "Usual", Band(1f, ("Quick", 1f), ("Heavy", 1f)));
            Results["Quick"] = Results["Heavy"] = Results["Back"] = TaskResult.Succeeded;
            Begin();
            Play(10f);
            var begun = Log.Where(l => l[0] == '+').ToList();
            Assert.That(begun.Count(l => l == "+Quick"), Is.GreaterThan(20));
            for (int i = 1; i < begun.Count; i++) Assert.That(begun[i] == "+Back", Is.EqualTo(begun[i - 1] == "+Heavy"), $"{begun[i - 1]} {begun[i]}");

            var problems = new List<string>();
            set.Validate(problems);
            Assert.That(problems, Has.None.Contains("it comes after"));
            after.afterMoves.Add("Lost");
            set.Validate(problems);
            Assert.That(problems, Has.Some.Contains("it comes after 'Lost'"));
        }

        static Situation After(Situation situation, float chance, params string[] moves)
        {
            (situation.when, situation.chance, situation.afterMoves) = (SituationTrigger.AfterMove, chance, moves.ToList());
            return situation;
        }

        [Test] public void AfterAMoveThatIsNoAttack([Values(1f, 5f)] float gap)   // M41
        {
            Add(set, "Hop", MoveKind.Retreat); Add(set, "Strike", MoveKind.Attack); Add(set, "Circle");
            After(When(set, "Comes back", Band(2.5f, ("Strike", 1f)), Band(8f, ("Strike", 60f), ("Circle", 40f))), 70f, "Hop");
            When(set, "Usual", Band(1f, ("Hop", 1f)));
            Results["Hop"] = Results["Strike"] = Results["Circle"] = TaskResult.Succeeded;
            fighter.gap = gap;
            Begin();
            Play(60f);
            var begun = Log.Where(l => l[0] == '+').ToList();
            float hops = begun.Count(l => l == "+Hop");
            Assert.That(hops, Is.GreaterThan(1500f));
            Assert.That(begun.Count(l => l == "+Strike") / hops, Is.EqualTo(gap < 2.5f ? 0.7f : 0.42f).Within(0.04f));
            Assert.That(begun.Count(l => l == "+Circle") / hops, Is.EqualTo(gap < 2.5f ? 0f : 0.28f).Within(0.04f));
            for (int i = 1; i < begun.Count; i++) Assert.That(begun[i] == "+Hop" || begun[i - 1] == "+Hop", $"{begun[i - 1]} {begun[i]}: only after that one");
        }

        [Test] public void NothingFollowsAMoveThatWasCutShort([Values("struck", "close", "event", "failed")] string by)   // M42
        {
            Add(set, "Hop", MoveKind.Retreat); Add(set, "Strike", MoveKind.Attack); Add(set, "Shout", MoveKind.Other);
            After(When(set, "Comes back", Band(4f, ("Strike", 1f))), 100f, "Hop");
            var drinks = When(set, "Drinks", Band(4f, ("Shout", 1f)));
            (drinks.when, drinks.eventTag) = (SituationTrigger.Event, Drinks);
            When(set, "Usual", Band(4f, ("Hop", 1f)));
            (set.ownSpace, set.personalSpace) = (true, 1.5f);
            set.Changed();
            Results["Shout"] = TaskResult.Succeeded;
            Begin();
            Play(0.1f);
            if (by == "struck") { fighter.IsBusy = true; Play(0.1f); fighter.IsBusy = false; }
            else if (by == "close") fighter.gap = 1f;
            else if (by == "event") run.SendEvent(Drinks);
            else Results["Hop"] = TaskResult.Failed;
            Play(0.1f);
            Assert.That(Log.Count(l => l == "+Hop"), Is.GreaterThan(1), "it was cut short and began anew");
            Assert.That(Log, Has.No.Member("+Strike"));
            Results["Hop"] = TaskResult.Succeeded;
            Play(0.1f);
            Assert.That(Log, Has.Member("+Strike"), "but it does follow when the hop is done");
        }

        // What happens while nothing can cut it short takes nothing away from it.
        [Test] public void AMoveThatIsDoneIsFollowedWhereverTheTargetIs([Values(1f, 3f, 20f)] float gap, [Values(true, false)] bool holds)   // M47
        {
            Add(set, "Hop", MoveKind.Retreat); Add(set, "Strike", MoveKind.Attack); Add(set, "Walk");
            After(When(set, "Comes back", Band(4f, ("Strike", 1f))), 100f, "Hop");
            var hops = When(set, "Hops", Band(4f, ("Hop", 1f)));
            hops.conditions.Add(new Flag { flag = "holds" });
            hops.breaksOff = true;
            When(set, "Usual", Band(4f, ("Walk", 1f)));
            (set.ownSpace, set.personalSpace) = (true, 1.5f);
            set.Changed();
            Flags.Add("holds");
            Committed.Add("Hop");
            Begin();
            Play(0.1f);
            fighter.gap = gap;
            if (!holds) Flags.Clear();
            Play(0.1f);
            Assert.That(Now, Is.EqualTo("Hop"), "nothing cuts it short");
            Committed.Clear();
            Results["Hop"] = TaskResult.Succeeded;
            run.Tick(Frame);
            Assert.That(run.Moves.LastEnd, Is.EqualTo(MoveEnd.Done));
            Assert.That(Now, Is.EqualTo("Strike"));
            Assert.That(run.Moves.Reacts, Is.EqualTo(gap < 1.5f && holds), "a target that came close is still answered to");
        }

        [Test] public void AlsoAfterAMoveThatAnswered()   // M43
        {
            Add(set, "Hop", MoveKind.Retreat); Add(set, "Strike", MoveKind.Attack); Add(set, "Walk");
            After(When(set, "Comes back", Band(4f, ("Strike", 1f))), 100f, "Hop");
            var swings = When(set, "It strikes", Band(4f, ("Hop", 1f)));
            (swings.when, swings.eventTag) = (SituationTrigger.Event, Swings);
            When(set, "Usual", Band(4f, ("Walk", 1f)));
            Results["Hop"] = Results["Strike"] = TaskResult.Succeeded;
            Begin();
            Play(0.1f);
            run.SendEvent(Swings);
            Play(0.1f);
            Assert.That(string.Join(" ", Log.Where(l => l[0] == '+')), Is.EqualTo("+Walk +Hop +Strike +Walk"));
        }

        [Test] public void WhatFollowsTheLastMoveComesFirst()   // M44
        {
            Add(set, "Strike", MoveKind.Attack); Add(set, "Hop", MoveKind.Retreat); Add(set, "Back", MoveKind.Retreat); Add(set, "Dash", MoveKind.Approach);
            After(When(set, "Hops away", Band(4f, ("Hop", 1f))), 100f);
            After(When(set, "Comes back", Band(4f, ("Dash", 1f))), 100f, "Hop");
            After(When(set, "Makes room", Band(4f, ("Back", 1f))), 100f);
            When(set, "Usual", Band(4f, ("Strike", 1f)));
            foreach (var move in set.moves) Results[move.name] = TaskResult.Succeeded;
            Begin();
            Play(1f);
            Assert.That(string.Join(" ", Log.Where(l => l[0] == '+')), Does.StartWith("+Strike +Hop +Dash +Back +Strike +Hop +Dash"), "then the rest of what follows the attack");
            Objections["Dash"] = "no room";
            Play(Frame * 8f);
            Log.Clear();
            Play(1f);
            Assert.That(string.Join(" ", Log.Where(l => l[0] == '+')), Does.Contain("+Strike +Hop +Back +Strike +Hop +Back"));
        }

        [Test] public void AnAttackThatFollowsCanBeImpossible()   // M45
        {
            Add(set, "Hop", MoveKind.Retreat); Add(set, "Strike", MoveKind.Attack); Add(set, "Circle"); Add(set, "Walk");
            After(When(set, "Comes back", Band(2.5f, ("Strike", 1f)), Band(8f, ("Strike", 60f), ("Circle", 40f))), 100f, "Hop");
            When(set, "Usual", Band(4f, ("Hop", 1f), ("Walk", 0.0001f)));
            Results["Hop"] = Results["Circle"] = TaskResult.Succeeded;
            Objections["Strike"] = "not its turn";
            Begin();
            Play(1f);
            Assert.That(string.Join(" ", Log.Where(l => l[0] == '+')), Does.StartWith("+Hop +Circle +Hop +Circle"));
            fighter.gap = 1f;
            Play(Frame * 2f);
            Log.Clear();
            Play(1f);
            Assert.That(Log.Where(l => l[0] == '+').Distinct(), Is.EqualTo(new[] { "+Hop" }), "the usual situations decide");
        }

        [Test] public void MovesThatOnlyFollowEachOther()   // M46
        {
            Add(set, "Walk"); Add(set, "Hop", MoveKind.Retreat); var circle = Add(set, "Circle"); Add(set, "Strike", MoveKind.Attack);
            var one = After(When(set, "One", Band(4f, ("Circle", 1f))), 100f, "Hop");
            var two = After(When(set, "Two", Band(4f, ("Hop", 1f), ("Strike", 0f))), 100f, "Circle");
            When(set, "Usual", Band(4f, ("Walk", 1f)));
            string Rings()
            {
                var problems = new List<string>();
                set.Changed();
                set.Validate(problems);
                return problems.SingleOrDefault(p => p.Contains("never do anything else")) ?? "";
            }
            Assert.That(Rings(), Does.Contain("always 'Hop', then 'Circle', then 'Hop'"));
            two.chance = 90f;
            Assert.That(Rings(), Is.Empty);
            (two.chance, two.bands[0].choices[1].weight) = (100f, 1f);
            Assert.That(Rings(), Is.Empty, "it attacks some time");
            (two.bands[0].choices[1].weight, circle.cooldown) = (0f, 5f);
            Assert.That(Rings(), Is.Empty, "one that cools down is not there every time");
            circle.cooldown = 0f;
            two.conditions.Add(new Flag { flag = "angry" });
            Assert.That(Rings(), Is.Empty);
            two.conditions.Clear();
            one.bands[0].choices[0].move = "Hop";
            Assert.That(Rings(), Does.Contain("always 'Hop', then 'Hop'"));
            set.off.Add("One");
            Assert.That(Rings(), Is.Empty);
        }

        [Test] public void AnswersSoonerEachTime()   // M33
        {
            Add(set, "Walk"); Add(set, "Counter", MoveKind.Attack);
            var held = When(set, "Held", Band(4f, ("Counter", 1f)));
            (held.when, held.eventTag, held.chance, held.moreEachTime) = (SituationTrigger.Event, Swings, 50f, 25f);
            When(set, "Usual", Band(4f, ("Walk", 1f)));
            Results["Counter"] = TaskResult.Succeeded;
            Begin();
            Step();
            var asked = new int[4];
            var answered = new int[4];
            for (int i = 0, inARow = 0; i < 3000; i++)
            {
                Log.Clear();
                run.SendEvent(Swings);
                Step(); Step();
                bool answers = Log.Contains("+Counter");
                asked[inARow]++;
                if (answers) answered[inARow]++;
                inARow = answers ? 0 : inARow + 1;
            }
            Assert.That(answered[0] / (float)asked[0], Is.EqualTo(0.5f).Within(0.04f));
            Assert.That(answered[1] / (float)asked[1], Is.EqualTo(0.75f).Within(0.04f));
            Assert.That(answered[2], Is.EqualTo(asked[2]), "the third time for certain");
            Assert.That(asked[3], Is.EqualTo(0));
        }

        [Test] public void HearsAnEventEvenWhileBusy()   // M35
        {
            Add(set, "Walk"); Add(set, "Hop");
            var hit = When(set, "It was hit", Band(4f, ("Hop", 1f)));
            (hit.when, hit.eventTag, hit.triesFor) = (SituationTrigger.Event, Swings, 1f);
            When(set, "Usual", Band(4f, ("Walk", 1f)));
            Begin();
            Step();
            void Hit(float busyFor)
            {
                Log.Clear();
                fighter.IsBusy = true;
                run.SendEvent(Swings);
                Play(busyFor);
                Assert.That(Log, Has.None.EqualTo("+Hop"), "not while it is busy");
                fighter.IsBusy = false;
                Step(); Step();
            }
            Hit(0.5f);
            Assert.That(Log, Has.None.EqualTo("+Hop"), "an event that finds it busy passes");
            hit.evenWhileBusy = true;
            set.Changed();
            Hit(0.5f);
            Assert.That(Log, Has.Some.EqualTo("+Hop"), "as soon as it is free");
            Hit(1.5f);
            Assert.That(Log, Has.None.EqualTo("+Hop"), "that was too long ago");

            var problems = new List<string>();
            set.Validate(problems);
            Assert.That(problems, Has.None.Contains("Tries For"));
            hit.triesFor = 0f;
            set.Validate(problems);
            Assert.That(problems, Has.Some.Contains("Tries For is 0"));
        }

        [Test] public void ForgetsWhatItLetPass()   // M51
        {
            Add(set, "Walk"); Add(set, "Counter", MoveKind.Attack);
            var held = When(set, "Held", Band(4f, ("Counter", 1f)));
            (held.when, held.eventTag, held.chance, held.moreEachTime, held.forgetsAfter) = (SituationTrigger.Event, Swings, 0f, 100f, 1.5f);
            When(set, "Usual", Band(4f, ("Walk", 1f)));
            Results["Counter"] = TaskResult.Succeeded;
            Begin();
            Step();
            bool Answers(float before)
            {
                Play(before);
                Log.Clear();
                run.SendEvent(Swings);
                Step(); Step();
                return Log.Contains("+Counter");
            }
            Assert.That(Answers(0f), Is.False, "never to the first one");
            Assert.That(Answers(1.3f), Is.True, "to the second one in a row");
            Assert.That(Answers(0.5f), Is.False, "it has answered, so it begins anew");
            Assert.That(Answers(1.6f), Is.False, "the one before is forgotten");
            Assert.That(Answers(0.5f), Is.True);
            var problems = new List<string>();
            set.Validate(problems);
            Assert.That(problems, Has.None.Contains("never does anything"));
            held.moreEachTime = 0f;
            set.Validate(problems);
            Assert.That(problems, Has.Some.Contains("never does anything"));
        }

        [Test] public void BreaksFree()   // M52
        {
            Add(set, "Walk"); Add(set, "Hop"); Add(set, "Strike", MoveKind.Attack);
            var hit = When(set, "It was hit", Band(4f, ("Hop", 1f)));
            (hit.when, hit.eventTag, hit.delay, hit.breaksFree) = (SituationTrigger.Event, Swings, 0.2f, true);
            var usual = When(set, "Usual", Band(4f, ("Walk", 1f)));
            Begin();
            Step();
            fighter.IsBusy = true;
            run.SendEvent(Swings);
            Play(0.15f);
            Assert.That(Log, Has.None.EqualTo("+Hop"), "not before its time");
            Play(0.1f);
            Assert.That(Log, Has.Some.EqualTo("+Hop"), "while it is busy");

            // The move itself has something against it: for an ability its tags.
            Log.Clear();
            Objections["Hop"] = "not from here";
            run.SendEvent(Swings);
            Play(0.5f);
            Assert.That(Log, Has.None.EqualTo("+Hop"));
            Objections.Clear();

            // Its own blow goes on.
            fighter.IsBusy = false;
            usual.bands[0].choices[0].move = "Strike";
            Committed.Add("Strike");
            Results["Hop"] = Results["Walk"] = TaskResult.Succeeded;
            set.Changed();
            Step(); Step();
            Log.Clear();
            fighter.IsBusy = true;
            run.SendEvent(Swings);
            Play(0.5f);
            Assert.That(Log, Has.None.EqualTo("+Hop"));
        }

        [Test] public void FollowsSoonerEachTime()   // M53
        {
            Add(set, "Hop", MoveKind.Retreat); Add(set, "Strike", MoveKind.Attack);
            var back = After(When(set, "Comes back", Band(4f, ("Strike", 1f))), 30f, "Hop");
            back.moreEachTime = 35f;
            When(set, "Usual", Band(4f, ("Hop", 1f)));
            Results["Hop"] = Results["Strike"] = TaskResult.Succeeded;
            Begin();
            var hops = new int[4];
            var strikes = new int[4];
            int inARow = 0, seen = 0;
            for (int i = 0; i < 6000; i++)
            {
                Step();
                for (; seen < Log.Count; seen++)
                {
                    if (Log[seen] == "+Hop") hops[inARow++]++;
                    else if (Log[seen] == "+Strike") (strikes[inARow - 1], inARow) = (strikes[inARow - 1] + 1, 0);
                }
            }
            Assert.That(strikes[0] / (float)hops[0], Is.EqualTo(0.3f).Within(0.04f));
            Assert.That(strikes[1] / (float)hops[1], Is.EqualTo(0.65f).Within(0.05f));
            Assert.That(hops[2] - strikes[2], Is.InRange(0, 1), "after the third one for certain");
            Assert.That(hops[3], Is.Zero);
        }

        [Test] public void TheHigherAnswerIsKept()   // M54
        {
            Add(set, "Walk"); Add(set, "Parry"); Add(set, "Drink");
            var parries = When(set, "Parries", Band(4f, ("Parry", 1f)));
            (parries.when, parries.eventTag, parries.delay) = (SituationTrigger.Event, Swings, 0.2f);
            var drinks = When(set, "Drinks too", Band(4f, ("Drink", 1f)));
            (drinks.when, drinks.eventTag) = (SituationTrigger.Event, Drinks);
            When(set, "Usual", Band(4f, ("Walk", 1f)));
            Begin();
            Step();
            run.SendEvent(Swings);
            Play(0.1f);
            run.SendEvent(Drinks);
            Play(0.2f);
            Assert.That(Log.FindAll(l => l is "+Parry" or "+Drink"), Is.EqualTo(new[] { "+Parry" }), "what stands below does not take its place");

            Results["Parry"] = TaskResult.Succeeded;
            Step(); Step();
            Log.Clear();
            Results.Clear();
            drinks.delay = 0.2f;
            set.Changed();
            run.SendEvent(Drinks);
            Play(0.1f);
            run.SendEvent(Swings);
            Play(0.4f);
            Assert.That(Log.FindAll(l => l is "+Parry" or "+Drink"), Is.EqualTo(new[] { "+Parry" }), "what stands above does");
        }

        [Test] public void ADefenceIsNotCutShort()   // M55
        {
            foreach (var kind in new[] { MoveKind.Other, MoveKind.Defend })
            {
                set = NewSet();
                fighter.moveset = set;
                fighter.gap = 3f;
                (set.personalSpace, set.longestRest, set.restWithin) = (1.5f, 1f, 4f);
                Add(set, "Guard", kind); Add(set, "Strike", MoveKind.Attack); Add(set, "Parry");
                When(set, "Usual", Band(4f, ("Guard", 1f), ("Strike", 0.0001f)));
                var parries = When(set, "Parries", Band(4f, ("Parry", 1f)));
                (parries.when, parries.eventTag) = (SituationTrigger.Event, Swings);
                Log.Clear();
                Begin();
                Step();
                Assume.That(Log, Is.EqualTo(new[] { "+Guard" }));
                fighter.gap = 1f;
                Step(); Step();
                Assert.That(Log.Contains("-Guard"), Is.EqualTo(kind == MoveKind.Other), $"{kind}: somebody comes close");
                Log.Clear();
                Play(1.5f);
                Assert.That(Log.Contains("+Strike"), Is.EqualTo(kind == MoveKind.Other), $"{kind}: a long rest");
                Log.Clear();
                run.SendEvent(Swings);
                Step();
                if (kind == MoveKind.Defend) Assert.That(Log, Has.Some.EqualTo("+Parry"), "an event takes its place");
                run.Dispose();
            }
            run = null;
        }

        [Test] public void NothingFollowsWhatAnEventCameAfter()   // M56
        {
            Add(set, "Strike", MoveKind.Attack); Add(set, "Hop"); Add(set, "Back");
            var hit = When(set, "It was hit", Band(4f, ("Hop", 1f)));
            (hit.when, hit.eventTag, hit.breaksFree) = (SituationTrigger.Event, Swings, true);
            After(When(set, "Takes its distance", Band(4f, ("Back", 1f))), 100f);
            When(set, "Usual", Band(4f, ("Strike", 1f)));
            Begin();
            Step();
            Assume.That(Log, Is.EqualTo(new[] { "+Strike" }));
            // A blow cuts its attack short: that is over, but it reels.
            Committed.Add("Strike");
            fighter.IsBusy = true;
            Results["Strike"] = TaskResult.Succeeded;
            Step();
            Assume.That(Log, Has.Some.EqualTo("-Strike"));
            run.SendEvent(Swings);
            Step();
            Assert.That(Log, Has.Some.EqualTo("+Hop"));
            fighter.IsBusy = false;
            Results["Hop"] = TaskResult.Succeeded;
            Results.Remove("Strike");
            Step(); Step();
            Assert.That(Log, Is.EqualTo(new[] { "+Strike", "-Strike", "+Hop", "-Hop", "+Strike" }), "it does not take its distance as well");
        }

        [Test] public void ThePersonalSpaceChanges()   // M34
        {
            Add(set, "Walk");
            When(set, "Usual", Band(4f, ("Walk", 1f)));
            (set.ownSpace, set.personalSpace, set.widerSpace, set.spaceKeeps) = (true, 1.5f, 3f, new FloatRange(4f, 7f));
            Begin();
            Step(); Step();
            var spaces = new List<float>();
            float since = 0f, last = run.Moves.Space;
            for (float t = 0f; t < 120f; t += Frame, since += Frame)
            {
                Step();
                if (run.Moves.Space == last) continue;
                if (spaces.Count > 0) Assert.That(since, Is.InRange(3.9f, 7.1f), "keeps each for a while");
                spaces.Add(last = run.Moves.Space);
                since = 0f;
            }
            Assert.That(spaces.Count, Is.InRange(16, 30));
            Assert.That(spaces, Is.All.InRange(1.5f, 3f));
            Assert.That(spaces.Max() - spaces.Min(), Is.GreaterThan(1f));

            // The target stands still in between: that the space grows over it is not that it came close.
            fighter.gap = 2f;
            Play(60f);
            Assert.That(run.Moves.Decisions.Count(d => d.End == MoveEnd.TargetCameClose), Is.Zero);
            set.widerSpace = 0f;
            set.Changed();
            Results["Walk"] = TaskResult.Succeeded;
            Play(1f);
            Assert.That(run.Moves.Space, Is.EqualTo(1.5f));
        }

        // Walks nine times of ten, and strikes for half a second.
        void RestsAndStrikes(float longest)
        {
            Add(set, "Walk");
            Add(set, "Strike", MoveKind.Attack);
            When(set, "Usual", Band(4f, ("Walk", 1f), ("Strike", 0.0001f)), Band(9f, ("Walk", 1f)));
            (set.longestRest, set.restWithin) = (longest, 3f);
            fighter.gap = 2f;
            Begin();
        }

        // Seconds until it strikes, 20 at most.
        float UntilItStrikes()
        {
            for (float t = 0f; t < 20f; t += Frame) { Step(); if (Now == "Strike") return t; }
            return 20f;
        }

        [Test] public void WhatAnnouncesAnAttackIsNoRest()   // M57
        {
            RestsAndStrikes(1.5f);
            var sign = Add(set, "Sign");
            sign.announces = true;
            Add(set, "Rush", MoveKind.Attack);
            set.situations[0].bands[0].choices = new List<MoveChoice> { new MoveChoice { move = "Walk", weight = 1f }, new MoveChoice { move = "Sign", weight = 0.0001f } };
            var after = When(set, "Rushes in", Band(9f, ("Rush", 1f)));
            (after.when, after.afterMoves) = (SituationTrigger.AfterMove, new List<string> { "Sign" });
            set.Changed();
            float t = 0f;
            for (; t < 20f && Now != "Sign"; t += Frame) Step();
            Assert.That(t, Is.EqualTo(1.5f).Within(0.2f), "it is chosen when only attacks can be");
            Play(3f);
            Assert.That(Now, Is.EqualTo("Sign"), "and nobody cuts it short");
            Results["Sign"] = TaskResult.Succeeded;
            Step();
            Results.Remove("Sign");
            Step();
            Assert.That(Now, Is.EqualTo("Rush"), "the attack that it announced comes before all others");
        }

        [Test] public void DoesNotRestForever()   // M48
        {
            RestsAndStrikes(1.5f);
            Assert.That(UntilItStrikes(), Is.EqualTo(1.5f).Within(0.2f), "the walk is cut short");
            Assert.That(run.Moves.Decisions[run.Moves.Decisions.Count - 2].End, Is.EqualTo(MoveEnd.RestIsOver));
            Assert.That(run.Moves.Decision.Options.First(o => o.move == "Walk").whyNot, Is.EqualTo("it has rested enough"));
            // An attack that does not come to its blow is no attack: the next one follows at once.
            Results["Strike"] = TaskResult.Failed;
            Step();
            Results.Remove("Strike");
            Step();
            Assert.That(Now, Is.EqualTo("Strike"));
            // One that does is what counts, and the time begins anew when it is over.
            Committed.Add("Strike");
            Play(1f);
            Assert.That(run.Moves.Rested, Is.Zero);
            Committed.Clear();
            Results["Strike"] = TaskResult.Succeeded;
            Step();
            Results.Remove("Strike");
            Assert.That(Now, Is.EqualTo("Walk"));
            Assert.That(UntilItStrikes(), Is.EqualTo(1.5f).Within(0.2f));

            // Several short walks count together, and what would follow a move does not come first.
            Committed.Add("Strike"); Step(); Committed.Clear();
            Results["Strike"] = Results["Walk"] = TaskResult.Succeeded;
            var after = When(set, "Goes on", Band(9f, ("Walk", 1f)));
            (after.when, after.afterMoves) = (SituationTrigger.AfterMove, new List<string> { "Walk" });
            set.Changed();
            Step();
            Assert.That(UntilItStrikes(), Is.EqualTo(1.5f).Within(0.2f));
        }

        [Test] public void RestsWhereItIsNotTheTimeToStrike()   // M49
        {
            RestsAndStrikes(1.5f);
            // Too far away: the time stands still.
            fighter.gap = 3.5f;
            Assert.That(UntilItStrikes(), Is.EqualTo(20f));
            Assert.That(run.Moves.Rested, Is.Zero);
            // The attack cannot be done yet: the same walk goes on until it can.
            fighter.gap = 2f;
            Objections["Strike"] = "not its turn";
            Log.Clear();
            Play(5f);
            Assert.That(Log, Is.Empty);
            Objections.Clear();
            Assert.That(UntilItStrikes(), Is.LessThan(0.2f));

            // Another situation decides, and that one has no attack: the ones after it are not asked.
            Results["Strike"] = TaskResult.Failed;
            var waits = When(set, "Waits", Band(9f, ("Walk", 1f)));
            set.situations.Remove(waits);
            set.situations.Insert(0, waits);
            waits.conditions.Add(new Flag { flag = "waits" });
            Flags.Add("waits");
            set.Changed();
            Play(0.5f);
            Results.Clear();
            Assert.That(UntilItStrikes(), Is.EqualTo(20f));
            Flags.Clear();
            Assert.That(UntilItStrikes(), Is.LessThan(0.2f));
        }

        [Test] public void TheLimitForRestingIsInherited()   // M50
        {
            RestsAndStrikes(0f);
            Assert.That(UntilItStrikes(), Is.EqualTo(20f), "0: no limit");
            var child = NewSet(set);
            (set.longestRest, child.longestRest) = (2f, 5f);
            Assert.That(child.WithRest, Is.EqualTo(set));
            child.ownRest = true;
            Assert.That(child.WithRest, Is.EqualTo(child));
            Assert.That(NewSet(child).WithRest, Is.EqualTo(child));
            var problems = new List<string>();
            child.restWithin = 0f;
            child.Validate(problems);
            Assert.That(problems, Has.Some.Contains("within 0 m"));
        }

        #region Combos
        class Branch : ComboBranch { public string to; }

        [Test] public void ABranchIsOpenWhereItHolds()   // M29
        {
            Flags.Clear();
            var branch = new Branch { chance = 50f, from = 1f, range = 3f, sides = TargetSides.Front | TargetSides.Left, conditions = { new Flag { flag = "reels" }, null } };
            Assert.IsFalse(branch.IsOpen(2f, TargetSides.Front), "its condition does not hold");
            Flags.Add("reels");
            foreach (var (gap, side, open) in new[] { (2f, TargetSides.Front, true), (1f, TargetSides.Left, true), (3f, TargetSides.Front, true), (0.9f, TargetSides.Front, false), (3.1f, TargetSides.Front, false), (2f, TargetSides.Right, false), (2f, TargetSides.Behind, false) })
                Assert.AreEqual(open, branch.IsOpen(gap, side), $"{gap} m, {side}");
            branch.chance = 0f;
            Assert.IsFalse(branch.IsOpen(2f, TargetSides.Front), "never taken");
            Flags.Clear();
        }

        [TestCase(50f, 50f, 0f, TestName = "Two ways that always go on")]
        [TestCase(50f, 20f, 0.3f, TestName = "The rest of the hundred is a stop")]
        [TestCase(100f, 60f, 0f, TestName = "More than a hundred never stops")]
        public void TheWaysOfAComboAreDrawnByTheirChance(float first, float second, float stops)   // M30
        {
            UnityEngine.Random.InitState(7);
            var ways = new[] { new Branch { to = "fast", chance = first }, new Branch { to = "slow", chance = second } };
            const int tries = 10000;
            var drawn = Enumerable.Range(0, tries).Select(_ => ComboBranch.Draw(ways)?.to).ToList();
            float all = Mathf.Max(100f, first + second);
            Assert.AreEqual(first / all, drawn.Count(d => d == "fast") / (float)tries, 0.02f);
            Assert.AreEqual(second / all, drawn.Count(d => d == "slow") / (float)tries, 0.02f);
            Assert.AreEqual(stops, drawn.Count(d => d == null) / (float)tries, 0.02f);
        }

        [Test] public void AComboEndsWhenNoWayIsOpen()   // M30
            => Assert.IsNull(ComboBranch.Draw(Array.Empty<Branch>()));

        [Test] public void FindsMistakesOfABranch()   // M31
        {
            var problems = new List<string>();
            new Branch().Validate(problems);
            Assert.IsEmpty(problems);
            new Branch { from = 3f, range = 2f, sides = 0 }.Validate(problems);
            Assert.AreEqual(2, problems.Count, string.Join("\n", problems));
        }

        [Test] public void ABranchSaysWhatItIs()   // M31
            => Assert.AreEqual("50 %, 0 to 2.5 m, front, left", new Branch { sides = TargetSides.Front | TargetSides.Left }.Describe());
        #endregion

        #region Doing one at once
        [Test] public void DC55_WhatIsOrdered_IsDoneNext_WhateverElseSpeaksAgainstIt()
        {
            Add(set, "Walk");
            Add(set, "Slam", MoveKind.Attack, cooldown: 60f);
            When(set, "Always", Band(9f, ("Walk", 1f)));
            Begin();
            Step();
            Assert.AreEqual("Walk", run.Moves.Current);
            run.Moves.Order("Slam");
            Assert.AreEqual("Slam", run.Moves.Ordered);
            Step();
            Assert.AreEqual(("Slam", (string)null, (string)null), (run.Moves.Current, run.Moves.Ordered, run.Moves.OrderWaitsFor));
            Assert.AreEqual("+Walk -Walk +Slam", string.Join(" ", Log));
            Assert.AreEqual("Ordered", run.Moves.Decision.Situation);
            Results["Slam"] = TaskResult.Succeeded;
            Step();
            Results.Clear();
            Step();
            Assert.AreEqual("Walk", run.Moves.Current, "then it chooses as before");
        }

        [Test] public void DC55_WhatCannotBeDone_SaysWhy_AndIsGivenUp()
        {
            Add(set, "Walk");
            Add(set, "Slam", MoveKind.Attack);
            When(set, "Always", Band(9f, ("Walk", 1f)));
            Objections["Slam"] = "too near";
            Begin();
            Step();
            run.Moves.Order("Slam", 1f);
            for (int i = 0; i < 30; i++) Step();
            Assert.AreEqual(("Walk", "Slam", "too near"), (run.Moves.Current, run.Moves.Ordered, run.Moves.OrderWaitsFor));
            for (int i = 0; i < 40; i++) Step();
            Assert.AreEqual(((string)null, "too near"), (run.Moves.Ordered, run.Moves.OrderWaitsFor));
            Objections.Clear();
            Step();
            Assert.AreEqual("Walk", run.Moves.Current);
            run.Moves.Order("Nothing");
            Step();
            Assert.AreEqual(((string)null, "it has no such move"), (run.Moves.Ordered, run.Moves.OrderWaitsFor));
        }

        [Test] public void DC55_WhatIsOrderedDuringAnAttack_ComesBeforeTheNextOne()
        {
            Add(set, "Slash", MoveKind.Attack);
            Add(set, "Slam", MoveKind.Attack);
            When(set, "Always", Band(9f, ("Slash", 1f)));
            Begin();
            Step();
            run.Moves.Order("Slam");
            Results["Slash"] = TaskResult.Succeeded;
            Step();
            Assert.AreEqual("Slam", run.Moves.Current);
        }

        [Test] public void DC55_AnAttackIsNotCutShort_AndTheTimeCountsFromItsEnd()
        {
            Add(set, "Slash", MoveKind.Attack);
            Add(set, "Slam", MoveKind.Attack);
            When(set, "Always", Band(9f, ("Slash", 1f)));
            Begin();
            Step();
            run.Moves.Order("Slam", 1f);
            for (int i = 0; i < 90; i++) Step();
            Assert.AreEqual(("Slash", "Slam"), (run.Moves.Current, run.Moves.Ordered));
            fighter.IsBusy = true;
            Results["Slash"] = TaskResult.Succeeded;
            Step(); Step();
            Assert.AreEqual("Slam", run.Moves.Ordered, "it still reels");
            fighter.IsBusy = false;
            Step(); Step();
            Assert.AreEqual("Slam", run.Moves.Current);
        }
        #endregion

        #region The map
        // Everything that a moveset may say about a place: sides, a near end, something special, a gap where nothing is chosen.
        void Many()
        {
            foreach (string name in new[] { "Cut", "Kick", "Leap" }) Add(set, name, MoveKind.Attack);
            foreach (string name in new[] { "Round", "Come", "Turn", "Rage" }) Add(set, name);
            var behind = When(set, "Behind", Band(2f, ("Turn", 30f), ("Kick", 10f)));
            (behind.sides, behind.endless) = (TargetSides.Behind, false);
            var angry = When(set, "Angry", Band(3f, ("Rage", 1f), ("Leap", 3f)));
            (angry.from, angry.endless) = (1f, false);
            angry.conditions.Add(new Flag { flag = "angry" });
            When(set, "Usual", Band(1.5f, ("Cut", 70f), ("Kick", 20f), ("Round", 10f)), Band(6f, ("Leap", 25f), ("Come", 75f))).endless = false;
            set.Changed();
        }

        [Test] public void VW1_TheMapSaysWhatTheGameChooses([Values(false, true)] bool angry, [Values(0f, 90f, 180f, 270f)] float degrees, [Values(0.5f, 1.8f, 4f, 9f)] float gap)
        {
            Many();
            if (angry) Flags.Add("angry");
            fighter.gap = gap;
            fighter.transform.rotation = Quaternion.Euler(0f, -degrees, 0f);
            Begin();
            Step();
            var odds = MovesetOdds.At(set, angry ? set.FindSituation("Angry") : null, gap, MovesetOdds.SideOf(degrees));
            Assert.That(MovesetOdds.SideOf(degrees), Is.EqualTo(run.Moves.SideOfTarget));
            if (Now == null) { Assert.That(odds, Is.Null); return; }
            var game = run.Moves.Decision;
            Assert.That((odds.Situation.name, odds.Band), Is.EqualTo((game.Situation, game.Band)));
            Assert.That(odds.Shares.Sum(s => s.percent), Is.EqualTo(100f).Within(0.01f));
            Assert.That(odds.Shares.Single(s => s.move.name == game.Move).percent, Is.EqualTo(game.Share).Within(0.01f));
            Assert.That(odds.Shares.Select(s => s.move.name), Is.EquivalentTo(game.Options.Where(o => o.whyNot == null).Select(o => o.move)));
        }

        [Test] public void VW1_WhatAnswersToSomethingIsShownOnlyWhenAsked()
        {
            Many();
            var drinks = When(set, "It drinks", Band(9f, ("Leap", 1f)));
            (drinks.when, drinks.eventTag) = (SituationTrigger.Event, Drinks);
            set.Changed();
            Assert.That(MovesetOdds.At(set, null, 4f, TargetSides.Front).Situation.name, Is.EqualTo("Usual"));
            Assert.That(MovesetOdds.At(set, drinks, 4f, TargetSides.Front).Situation.name, Is.EqualTo("It drinks"));
        }

        [Test] public void VW1_ASelectedMoveIsAskedForWhereItIsChosen()
        {
            Many();
            Add(set, "Spare");
            string For(string asked, string move) => MovesetOdds.AskFor(set, set.FindSituation(asked), set.FindMove(move))?.name;
            Assert.That((For("", "Rage"), For("", "Cut"), For("Angry", "Cut"), For("Angry", "Rage"), For("", "Spare")), Is.EqualTo(("Angry", (string)null, "Angry", "Angry", (string)null)));
        }

        [Test] public void VW1_ItsEdgesAreWhereSomethingElseIsChosen()
        {
            Many();
            Assert.That(MovesetOdds.Edges(set, null, TargetSides.Front), Is.EqualTo(new[] { 1.5f, 6f }));
            Assert.That(MovesetOdds.Edges(set, null, TargetSides.Behind), Is.EqualTo(new[] { 2f, 6f }), "1.5 m lies inside the one that comes first");
            Assert.That(MovesetOdds.Edges(set, set.FindSituation("Angry"), TargetSides.Left), Is.EqualTo(new[] { 1f, 3f, 6f }));
        }

        [Test] public void VW2_TheMapDragsAnEdgeAsTheRulerDoes_AndLeavesInheritedOnes()
        {
            Many();
            var heir = NewSet(set);
            When(heir, "Beside", Band(3f, ("Round", 1f))).sides = TargetSides.Left;
            heir.situations[0].endless = false;
            heir.Changed();
            string before = JsonUtility.ToJson(set);
            int told = 0;
            var window = ScriptableObject.CreateInstance<UnityEditor.EditorWindow>();
            window.minSize = new Vector2(600f, 400f);
            window.Show();
            try
            {
                var map = new MovesetMap(_ => { }, (_, _) => { }, _ => { }, () => told++);
                map.style.width = 560f;
                map.style.height = 360f;
                window.rootVisualElement.Add(map);
                map.Show(heir, null, null, 8f);
                Assert.That(map.EdgeNear(270f, 3f), Is.EqualTo((heir.situations[0], 1)));
                Assert.That(map.EdgeNear(0f, 1.5f), Is.Null, "the one that it is based on is not changed here");
                UnityEditor.Undo.IncrementCurrentGroup();
                map.DragEdge((heir.situations[0], 1), 4.23f);
                map.Drop();
                Assert.That(heir.situations[0].EndOf(0), Is.EqualTo(4.2f).Within(1e-4f), "in steps, as on the ruler");
                Assert.That(told, Is.EqualTo(1));
                UnityEditor.Undo.PerformUndo();
                Assert.That(heir.situations[0].EndOf(0), Is.EqualTo(3f).Within(1e-4f));
                Assert.That(JsonUtility.ToJson(set), Is.EqualTo(before));
            }
            finally { window.Close(); }
        }
        #endregion

        #region Phases of a fight
        // A second phase that is angry, based on the first: "Walk" and "Slash" before, "Roar" to begin with, "Leap" afterwards.
        Moveset TwoPhases(string beginsWith = "Roar")
        {
            Add(set, "Walk"); Add(set, "Slash", MoveKind.Attack);
            When(set, "Usual", Band(1f, ("Walk", 1f)));
            var later = NewSet(set);
            Add(later, "Roar"); Add(later, "Leap");
            When(later, "Usual", Band(1f, ("Leap", 1f)));
            set.phases.Add(new FightPhase { name = "Angry", when = { new Flag { flag = "angry" } }, beginsWith = beginsWith, moveset = later });
            set.Changed();
            return later;
        }

        [Test] public void FP1_ANewPhaseBeginsWithItsMoveAndFightsByItsOwnSet()
        {
            var later = TwoPhases();
            Begin();
            Step();
            Assert.That((Now, run.Moves.Phase, run.FightPhase, run.Moves.InUse), Is.EqualTo(("Walk", 1, 1, set)));
            Flags.Add("angry");
            Step();
            Assert.That((Now, run.Moves.Phase, run.Moves.InUse), Is.EqualTo(("Roar", 2, later)), "at once: a walk is cut short");
            Assert.That(run.Moves.Decisions[^2].End, Is.EqualTo(MoveEnd.NextPhase));
            Assert.That(run.Moves.Decision.Situation, Is.EqualTo("Angry"));
            Play(0.2f);
            Assert.That(Now, Is.EqualTo("Roar"), "it is not begun anew while it runs");
            Results["Roar"] = TaskResult.Succeeded;
            Step();
            Assert.That(Now, Is.EqualTo("Leap"));
            Flags.Remove("angry");
            Results["Leap"] = TaskResult.Succeeded;
            Play(0.2f);
            Assert.That((Now, run.Moves.Phase), Is.EqualTo(("Leap", 2)), "there is no way back");
            Assert.That(Log.Count(l => l == "+Roar"), Is.EqualTo(1));
        }

        [Test] public void FP2_AnAttackAndABusyBodyAreWaitedFor()
        {
            TwoPhases();
            set.situations[0].bands[0].choices[0].move = "Slash";
            set.Changed();
            Begin();
            Step();
            Flags.Add("angry");
            Play(0.2f);
            Assert.That((Now, run.Moves.Phase), Is.EqualTo(("Slash", 1)), "not in the middle of an attack");
            fighter.IsBusy = true;
            Results["Slash"] = TaskResult.Succeeded;
            Play(0.2f);
            Assert.That(run.Moves.Phase, Is.EqualTo(1), "nor while it reels");
            fighter.IsBusy = false;
            Play(0.05f);
            Assert.That((Now, run.Moves.Phase), Is.EqualTo(("Roar", 2)));
        }

        [Test] public void FP16_BetweenAttacksThatFollowAtOnce_ThePhaseComesFirst()
        {
            TwoPhases();
            set.situations[0].bands[0].choices[0].move = "Slash";
            After(When(set, "It goes on", Band(50f, ("Slash", 1f))), 1f, "Slash");
            set.Changed();
            Begin();
            Step();
            Flags.Add("angry");
            Step();
            Assert.That((Now, run.Moves.Phase), Is.EqualTo(("Slash", 1)), "not in the middle of it");
            Results["Slash"] = TaskResult.Succeeded;
            Step();
            Assert.That((Now, run.Moves.Phase), Is.EqualTo(("Roar", 2)), "as soon as the blow is done, and not after the next one");
            Results["Roar"] = TaskResult.Succeeded;
            Step();
            Assert.That(Now, Is.EqualTo("Leap"), "nothing follows a blow of the phase before");
        }

        [Test] public void FP3_WhatAnnouncesItIsDoneUntilItWasDone()
        {
            TwoPhases();
            Flags.Add("angry");
            Objections["Roar"] = "no room";
            Begin();
            Play(0.1f);
            Assert.That((Now, run.Moves.Phase), Is.EqualTo(("Leap", 2)), "it fights on while it cannot");
            Objections.Clear();
            Step();
            Assert.That(Now, Is.EqualTo("Roar"));
            fighter.IsBusy = true;   // thrown out of it, for example by a broken stance
            Step();
            fighter.IsBusy = false;
            Step();
            Step();
            Assert.That(Now, Is.EqualTo("Roar"));
            Assert.That(Log.Count(l => l == "+Roar"), Is.EqualTo(2), "it comes again");
            run.Stop();
            run.Start();
            Step();
            Assert.That((Now, run.Moves.Phase), Is.EqualTo(("Roar", 2)), "also in the next state that fights");
            Results["Roar"] = TaskResult.Succeeded;
            Play(0.1f);
            Assert.That(Log.Count(l => l == "+Roar"), Is.EqualTo(3));
        }

        [Test] public void FP3_WhatWasDoneBeforeItWasCutShortDoesNotComeAgain()
        {
            TwoPhases();
            Flags.Add("angry");
            Begin();
            Step();
            Flags.Add("Roar was done");
            fighter.IsBusy = true;
            Step();
            fighter.IsBusy = false;
            Play(0.1f);
            Assert.That(Now, Is.EqualTo("Leap"));
            Assert.That(Log.Count(l => l == "+Roar"), Is.EqualTo(1));
        }

        [Test] public void FP4_PhasesThatHoldTogetherComeOneAfterTheOther()
        {
            var later = TwoPhases();
            var last = NewSet(later);
            Add(last, "Howl"); Add(last, "Storm");
            When(last, "Usual", Band(1f, ("Storm", 1f)));
            set.phases.Add(new FightPhase { name = "Furious", when = { new Flag { flag = "angry" } }, beginsWith = "Howl", moveset = last });
            set.Changed();
            Flags.Add("angry");
            Begin();
            Step();
            Assert.That(Now, Is.EqualTo("Roar"));
            Results["Roar"] = TaskResult.Succeeded;
            Step();
            Step();
            Assert.That((Now, run.Moves.Phase), Is.EqualTo(("Howl", 3)));
            Results["Howl"] = TaskResult.Succeeded;
            Play(0.1f);
            Assert.That(Now, Is.EqualTo("Storm"));
        }

        [Test] public void FP5_WithoutAMoveItChangesAtOnce_AndWithoutAConditionOnlyWhenTold()
        {
            TwoPhases("");
            set.phases[0].when.Clear();
            set.Changed();
            Begin();
            Play(0.2f);
            Assert.That(run.Moves.Phase, Is.EqualTo(1));
            Assert.That(run.Moves.GoOn());
            Step();
            Assert.That((Now, run.Moves.Phase), Is.EqualTo(("Leap", 2)));
            Assert.That(run.Moves.GoOn(), Is.False, "that was the last one");
        }

        [Test] public void FP6_TheNextFightBeginsAnew()
        {
            TwoPhases();
            set.FindMove("Walk").cooldown = 100f;
            When(set, "Rest", Band(1f, ("Slash", 1f)));
            set.Changed();
            Flags.Add("angry");
            Begin();
            Play(0.1f);
            run.Stop();
            run.Start();
            Step();
            Assert.That(run.FightPhase, Is.EqualTo(2), "a pause changes nothing");
            run.Stop();
            Flags.Clear();
            run.ForgetFight();
            run.Start();
            Step();
            Assert.That((Now, run.FightPhase), Is.EqualTo(("Walk", 1)), "and no cooldown is left");
        }

        [Test] public void FP7_WhatItSaysWhenSomethingIsMissing()
        {
            var later = TwoPhases("Nod");
            List<string> Problems(Moveset of) { var list = new List<string>(); of.Validate(list); return list.Where(p => p.StartsWith("Phase")).ToList(); }
            later.name = "Later";
            Assert.That(Problems(set).Single(), Is.EqualTo("Phase 2 'Angry': it begins with 'Nod', but Later has no such move."));
            Assert.That(Problems(later), Is.Empty, "what it inherits is a matter of the other one");
            set.phases[0].beginsWith = "";
            Assert.That(Problems(set), Is.Empty);
            set.phases[0].when.Clear();
            Assert.That(Problems(set).Single(), Does.Contain("never does by itself"));
            set.phases.Add(new FightPhase { name = "Empty", when = { new Flag() } });
            set.phases.Add(new FightPhase { name = "Same", when = { new Flag() }, moveset = set });
            Assert.That(Problems(set).Skip(1), Is.EqualTo(new[] { "Phase 3 'Empty': choose the moveset that it fights by from then on.", "Phase 4 'Same': it fights by this same moveset, so nothing changes. Make one that is based on it." }));
        }

        [Test] public void FP8_PhasesAreInherited_ButNotByAPhase()
        {
            var later = TwoPhases();
            Assert.That(later.Phases, Is.Empty);
            var heir = NewSet(set);
            Assert.That(heir.Phases, Is.EqualTo(set.phases));
            heir.ownPhases = true;
            Assert.That(heir.Phases, Is.Empty);
            fighter.moveset = NewSet(set);
            Flags.Add("angry");
            Begin();
            Step();
            Assert.That((Now, run.Moves.InUse), Is.EqualTo(("Roar", later)));
            Assert.That(heir.Stages, Is.EqualTo(new[] { heir }));
            Assert.That(set.Stages, Is.EqualTo(new[] { set, later }));
        }

        [Test] public void FP9_PhasesAreEditedAsEverythingElse()
        {
            var later = TwoPhases();
            Assert.That(MovesetEdit.PhasesOf(later), Is.EqualTo(set));
            Assert.That(MovesetEdit.PhasesOf(set), Is.EqualTo(set));
            var heir = NewSet(set);
            Assert.That(MovesetEdit.Inherited(heir), Is.EqualTo(new Object[] { later }));
            MovesetEdit.OverrideWith(heir, later);
            Assert.That(heir.ownPhases && heir.phases.Count == 1 && heir.phases[0] != set.phases[0]);
            Assert.That(heir.phases[0].when[0], Is.Not.SameAs(set.phases[0].when[0]));
            Assert.That(MovesetEdit.Inherited(heir), Is.Empty);
            MovesetEdit.RemovePhase(heir, 0);
            Assert.That((heir.Phases.Count, set.Phases.Count), Is.EqualTo((0, 1)));
            Assert.That(MovesetEdit.AddPhase(heir, null).name, Is.EqualTo("Phase 2"));
        }

        void Opening(string move, bool phases = false)
        {
            if (phases) TwoPhases();
            else
            {
                Add(set, "Walk");
                When(set, "Usual", Band(1f, ("Walk", 1f)));
            }
            Add(set, "Bow");
            set.beginsWith = move;
            set.Changed();
        }

        [Test] public void FP12_AFightBeginsWithItsMove_Once()
        {
            Opening("Bow");
            fighter.IsBusy = true;
            Begin();
            Play(0.2f);
            Assert.That(Now, Is.Not.EqualTo("Bow"), "it waits until it is free");
            fighter.IsBusy = false;
            Step();
            Assert.That((Now, run.Moves.Decision.Situation, run.Moves.Phase), Is.EqualTo(("Bow", "The fight begins", 1)));
            Results["Bow"] = TaskResult.Succeeded;
            Step();
            Assert.That(Now, Is.EqualTo("Walk"));
            run.Stop();
            run.Start();
            Play(0.2f);
            Assert.That(Log.Count(l => l == "+Bow"), Is.EqualTo(1), "a pause is not a new fight");
            run.Stop();
            run.ForgetFight();
            run.Start();
            Step();
            Assert.That(Log.Count(l => l == "+Bow"), Is.EqualTo(2));
        }

        [Test] public void FP13_ABeginningThatIsCutShortIsNotMadeUpFor_AndThePhasesComeAfterIt()
        {
            Opening("Bow", true);
            Begin();
            Step();
            Assert.That(Now, Is.EqualTo("Bow"));
            fighter.IsBusy = true;
            Step();
            fighter.IsBusy = false;
            Play(0.2f);
            Assert.That(Now, Is.EqualTo("Walk"));
            Flags.Add("angry");
            Step();
            Assert.That((Now, run.Moves.Phase), Is.EqualTo(("Roar", 2)));
            Assert.That(Log.Count(l => l == "+Bow"), Is.EqualTo(1));
        }

        [Test] public void FP14_TheBeginningIsInheritedAndChecked()
        {
            Opening("Bow", true);
            var child = NewSet(set);
            Assert.That(child.Opening, Is.EqualTo("Bow"));
            child.ownPhases = true;
            Assert.That(child.Opening, Is.Empty, "it has a beginning of its own: none");
            child.beginsWith = "Nod";
            var problems = new List<string>();
            child.Validate(problems);
            Assert.That(problems, Does.Contain("A fight begins with 'Nod', but it has no such move."));
        }

        [Test] public void FP10_TheWindowShowsAPhaseWithItsMoves()
        {
            var later = TwoPhases();
            (set.name, later.name) = ("First", "Later");
            var window = MovesetWindow.Open(set);
            try
            {
                List<string> Chips() => window.rootVisualElement.Q(className: "moveset__phases").Query<Button>().ToList().Select(b => b.text + (b.ClassListContains("chip__add--on") ? "*" : "")).ToList();
                Assert.That(Chips(), Is.EqualTo(new[] { "Phase 1*", "Phase 2: Angry", "+ Phase" }));
                window.Select("Phase 1");
                Assert.That(Chips(), Is.EqualTo(new[] { "Phase 1*", "Phase 2: Angry", "+ Phase" }));
                Assert.That(window.rootVisualElement.Query<TextElement>().ToList().Select(t => t.text), Does.Contain("Begins With"), "how the fight begins");
                window.Select("Roar");
                Assert.That(Chips(), Is.EqualTo(new[] { "Phase 1", "Phase 2: Angry*", "+ Phase" }), "the phase that it announces");
                window.Select("Phase 1");
                window.Select("Angry");
                Assert.That(Chips(), Is.EqualTo(new[] { "Phase 1", "Phase 2: Angry*", "+ Phase" }));
                Assert.That(window.Find(""), Does.Contain("Leap"), "the moves of the phase");
                string says = string.Join("|", window.rootVisualElement.Query<TextElement>().ToList().Select(t => t.text));
                Assert.That(says, Does.Contain("Comes When").And.Contain("Begins With").And.Contain("Roar"));
                window.Select("Leap");
                Assert.That(Chips()[1], Is.EqualTo("Phase 2: Angry*"), "still in that phase");
                window.Load(set);
                Assert.That(Chips()[0], Is.EqualTo("Phase 1*"));
            }
            finally { window.Close(); }
        }
        #endregion
    }
}

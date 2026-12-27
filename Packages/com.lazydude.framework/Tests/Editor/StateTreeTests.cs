using System;
using System.Collections.Generic;
using System.Linq;
using LazyDude.AI;
using LazyDude.Tags;
using NUnit.Framework;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace LazyDude.Tests
{
    /// <summary>State trees: T1 to T16 of the test table.</summary>
    public class StateTreeTests
    {
        [NoAutoStaticsCleanup]
        [Serializable] class Flag : StateCondition
        {
            public string flag;
            public static readonly HashSet<string> Set = new HashSet<string>();
            protected override bool Test() => Set.Contains(flag);
        }

        [NoAutoStaticsCleanup]
        [Serializable] class Step : StateTask
        {
            public string label;
            public static readonly List<string> Log = new List<string>();
            public static readonly Dictionary<string, TaskResult> Results = new Dictionary<string, TaskResult>();
            protected override TaskResult OnEnter() { Log.Add("+" + label); return TaskResult.Running; }
            protected override TaskResult OnTick(float dt) => Results.TryGetValue(label, out var result) ? result : TaskResult.Running;
            protected override void OnExit() => Log.Add("-" + label);
        }

        StateTree tree;
        GameObject owner;
        StateTreeInstance run;

        [SetUp] public void SetUp()
        {
            tree = ScriptableObject.CreateInstance<StateTree>();
            owner = new GameObject("owner");
            Flag.Set.Clear();
            Step.Log.Clear();
            Step.Results.Clear();
        }

        [TearDown] public void TearDown()
        {
            run?.Dispose();
            run = null;
            UnityEngine.Object.DestroyImmediate(tree);
            UnityEngine.Object.DestroyImmediate(owner);
        }

        StateTreeState State(string name, StateTreeState parent = null, string needs = null)
        {
            var state = tree.Add(name, parent);
            state.tasks.Add(new Step { label = name });
            if (needs != null) state.conditions.Add(new Flag { flag = needs });
            return state;
        }

        static StateTransition To(StateTreeState state, TransitionTrigger trigger, params StateCondition[] conditions)
            => new StateTransition { trigger = trigger, target = TransitionTarget.State, state = state.id, conditions = conditions.ToList() };

        void Begin() { run = new StateTreeInstance(tree, owner); run.Start(); }
        string Path => string.Join("/", run.Active.Select(s => s.name));
        static string Log { get { string log = string.Join(" ", Step.Log); Step.Log.Clear(); return log; } }

        [Test] public void EntersTheFirstStateThatFits()   // T1
        {
            var combat = State("Combat", null, "target");
            State("Chase", combat);
            State("Idle");
            Begin();
            Assert.That(Path, Is.EqualTo("Idle"));
            run.Stop();
            Flag.Set.Add("target");
            run.Start();
            Assert.That(Path, Is.EqualTo("Combat/Chase"));
        }

        [Test] public void AGroupWhoseChildrenDoNotFitIsPassed()   // T2
        {
            var group = State("Group");
            State("Child", group, "never");
            State("Idle");
            Begin();
            Assert.That(Path, Is.EqualTo("Idle"));
            Assert.That(Log, Is.EqualTo("+Idle"));
        }

        [Test] public void WhileActiveInterruptsAndKeepsSharedStates()   // T3
        {
            var calm = State("Calm");
            var idle = State("Idle", calm);
            var search = State("Search", calm, "noise");
            calm.transitions.Add(To(search, TransitionTrigger.WhileActive, new Flag { flag = "noise" }));
            Begin();
            Log.ToString();
            run.Tick(0.1f);
            Assert.That(Path, Is.EqualTo("Calm/Idle"));
            Flag.Set.Add("noise");
            run.Tick(0.1f);
            Assert.That(Path, Is.EqualTo("Calm/Search"));
            Assert.That(Log, Is.EqualTo("-Idle +Search"), "Calm goes on");
            run.Tick(0.1f);
            Assert.That(Log, Is.Empty, "asked again every tick, it does not restart");
            Assert.That(idle.IsActive, Is.False, "the asset itself is never touched");
        }

        [Test] public void FollowsSuccessAndFailure()   // T4
        {
            var try1 = State("Try");
            var good = State("Good", null, "x");
            var bad = State("Bad", null, "y");
            Flag.Set.UnionWith(new[] { "x", "y" });
            try1.transitions.Add(To(good, TransitionTrigger.Succeeded));
            try1.transitions.Add(To(bad, TransitionTrigger.Failed));
            Begin();
            Step.Results["Try"] = TaskResult.Failed;
            run.Tick(0.1f);
            Assert.That(Path, Is.EqualTo("Bad"));
            run.Stop();
            Step.Results["Try"] = TaskResult.Succeeded;
            run.Start();
            run.Tick(0.1f);
            Assert.That(Path, Is.EqualTo("Good"));
        }

        [Test] public void AsksTheStateAboveWhenItHasNoWayOut()   // T5
        {
            var group = State("Group");
            State("Inner", group);
            var after = State("After");
            group.transitions.Add(To(after, TransitionTrigger.Completed));
            Begin();
            Step.Results["Inner"] = TaskResult.Succeeded;
            run.Tick(0.1f);
            Assert.That(Path, Is.EqualTo("After"));
            Assert.That(Log, Is.EqualTo("+Group +Inner -Inner -Group +After"));
        }

        [Test] public void StartsOverWithoutATransition()   // T6
        {
            State("Idle");
            Begin();
            Step.Results["Idle"] = TaskResult.Succeeded;
            run.Tick(0.1f);
            Assert.That(Log, Is.EqualTo("+Idle -Idle +Idle"));
        }

        [Test] public void NextStateSkipsWhatDoesNotFit()   // T7
        {
            var a = State("A");
            State("B", null, "never");
            State("C");
            a.transitions.Add(new StateTransition { target = TransitionTarget.NextState });
            Step.Results["A"] = TaskResult.Succeeded;
            Begin();
            run.Tick(0.1f);
            Assert.That(Path, Is.EqualTo("C"));
        }

        [Test] public void EventsReachTheNextTick()   // T8
        {
            var idle = State("Idle");
            var alarm = State("Alarm");
            idle.transitions.Add(new StateTransition { trigger = TransitionTrigger.Event, eventTag = new GameplayTag("Event.Noise"), target = TransitionTarget.State, state = alarm.id });
            Begin();
            run.SendEvent(new GameplayTag("Event.Other"));
            run.Tick(0.1f);
            Assert.That(Path, Is.EqualTo("Idle"));
            run.SendEvent(new GameplayTag("Event.Noise.Bell"));
            Assert.That(Path, Is.EqualTo("Idle"));
            run.Tick(0.1f);
            Assert.That(Path, Is.EqualTo("Alarm"));
        }

        [Test] public void AllTasksOrAnyTask()   // T9
        {
            var both = tree.Add("Both");
            both.tasks.Add(new Step { label = "one" });
            both.tasks.Add(new Step { label = "two" });
            both.completion = StateCompletion.AllTasks;
            var after = State("After");
            both.transitions.Add(To(after, TransitionTrigger.Completed));
            Begin();
            Step.Results["one"] = TaskResult.Succeeded;
            run.Tick(0.1f);
            Assert.That(Path, Is.EqualTo("Both"));
            Step.Results["two"] = TaskResult.Succeeded;
            run.Tick(0.1f);
            Assert.That(Path, Is.EqualTo("After"));
        }

        [Test] public void RandomFollowsTheWeights()   // T10
        {
            var pick = tree.Add("Pick");
            pick.selection = StateSelection.Random;
            State("Often", pick).weight = 3f;
            State("Seldom", pick).weight = 1f;
            State("Never", pick).weight = 0f;
            State("Closed", pick, "never").weight = 50f;
            UnityEngine.Random.InitState(5);
            Begin();
            int often = 0;
            for (int i = 0; i < 2000; i++)
            {
                run.Stop();
                run.Start();
                Assert.That(run.Current.name, Is.EqualTo("Often").Or.EqualTo("Seldom"));
                if (run.Current.name == "Often") often++;
            }
            Assert.That(often / 2000f, Is.EqualTo(0.75f).Within(0.04f));
        }

        [Test] public void RunsASubtree()   // T11
        {
            var inner = ScriptableObject.CreateInstance<StateTree>();
            var first = inner.Add("First");
            first.tasks.Add(new Step { label = "First" });
            var second = inner.Add("Second");
            first.transitions.Add(To(second, TransitionTrigger.Succeeded));
            second.tasks.Add(new Step { label = "Second" });
            var phase = State("Phase", null, "boss");
            phase.subtree = inner;
            State("Idle");
            phase.transitions.Add(new StateTransition { trigger = TransitionTrigger.WhileActive, conditions = { new Flag { flag = "boss", not = true } } });
            Flag.Set.Add("boss");
            Begin();
            Assert.That(Path, Is.EqualTo("Phase/First"));
            Step.Results["First"] = TaskResult.Succeeded;
            run.Tick(0.1f);
            Assert.That(Path, Is.EqualTo("Phase/Second"));
            Flag.Set.Clear();
            run.Tick(0.1f);
            Assert.That(Path, Is.EqualTo("Idle"));

            inner.states[0].subtree = inner;
            var problems = new List<string>();
            inner.Validate(problems);
            Assert.That(problems, Has.Some.Contains("below itself"));
            UnityEngine.Object.DestroyImmediate(inner);
        }

        [Test] public void WaitsUntilSomethingCanBeEntered()   // T12
        {
            State("Combat", null, "target");
            Begin();
            Assert.That(run.Current, Is.Null);
            run.Tick(0.1f);
            Flag.Set.Add("target");
            run.Tick(0.1f);
            Assert.That(Path, Is.EqualTo("Combat"));
        }

        [Test] public void EveryOwnerHasItsOwnParts()   // T13
        {
            var idle = tree.Add("Idle");
            idle.tasks.Add(new WaitTask { seconds = 1f });
            idle.transitions.Add(new StateTransition { target = TransitionTarget.StopTree });
            Begin();
            var other = new StateTreeInstance(tree, owner);
            other.Start();
            run.Tick(0.6f);
            run.Tick(0.6f);
            other.Tick(0.6f);
            Assert.That(run.IsRunning, Is.False);
            Assert.That(other.IsRunning, Is.True);
            other.Dispose();
        }

        [Test] public void FindsMistakes()   // T14
        {
            var state = tree.Add("Lost");
            state.transitions.Add(new StateTransition { target = TransitionTarget.State });
            state.transitions.Add(new StateTransition { trigger = TransitionTrigger.Event });
            state.tasks.Add(null);
            var problems = new List<string>();
            tree.Validate(problems);
            Assert.That(problems.Count, Is.EqualTo(3), string.Join("\n", problems));
        }

        [Test] public void CooldownAndActiveTime()   // T15
        {
            var heavy = State("Heavy");
            heavy.conditions.Add(new CooldownCondition { seconds = 2f });
            heavy.transitions.Add(new StateTransition { trigger = TransitionTrigger.WhileActive, conditions = { new ActiveTimeCondition { seconds = 1f } } });
            State("Light");
            Begin();
            Assert.That(Path, Is.EqualTo("Heavy"));
            run.Tick(0.5f);
            Assert.That(Path, Is.EqualTo("Heavy"));
            run.Tick(0.6f);
            Assert.That(Path, Is.EqualTo("Light"));
            Step.Results["Light"] = TaskResult.Succeeded;
            run.Tick(0.5f);
            Assert.That(Path, Is.EqualTo("Light"));
            run.Tick(2f);
            Assert.That(Path, Is.EqualTo("Heavy"));
        }

        [Test] public void ACooldownCountsOnWhenItIsStartedAgain()   // T16
        {
            var heavy = State("Heavy");
            heavy.conditions.Add(new CooldownCondition { seconds = 2f });
            State("Light");
            Begin();
            run.Tick(50f);
            run.Stop();   // it leaves Heavy after 50 s
            run.Start();
            Assert.That(Path, Is.EqualTo("Light"), "the cooldown is not forgotten");
            Step.Results["Light"] = TaskResult.Succeeded;
            run.Tick(1f);
            Assert.That(Path, Is.EqualTo("Light"));
            run.Tick(1.1f);
            Assert.That(Path, Is.EqualTo("Heavy"), "and it takes 2 s, not 52");
        }
    }
}

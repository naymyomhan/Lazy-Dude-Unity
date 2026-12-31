using System;
using System.Collections.Generic;
using LazyDude.Abilities;
using LazyDude.AI;
using LazyDude.Animation;
using LazyDude.Tags;
using NUnit.Framework;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LazyDude.Tests
{
    /// <summary>The ready-made moves: attack and combo, hop, guard, parry and other abilities, waiting for an opening.</summary>
    [NoAutoStaticsCleanup]
    public class CombatMoveTests
    {
        /// <summary>An attack whose blows are said by the test.</summary>
        class Attack : AttackAsset { public string lacks; public override string WhyNothingFollows => lacks; }

        class ParryAbility : TestAbility, IParryAbility { public bool done; bool IMoveAbility.WasDone => done; }

        // A body and an AI in one, that does what the test says and remembers what it was asked for.
        class Fighter : MonoBehaviour, IAttacker, IPatient, IHopper, IGuarder, IPathMover, IAbilityUser
        {
            public readonly List<string> log = new List<string>();
            public Transform target;
            public float gap = 1f;
            public bool hasTurn = true, hasRoom = true, clearShot = true, inWay, striking, canStrike = true, guards;
            public Func<bool> goesOn;
            public Func<Vector3, bool> ground = _ => true;
            public Vector3 hopped;
            public GameplayAbility[] knows = Array.Empty<GameplayAbility>();

            public Transform Target => target;
            public PathFollower Mover { get; private set; }
            public Vector3? LookAt { get; set; }
            public Moveset Moveset => null;
            public float TargetGap => gap;
            public bool IsBusy { get; set; }
            public float? WalkSpeed { get; set; }
            public void Prepare() { Mover = new PathFollower(this); Patience = new Patience(this, gameObject.AddComponent<ActorClock>()); }

            public bool AskForTurn(bool first = false) => hasTurn;
            public bool IsTargetUnreachable { get; set; }
            public bool IsInRange(float range) => gap <= range;
            public bool HasRoomFor(AttackAsset attack) => hasRoom;
            public bool HasClearShot(AttackAsset attack) => clearShot;
            public bool IsSomebodyInWayOf(AttackAsset attack) => inWay;
            public bool CanAfford(int tokens) => tokens <= 2;
            public bool PayForAttack(int tokens) { log.Add("pays " + tokens); return tokens <= 2; }
            public void LetOthersGoFirst() => log.Add("others first");
            public void EndTurn() => log.Add("turn over");
            public void EndRound() => log.Add("round over");
            public float? TurnsWithin { get; set; }
            public bool IsReadyToStrike { get; set; } = true;
            public bool CanStrike(AttackAsset attack) => canStrike;
            public bool Strike(AttackAsset attack, Func<bool> goesOn) { log.Add(attack.name); (striking, this.goesOn) = (true, goesOn); return true; }
            public bool IsAttacking => striking;
            public int BodiesHit { get; set; }
            public bool PressesOn { get; set; }
            public string Lacks(AttackAsset attack) => attack && attack.name == "Shot" ? "needs a bow" : null;

            public Patience Patience { get; private set; }
            public PatienceSettings PatienceSettings { get; } = new PatienceSettings { minTime = 2f, maxTime = 2f, swingChance = 100f, reactionTime = 0f };
            public bool SeesTarget { get; set; } = true;
            public float TargetStamina { get; set; } = 1f;

            public float Size => 1f;
            public bool CanHop(Vector3 direction, float room) => ground(direction);
            public bool Hop(Vector3 direction, float distance, Transform watches) { (hopped, IsHopping) = (direction * distance, true); return true; }
            public bool IsHopping { get; set; }
            public string LacksToHop { get; set; }
            public string WhyNoHopTo(float off) => off > 100f ? "no clip" : null;

            public bool WantsGuard { get; set; }
            public bool CanGuard => true;
            public bool IsGuarding => guards && WantsGuard;
            public bool GuardsThisRound { get; set; }
            public bool HasToGuardAfter(GameplayTag tag) => tag.Matches(Swings);
            public string LacksToGuard => "needs a shield";

            public IReadOnlyList<GameplayAbility> KnownAbilities => knows;

            Vector3 IPathMover.Feet => transform.position;
            float IPathMover.Radius => 0.4f;
            float IPathMover.Height => 1.8f;
            void IPathMover.Walk(Vector3 direction) { }
        }

        static readonly GameplayTag Swings = new GameplayTag("Event.Swings");
        const float Frame = 1f / 60f;

        readonly List<Object> made = new List<Object>();
        Fighter fighter;
        StateTreeInstance run;
        TaskResult last;

        [SetUp] public void SetUp()
        {
            UnityEngine.Random.InitState(3);
            fighter = Keep(new GameObject("fighter")).AddComponent<Fighter>();
            fighter.target = Keep(new GameObject("target")).transform;
            fighter.target.position = Vector3.forward * 2f;
            fighter.Prepare();
        }

        [TearDown] public void TearDown()
        {
            run?.Dispose();
            run = null;
            foreach (var thing in made) if (thing) Object.DestroyImmediate(thing);
            made.Clear();
        }

        T Keep<T>(T thing) where T : Object { made.Add(thing); return thing; }

        Attack New(string name) { var attack = Keep(ScriptableObject.CreateInstance<Attack>()); attack.name = name; return attack; }

        // Runs a move until it is over; the copy that runs is returned.
        T Begin<T>(T move) where T : StateTask
        {
            var tree = ScriptableObject.CreateInstance<StateTree>();
            var state = tree.Add("Move");
            state.tasks.Add(move);
            state.transitions.Add(new StateTransition { target = TransitionTarget.StopTree });
            run = new StateTreeInstance(tree, fighter.gameObject);
            Object.DestroyImmediate(tree);
            run.Start();
            return (T)run.Current.tasks[0];
        }

        void Step(int frames = 1) { for (int i = 0; i < frames; i++) run.Tick(Frame); }

        #region Attack and combo
        AttackMove Combo(bool presses = false, int stops = 0) => new AttackMove
        {
            attack = New("One"), range = 1.5f, pressesOn = presses, stopsAfterHits = stops,
            followUps = new[] { new FollowUpAttack { attack = New("Two"), chance = 100f, range = 2f }, new FollowUpAttack { attack = New("Three"), chance = 100f, range = 2f } },
        };

        // The montage reaches the place where the next blow could start.
        void Chain() { fighter.striking = !fighter.goesOn(); Step(); }

        [Test] public void StrikesInRangeAndGoesOnWithTheCombo()
        {
            var move = Begin(Combo());
            Assert.That(move.IsCommitted);
            Chain(); Chain();
            fighter.striking = false;
            Step();
            Assert.That(fighter.log, Is.EqualTo(new[] { "pays 1", "One", "Two", "Three", "round over", "turn over" }));
            Assert.That(fighter.LookAt, Is.Null);
            Assert.That(fighter.TurnsWithin, Is.Null);
        }

        [Test] public void TheComboStopsWhenTheTargetIsTooFarAway()
        {
            Begin(Combo());
            fighter.gap = 2.5f;
            Assert.That(fighter.goesOn(), Is.False);
        }

        [Test] public void PressesOnWhileOneMoreBlowMayFollow()
        {
            Begin(Combo(presses: true));
            Assert.That(fighter.PressesOn);
            Chain();
            Assert.That(fighter.PressesOn);
            Chain();
            Assert.That(fighter.PressesOn, Is.False, "the last blow can be thrown back");
        }

        [Test] public void StopsAfterSoManyHitsInARow()
        {
            Begin(Combo(stops: 1));
            fighter.BodiesHit++;
            Assert.That(fighter.goesOn(), Is.False);
        }

        [Test] public void DoesNotStrikeWithoutATurnOrTokens()
        {
            fighter.hasTurn = false;
            var move = Begin(Combo());
            Assert.That(move.WhyNot(), Is.EqualTo("not its turn"));
            Assert.That(fighter.log, Does.Not.Contain("One"));
            fighter.hasTurn = true;
            move.tokens = 3;
            Assert.That(move.WhyNot(), Is.EqualTo("needs 3 tokens"));
        }

        [Test] public void SaysWhatSpeaksAgainstAnAttack()
        {
            var move = Begin(Combo());
            move.minRange = 1.2f;
            Assert.That(move.WhyNot(), Does.StartWith("too near"));
            move.minRange = 0f;
            Assert.That(move.WhyNot(), Is.Null);
            fighter.hasRoom = false;
            Assert.That(move.WhyNot(), Does.StartWith("no ground"));
            (fighter.gap, move.walksUpFor) = (4f, 0f);
            Assert.That(move.WhyNot(), Is.EqualTo("too far away"));
        }

        [Test] public void WaitsUntilNothingHoldsItsArms()
        {
            fighter.IsReadyToStrike = false;
            var move = Begin(Combo());
            Assert.That(move.IsCommitted, Is.False);
            fighter.IsReadyToStrike = true;
            Step();
            Assert.That(move.IsCommitted);
        }

        [Test] public void ValidationFindsBrokenCombos()
        {
            var move = Combo();
            var problems = new List<string>();
            move.Validate(problems);
            Assert.That(problems, Is.Empty);
            ((Attack)move.attack).lacks = "Add the event.";
            move.followUps[1].after = New("Never Done");
            move.Validate(problems);
            Assert.That(problems, Has.Some.EqualTo("Nothing can follow One. Add the event.").And.Some.StartsWith("Three never comes: Never Done"));
        }

        [Test] public void TheEditorAsksAPrefabWhatAnAttackNeeds()
        {
            var move = Combo();
            Assert.That(move.Missing(fighter.gameObject), Is.Null);
            move.followUps[0].attack = New("Shot");
            Assert.That(move.Missing(fighter.gameObject), Is.EqualTo("needs a bow"));
            Assert.That(move.Missing(fighter), Is.EqualTo("needs a bow"));
            Assert.That(move.Missing(fighter.target.gameObject), Is.Null, "not a fighter at all");
        }
        #endregion

        #region Hop
        [Test] public void HopsAsFarAsItSaysToASideWithRoom()
        {
            fighter.ground = way => way.x < 0f;
            var move = Begin(new HopMove { angle = new FloatRange(90f, 90f), distance = new FloatRange(3f, 3f) });
            Assert.That(Vector3.Distance(fighter.hopped, Vector3.left * 3f), Is.LessThan(1e-3f));
            Assert.That(move.Result, Is.EqualTo(TaskResult.Running));
        }

        [Test] public void DoesNotHopWhereThereIsNoRoom()
        {
            fighter.ground = _ => false;
            var move = Begin(new HopMove());
            Assert.That(move.WhyNot(), Is.EqualTo("no room there"));
            Assert.That(fighter.hopped, Is.EqualTo(Vector3.zero));
        }

        [Test] public void TheEditorAsksAPrefabWhatAHopNeeds()
        {
            Assert.That(new HopMove { angle = new FloatRange(90f, 90f) }.Missing(fighter), Is.Null);
            Assert.That(new HopMove().Missing(fighter), Does.StartWith("has no clip"));
            Assert.That(new HopMove().MissingForAny(fighter), Is.Null, "another angle might do");
            Assert.That(new HopMove().ProblemFor(fighter), Is.EqualTo("no clip"));
            fighter.LacksToHop = "needs legs";
            Assert.That(new HopMove().MissingForAny(fighter.gameObject), Is.EqualTo("needs legs"));
        }
        #endregion

        #region Guard, parry, abilities
        [Test] public void GuardsUntilNoAttackCameForAWhile()
        {
            fighter.guards = true;
            var move = Begin(new GuardMove { staysUpFor = 0.5f });
            Step(20);
            Assert.That(fighter.WantsGuard);
            Assert.That(move.IsCommitted, Is.False, "the guard is up");
            run.SendEvent(Swings);
            Step(20);
            Assert.That(fighter.WantsGuard, "the attack began the time anew");
            Step(15);
            Assert.That(move.Result, Is.Not.EqualTo(TaskResult.Running));
        }

        [Test] public void GivesUpAGuardThatDoesNotGoUp()
        {
            var move = Begin(new GuardMove());
            Assert.That(move.IsCommitted);
            Step(14);
            Assert.That(move.Result, Is.EqualTo(TaskResult.Failed));
            Assert.That(move.Missing(fighter), Is.EqualTo("needs a shield"));
        }

        [Test] public void HoldsTheGuardBesideInItsRounds([Values] bool always, [Values] bool guardsThisRound)
        {
            fighter.GuardsThisRound = guardsThisRound;
            Begin(new HoldGuardTask { always = always });
            Assert.That(fighter.WantsGuard, Is.EqualTo(always || guardsThisRound));
            run.Dispose(); run = null;
            Assert.That(fighter.WantsGuard, Is.False);
        }

        [Test] public void AnAbilityIsAMoveFromBeginningToEnd([Values] bool done)
        {
            var asset = Keep(ScriptableObject.CreateInstance<ParryAbility>());
            var abilities = fighter.gameObject.AddComponent<AbilitySystemComponent>();
            Assert.That(new ParryMove().Missing(fighter), Is.EqualTo("needs the ability Parry"));
            fighter.knows = new GameplayAbility[] { asset };
            Assert.That(new ParryMove().Missing(fighter), Is.Null);
            Assert.That(new PowerUpMove().Missing(fighter), Is.EqualTo("needs the ability Power Up"));
            var spec = abilities.GiveAbility(asset);
            var move = Begin(new ParryMove());
            Assert.That(move.IsCommitted);
            ((ParryAbility)spec.Ability).done = done;
            abilities.CancelAllAbilities();
            Step();
            Assert.That(move.Result, Is.EqualTo(done ? TaskResult.Succeeded : TaskResult.Failed));
        }

        [Test] public void AMoveWithoutItsAbilitySaysSo()
        {
            fighter.gameObject.AddComponent<AbilitySystemComponent>();
            var move = Begin(new CatchBreathMove());
            Assert.That(move.WhyNot(), Is.EqualTo("has no ability Winded"));
        }
        #endregion

        #region Patience
        [Test] public void WaitsUntilItLosesPatience()
        {
            fighter.Patience.StartBiding();
            float waited = 0f;
            while (!fighter.Patience.FindsItsMoment(0.1f) && waited < 9f) waited += 0.1f;
            Assert.That(waited, Is.EqualTo(1.9f).Within(0.11f));
        }

        [Test] public void AnAttackFromFarAwayAndATiredTargetAreOpenings([Values] bool tired)
        {
            fighter.gap = 4f;
            fighter.Patience.StartBiding();
            Assert.That(fighter.Patience.FindsItsMoment(0.01f), Is.False);
            if (tired) fighter.TargetStamina = 0.1f;
            else fighter.Patience.SeeAttack();
            Assert.That(fighter.Patience.FindsItsMoment(0.01f));
        }

        [Test] public void AnAttackThatCouldReachItIsNoOpening()
        {
            fighter.gap = 1f;
            fighter.Patience.StartBiding();
            fighter.Patience.FindsItsMoment(0.01f);
            fighter.Patience.SeeAttack();
            Assert.That(fighter.Patience.FindsItsMoment(0.01f), Is.False);
        }

        [Test] public void OneWithoutPatienceNeverWaits()
        {
            (fighter.PatienceSettings.minTime, fighter.PatienceSettings.maxTime) = (0f, 0f);
            fighter.Patience.StartBiding();
            Assert.That(fighter.Patience.Bides, Is.False);
            Assert.That(fighter.Patience.FindsItsMoment(0f));
        }
        #endregion
    }
}

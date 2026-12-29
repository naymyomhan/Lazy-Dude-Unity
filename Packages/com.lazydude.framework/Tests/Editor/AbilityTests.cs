using System;
using System.Collections.Generic;
using LazyDude.Abilities;
using LazyDude.Tags;
using NUnit.Framework;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LazyDude.Tests
{
    public class TestAbility : GameplayAbility
    {
        public Action<TestAbility> activated;
        public Func<bool> check;
        public readonly List<string> log = new List<string>();

        public bool Pay() => Commit();
        public T Wait<T>(T task) where T : AbilityTask => Run(task);
        public void Hold(bool hold) => CanBeCancelled = !hold;
        public void Show(GameplayTag cue) => AddCue(cue);

        protected override bool CanActivate() => check?.Invoke() ?? true;
        protected override void OnActivate() { log.Add("start"); activated?.Invoke(this); }
        protected override void OnEnd(bool cancelled) => log.Add(cancelled ? "cancelled" : "end");
        protected override void OnInputPressed() => log.Add("pressed");
        protected override void OnInputReleased() => log.Add("released");
    }

    [NoAutoStaticsCleanup]
    [Serializable] public class LogCue : CueAction
    {
        public static readonly List<string> Log = new List<string>();
        public string name;
        public override void OnExecute(in CueContext context) => Log.Add($"{name} once {context.Tag}");
        public override object OnAdd(in CueContext context) { Log.Add($"{name} on"); return name; }
        public override void OnRemove(in CueContext context, object state) => Log.Add($"{state} off");
    }

    /// <summary>Abilities, their tasks and cues.</summary>
    [NoAutoStaticsCleanup]
    public class AbilityTests
    {
        static readonly GameplayTag Attack = new GameplayTag("Ability.Attack"), Heavy = new GameplayTag("Ability.Attack.Heavy"), Dodge = new GameplayTag("Ability.Dodge");
        static readonly GameplayTag Attacking = new GameplayTag("State.Attacking"), Stunned = new GameplayTag("State.Stunned"), Holding = new GameplayTag("State.Holding"), Cooling = new GameplayTag("Cooldown.Dodge");
        static readonly GameplayTag Hit = new GameplayTag("Event.Hit"), HitHead = new GameplayTag("Event.Hit.Head"), Button = new GameplayTag("Input.Attack");
        static readonly GameplayTag CueHit = new GameplayTag("Cue.Hit"), CueMetal = new GameplayTag("Cue.Hit.Metal");

        readonly List<Object> made = new List<Object>();
        AbilitySystemComponent hero;
        TestSet set;

        [SetUp] public void SetUp()
        {
            var body = new GameObject("Hero");
            made.Add(body);
            hero = body.AddComponent<AbilitySystemComponent>();
            set = hero.AddSet(new TestSet());
            LogCue.Log.Clear();
        }

        [TearDown] public void TearDown() { foreach (var item in made) if (item) Object.DestroyImmediate(item); made.Clear(); }

        T Make<T>() where T : ScriptableObject { var asset = ScriptableObject.CreateInstance<T>(); made.Add(asset); return asset; }

        GameplayEffect Effect(EffectDuration duration, params EffectModifier[] modifiers) { var effect = GameplayEffect.Create(duration, modifiers); made.Add(effect); return effect; }

        (AbilitySpec spec, TestAbility ability) Give(GameplayTag tag, Action<TestAbility> settings = null, GameplayTag input = default)
        {
            var asset = Make<TestAbility>();
            asset.assetTags.Add(tag);
            settings?.Invoke(asset);
            var spec = hero.GiveAbility(asset, 1f, input);
            return (spec, (TestAbility)spec.Ability);
        }

        ActivationFailure Failure(AbilitySpec spec) { hero.CanActivate(spec, out var failure); return failure; }

        // A1
        [Test] public void TagsAreOwnedWhileItRuns()
        {
            var (spec, ability) = Give(Attack, a => a.ownedTags.Add(Attacking));
            Assert.That(hero.TryActivate(Attack), Is.True);
            Assert.That((spec.IsActive, hero.Tags.HasTag(Attacking), Failure(spec)), Is.EqualTo((true, true, ActivationFailure.AlreadyActive)));
            ability.End();
            ability.End();
            Assert.That((spec.IsActive, hero.Tags.HasTag(Attacking)), Is.EqualTo((false, false)));
            Assert.That(ability.log, Is.EqualTo(new[] { "start", "end" }));
        }

        // A2
        [Test] public void TagsOfTheCharacterDecide()
        {
            var (spec, _) = Give(Attack, a => a.activationTags.none.Add(Stunned));
            hero.Tags.Add(Stunned);
            Assert.That(Failure(spec), Is.EqualTo(ActivationFailure.Tags));
            hero.Tags.Remove(Stunned);
            Assert.That(hero.TryActivate(spec), Is.True);
        }

        // A14
        [Test] public void AnotherStateMayAllowItToo()
        {
            var (attack, attackAbility) = Give(Attack, a => a.ownedTags.Add(Attacking));
            var (dodge, _) = Give(Dodge, a => { a.activationTags.none.Add(Attacking); a.cancelAbilities.Add(Attack); a.alsoFrom = new[] { new GameplayTagQuery(), new GameplayTagQuery() }; a.alsoFrom[1].all.Add(Holding); a.alsoFrom[1].none.Add(Stunned); });
            hero.TryActivate(attack);
            Assert.That(Failure(dodge), Is.EqualTo(ActivationFailure.Tags), "it strikes, and the empty row allows nothing");
            hero.Tags.Add(Holding);
            hero.Tags.Add(Stunned);
            Assert.That(Failure(dodge), Is.EqualTo(ActivationFailure.Tags), "the whole row has to fit");
            hero.Tags.Remove(Stunned);
            Assert.That(hero.TryActivate(dodge), Is.True);
            Assert.That(attackAbility.log, Is.EqualTo(new[] { "start", "cancelled" }));
        }

        // A3
        [Test] public void ARunningAbilityBlocksAndCancelsOthers()
        {
            var (attack, attackAbility) = Give(Heavy);
            var (dodge, dodgeAbility) = Give(Dodge, a => { a.cancelAbilities.Add(Attack); a.blockAbilities.Add(Attack); });
            hero.TryActivate(attack);
            hero.TryActivate(dodge);
            Assert.That(attackAbility.log, Is.EqualTo(new[] { "start", "cancelled" }));
            Assert.That(Failure(attack), Is.EqualTo(ActivationFailure.Blocked));
            dodgeAbility.End();
            Assert.That(Failure(attack), Is.EqualTo(ActivationFailure.None));
        }

        // A4
        [Test] public void SomeAbilitiesCannotBeCancelled()
        {
            var (spec, ability) = Give(Attack, a => a.activated = x => x.Hold(true));
            // Unity does not copy delegates, so the copy of the character gets it here.
            ability.activated = x => x.Hold(true);
            hero.TryActivate(spec);
            hero.CancelAllAbilities();
            Assert.That(spec.IsActive, Is.True);
            hero.RemoveAbility(spec);
            Assert.That(ability.log, Is.EqualTo(new[] { "start", "cancelled" }), "taking it away always stops it");
        }

        // A5
        [Test] public void TheCostIsCheckedAndPaid()
        {
            var cost = Effect(EffectDuration.Instant, new EffectModifier { attribute = EffectTests.Stamina, magnitude = -40f });
            var (spec, ability) = Give(Attack, a => a.cost = cost);
            ability.activated = x => { x.Pay(); x.End(); };
            hero.TryActivate(spec);
            hero.TryActivate(spec);
            Assert.That(set.stamina.Current, Is.EqualTo(20f));
            Assert.That(Failure(spec), Is.EqualTo(ActivationFailure.Cost));
            ability.costMayOverdraw = true;
            Assert.That(hero.TryActivate(spec), Is.True, "something is left");
            Assert.That((set.stamina.Current, Failure(spec)), Is.EqualTo((0f, ActivationFailure.Cost)));
        }

        // A6
        [Test] public void TheCooldownRunsAndIsShared()
        {
            var cooldown = Effect(EffectDuration.HasDuration);
            cooldown.seconds = 2f;
            cooldown.grantedTags.Add(Cooling);
            var other = Effect(EffectDuration.HasDuration);
            other.grantedTags.Add(Cooling);
            var (dodge, ability) = Give(Dodge, a => a.cooldown = cooldown);
            var (roll, _) = Give(Dodge, a => a.cooldown = other);
            ability.activated = x => { x.Pay(); x.End(); };
            hero.TryActivate(dodge);
            Assert.That((Failure(dodge), Failure(roll)), Is.EqualTo((ActivationFailure.Cooldown, ActivationFailure.Cooldown)));
            hero.Tick(0.5f);
            Assert.That((ability.CooldownLeft, ability.CooldownFraction), Is.EqualTo((1.5f, 0.75f)));
            hero.Tick(1.5f);
            Assert.That(Failure(dodge), Is.EqualTo(ActivationFailure.None));
        }

        // A7
        [Test] public void EventsStartAbilities()
        {
            var (spec, ability) = Give(Attack, a => a.triggers.Add(Hit));
            hero.SendEvent(Stunned);
            Assert.That(spec.IsActive, Is.False);
            hero.SendEvent(HitHead, new AbilityEvent { magnitude = 3f });
            Assert.That((spec.IsActive, ability.TriggerEvent.magnitude), Is.EqualTo((true, 3f)));
        }

        // A8
        [Test] public void TasksEndWithTheAbility()
        {
            int events = 0, delays = 0;
            var (spec, ability) = Give(Attack);
            ability.activated = x =>
            {
                x.Wait(new WaitEvent(Hit, false) { Received = (_, _) => events++ });
                x.Wait(new WaitDelay(1f) { Done = () => delays++ });
            };
            hero.TryActivate(spec);
            hero.SendEvent(HitHead);
            hero.SendEvent(Hit);
            hero.Tick(0.6f);
            Assert.That((events, delays), Is.EqualTo((2, 0)));
            ability.End();
            hero.SendEvent(Hit);
            hero.Tick(1f);
            Assert.That((events, delays), Is.EqualTo((2, 0)));
            hero.TryActivate(spec);
            hero.Tick(0.6f);
            hero.Tick(0.6f);
            hero.Tick(0.6f);
            Assert.That(delays, Is.EqualTo(1));
        }

        // A9
        [Test] public void WaitingForWhatIsAlreadySoCallsBackAtOnce()
        {
            var seen = new List<string>();
            hero.Tags.Add(Stunned);
            var (spec, ability) = Give(Attack);
            ability.activated = x =>
            {
                x.Wait(new WaitTag(Stunned) { Done = () => seen.Add("stunned") });
                x.Wait(new WaitTag(Stunned, false) { Done = () => seen.Add("free") });
                x.Wait(new WaitAttribute(EffectTests.Health, h => h < 50f) { Done = () => { seen.Add("weak"); x.End(); } });
            };
            hero.TryActivate(spec);
            hero.Tags.Remove(Stunned);
            hero.SetBase(set.health, 60f);
            hero.SetBase(set.health, 40f);
            Assert.That(seen, Is.EqualTo(new[] { "stunned", "free", "weak" }));
            Assert.That(spec.IsActive, Is.False);
        }

        // A10
        [Test] public void AButtonStartsAndTellsTheAbility()
        {
            var (spec, ability) = Give(Attack, null, Button);
            Assert.That(hero.PressInput(Button), Is.True);
            Assert.That(spec.InputHeld, Is.True);
            Assert.That(hero.PressInput(Button), Is.False);
            hero.ReleaseInput(Button);
            Assert.That(ability.log, Is.EqualTo(new[] { "start", "pressed", "released" }));
        }

        // A11
        [Test] public void ARestartableAbilityBeginsAnew()
        {
            var (spec, ability) = Give(Attack, a => { a.restartable = true; a.ownedTags.Add(Attacking); });
            hero.TryActivate(spec);
            hero.TryActivate(spec);
            Assert.That(ability.log, Is.EqualTo(new[] { "start", "cancelled", "start" }));
            Assert.That(hero.Tags.CountOf(Attacking), Is.EqualTo(1));
        }

        // A12
        [Test] public void AnEffectGivesAnAbility()
        {
            var asset = Make<TestAbility>();
            asset.assetTags.Add(Attack);
            var effect = Effect(EffectDuration.Infinite);
            effect.grantedAbilities = new GameplayAbility[] { asset };
            var active = hero.ApplyToSelf(effect);
            Assert.That(hero.TryActivate(Attack), Is.True);
            hero.RemoveEffect(active);
            Assert.That((hero.Abilities.Count, hero.TryActivate(Attack)), Is.EqualTo((0, false)));
        }

        // A13
        [Test] public void EndingInsideOnActivateIsClean()
        {
            var (spec, ability) = Give(Attack, a => { a.ownedTags.Add(Attacking); a.blockAbilities.Add(Dodge); });
            ability.activated = x => x.End();
            int ended = 0;
            hero.AbilityEnded += (_, cancelled) => { if (!cancelled) ended++; };
            Assert.That(hero.TryActivate(spec), Is.True);
            Assert.That((spec.IsActive, ended, hero.Tags.Tags.Count, hero.BlockedAbilities.Tags.Count), Is.EqualTo((false, 1, 0, 0)));
        }

        GameplayCueLibrary Library()
        {
            var library = Make<GameplayCueLibrary>();
            library.entries = new[]
            {
                new GameplayCueLibrary.Entry { tag = CueHit, actions = new CueAction[] { new LogCue { name = "hit" }, null } },
            };
            return library;
        }

        // C1
        [Test] public void AnInstantEffectShowsItsCueOnce()
        {
            hero.CueLibrary = Library();
            var hit = Effect(EffectDuration.Instant);
            hit.cues.Add(CueMetal);
            hero.ApplyToSelf(hit);
            Assert.That(LogCue.Log, Is.EqualTo(new[] { "hit once Cue.Hit.Metal" }), "the parent's entry is used");
        }

        // C2
        [Test] public void ALastingEffectShowsItsCueWhileItStays()
        {
            hero.CueLibrary = Library();
            var burn = Effect(EffectDuration.HasDuration);
            burn.seconds = 1f;
            burn.cues.Add(CueHit);
            burn.ongoingTags.none.Add(Stunned);
            hero.ApplyToSelf(burn);
            hero.Tags.Add(Stunned);
            hero.Tags.Remove(Stunned);
            hero.Tick(1f);
            Assert.That(LogCue.Log, Is.EqualTo(new[] { "hit on", "hit off", "hit on", "hit off" }));
            Assert.That(hero.ActiveCues, Is.Empty);
        }

        // C3
        [Test] public void ACueOfAnAbilityEndsWithIt()
        {
            hero.CueLibrary = Library();
            var (spec, ability) = Give(Attack);
            ability.activated = x => x.Show(CueHit);
            hero.TryActivate(spec);
            Assert.That(hero.ActiveCues.Count, Is.EqualTo(1));
            ability.Cancel();
            Assert.That(LogCue.Log, Is.EqualTo(new[] { "hit on", "hit off" }));
        }
    }
}

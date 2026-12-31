using System;
using System.Collections.Generic;
using LazyDude.Abilities;
using LazyDude.Tags;
using NUnit.Framework;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace LazyDude.Tests
{
    [Serializable] public class TestSet : AttributeSet
    {
        public AttributeValue health = new AttributeValue(100f);
        public AttributeValue maxHealth = new AttributeValue(100f);
        public AttributeValue stamina = new AttributeValue(100f);
        public AttributeValue attack = new AttributeValue(10f);
        public AttributeValue armour = new AttributeValue(0f);
        public AttributeValue damage = new AttributeValue(0f);

        protected override void PreBaseChange(AttributeValue attribute, ref float value)
        {
            if (attribute == health) value = Mathf.Clamp(value, 0f, maxHealth);
            if (attribute == stamina) value = Mathf.Max(value, 0f);
        }

        protected override void PostEffectExecute(in EffectExecution execution)
        {
            if (execution.Attribute != damage) return;
            float amount = damage.Base;
            Owner.SetBase(damage, 0f);
            Owner.SetBase(health, health.Base - amount);
        }
    }

    [Serializable] public class TestDamage : EffectCalculation
    {
        public override void Execute(CalculationContext context)
        {
            float amount = context.FromSource(EffectTests.Attack) * context.Spec.GetMagnitude(EffectTests.MotionValue) - context.FromTarget(EffectTests.Armour);
            context.Output(EffectTests.Damage, ModifierOperation.Add, Mathf.Max(0f, amount));
        }
    }

    /// <summary>Attributes and effects.</summary>
    [NoAutoStaticsCleanup]
    public class EffectTests
    {
        public static readonly GameplayAttribute Health = GameplayAttribute.Of<TestSet>(nameof(TestSet.health));
        public static readonly GameplayAttribute Stamina = GameplayAttribute.Of<TestSet>(nameof(TestSet.stamina));
        public static readonly GameplayAttribute Attack = GameplayAttribute.Of<TestSet>(nameof(TestSet.attack));
        public static readonly GameplayAttribute Armour = GameplayAttribute.Of<TestSet>(nameof(TestSet.armour));
        public static readonly GameplayAttribute Damage = GameplayAttribute.Of<TestSet>(nameof(TestSet.damage));
        public static readonly GameplayTag MotionValue = new GameplayTag("Data.MotionValue");
        static readonly GameplayTag Burning = new GameplayTag("State.Burning"), Wet = new GameplayTag("State.Wet"), Fire = new GameplayTag("Effect.Fire");

        readonly List<Object> made = new List<Object>();
        AbilitySystemComponent hero, foe;
        TestSet heroSet, foeSet;

        [SetUp] public void SetUp() => ((hero, heroSet), (foe, foeSet)) = (Character("Hero"), Character("Foe"));
        [TearDown] public void TearDown() { foreach (var item in made) if (item) Object.DestroyImmediate(item); made.Clear(); }

        (AbilitySystemComponent, TestSet) Character(string name)
        {
            var body = new GameObject(name);
            made.Add(body);
            var system = body.AddComponent<AbilitySystemComponent>();
            return (system, system.AddSet(new TestSet()));
        }

        GameplayEffect Effect(EffectDuration duration, params EffectModifier[] modifiers)
        {
            var effect = GameplayEffect.Create(duration, modifiers);
            effect.name = "Test Effect";
            made.Add(effect);
            return effect;
        }

        static EffectModifier Change(GameplayAttribute attribute, ModifierOperation operation, EffectMagnitude magnitude)
            => new EffectModifier { attribute = attribute, operation = operation, magnitude = magnitude };

        // E1
        [Test] public void InstantChangesTheBaseForGood()
        {
            Assert.That(hero.ApplyToSelf(Effect(EffectDuration.Instant, Change(Health, ModifierOperation.Add, -30f))), Is.Null);
            Assert.That(heroSet.health.Base, Is.EqualTo(70f));
            Assert.That(heroSet.health.Current, Is.EqualTo(70f));
            hero.ApplyToSelf(Effect(EffectDuration.Instant, Change(Health, ModifierOperation.Add, 500f)));
            Assert.That(heroSet.health.Current, Is.EqualTo(100f), "clamped by the set");
        }

        // E2
        [Test] public void LastingChangesTheCurrentValueOnly()
        {
            var active = hero.ApplyToSelf(Effect(EffectDuration.Infinite, Change(Attack, ModifierOperation.Add, 5f)));
            Assert.That((heroSet.attack.Base, heroSet.attack.Current), Is.EqualTo((10f, 15f)));
            hero.RemoveEffect(active);
            Assert.That(heroSet.attack.Current, Is.EqualTo(10f));
            Assert.That(active.IsActive, Is.False);
        }

        // E3
        [Test] public void OperationsCombineInAFixedOrder()
        {
            void Give(ModifierOperation operation, float number) => hero.ApplyToSelf(Effect(EffectDuration.Infinite, Change(Attack, operation, number)));
            Give(ModifierOperation.AddFinal, 1f);
            Give(ModifierOperation.MultiplyCompound, 2f);
            Give(ModifierOperation.MultiplyCompound, 1.5f);
            Give(ModifierOperation.Multiply, 1.2f);
            Give(ModifierOperation.Multiply, 1.3f);
            Give(ModifierOperation.Divide, 2f);
            Give(ModifierOperation.Add, 10f);
            // ((10 + 10) x 1.5 / 2) x 3 + 1
            Assert.That(heroSet.attack.Current, Is.EqualTo(46f).Within(1e-3f));
            Give(ModifierOperation.Override, 7f);
            Assert.That(heroSet.attack.Current, Is.EqualTo(7f));
        }

        // E4
        [Test] public void DurationEndsAtTheSameTimeAtAnyFrameRate([Values(0.001f, 1f / 60f, 0.3f, 5f)] float dt)
        {
            var effect = Effect(EffectDuration.HasDuration, Change(Attack, ModifierOperation.Add, 5f));
            effect.seconds = 2f;
            hero.ApplyToSelf(effect);
            float time = 0f;
            while (heroSet.attack.Current > 10f && time < 10f) { hero.Tick(dt); time += dt; }
            Assert.That(time, Is.InRange(2f - 0.002f, 2f + dt + 0.002f));
        }

        // E5
        [Test] public void PeriodsAreCountedAtAnyFrameRate([Values(0.001f, 1f / 60f, 0.37f, 7f)] float dt)
        {
            var poison = Effect(EffectDuration.HasDuration, Change(Health, ModifierOperation.Add, -2f));
            (poison.seconds, poison.period, poison.executeOnApply) = (5f, 1f, false);
            hero.ApplyToSelf(poison);
            for (float time = 0f; time < 7f; time += dt) hero.Tick(dt);
            Assert.That(heroSet.health.Base, Is.EqualTo(90f), "five times 2");
            Assert.That(hero.Effects, Is.Empty);
        }

        // E6
        [Test] public void TagsAreThereAsLongAsTheEffect()
        {
            var burn = Effect(EffectDuration.HasDuration);
            burn.seconds = 1f;
            burn.grantedTags.Add(Burning);
            hero.ApplyToSelf(burn);
            var second = hero.ApplyToSelf(burn);
            Assert.That(hero.Tags.CountOf(Burning), Is.EqualTo(2));
            hero.RemoveEffect(second);
            Assert.That(hero.Tags.HasTag(Burning), Is.True, "the first one still gives it");
            hero.Tick(1f);
            Assert.That(hero.Tags.HasTag(Burning), Is.False);
        }

        // E7
        [Test] public void ApplicationNeedsTheRightTags()
        {
            var burn = Effect(EffectDuration.Infinite);
            burn.applicationTags.none.Add(Wet);
            hero.Tags.Add(Wet);
            Assert.That(hero.TryApplyToSelf(hero.MakeSpec(burn), out _), Is.False);
            hero.Tags.Remove(Wet);
            Assert.That(hero.TryApplyToSelf(hero.MakeSpec(burn), out var active), Is.True);
            Assert.That(active, Is.Not.Null);
        }

        // E8
        [Test] public void AnEffectPausesWhileTheTagsDoNotFit()
        {
            var rage = Effect(EffectDuration.Infinite, Change(Attack, ModifierOperation.Multiply, 2f));
            rage.grantedTags.Add(Burning);
            rage.ongoingTags.none.Add(Wet);
            var active = hero.ApplyToSelf(rage);
            hero.Tags.Add(Wet);
            Assert.That((active.IsPaused, heroSet.attack.Current, hero.Tags.HasTag(Burning)), Is.EqualTo((true, 10f, false)));
            hero.Tags.Remove(Wet);
            Assert.That((active.IsPaused, heroSet.attack.Current, hero.Tags.HasTag(Burning)), Is.EqualTo((false, 20f, true)));
        }

        // E8
        [Test] public void AnEffectIsOverWhenItsEndTagsFit()
        {
            var rage = Effect(EffectDuration.Infinite, Change(Attack, ModifierOperation.Multiply, 2f));
            rage.grantedTags.Add(Burning);
            rage.endTags.any.Add(Wet);
            var active = hero.ApplyToSelf(rage);
            Assert.That(heroSet.attack.Current, Is.EqualTo(20f));
            hero.Tags.Add(Wet);
            Assert.That((active.IsActive, heroSet.attack.Current, hero.Tags.HasTag(Burning)), Is.EqualTo((false, 10f, false)));
            Assert.That(hero.TryApplyToSelf(hero.MakeSpec(rage), out _), Is.False);
            hero.Tags.Remove(Wet);
            Assert.That((heroSet.attack.Current, hero.TryApplyToSelf(hero.MakeSpec(rage), out _)), Is.EqualTo((10f, true)));
        }

        // E9
        [Test] public void AnEffectThatForbidsItsOwnTagDoesNotHang()
        {
            var odd = Effect(EffectDuration.Infinite);
            odd.grantedTags.Add(Burning);
            odd.ongoingTags.none.Add(Burning);
            var active = hero.ApplyToSelf(odd);
            hero.RemoveEffect(active);
            Assert.That(hero.Tags.Tags, Is.Empty);
        }

        // E10
        [Test] public void AModifierCanDependOnTags()
        {
            var change = Change(Attack, ModifierOperation.Add, 5f);
            change.targetTags.all.Add(Wet);
            hero.ApplyToSelf(Effect(EffectDuration.Infinite, change));
            Assert.That(heroSet.attack.Current, Is.EqualTo(10f));
            hero.Tags.Add(Wet);
            Assert.That(heroSet.attack.Current, Is.EqualTo(15f));
            hero.Tags.Remove(Wet);
            Assert.That(heroSet.attack.Current, Is.EqualTo(10f));
        }

        // E11
        [Test] public void EffectsRemoveAndBlockOthers()
        {
            var burn = Effect(EffectDuration.Infinite);
            burn.assetTags.Add(Fire);
            hero.ApplyToSelf(burn);
            var water = Effect(EffectDuration.Infinite);
            water.removeEffects.Add(Fire);
            water.immunity.Add(Fire);
            hero.ApplyToSelf(water);
            Assert.That(hero.HasEffect(burn), Is.False);
            int blocked = 0;
            hero.EffectBlocked += (_, _) => blocked++;
            Assert.That(hero.TryApplyToSelf(hero.MakeSpec(burn), out _), Is.False);
            Assert.That(blocked, Is.EqualTo(1));
        }

        // E12
        [Test] public void StacksCountUpToTheLimitAndRunOutOneByOne()
        {
            var bleed = Effect(EffectDuration.HasDuration, Change(Attack, ModifierOperation.Add, -1f));
            (bleed.seconds, bleed.stacking, bleed.stackLimit, bleed.expiration) = (2f, EffectStacking.ByTarget, 3, StackExpiration.RemoveOneAndRefresh);
            var active = hero.ApplyToSelf(bleed);
            for (int i = 0; i < 4; i++) hero.ApplyToSelf(bleed);
            Assert.That((hero.Effects.Count, active.Stacks, heroSet.attack.Current), Is.EqualTo((1, 3, 7f)));
            hero.Tick(2f);
            Assert.That((active.Stacks, heroSet.attack.Current), Is.EqualTo((2, 8f)));
            hero.Tick(4f);
            Assert.That((active.IsActive, heroSet.attack.Current), Is.EqualTo((false, 10f)));
        }

        // E13
        [Test] public void OverflowAppliesAnotherEffect()
        {
            var burst = Effect(EffectDuration.Instant, Change(Health, ModifierOperation.Add, -40f));
            var build = Effect(EffectDuration.Infinite);
            (build.stacking, build.stackLimit, build.overflowEffects, build.clearOnOverflow) = (EffectStacking.ByTarget, 2, new[] { burst }, true);
            hero.ApplyToSelf(build);
            hero.ApplyToSelf(build);
            Assert.That(heroSet.health.Current, Is.EqualTo(100f));
            hero.ApplyToSelf(build);
            Assert.That((heroSet.health.Current, hero.Effects.Count), Is.EqualTo((60f, 0)));
        }

        // E14
        [Test] public void StacksBySourceAreKeptApart()
        {
            var mark = Effect(EffectDuration.Infinite);
            mark.stacking = EffectStacking.BySource;
            foe.ApplyToSelf(hero.MakeSpec(mark));
            foe.ApplyToSelf(hero.MakeSpec(mark));
            foe.ApplyToSelf(foe.MakeSpec(mark));
            Assert.That(foe.Effects.Count, Is.EqualTo(2));
            Assert.That(foe.Effects[0].Stacks, Is.EqualTo(2));
        }

        // E15
        [Test] public void ASnapshotStaysAndALiveValueFollows()
        {
            foe.ApplyToSelf(hero.MakeSpec(Effect(EffectDuration.Infinite, Change(Armour, ModifierOperation.Add, new EffectMagnitude(AttributeOwner.Source, Attack, 0.5f)))));
            var live = foe.ApplyToSelf(hero.MakeSpec(Effect(EffectDuration.Infinite, Change(Stamina, ModifierOperation.Add, new EffectMagnitude(AttributeOwner.Source, Attack, 2f, 1f, false)))));
            Assert.That((foeSet.armour.Current, foeSet.stamina.Current), Is.EqualTo((5f, 121f)));
            hero.ApplyToSelf(Effect(EffectDuration.Infinite, Change(Attack, ModifierOperation.Add, 10f)));
            Assert.That((foeSet.armour.Current, foeSet.stamina.Current), Is.EqualTo((5f, 141f)));
            foe.RemoveEffect(live);
            Assert.That(foeSet.stamina.Current, Is.EqualTo(100f));
        }

        // E16
        [Test] public void AnEffectThatFollowsItselfDoesNotHang()
        {
            hero.ApplyToSelf(Effect(EffectDuration.Infinite, Change(Attack, ModifierOperation.Add, new EffectMagnitude(AttributeOwner.Target, Attack, 1f, 0f, false))));
            Assert.That(heroSet.attack.Current, Is.EqualTo(20f));
        }

        // E17
        [Test] public void DamageIsCalculatedFromBothSides()
        {
            hero.SetBase(heroSet.attack, 20f);
            foe.SetBase(foeSet.armour, 5f);
            var hit = Effect(EffectDuration.Instant);
            hit.calculations = new EffectCalculation[] { new TestDamage() };
            foe.ApplyToSelf(hero.MakeSpec(hit).SetMagnitude(MotionValue, 1.5f));
            Assert.That((foeSet.health.Current, foeSet.damage.Current), Is.EqualTo((75f, 0f)));
        }

        // E18
        [Test] public void AMissingNumberIsReported()
        {
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("Data.MotionValue.*was not set"));
            hero.ApplyToSelf(Effect(EffectDuration.Instant, Change(Health, ModifierOperation.Add, new EffectMagnitude(MotionValue))));
        }

        // E19
        [Test] public void ChangesAreReportedOnceWithBothValues()
        {
            var seen = new List<(float, float)>();
            heroSet.attack.Changed += (before, now) => seen.Add((before, now));
            var active = hero.ApplyToSelf(Effect(EffectDuration.Infinite, Change(Attack, ModifierOperation.Add, 5f)));
            hero.Tick(1f);
            hero.RemoveEffect(active);
            Assert.That(seen, Is.EqualTo(new[] { (10f, 15f), (15f, 10f) }));
        }

        // E20
        [Test] public void RemovingFromInsideAnEventIsSafe()
        {
            var burn = Effect(EffectDuration.Infinite, Change(Attack, ModifierOperation.Add, 5f));
            burn.grantedTags.Add(Burning);
            hero.Tags.Changed += (tag, added) => { if (tag == Burning && added) hero.RemoveEffects(burn); };
            hero.ApplyToSelf(burn);
            Assert.That((hero.Effects.Count, heroSet.attack.Current, hero.Tags.HasTag(Burning)), Is.EqualTo((0, 10f, false)));
        }
    }
}

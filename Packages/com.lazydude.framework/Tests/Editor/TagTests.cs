using System;
using System.Collections.Generic;
using LazyDude.Tags;
using LazyDude.Tags.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace LazyDude.Tests
{
    public class TagTests
    {
        static GameplayTag T(string name) => new GameplayTag(name);

        [Test] public void AChildMatchesItsParentButNotTheOtherWay()
        {
            Assert.That(T("State.Attacking.Heavy").Matches(T("State.Attacking")));
            Assert.That(T("State.Attacking").Matches(T("State.Attacking")));
            Assert.That(T("State.Attacking").Matches(T("State.Attacking.Heavy")), Is.False);
        }

        [Test] public void ANameThatOnlyBeginsTheSameIsNoParent() => Assert.That(T("State.AttackingFast").Matches(T("State.Attacking")), Is.False);

        [Test] public void NoneMatchesNothing()
        {
            Assert.That(GameplayTag.None.Matches(GameplayTag.None), Is.False);
            Assert.That(T("A").Matches(GameplayTag.None), Is.False);
            Assert.That(new GameplayTagContainer().HasTag(GameplayTag.None), Is.False);
        }

        [Test] public void ParentsGoUpToTheFirstLevel()
        {
            Assert.That(T("A.B.C").Parent, Is.EqualTo(T("A.B")));
            Assert.That(T("A").Parent, Is.EqualTo(GameplayTag.None));
            Assert.That(T("A.B.C").Family, Is.EqualTo(new[] { T("A.B.C"), T("A.B"), T("A") }));
            Assert.That(T("A.B.C").ShortName, Is.EqualTo("C"));
        }

        [TestCase("")] [TestCase("A..B")] [TestCase(".A")] [TestCase("A.")] [TestCase("A B")] [TestCase("1A")] [TestCase(null)]
        public void WrongNamesAreRefused(string name) => Assert.Throws<ArgumentException>(() => T(name));

        [Test] public void AContainerKeepsATagOnce()
        {
            var tags = new GameplayTagContainer(T("A.B"), T("A.B"), T("C"));
            Assert.That(tags.Count, Is.EqualTo(2));
            Assert.That(tags.HasTag(T("A")));
            Assert.That(tags.HasExactly(T("A")), Is.False);
        }

        [Test] public void AQueryAsksForAllAnyAndNone()
        {
            var owner = new GameplayTagContainer(T("State.Armed"), T("Ground"));
            var query = new GameplayTagQuery();
            Assert.That(query.Matches(owner));
            query.all.Add(T("State"));
            query.any.Add(T("Water"));
            Assert.That(query.Matches(owner), Is.False);
            query.any.Add(T("Ground"));
            Assert.That(query.Matches(owner));
            query.none.Add(T("State.Armed"));
            Assert.That(query.Matches(owner), Is.False);
        }

        [Test] public void ACountedTagStaysUntilEverySourceTookItBack()
        {
            var counter = new GameplayTagCounter();
            var log = new List<string>();
            counter.Changed += (tag, there) => log.Add(tag + (there ? "+" : "-"));
            counter.Add(T("A.B"));
            counter.Add(T("A.B"));
            counter.Add(T("A.C"));
            counter.Remove(T("A.B"));
            Assert.That(counter.HasTag(T("A.B")));
            Assert.That(counter.CountOf(T("A")), Is.EqualTo(2));
            counter.Remove(T("A.B"));
            counter.Remove(T("A.C"));
            Assert.That(counter.HasTag(T("A")), Is.False);
            Assert.That(log, Is.EqualTo(new[] { "A.B+", "A+", "A.C+", "A.B-", "A.C-", "A-" }));
        }

        [Test] public void TakingBackTooOftenIsAnError() => Assert.Throws<InvalidOperationException>(() => new GameplayTagCounter().Remove(T("A")));

        [Test] public void TagsSurviveSerialization()
        {
            var back = JsonUtility.FromJson<GameplayTagContainer>(JsonUtility.ToJson(new GameplayTagContainer(T("A.B"))));
            Assert.That(back.HasExactly(T("A.B")));
        }

        [Test] public void RenamingTouchesTheTagAndItsChildrenOnly()
        {
            const string text = "  - tagName: State.Hit\n  - tagName: State.Hit.Heavy\n  - tagName: State.Hitting\n  other: State.Hit\n"
                                + "      propertyPath: effect.tagName\n      value: State.Hit\n";
            string result = TagRenamer.Replace(text, "State.Hit", "State.Hurt", out int count);
            Assert.That(count, Is.EqualTo(3));
            Assert.That(result, Is.EqualTo("  - tagName: State.Hurt\n  - tagName: State.Hurt.Heavy\n  - tagName: State.Hitting\n  other: State.Hit\n"
                                           + "      propertyPath: effect.tagName\n      value: State.Hurt\n"));
        }
    }
}

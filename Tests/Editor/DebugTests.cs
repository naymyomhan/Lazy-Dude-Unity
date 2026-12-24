using System.Linq;
using NUnit.Framework;
using LazyDude.Abilities;
using LazyDude.Debugging;
using UnityEngine;

namespace LazyDude.Tests
{
    /// <summary>The pages of the Gameplay Debugger.</summary>
    public class DebugTests
    {
        // D1
        [Test] public void EmptyGroupsAreLeftOut()
        {
            var page = new DebugPage();
            page.Title("A");
            page.Group("empty");
            page.Group("full");
            page.Row("x", 1.234f);
            page.Group("empty too");
            page.Title("B");
            Assert.That(page.Lines.Select(l => l.Name), Is.EqualTo(new[] { "A", "full", "x", "B" }));
            Assert.That(page.Lines[2].Value, Is.EqualTo("1.23"));
        }

        // D2
        [Test] public void PartsOnChildrenBelongToTheCharacter()
        {
            var hero = new GameObject("D2 Hero");
            var arm = new GameObject("Arm");
            arm.transform.SetParent(hero.transform);
            hero.AddComponent<AbilitySystemComponent>().AddSet(new TestSet());
            arm.AddComponent<AbilitySystemComponent>();
            try
            {
                var target = DebugTarget.FindAll().Single(t => t.Object == hero);
                Assert.That(target.Parts.Count, Is.EqualTo(2));
                var page = new DebugPage();
                target.Describe(page);
                var health = page.Lines.Single(l => l.Name == "health");
                Assert.That((health.Kind, health.Fill, health.Value), Is.EqualTo((DebugPage.LineKind.Bar, 1f, "100 / 100")));
            }
            finally { Object.DestroyImmediate(hero); }
        }
    }
}

using System.Collections.Generic;
using LazyDude.Abilities;
using LazyDude.Tags;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LazyDude.Tests
{
    /// <summary>Things in the world that a character uses with one button.</summary>
    public class InteractableTests
    {
        static readonly GameplayTag Rest = new GameplayTag("Event.Interact.Rest"), Open = new GameplayTag("Event.Interact.Open");
        static readonly GameplayTag Hunted = new GameplayTag("State.Hunted"), Busy = new GameplayTag("State.Busy");

        readonly List<Object> made = new List<Object>();
        AbilitySystemComponent hero;

        [SetUp] public void SetUp() => hero = Body("Hero").AddComponent<AbilitySystemComponent>();

        [TearDown] public void TearDown()
        {
            foreach (var item in made) if (item) Object.DestroyImmediate(item);
            made.Clear();
        }

        GameObject Body(string name)
        {
            var body = new GameObject(name);
            made.Add(body);
            return body;
        }

        TestAbility Learn(GameplayTag trigger)
        {
            var asset = ScriptableObject.CreateInstance<TestAbility>();
            made.Add(asset);
            asset.triggers.Add(trigger);
            asset.activationTags.none.Add(Busy);
            return (TestAbility)hero.GiveAbility(asset).Ability;
        }

        Interactable Thing(string name, Vector3 at, GameplayTag sends, float reach = 1.5f, bool hunted = true)
        {
            var body = Body(name);
            body.transform.position = at;
            var thing = body.AddComponent<Interactable>();
            var data = new SerializedObject(thing);
            data.FindProperty("sends").FindPropertyRelative("tagName").stringValue = sends.Name;
            data.FindProperty("reach").floatValue = reach;
            data.ApplyModifiedPropertiesWithoutUndo();
            if (!hunted)
            {
                var none = data.FindProperty("users").FindPropertyRelative("none").FindPropertyRelative("tags");
                none.arraySize = 1;
                none.GetArrayElementAtIndex(0).FindPropertyRelative("tagName").stringValue = Hunted.Name;
                data.ApplyModifiedPropertiesWithoutUndo();
            }
            thing.runInEditMode = true;   // it is enabled only then, outside of Play Mode
            return thing;
        }

        [Test] public void The_nearest_in_reach_is_found()
        {
            Learn(Rest);
            Thing("far", new Vector3(3f, 0f, 0f), Rest);
            Thing("floor above", new Vector3(0f, 3f, 0.2f), Rest);
            Assert.IsNull(Interactable.FindFor(hero));
            Thing("near", new Vector3(1.2f, 0.4f, 0f), Rest);
            var nearest = Thing("nearest", new Vector3(0f, 0f, -0.8f), Rest);
            Assert.AreSame(nearest, Interactable.FindFor(hero));
            nearest.enabled = false;
            Assert.AreEqual("near", Interactable.FindFor(hero).name);
        }

        [Test] public void Only_what_he_has_an_ability_for_is_there_for_him()
        {
            Thing("door", Vector3.right, Open);
            var fire = Thing("fire", Vector3.right * 1.3f, Rest);
            Assert.IsNull(Interactable.FindFor(hero));
            Learn(Rest);
            Assert.AreSame(fire, Interactable.FindFor(hero));
            hero.Tags.Add(Busy);
            Assert.IsNull(Interactable.FindFor(hero));
            Assert.IsFalse(fire.Use(hero));
        }

        [Test] public void Using_it_starts_the_ability_and_says_with_what()
        {
            var rest = Learn(Rest);
            var fire = Thing("fire", Vector3.right, Rest);
            Assert.IsTrue(fire.Use(hero));
            Assert.IsTrue(rest.IsActive);
            Assert.AreSame(fire, rest.TriggerEvent.data);
            Assert.IsFalse(fire.Use(hero), "he does it already");
        }

        [Test] public void Whom_it_does_not_allow_finds_it_but_cannot_use_it()
        {
            var rest = Learn(Rest);
            var fire = Thing("fire", Vector3.right, Rest, hunted: false);
            hero.Tags.Add(Hunted);
            Assert.AreSame(fire, Interactable.FindFor(hero));
            Assert.IsFalse(fire.Allows(hero.Tags));
            Assert.IsFalse(fire.Use(hero));
            Assert.IsFalse(rest.IsActive);
            hero.Tags.Remove(Hunted);
            Assert.IsTrue(fire.Use(hero));
        }

        [Test] public void A_locked_one_is_found_and_says_why_but_nobody_can_use_it()
        {
            var open = Learn(Rest);
            var door = Thing("door", Vector3.right, Rest, hunted: false);
            string usual = door.Refusal;
            door.Lock("Somebody guards it");
            Assert.AreSame(door, Interactable.FindFor(hero));
            Assert.AreEqual((true, "Somebody guards it"), (door.IsLocked, door.Refusal));
            Assert.IsFalse(door.Allows(hero.Tags));
            Assert.IsFalse(door.Use(hero));
            door.Unlock();
            Assert.AreEqual((false, usual), (door.IsLocked, door.Refusal));
            Assert.IsTrue(door.Use(hero));
            Assert.IsTrue(open.IsActive);
        }

        [Test] public void What_is_missing_is_said()
        {
            var problems = new List<string>();
            Thing("nothing", Vector3.zero, default, hunted: false).Validate(problems);
            Assert.AreEqual(2, problems.Count, string.Join("\n", problems));
        }
    }
}

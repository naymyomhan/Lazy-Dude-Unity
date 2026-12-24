using System.Collections.Generic;
using System.Linq;
using LazyDude.AI;
using LazyDude.AI.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LazyDude.Tests
{
    /// <summary>Changing the shape of a state tree in its window: E1 to E5 of the test table.</summary>
    public class StateTreeEditTests
    {
        StateTree tree;
        StateTreeState fight, chase, hit, rest;

        [SetUp] public void SetUp()
        {
            tree = ScriptableObject.CreateInstance<StateTree>();
            fight = tree.Add("Fight");
            chase = tree.Add("Chase", fight);
            hit = tree.Add("Hit", fight);
            rest = tree.Add("Rest");
            chase.tasks.Add(new WaitTask { seconds = 3f });
            chase.transitions.Add(new StateTransition { target = TransitionTarget.State, state = hit.id });
            hit.transitions.Add(new StateTransition { target = TransitionTarget.State, state = rest.id });
            rest.transitions.Add(new StateTransition { target = TransitionTarget.State, state = hit.id });
        }

        [TearDown] public void TearDown()
        {
            Undo.ClearUndo(tree);
            Object.DestroyImmediate(tree);
        }

        string Shape => string.Join(" ", tree.states.Select(s => $"{(s.parent == 0 ? "" : tree.Find(s.parent).name + ">")}{s.name}"));

        List<string> Problems() { var found = new List<string>(); tree.Validate(found); return found; }

        [Test] public void AddsBesideAndBelow()   // E1
        {
            StateTreeEdit.Add(tree, chase, chase.parent);
            StateTreeEdit.Add(tree, null, rest.id);
            Assert.That(Shape, Is.EqualTo("Fight Fight>Chase Fight>State Fight>Hit Rest Rest>State 2"));
            Assert.That(tree.states.Select(s => s.id).Distinct().Count(), Is.EqualTo(tree.states.Count));
        }

        [Test] public void DuplicatesAFamily()   // E2
        {
            var copy = StateTreeEdit.Duplicate(tree, fight);
            Assert.That(copy.name, Is.EqualTo("Fight 2"));
            var inside = tree.ChildrenOf(copy.id).ToList();
            Assert.That(inside.Select(s => s.name), Is.EqualTo(new[] { "Chase", "Hit" }));
            Assert.That(inside[0].transitions[0].state, Is.EqualTo(inside[1].id), "inside the copy");
            Assert.That(inside[1].transitions[0].state, Is.EqualTo(rest.id), "out of the copy");
            ((WaitTask)inside[0].tasks[0]).seconds = 9f;
            Assert.That(((WaitTask)chase.tasks[0]).seconds, Is.EqualTo(3f), "the copy has a task of its own");
        }

        [Test] public void RemovesAFamily()   // E3
        {
            StateTreeEdit.Remove(tree, fight);
            Assert.That(Shape, Is.EqualTo("Rest"));
            Assert.That(rest.transitions[0].target, Is.EqualTo(TransitionTarget.StartOver));
            Assert.That(Problems(), Is.Empty);
        }

        [Test] public void Arranges()   // E4
        {
            StateTreeEdit.Arrange(tree, new List<(int, int)> { (rest.id, 0), (hit.id, rest.id), (fight.id, 0), (chase.id, fight.id) });
            Assert.That(Shape, Is.EqualTo("Rest Rest>Hit Fight Fight>Chase"));
        }

        [Test] public void CanBeUndone()   // E5
        {
            string before = Shape;
            foreach (var change in new System.Action[] { () => StateTreeEdit.Remove(tree, tree.Find("Fight")), () => StateTreeEdit.Duplicate(tree, tree.Find("Fight")), () => StateTreeEdit.Add(tree, null, 0) })
            {
                Undo.IncrementCurrentGroup();
                change();
                Assert.That(Shape, Is.Not.EqualTo(before));
                Undo.PerformUndo();
                Assert.That(Shape, Is.EqualTo(before));
                Assert.That(((WaitTask)tree.Find("Chase").tasks[0]).seconds, Is.EqualTo(3f));
            }
        }
    }
}

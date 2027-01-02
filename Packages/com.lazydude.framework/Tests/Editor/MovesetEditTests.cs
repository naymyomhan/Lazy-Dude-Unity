using System.Collections.Generic;
using System.Linq;
using LazyDude.AI;
using LazyDude.AI.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LazyDude.Tests
{
    /// <summary>What the Moveset window does to an asset: E1 to E9 of the test table.</summary>
    public class MovesetEditTests
    {
        readonly List<Object> made = new List<Object>();
        readonly List<string> files = new List<string>();
        Moveset set;

        [SetUp] public void SetUp() { set = New(); MovesetEdit.Begin(set); }

        [TearDown] public void TearDown()
        {
            Undo.ClearAll();
            foreach (string file in files) AssetDatabase.DeleteAsset(file);
            files.Clear();
            foreach (var thing in made) if (thing) Object.DestroyImmediate(thing);
            made.Clear();
        }

        Moveset New(Moveset basedOn = null)
        {
            var asset = ScriptableObject.CreateInstance<Moveset>();
            asset.basedOn = basedOn;
            made.Add(asset);
            return asset;
        }

        // Only a saved one is found as an heir.
        void Save(Moveset asset)
        {
            string path = AssetDatabase.GenerateUniqueAssetPath("Assets" + $"/MovesetEditTest.asset");
            AssetDatabase.CreateAsset(asset, path);
            files.Add(path);
            made.Remove(asset);
        }

        static List<string> Problems(Moveset of) { var list = new List<string>(); of.Validate(list); return list; }

        [Test] public void ANewOneIsSoundAtOnce()   // E1
        {
            Assert.That(Problems(set), Is.Empty);
            Assert.That(Problems(New(set)), Is.Empty, "and so is one that is based on it");
        }

        [Test] public void EdgesStayBetweenTheirNeighbours()   // E2
        {
            var always = set.situations[0];   // 0, 2, 4, no end
            MovesetEdit.SetEdge(always, 1, 3.04f);
            Assert.That(always.bands[0].until, Is.EqualTo(3f).Within(0.001f));
            MovesetEdit.SetEdge(always, 1, 9f);
            Assert.That(always.bands[0].until, Is.EqualTo(3.8f).Within(0.001f));
            MovesetEdit.SetEdge(always, 2, 1f);
            Assert.That(always.bands[1].until, Is.EqualTo(4f).Within(0.001f));
            MovesetEdit.SetEdge(always, 0, 8f);
            Assert.That(always.from, Is.EqualTo(3.6f).Within(0.001f));
            MovesetEdit.SetEdge(always, 0, -4f);
            Assert.That(always.from, Is.EqualTo(0f));
            Assert.That(Problems(set), Is.Empty);
        }

        [Test] public void ABorderOnlyMovesItsTwoNeighbours()   // E3
        {
            var band = new MoveBand { choices = new[] { 25f, 25f, 50f }.Select(w => new MoveChoice { move = "Circle", weight = w }).ToList() };
            MovesetEdit.SetBorder(band, band.choices[1], band.choices[2], 40.3f);
            Assert.That(band.choices.Select(c => c.weight), Is.EqualTo(new[] { 25f, 15f, 60f }).Within(0.001f));
            MovesetEdit.SetBorder(band, band.choices[1], band.choices[2], 0f);
            Assert.That(band.choices.Select(c => c.weight), Is.EqualTo(new[] { 25f, 1f, 74f }).Within(0.001f), "it does not vanish");
            Assert.That(MovesetEdit.ShareOf(band, 2), Is.EqualTo(74f).Within(0.001f));
        }

        [Test] public void SplitsAndJoinsDistances()   // E4
        {
            var always = set.situations[0];
            MovesetEdit.Split(set, always, 2, 7f);
            Assert.That(always.bands.Select((_, i) => always.EndOf(i)), Is.EqualTo(new[] { 2f, 4f, 7f, float.PositiveInfinity }));
            always.bands[2].choices[0].weight = 1f;
            Assert.That(always.bands[3].choices[0].weight, Is.EqualTo(100f), "each has its own choices");
            MovesetEdit.RemoveBand(set, always, 1);
            Assert.That(always.bands.Select((_, i) => always.EndOf(i)), Is.EqualTo(new[] { 4f, 7f, float.PositiveInfinity }));
            MovesetEdit.RemoveBand(set, always, 2);
            Assert.That(always.bands.Select((_, i) => always.EndOf(i)), Is.EqualTo(new[] { 4f, float.PositiveInfinity }));
            Assert.That(Problems(set), Is.Empty);
        }

        [Test] public void ChangesAnInheritedOneOnlyHere()   // E5
        {
            var child = New(set);
            var own = MovesetEdit.Override(child, child.FindMove("Circle"));
            Assert.That(child.FindMove("Circle"), Is.SameAs(own));
            Assert.That(own.does, Is.Not.SameAs(set.FindMove("Circle").does));
            ((WalkAroundTask)own.does).distance = new FloatRange(5f, 6f);
            Assert.That(((WalkAroundTask)set.FindMove("Circle").does).distance.max, Is.EqualTo(3f));
            Assert.That(MovesetEdit.Replaces(child, own));
            MovesetEdit.Override(child, child.FindSituation("Always")).bands[0].until = 1f;
            Assert.That(set.situations[0].bands[0].until, Is.EqualTo(2f));

            MovesetEdit.Remove(child, own);
            Assert.That(child.FindMove("Circle"), Is.SameAs(set.FindMove("Circle")));
            Assert.That(child.situations[0].bands[0].choices.Any(c => c.move == "Circle"), "the inherited one is back, and is still chosen");

            MovesetEdit.GoWithout(child, "Back Off", true);
            Assert.That(child.FindMove("Back Off"), Is.Null);
            Assert.That(Problems(child).Single(), Does.Contain("Back Off"));
            MovesetEdit.GoWithout(child, "Back Off", false);
            Assert.That(Problems(child), Is.Empty);
        }

        [Test] public void ARenameReachesEverybody()   // E6
        {
            Save(set);
            Moveset child = New(set), grandchild = New(child), stranger = New();
            MovesetEdit.Begin(stranger);
            Save(child); Save(grandchild); Save(stranger);
            MovesetEdit.Override(child, child.FindMove("Circle"));
            MovesetEdit.Override(grandchild, grandchild.FindSituation("Always"));
            MovesetEdit.GoWithout(grandchild, "Circle", true);
            Assert.That(MovesetEdit.Descendants(set), Is.EquivalentTo(new[] { child, grandchild }));

            grandchild.situations[0].afterMoves.Add("Circle");
            Assert.That(MovesetEdit.Rename(set, set.FindMove("Circle"), "Back Off"), Is.False, "taken");
            Assert.That(MovesetEdit.Rename(set, set.FindMove("Circle"), "Prowl"));
            Assert.That(child.moves[0].name, Is.EqualTo("Prowl"));
            Assert.That(grandchild.without, Is.EqualTo(new[] { "Prowl" }));
            Assert.That(grandchild.situations[0].afterMoves, Is.EqualTo(new[] { "Prowl" }));
            Assert.That(set.situations[0].bands[0].choices.Concat(grandchild.situations[0].bands[0].choices).Count(c => c.move == "Prowl"), Is.EqualTo(2));
            Assert.That(stranger.FindMove("Circle"), Is.Not.Null);
            Assert.That(Problems(child), Is.Empty);

            Undo.IncrementCurrentGroup();
            Assert.That(MovesetEdit.Rename(set, set.FindSituation("Always"), "Usual"));
            Assert.That(grandchild.AllSituations.Single().name, Is.EqualTo("Usual"));
            Undo.FlushUndoRecordObjects();
            Undo.PerformUndo();
            Assert.That(grandchild.situations[0].name, Is.EqualTo("Always"));
        }

        [Test] public void FP9_ARenameReachesThePhaseThatBeginsWithTheMove()
        {
            Save(set);
            var later = New(set);
            MovesetEdit.AddMove(later, "Roar", new WaitTask());
            Save(later);
            MovesetEdit.AddPhase(set, later).beginsWith = "Roar";
            Assert.That(MovesetEdit.Rename(later, later.FindMove("Roar"), "Shout"));
            Assert.That(set.phases[0].beginsWith, Is.EqualTo("Shout"));
            set.phases[0].beginsWith = "Circle";
            Assert.That(MovesetEdit.Rename(set, set.FindMove("Circle"), "Prowl"));
            Assert.That(set.phases[0].beginsWith, Is.EqualTo("Prowl"), "one that the phase inherits");
            Assert.That(Problems(set).Where(p => !p.Contains("when it comes")), Is.Empty);
        }

        [Test] public void FP15_TheBeginningIsChosenAndRenamed()
        {
            Save(set);
            MovesetEdit.BeginWith(set, "Circle");
            var later = New(set);
            MovesetEdit.OwnPhases(later);
            Assert.That(later.beginsWith, Is.EqualTo("Circle"), "its own, as it was");
            Save(later);
            Assert.That(MovesetEdit.Rename(set, set.FindMove("Circle"), "Prowl"));
            Assert.That((set.beginsWith, later.beginsWith), Is.EqualTo(("Prowl", "Prowl")));
        }

        [Test] public void AsksEarlierOrLater()   // E7
        {
            MovesetEdit.AddSituation(set, "Behind");
            var child = New(set);
            var angry = MovesetEdit.AddSituation(child, "Angry");
            string Order() => string.Join(" ", child.AllSituations.Select(s => s.name));
            Assert.That(Order(), Is.EqualTo("Angry Behind Always"));
            Assert.That(MovesetEdit.CanShift(child, angry, -1), Is.False);
            MovesetEdit.Shift(child, angry, 1);
            Assert.That(Order(), Is.EqualTo("Behind Angry Always"));
            Assert.That(angry.before, Is.EqualTo("Always"));
            Assert.That(MovesetEdit.CanShift(child, angry, 1), Is.False, "the last inherited one holds for all that is left");
            MovesetEdit.AddSituation(child, "Tired");
            Assert.That(Order(), Is.EqualTo("Tired Behind Angry Always"));
            MovesetEdit.Shift(child, child.FindSituation("Tired"), 2);
            Assert.That(Order(), Is.EqualTo("Behind Angry Tired Always"));
            var own = MovesetEdit.Override(child, child.FindSituation("Always"));
            Assert.That(Order(), Is.EqualTo("Behind Angry Tired Always"), "it stays where the inherited one was");
            Assert.That(MovesetEdit.CanShift(child, own, -1), Is.False);
            MovesetEdit.Shift(child, angry, -1);
            Assert.That(Order(), Is.EqualTo("Angry Behind Tired Always"));
            MovesetEdit.Shift(set, set.FindSituation("Always"), -1);
            Assert.That(set.AllSituations.Select(s => s.name), Is.EqualTo(new[] { "Always", "Behind" }));
        }

        [Test] public void CopiesAndRemoves()   // E8
        {
            var circle = set.FindMove("Circle");
            var twin = MovesetEdit.Duplicate(set, circle);
            Assert.That(twin.name, Is.EqualTo("Circle 2"));
            Assert.That(twin.does, Is.Not.SameAs(circle.does));
            MovesetEdit.Remove(set, circle);
            Assert.That(set.situations[0].bands[0].choices.Select(c => c.move), Is.EqualTo(new[] { "Back Off" }));
            Assert.That(MovesetEdit.Duplicate(set, set.situations[0]).name, Is.EqualTo("Always 2"));
        }

        [Test] public void EveryChangeCanBeUndone()   // E9
        {
            Save(set);
            Undo.IncrementCurrentGroup();
            MovesetEdit.AddMove(set, "Wait", new WaitTask());
            Undo.IncrementCurrentGroup();
            MovesetEdit.Change(set, "Change", () => set.situations[0].bands[0].until = 1f);
            Undo.PerformUndo();
            Assert.That(set.situations[0].bands[0].until, Is.EqualTo(2f));
            Assert.That(set.FindMove("Wait"), Is.Not.Null);
            Undo.PerformUndo();
            Assert.That(set.FindMove("Wait"), Is.Null);
            Undo.PerformRedo();
            Assert.That(set.FindMove("Wait").does, Is.InstanceOf<WaitTask>());
        }

        [Test] public void SwitchesOnAndOff()   // E10
        {
            MovesetEdit.AddSituation(set, "Behind");
            Save(set);
            var child = New(set);
            Save(child);
            Undo.IncrementCurrentGroup();
            MovesetEdit.Switch(child, "Behind", false);
            Assert.That((child.IsOff("Behind"), set.IsOff("Behind"), child.situations.Count), Is.EqualTo((true, false, 0)));
            Undo.PerformUndo();
            Assert.That(child.IsOff("Behind"), Is.False);
            Undo.PerformRedo();
            Assert.That(child.IsOff("Behind"));

            Undo.IncrementCurrentGroup();
            Assert.That(MovesetEdit.Rename(set, set.FindSituation("Behind"), "At Its Back"));
            Assert.That(child.off, Is.EqualTo(new[] { "At Its Back" }));
            MovesetEdit.Switch(child, "At Its Back", true);
            Assert.That(child.off, Is.Empty);

            // What the parent has switched off can only be on as one of its own.
            MovesetEdit.Switch(set, "At Its Back", false);
            Undo.IncrementCurrentGroup();
            MovesetEdit.Switch(child, "At Its Back", true);
            Assert.That((child.IsOff("At Its Back"), child.situations.Count, set.IsOff("At Its Back")), Is.EqualTo((false, 1, true)));
            Undo.PerformUndo();
            Assert.That((child.IsOff("At Its Back"), child.situations.Count), Is.EqualTo((true, 0)));

            // To answer it in its own way does not switch it on.
            Undo.IncrementCurrentGroup();
            MovesetEdit.Override(child, child.FindSituation("At Its Back"));
            Assert.That((child.IsOff("At Its Back"), child.situations.Count), Is.EqualTo((true, 1)));
            MovesetEdit.Switch(child, "At Its Back", true);
            Assert.That((child.IsOff("At Its Back"), child.situations.Count), Is.EqualTo((false, 1)));
            Undo.PerformUndo();
            Assert.That((child.IsOff("At Its Back"), child.situations.Count), Is.EqualTo((true, 0)));

            // One that is off still has its place, and nothing of it is left when it goes.
            Assert.That(MovesetEdit.CanShift(set, set.FindSituation("At Its Back"), 1));
            MovesetEdit.Shift(set, set.FindSituation("At Its Back"), 1);
            Assert.That(set.KnownSituations.Select(s => s.name), Is.EqualTo(new[] { "Always", "At Its Back" }));
            MovesetEdit.Remove(set, set.FindSituation("At Its Back"));
            Assert.That(set.off, Is.Empty);
        }

        [Test] public void KnowsWhichMovesUseAnAsset()
        {
            var tree = ScriptableObject.CreateInstance<StateTree>();
            var other = ScriptableObject.CreateInstance<StateTree>();
            made.Add(tree); made.Add(other);
            var child = New(set);
            foreach (var (to, name, used) in new[] { (set, "Slash", tree), (child, "Leap", other), (child, "Slash Again", tree) })
                to.moves.Add(new Move { name = name, does = new Uses { parts = { new Uses.Part { tree = used }, new Uses.Part { tree = used } } } });
            set.Changed();
            child.Changed();
            var uses = MovesetEdit.Uses<StateTree>(child);
            Assert.That(uses.Keys, Is.EqualTo(new[] { tree, other }));
            Assert.That(uses[tree], Is.EqualTo(new[] { "Slash", "Slash Again" }));
            Assert.That(MovesetEdit.Uses<Moveset>(child), Is.Empty);
            Assert.That(MovesetEdit.Uses<StateTree>(null), Is.Empty);
        }

        [System.Serializable] class Uses : StateTask
        {
            [System.Serializable] public class Part { public StateTree tree; }
            public List<Part> parts = new List<Part>();
        }
    }
}

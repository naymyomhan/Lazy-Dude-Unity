using System;
using System.Collections.Generic;
using System.Linq;
using LazyDude.AI;
using LazyDude.AI.EditorTools;
using LazyDude.Animation;
using LazyDude.EditorTools;
using LazyDude.Tags;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LazyDude.Tests
{
    public class PartTests
    {
        const string Folder = "Assets" + "/PartTestsTemp";

        class SampleCatalog : DataCatalog<CatalogSample>
        {
            protected override void Describe(CatalogPage page, CatalogSample entry) { }
            protected override bool Shows(CatalogSample entry) => entry.count == 7;
        }

        PartLabels labels;

        [SetUp] public void Begin()
        {
            AssetDatabase.DeleteAsset(Folder);
            AssetDatabase.CreateFolder("Assets", "PartTestsTemp");
            labels = ScriptableObject.CreateInstance<PartLabels>();
            labels.groups.Add(new PartGroup { letters = "MV", name = "Moves" });
            labels.groups.Add(new PartGroup { letters = "VA", name = "Values" });
            labels.labels.Add(new PartLabel { number = "MV_01", title = "Go Around", says = "Keeps its distance.", matches = { Match(typeof(WalkAroundTask)) } });
            labels.labels.Add(new PartLabel { number = "MV_02", title = "Notify", matches = { Match(typeof(AnimNotifyState)) } });
            labels.labels.Add(new PartLabel { number = "MV_03", title = "Planned", state = PartState.NotBuilt });
            labels.labels.Add(new PartLabel { number = "VA_01", title = "Answers", matches = { Match(typeof(Situation), "when", PartTest.Is, "Event") } });
            labels.labels.Add(new PartLabel { number = "VA_02", title = "Cooldown", matches = { Match(typeof(Situation), "cooldown") } });
            labels.labels.Add(new PartLabel { number = "VA_03", title = "Other Speed", matches = { Match(typeof(MontageSection), "rate", PartTest.IsNot, "1") } });
            PartLabels.Use(labels);
        }

        [TearDown] public void End()
        {
            PartLabels.Forget();
            Object.DestroyImmediate(labels);
            AssetDatabase.DeleteAsset(Folder);
        }

        static PartMatch Match(Type type, string field = "", PartTest test = PartTest.IsSet, string value = "") => new PartMatch { type = type.FullName, field = field, test = test, value = value };
        static T Save<T>(T asset, string name) where T : Object { AssetDatabase.CreateAsset(asset, $"{Folder}/{name}.asset"); return asset; }
        static Situation Asks(string name, string move) => new Situation { name = name, bands = { new MoveBand { choices = { new MoveChoice { move = move } } } } };
        List<string> Problems() { var found = new List<string>(); labels.Validate(found); return found; }

        [Test] public void AClassHasItsNumber()
        {
            Assert.That(PartLabels.Of(typeof(WalkAroundTask))?.number, Is.EqualTo("MV_01"));
            Assert.That(PartLabels.Of(typeof(ApproachTargetTask)), Is.Null);
            Assert.That(PartLabels.Of(typeof(LaunchWindow))?.number, Is.EqualTo("MV_02"), "of a kind that is only a base");
            Assert.That(PartLabels.Of(null), Is.Null);
        }

        [Test] public void AClassKnowsWhereItIsFrom()
        {
            Assert.That(PartTypes.OriginOf(typeof(WalkAroundTask)), Is.EqualTo(UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(LazyMath).Assembly).displayName));
            Assert.That(EditorUi.Origin(typeof(WalkAroundTask)).ClassListContains("origin--own"), Is.False);
        }

        [Test] public void ValuesArePartsWhenTheySaySomething()
        {
            var reader = new PartReader(labels.labels);
            Assert.That(Found(new Situation()), Is.Empty);
            Assert.That(Found(new Situation { when = SituationTrigger.Event, cooldown = 2f }), Is.EqualTo(new[] { "VA_01", "VA_02" }));
            Assert.That(Found(new MontageSection()), Is.Empty);
            Assert.That(Found(new MontageSection { rate = 1.5f }), Is.EqualTo(new[] { "VA_03" }));

            string[] Found(object thing) => reader.In(thing).Select(f => f.Label.number).OrderBy(n => n).ToArray();
        }

        [Test] public void TestsOfAValue()
        {
            var tag = new GameplayTag("Event.One");
            var tags = new GameplayTagContainer();
            tags.Add(tag);
            tags.Add(new GameplayTag("State.Two"));
            Assert.That(Holds(tag, PartTest.Is, "Event.One") && Holds(tags, PartTest.Is, "State.Two") && Holds(TargetSides.Front | TargetSides.Left, PartTest.Is, "Left"));
            Assert.That(Holds(tags, PartTest.Is, "State"), "the one above it");
            Assert.That(Holds(tags, PartTest.Is, "Sta") || Holds(1.5f, PartTest.Is, "1"), Is.False);
            Assert.That(Holds(tags, PartTest.IsSet) && Holds(tag, PartTest.IsSet) && Holds(0.1f, PartTest.IsSet) && Holds(true, PartTest.IsSet) && Holds(TargetSides.Left, PartTest.IsSet));
            Assert.That(Holds(new GameplayTagContainer(), PartTest.IsSet) || Holds(new GameplayTag(), PartTest.IsSet) || Holds(0f, PartTest.IsSet) || Holds(null, PartTest.IsSet) || Holds(new int[0], PartTest.IsSet), Is.False);

            static bool Holds(object value, PartTest test, string text = "") => PartReader.Holds(value, new PartMatch { test = test, value = text });
        }

        [Test] public void OnlyWhatAMovesetChoosesCounts()
        {
            var set = Save(ScriptableObject.CreateInstance<Moveset>(), "Set");
            var heir = Save(ScriptableObject.CreateInstance<Moveset>(), "Heir");
            set.moves.Add(new Move { name = "Around", does = new WalkAroundTask() });
            set.situations.Add(Asks("In front", "Around"));
            heir.basedOn = set;
            set.Changed();
            var user = Save(ScriptableObject.CreateInstance<CatalogSample>(), "User");
            (user.count, user.any) = (7, heir);

            Assert.That(Users(), Is.EqualTo("User"));
            heir.off.Add("In front");
            heir.Changed();
            Assert.That(Users(), Is.EqualTo(""), "switched off");
            heir.off.Clear();
            set.situations[0].bands[0].choices[0].weight = 0f;
            set.Changed();
            Assert.That(Users(), Is.EqualTo(""), "never chosen");

            string Users()
            {
                var uses = new PartUses();
                uses.Begin(new DataCatalog[] { new SampleCatalog() }, labels.labels);
                while (uses.IsWorking) uses.Step(1000);
                foreach (var use in uses.Of(labels.labels[0])) Assert.That(use.At.Single().ToString(), Is.EqualTo("Heir › Around"));
                return string.Join(", ", uses.Of(labels.labels[0]).Select(u => u.Name));
            }
        }

        [Test] public void AnotherEntryIsABorder()
        {
            var montage = Save(ScriptableObject.CreateInstance<MontageAsset>(), "Montage");
            montage.sections = new[] { new MontageSection { name = "Fast", rate = 2f } };
            CatalogSample a = Save(ScriptableObject.CreateInstance<CatalogSample>(), "A"), b = Save(ScriptableObject.CreateInstance<CatalogSample>(), "B");
            (a.count, b.count, a.next, b.any) = (7, 7, b, montage);
            var uses = new PartUses();
            uses.Begin(new DataCatalog[] { new SampleCatalog() }, labels.labels);
            while (uses.IsWorking) uses.Step(1000);
            Assert.That(uses.Of(labels.labels.Last()).Select(u => u.Name), Is.EqualTo(new[] { "B" }));
        }

        [Test] public void MistakesAreTold()
        {
            Assert.That(Problems(), Is.Empty);
            labels.labels.Add(new PartLabel { number = "MV_01", title = "Twice", matches = { Match(typeof(BackOffTask)) } });
            Assert.That(Problems().Single(), Does.Contain("same number"));
            labels.labels[^1].number = "XX_1";
            Assert.That(Problems().Single(), Does.Contain("no group"));
            labels.labels[^1].number = "MV";
            Assert.That(Problems().Single(), Does.Contain("letters, _ and digits"));
            labels.labels[^1] = new PartLabel { number = "MV_04", matches = { new PartMatch { type = "Gone.Away" } } };
            Assert.That(Problems().Single(), Does.Contain("no class Gone.Away"));
            labels.labels[^1].matches[0] = Match(typeof(Situation), "gone");
            Assert.That(Problems().Single(), Does.Contain("no value gone"));
        }

        [Test] public void AClassWithoutANumberIsTold()
        {
            labels.kinds.Add(typeof(IMoveTask).FullName);
            var told = Problems();
            Assert.That(told.Any(p => p.StartsWith("BackOffTask")) && !told.Any(p => p.StartsWith("WalkAroundTask")), string.Join("\n", told));
            labels.without.AddRange(told.Select(p => PartTypes.Of(typeof(IMoveTask)).First(t => t.Name == p.Split(' ')[0]).FullName));
            Assert.That(Problems(), Is.Empty);
        }

        [Test] public void TheMenuFindsByNameNumberAndExplanation()
        {
            var picker = ScriptableObject.CreateInstance<PartPicker>();
            PartChoice chosen = null;
            picker.Fill(PartPicker.For(typeof(StateTask)), c => chosen = c);
            foreach (string text in new[] { "go around", "mv_01", "keeps its dist", "WalkAroundTask" }) Assert.That(picker.Find(text).Select(c => c.Type), Is.EqualTo(new[] { typeof(WalkAroundTask) }), text);
            Assert.That(picker.Find("")[0].Type, Is.EqualTo(typeof(WalkAroundTask)), "one with a number comes first");
            Assert.That(picker.Find("nothing like it"), Is.Empty);
            var all = picker.Find("back off").Single();
            all.Not = "not now";
            picker.Choose(all);
            Assert.That(chosen, Is.Null);
            Object.DestroyImmediate(picker);
        }

        [Test] public void WithoutLabelsNamesAreThoseOfTheClasses()
        {
            PartLabels.Use();
            var choice = PartPicker.For(typeof(StateTask)).First(c => c.Type == typeof(WalkAroundTask));
            Assert.That((choice.Name, choice.Group, choice.Label), Is.EqualTo(("Walk Around", "", (PartLabel)null)));
            Assert.That(EditorUi.Badge(null), Is.Null);
        }

        [Test] public void MovesLieBelowWhatTheyAreFor()
        {
            var sorted = MoveChoices.Sorted().ToList();
            Assert.That(sorted.First(c => c.Type == typeof(WalkAroundTask)).Group, Is.EqualTo("Footwork"));
            Assert.That(sorted.First(c => c.Type == typeof(WaitTask)).Group, Is.EqualTo(""));
            Assert.That(sorted.FindIndex(c => c.Group == ""), Is.GreaterThan(sorted.FindLastIndex(c => c.Group != "")));
        }

        [Test] public void TheWindowShowsAndFilters()
        {
            var window = ScriptableObject.CreateInstance<PartsWindow>();
            try
            {
                window.Begin(new DataCatalog[] { new SampleCatalog() });
                window.Finish();
                Assert.That(window.Shown.Count, Is.EqualTo(6));
                Assert.That(window.WhoUses("MV_01"), Is.EqualTo("nobody"));
                window.Type("cooldown");
                Assert.That(window.Shown.Single().number, Is.EqualTo("VA_02"));
                PartLabels.Use();
                window.Begin(new DataCatalog[0]);
            }
            finally { Object.DestroyImmediate(window); }
        }
    }
}

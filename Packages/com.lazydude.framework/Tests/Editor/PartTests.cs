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
using UnityEngine.UIElements;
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

        class FighterCatalog : DataCatalog<CatalogSample>
        {
            protected override void Describe(CatalogPage page, CatalogSample entry) => page.Moveset("Behaviour", entry.any as Moveset);
            protected override bool Shows(CatalogSample entry) => entry.count > 0;
        }

        /// <summary>A move that only one with some count can do, and that needs more for its settings.</summary>
        [Serializable] class Heavy : StateTask, IMoveNeeds
        {
            public int more = 5;
            public string Missing(Object entry) => ((CatalogSample)entry).count >= more ? null : "needs more";
            public string MissingForAny(Object entry) => ((CatalogSample)entry).count > 1 ? null : "needs two";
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

        // Creating an asset validates the labels, which are looked for again then.
        T Save<T>(T asset, string name) where T : Object
        {
            AssetDatabase.CreateAsset(asset, $"{Folder}/{name}.asset");
            PartLabels.Use(labels);
            return asset;
        }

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

        CatalogSample Fighter(string name, int count, Moveset set)
        {
            var fighter = Save(ScriptableObject.CreateInstance<CatalogSample>(), name);
            (fighter.count, fighter.any) = (count, set);
            return fighter;
        }

        [Test] public void WhatNoneCanDoIsNotOffered()
        {
            var set = Save(ScriptableObject.CreateInstance<Moveset>(), "Set");
            var heir = Save(ScriptableObject.CreateInstance<Moveset>(), "Heir");
            heir.basedOn = set;
            heir.Changed();
            var weak = Fighter("Weak", 1, heir);
            Assert.That(Not(set), Is.EqualTo("Weak needs two"), "one who fights by a moveset that is based on it");
            var strong = Fighter("Strong", 2, set);
            Assert.That(Not(set), Is.EqualTo(""), "one that can do it is enough");
            Assert.That(Not(heir), Is.EqualTo("Weak needs two"));
            weak.any = strong.any = null;
            Assert.That(Not(set), Is.EqualTo(""), "nobody is known");
            Assert.That(PartGate.For(null)(typeof(Heavy)) + PartGate.For(weak)(typeof(Heavy)), Is.EqualTo(""), "in an asset that nothing is known about");

            string Not(Moveset of) => MovesetGate.Of(MovesetGate.Users(of, new DataCatalog[] { new FighterCatalog() }))(typeof(Heavy));
        }

        [Test] public void AValueHasItsNumber()
        {
            Assert.That(PartLabels.Of(typeof(Situation), "cooldown")?.number, Is.EqualTo("VA_02"));
            Assert.That(PartLabels.Of(typeof(MontageSection), "rate")?.number, Is.EqualTo("VA_03"));
            Assert.That(PartLabels.Of(typeof(Situation), "when"), Is.Null, "only one of its values is a part");
            Assert.That(PartLabels.Of(typeof(Situation), "chance") ?? PartLabels.Of(typeof(Move), "cooldown") ?? PartLabels.Of(null, "cooldown"), Is.Null);
        }

        [Test] public void MovesAreListedByKindAndFound()
        {
            var montage = Save(ScriptableObject.CreateInstance<MontageAsset>(), "Montage");
            montage.sections = new[] { new MontageSection { name = "Leap", notifies = new AnimNotify[] { new LaunchWindow() } } };
            var set = Save(ScriptableObject.CreateInstance<Moveset>(), "Set");
            set.moves.Add(new Move { name = "Rest", does = new WaitTask() });
            set.moves.Add(new Move { name = "Come", does = new ApproachTargetTask() });
            set.moves.Add(new Move { name = "Around", does = new WalkAroundTask(), beside = { new PlayMontageTask { montage = montage } } });
            set.situations.Add(Asks("In front", "Around"));
            set.Changed();
            Assert.That(MoveChoices.Sorted(set.AllMoves).Select(g => g.Key + ": " + string.Join(", ", g.Select(m => m.name))), Is.EqualTo(new[] { "Footwork: Around, Come", "Other Moves: Rest" }), "one with a number first");
            Assert.That(new MoveParts(set).Of(set.moves[2]).Select(f => f.ToString()), Is.EqualTo(new[] { "Montage › Leap" }), "in the asset that the move plays");

            var window = MovesetWindow.Open(set);
            try
            {
                Assert.That(window.Find(""), Is.EqualTo(new[] { "Around", "Come", "Rest" }));
                foreach (string text in new[] { "aro", "MV_01", "go around", "MV_02", "WalkAround" }) Assert.That(window.Find(text), Is.EqualTo(new[] { "Around" }), text);
                Assert.That(window.Find("nothing like it"), Is.Empty);
            }
            finally { window.Close(); }
        }

        [Test] public void APageBeginsWithWhatItIsMadeOf()
        {
            var set = Save(ScriptableObject.CreateInstance<Moveset>(), "Set");
            set.moves.Add(new Move { name = "Around", does = new WalkAroundTask() });
            set.situations.Add(Asks("In front", "Around"));
            set.situations[0].cooldown = 2f;
            set.Changed();
            var fighter = Fighter("Fighter", 1, set);
            var window = ScriptableObject.CreateInstance<CatalogWindow>();
            try
            {
                var catalog = new FighterCatalog();
                window.Show();
                window.Begin(new DataCatalog[] { catalog }, null);
                window.Select(catalog, fighter, false);
                Assert.That(Chips(), Is.Empty, "no group is meant for it");
                labels.groups[0].onPages = true;
                window.Select(catalog, fighter, false);
                Assert.That(Chips(), Is.EqualTo(new[] { "MV_01 Go Around" }));

                var card = CatalogPage.Of(catalog, fighter).Cards.OfType<MovesetCard>().Single();
                card.Build();
                var row = card.At(set, "Around");
                Assert.That(row, Is.Not.Null.And.SameAs(card.At(set, "In front")), "a move is shown where it is chosen");
                Assert.That(card.At(set, "Gone") ?? card.At(fighter, "Around"), Is.Null);
            }
            finally { window.Close(); }

            string[] Chips() => window.rootVisualElement.Query(null, "part-chip").ToList().Select(c => string.Join(" ", c.Query<Label>().ToList().Select(l => l.text))).ToArray();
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

        [Test] public void EveryPictureCanBeDrawnAtAnyMoment()
        {
            var pictures = TypeCache.GetTypesDerivedFrom<PartPictures>().Where(t => t.Assembly.GetName().Name.StartsWith("LazyDude") && !t.IsAbstract).SelectMany(t => ((PartPictures)Activator.CreateInstance(t)).All).ToList();
            Assert.That(pictures.Select(p => (p.Type, p.Field)), Is.Unique);
            foreach (var picture in pictures)
            {
                if (picture.Field != "") Assert.That(PartTypes.Field(picture.Type, picture.Field), Is.Not.Null, picture.Type.Name + "." + picture.Field);
                using var painter = new Painter2D();
                for (float time = 0f; time <= 1f; time += 0.05f) picture.Draw(new PartStage(painter, new Rect(0f, 0f, 220f, 132f)), time);
            }
        }

        // What an ability or a montage looks like is up to whoever chooses it.
        [Test] public void EveryMoveOfThePackageHasAPicture()
            => Assert.That(PartTypes.Of(typeof(StateTask)).Where(t => typeof(IMoveTask).IsAssignableFrom(t) && t.Assembly.GetName().Name.StartsWith("LazyDude") && PartPictures.Of(t) == null && t != typeof(ActivateAbilityTask) && t != typeof(PlayMontageTask)).Select(t => t.Name), Is.Empty);

        [Test] public void TheMenuShowsThePictureOfWhatIsMarked()
        {
            var picker = ScriptableObject.CreateInstance<PartPicker>();
            picker.Fill(PartPicker.For(typeof(StateTask)), _ => { });
            picker.Find("MV_01");
            Assert.That(picker.rootVisualElement.Query<PartPictureView>().ToList().Count, Is.EqualTo(2), "a small one in the row, a moving one beside it");
            Assert.That(picker.rootVisualElement.Q<Label>(className: "part-picker__title").text, Is.EqualTo("Go Around"));
            Assert.That(PartPictures.Of(labels.labels[0]), Is.SameAs(PartPictures.Of(typeof(WalkAroundTask))));
            Assert.That(PartPictures.Of(labels.labels[2]), Is.Null, "it is not built");
            Object.DestroyImmediate(picker);
            // Where nothing has a picture the menu stays as narrow as it was.
            var plain = ScriptableObject.CreateInstance<PartPicker>();
            plain.Fill(new[] { new PartChoice { Name = "Plain" } }, _ => { });
            Assert.That(plain.rootVisualElement.Q<PartPictureView>(), Is.Null);
            Object.DestroyImmediate(plain);
        }
    }
}

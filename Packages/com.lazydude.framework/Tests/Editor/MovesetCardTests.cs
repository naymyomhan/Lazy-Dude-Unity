using System.Collections;
using System.Collections.Generic;
using System.Linq;
using LazyDude.AI;
using LazyDude.AI.EditorTools;
using LazyDude.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace LazyDude.Tests
{
    /// <summary>Movesets in the Data Catalog, changed on the page and compared: DC13 to DC18 of its spec.</summary>
    public class MovesetCardTests
    {
        class Movesets : DataCatalog<Moveset>
        {
            public System.Action<CatalogPage, Moveset> describe = (page, set) => page.Moveset("Behaviour", set);
            protected override void Describe(CatalogPage page, Moveset entry) => describe(page, entry);
            protected override void DescribeAll(CatalogPage page, IReadOnlyList<Moveset> entries) => page.Answers("Answers", entries, e => e);
        }

        const string Folder = "Assets" + "/MovesetCardTest";
        readonly Movesets movesets = new Movesets();
        CatalogWindow window;
        Moveset parent, child;

        [SetUp] public void SetUp()
        {
            AssetDatabase.CreateFolder("Assets", "MovesetCardTest");
            parent = Asset<Moveset>("Parent");
            foreach (string move in new[] { "Dodge", "Parry", "Walk" }) parent.moves.Add(new Move { name = move, does = new WaitTask() });
            parent.situations.Add(Answer("Hit", 30f, "Dodge"));
            parent.situations.Add(new Situation { name = "Always", endless = true, bands = { new MoveBand { choices = { new MoveChoice { move = "Walk", weight = 1f } } } } });
            parent.Changed();
            child = Asset<Moveset>("Child");
            child.basedOn = parent;
            child.Changed();
        }

        [TearDown] public void TearDown()
        {
            if (window) window.Close();
            Undo.ClearAll();
            AssetDatabase.DeleteAsset(Folder);
        }

        static Situation Answer(string name, float chance, string move)
            => new Situation { name = name, when = SituationTrigger.Event, chance = chance, endless = true, bands = { new MoveBand { choices = { new MoveChoice { move = move, weight = 1f } } } } };

        static T Asset<T>(string name) where T : ScriptableObject
        {
            var asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, $"{Folder}/{name}.asset");
            return asset;
        }

        static string Texts(VisualElement of) => string.Join("\n", of.Query<TextElement>().ToList().Select(l => l.text));

        void Open(Object entry, bool all = false)
        {
            window = ScriptableObject.CreateInstance<CatalogWindow>();
            window.Show();
            window.Begin(new DataCatalog[] { movesets }, null);
            window.Select(movesets, entry, all);
        }

        static void Click(VisualElement on)
        {
            using var click = ClickEvent.GetPooled();
            click.target = on;
            on.SendEvent(click);
        }

        static void Press(Button button)
        {
            using var submit = NavigationSubmitEvent.GetPooled();
            submit.target = button;
            button.SendEvent(submit);
        }

        static VisualElement Entry(VisualElement of, string situation)
            => of.Query(className: "moveset__card-entry").ToList().First(e => e.Q(className: "moveset__card-name").Q<Label>().text == situation);

        static VisualElement Details(VisualElement entry) => entry.Q(className: "moveset__card-details")[0];

        [Test] public void FP11_ALaterPhaseHasACardWithWhatIsDifferentInIt()
        {
            child.situations.Add(Answer("Hit", 90f, "Parry"));
            child.Changed();
            parent.phases.Add(new FightPhase { name = "Angry", beginsWith = "Parry", moveset = child });
            parent.Changed();
            var cards = CatalogPage.Of(movesets, parent).Cards.OfType<MovesetCard>().ToList();
            Assert.That(cards.Select(c => c.Title), Is.EqualTo(new[] { "Behaviour", "Phase 2: Angry" }));
            var built = cards[1].Build();
            Assert.That(Texts(built), Does.Contain("Comes when: never by itself, begins with Parry. Only what is different from before is shown."));
            Assert.That(built.Query(className: "moveset__card-entry").ToList().Count, Is.EqualTo(1), "only the answer that it gives in its own way");
            Assert.That(MovesetGate.Users(child, new DataCatalog[] { movesets }), Is.EqualTo(new Object[] { child, parent }));
            Assert.That(CatalogPage.Of(movesets, child).Cards.OfType<MovesetCard>().Count(), Is.EqualTo(1));
        }

        [Test] public void FieldsOfAnotherAssetStandWithTheirSituation()   // DC13
        {
            var other = Asset<CatalogSample>("Other");
            movesets.describe = (page, set) => { page.Card("Other", other, "count"); page.Moveset("Behaviour", set).With("Hit", other, "power").With("Never", other, "mistake"); };
            var page = CatalogPage.Of(movesets, parent);
            var card = page.Cards.OfType<MovesetCard>().Single();
            Assert.That(card.Assets, Is.EqualTo(new Object[] { parent, other }));
            Assert.That(Entry(card.Build(), "Hit").Query<PropertyField>().ToList().Select(f => f.name), Is.EqualTo(new[] { "power" }));

            var rest = page.Cards.Last().Build().Query<PropertyField>().ToList().Select(f => f.name).ToList();
            Assert.That(rest, Does.Contain("mistake"), "It has no such situation, so the field is with the rest.");
            Assert.That(rest, Does.Not.Contain("power").And.Not.Contain("count"));
        }

        [Test] public void AFieldThatIsNotThereIsSaid()   // DC13
        {
            var other = Asset<CatalogSample>("Other");
            movesets.describe = (page, set) => page.Moveset("Behaviour", set).With("Hit", other, "powder");
            Assert.That(Texts(CatalogPage.Of(movesets, parent).Cards.OfType<MovesetCard>().Single().Build()), Does.Contain("CatalogSample has no field 'powder'."));
        }

        [UnityTest] public IEnumerator ASituationIsChangedOnThePage()   // DC14, DC15
        {
            Open(parent);
            yield return null;
            var entry = Entry(window.rootVisualElement, "Hit");
            Click(entry.Q(className: "moveset__card-name"));
            for (int i = 0; i < 100 && entry.Query<FloatField>().ToList().Count < 3; i++) yield return null;

            // A number that is typed does not take the fields away under the hands.
            var details = Details(entry);
            var data = new SerializedObject(parent);
            data.FindProperty("situations").GetArrayElementAtIndex(0).FindPropertyRelative("chance").floatValue = 55f;
            data.ApplyModifiedProperties();
            for (int i = 0; i < 5; i++) { window.Follow(); yield return null; }
            Assert.That(entry.panel, Is.Not.Null, "The line of the situation is still the same one.");
            Assert.That(Details(entry), Is.SameAs(details));

            // What its other controls do after that goes into the asset, not into something that it was before.
            FloatField Weight() => Details(Entry(window.rootVisualElement, "Hit")).Query<FloatField>().ToList().Last(f => f.tooltip.StartsWith("Its weight"));
            Undo.IncrementCurrentGroup();
            Weight().value = 7f;
            yield return null;
            Assert.That((parent.FindSituation("Hit").chance, parent.FindSituation("Hit").bands[0].choices[0].weight), Is.EqualTo((55f, 7f)));
            Undo.PerformUndo();
            yield return null;
            Assert.That(parent.FindSituation("Hit").bands[0].choices[0].weight, Is.EqualTo(1f));

            // Also after Undo, which puts other objects into the lists.
            Undo.PerformUndo();
            Assert.That(parent.FindSituation("Hit").chance, Is.EqualTo(30f));
            window.Follow();
            yield return null;
            Weight().value = 9f;
            Assert.That(parent.FindSituation("Hit").bands[0].choices[0].weight, Is.EqualTo(9f));
        }

        [UnityTest] public IEnumerator AnInheritedOneIsChangedHereOnly()   // DC15
        {
            Open(child);
            yield return null;
            var entry = Entry(window.rootVisualElement, "Hit");
            Click(entry.Q(className: "moveset__card-name"));
            Assert.That(Texts(entry), Does.Contain("It comes from Parent."));
            Press(entry.Query<Button>().ToList().First(b => b.text == "Change It Here"));
            yield return null;
            Assert.That(child.situations.Single().name, Is.EqualTo("Hit"));
            Assert.That(Texts(Entry(window.rootVisualElement, "Hit")), Does.Contain("It takes the place of the inherited one."), "It stays unfolded.");
            Assert.That(parent.situations.Count, Is.EqualTo(2));
        }

        [UnityTest] public IEnumerator AllAnswersStandBesideEachOther()   // DC16, DC17
        {
            var third = Asset<Moveset>("Third");
            third.moves.Add(new Move { name = "Parry", does = new WaitTask() });
            third.situations.Add(Answer("Shot at", 80f, "Parry"));
            third.Changed();
            MovesetEdit.Switch(child, "Hit", false);
            Open(parent, true);
            yield return null;
            VisualElement Line(string name) => window.rootVisualElement.Query(className: "catalog__entry").ToList().First(e => e.Q<Button>().text == name);
            List<VisualElement> Cells(string name) => Line(name).Query(className: "answers__cell").ToList();

            Assert.That(window.rootVisualElement.Q(className: "catalog__row--head").Query<Label>().ToList().Select(l => l.text), Is.EquivalentTo(new[] { "Name", "Hit", "Shot at" }), "What happens, not what is done next.");
            int hit = window.rootVisualElement.Q(className: "catalog__row--head").Query(className: "answers__cell").ToList().FindIndex(c => c.Q<Label>().text == "Hit");
            Assert.That((Cells("Parent")[hit].Q<FloatField>().value, Cells("Child")[hit].Q<FloatField>().value), Is.EqualTo((30f, 30f)));
            Assert.That((Cells("Parent")[hit].Q<Toggle>().value, Cells("Child")[hit].Q<Toggle>().value), Is.EqualTo((true, false)));
            Assert.That(Texts(Cells("Parent")[hit]), Does.Contain("Dodge"));
            Assert.That(Texts(Cells("Third")[hit]), Is.EqualTo("–"));

            // A change of an inherited one makes it its own; the parent and the others keep theirs.
            var other = Cells("Parent")[hit];
            Cells("Child")[hit].Q<FloatField>().value = 90f;
            yield return null;
            Assert.That(Cells("Parent")[hit], Is.SameAs(other), "Only what has changed is made anew.");
            Assert.That((parent.FindSituation("Hit").chance, child.FindSituation("Hit").chance), Is.EqualTo((30f, 90f)));
            Assert.That(child.IsOff("Hit"), Is.True, "A number does not switch it on.");
            Cells("Parent")[hit].Q<FloatField>().value = 130f;
            yield return null;
            Assert.That((parent.FindSituation("Hit").chance, child.FindSituation("Hit").chance), Is.EqualTo((100f, 90f)));
            Cells("Parent")[hit].Q<FloatField>().value = 140f;
            Assert.That(Cells("Parent")[hit].Q<FloatField>().value, Is.EqualTo(100f), "It shows what counts.");

            Press(Line("Third").Q<Button>());
            yield return null;
            Assert.That(Texts(window.rootVisualElement.Q(className: "catalog__head")), Does.Contain("Third"));
        }

        [UnityTest] public IEnumerator WithoutAPageAboutAllThereIsNoButton()   // DC18
        {
            Open(parent);
            yield return null;
            Button Compare() => window.rootVisualElement.Query<Button>().ToList().First(b => b.text == "Compare");
            Assert.That(Compare().resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
            window.Close();
            window = ScriptableObject.CreateInstance<CatalogWindow>();
            var plain = new Plain();
            window.Show();
            window.Begin(new DataCatalog[] { plain }, null);
            yield return null;
            Assert.That(Compare().resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
        }

        class Plain : DataCatalog<Moveset> { protected override void Describe(CatalogPage page, Moveset entry) => page.Card("Space", "personalSpace"); }
    }
}

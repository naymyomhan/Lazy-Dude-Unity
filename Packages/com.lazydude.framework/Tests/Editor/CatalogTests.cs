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
    /// <summary>The Data Catalog: DC1 to DC12 of its spec.</summary>
    public class CatalogTests
    {
        class Samples : DataCatalog<CatalogSample>
        {
            public System.Action<CatalogPage, CatalogSample> describe = (page, sample) => page.Card("Basics", "power");
            protected override void Describe(CatalogPage page, CatalogSample entry) => describe(page, entry);
            protected override bool Shows(CatalogSample entry) => !entry.name.StartsWith("Hidden");
        }

        class Runners : DataCatalog<StateTreeRunner>
        {
            protected override void Describe(CatalogPage page, StateTreeRunner entry) => page.Card("Tree", entry.Tree);
        }

        const string Folder = "Assets" + "/CatalogTest";
        readonly Samples samples = new Samples();
        readonly Runners runners = new Runners();
        CatalogWindow window;

        [SetUp] public void SetUp() => AssetDatabase.CreateFolder("Assets", "CatalogTest");

        [TearDown] public void TearDown()
        {
            if (window) window.Close();
            Undo.ClearAll();
            AssetDatabase.DeleteAsset(Folder);
        }

        static T Asset<T>(string name) where T : ScriptableObject
        {
            var asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, $"{Folder}/{name}.asset");
            return asset;
        }

        static StateTreeRunner Prefab(string name, StateTree tree, StateTreeRunner variantOf = null)
        {
            var holder = variantOf ? (GameObject)PrefabUtility.InstantiatePrefab(variantOf.gameObject) : new GameObject(name, typeof(StateTreeRunner));
            holder.GetComponent<StateTreeRunner>().Tree = tree;
            var saved = PrefabUtility.SaveAsPrefabAsset(holder, $"{Folder}/{name}.prefab");
            Object.DestroyImmediate(holder);
            return saved.GetComponent<StateTreeRunner>();
        }

        static void Set(Object asset, string path, float value)
        {
            var data = new SerializedObject(asset);
            data.FindProperty(path).floatValue = value;
            data.ApplyModifiedProperties();
        }

        static string Texts(VisualElement of) => string.Join("\n", of.Query<Label>().ToList().Select(l => l.text));
        static List<string> Fields(VisualElement of) => of.Query<PropertyField>().ToList().Select(f => f.name).ToList();
        CatalogPage Page(Object of) => CatalogPage.Of(samples, of);

        CatalogIndex Look(params DataCatalog[] at)
        {
            var index = new CatalogIndex();
            index.Begin(at, null, true);
            Finish(index);
            return index;
        }

        static void Finish(CatalogIndex index)
        {
            for (int i = 0; index.IsWorking && i < 1000; i++) index.Step(50);
            Assert.That(index.IsWorking, Is.False);
        }

        [Test] public void ListsAssetsAndPrefabs()   // DC1
        {
            var tree = Asset<StateTree>("Tree");
            CatalogSample b = Asset<CatalogSample>("B"), a = Asset<CatalogSampleChild>("A");
            Asset<CatalogSample>("Hidden");
            Assert.That(samples.Entries().Where(e => AssetDatabase.GetAssetPath(e).StartsWith(Folder)), Is.EqualTo(new[] { a, b }));
            var parent = Prefab("Parent", tree);
            var variant = Prefab("Variant", tree, parent);
            var bare = new GameObject("Bare");
            PrefabUtility.SaveAsPrefabAsset(bare, Folder + "/Bare.prefab");
            Object.DestroyImmediate(bare);
            Assert.That(runners.Entries().Where(e => AssetDatabase.GetAssetPath(e).StartsWith(Folder)), Is.EqualTo(new[] { parent, variant }));

            Set(a, "reach", 7f);
            AssetDatabase.SaveAssetIfDirty(a);
            Assert.That(System.IO.File.ReadAllText(Folder + "/A.asset"), Does.Contain("reach: 7"));
        }

        [Test] public void AVariantIsChangedAlone()   // DC2
        {
            StateTree one = Asset<StateTree>("One"), two = Asset<StateTree>("Two");
            var parent = Prefab("Parent", one);
            var variant = Prefab("Variant", one, parent);
            var data = new SerializedObject(variant);
            data.FindProperty("tree").objectReferenceValue = two;
            data.ApplyModifiedProperties();
            AssetDatabase.SaveAssetIfDirty(variant.gameObject);
            AssetDatabase.ImportAsset(Folder + "/Variant.prefab", ImportAssetOptions.ForceUpdate);
            Assert.That(AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/Variant.prefab").GetComponent<StateTreeRunner>().Tree, Is.EqualTo(two));
            Assert.That(parent.Tree, Is.EqualTo(one));
        }

        [Test] public void WhatNoCardNamesIsShownInTheLast()   // DC3
        {
            var sample = Asset<CatalogSample>("A");
            var next = sample.next = Asset<CatalogSample>("B");
            samples.describe = (page, s) => { page.Card("Basics", "power", "guard.angle"); page.Card("Next", s.next, "count"); page.Card("Whole", s.other); };
            var cards = Page(sample).Cards;
            Assert.That(cards.Select(c => c.Title), Is.EqualTo(new[] { "Basics", "Next", "Whole", "Everything Else (12)" }));
            Assert.That(Fields(cards[3].Build()), Is.EqualTo(new[] { "count", "guard.depth", "hits", "next", "other", "mistake", "power", "guard", "hits", "next", "other", "mistake" }));
            Assert.That(Texts(cards[2].Build()), Does.Contain("none"));

            // Another card shows all of it.
            sample.other = next;
            Assert.That(Fields(Page(sample).Cards[3].Build()), Is.EqualTo(new[] { "count", "guard.depth", "hits", "next", "other", "mistake" }));
        }

        [Test] public void MistakesOfACatalogAreShown()   // DC4
        {
            var sample = Asset<CatalogSample>("A");
            samples.describe = (page, s) => { page.Card("Basics", "power", "pwoer"); page.Table("Next", new[] { s }).Fields("nothing"); page.Card("Lost", s.next.other); };
            var described = Page(sample);
            Assert.That(described.Error, Does.StartWith("Samples could not describe it"));
            Assert.That(Texts(described.Cards[0].Build()), Does.Contain("no field 'pwoer'"));
            Assert.That(Fields(described.Cards[0].Build()), Is.EqualTo(new[] { "power" }));
            Assert.That(Texts(described.Cards[1].Build()), Does.Contain("no field 'nothing'"));
            Assert.That(described.Cards, Has.Count.EqualTo(2), "a table shows all of its assets");
        }

        [Test] public void OneRowForEachAsset()   // DC7
        {
            CatalogSample a = Asset<CatalogSample>("A"), b = Asset<CatalogSampleChild>("B");
            samples.describe = (page, s) => page.Table("Attacks", new[] { a, b, a, null }).Fields("power", "reach").Text("Double", x => $"{x.power * 2f:0.#}").Text("Broken", x => x.next.name).Button("Go", "", _ => { });
            var card = Page(a).Cards[0];
            var built = card.Build();
            Assert.That(card.Assets, Is.EqualTo(new[] { a, b }));
            Assert.That(built.Query(className: "catalog__entry").ToList(), Has.Count.EqualTo(2));
            Assert.That(Fields(built), Is.EqualTo(new[] { "power", "power", "reach" }), "only the second one has a reach");
            Assert.That(Texts(built).Split('\n').Count(t => t == "2"), Is.EqualTo(2));
            Assert.That(Texts(built).Split('\n').Count(t => t == "?"), Is.EqualTo(2));
            a.power = 5f;   // DC10
            card.Refresh(Page(a).Cards[0]);
            Assert.That(Texts(built).Split('\n'), Has.Member("10"));
        }

        [Test] public void KnowsWhoElseUsesAnAsset()   // DC8
        {
            StateTree shared = Asset<StateTree>("Shared"), own = Asset<StateTree>("Own");
            var parent = Prefab("Parent", shared);
            var twin = Prefab("Twin", shared);
            var variant = Prefab("Variant", own, parent);
            var index = Look(runners);
            Assert.That(index.UsersOf(shared, parent).Select(u => u.entry), Is.EqualTo(new[] { twin }));
            Assert.That(index.UsersOf(own, variant), Is.Empty);
        }

        [Test] public void MarksTheEntriesWithMistakes()   // DC9
        {
            CatalogSample a = Asset<CatalogSample>("A"), b = Asset<CatalogSample>("B"), c = Asset<CatalogSample>("C");
            (a.next, c.mistake) = (c, "Fix me.");
            samples.describe = (page, s) => page.Card("Next", s.next);
            var index = Look(samples);
            Assert.That(index.ProblemsOf(a).Single(), Is.EqualTo("C: Fix me."));
            Assert.That((index.ProblemsOf(b).Count, index.ProblemsOf(c).Count), Is.EqualTo((0, 1)));

            // After a change only those are checked again that show the changed asset; nobody said that B has changed.
            (b.mistake, c.mistake) = ("Not seen yet.", "");
            EditorUtility.SetDirty(c);
            index.Begin(new[] { samples }, a, false);
            Finish(index);
            Assert.That((index.ProblemsOf(a).Count, index.ProblemsOf(b).Count, index.ProblemsOf(c).Count), Is.EqualTo((0, 0, 0)));
            index.Begin(new[] { samples }, a, true);
            Finish(index);
            Assert.That(index.ProblemsOf(b).Single(), Is.EqualTo("B: Not seen yet."));
        }

        [Test] public void AnotherReferenceMakesAnotherPage()   // DC11
        {
            CatalogSample a = Asset<CatalogSample>("A"), b = Asset<CatalogSample>("B");
            samples.describe = (page, s) => page.Card("Next", s.next);
            string before = Page(a).Shape;
            a.power = 9f;
            Assert.That(Page(a).Shape, Is.EqualTo(before), "a value is a matter of its field");
            a.next = b;
            Assert.That(Page(a).Shape, Is.Not.EqualTo(before));
        }

        [Test] public void AMovesetIsACard()
        {
            var set = Asset<Moveset>("Set");
            MovesetEdit.Begin(set);
            MovesetEdit.AddSituation(set, "Behind");
            samples.describe = (page, _) => page.Moveset("Behaviour", set);
            var page = Page(Asset<CatalogSample>("A"));
            var built = page.Cards[0].Build();
            Assert.That(page.Cards[0].Assets, Is.EqualTo(new[] { set }));
            Assert.That(built.Query<Toggle>().ToList().Select(t => t.value), Is.EqualTo(new[] { true, true }));
            Assert.That(Texts(built), Does.Contain("Behind").And.Contain("0 to 2 m").And.Contain("Back Off"));
            MovesetEdit.Switch(set, "Behind", false);
            page.Cards[0].Refresh(null);
            Assert.That(built.Query<Toggle>().ToList().Select(t => t.value), Is.EqualTo(new[] { false, true }));
        }

        // In the window itself: typed, taken back and done again.
        [UnityTest] public IEnumerator AFieldChangesTheAsset()   // DC5, DC6
        {
            CatalogSample a = Asset<CatalogSample>("A"), b = Asset<CatalogSample>("B");
            samples.describe = (page, s) => { page.Card("Basics", "power"); page.Card("Next", s.next); };
            window = ScriptableObject.CreateInstance<CatalogWindow>();
            window.Show();
            window.Begin(new DataCatalog[] { samples }, a);
            var field = window.rootVisualElement.Query<PropertyField>().Where(f => f.name == "power").First();
            for (int i = 0; i < 100 && field.Q<FloatField>() == null; i++) yield return null;
            var input = field.Q<FloatField>();
            Assert.That(input, Is.Not.Null, "the field is drawn");
            int validated = a.validated;
            Undo.IncrementCurrentGroup();
            input.value = 4.25f;
            Assert.That(a.power, Is.EqualTo(4.25f));
            Assert.That(a.validated, Is.GreaterThan(validated));
            Undo.PerformUndo();
            Assert.That(a.power, Is.EqualTo(1f));
            Undo.PerformRedo();
            Assert.That(a.power, Is.EqualTo(4.25f));
            window.Follow();
            Assert.That(field.panel, Is.Not.Null, "the page is still the same");
            a.next = b;
            window.Follow();
            Assert.That(field.panel, Is.Null, "and now it is another one");
        }
    }
}

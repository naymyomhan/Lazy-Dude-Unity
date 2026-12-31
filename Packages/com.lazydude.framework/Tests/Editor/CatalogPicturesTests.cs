using System.Collections.Generic;
using System.Linq;
using LazyDude.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace LazyDude.Tests
{
    /// <summary>The pictures of the Data Catalog: the map of files, the bars, the strips of attacks.</summary>
    public class CatalogPicturesTests
    {
        class Samples : DataCatalog<CatalogSample>
        {
            protected override void Describe(CatalogPage page, CatalogSample entry) => page.Card("Basics", "power");
            protected override bool Shows(CatalogSample entry) => entry.name.StartsWith("Pic");
            protected override void Measure(CatalogMeasures measures, CatalogSample entry) { measures.Bar("Power", entry.power, " W"); measures.Bar("Count", entry.count); }
        }

        const string Folder = "Assets" + "/PicturesTest";
        readonly Samples samples = new Samples();
        CatalogWindow window;

        [SetUp] public void SetUp() => AssetDatabase.CreateFolder("Assets", "PicturesTest");

        [TearDown] public void TearDown()
        {
            if (window) window.Close();
            AssetDatabase.DeleteAsset(Folder);
        }

        static CatalogSample Asset(string name, CatalogSample next = null, params Object[] many)
        {
            var asset = ScriptableObject.CreateInstance<CatalogSample>();
            (asset.next, asset.many) = (next, many.ToList());
            AssetDatabase.CreateAsset(asset, $"{Folder}/{name}.asset");
            return asset;
        }

        static Material Look(string name)
        {
            var look = new Material(Shader.Find("Hidden/InternalErrorShader"));
            AssetDatabase.CreateAsset(look, $"{Folder}/{name}.mat");
            return look;
        }

        static IEnumerable<CatalogFiles.Node> All(CatalogFiles.Node node) => node.below.SelectMany(All).Prepend(node);
        CatalogFiles Files(Object of, bool all = true) => new CatalogFiles(new CatalogGraph(new[] { samples }), samples, of, all);

        [Test] public void TheMapHasEveryFileOnceWithItsUsers()   // VW5
        {
            Material red = Look("Red"), blue = Look("Blue"), green = Look("Green");
            var part = Asset("Part", null, red, blue);
            CatalogSample a = Asset("Pic A", part, green), b = Asset("Pic B", part, a);
            var map = Files(a);
            Assert.That(All(map.Root).SelectMany(n => n.files).Select(f => f.asset), Is.EquivalentTo(new Object[] { a, part, red, blue, green }));
            var shared = All(map.Root).First(n => n.files.Exists(f => f.asset == part));
            Assert.That(shared.files[0].others, Is.EqualTo(new[] { "Pic B" }));
            Assert.That(shared.below.Single().files.Select(f => f.asset), Is.EquivalentTo(new[] { red, blue }), "two of a kind are together");
            Assert.That(shared.below.Single().purpose.Name, Is.EqualTo("Material"));
            Assert.That(All(map.Root).First(n => n.files.Exists(f => f.asset == green)).files[0].others, Is.Empty);
            // Another entry is a border and has its page.
            var other = All(Files(b).Root).First(n => n.files.Exists(f => f.asset == a));
            Assert.That(other.page?.entry, Is.EqualTo(a));
            Assert.That(other.below, Is.Empty);
        }

        [Test] public void WhatMostUseIsOnlyCounted()
        {
            Material look = Look("Look"), own = Look("Own");
            var part = Asset("Part", null, look);
            var a = Asset("Pic A", part, own);
            Asset("Pic B", part);
            Asset("Pic C");
            var map = Files(a, false);
            Assert.That(map.Common, Is.EqualTo(2));
            Assert.That(All(map.Root).SelectMany(n => n.files).Select(f => f.asset), Is.EquivalentTo(new Object[] { a, own }));
            Assert.That(All(Files(a).Root).SelectMany(n => n.files).Count(), Is.EqualTo(4));
        }

        [Test] public void WhatWasDeletedSinceIsLeftOut()
        {
            Material look = Look("Look"), gone = Look("Gone");
            CatalogSample a = Asset("Pic A", null, look, gone), b = Asset("Pic B", null, look);
            var graph = new CatalogGraph(new[] { samples });
            AssetDatabase.DeleteAsset(AssetDatabase.GetAssetPath(b));
            AssetDatabase.DeleteAsset(AssetDatabase.GetAssetPath(gone));
            Assert.That(new CatalogFiles(graph, samples, a, true).Root.below.Single().files.Single().others, Is.Empty);
        }

        [Test] public void InStepsItIsTheSame()
        {
            var part = Asset("Part");
            var a = Asset("Pic A", part);
            var steps = CatalogGraph.InSteps(new[] { samples }).ToList();
            Assert.That(steps.Count(s => s != null), Is.EqualTo(1));
            Assert.That(steps[^1].From(a), Is.EqualTo(new CatalogGraph(new[] { samples }).From(a)));
            Assert.That(steps[^1].UsersOf(part, null).Single().entry, Is.EqualTo(a));
        }

        [Test] public void TheBarsFollowTheData()   // VW6
        {
            CatalogSample a = Asset("Pic A"), b = Asset("Pic B");
            (a.power, b.power) = (5f, 20f);
            var card = new GlanceCard(samples, new Object[] { a }, false, b, null, null);
            var built = card.Build();
            float[] Widths() => built.Query(className: "glance__fill").ToList().Select(f => f.style.width.value.value).ToArray();
            string[] Numbers() => built.Query<Label>(className: "glance__number").ToList().Select(l => l.text).ToArray();
            Assert.That(Widths(), Is.EqualTo(new[] { 25f, 0f, 100f, 0f }));
            Assert.That(Numbers(), Is.EqualTo(new[] { "5 W", "0", "20 W", "0" }));
            a.power = 40f;
            card.Follow();
            Assert.That(Widths(), Is.EqualTo(new[] { 100f, 0f, 50f, 0f }));
            Assert.That(Numbers()[0], Is.EqualTo("40 W"));
        }

        [Test] public void TheWindowShowsThem()
        {
            var a = Asset("Pic A", Asset("Part"));
            Asset("Pic B");
            window = ScriptableObject.CreateInstance<CatalogWindow>();
            window.Show();
            window.Begin(new DataCatalog[] { samples }, a);
            string Texts() => string.Join("\n", window.rootVisualElement.Query<Label>().ToList().Select(l => l.text));
            Assert.That(Texts(), Does.Contain("At a Glance").And.Contain("Its Files").And.Contain("Looking through"));
            var index = (CatalogIndex)typeof(CatalogWindow).GetField("index", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(window);
            for (int i = 0; index.IsWorking && i < 1000; i++) index.Step(50);
            window.Select(samples, a);
            Assert.That(Texts(), Does.Contain("only its own").And.Contain("Part"));
        }

        [Test] public void EveryKindOfThePackageSaysWhatItIsFor()
            => Assert.That(TypeCache.GetTypesWithAttribute<CreateAssetMenuAttribute>().Where(t => t.Assembly.GetName().Name.StartsWith("LazyDude") && !t.Assembly.GetName().Name.Contains("Test") && DataPurposeAttribute.Of(t) == null), Is.Empty);
    }
}

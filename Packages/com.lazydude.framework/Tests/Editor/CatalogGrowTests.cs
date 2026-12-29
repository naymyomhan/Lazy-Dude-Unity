using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LazyDude.AI;
using LazyDude.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace LazyDude.Tests
{
    /// <summary>New entries of the Data Catalog, and deleting old ones: DC19 to DC32 of its spec.</summary>
    public class CatalogGrowTests
    {
        // Only what a test has made itself: the project may have other samples.
        class Samples : DataCatalog<CatalogSample>
        {
            protected override void Describe(CatalogPage page, CatalogSample entry) => page.Card("Basics", "power");
            protected override bool Shows(CatalogSample entry) => entry.name.StartsWith("Item");
        }

        class Runners : DataCatalog<StateTreeRunner>
        {
            protected override void Describe(CatalogPage page, StateTreeRunner entry) => page.Card("Tree", entry.Tree);
        }

        class One : Samples { public override bool Grows => false; }

        const string Folder = "Assets" + "/CatalogGrowTest";
        readonly DataCatalog[] lists = { new Samples(), new Runners() };
        readonly List<EditorWindow> windows = new List<EditorWindow>();

        [SetUp] public void SetUp()
        {
            AssetDatabase.CreateFolder("Assets", "CatalogGrowTest");
            // A test must not fill the trash of whoever runs it.
            CatalogRemoval.toTrash = AssetDatabase.DeleteAssets;
        }

        [TearDown] public void TearDown()
        {
            foreach (var window in windows.Concat(Resources.FindObjectsOfTypeAll<CatalogNewWindow>()).Concat(Resources.FindObjectsOfTypeAll<CatalogRemovalWindow>()).Where(w => w).ToList()) window.Close();
            CatalogTwins.copyFile = AssetDatabase.CopyAsset;
            CatalogRemoval.toTrash = AssetDatabase.MoveAssetsToTrash;
            Undo.ClearAll();
            AssetDatabase.DeleteAsset(Folder);
        }

        #region Making what is tested
        static T Asset<T>(string path, Action<T> with = null) where T : ScriptableObject
        {
            var asset = ScriptableObject.CreateInstance<T>();
            with?.Invoke(asset);
            Put(asset, path + ".asset");
            return asset;
        }

        static Material Paint(string path)
        {
            var paint = new Material(Shader.Find("Hidden/InternalErrorShader"));
            Put(paint, path + ".mat");
            return paint;
        }

        static void Put(Object asset, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName($"{Folder}/{path}"));
            AssetDatabase.Refresh();
            AssetDatabase.CreateAsset(asset, $"{Folder}/{path}");
        }

        static GameObject Prefab(string name, StateTree tree, GameObject variantOf = null)
        {
            var holder = variantOf ? (GameObject)PrefabUtility.InstantiatePrefab(variantOf) : new GameObject(name, typeof(StateTreeRunner));
            if (!variantOf) new GameObject("Child", typeof(BoxCollider)).transform.SetParent(holder.transform);
            holder.GetComponent<StateTreeRunner>().Tree = tree;
            var saved = PrefabUtility.SaveAsPrefabAsset(holder, $"{Folder}/{name}.prefab");
            Object.DestroyImmediate(holder);
            return saved;
        }

        CatalogCopy Like(Object entry, string name = null)
        {
            AssetDatabase.SaveAssets();
            return new CatalogCopy(new CatalogGraph(lists), CatalogGraph.Main(entry)).With(name);
        }

        CatalogRemoval Without(Object entry) => new CatalogRemoval(new CatalogGraph(lists), CatalogGraph.Main(entry));

        static T At<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>($"{Folder}/{path}");
        static string Copied(CatalogCopy copy) => string.Join(" ", copy.Parts.Where(p => p.On).Select(p => p.Name));
        static StateTree TreeOf(GameObject prefab) => prefab.GetComponent<StateTreeRunner>().Tree;
        static Dictionary<string, string> Saved() => Directory.GetFiles(Folder, "*", SearchOption.AllDirectories).ToDictionary(f => f.Replace('\\', '/'), File.ReadAllText);
        #endregion

        #region New
        [Test] public void AVariantBecomesASibling()   // DC19, DC23
        {
            StateTree shared = Asset<StateTree>("Tree_Base"), own = Asset<StateTree>("Tree_Guard");
            var parent = Prefab("Unit_Base", shared);
            var guard = Prefab("Unit_Guard", own, parent);
            var copy = Like(guard, "Unit_Captain");
            Assert.That(copy.Prefab, Does.Contain("variant of Unit_Base, like Unit_Guard"));
            var captain = (GameObject)copy.Make();
            Assert.That((captain.name, PrefabUtility.GetCorrespondingObjectFromSource(captain)), Is.EqualTo(("Unit_Captain", parent)));
            Assert.That(TreeOf(captain), Is.EqualTo(At<StateTree>("Tree_Captain.asset")).And.Not.Null);
            Assert.That((TreeOf(guard), TreeOf(parent)), Is.EqualTo((own, shared)));
            Assert.That(lists[1].Entries().Select(e => e.name), Does.Contain("Unit_Captain"));

            // What was written into the file is there, not only in the memory.
            Assert.That(File.ReadAllText(Folder + "/Unit_Captain.prefab"), Does.Contain(AssetDatabase.AssetPathToGUID(Folder + "/Tree_Captain.asset")).And.Not.Contain(AssetDatabase.AssetPathToGUID(Folder + "/Tree_Guard.asset")));
            captain.GetComponentInChildren<BoxCollider>().size = Vector3.one * 7f;
            Assert.That(guard.GetComponentInChildren<BoxCollider>().size.x, Is.EqualTo(1f));
            guard.GetComponentInChildren<BoxCollider>().center = Vector3.one;
            Assert.That(captain.GetComponentInChildren<BoxCollider>().center.x, Is.Zero);
        }

        [Test] public void ABaseGetsAVariant()   // DC20
        {
            var parent = Prefab("Unit_Base", Asset<StateTree>("Tree_Base"));
            var alone = Prefab("Lone", Asset<StateTree>("Tree_Lone"));
            Prefab("Unit_Guard", Asset<StateTree>("Tree_Guard"), parent);
            var copy = Like(parent, "Unit_Captain");
            Assert.That(copy.Prefab, Does.Contain("variant of Unit_Base, as others"));
            var captain = (GameObject)copy.Make();
            Assert.That(PrefabUtility.GetCorrespondingObjectFromSource(captain), Is.EqualTo(parent));
            Assert.That((TreeOf(captain).name, TreeOf(parent).name), Is.EqualTo(("Tree_Captain", "Tree_Base")));

            copy = Like(alone, "Wolf");
            Assert.That(copy.Prefab, Does.Contain("of its own"));
            var wolf = (GameObject)copy.Make();
            Assert.That(PrefabUtility.GetPrefabAssetType(wolf), Is.EqualTo(PrefabAssetType.Regular));
            Assert.That(TreeOf(wolf).name, Is.EqualTo("Tree_Wolf"));
        }

        [Test] public void AnAssetCanBeginEmpty()   // DC20
        {
            var item = Asset<CatalogSampleChild>("Item_Axe", a => (a.power, a.reach) = (4f, 9f));
            var twin = (CatalogSampleChild)Like(item, "Item_Bow").Make();
            Assert.That((twin.name, twin.power, twin.reach), Is.EqualTo(("Item_Bow", 4f, 9f)));
            var empty = (CatalogSampleChild)new CatalogCopy(typeof(CatalogSampleChild), Folder).With("Item_Cup").Make();
            Assert.That((AssetDatabase.GetAssetPath(empty), empty.power, empty.reach), Is.EqualTo((Folder + "/Item_Cup.asset", 1f, 3f)));
        }

        [Test] public void OnlyWhatNobodyElseUsesIsCopied()   // DC21
        {
            StateTree old = Asset<StateTree>("Tree_Old"), own = Asset<StateTree>("Tree_Guard");
            var picture = new Texture2D(2, 2);
            Put(picture, "Picture.asset");
            var paint = Paint("Paint_Axe");
            var part = Asset<CatalogSample>("Part_Axe", p => p.look = paint);
            var common = Asset<CatalogSample>("Common");
            var other = Asset<CatalogSample>("Item_Bow", i => i.other = common);
            var mainItem = Asset<CatalogSample>("Item_Axe", i => (i.next, i.other, i.picture, i.any) = (part, common, picture, other));
            var copy = Like(mainItem, "Item_Pike");
            Assert.That(copy.Parts.Select(p => (p.Asset.name, p.On, p.Depth, p.IsEntry, string.Join(" ", p.Users))), Is.EquivalentTo(new[]
            {
                ("Part_Axe", true, 0, false, ""), ("Paint_Axe", true, 1, false, ""), ("Common", false, 0, false, "Item_Bow"), ("Item_Bow", false, 0, true, "")
            }));

            // The variant does not use the tree of its base any more, though its file names the base.
            var guard = Prefab("Unit_Guard", own, Prefab("Unit_Base", old));
            Assert.That(Like(guard).Parts.Select(p => p.Asset.name), Is.EqualTo(new[] { "Tree_Guard" }));
        }

        [Test] public void TheCopiesReferToEachOther()   // DC22
        {
            var deep = Asset<CatalogSample>("Deep_Axe");
            var inner = ScriptableObject.CreateInstance<CatalogSample>();
            inner.name = "Inner";
            var part = Asset<CatalogSample>("Part_Axe", p => p.many.AddRange(new Object[] { deep, null, deep }));
            AssetDatabase.AddObjectToAsset(inner, part);
            inner.next = deep;
            var common = Asset<CatalogSample>("Common");
            var item = Asset<CatalogSample>("Item_Axe", i =>
            {
                (i.next, i.any, i.other) = (part, inner, common);
                i.choice = new CatalogSample.Choice { what = deep };
                i.choice.again = i.choice;   // one that names itself must not be walked through for ever
            });
            part.other = item;
            EditorUtility.SetDirty(part);
            Asset<CatalogSample>("Item_Bow", i => i.next = common);
            AssetDatabase.SaveAssets();
            var saved = Saved();
            var pike = (CatalogSample)Like(item, "Item_Pike").Make();
            CatalogSample newPart = At<CatalogSample>("Part_Pike.asset"), newDeep = At<CatalogSample>("Deep_Pike.asset");
            Assert.That((pike.next, pike.other, pike.choice.what, pike.choice.again), Is.EqualTo((newPart, common, (Object)newDeep, pike.choice)));
            Assert.That((AssetDatabase.GetAssetPath(pike.any), pike.any.name, ((CatalogSample)pike.any).next), Is.EqualTo((Folder + "/Part_Pike.asset", "Inner", newDeep)));
            Assert.That(newPart.many, Is.EqualTo(new Object[] { newDeep, null, newDeep }));
            Assert.That(newPart.other, Is.EqualTo(pike), "also back to the entry itself");
            AssetDatabase.SaveAssets();
            var now = Saved();
            foreach (var (file, text) in saved) Assert.That(now[file], Is.EqualTo(text), file);
            Assert.That(now.Where(f => !saved.ContainsKey(f.Key) && f.Key.EndsWith(".asset")).Any(f => new[] { "Part_Axe", "Deep_Axe", "Item_Axe" }.Any(n => f.Value.Contains(AssetDatabase.AssetPathToGUID($"{Folder}/{n}.asset")))), Is.False);
        }

        [Test] public void TurningOneTakesItsWayAlong()   // DC24
        {
            CatalogSample end = Asset<CatalogSample>("End"), middle = Asset<CatalogSample>("Middle", m => m.next = end);
            var item = Asset<CatalogSample>("Item_Axe", i => i.next = middle);
            var twin = Asset<CatalogSample>("Item_Bow", i => i.next = middle);
            var copy = Like(item, "Item_Pike");
            CatalogCopy.Part Of(Object asset) => copy.Parts.Single(p => p.Asset == asset);
            Assert.That((Of(middle).On, Of(end).On, copy.Count), Is.EqualTo((false, false, 1)));
            copy.Turn(Of(end), true);
            Assert.That((Of(middle).On, Of(end).On), Is.EqualTo((true, true)));
            copy.Turn(Of(middle), false);
            Assert.That((Of(middle).On, Of(end).On), Is.EqualTo((false, false)));

            // Something else still leads to it.
            item.any = end;
            copy = Like(item, "Item_Pike");
            copy.Turn(Of(end), true);
            Assert.That(Of(middle).On, Is.False);
            copy.Turn(Of(middle), true);
            copy.Turn(Of(middle), false);
            Assert.That(Of(end).On, Is.True);
            copy.Make();
            Assert.That(twin.next, Is.EqualTo(middle));
        }

        [TestCase("Enemy_Guard", "Enemy_Captain", "Moves_Guard", "Moves_Captain")]
        [TestCase("Enemy_Guard", "Enemy_Captain", "Thrust", "Thrust_Captain")]
        [TestCase("Enemy_Guard", "Enemy_Captain", "Guarded Thrust", "Guarded Thrust Captain")]
        [TestCase("Enemy_01", "Enemy_Wolf", "Moves_Enemy_01", "Moves_Enemy_Wolf")]
        [TestCase("Enemy_Fast", "Enemy_Fast_2", "Moves_Fast", "Moves_Fast_2")]
        [TestCase("Rat", "Bat", "PirateRatRide", "PirateBatRide")]
        [TestCase("Rat", "Bat", "Pirate", "Pirate_Bat")]
        [TestCase("Iron Guard", "Old Guard", "Iron Guard Look", "Old Guard Look")]
        [TestCase("စစ်သား", "ခေါင်းဆောင်", "Moves_စစ်သား", "Moves_ခေါင်းဆောင်")]
        [TestCase("Enemy_Guard", "Enemy", "Moves_Guard", "Moves_Guard_Enemy")]
        public void NamesFollowThatOfTheEntry(string from, string to, string name, string expected) => Assert.That(new CatalogNames(from, to).File(name), Is.EqualTo(expected));   // DC25

        [Test] public void FilesNeverReplaceOthers()   // DC25
        {
            var part = Asset<CatalogSample>("Axe/Parts/Part_Axe");
            var item = Asset<CatalogSample>("Axe/Item_Axe", i => i.next = part);
            var there = Asset<CatalogSample>("Pike/Parts/Part_Pike");
            var copy = Like(item);
            Assert.That(copy.Problem, Does.Contain("already"), "the name of the other one is taken");
            copy.Name = "Item_Pike";
            Assert.That((copy.Problem, copy.ProblemOf(copy.Parts.Single()), copy.IsRight), Is.EqualTo(((string)null, "There is one with that name already.", false)));
            Assert.Throws<InvalidOperationException>(() => copy.Make());
            copy.Rename(copy.Parts.Single(), "Item_Pike");
            copy.Parts.Single().Folder = copy.Folder;
            Assert.That(copy.ProblemOf(copy.Parts.Single()), Does.Contain("Two of them"));
            foreach (string bad in new[] { "", " ", "a/b", "a\\b", "a:b", ".hidden", "end.", "end ", "off~" })
            {
                copy.Name = bad;
                Assert.That(copy.Problem, Is.Not.Null, bad);
            }
            copy.Name = "Item_Pike";
            copy.Rename(copy.Parts.Single(), "Blade");
            copy.Make();
            Assert.That(At<CatalogSample>("Pike/Item_Pike.asset").next, Is.EqualTo(At<CatalogSample>("Pike/Parts/Blade.asset")).And.Not.Null);
            Assert.That(At<CatalogSample>("Pike/Parts/Part_Pike.asset"), Is.EqualTo(there));
        }

        [Test] public void WhatIsNotSavedYetIsCopiedToo()   // DC26
        {
            var part = Asset<CatalogSample>("Part_Axe");
            var item = Asset<CatalogSample>("Item_Axe", i => i.next = part);
            var copy = Like(item, "Item_Pike");
            (item.power, part.power) = (5f, 6f);
            EditorUtility.SetDirty(item);
            EditorUtility.SetDirty(part);
            var pike = (CatalogSample)copy.Make();
            Assert.That((pike.power, pike.next.power), Is.EqualTo((5f, 6f)));
        }

        [Test] public void AllOrNothing()   // DC27
        {
            var part = Asset<CatalogSample>("Axe/Part_Axe");
            var item = Asset<CatalogSample>("Axe/Item_Axe", i => i.next = part);
            var copy = Like(item, "Item_Pike");
            var before = Saved();
            CatalogTwins.copyFile = (from, to) => !to.Contains("Part_") && AssetDatabase.CopyAsset(from, to);
            Assert.That(() => copy.Make(), Throws.InstanceOf<IOException>().With.Message.Contains("Part_Pike"));
            Assert.That(Saved(), Is.EqualTo(before));
            Assert.That(AssetDatabase.IsValidFolder(Folder + "/Pike"), Is.False);
            CatalogTwins.copyFile = AssetDatabase.CopyAsset;
            Assert.That(copy.Make(), Is.Not.Null, "and then it can be made after all");
        }
        #endregion

        #region Delete
        [Test] public void WhatIsUsedIsNotDeleted()   // DC28
        {
            var parent = Prefab("Unit_Base", Asset<StateTree>("Tree_Base"));
            Prefab("Unit_Guard", Asset<StateTree>("Tree_Guard"), parent);
            var removal = Without(parent);
            Assert.That(removal.Users, Is.EqualTo(new[] { (Folder + "/Unit_Guard.prefab", "is a variant of it") }));
            Assert.Throws<InvalidOperationException>(() => removal.Do());

            var lone = Prefab("Lone", null);
            var scene = SceneManager.GetActiveScene();
            var placed = (GameObject)PrefabUtility.InstantiatePrefab(lone);
            EditorSceneManager.MarkSceneDirty(scene);
            try { Assert.That(Without(lone).Users.Single().how, Is.EqualTo("it is in there"), "also before the scene is saved"); }
            finally { Object.DestroyImmediate(placed); }
            Assert.That(Without(lone).Users, Is.Empty);
        }

        [Test] public void ASceneThatIsSavedCounts()   // DC28
        {
            var lone = Prefab("Lone", null);
            var open = EditorSceneManager.GetSceneManagerSetup();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            try
            {
                var placed = (GameObject)PrefabUtility.InstantiatePrefab(lone, scene);
                EditorSceneManager.SaveScene(scene, Folder + "/Place.unity");
                Assert.That(Without(lone).Users, Is.EqualTo(new[] { (Folder + "/Place.unity", "it is in there") }));
                Object.DestroyImmediate(placed);
                EditorSceneManager.MarkSceneDirty(scene);
                Assert.That(Without(lone).Users.Single().how, Does.Contain("save it"));
                EditorSceneManager.SaveScene(scene);
                Assert.That(Without(lone).Users, Is.Empty);
            }
            finally
            {
                if (open.Length > 0 && open.All(s => s.path != "")) EditorSceneManager.RestoreSceneManagerSetup(open);
                else EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            }
        }

        [Test] public void ItsFilesGoWithIt()   // DC29
        {
            var common = Asset<CatalogSample>("Common");
            var deep = Asset<CatalogSample>("Axe/Deep_Axe");
            var part = Asset<CatalogSample>("Axe/Part_Axe", p => p.next = deep);
            var item = Asset<CatalogSample>("Axe/Item_Axe", i => (i.next, i.other) = (part, common));
            (deep.other, part.any) = (part, item);   // a ring, and one that names the entry
            EditorUtility.SetDirty(deep);
            EditorUtility.SetDirty(part);
            var bow = Asset<CatalogSample>("Item_Bow", i => i.next = common);
            AssetDatabase.SaveAssets();
            var removal = Without(item);
            Assert.That(removal.Users, Is.Empty);
            Assert.That(removal.Files.Select(Path.GetFileNameWithoutExtension), Is.EquivalentTo(new[] { "Item_Axe", "Part_Axe", "Deep_Axe" }));
            Assert.That(removal.Parts.Single(p => p.Asset == common).KeptBy, Is.EqualTo(new[] { Folder + "/Item_Bow.asset" }));
            Assert.That(removal.Do(), Is.Empty);
            Assert.That(AssetDatabase.IsValidFolder(Folder + "/Axe"), Is.False, "its folder is empty then");
            Assert.That(bow.next, Is.EqualTo(common).And.Not.Null);
            Assert.That(DataValidation.Assets().Where(p => p.StartsWith(Folder)).SelectMany(DataValidation.CheckAsset), Is.Empty);
        }

        [Test] public void WhatAnotherFileNamesStays()   // DC30
        {
            var deep = Asset<CatalogSample>("Deep");
            var part = Asset<CatalogSample>("Part", p => p.next = deep);
            var item = Asset<CatalogSample>("Item_Axe", i => i.next = part);
            var nobody = Asset<CatalogSample>("Leftover");   // in no list
            AssetDatabase.SaveAssets();
            nobody.any = part;
            EditorUtility.SetDirty(nobody);
            var removal = Without(item);
            Assert.That(removal.Files, Is.EqualTo(new[] { Folder + "/Item_Axe.asset" }), "also when that is not saved yet, and what it names stays with it");
            Assert.That(removal.Parts.Select(p => p.KeptBy.Single()), Is.EqualTo(new[] { Folder + "/Leftover.asset", Folder + "/Part.asset" }));
            Assert.That(removal.Parts.Any(p => p.IsFree), Is.False, "there is nothing to choose");

            nobody.any = null;
            AssetDatabase.SaveAssets();
            removal = Without(item);
            Assert.That(removal.Files.Length, Is.EqualTo(3));
            removal.Turn(removal.Parts[0], false);
            Assert.That((removal.Files.Length, removal.Parts.All(p => p.IsFree)), Is.EqualTo((1, true)));
            removal.Turn(removal.Parts[0], true);
            Assert.That(removal.Files.Length, Is.EqualTo(3));
        }
        #endregion

        #region The windows
        [UnityTest] public IEnumerator MadeAndDeletedInTheWindow()   // DC19, DC29, DC31, DC40
        {
            var part = Asset<CatalogSample>("Part_Axe");
            var common = Asset<CatalogSample>("Common");
            var item = Asset<CatalogSample>("Item_Axe", i => (i.next, i.other) = (part, common));
            Asset<CatalogSample>("Item_Bow", i => i.next = common);
            AssetDatabase.SaveAssets();
            var window = ScriptableObject.CreateInstance<CatalogWindow>();
            windows.Add(window);
            window.Show();
            window.Begin(lists, item);
            Click(window, "New…");
            yield return null;
            var form = Resources.FindObjectsOfTypeAll<CatalogNewWindow>().Single();
            Assert.That(Button(form, "Create").enabledSelf, Is.False, "that name is taken");
            form.rootVisualElement.Query<TextField>().ToList().Single(f => f.label == "Name").value = "Item_Pike";
            Assert.That(Button(form, "Create").text, Is.EqualTo("Create 2 Files"));
            Assert.That(form.rootVisualElement.Query<Foldout>().ToList().Single().text, Does.Contain("(1)"));
            Assert.That(form.rootVisualElement.Query<TextField>().ToList().Select(f => f.value), Does.Contain("Part_Pike"));
            Click(form, "Create");
            Assert.That(form == null);
            yield return null;
            Assert.That(Title(window), Is.EqualTo("Item_Pike"));

            Click(window, "Delete…");
            yield return null;
            var removal = Resources.FindObjectsOfTypeAll<CatalogRemovalWindow>().Single();
            Click(removal, "Move 2 Files");
            Assert.That(removal == null);
            Assert.That((At<CatalogSample>("Item_Pike.asset") == null, At<CatalogSample>("Part_Pike.asset") == null, At<CatalogSample>("Part_Axe.asset") == part), Is.EqualTo((true, true, true)));

            window.Begin(new DataCatalog[] { new One() }, item);
            Assert.That(Button(window, "New…").style.display.value, Is.EqualTo(DisplayStyle.None));
            Assert.That(Button(window, "Delete…"), Is.Null);
        }

        static Button Button(EditorWindow of, string text) => of.rootVisualElement.Query<Button>().ToList().FirstOrDefault(b => b.text.StartsWith(text));
        static string Title(EditorWindow of) => of.rootVisualElement.Q<Label>(className: "catalog__title").text;

        static void Click(EditorWindow of, string text)
        {
            var button = Button(of, text);
            Assert.That(button, Is.Not.Null, text);
            using var submit = NavigationSubmitEvent.GetPooled();
            submit.target = button;
            button.SendEvent(submit);
        }
        #endregion

        [Test, Timeout(120000)] public void AHundredEntriesDoNotMakeItSlow()   // DC32
        {
            AssetDatabase.StartAssetEditing();
            try
            {
                for (int i = 0; i < 100; i++)
                {
                    var item = ScriptableObject.CreateInstance<CatalogSample>();
                    for (int k = 0; k < 10; k++)
                    {
                        var part = ScriptableObject.CreateInstance<CatalogSample>();
                        AssetDatabase.CreateAsset(part, $"{Folder}/Part_{i}_{k}.asset");
                        item.many.Add(part);
                    }
                    AssetDatabase.CreateAsset(item, $"{Folder}/Item_{i}.asset");
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
            var first = AssetDatabase.LoadAssetAtPath<CatalogSample>(Folder + "/Item_7.asset");
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var copy = new CatalogCopy(new CatalogGraph(lists), first);
            long made = watch.ElapsedMilliseconds;
            Assert.That(copy.Count, Is.EqualTo(11));
            watch.Restart();
            Assert.That(Without(first).Files.Length, Is.EqualTo(11));
            Debug.Log($"DC32: New {made} ms, Delete {watch.ElapsedMilliseconds} ms");
            Assert.That(made, Is.LessThan(1000));
        }
    }

    static class CatalogCopyWords
    {
        /// <summary>The same plan with another name.</summary>
        public static CatalogCopy With(this CatalogCopy copy, string name) { if (name != null) copy.Name = name; return copy; }
    }
}

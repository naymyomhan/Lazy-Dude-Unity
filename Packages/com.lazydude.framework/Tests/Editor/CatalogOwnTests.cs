using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LazyDude.AI;
using LazyDude.AI.EditorTools;
using LazyDude.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace LazyDude.Tests
{
    /// <summary>
    /// An entry of the Data Catalog gets its own copy of what it shares, takes over moves of others, and is told which moves it
    /// cannot do: DC33 to DC40 of its spec.
    /// </summary>
    public class CatalogOwnTests
    {
        // Only what a test has made itself: the project may have other samples.
        class Samples : DataCatalog<CatalogSample>
        {
            protected override void Describe(CatalogPage page, CatalogSample entry)
            {
                page.Card("Shared", entry.other);
                page.Table("Table", entry.many.OfType<CatalogSample>()).Fields("power");
            }
            protected override bool Shows(CatalogSample entry) => entry.name.StartsWith("Item");
        }

        class Runners : DataCatalog<StateTreeRunner>
        {
            protected override void Describe(CatalogPage page, StateTreeRunner entry)
            {
                page.Card("Tree", entry.Tree);
                page.Add(new Needs(entry));
            }
        }

        class Needs : CatalogCard
        {
            readonly StateTreeRunner entry;
            public Needs(StateTreeRunner entry) : base("Needs") => this.entry = entry;
            public override VisualElement Build() => new VisualElement();
            public override void Check(List<string> problems) { if (!entry.Tree) problems.Add("It has no tree."); }
        }

        class Fighters : DataCatalog<CatalogSample>
        {
            protected override void Describe(CatalogPage page, CatalogSample entry) => page.Moveset("Behaviour", entry.any as Moveset);
            protected override bool Shows(CatalogSample entry) => entry.name.StartsWith("Fighter");
        }

        /// <summary>A move that names assets, and that only one with some count can do.</summary>
        [Serializable] class CountTask : StateTask, IMoveNeeds
        {
            public CatalogSample uses;
            public int needs;
            public string Missing(Object entry) => ((CatalogSample)entry).count >= needs ? null : $"needs {needs} of them";
        }

        /// <summary>A kind of asset of which one cannot have a part of its own.</summary>
        class Stubborn : CatalogInheritance<CatalogSample>
        {
            public static CatalogSample one;
            protected override CatalogSample BaseOf(CatalogSample heir) => null;
            protected override IEnumerable<Object> Takes(CatalogSample heir) => one && heir == one ? throw new IOException("It cannot.") : Enumerable.Empty<Object>();
            protected override void Own(CatalogSample heir, Object asset) { }
        }

        const string Folder = "Assets" + "/CatalogOwnTest";
        readonly DataCatalog[] lists = { new Samples(), new Runners(), new Fighters() };
        CatalogWindow window;

        [SetUp] public void SetUp()
        {
            AssetDatabase.CreateFolder("Assets", "CatalogOwnTest");
            CatalogRemoval.toTrash = AssetDatabase.DeleteAssets;
        }

        [TearDown] public void TearDown()
        {
            foreach (var form in Resources.FindObjectsOfTypeAll<CatalogOwnWindow>()) form.Close();
            if (window) window.Close();
            CatalogTwins.copyFile = AssetDatabase.CopyAsset;
            Stubborn.one = null;
            CatalogRemoval.toTrash = AssetDatabase.MoveAssetsToTrash;
            Undo.ClearAll();
            AssetDatabase.DeleteAsset(Folder);
        }

        #region Making what is tested
        static T Asset<T>(string name, Action<T> with = null) where T : ScriptableObject
        {
            var asset = ScriptableObject.CreateInstance<T>();
            with?.Invoke(asset);
            AssetDatabase.CreateAsset(asset, $"{Folder}/{name}.asset");
            return asset;
        }

        static GameObject Prefab(string name, StateTree tree, GameObject variantOf = null)
        {
            var holder = variantOf ? (GameObject)PrefabUtility.InstantiatePrefab(variantOf) : new GameObject(name, typeof(StateTreeRunner));
            if (tree) holder.GetComponent<StateTreeRunner>().Tree = tree;
            var saved = PrefabUtility.SaveAsPrefabAsset(holder, $"{Folder}/{name}.prefab");
            Object.DestroyImmediate(holder);
            return saved;
        }

        static Move Act(string name, CatalogSample uses = null, int needs = 0) => new Move { name = name, does = new CountTask { uses = uses, needs = needs } };
        static Situation Always(params string[] moves) => new Situation { name = "Always", endless = true, bands = { new MoveBand { choices = moves.Select(m => new MoveChoice { move = m }).ToList() } } };

        CatalogOwn Own(Object entry, Object asset)
        {
            AssetDatabase.SaveAssets();
            return new CatalogOwn(new CatalogGraph(lists), CatalogGraph.Main(entry), asset);
        }

        static T At<T>(string file) where T : Object => AssetDatabase.LoadAssetAtPath<T>($"{Folder}/{file}");
        static StateTree TreeOf(GameObject prefab) => prefab.GetComponent<StateTreeRunner>().Tree;
        static CatalogSample UsedBy(Moveset set, string move) => ((CountTask)set.FindMove(move).does).uses;
        static string Text(string file) => File.ReadAllText($"{Folder}/{file}");
        static string Names(IEnumerable<CatalogFile> files) => string.Join(" ", files.Select(f => f.Name));
        #endregion

        #region Make Its Own
        [Test] public void EveryPlaceRefersToTheNewOne()   // DC33
        {
            var shared = Asset<CatalogSample>("Combo", s => s.power = 5f);
            var config = Asset<CatalogSample>("Config_Rat", s => { s.other = shared; s.many.Add(shared); s.choice = new CatalogSample.Choice { what = shared }; });
            var rat = Asset<CatalogSample>("Item_Rat", s => { s.next = config; s.other = shared; });
            var dog = Asset<CatalogSample>("Item_Dog", s => s.other = shared);
            var bird = Asset<CatalogSample>("Bird", s => s.other = shared);   // in no list
            AssetDatabase.SaveAssets();
            string dogBefore = Text("Item_Dog.asset"), birdBefore = Text("Bird.asset"), sharedBefore = Text("Combo.asset");

            var plan = Own(rat, shared);
            Assert.That((plan.Obstacle, Names(plan.Files), plan.Files[0].Users.Single()), Is.EqualTo(((string)null, "Combo_Rat", "Item_Dog")));
            Assert.That(plan.Changed, Is.EquivalentTo(new Object[] { rat, config }));
            var own = (CatalogSample)plan.Make().Single();
            Assert.That((own.name, own.power), Is.EqualTo(("Combo_Rat", 5f)));
            Assert.That(new Object[] { rat.other, config.other, config.many[0], config.choice.what }, Is.All.EqualTo(own));
            Assert.That((dog.other, bird.other), Is.EqualTo((shared, shared)));
            Assert.That((Text("Item_Dog.asset"), Text("Bird.asset"), Text("Combo.asset")), Is.EqualTo((dogBefore, birdBefore, sharedBefore)));
            Assert.That(Text("Item_Rat.asset"), Does.Contain(AssetDatabase.AssetPathToGUID(Folder + "/Combo_Rat.asset")).And.Not.Contain(AssetDatabase.AssetPathToGUID(Folder + "/Combo.asset")));
        }

        [Test] public void ANameIsTakenFromTheOther()   // DC33
        {
            var shared = Asset<CatalogSample>("Config_Rat");
            var dog = Asset<CatalogSample>("Item_Dog", s => s.other = shared);
            Asset<CatalogSample>("Item_Rat", s => s.other = shared);
            Assert.That(Names(Own(dog, shared).Files), Is.EqualTo("Config_Dog"));
            Asset<CatalogSample>("Config_Dog");
            var plan = Own(dog, shared);
            Assert.That(Names(plan.Files), Is.EqualTo("Config_Dog_2"));
            plan.Files[0].Name = "Config_Dog";
            Assert.That((plan.IsRight, plan.ProblemOf(plan.Files[0])), Is.EqualTo((false, "There is one with that name already.")));
            Assert.Throws<InvalidOperationException>(() => plan.Make());
        }

        [Test] public void WhatIsSharedOnTheWayIsCopiedToo()   // DC35
        {
            var shot = Asset<CatalogSample>("Shot");
            var combo = Asset<CatalogSample>("Combo", s => s.next = shot);
            var config = Asset<CatalogSample>("Config_Rat", s => s.next = combo);
            var rat = Asset<CatalogSample>("Item_Rat", s => { s.next = config; s.other = shot; });
            var dog = Asset<CatalogSample>("Item_Dog", s => s.next = combo);
            var plan = Own(rat, shot);
            Assert.That(plan.Files.Select(f => f.Name), Is.EquivalentTo(new[] { "Combo_Rat", "Shot_Rat" }));
            plan.Make();
            var (ownCombo, ownShot) = (At<CatalogSample>("Combo_Rat.asset"), At<CatalogSample>("Shot_Rat.asset"));
            Assert.That((config.next, rat.other, ownCombo.next), Is.EqualTo((ownCombo, ownShot, ownShot)));
            Assert.That((dog.next, combo.next), Is.EqualTo((combo, shot)));
            Assert.That(Text("Combo_Rat.asset"), Does.Contain(AssetDatabase.AssetPathToGUID(Folder + "/Shot_Rat.asset")));
        }

        [Test] public void VariantsKeepWhatTheyHave()   // DC33, DC34
        {
            StateTree shared = Asset<StateTree>("Tree"), other = Asset<StateTree>("Tree_Other");
            var parent = Prefab("Unit_01", shared);
            var guard = Prefab("Unit_Guard", null, parent);      // takes it over
            var chief = Prefab("Unit_Chief", null, guard);       // from that one
            var rat = Prefab("Unit_Rat", other, parent);         // has another one
            var plan = Own(guard, shared);
            Assert.That(Names(plan.Files), Is.EqualTo("Tree_Guard"));
            plan.Make();
            Assert.That((TreeOf(guard).name, TreeOf(parent), TreeOf(chief), TreeOf(rat)), Is.EqualTo(("Tree_Guard", shared, shared, other)));
            Undo.PerformUndo();
            Assert.That((TreeOf(guard), TreeOf(chief)), Is.EqualTo((shared, shared)));
            Assert.That(Text("Unit_Guard.prefab") + Text("Unit_Chief.prefab"), Does.Not.Contain(AssetDatabase.AssetPathToGUID(Folder + "/Tree.asset")).And.Not.Contain(AssetDatabase.AssetPathToGUID(Folder + "/Tree_Guard.asset")), "nothing is left of it in the files");

            Own(parent, shared).Make();
            Assert.That((TreeOf(parent).name, TreeOf(guard), TreeOf(chief), TreeOf(rat)), Is.EqualTo(("Tree_01", shared, shared, other)));
            Undo.PerformUndo();
            Assert.That((TreeOf(parent), TreeOf(guard), TreeOf(chief), TreeOf(rat)), Is.EqualTo((shared, shared, shared, other)));
        }

        // Two fighters whose movesets are based on one, which is that of a third.
        (CatalogSample rat, CatalogSample dog, Moveset ratMoves, Moveset dogMoves, Moveset basis, CatalogSample thrust, CatalogSample swing) Fight()
        {
            CatalogSample thrust = Asset<CatalogSample>("Thrust"), swing = Asset<CatalogSample>("Swing");
            var basis = Asset<Moveset>("Moves", m => { m.moves.Add(Act("Thrust", thrust)); m.moves.Add(Act("Swing", swing)); m.moves.Add(new Move { name = "Wait", does = new WaitTask() }); m.situations.Add(Always("Thrust", "Swing", "Wait")); });
            Moveset ratMoves = Asset<Moveset>("Moves_Rat", m => m.basedOn = basis), dogMoves = Asset<Moveset>("Moves_Dog", m => { m.basedOn = basis; m.moves.Add(Act("Thrust")); });
            Asset<CatalogSample>("Fighter_01", s => s.any = basis);
            return (Asset<CatalogSample>("Fighter_Rat", s => s.any = ratMoves), Asset<CatalogSample>("Fighter_Dog", s => s.any = dogMoves), ratMoves, dogMoves, basis, thrust, swing);
        }

        [Test] public void AnInheritedMoveBecomesItsOwn()   // DC34
        {
            var (rat, _, ratMoves, dogMoves, basis, thrust, swing) = Fight();
            string before = Text("Moves.asset");
            var plan = Own(rat, thrust);
            Assert.That((plan.Obstacle, Names(plan.Files)), Is.EqualTo(((string)null, "Thrust_Rat")), "what it is based on is not copied");
            Assert.That(plan.Changed, Is.EqualTo(new Object[] { ratMoves }));
            Assert.That(plan.Files[0].Users, Is.EqualTo(new[] { "Fighter_01" }), "the dog does something else instead");
            plan.Make();
            Assert.That(ratMoves.moves.Select(m => m.name), Is.EqualTo(new[] { "Thrust" }));
            Assert.That((UsedBy(ratMoves, "Thrust").name, UsedBy(ratMoves, "Swing"), UsedBy(basis, "Thrust")), Is.EqualTo(("Thrust_Rat", swing, thrust)));
            AssetDatabase.SaveAssets();
            Assert.That(Text("Moves.asset"), Is.EqualTo(before));
            Undo.PerformUndo();
            Assert.That((ratMoves.moves.Count, UsedBy(ratMoves, "Thrust")), Is.EqualTo((0, thrust)));
            Undo.PerformRedo();
            Assert.That(UsedBy(ratMoves, "Thrust").name, Is.EqualTo("Thrust_Rat"));
            Assert.That(Own(rat, dogMoves).Obstacle, Does.Contain("does not use"));
        }

        [Test] public void AMovesetThatIsSharedIsCopiedAndKeepsItsBasis()   // DC34, DC35
        {
            var (_, _, ratMoves, _, basis, thrust, _) = Fight();
            var mouse = Asset<CatalogSample>("Fighter_Mouse", s => s.any = ratMoves);
            var plan = Own(mouse, thrust);
            Assert.That(plan.Files.Select(f => f.Name), Is.EquivalentTo(new[] { "Moves_Mouse", "Thrust_Mouse" }));
            plan.Make();
            var own = (Moveset)mouse.any;
            Assert.That((own.name, own.basedOn, UsedBy(own, "Thrust").name, ratMoves.moves.Count), Is.EqualTo(("Moves_Mouse", basis, "Thrust_Mouse", 0)));
            Assert.That(own.moves.Select(m => m.name), Is.EqualTo(new[] { "Thrust" }));
            Undo.PerformUndo();
            Assert.That(mouse.any, Is.EqualTo(ratMoves));
            Assert.That(own.moves.Count, Is.EqualTo(1), "the file is as it was made, for Redo");
        }

        [Test] public void ANewOneOwnsInheritedMovesInsteadOfTheBasis()   // DC24, DC34
        {
            var (rat, _, ratMoves, _, basis, thrust, _) = Fight();
            AssetDatabase.SaveAssets();
            var copy = new CatalogCopy(new CatalogGraph(lists), rat) { Name = "Fighter_Cat" };
            Assert.That(string.Join(" ", copy.Parts.Where(p => p.On).Select(p => p.Name)), Is.EqualTo("Moves_Cat"));
            copy.Turn(copy.Parts.Single(p => p.Asset == thrust), true);
            Assert.That(string.Join(" ", copy.Parts.Where(p => p.On).Select(p => p.Name)), Is.EqualTo("Moves_Cat Thrust_Cat"));
            var cat = (Moveset)((CatalogSample)copy.Make()).any;
            Assert.That((cat.name, cat.basedOn, UsedBy(cat, "Thrust").name, UsedBy(ratMoves, "Thrust")), Is.EqualTo(("Moves_Cat", basis, "Thrust_Cat", thrust)));
            Assert.That(AssetDatabase.LoadAllAssetsAtPath(Folder + "/Moves_Cat.asset").Length, Is.EqualTo(1));

            // With the basis as well, the move stays an inherited one.
            copy = new CatalogCopy(new CatalogGraph(lists), rat) { Name = "Fighter_Pig" };
            copy.Turn(copy.Parts.Single(p => p.Asset == basis), true);
            copy.Turn(copy.Parts.Single(p => p.Asset == thrust), true);
            copy.Rename(copy.Parts.Single(p => p.Asset == basis), "Basis_Pig");
            var pig = (Moveset)((CatalogSample)copy.Make()).any;
            Assert.That((pig.moves.Count, pig.basedOn.name, UsedBy(pig, "Thrust").name, UsedBy(basis, "Thrust")), Is.EqualTo((0, "Basis_Pig", "Thrust_Pig", thrust)));
        }

        [Test] public void WhyThereIsNoneOfItsOwn()
        {
            var alone = Asset<CatalogSample>("Alone");
            var rat = Asset<CatalogSample>("Item_Rat", s => s.next = alone);
            var dog = Asset<CatalogSample>("Item_Dog", s => { s.next = rat; s.other = alone; });
            var bird = Asset<CatalogSample>("Item_Bird", s => s.next = rat);
            Assert.That(Own(dog, rat).Obstacle, Does.Contain("in a list itself"));
            Assert.That(Own(bird, alone).Obstacle, Does.Contain("does not use Alone itself"), "it belongs to what the bird carries");
            dog.other = null;
            EditorUtility.SetDirty(dog);
            Assert.That(Own(rat, alone).Obstacle, Does.Contain("belongs to Item_Rat alone already"));
        }

        [Test] public void NothingIsLeftWhenItGoesWrong()   // DC27, DC36
        {
            var shot = Asset<CatalogSample>("Shot");
            var combo = Asset<CatalogSample>("Combo", s => s.next = shot);
            var rat = Asset<CatalogSample>("Item_Rat", s => s.next = combo);
            Asset<CatalogSample>("Item_Dog", s => s.next = combo);
            var plan = Own(rat, shot);
            int calls = 0;
            CatalogTwins.copyFile = (from, to) => ++calls < 2 && AssetDatabase.CopyAsset(from, to);
            string[] before = Directory.GetFiles(Folder);
            Assert.Throws<IOException>(() => plan.Make());
            Assert.That(Directory.GetFiles(Folder), Is.EquivalentTo(before));
            Assert.That(rat.next, Is.EqualTo(combo));
        }

        [Test] public void NothingIsLeftWhenItGoesWrongHalfWay()   // DC36
        {
            var combo = Asset<CatalogSample>("Combo");
            var config = Asset<CatalogSample>("Config_Rat", s => s.other = combo);
            var rat = Asset<CatalogSample>("Item_Rat", s => { s.next = config; s.other = combo; });
            Asset<CatalogSample>("Item_Dog", s => s.other = combo);
            var plan = Own(rat, combo);
            string[] files = Directory.GetFiles(Folder);
            string ratBefore = Text("Item_Rat.asset"), configBefore = Text("Config_Rat.asset");
            Stubborn.one = (CatalogSample)plan.Changed.Last();   // the first one is changed and saved by then
            Assert.Throws<IOException>(() => plan.Make());
            Assert.That(Directory.GetFiles(Folder), Is.EquivalentTo(files));
            Assert.That((rat.other, config.other), Is.EqualTo((combo, combo)));
            Assert.That((Text("Item_Rat.asset"), Text("Config_Rat.asset")), Is.EqualTo((ratBefore, configBefore)));
        }
        #endregion

        #region In the window
        CatalogWindow Open(Object entry)
        {
            window = ScriptableObject.CreateInstance<CatalogWindow>();
            window.Show();
            window.Begin(lists, entry);
            return window;
        }

        static List<Button> Buttons(EditorWindow of, string text) => of.rootVisualElement.Query<Button>().ToList().Where(b => b.text.StartsWith(text) && Shown(b)).ToList();
        static bool Shown(VisualElement at) { for (; at != null; at = at.parent) if (at.style.display == DisplayStyle.None) return false; return true; }
        static void Click(Button button) { using var click = new NavigationSubmitEvent { target = button }; button.SendEvent(click); }

        static System.Collections.IEnumerator Wait(Func<bool> until) { for (int i = 0; i < 400 && !until(); i++) yield return null; Assert.That(until(), Is.True, "it took too long"); }

        [UnityEngine.TestTools.UnityTest] public System.Collections.IEnumerator OneUndoAndTheFilesCanGo()   // DC33, DC36, DC40
        {
            var shared = Asset<CatalogSample>("Combo");
            CatalogSample row = Asset<CatalogSample>("Row"), alone = Asset<CatalogSample>("Row_Alone");
            var rat = Asset<CatalogSample>("Item_Rat", s => { s.other = shared; s.many.AddRange(new Object[] { row, alone }); });
            var dog = Asset<CatalogSample>("Item_Dog", s => { s.other = shared; s.many.Add(row); });
            AssetDatabase.SaveAssets();
            Open(rat);
            yield return Wait(() => Buttons(window, "Make Its Own").Count == 2);   // that of the card, and that of one row
            Click(Buttons(window, "Make Its Own")[0]);
            var form = Resources.FindObjectsOfTypeAll<CatalogOwnWindow>().Single();
            Click(Buttons(form, "Create").Single());
            Assert.That((rat.other.name, dog.other), Is.EqualTo(("Combo_Rat", shared)));
            yield return Wait(() => Buttons(window, "Make Its Own").Count == 1);
            Assert.That(Buttons(window, "Move to Trash"), Is.Empty);

            Undo.PerformUndo();
            Assert.That(rat.other, Is.EqualTo(shared));
            Assert.That(Buttons(window, "Move to Trash").Count, Is.EqualTo(1));
            Undo.PerformRedo();
            Assert.That(rat.other.name, Is.EqualTo("Combo_Rat"));
            Assert.That(Buttons(window, "Move to Trash"), Is.Empty);

            Undo.PerformUndo();
            Click(Buttons(window, "Move to Trash").Single());
            Assert.That((File.Exists(Folder + "/Combo_Rat.asset"), Buttons(window, "Move to Trash").Count), Is.EqualTo((false, 0)));
            Undo.PerformRedo();
            Assert.That(rat.other, Is.EqualTo(shared), "what is gone cannot be referred to again");
            Assert.That(Text("Item_Rat.asset"), Does.Contain(AssetDatabase.AssetPathToGUID(Folder + "/Combo.asset")));
        }

        [Test] public void AFileThatSomebodyUsesStays()   // DC36
        {
            var shared = Asset<CatalogSample>("Combo");
            var rat = Asset<CatalogSample>("Item_Rat", s => s.other = shared);
            Asset<CatalogSample>("Item_Dog", s => s.other = shared);
            var plan = Own(rat, shared);
            var made = CatalogMade.Of(plan.Entry, plan.Touched, plan.Make());
            Undo.PerformUndo();
            Assert.That(made.Unused(lists).Count, Is.EqualTo(1));
            Asset<CatalogSample>("Bird", s => s.other = At<CatalogSample>("Combo_Rat.asset"));   // in no list
            AssetDatabase.SaveAssets();
            Assert.That(made.Remove(lists).Single(), Does.Contain("Combo_Rat is used by").And.Contain("Bird.asset"));
            Assert.That(At<CatalogSample>("Combo_Rat.asset"), Is.Not.Null);
            Object.DestroyImmediate(made);
        }
        #endregion

        #region Moves of others, and what they need
        static List<(string text, bool on, Action chosen)> ToAdd(DataCatalog list, CatalogSample entry, string situation, int band = 0)
        {
            var set = (Moveset)entry.any;
            var details = (MovesetDetails)MovesetDetails.Of(set, set.FindSituation(situation), -1, _ => { }, CatalogPage.Of(list, entry));
            return details.ToAdd(set.FindSituation(situation).bands[band]).ToList();
        }

        [Test] public void AMoveOfAnother()   // DC37
        {
            var (rat, dog, ratMoves, dogMoves, basis, thrust, _) = Fight();
            var bite = Act("Bite", thrust);
            bite.beside.Add(new CountTask { needs = -3 });
            dogMoves.moves.Add(bite);
            dogMoves.Changed();
            ratMoves.situations.Add(Always("Wait"));
            ratMoves.Changed();
            AssetDatabase.SaveAssets();
            string before = Text("Moves_Dog.asset");
            var choices = ToAdd(lists[2], rat, "Always");
            Assert.That(choices.Select(c => c.text), Is.EqualTo(new[] { "Thrust", "Swing", "From Another/Fighter_Dog/Thrust", "From Another/Fighter_Dog/Bite" }), "what both have from the basis is there once");
            choices[3].chosen();
            choices[2].chosen();
            Assert.That(ratMoves.moves.Select(m => m.name), Is.EqualTo(new[] { "Bite", "Thrust 2" }));
            Assert.That(ratMoves.situations[0].bands[0].choices.Select(c => c.move), Is.EqualTo(new[] { "Wait", "Bite", "Thrust 2" }));
            Assert.That((UsedBy(ratMoves, "Bite"), ((CountTask)ratMoves.FindMove("Bite").beside[0]).needs), Is.EqualTo((thrust, -3)));
            Assert.That(ratMoves.FindMove("Bite").does, Is.Not.SameAs(bite.does));
            ((CountTask)ratMoves.FindMove("Bite").beside[0]).needs = -9;
            AssetDatabase.SaveAssets();
            Assert.That((Text("Moves_Dog.asset"), ((CountTask)dogMoves.FindMove("Bite").beside[0]).needs), Is.EqualTo((before, -3)));
        }

        [Test] public void TakingAMoveIsOneStep()   // DC37
        {
            var (rat, _, ratMoves, dogMoves, _, _, _) = Fight();
            ratMoves.situations.Add(Always("Wait"));
            ratMoves.Changed();
            ToAdd(lists[2], rat, "Always").Single(c => c.text.EndsWith("Dog/Thrust")).chosen();
            Assert.That((ratMoves.moves.Count, ratMoves.situations[0].bands[0].choices.Count), Is.EqualTo((1, 2)));
            Undo.PerformUndo();
            Assert.That((ratMoves.moves.Count, ratMoves.situations[0].bands[0].choices.Count), Is.EqualTo((0, 1)));
        }

        [Test] public void AMoveThatItCannotDoIsNotOffered()   // DC38
        {
            var set = Asset<Moveset>("Moves", m =>
            {
                m.moves.Add(new Move { name = "Wait", does = new WaitTask() });
                m.moves.Add(Act("One", null, 1));
                m.moves.Add(Act("Two", null, 2));
                m.moves.Add(new Move { name = "Beside", does = new WaitTask(), beside = { new CountTask { needs = 3 } } });
                m.situations.Add(Always("Wait"));
            });
            var rat = Asset<CatalogSample>("Fighter_Rat", s => { s.any = set; s.count = 1; });
            var choices = ToAdd(lists[2], rat, "Always").ToDictionary(c => c.text, c => c.chosen != null);
            Assert.That(choices, Is.EquivalentTo(new Dictionary<string, bool> { ["One"] = true, ["Two   (needs 2 of them)"] = false, ["Beside   (needs 3 of them)"] = false }));
        }

        [Test] public void OnlyWhatMayBeChosenIsAMistake()   // DC39
        {
            var set = Asset<Moveset>("Moves", m =>
            {
                m.moves.Add(new Move { name = "Wait", does = new WaitTask() });
                foreach (var (name, needs) in new[] { ("Chosen", 2), ("Fine", 1), ("Never", 2), ("Switched Off", 2), ("Nowhere", 2) }) m.moves.Add(Act(name, null, needs));
                m.situations.Add(Always("Wait", "Chosen", "Fine", "Never"));
                m.situations[0].bands[0].choices[3].weight = 0f;
                m.situations.Add(Always("Switched Off"));
                m.situations[1].name = "Off";
                m.off.Add("Off");
            });
            var rat = Asset<CatalogSample>("Fighter_Rat", s => { s.any = set; s.count = 1; });
            var rule = new CatalogRule { catalogs = lists };
            Assert.That(rule.Check(rat).Single(), Is.EqualTo("Behaviour: it may choose 'Chosen' in 'Always', but needs 2 of them. Give it what is missing, or take the move out there."));
            Assert.That(rule.Check(set), Is.Empty, "the moveset alone is right");
            rat.count = 2;
            Assert.That(rule.Check(rat), Is.Empty);
        }

        [Test] public void OneInASceneIsCheckedToo()   // DC39
        {
            var prefab = Prefab("Runner_Rat", Asset<StateTree>("Tree"));
            var rule = new CatalogRule { catalogs = lists };
            Assert.That(rule.Check(prefab.GetComponent<StateTreeRunner>()), Is.Empty);
            var placed = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            var above = new GameObject("Group");
            try
            {
                placed.transform.SetParent(above.transform);
                var runner = placed.GetComponent<StateTreeRunner>();
                Assert.That(rule.Check(runner), Is.Empty);
                runner.Tree = null;   // here alone
                Assert.That(rule.Check(runner), Is.EqualTo(new[] { "It has no tree." }));
                Assert.That(rule.Check(placed.transform), Is.Empty);
            }
            finally { Object.DestroyImmediate(above); }
        }
        #endregion
    }
}

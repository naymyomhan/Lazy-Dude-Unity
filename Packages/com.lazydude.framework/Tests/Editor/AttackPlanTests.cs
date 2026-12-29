using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LazyDude.AI;
using LazyDude.AI.EditorTools;
using LazyDude.Animation;
using LazyDude.Animation.EditorTools;
using LazyDude.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace LazyDude.Tests
{
    /// <summary>A new attack that is made like another one, and its place in the moveset: DC48 to DC57 of the spec of the Data Catalog.</summary>
    public class AttackPlanTests
    {
        class Attacks : AttackKind<AttackSample>
        {
            protected override MontageAsset MontageOf(AttackSample attack) => attack.montage;
            protected override string SectionOf(AttackSample attack) => attack.section;
            protected override void Play(AttackSample attack, MontageAsset montage, string section) => (attack.montage, attack.section) = (montage, section);
            protected override void Fit(AttackSample attack, StateTask move, float farther)
            {
                if (move is not Swing swing) return;
                if (swing.attack == attack) swing.range += farther;
                foreach (var next in swing.then) if (next.attack == attack) next.range += farther;
            }
        }

        [Serializable] class Follow { public AttackSample attack; public float range = 1f; }
        [Serializable] class Swing : StateTask, IMoveTask
        {
            public AttackSample attack;
            public float range = 2f;
            public List<Follow> then = new List<Follow>();
            public MoveKind Kind => MoveKind.Attack;
            public bool IsCommitted => false;
            public string WhyNot() => null;
        }

        [Serializable] class Edge : AnimNotifyState, ISweepNotify
        {
            public float width = 0.1f;
            (string start, string end) ISweepNotify.Edge => ("Hilt", "Tip");
        }

        class Fighters : DataCatalog<CatalogSample>
        {
            protected override void Describe(CatalogPage page, CatalogSample entry)
                => page.Table("Attacks", MovesetEdit.Uses<AttackSample>(entry.any as Moveset).Keys).Fields("damage").New(new Attacks(), entry.any as Moveset);
            protected override bool Shows(CatalogSample entry) => entry.name.StartsWith("Fighter");
        }

        const string Folder = "Assets" + "/AttackPlanTest";
        readonly DataCatalog[] lists = { new Fighters() };
        MontageAsset montage;
        AttackSample thrust, slash;
        Moveset parent, moves;
        CatalogSample fighter;
        AnimationDatabase database;
        CatalogWindow window;

        [SetUp] public void SetUp()
        {
            AssetDatabase.CreateFolder("Assets", "AttackPlanTest");
            CatalogRemoval.toTrash = AssetDatabase.DeleteAssets;
            var clip = Asset<AnimationClip>("Clip.anim", c => c.SetCurve("", typeof(Transform), "localPosition.x", AnimationCurve.Linear(0f, 0f, 2f, 1f)));
            database = Asset<AnimationDatabase>("Database.asset", d => d.clips = new[] { Info(clip, 1f) });
            montage = Asset<MontageAsset>("Swings_Rat.asset", m =>
            {
                m.blendIn = 0.1f;
                m.sections = new[] { Section("Thrust", clip, 0.8f), Section("Slash", clip, 0.5f, "Slash_2"), Section("Slash_2", clip, 0.7f) };
            });
            thrust = Asset<AttackSample>("Hit_Thrust.asset", a => (a.montage, a.section, a.damage) = (montage, "Thrust", 7f));
            slash = Asset<AttackSample>("Hit_Slash.asset", a => (a.montage, a.section) = (montage, "Slash"));
            parent = Asset<Moveset>("Moves_All.asset", s =>
            {
                s.moves.Add(Attack("Combo", slash, thrust, slash));
                s.situations.Add(Always(("Combo", 1f), ("Thrust", 1f)));
            });
            moves = Asset<Moveset>("Moves_Rat.asset", s =>
            {
                s.basedOn = parent;
                s.moves.Add(Attack("Thrust", thrust));
                s.moves.Add(Attack("Late", slash, thrust));
                s.situations.Add(new Situation { name = "Near", bands = { Band(1.5f, ("Thrust", 25f), ("Late", 75f)), Band(3f, ("Late", 10f)) } });
            });
            fighter = Asset<CatalogSample>("Fighter_Rat.asset", s => s.any = moves);
            AssetDatabase.SaveAssets();
        }

        [TearDown] public void TearDown()
        {
            foreach (var form in Resources.FindObjectsOfTypeAll<AttackWindow>()) form.Close();
            if (window) window.Close();
            CatalogTwins.copyFile = AssetDatabase.CopyAsset;
            CatalogRemoval.toTrash = AssetDatabase.MoveAssetsToTrash;
            Undo.ClearAll();
            AssetDatabase.DeleteAsset(Folder);
        }

        #region Making what is tested
        static T Asset<T>(string file, Action<T> with = null) where T : Object
        {
            var asset = typeof(ScriptableObject).IsAssignableFrom(typeof(T)) ? (T)(Object)ScriptableObject.CreateInstance(typeof(T)) : Activator.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, $"{Folder}/{file}");
            with?.Invoke(asset);
            EditorUtility.SetDirty(asset);
            return asset;
        }

        static ClipInfo Info(AnimationClip clip, float metres) => new ClipInfo { name = clip.name, clip = clip, length = clip.length, kind = ClipKind.Action, rootSampleRate = 1f / clip.length, rootPositions = new[] { Vector3.zero, Vector3.forward * metres }, rootYaw = new[] { 0f, 0f } };
        static MontageSection Section(string name, AnimationClip clip, float blow, string next = "") => new MontageSection
        {
            name = name, clip = clip, end = 1.5f, next = next,
            notifies = new AnimNotify[] { new TrackTargetWindow { duration = blow - 0.2f }, new MotionWarpWindow { target = "Enemy", duration = blow, maxDistance = 1f }, new Edge { time = blow, duration = 0.1f } }
        };
        static Move Attack(string name, AttackSample first, params AttackSample[] then) => new Move { name = name, does = new Swing { attack = first, then = then.Select(t => new Follow { attack = t }).ToList() } };
        static MoveBand Band(float until, params (string move, float weight)[] choices) => new MoveBand { until = until, choices = choices.Select(c => new MoveChoice { move = c.move, weight = c.weight }).ToList() };
        static Situation Always(params (string move, float weight)[] choices) => new Situation { name = "Always", endless = true, bands = { Band(4f, choices) } };

        AttackPlan Plan(AttackSample like, string name, string move = "")
        {
            AssetDatabase.SaveAssets();
            var plan = new AttackPlan(new Attacks(), new CatalogGraph(lists), fighter, new[] { thrust, slash }, moves);
            plan.SetLike(like);
            if (move != "") plan.SetMove(move);
            plan.Name = name;
            return plan;
        }

        static T At<T>(string file) where T : Object => AssetDatabase.LoadAssetAtPath<T>($"{Folder}/{file}");
        static string Text(string file) => File.ReadAllText($"{Folder}/{file}");
        static string Files() => string.Join(" ", Directory.GetFiles(Folder, "*.asset").Select(Path.GetFileNameWithoutExtension).OrderBy(n => n));
        static string Choices(Situation situation) => string.Join(" | ", situation.bands.Select(b => string.Join(" ", b.choices.Select(c => $"{c.move}:{c.weight:0}"))));
        static Swing SwingOf(Moveset set, string move) => (Swing)set.FindMove(move).does;
        static string Says(Swing swing) => string.Join(" ", swing.then.Select(t => $"{t.attack.name}:{t.range:0.0}").Prepend($"{swing.attack.name}:{swing.range:0.0}"));
        #endregion

        #region Create
        [Test] public void EverythingIsMadeInOneStep()
        {
            string before = Text("Moves_Rat.asset"), attackBefore = Text("Hit_Thrust.asset"), parentBefore = Text("Moves_All.asset");
            var plan = Plan(thrust, "Low Cut");
            Assert.AreEqual("Thrust Late Combo", string.Join(" ", plan.Users.OrderBy(u => u == "Thrust" ? 0 : u == "Late" ? 1 : 2)));
            Assert.AreEqual("Thrust", plan.Move);
            Assert.IsEmpty(plan.Problems());
            Assert.AreEqual((Folder + "/Hit_Low_Cut.asset", "Low_Cut", "Swings_Rat", false), (plan.Path, plan.Section, plan.Into, plan.IsIntoNew));
            Assert.AreEqual("Near 0-1.5 25>20, Always 0-Infinity 50>33", string.Join(", ", plan.Choices.Select(c => $"{c.situation} {c.from}-{c.to} {c.before:0}>{c.after:0}")));

            var made = plan.Make(0.4f);
            var attack = At<AttackSample>("Hit_Low_Cut.asset");
            Assert.AreEqual((montage, "Low_Cut", 7f), (attack.montage, attack.section, attack.damage));
            Assert.AreEqual("Thrust Slash Slash_2 Low_Cut", string.Join(" ", montage.sections.Select(s => s.name)));
            Assert.AreEqual(0.8f, montage.Section("Low_Cut").notifies.OfType<Edge>().Single().time, 1e-4f);
            Assert.AreEqual("Hit_Low_Cut:2.4", Says(SwingOf(moves, "Low Cut")), "it is begun from as much farther as it reaches farther");
            Assert.AreEqual("Hit_Thrust:2.0", Says(SwingOf(moves, "Thrust")));
            Assert.AreEqual("Thrust Low Cut Late", string.Join(" ", moves.moves.Select(m => m.name)));
            Assert.AreEqual("Thrust:25 Low Cut:25 Late:75 | Late:10", Choices(moves.FindSituation("Near")));
            Assert.AreEqual("Combo:1 Thrust:1 Low Cut:1", Choices(moves.FindSituation("Always")), "the inherited one became its own");
            Assert.AreEqual("Combo:1 Thrust:1", Choices(parent.FindSituation("Always")));
            Assert.AreEqual(parentBefore, Text("Moves_All.asset"));
            Assert.AreEqual(attackBefore, Text("Hit_Thrust.asset"));
            Assert.IsEmpty(made.Unused(lists));

            Undo.PerformUndo();
            Assert.AreEqual(3, montage.sections.Length);
            Assert.IsNull(moves.FindMove("Low Cut"));
            AssetDatabase.SaveAssets();
            Assert.AreEqual(before, Text("Moves_Rat.asset"));
            Assert.AreEqual("Hit_Low_Cut", string.Join(" ", made.Unused(lists).Select(f => f.name)));
            Undo.PerformRedo();
            Assert.IsNotNull(montage.Section("Low_Cut"));
            Assert.AreEqual(attack, SwingOf(moves, "Low Cut").attack);
            Assert.IsEmpty(made.Unused(lists));
            Object.DestroyImmediate(made);
        }

        [TestCase("Late", "Hit_Slash:2.0 Hit_Cut:1.4")]
        [TestCase("Combo", "Hit_Slash:2.0 Hit_Cut:1.4 Hit_Slash:1.0")]
        public void InACombo_OnlyItsPlaceIsTheNewOne(string move, string says)
        {
            var plan = Plan(thrust, "Cut", move);
            Object.DestroyImmediate(plan.Make(0.4f));
            Assert.AreEqual(says, Says(SwingOf(moves, "Cut")));
            Assert.IsNull(parent.FindMove("Cut"));
        }

        [Test] public void TheFirstOfACombo()
        {
            var plan = Plan(slash, "Cut", "Late");
            Object.DestroyImmediate(plan.Make(0f));
            Assert.AreEqual("Hit_Cut:2.0 Hit_Thrust:1.0", Says(SwingOf(moves, "Cut")));
            Assert.AreEqual("Cut Cut_2", string.Join(" ", montage.sections.Skip(3).Select(s => s.name)));
            Assert.AreEqual("Cut_2", montage.Section("Cut").next);
        }

        [Test] public void WithoutAMove_OnlyTheAttackIsMade()
        {
            var plan = Plan(thrust, "Cut", null);
            Assert.IsEmpty(plan.Choices);
            string before = Text("Moves_Rat.asset");
            Object.DestroyImmediate(plan.Make(0f));
            Assert.IsNotNull(At<AttackSample>("Hit_Cut.asset"));
            AssetDatabase.SaveAssets();
            Assert.AreEqual(before, Text("Moves_Rat.asset"));
        }

        [Test] public void APlaceThatIsNotTicked_StaysAsItIs()
        {
            var plan = Plan(thrust, "Cut");
            foreach (var choice in plan.Choices) choice.on = false;
            Object.DestroyImmediate(plan.Make(0f));
            Assert.IsNotNull(moves.FindMove("Cut"));
            Assert.AreEqual("Near", string.Join(" ", moves.situations.Select(s => s.name)));
            Assert.AreEqual("Thrust:25 Late:75 | Late:10", Choices(moves.FindSituation("Near")));
        }

        [Test] public void NamesThatCannotBe()
        {
            Assert.That(Plan(thrust, " ").Problems().Single(), Does.Contain("needs a name"));
            Assert.That(Plan(thrust, "A/B").Problems().Single(), Does.Contain("cannot be called that"));
            Assert.That(Plan(thrust, "slash").Problems().Single(), Does.Contain("Hit_slash already"));
            Assert.That(Plan(thrust, "Late").Problems().Single(), Does.Contain("a move Late already"));
            Assert.IsEmpty(Plan(thrust, "Late", null).Problems(), "without a move that name is free");
            Asset<AttackSample>("Hit_Slash_2.asset");
            AssetDatabase.DeleteAsset($"{Folder}/Hit_Slash_2.asset");
            Assert.That(Plan(thrust, "Slash 2").Problems().Single(), Does.Contain("a section Slash_2 already"));
            var plan = Plan(thrust, "slash");
            string files = Files();
            Assert.Throws<InvalidOperationException>(() => plan.Make(0f));
            Assert.AreEqual(files, Files());
        }

        [Test] public void TheNameIsProposed_UntilItIsTyped()
        {
            var plan = new AttackPlan(new Attacks(), new CatalogGraph(lists), fighter, new[] { thrust, slash }, moves);
            Assert.AreEqual("Thrust 2", plan.Name);
            plan.SetLike(slash);
            Assert.AreEqual("Slash 3", plan.Name, "Slash 2 is a section");
            plan.Name = "Mine";
            plan.SetLike(thrust);
            Assert.AreEqual("Mine", plan.Name);
        }

        [Test] public void WhenItFails_EverythingIsAsBefore([Values] bool copying)
        {
            string files = Files(), movesBefore = Text("Moves_Rat.asset"), montageBefore = Text("Swings_Rat.asset");
            var plan = Plan(thrust, "Cut");
            if (copying) CatalogTwins.copyFile = (_, _) => false;
            else plan.SetMove("Thrust");
            if (!copying) { moves.moves.RemoveAll(m => m.name == "Thrust"); moves.Changed(); }   // gone since the window was opened
            Assert.Catch(() => plan.Make(0f));
            if (!copying) { moves.moves.Insert(0, Attack("Thrust", thrust)); moves.Changed(); }
            Assert.AreEqual(files, Files());
            Assert.AreEqual(montageBefore, Text("Swings_Rat.asset"));
            Assert.AreEqual(3, montage.sections.Length);
            if (copying) Assert.AreEqual(movesBefore, Text("Moves_Rat.asset"));
        }
        #endregion

        #region The montage
        CatalogSample Another(string name)
        {
            var other = Asset<Moveset>($"Moves_{name}.asset", s => { s.moves.Add(Attack("Thrust", thrust)); s.situations.Add(Always(("Thrust", 1f))); });
            return Asset<CatalogSample>($"Fighter_{name}.asset", s => s.any = other);
        }

        [Test] public void AMontageNamedAfterIt_GetsTheSections_AlsoWhenOthersPlayIt()
        {
            Another("Dog");
            var plan = Plan(thrust, "Cut");
            Assert.AreEqual(("Swings_Rat", false), (plan.Into, plan.IsIntoNew));
        }

        [Test] public void OneThatOnlyOthersOwn_IsLeftAlone()
        {
            Another("Dog");
            AssetDatabase.RenameAsset($"{Folder}/Swings_Rat.asset", "Swings_Dog");
            string before = Text("Swings_Dog.asset");
            var plan = Plan(thrust, "Cut");
            Assert.AreEqual(("Swings_Rat", true), (plan.Into, plan.IsIntoNew));
            var made = plan.Make(0f);
            var own = At<MontageAsset>("Swings_Rat.asset");
            Assert.AreEqual(("Cut", 0.1f), (own.sections.Single().name, own.blendIn));
            Assert.AreEqual(own, At<AttackSample>("Hit_Cut.asset").montage);
            Assert.AreEqual(before, Text("Swings_Dog.asset"));
            Undo.PerformUndo();
            Assert.AreEqual("Hit_Cut Swings_Rat", string.Join(" ", made.Unused(lists).Select(f => f.name).OrderBy(n => n)));
            Object.DestroyImmediate(made);
        }

        [Test] public void MakingAnAttackItsOwn_GivesItItsOwnSections()   // DC56
        {
            var dog = Another("Dog");
            AssetDatabase.SaveAssets();
            Assert.AreEqual("", string.Join(" ", new Attacks().SharedBy(thrust).Select(a => a.name)));
            var own = new CatalogOwn(new CatalogGraph(lists), dog, thrust);
            Assert.That(own.With.Single(), Does.Contain("Swings_Dog, which is new"));
            own.Make();
            var copy = SwingOf((Moveset)dog.any, "Thrust").attack;
            Assert.AreEqual(("Hit_Thrust_Dog", "Swings_Dog", "Thrust_Dog"), (copy.name, copy.montage.name, copy.section));
            Assert.AreEqual((montage, "Thrust"), (thrust.montage, thrust.section));

            // The blow is dragged in the picture.
            var picture = new MontagePicture();
            picture.Show(copy.montage, copy.section, 3f);
            picture.Move(2, 1f, 0.1f, true);
            Assert.AreEqual(1f, copy.montage.sections[0].notifies.OfType<Edge>().Single().time, 1e-4f);
            Assert.AreEqual(0.8f, montage.Section("Thrust").notifies.OfType<Edge>().Single().time, 1e-4f);
        }

        [Test] public void MakingItItsOwn_InAMontageThatIsThere_CanBeUndone()
        {
            var dog = Another("Dog");
            var rat = new CatalogOwn(new CatalogGraph(lists), fighter, thrust);
            Assert.That(rat.With.Single(), Does.Contain("copied into Swings_Rat."));
            rat.Make();
            Assert.AreEqual("Thrust Slash Slash_2 Thrust_Rat", string.Join(" ", montage.sections.Select(s => s.name)));
            Assert.AreEqual("Hit_Thrust_Rat", SwingOf(moves, "Thrust").attack.name);
            Assert.AreEqual("Thrust_Rat", SwingOf(moves, "Thrust").attack.section);
            Undo.PerformUndo();
            Assert.AreEqual(3, montage.sections.Length);
            Assert.AreEqual(thrust, SwingOf(moves, "Thrust").attack);
            Assert.AreEqual(thrust, SwingOf((Moveset)dog.any, "Thrust").attack);
        }

        [Test] public void AMontageThatIsCopiedItself_NeedsNoOtherSections()
        {
            Another("Dog");
            var own = new CatalogOwn(new CatalogGraph(lists), fighter, montage);
            Assert.IsEmpty(own.With);
        }

        [Test] public void WhoPlaysTheSameSections_IsSaid()
        {
            Asset<AttackSample>("Hit_Again.asset", a => (a.montage, a.section) = (montage, "Slash_2"));
            AssetDatabase.SaveAssets();
            Assert.AreEqual("Hit_Again", string.Join(" ", new Attacks().SharedBy(slash).Select(a => a.name)));
            Assert.AreEqual(1, AttackKind.Sharing(slash).childCount);
            Assert.AreEqual(0, AttackKind.Sharing(thrust).childCount);
        }
        #endregion

        #region Clips
        [Test] public void WhatStrikesIsFastest_AtTheMomentOfTheBlow()   // DC42
        {
            var body = new GameObject("Body", typeof(Animator));
            new GameObject("Blade").transform.SetParent(body.transform);
            var prefab = PrefabUtility.SaveAsPrefabAsset(body, $"{Folder}/Body.prefab");
            Object.DestroyImmediate(body);
            var swing = Asset<AnimationClip>("Swing.anim", c => c.SetCurve("Blade", typeof(Transform), "localPosition.z", new AnimationCurve(
                new[] { (0f, 0f), (0.6f, 0.1f), (0.68f, 0.3f), (0.72f, 0.9f), (0.8f, 1.1f), (1.5f, 1.2f) }.Select(k => new Keyframe(k.Item1, k.Item2)).ToArray())));
            for (int i = 0; i < 6; i++)
            {
                var curve = AnimationUtility.GetEditorCurve(swing, EditorCurveBinding.FloatCurve("Blade", typeof(Transform), "m_LocalPosition.z"));
                AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
                AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
                AnimationUtility.SetEditorCurve(swing, EditorCurveBinding.FloatCurve("Blade", typeof(Transform), "m_LocalPosition.z"), curve);
            }
            using var preview = new ClipPreview();
            preview.SetCharacter(prefab);
            var info = Info(swing, 0f);
            Assert.AreEqual(0.7f, preview.Fastest(info, "Blade").Value, 0.021f);
            Assert.IsNull(preview.Fastest(info, "Nothing"));
            Assert.AreEqual(0.9f, preview.Ahead(info, "Blade", 0.6f, 0.72f), 0.05f);
        }

        [Test] public void AClipThatDoesNotBelongHere_IsRefused()   // DC48
        {
            string before = Text("Database.asset");
            AssetDatabase.CreateFolder(Folder, "Clips");
            database.import.clipFolder = Folder + "/Clips/";
            Assert.That(Assert.Throws<InvalidDataException>(() => ClipChoice.Of(thrust, database)).Message, Does.Contain("no FBX"));
            database.import.clipFolder = "";
            Assert.IsNull(database.clips.FirstOrDefault(c => c.name == "Hit_Thrust"));
            database.clips[0].kind = ClipKind.Cycle;
            Assert.That(Assert.Throws<InvalidDataException>(() => ClipChoice.Take(ClipChoice.All(database).Single())).Message, Does.Contain("imported as a Cycle"));
            database.clips[0].kind = ClipKind.Action;
            Assert.AreEqual(before, Text("Database.asset"));
        }

        [Test] public void ManyClipsAreListedAtOnce()   // DC57
        {
            string folder = $"{Folder}/Many";
            AssetDatabase.CreateFolder(Folder, "Many");
            database.import.clipFolder = folder;
            for (int i = 0; i < 500; i++) File.WriteAllText($"{folder}/Clip_{i:000}.fbx", "");
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var all = ClipChoice.All(database);
            Assert.Less(watch.ElapsedMilliseconds, 300);
            Assert.AreEqual(501, all.Count);
            Assert.AreEqual((true, "Clip_000"), (all[1].Info == null, all[1].Name));
            foreach (string file in Directory.GetFiles(folder)) File.Delete(file);
        }

        [Test] public void OneMoreDatabase_HasItsClipsToo()
        {
            var clip = Asset<AnimationClip>("Other.anim");
            var more = Asset<AnimationDatabase>("More.asset", d => { d.clips = new[] { Info(clip, 0f) }; d.more = new[] { database }; });
            database.more = new[] { more };   // each names the other
            Assert.AreEqual("Clip Other", string.Join(" ", ClipChoice.All(database).Select(c => c.Name)));
            Assert.AreEqual(more, ClipChoice.All(database)[1].Database);
        }
        #endregion

        #region The window
        [Test] public void TheWindowMakesIt()
        {
            window = ScriptableObject.CreateInstance<CatalogWindow>();
            window.Show();
            window.Begin(lists, fighter);
            Assert.IsNotNull(window.rootVisualElement.Query<Button>().Where(b => b.text == "New Attack…").First());
            CatalogMade got = null;
            var form = AttackWindow.Open(Plan(thrust, "Cut"), new Attacks(), files => { got = files; window.Take(files); });
            Assert.IsTrue(form.View.Draft.CanWarp);
            Assert.AreEqual(0f, form.Farther);
            form.View.Change(() => form.View.Draft.Extra = form.View.Draft.ModelExtra + 1f);
            Assert.AreEqual(1f, form.Farther, 0.051f);
            form.Create();
            Assert.IsNotNull(got);
            Assert.AreEqual(3f, SwingOf(moves, "Cut").range, 0.051f);
            Assert.That(window.rootVisualElement.Query<Button>().ToList().Select(b => b.text), Has.Member("Hit_Cut"), "it is in the table");
        }

        [Test] public void WhatCannotBeDropped_IsSaid_AndChangesNothing()
        {
            AssetDatabase.CreateFolder(Folder, "Clips");
            database.import.clipFolder = Folder + "/Clips/";
            var form = AttackWindow.Open(Plan(thrust, "Cut"), new Attacks(), null);
            var clip = form.View.Draft.Pieces.Single().clip;
            float blow = form.View.Draft.FirstBlow;
            form.View.Drop(slash);
            Assert.That(form.View.Details.Query<Label>().ToList().Select(l => l.text), Has.Some.Contains("no FBX"));
            Assert.AreEqual((clip, blow), (form.View.Draft.Pieces.Single().clip, form.View.Draft.FirstBlow));
        }

        [Test] public void WhatIsSelected_CanBeEdited()
        {
            var form = AttackWindow.Open(Plan(thrust, "Cut"), new Attacks(), null);
            form.View.Select(form.View.Draft.Blows[0]);
            var field = form.View.Details.Query<PropertyField>().ToList().First(f => f.bindingPath.EndsWith("width"));
            Assert.IsTrue(field.enabledInHierarchy);
            // The fields of an asset with this flag are grey, whatever the element says.
            var scratch = Resources.FindObjectsOfTypeAll<MontageAsset>().First(m => m.sections.Length == 1 && m.sections[0].name == "Selected");
            Assert.AreEqual(HideFlags.None, scratch.hideFlags & HideFlags.NotEditable);
        }

        [Test] public void TheWindowSays_WhoGetsItToo()
        {
            Asset<CatalogSample>("Fighter_Cat.asset", s => s.any = moves);
            var form = AttackWindow.Open(Plan(thrust, "Cut"), new Attacks(), null);
            Assert.That(string.Join("\n", form.rootVisualElement.Query<Label>().ToList().Select(l => l.text)), Does.Contain("Fighter_Cat fights by Moves_Rat as well"));
        }
        #endregion
    }
}

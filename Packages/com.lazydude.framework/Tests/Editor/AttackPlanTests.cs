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
            foreach (var form in Resources.FindObjectsOfTypeAll<AttackForm>()) form.Close();
            foreach (var form in Resources.FindObjectsOfTypeAll<AttackRemovalWindow>()) form.Close();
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

        #region Clips of one that exists
        AttackClips Clips(AttackSample attack)
        {
            AssetDatabase.SaveAssets();
            return new AttackClips(new Attacks(), new CatalogGraph(lists), fighter, attack);
        }

        static string Sections(MontageAsset of) => string.Join(" ", of.sections.Select(s => $"{s.name}:{s.start:0.0}-{s.end:0.0}" + (s.next == "" ? "" : ">" + s.next)));
        static float BlowOf(MontageAsset of, string section) => of.Section(section).notifies.OfType<Edge>().Single().time;

        [Test] public void ItsOwnSectionsAreWrittenAnew()   // DC59
        {
            var clips = Clips(slash);
            Assert.IsEmpty(clips.Others);
            Assert.IsFalse(clips.HasChanged);
            Assert.AreEqual("Slash Slash_2", string.Join(" ", clips.Names()));
            string before = Text("Swings_Rat.asset"), attack = Text("Hit_Slash.asset");

            var first = clips.Draft.Pieces[0];
            clips.Draft.SetStretch(first, 0f, 1.2f);
            clips.Draft.Move(clips.Draft.Blows[0], 0.3f, 0.1f);
            var third = clips.Draft.Cut(2f);
            third.speed = 2f;
            Assert.IsTrue(clips.HasChanged);
            Assert.AreEqual("Slash Slash_2 Slash_3", string.Join(" ", clips.Names()));
            clips.Save(0f);
            Assert.AreEqual("Thrust:0.0-1.5 Slash:0.0-1.2>Slash_2 Slash_2:0.0-0.8>Slash_3 Slash_3:0.8-1.5", Sections(montage));
            Assert.AreEqual(0.3f, BlowOf(montage, "Slash"), 1e-4f);
            Assert.AreEqual(2f, montage.Section("Slash_3").rate);
            Assert.AreEqual(attack, Text("Hit_Slash.asset"));
            Assert.AreNotEqual(before, Text("Swings_Rat.asset"), "it is saved");

            Undo.PerformUndo();
            Assert.AreEqual("Thrust:0.0-1.5 Slash:0.0-1.5>Slash_2 Slash_2:0.0-1.5", Sections(montage));
            AssetDatabase.SaveAssets();
            Assert.AreEqual(before, Text("Swings_Rat.asset"));
        }

        [Test] public void WhatOthersPlay_StaysAsItIs()   // DC59
        {
            var again = Asset<AttackSample>("Hit_Late_Slash.asset", a => (a.montage, a.section) = (montage, "Slash_2"));
            string before = Text("Hit_Late_Slash.asset");
            var clips = Clips(slash);
            Assert.AreEqual("Hit_Late_Slash", string.Join(" ", clips.Others));
            Assert.AreEqual("Slash_3 Slash_4", string.Join(" ", clips.Names()), "the names that it has are taken");
            clips.Draft.Move(clips.Draft.Blows[0], 0.3f, 0.1f);
            clips.Save(0f);
            Assert.AreEqual("Thrust:0.0-1.5 Slash:0.0-1.5>Slash_2 Slash_2:0.0-1.5 Slash_3:0.0-1.5>Slash_4 Slash_4:0.0-1.5", Sections(montage));
            Assert.AreEqual((0.5f, 0.7f, 0.3f), (BlowOf(montage, "Slash"), BlowOf(montage, "Slash_2"), BlowOf(montage, "Slash_3")));
            Assert.AreEqual((montage, "Slash_3"), (slash.montage, slash.section));
            Assert.AreEqual("Slash_2", again.section);
            Undo.PerformUndo();
            Assert.AreEqual(3, montage.sections.Length);
            Assert.AreEqual("Slash", slash.section);

            // Named after the attack where that is another name.
            var late = Clips(again);
            Assert.AreEqual("Hit_Slash|The section Slash", string.Join("|", late.Others));
            Assert.AreEqual("Late_Slash", late.Names().Single());
        }

        [Test] public void WhatIsNoAttack_MayPlayTheSectionsToo()
        {
            var other = Asset<CatalogSample>("Dance.asset", s => { s.any = montage; s.name = "Dance"; });
            AssetDatabase.SaveAssets();
            Assert.AreEqual("Dance", string.Join(" ", Clips(thrust).Others), "nobody knows what it plays");
            other.mistake = "Slash";
            EditorUtility.SetDirty(other);
            Assert.IsEmpty(Clips(thrust).Others, "it names a section, so it plays that one");
            Assert.AreEqual("Dance", string.Join(" ", Clips(slash).Others));
        }

        [Test] public void ItsMovesAreFitted_WhereverTheyAre()
        {
            var clips = Clips(thrust);
            Assert.AreEqual("Moves_All.Combo Moves_Rat.Thrust Moves_Rat.Late", string.Join(" ", clips.Moves.Select(m => $"{m.set.name}.{m.move.name}")));
            clips.Draft.Move(clips.Draft.Blows[0], 0.6f, 0.1f);
            clips.Save(0.5f);
            Assert.AreEqual("Hit_Thrust:2.5", Says(SwingOf(moves, "Thrust")));
            Assert.AreEqual("Hit_Slash:2.0 Hit_Thrust:1.5", Says(SwingOf(moves, "Late")));
            Assert.AreEqual("Hit_Slash:2.0 Hit_Thrust:1.5 Hit_Slash:1.0", Says(SwingOf(parent, "Combo")));
            Undo.PerformUndo();
            Assert.AreEqual("Hit_Thrust:2.0", Says(SwingOf(moves, "Thrust")));
            Assert.AreEqual("Hit_Slash:2.0 Hit_Thrust:1.0 Hit_Slash:1.0", Says(SwingOf(parent, "Combo")));
            Assert.AreEqual(0.8f, BlowOf(montage, "Thrust"), 1e-4f);

            clips = Clips(thrust);
            clips.FitMoves = false;
            clips.Draft.Move(clips.Draft.Blows[0], 0.6f, 0.1f);
            clips.Save(0.5f);
            Assert.AreEqual("Hit_Thrust:2.0", Says(SwingOf(moves, "Thrust")));
            Assert.AreEqual(0.6f, BlowOf(montage, "Thrust"), 1e-4f);
        }

        [Test] public void WhatWasChangedInTheMeantime_IsNotOverwritten()
        {
            var clips = Clips(thrust);
            clips.Draft.Move(clips.Draft.Blows[0], 0.6f, 0.1f);
            montage.Section("Thrust").rate = 1.5f;
            Assert.That(clips.Problems().Single(), Does.Contain("somewhere else in the meantime"));
            Assert.Throws<InvalidOperationException>(() => clips.Save(0f));
            Assert.AreEqual(0.8f, BlowOf(montage, "Thrust"), 1e-4f);
        }

        [Test] public void ARunThatGoesRound_StillDoes()
        {
            montage.Section("Slash_2").next = "Slash";
            montage.Section("Thrust").next = "Thrust";
            var round = Clips(slash);
            round.Draft.Move(round.Draft.Blows[0], 0.3f, 0.1f);
            round.Save(0f);
            var itself = Clips(thrust);
            itself.Draft.Cut(1f);
            itself.Save(0f);
            Assert.AreEqual("Thrust:0.0-1.0>Thrust_2 Thrust_2:1.0-1.5>Thrust_2 Slash:0.0-1.5>Slash_2 Slash_2:0.0-1.5>Slash", Sections(montage));
        }

        [Test] public void TheWindowSavesIt()
        {
            Another("Dog");
            Asset<AttackSample>("Hit_Again.asset", a => (a.montage, a.section) = (montage, "Thrust"));
            var form = AttackClipsWindow.Open(Clips(thrust), new Attacks());
            string said = string.Join("\n", form.rootVisualElement.Query<Label>().ToList().Select(l => l.text));
            Assert.That(said, Does.Contain("Fighter_Dog has this attack too").And.Contain("Hit_Again plays the same clips").And.Contain("Nothing is changed yet"));
            var save = form.rootVisualElement.Query<Button>().ToList().Single(b => b.text == "Save");
            var fit = form.rootVisualElement.Query<Toggle>().ToList().Single(t => t.text.StartsWith("It reaches"));
            Assert.IsFalse(save.enabledSelf);
            Assert.AreEqual(DisplayStyle.None, fit.style.display.value);
            form.View.Change(() => form.View.Draft.Extra = form.View.Draft.ModelExtra + 1f);
            Assert.IsTrue(save.enabledSelf);
            Assert.AreEqual(DisplayStyle.Flex, fit.style.display.value);
            Assert.That(fit.text, Does.Contain("1.00 m farther").And.Contain("moves are begun from as much farther away"));
            form.Try();
            Assert.AreEqual("Thrust_2", thrust.section);
            Assert.AreEqual(3f, SwingOf(moves, "Thrust").range, 0.051f);
            Assert.IsEmpty(Resources.FindObjectsOfTypeAll<AttackClipsWindow>());
        }
        #endregion

        #region Deleting one
        AttackRemoval Removal(AttackSample attack, AttackList order = null)
        {
            AssetDatabase.SaveAssets();
            return new AttackRemoval(new Attacks(), new CatalogGraph(lists), fighter, attack, order == null ? moves : null, order);
        }

        static string Obstacles(AttackRemoval of) => string.Join(" | ", of.Obstacles.Select(o => $"{Path.GetFileNameWithoutExtension(o.path)} {o.how}"));

        [Test] public void WhatIsStillNeeded_IsNotDeleted()   // DC60
        {
            Another("Dog");
            var removal = Removal(thrust);
            Assert.AreEqual("Moves_All does it in Combo | Moves_Dog does it in Thrust | Moves_Rat does it in Late, together with Hit_Slash. Take it out of that move first | Fighter_Dog has it as well", Obstacles(removal));
            string files = Files();
            Assert.Throws<InvalidOperationException>(() => removal.Do());
            Assert.AreEqual(files, Files());
        }

        [Test] public void AnAttackOfItsOwn_GoesWithItsMoveAndItsSections()   // DC60
        {
            Object.DestroyImmediate(Plan(thrust, "Cut").Make(0f));
            Object.DestroyImmediate(Plan(slash, "Two", "Late").Make(0f));
            moves.FindSituation("Near").afterMoves = new List<string> { "Cut", "Thrust" };
            var cut = At<AttackSample>("Hit_Cut.asset");
            var clip = cut.montage.Section("Cut").clip;
            var removal = Removal(cut);
            Assert.AreEqual("", Obstacles(removal));
            Assert.AreEqual("The move Cut of Moves_Rat | The section Cut of Swings_Rat", string.Join(" | ", removal.Goes));
            Assert.IsEmpty(removal.Notes);
            string others = string.Join(" ", new[] { "Hit_Thrust", "Hit_Slash", "Hit_Two", "Moves_All", "Fighter_Rat", "Clip" }.Select(n => Text(n + (n == "Clip" ? ".anim" : ".asset"))));

            removal.Do();
            Assert.IsNull(At<AttackSample>("Hit_Cut.asset"));
            Assert.IsNotNull(clip);
            Assert.AreEqual("Thrust Slash Slash_2 Two Two_2", string.Join(" ", montage.sections.Select(s => s.name)));
            Assert.AreEqual("Thrust Late Two", string.Join(" ", moves.moves.Select(m => m.name)));
            Assert.AreEqual("Thrust:25 Late:75 Two:75 | Late:10 Two:10", Choices(moves.FindSituation("Near")));
            Assert.AreEqual("Thrust", string.Join(" ", moves.FindSituation("Near").afterMoves));
            Assert.IsFalse(Text("Moves_Rat.asset").Contains("name: Cut"), "it is saved");
            Assert.AreEqual(others, string.Join(" ", new[] { "Hit_Thrust", "Hit_Slash", "Hit_Two", "Moves_All", "Fighter_Rat", "Clip" }.Select(n => Text(n + (n == "Clip" ? ".anim" : ".asset")))));

            // No step of Undo brings back what names a file that is gone.
            Undo.PerformUndo();
            Undo.PerformUndo();
            Assert.IsNull(moves.FindMove("Cut"));
            Assert.IsNull(montage.Section("Cut"));
        }

        [Test] public void AMontageThatNobodyElsePlays_GoesToo()
        {
            var own = Asset<MontageAsset>("Swings_Own.asset", m => m.sections = new[] { Section("Own", montage.sections[0].clip, 0.8f) });
            var hit = Asset<AttackSample>("Hit_Own.asset", a => (a.montage, a.section) = (own, "Own"));
            moves.moves.Add(Attack("Own", hit));
            moves.Changed();
            EditorUtility.SetDirty(moves);
            var removal = Removal(hit);
            Assert.AreEqual("The move Own of Moves_Rat | The montage Swings_Own, which nobody else plays", string.Join(" | ", removal.Goes));
            removal.Do();
            Assert.AreEqual("Database Fighter_Rat Hit_Slash Hit_Thrust Moves_All Moves_Rat Swings_Rat", Files());
        }

        [Test] public void SectionsThatOthersPlay_Stay()
        {
            var again = Asset<AttackSample>("Hit_Again.asset", a => (a.montage, a.section) = (montage, "Slash_2"));
            moves.moves.Add(Attack("Again", again));
            moves.Changed();
            EditorUtility.SetDirty(moves);
            var removal = Removal(again);
            Assert.AreEqual("The move Again of Moves_Rat", string.Join(" | ", removal.Goes));
            Assert.AreEqual("Slash_2 of Swings_Rat stays, played by Hit_Slash, The section Slash too.", removal.Notes.Single());
            removal.Do();
            Assert.AreEqual(3, montage.sections.Length);
        }

        [Test] public void WhatIsLeftWithoutIt_IsSaid()
        {
            var hit = Asset<AttackSample>("Hit_Own.asset", a => (a.montage, a.section) = (montage, "Thrust"));
            moves.moves.Add(Attack("Own", hit));
            moves.moves.Add(Attack("Combo", hit));   // in place of the inherited one
            moves.situations.Add(new Situation { name = "Far", endless = true, bands = { Band(2f, ("Thrust", 1f)), Band(4f, ("Own", 1f)) } });
            moves.Changed();
            EditorUtility.SetDirty(moves);
            var removal = Removal(hit);
            Assert.AreEqual("", Obstacles(removal));
            Assert.That(removal.Notes, Has.Some.Contains("In Far, from 2 m on, nothing is chosen any more").And.Some.Contains("The move Combo of Moves_All is back then"));

            moves.situations.Add(new Situation { name = "Then", when = SituationTrigger.AfterMove, afterMoves = { "Own" } });
            var heir = Asset<Moveset>("Moves_Heir.asset", s => { s.basedOn = moves; s.situations.Add(Always(("Own", 1f))); });
            Assert.AreEqual("Moves_Rat asks the situation Then only after Own. Remove it, or let it follow another move | Moves_Heir names the move Own", Obstacles(Removal(hit)));
            heir.situations[0].bands[0].choices[0].move = "Late";
            heir.Changed();
            Assert.AreEqual("Moves_Rat asks the situation Then only after Own. Remove it, or let it follow another move", Obstacles(Removal(hit)));
        }

        [Test] public void WhenTheFileCannotBeMoved_NothingIsChanged()
        {
            Object.DestroyImmediate(Plan(thrust, "Cut").Make(0f));
            string files = Files(), before = Text("Moves_Rat.asset"), sections = Text("Swings_Rat.asset");
            CatalogRemoval.toTrash = (paths, failed) => { failed.AddRange(paths); return false; };
            Assert.Throws<IOException>(() => Removal(At<AttackSample>("Hit_Cut.asset")).Do());
            Assert.AreEqual(files, Files());
            Assert.AreEqual(before, Text("Moves_Rat.asset"));
            Assert.AreEqual(sections, Text("Swings_Rat.asset"));
            Assert.IsNotNull(moves.FindMove("Cut"));
        }

        [Test] public void ThePageDeletesIt()
        {
            Object.DestroyImmediate(Plan(thrust, "Cut").Make(0f));
            window = ScriptableObject.CreateInstance<CatalogWindow>();
            window.Show();
            window.Begin(lists, fighter);
            var names = window.rootVisualElement.Query<Button>().ToList().Select(b => b.text).ToList();
            Assert.AreEqual((3, 4), (names.Count(n => n == "Clips…"), names.Count(n => n == "Delete…")), "one in every row, and that of the fighter itself");
            var cut = At<AttackSample>("Hit_Cut.asset");
            var form = AttackRemovalWindow.Open(() => cut ? Removal(cut) : null);
            Assert.That(form.rootVisualElement.Query<Label>().ToList().Select(l => l.text), Has.Member("The move Cut of Moves_Rat"));
            form.Do();
            Assert.IsNull(At<AttackSample>("Hit_Cut.asset"));
            window.Follow();
            Assert.That(window.rootVisualElement.Query<Button>().ToList().Select(b => b.text), Has.No.Member("Hit_Cut"));
        }
        #endregion

        #region One after another, without a moveset
        class Blades : DataCatalog<CatalogSample>
        {
            protected override void Describe(CatalogPage page, CatalogSample entry) => page.Table("Attacks", entry.many.OfType<AttackSample>()).New(new Attacks(), entry, "many");
            protected override bool Shows(CatalogSample entry) => entry.name.StartsWith("Blade");
        }

        [Test] public void InAList_TheNewOneComesBehindTheOther()   // DC61
        {
            var blades = new DataCatalog[] { new Blades() };
            var blade = Asset<CatalogSample>("Blade_Long.asset", s => s.many = new List<Object> { slash, thrust });
            AssetDatabase.SaveAssets();
            string before = Text("Blade_Long.asset");
            var order = new AttackList(blade, "many");
            var plan = new AttackPlan(new Attacks(), new CatalogGraph(blades), blade, order.Attacks, null, order) { Name = "Cut" };
            Assert.AreEqual(slash, plan.Like);
            Assert.IsNull(plan.Move);
            var made = plan.Make(0.5f);
            Assert.AreEqual("Hit_Slash Hit_Cut Hit_Thrust", string.Join(" ", order.Attacks.Select(a => a.name)));
            Assert.IsEmpty(made.Unused(blades));
            Undo.PerformUndo();
            Assert.AreEqual("Hit_Slash Hit_Thrust", string.Join(" ", order.Attacks.Select(a => a.name)));
            AssetDatabase.SaveAssets();
            Assert.AreEqual(before, Text("Blade_Long.asset"));
            Assert.AreEqual("Hit_Cut", string.Join(" ", made.Unused(blades).Select(f => f.name)));
            Undo.PerformRedo();
            Object.DestroyImmediate(made);

            var cut = At<AttackSample>("Hit_Cut.asset");
            AttackRemoval Of(AttackSample attack) => new AttackRemoval(new Attacks(), new CatalogGraph(blades), blade, attack, null, order);
            Assert.AreEqual("Its place in Many of Blade_Long | The sections Cut, Cut_2 of Swings_Rat", string.Join(" | ", Of(cut).Goes));
            Of(cut).Do();
            Assert.AreEqual("Hit_Slash Hit_Thrust", string.Join(" ", order.Attacks.Select(a => a.name)));
            Assert.AreEqual(before, Text("Blade_Long.asset"));
            Assert.AreEqual(3, montage.sections.Length);

            order.Set(new[] { cut = Asset<AttackSample>("Hit_Alone.asset") });
            AssetDatabase.SaveAssets();
            Assert.That(Obstacles(Of(cut)), Does.Contain("has no other one in Many"));
        }

        [Test] public void InAList_TheWindowAsksForThePlace()
        {
            var blade = Asset<CatalogSample>("Blade_Long.asset", s => s.many = new List<Object> { slash, thrust });
            AssetDatabase.SaveAssets();
            var plan = new AttackPlan(new Attacks(), new CatalogGraph(new DataCatalog[] { new Blades() }), blade, new[] { slash, thrust }, null, new AttackList(blade, "many")) { Name = "Cut" };
            CatalogMade got = null;
            var form = AttackWindow.Open(plan, new Attacks(), files => got = files);
            var place = form.rootVisualElement.Query<Toggle>().ToList().Single(t => t.text == "Behind Hit_Slash in Many");
            Assert.IsTrue(place.value);
            plan.InOrder = false;
            form.Try();
            Assert.IsNull(got);
            Assert.IsNotNull(At<AttackSample>("Hit_Cut.asset"));
            Assert.AreEqual(2, blade.many.Count);
        }

        [Test] public void VariantsFollowTheList_ButKeepWhatIsTheirOwn()
        {
            // Any list of a component will do.
            var all = Enumerable.Range(0, 4).Select(i =>
            {
                var one = new Material(Shader.Find("Hidden/InternalErrorShader"));
                AssetDatabase.CreateAsset(one, $"{Folder}/M{i}.mat");
                return (Object)one;
            }).ToArray();
            GameObject Prefab(string name, GameObject of, params int[] own)
            {
                var body = of ? (GameObject)PrefabUtility.InstantiatePrefab(of) : new GameObject(name, typeof(MeshRenderer));
                if (own.Length > 0) body.GetComponent<MeshRenderer>().sharedMaterials = own.Select(i => (Material)all[i]).ToArray();
                var made = PrefabUtility.SaveAsPrefabAsset(body, $"{Folder}/{name}.prefab");
                Object.DestroyImmediate(body);
                return made;
            }
            static string Of(GameObject body) => string.Join(" ", body.GetComponent<MeshRenderer>().sharedMaterials.Select(m => m ? m.name : "none"));
            var sword = Prefab("Sword", null, 0, 1);
            var follows = Prefab("Follows", sword);
            var own = Prefab("Own", sword, 0, 2);     // only the second one is its own
            var further = Prefab("Further", own);
            var list = new AttackList(sword.GetComponent<MeshRenderer>(), "m_Materials");
            Assert.AreEqual("Follows", string.Join(" ", list.Followers.Select(f => f.name)));
            Assert.AreEqual("Own Sword", string.Join(" ", list.Files.Select(f => f.name).OrderBy(n => n)));
            list.Set(list.With(all[3], all[0]));
            Assert.AreEqual("M0 M3 M1|M0 M3 M1|M0 M2|M0 M2", string.Join("|", new[] { sword, follows, own, further }.Select(Of)));
            Undo.PerformUndo();
            foreach (var one in new[] { sword, own }) CatalogTwins.Save(one);
            Assert.AreEqual("M0 M1|M0 M1|M0 M2|M0 M2", string.Join("|", new[] { sword, follows, own, further }.Select(Of)));
            list.Set(list.Attacks.Skip(1));
            Assert.AreEqual("M1|M1|M0 M2|M0 M2", string.Join("|", new[] { sword, follows, own, further }.Select(Of)));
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
            form.Try();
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

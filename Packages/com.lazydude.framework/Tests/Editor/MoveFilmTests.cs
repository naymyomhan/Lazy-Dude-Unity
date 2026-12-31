using System;
using System.Collections.Generic;
using System.Linq;
using LazyDude.AI;
using LazyDude.AI.EditorTools;
using LazyDude.Animation;
using LazyDude.Gameplay;
using LazyDude.Tags;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace LazyDude.Tests
{
    /// <summary>A move as the Moveset window plays it: VW3 and VW4 of the spec of the windows that show.</summary>
    public class MoveFilmTests
    {
        class Attack : AttackAsset { }

        class Films : MoveFilms
        {
            public MovePlay? hop;
            protected internal override GameplayTag GoesOn => Chain;
            protected internal override IReadOnlyList<GameplayTag> IsFree => new[] { Over };
            protected internal override MovePlay? Plays(GameObject entry, StateTask move) => move is HopMove ? hop : null;
        }

        static readonly GameplayTag Chain = new GameplayTag("Event.Chain"), Over = new GameplayTag("Event.Over");

        readonly List<Object> made = new List<Object>();
        readonly Films films = new Films();
        AnimationDatabase database;
        GameObject fighter;

        [SetUp] public void SetUp()
        {
            database = Make<AnimationDatabase>("Clips");
            fighter = new GameObject("Fighter");
            made.Add(fighter);
            var player = fighter.AddComponent<MontagePlayer>();
            using var serialized = new UnityEditor.SerializedObject(player);
            serialized.FindProperty("database").objectReferenceValue = database;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            films.hop = null;
        }

        [TearDown] public void TearDown()
        {
            foreach (var thing in made) if (thing) Object.DestroyImmediate(thing);
            made.Clear();
        }

        T Make<T>(string name) where T : ScriptableObject
        {
            var asset = ScriptableObject.CreateInstance<T>();
            asset.name = name;
            made.Add(asset);
            return asset;
        }

        AnimationClip Clip(string name, float length)
        {
            var clip = new AnimationClip { name = name };
            made.Add(clip);
            database.clips = database.clips.Append(new ClipInfo { name = name, clip = clip, length = length, loop = name == "Walk" }).ToArray();
            return clip;
        }

        Attack Blow(string name, float length, float rate, params AnimNotify[] notifies)
        {
            var montage = Make<MontageAsset>("AM_" + name);
            montage.sections = new[] { new MontageSection { name = "Swing", clip = Clip(name, length), end = length, rate = rate, notifies = notifies } };
            var attack = Make<Attack>(name);
            attack.montage = montage;
            return attack;
        }

        static WeaponTraceNotify Cuts(float from, float lasts) => new WeaponTraceNotify { time = from, duration = lasts };
        static EventNotify Sends(GameplayTag tag, float at) => new EventNotify { tag = tag, time = at };
        MoveFilm Of(StateTask move) => MoveFilm.Of(move, fighter, new MoveFilms[] { films });
        static string Told(MoveFilm film) => string.Join(", ", film.Phases.Select(p => FormattableString.Invariant($"{p.phase} {p.to:0.00}")));

        [Test] public void AttacksInATableAreOnOneScale()
        {
            var table = new LazyDude.EditorTools.CatalogTable<AttackAsset>("Attacks", new AttackAsset[] { Blow("Short", 1f, 1f, Cuts(0.4f, 0.1f)), Blow("Long", 2f, 1f, Cuts(1f, 0.2f)) }, null);
            var strips = table.Times().Build().Query(className: "move-strip").ToList();
            float[] Ends(int strip) => strips[strip].Children().Select(p => p.style.left.value.value + p.style.width.value.value).ToArray();
            Assert.That(Ends(0), Is.EqualTo(new[] { 20f, 25f, 50f }).Within(0.1f), "wound up, hit, open");
            Assert.That(Ends(1), Is.EqualTo(new[] { 50f, 60f, 100f }).Within(0.1f));
        }

        [Test] public void VW3_ItWindsUpHitsAndIsOpen([Values(0.5f, 1f, 2f)] float rate)
        {
            var film = Of(new AttackMove { attack = Blow("Cut", 2f, rate, Cuts(0.6f, 0.2f), Sends(Over, 1.4f)) });
            float end = Mathf.Min(2f / rate, 1.4f / rate + 0.35f);
            Assert.That(Told(film), Is.EqualTo(FormattableString.Invariant($"WindsUp {0.6f / rate:0.00}, Hits {0.8f / rate:0.00}, Open {1.4f / rate:0.00}, Free {end:0.00}")));
            Assert.That(film.Shots[0].ClipTimeAt(0.6f / rate), Is.EqualTo(0.6f).Within(1e-4f));
        }

        [Test] public void VW3_WithoutAnEventItIsOpenToTheEnd()
            => Assert.That(Told(Of(new AttackMove { attack = Blow("Cut", 1f, 1f, Cuts(0.4f, 0.1f), Cuts(0.45f, 0.2f)) })), Is.EqualTo("WindsUp 0.40, Hits 0.65, Open 1.00"), "windows that overlap are one");

        [Test] public void VW3_WhatHasAClockOfItsOwnHitsLater()
        {
            var ground = Make<AreaAsset>("Quake");
            (ground.warns, ground.times, ground.comesEvery) = (0.3f, 2, 0.4f);
            var film = Of(new AttackMove { attack = Blow("Slam", 2f, 1f, new AreaWindow { area = ground, time = 0.5f, duration = 0.1f }) });
            Assert.That(film.Blows.Select(b => b.from), Is.EqualTo(new[] { 0.8f, 1.2f }).Within(1e-3f));
        }

        [Test] public void VW3_WhatStillHangsInTheAirStrikesWhenItIsFreeAgain()
        {
            var ground = Make<AreaAsset>("Quake");
            ground.warns = 1.5f;
            var film = Of(new AttackMove { attack = Blow("Slam", 2f, 1f, new AreaWindow { area = ground, time = 0.5f, duration = 0.1f }, Cuts(1.2f, 0.2f), Sends(Over, 1f)) });
            Assert.That(film.Blows.Single().from, Is.EqualTo(2f).Within(1e-3f), "its blade does not come any more");
            Assert.That((film.FreeAt, film.Length > 2f), Is.EqualTo((1f, true)));
        }

        [Test] public void VW4_WhatIsHeldRepeatsItself()
        {
            var guard = Make<MontageAsset>("AM_Guard");
            guard.sections = new[] { new MontageSection { name = "Guard", clip = Clip("Guard", 0.5f), end = 0.5f, next = "Guard" } };
            films.hop = new MovePlay(guard, "Guard");
            Assert.That(Of(new HopMove()).Repeats, Is.True);
        }

        [Test] public void VW4_AComboGoesTheWayThatComesMostOften_FromWhereTheNextOneBegins()
        {
            var first = Blow("First", 2f, 1f, Cuts(0.5f, 0.1f), Sends(Chain, 1f), Sends(Over, 1.5f));
            var often = Blow("Often", 1f, 2f, Cuts(0.4f, 0.2f));
            var film = Of(new AttackMove
            {
                attack = first,
                followUps = new[] { new FollowUpAttack { attack = Blow("Seldom", 1f, 1f, Cuts(0.3f, 0.1f)), chance = 20f }, new FollowUpAttack { after = first, attack = often, chance = 60f } },
            });
            Assert.That(film.Attacks, Is.EqualTo(new (AttackAsset, float)[] { (first, 100f), (often, 60f) }));
            Assert.That(Told(film), Is.EqualTo("WindsUp 0.50, Hits 0.60, WindsUp 1.20, Hits 1.30, Open 1.50"));
            Assert.That((film.At(0.99f).clip.name, film.At(1.01f).clip.name), Is.EqualTo(("First", "Often")));
        }

        [Test] public void VW4_TheGameSaysWhatOtherMovesPlay()
        {
            var hop = Make<MontageAsset>("AM_Hop");
            hop.sections = new[] { new MontageSection { name = "Left", clip = Clip("HopLeft", 1f), end = 1f }, new MontageSection { name = "Back", clip = Clip("HopBack", 0.6f), end = 0.6f } };
            films.hop = new MovePlay(hop, "Back");
            var film = Of(new HopMove());
            Assert.That((film.Shots.Single().clip.name, Told(film), film.WhyNot), Is.EqualTo(("HopBack", "Free 0.60", (string)null)));
            films.hop = new MovePlay(Clip("Walk", 1.2f));
            film = Of(new HopMove());
            Assert.That((film.Repeats, film.Length), Is.EqualTo((true, 1.2f)));
        }

        [Test] public void VW4_WithoutAPictureItSaysWhy()
        {
            Assert.That(Of(new HopMove()).WhyNot, Is.Not.Empty);
            Assert.That(Of(new AttackMove()).WhyNot, Is.EqualTo("It has no attack yet."));
            Assert.That(Of(new AttackMove { attack = Make<Attack>("Bare") }).WhyNot, Is.EqualTo("Bare plays nothing."));
            Assert.That(Of(null).Shots, Is.Empty);
            Assert.That(MoveFilm.Of(new HopMove(), null, new MoveFilms[] { films }).WhyNot, Is.Not.Empty);
        }

        [Test] public void VW4_TheWindowShowsWhatIsSelected()
        {
            var set = Make<Moveset>("Set");
            set.moves.Add(new Move { name = "Cut", does = new AttackMove { attack = Blow("Cut", 1f, 1f, Cuts(0.4f, 0.1f)) } });
            set.moves.Add(new Move { name = "Rest", does = new WaitTask() });
            set.situations.Add(new Situation { name = "Usual", endless = true, bands = { new MoveBand { until = 2f, choices = { new MoveChoice { move = "Cut", weight = 1f } } } } });
            set.Changed();
            var window = MovesetWindow.Open(set, "Rest");
            try { window.Select("Cut"); window.Select("Usual"); }
            finally { window.Close(); }
        }
    }
}

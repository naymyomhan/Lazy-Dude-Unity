using System;
using System.Collections.Generic;
using System.Linq;
using LazyDude.Animation;
using LazyDude.Animation.EditorTools;
using LazyDude.Gameplay;
using LazyDude.Tags;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LazyDude.Tests
{
    /// <summary>What a new attack becomes that is made from another one: DC41 and DC43 to DC46 of the spec of the Data Catalog.</summary>
    public class RunDraftTests
    {
        [Serializable] class Edge : AnimNotifyState, ISweepNotify { public float damage = 1f; (string start, string end) ISweepNotify.Edge => ("Hilt", "Tip"); }

        readonly List<Object> made = new List<Object>();
        AnimationDatabase database;

        T Keep<T>(T item) where T : Object { made.Add(item); return item; }

        [SetUp] public void SetUp() => database = Keep(ScriptableObject.CreateInstance<AnimationDatabase>());

        [TearDown] public void TearDown()
        {
            foreach (var item in made) if (item) Object.DestroyImmediate(item);
            made.Clear();
        }

        // A clip that goes ahead evenly.
        ClipInfo Clip(string name, float length, float metres = 0f)
        {
            var clip = Keep(new AnimationClip { name = name });
            clip.SetCurve("", typeof(Transform), "localPosition.x", AnimationCurve.Linear(0f, 0f, length, 1f));
            var info = new ClipInfo { name = name, clip = clip, length = length, rootSampleRate = 1f / length, rootPositions = new[] { Vector3.zero, Vector3.forward * metres }, rootYaw = new[] { 0f, 0f } };
            database.clips = database.clips.Append(info).ToArray();
            return info;
        }

        MontageAsset Montage(params MontageSection[] sections)
        {
            var montage = Keep(ScriptableObject.CreateInstance<MontageAsset>());
            montage.sections = sections;
            return montage;
        }

        static TagWindowNotify Armor(float from, float to) => new TagWindowNotify { time = from, duration = to - from, tags = new GameplayTagContainer(new GameplayTag("State.Armor")) };
        static EventNotify Event(float at, string tag) => new EventNotify { time = at, tag = new GameplayTag(tag) };
        static MotionWarpWindow Warp(float from, float to, float metres, bool turns) => new MotionWarpWindow { target = "T", time = from, duration = to - from, maxDistance = metres, rotation = turns ? WarpRotation.MatchTarget : WarpRotation.Keep };

        // One clip of 2 s that goes 2 m: turns until 0.5, hits at 0.8 to 0.9.
        MontageAsset Slash() => Montage(new MontageSection
        {
            name = "Slash", clip = Clip("Slash", 2f, 2f).clip, end = 1.8f,
            notifies = new AnimNotify[] { new TrackTargetWindow { duration = 0.5f }, Warp(0f, 0.5f, 1.5f, true), Armor(0.4f, 1f), Warp(0.5f, 0.8f, 0.9f, false), Event(0.74f, "Event.Cue"), new Edge { time = 0.8f, duration = 0.1f, damage = 3f }, Event(1.2f, "Event.Chain") }
        });

        // The same clip in three speeds, then another one from the air.
        MontageAsset Slam()
        {
            var clip = Clip("Slam", 2f, 1f).clip;
            var land = Clip("Land", 1f).clip;
            return Montage(
                new MontageSection { name = "Slam", clip = clip, end = 0.6f, next = "Slam_2", notifies = new AnimNotify[] { new TrackTargetWindow { duration = 0.6f }, Warp(0f, 0.6f, 0.8f, true) } },
                new MontageSection { name = "Slam_2", clip = clip, start = 0.6f, end = 0.7f, rate = 0.25f, next = "Slam_3", notifies = new AnimNotify[] { new TrackTargetWindow { time = 0.6001f, duration = 0.05f }, Warp(0.6001f, 0.7f, 0.5f, true) } },
                new MontageSection { name = "Slam_3", clip = clip, start = 0.7f, end = 1.2f, next = "Slam_4", ownBlend = true, blendIn = 0.05f, notifies = new AnimNotify[] { new MotionWarpWindow { target = "T", time = 0.7001f, duration = 0.4999f, maxDistance = 4f, height = true, above = 3f, rotation = WarpRotation.Keep, climb = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f) } } },
                new MontageSection { name = "Slam_4", clip = land, end = 0.9f, notifies = new AnimNotify[] { new MotionWarpWindow { target = "T", duration = 0.2f, maxDistance = 1f, height = true }, Event(0.04f, "Event.Cue"), new Edge { time = 0.1f, duration = 0.1f }, new Edge { time = 0.1f, duration = 0.15f, damage = 2f }, Event(0.5f, "Event.Chain") } });
        }

        MontageAsset Shot() => Montage(new MontageSection
        {
            name = "Shot", clip = Clip("Shot", 1.5f).clip, end = 1.5f, rate = 1.2f,
            notifies = new AnimNotify[] { new TrackTargetWindow { duration = 0.4f }, new LaunchWindow { time = 0.7f, duration = 0.3f, count = 3, spread = 40f, projectile = Keep(ScriptableObject.CreateInstance<ProjectileAsset>()) } }
        });

        RunDraft Draft(MontageAsset montage) => new RunDraft(montage, montage.sections[0].name, database);

        static string Text(AnimNotify notify)
        {
            string text = $"{notify.GetType().Name} {notify.time:0.000}";
            if (notify is AnimNotifyState window) text += $"-{window.End:0.000}";
            if (notify is MotionWarpWindow warp) text += $" {warp.maxDistance:0.00}m {warp.rotation} {warp.translation} {(warp.height ? $"up {warp.above}" : "")} {warp.climb.length}";
            if (notify is EventNotify e) text += " " + e.tag;
            if (notify is Edge edge) text += $" {edge.damage}";
            if (notify is LaunchWindow launch) text += $" {launch.count} {launch.spread} {(bool)launch.projectile}";
            return text;
        }

        static void AreEqual(MontageSection[] wanted, MontageSection[] got)
        {
            Assert.AreEqual(wanted.Length, got.Length);
            for (int i = 0; i < got.Length; i++)
            {
                var (a, b) = (wanted[i], got[i]);
                Assert.AreEqual((a.name, a.clip, a.next, a.ownBlend, a.blendIn), (b.name, b.clip, b.next, b.ownBlend, b.blendIn));
                Assert.AreEqual(a.start, b.start, 1e-4f);
                Assert.AreEqual(a.end, b.end, 1e-4f);
                Assert.AreEqual(a.rate, b.rate, 1e-4f);
                Assert.AreEqual(a.notifies.Length, b.notifies.Length, string.Join("\n", b.notifies.Select(Text)));
                foreach (var (one, other) in a.notifies.OrderBy(n => n.time).ThenBy(Text).Zip(b.notifies.OrderBy(n => Mathf.Round(n.time * 1000f)).ThenBy(Text), (x, y) => (x, y)))
                {
                    Assert.AreEqual(one.GetType(), other.GetType());
                    Assert.AreEqual(one.time, other.time, 2e-4f, Text(one));
                    if (one is AnimNotifyState w) Assert.AreEqual(w.End, ((AnimNotifyState)other).End, 2e-4f, Text(one));
                    if (one is MotionWarpWindow m) Assert.AreEqual(m.maxDistance, ((MotionWarpWindow)other).maxDistance, 2e-3f, Text(one));
                    Assert.AreEqual(Text(one).Split(' ').Skip(3).Prepend(one.GetType().Name), Text(other).Split(' ').Skip(3).Prepend(other.GetType().Name));
                }
            }
        }

        [Test] public void Without_a_change_it_is_the_model([Values("Slash", "Slam", "Shot")] string which)
        {
            var montage = which == "Slash" ? Slash() : which == "Slam" ? Slam() : Shot();
            var draft = Draft(montage);
            Assert.IsEmpty(draft.Problems());
            AreEqual(montage.sections, draft.Build(which));
            Assert.AreEqual("New New_2 New_3 New_4".Split(' ').Take(montage.sections.Length), draft.Build("New").Select(s => s.name));
        }

        [Test] public void What_a_section_never_plays_is_left_out()
        {
            var montage = Slash();
            montage.sections[0].start = 0.1f;
            montage.sections[0].notifies = new AnimNotify[] { Event(0.05f, "Event.Early"), new Edge { time = 0.8f, duration = 0.1f }, Armor(1.7f, 2f), Event(1.9f, "Event.Late") };
            var built = Draft(montage).Build("A")[0];
            Assert.AreEqual("Edge 0.800-0.900 1, TagWindowNotify 1.700-1.800", string.Join(", ", built.notifies.Select(Text)));
        }

        [Test] public void Another_clip_takes_everything_along_to_its_blow()
        {
            var draft = Draft(Slash());
            var piece = draft.Exchange(draft.Pieces[0], Clip("Faster", 1.4f, 1f), _ => 0.63f);
            Assert.AreEqual((0f, 1.4f, 1f), (piece.from, piece.to, piece.speed));
            var built = draft.Build("New").Single();
            Assert.IsTrue(draft.Blows.Single().found);
            var texts = built.notifies.Select(Text).ToList();
            Assert.Contains("Edge 0.600-0.700 3", texts);
            Assert.Contains("EventNotify 0.540 Event.Cue", texts);
            Assert.Contains("EventNotify 1.000 Event.Chain", texts);
            Assert.Contains("TagWindowNotify 0.200-0.800", texts, "from as long before the aim stays to as long after the blow");
            Assert.Contains("TrackTargetWindow 0.000-0.300", texts, "it stays as long before the blow as it did");
            Assert.AreEqual("0.000-0.300 0.300-0.600", string.Join(" ", built.notifies.OfType<MotionWarpWindow>().Select(w => $"{w.time:0.000}-{w.End:0.000}")));
        }

        [Test] public void Nothing_leaves_a_clip_that_is_too_short()
        {
            var draft = Draft(Slash());
            draft.Exchange(draft.Pieces[0], Clip("Short", 0.5f), _ => 0.1f);
            var built = draft.Build("New").Single();
            Assert.IsEmpty(draft.Problems());
            Assert.AreEqual(0, built.notifies.Count(n => n.time < 0f || n.time > 0.5f || n is AnimNotifyState w && w.End > 0.5001f));
            Assert.AreEqual(1, built.notifies.Count(n => n is EventNotify { tag: var t } && t == new GameplayTag("Event.Chain")), "it can still be followed by the next one");
            Assert.IsFalse(built.notifies.Any(n => n is TrackTargetWindow), "it hits before it could turn");
        }

        [Test] public void A_clip_in_which_nobody_finds_a_blow_keeps_its_time()
        {
            var draft = Draft(Slash());
            draft.Exchange(draft.Pieces[0], Clip("Other", 3f), _ => null);
            Assert.AreEqual(0.8f, draft.TimeOf(draft.Blows[0]).from, 1e-4f);
            Assert.IsFalse(draft.Blows[0].found);
        }

        [Test] public void All_pieces_of_a_clip_are_exchanged_together()
        {
            var draft = Draft(Slam());
            Assert.AreEqual(0.6f + 0.4f + 0.5f + 0.1f, draft.TimeOf(draft.Blows[0]).from, 1e-3f);
            draft.Exchange(draft.Pieces[1], Clip("Up", 1f), _ => null);
            Assert.AreEqual("Up Land", string.Join(" ", draft.Pieces.Select(p => p.clip.name)));
            Assert.AreEqual(1.1f, draft.TimeOf(draft.Blows[0]).from, 1e-3f, "the blow of the other clip goes along with it");
            Assert.AreEqual(2, draft.Blows.Count);
            Assert.AreEqual(1, draft.Build("New")[0].notifies.OfType<TrackTargetWindow>().Count(), "what the cuts parted is one again");
        }

        [Test] public void Blows_at_the_same_time_stay_together()
        {
            var draft = Draft(Slam());
            draft.Exchange(draft.Pieces[3], Clip("Down", 1f), w => ((Edge)w).damage == 1f ? 0.43f : 9f);
            Assert.AreEqual("0.400-0.500 0.400-0.550", string.Join(" ", draft.Blows.Select(b => $"{b.from:0.000}-{b.to:0.000}")));
        }

        [Test] public void Dragging_the_blow_moves_what_belongs_to_it()
        {
            var draft = Draft(Slash());
            draft.Move(draft.Blows[0], 1.1f, 0.2f);
            var texts = draft.Build("New")[0].notifies.Select(Text).ToList();
            Assert.Contains("Edge 1.100-1.300 3", texts);
            Assert.Contains("EventNotify 1.040 Event.Cue", texts);
            Assert.Contains("EventNotify 1.600 Event.Chain", texts);
            Assert.Contains("TrackTargetWindow 0.000-0.800", texts);
            Assert.Contains("TagWindowNotify 0.700-1.400", texts);
        }

        [Test] public void What_was_put_somewhere_stays_there()
        {
            var draft = Draft(Slash());
            draft.Aimed = 0.3f;
            var cue = draft.Others.Single(o => o.notify is EventNotify { tag: var t } && t == new GameplayTag("Event.Cue"));
            draft.Move(cue, 0.1f, 0f);
            draft.Move(draft.Blows[0], 1.1f, 0.1f);
            var texts = draft.Build("New")[0].notifies.Select(Text).ToList();
            Assert.Contains("EventNotify 0.100 Event.Cue", texts);
            Assert.Contains("TrackTargetWindow 0.000-0.300", texts);
            Assert.Contains("EventNotify 1.500 Event.Chain", texts);
            draft.StartOver();
            Assert.AreEqual(0.5f, draft.Aimed, 1e-4f);
            Assert.AreEqual(0.8f, draft.TimeOf(draft.Blows[0]).from, 1e-4f);
        }

        [Test] public void A_cut_lets_a_part_play_slower()
        {
            var draft = Draft(Slash());
            Assert.IsNull(draft.Cut(0.01f), "too near to the start");
            var second = draft.Cut(0.4f);
            Assert.AreEqual(2, draft.Build("New")[0].notifies.OfType<AnimNotifyState>().Count(), "turns and goes");
            second.speed = 0.5f;
            var built = draft.Build("New");
            Assert.AreEqual("New>New_2, New_2>", string.Join(", ", built.Select(s => $"{s.name}>{s.next}")));
            Assert.AreEqual("0.0-0.4 x1, 0.4-1.8 x0.5", string.Join(", ", built.Select(s => $"{s.start:0.0}-{s.end:0.0} x{s.rate}")));
            var texts = built[1].notifies.Select(Text).ToList();
            Assert.Contains("Edge 0.800-0.900 3", texts, "the blow stays at its moment of the clip");
            Assert.Contains("EventNotify 0.770 Event.Cue", texts, "as long before the blow as a player sees it");
            Assert.AreEqual("0.000-0.400", string.Join(" ", built[0].notifies.OfType<TrackTargetWindow>().Select(w => $"{w.time:0.000}-{w.End:0.000}")));
            Assert.AreEqual("0.400-0.650", string.Join(" ", built[1].notifies.OfType<TrackTargetWindow>().Select(w => $"{w.time:0.000}-{w.End:0.000}")));
            Assert.AreEqual(0.4f + 1.4f / 0.5f, draft.Length, 1e-4f);
        }

        [Test] public void A_blow_over_a_cut_is_said()
        {
            var draft = Draft(Slash());
            draft.Cut(0.85f);
            Assert.That(draft.Problems().Single(), Does.Contain("0.80 s goes over a cut"));
            draft.Move(draft.Blows[0], 0.9f, 0.1f);
            Assert.IsEmpty(draft.Problems());
        }

        [Test] public void Two_clips_with_a_blow_each()
        {
            var draft = Draft(Slash());
            var second = draft.Add(draft.Pieces[0], Clip("Back", 1f, 0.5f));
            Assert.AreEqual(1.8f, draft.Begins(second), 1e-4f);
            var blow = draft.AddBlow(2.2f);
            Assert.AreEqual((second, 0.4f), (blow.piece, Mathf.Round(blow.from * 100f) / 100f));
            var built = draft.Build("New");
            Assert.AreEqual("Edge 0.400-0.500 3", Text(built[1].notifies.OfType<Edge>().Single()));
            Assert.AreEqual("EventNotify 0.800 Event.Chain", Text(built[1].notifies.OfType<EventNotify>().Single()), "it can be followed after the last blow");
            Assert.AreEqual(1, built[0].notifies.OfType<EventNotify>().Count());
            draft.Remove(second);
            AreEqual(Slash().sections.Select(s => { s.clip = draft.Pieces[0].clip; return s; }).ToArray(), draft.Build("Slash"));
        }

        [Test] public void What_belongs_to_a_clip_that_was_taken_out_goes_with_it()
        {
            var draft = Draft(Slam());
            draft.Remove(draft.Pieces[3]);
            Assert.IsEmpty(draft.Blows);
            Assert.That(draft.Problems().Single(), Does.Contain("no blow"));
            Assert.IsNotNull(draft.AddBlow(0.8f));
            Assert.IsEmpty(draft.Problems());
        }

        #region Metres and height
        [Test] public void The_metres_are_shared_between_the_windows()
        {
            var draft = Draft(Slash());
            // By itself it goes 0.8 m in 0.8 s; the windows let it go 2.4 m.
            Assert.AreEqual(1.6f, draft.ModelExtra, 1e-3f);
            var (own, most) = draft.Reach();
            Assert.AreEqual(0.8f, own, 0.02f);
            Assert.AreEqual(2.4f, most, 0.05f);
            draft.Extra = 3f;
            Assert.AreEqual(3.8f, draft.Reach().atMost, 0.05f);
            Assert.AreEqual(3.8f, draft.Build("New")[0].notifies.OfType<MotionWarpWindow>().Sum(w => w.maxDistance), 1e-2f);
            draft.Extra = 0f;
            Assert.AreEqual(0.8f, draft.Reach().atMost, 0.05f);
        }

        [Test] public void The_sum_stays_over_a_cut_and_one_piece_can_have_its_own()
        {
            var draft = Draft(Slash());
            draft.Extra = 2f;
            draft.Cut(0.25f).speed = 0.5f;
            Assert.AreEqual(2.8f, draft.Reach().atMost, 0.05f);
            draft.Pieces[1].closer = 5f;
            Assert.AreEqual(0.25f + 2f + 0.55f + 5f, draft.Build("New").Sum(s => s.notifies.OfType<MotionWarpWindow>().Sum(w => w.maxDistance)), 0.02f);
        }

        [Test] public void A_run_without_a_limit_gets_one_when_it_is_told()
        {
            var montage = Slash();
            foreach (var warp in montage.sections[0].notifies.OfType<MotionWarpWindow>()) warp.maxDistance = 0f;
            var draft = Draft(montage);
            Assert.IsTrue(draft.Unlimited);
            Assert.IsTrue(float.IsPositiveInfinity(draft.Reach().atMost));
            AreEqual(montage.sections, draft.Build("Slash"));
            draft.Extra = 1f;
            Assert.AreEqual(1.8f, draft.Reach().atMost, 0.05f);
        }

        [Test] public void Without_a_target_it_cannot_come_closer()
        {
            var draft = Draft(Shot());
            Assert.IsFalse(draft.CanWarp);
            Assert.IsTrue(Draft(Slash()).CanWarp);
        }

        [Test] public void A_piece_rises_and_the_next_one_comes_down()
        {
            var draft = Draft(Slash());
            var second = draft.Cut(0.6f);
            var first = draft.Pieces[0];
            (first.ownHeight, first.above) = (true, 3f);
            (second.ownHeight, second.above) = (true, 0f);
            Assert.AreEqual(3f, draft.HeightOf(first));
            var built = draft.Build("New");
            var up = built[0].notifies.OfType<MotionWarpWindow>().Single();
            var down = built[1].notifies.OfType<MotionWarpWindow>().Single();
            Assert.AreEqual((true, 3f, WarpRotation.MatchTarget, "T"), (up.height, up.above, up.rotation, up.target));
            Assert.AreEqual((true, 0f, WarpRotation.Keep), (down.height, down.above, down.rotation));
            Assert.AreEqual(0f, up.time, 1e-4f);
            Assert.AreEqual(0.6f, up.End, 1e-4f);
            Assert.Greater(up.climb.Evaluate(0.5f), 0.6f, "it rises fast and slows down");
            Assert.Less(down.climb.Evaluate(0.5f), 0.4f, "it falls faster and faster");
            Assert.IsNull(up.Problem);
            var way = MontagePicture.Way(RunDraft.Played(built), database, 1f);
            Assert.AreEqual(3f, way.OrderBy(w => Mathf.Abs(w.time - 0.6f)).First().place.y, 0.05f);
            Assert.AreEqual(0f, way[^1].place.y, 0.05f);
            // As much farther than the clip as before: 1 m and a third of 0.6 m until the cut, the rest behind it.
            Assert.AreEqual(0.6f + 1.2f, up.maxDistance, 0.01f);
            Assert.AreEqual(1.2f + 0.4f, down.maxDistance, 0.01f);
        }

        [Test] public void The_height_of_the_model_is_known_and_can_be_taken_away()
        {
            var draft = Draft(Slam());
            Assert.AreEqual("- - 3 0", string.Join(" ", draft.Pieces.Select(p => draft.HeightOf(p) is { } h ? $"{h}" : "-")));
            draft.Pieces[2].ownHeight = true;
            draft.Pieces[3].ownHeight = true;
            Assert.IsFalse(draft.Build("New").Any(s => s.notifies.OfType<MotionWarpWindow>().Any(w => w.height)));
        }
        #endregion
    }
}

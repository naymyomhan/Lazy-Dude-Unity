using System.Collections.Generic;
using System.Linq;
using LazyDude.Animation;
using LazyDude.Animation.EditorTools;
using LazyDude.Tags;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Playables;

namespace LazyDude.Tests
{
    public class MontageTests
    {
        class Owner : MonoBehaviour, IGameplayTagOwner { public GameplayTagCounter Tags { get; } = new GameplayTagCounter(); }

        class Archer : MonoBehaviour, IWarpAimer
        {
            public readonly List<float> aims = new List<float>();
            public void TakeAim(float metres) => aims.Add(metres);
        }

        class Probe : AnimNotifyState
        {
            public List<string> log;
            public string id;
            public System.Action onBegin;
            public override object OnBegin(in NotifyContext context) { log.Add($"+{id} {context.FrameFraction:0.00}"); onBegin?.Invoke(); return id; }
            public override void OnEnd(in NotifyContext context, object state) => log.Add($"-{state} {context.FrameFraction:0.00}");
        }

        readonly List<Object> made = new List<Object>();
        readonly List<string> log = new List<string>();
        MontagePlayer player;
        Owner owner;
        AnimatorGraph graph;

        T Keep<T>(T item) where T : Object { made.Add(item); return item; }

        AnimationClip Clip(float length)
        {
            var clip = Keep(new AnimationClip());
            clip.SetCurve("", typeof(Transform), "localPosition.x", AnimationCurve.Linear(0f, 0f, length, 1f));
            return clip;
        }

        MontageAsset Montage(params (string name, float length, string next)[] sections)
        {
            var montage = Keep(ScriptableObject.CreateInstance<MontageAsset>());
            montage.sections = sections.Select(s => new MontageSection { name = s.name, clip = Clip(s.length), end = s.length, next = s.next }).ToArray();
            return montage;
        }

        [SetUp] public void Make()
        {
            log.Clear();
            var controller = Keep(new AnimatorController());
            controller.AddLayer("Base");
            controller.layers[0].stateMachine.AddState("Idle").motion = Clip(1f);
            var body = Keep(new GameObject("Montage test"));
            body.AddComponent<Animator>().runtimeAnimatorController = controller;
            graph = body.AddComponent<AnimatorGraph>();
            owner = body.AddComponent<Owner>();
            player = body.AddComponent<MontagePlayer>();
            var serialized = new SerializedObject(player);
            serialized.FindProperty("graph").objectReferenceValue = graph;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            player.EventReceived += tag => log.Add(tag.ToString());
        }

        [TearDown] public void Clean()
        {
            foreach (var played in made.OfType<GameObject>().Where(g => g).Select(g => g.GetComponent<AnimatorGraph>())) if (played && played.Graph.IsValid()) played.Graph.Destroy();
            foreach (var item in made) if (item) Object.DestroyImmediate(item);
            made.Clear();
        }

        [Test] public void ACopyOfARunningCharacterPlaysTheSameController()
        {
            Assert.AreEqual(1, graph.Controller.GetLayerCount());
            var copy = Keep(Object.Instantiate(graph.gameObject)).GetComponent<AnimatorGraph>();
            Assert.AreEqual(1, copy.Controller.GetLayerCount());
            Assert.IsFalse(copy.Graph.Equals(graph.Graph));
        }

        void Run(float seconds, float dt = 0.1f)
        {
            for (int i = 0, n = Mathf.RoundToInt(seconds / dt); i < n; i++) player.Tick(dt);
        }

        [Test] public void Aims_as_long_as_the_window_is_open([Values(0.07f, 0.033f, 0.008f)] float dt)
        {
            var archer = owner.gameObject.AddComponent<Archer>();
            var montage = Montage(("A", 1f, ""));
            montage.sections[0].rate = 0.5f;
            montage.sections[0].notifies = new AnimNotify[] { new TrackTargetWindow { time = 0.2f, duration = 0.3f, followSpeed = 4f } };
            player.Play(montage);
            Run(0.35f, dt);
            Assert.IsEmpty(archer.aims);
            Run(0.8f, dt);
            Assert.AreEqual(4f * 0.6f, archer.aims.Sum(), 1e-3f, "as far as it may in the 0.6 s that a player sees");
            int before = archer.aims.Count;
            Run(0.4f, dt);
            Assert.AreEqual(before, archer.aims.Count, "it has committed");
        }

        [Test] public void Aims_at_once_without_a_follow_speed()
        {
            var archer = owner.gameObject.AddComponent<Archer>();
            var montage = Montage(("A", 1f, ""));
            montage.sections[0].notifies = new AnimNotify[] { new TrackTargetWindow { duration = 0.3f } };
            player.Play(montage);
            Run(0.3f);
            Assert.That(archer.aims, Is.Not.Empty.And.All.EqualTo(float.PositiveInfinity));
        }

        [Test] public void A_run_knows_when_its_sections_are_shown()
        {
            var montage = Montage(("Other", 1f, ""), ("A", 0.5f, "B"), ("B", 1f, "C"), ("C", 1f, "C"));
            montage.sections[2].start = 0.2f;
            montage.sections[2].rate = 0.5f;
            var run = montage.PlayedFrom("A");
            Assert.AreEqual("A B C", string.Join(" ", run.Select(p => p.Section.name)), "one that repeats comes once");
            Assert.AreEqual(0.5f, run[1].Begins, 1e-5f);
            Assert.AreEqual(2.1f, run[1].Ends, 1e-5f);
            Assert.AreEqual(0.9f, run[1].TimeOf(0.4f), 1e-5f);
            Assert.AreEqual(0.4f, run[1].ClipTimeAt(0.9f), 1e-5f);
            Assert.AreEqual(2.1f, run[2].Begins, 1e-5f);
            Assert.IsEmpty(montage.PlayedFrom("Nothing"));
        }

        // A crouch that is played slowly, then a leap of 2 m by the clip itself.
        (MontageAsset montage, AnimationDatabase database) Leap()
        {
            var montage = Montage(("Crouch", 0.25f, "Leap"), ("Leap", 1f, ""));
            montage.sections[0].rate = 0.5f;
            montage.sections[0].notifies = new AnimNotify[] { new TrackTargetWindow { duration = 0.25f } };
            montage.sections[1].notifies = new AnimNotify[]
            {
                new TrackTargetWindow { duration = 0.4f }, new MotionWarpWindow { target = "T", duration = 0.8f, maxDistance = 9f, height = true, arc = 1f }, new Sweep { time = 0.8f, duration = 0.1f },
            };
            var database = Keep(ScriptableObject.CreateInstance<AnimationDatabase>());
            database.clips = montage.sections.Select((s, i) => new ClipInfo { clip = s.clip, length = s.end, rootSampleRate = 1f / s.end, rootPositions = new[] { Vector3.zero, Vector3.forward * 2f * i }, rootYaw = new[] { 0f, 0f } }).ToArray();
            return (montage, database);
        }

        [System.Serializable] class Sweep : AnimNotifyState, ISweepNotify { public (string start, string end) Edge => ("", ""); }

        [Test] public void The_picture_shows_the_way_that_the_game_goes([Values(6f, 20f)] float ahead)
        {
            var (montage, database) = Leap();
            var way = MontagePicture.Way(montage.PlayedFrom("Crouch"), database, ahead);
            Vector3 At(float time) => way.OrderBy(p => Mathf.Abs(p.time - time)).First().place;
            Assert.AreEqual(0f, At(0.5f).z, 1e-3f, "it crouches");
            Assert.AreEqual(Mathf.Min(ahead, 9f), At(1.3f).z, 0.05f, "it lands");
            Assert.AreEqual(1f, way.Max(p => p.place.y), 0.02f);
            Assert.AreEqual(0f, At(1.3f).y, 0.02f);
            Assert.AreEqual(1.5f, way[^1].time, 1e-3f);
        }

        [Test] public void Dragging_in_the_picture_changes_the_montage()
        {
            var (montage, _) = Leap();
            var picture = new MontagePicture();
            int edits = 0;
            picture.Edited += () => edits++;
            picture.Show(montage, "Crouch", 6f, new PictureBand { row = "Dodge", from = 0.6f, to = 1.2f });
            Assert.AreEqual(0.9f, picture.Commits, 1e-3f);
            Assert.AreEqual(1.3f, picture.Blow.Value, 1e-3f);
            picture.Move(0, 0.1f, 0.2f, false);   // the crouch plays at half speed
            var crouch = (TrackTargetWindow)montage.sections[0].notifies[0];
            Assert.AreEqual(0.05f, crouch.time, 1e-4f);
            Assert.AreEqual(0.1f, crouch.duration, 1e-4f);
            Assert.AreEqual(0, edits, "not before the mouse is let go");
            picture.Move(1, 0.5f, 5f, true);
            Assert.AreEqual(1f, ((TrackTargetWindow)montage.sections[1].notifies[0]).End, 1e-4f, "it stays in its section");
            Assert.AreEqual(1, edits);
            Assert.AreEqual(1.5f, picture.Commits, 1e-3f);
            // The window that ends later comes later in the list; the one that was dragged is still the one that is dragged.
            picture.Move(1, 0.9f, 0.3f, true);
            Assert.AreEqual("MotionWarpWindow TrackTargetWindow Sweep", string.Join(" ", montage.sections[1].notifies.Select(n => n.GetType().Name)));
            Assert.AreEqual(0.4f, montage.sections[1].notifies[1].time, 1e-4f);
        }

        [Test] public void Notifies_fire_once_however_long_the_frame_is([Values(0.01f, 0.05f, 0.5f)] float dt)
        {
            var montage = Montage(("A", 1f, ""));
            montage.sections[0].notifies = new AnimNotify[]
            {
                new EventNotify { time = 0f, tag = new GameplayTag("Event.One") },
                new EventNotify { time = 0.42f, tag = new GameplayTag("Event.Two") },
            };
            player.Play(montage);
            Run(1.5f, dt);
            Assert.AreEqual("Event.One Event.Two", string.Join(" ", log));
        }

        [Test] public void Notify_on_the_last_moment_fires_once([Values] bool hold)
        {
            var montage = Montage(("A", 1f, ""));
            montage.holdAtEnd = hold;
            montage.sections[0].notifies = new AnimNotify[] { new EventNotify { time = 1f, tag = new GameplayTag("Event.End") } };
            player.Play(montage);
            Run(2f);
            Assert.AreEqual("Event.End", string.Join(" ", log));
        }

        [Test] public void Window_knows_where_in_the_frame_it_opens_and_closes()
        {
            var montage = Montage(("A", 2f, ""));
            montage.sections[0].notifies = new AnimNotify[] { new Probe { log = log, id = "w", time = 0.25f, duration = 0.5f } };
            player.Play(montage);
            Run(0.5f, 0.5f);
            Assert.AreEqual("+w 0.50", string.Join(" ", log));
            Run(0.5f, 0.5f);
            Assert.AreEqual("+w 0.50 -w 0.50", string.Join(" ", log));
        }

        [Test] public void Interruption_closes_windows_and_silences_the_rest()
        {
            var montage = Montage(("A", 1f, ""));
            montage.sections[0].notifies = new AnimNotify[]
            {
                new Probe { log = log, id = "w", time = 0.1f, duration = 0.8f },
                new EventNotify { time = 0.5f, tag = new GameplayTag("Event.Late") },
            };
            var playback = player.Play(montage);
            playback.BlendingOut += cut => log.Add("out " + cut);
            playback.Ended += cut => log.Add("end " + cut);
            Run(0.3f);
            player.Play(Montage(("B", 1f, "")));
            Run(1f);
            Assert.AreEqual("+w 0.00|-w 1.00|out True|end True", string.Join("|", log));
        }

        [Test] public void Finishes_by_itself_with_its_blend()
        {
            var montage = Montage(("A", 1f, ""));
            montage.blendOut = 0.3f;
            var playback = player.Play(montage);
            float outAt = -1f;
            bool? cut = null;
            playback.BlendingOut += _ => outAt = playback.Time;
            playback.Ended += c => cut = c;
            Run(1.2f, 0.01f);
            Assert.AreEqual(0.7f, outAt, 0.011f);
            Assert.AreEqual(false, cut);
            Assert.IsNull(player.Current);
            Assert.IsEmpty(player.Playbacks);
            Assert.AreEqual(1f, graph.ControllerShare);
        }

        [Test] public void Holds_the_last_pose()
        {
            var montage = Montage(("A", 0.5f, ""));
            montage.holdAtEnd = true;
            var playback = player.Play(montage);
            Run(3f);
            Assert.AreSame(playback, player.Current);
            Assert.AreEqual(0.5f, playback.Time, 1e-4f);
            Assert.IsTrue(player.FullBodyActive);
        }

        [Test] public void Next_section_keeps_the_time_that_was_left()
        {
            var playback = player.Play(Montage(("A", 0.25f, "B"), ("B", 1f, "")));
            Run(0.4f, 0.4f);
            Assert.AreEqual("B", playback.Section.name);
            Assert.AreEqual(0.15f, playback.Time, 1e-4f);
            Assert.AreEqual(0.4f, player.PlayedTime, 1e-4f);
            Assert.AreEqual(2, player.RootMotion.Count);
        }

        [Test] public void A_section_plays_a_part_of_its_clip([Values(0.01f, 0.1f, 0.4f)] float dt)
        {
            var montage = Montage(("A", 0.4f, "B"), ("B", 1f, ""));
            var second = montage.sections[1];
            second.start = 0.6f;
            second.notifies = new AnimNotify[]
            {
                new EventNotify { time = 0.5f, tag = new GameplayTag("Event.Before") },
                new EventNotify { time = 0.6f, tag = new GameplayTag("Event.First") },
                new EventNotify { time = 1f, tag = new GameplayTag("Event.Last") },
            };
            montage.blendOut = 0f;
            var playback = player.Play(montage);
            float played = 0f;
            for (int i = 0; i < 200 && playback.IsPlaying; i++)
            {
                player.Tick(dt);
                played += playback.IsPlaying ? player.PlayedTime : 0f;
                if (playback.IsPlaying && playback.Section == second) Assert.GreaterOrEqual(playback.Time, 0.6f);
            }
            Assert.IsFalse(playback.IsPlaying);
            Assert.AreEqual(1f, playback.Time, 1e-4f);
            Assert.AreEqual("Event.First Event.Last", string.Join(" ", log));
            Assert.LessOrEqual(played, 0.8001f);
        }

        [Test] public void A_section_that_begins_later_keeps_the_time_that_was_left()
        {
            var montage = Montage(("A", 0.25f, "B"), ("B", 1f, ""));
            montage.sections[1].start = 0.3f;
            var playback = player.Play(montage);
            Run(0.4f, 0.4f);
            Assert.AreEqual(0.45f, playback.Time, 1e-4f);
            Assert.AreEqual(0.4f, player.PlayedTime, 1e-4f);
            player.JumpToSection("B");
            Assert.AreEqual(0.3f, playback.Time, 1e-4f);
        }

        [Test] public void A_change_between_two_ticks_is_seen_in_the_same_frame()
        {
            var inertializer = player.gameObject.AddComponent<PoseInertializer>();
            var serialized = new SerializedObject(player);
            serialized.FindProperty("inertializer").objectReferenceValue = inertializer;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var montage = Montage(("A", 1f, ""), ("B", 1f, ""));
            montage.sections[1].start = 0.3f;
            var playback = player.Play(montage);
            Run(0.4f);
            Assert.AreEqual(1f, playback.layer.Weight);
            player.JumpToSection("B");
            Assert.AreEqual(0.3, playback.playable.GetTime(), 1e-4, "the section shows where it begins, not the start of its clip");
            player.Stop(montage, 0.2f);
            Assert.AreEqual(0f, playback.layer.Weight, "the pose below is there in the frame in which the inertializer remembers the old one");
        }

        [Test] public void A_section_may_bring_its_own_blend([Values] bool own)
        {
            var montage = Montage(("A", 2f, ""));
            montage.mask = Keep(new AvatarMask());
            montage.blendIn = 1f;
            (montage.sections[0].ownBlend, montage.sections[0].blendIn) = (own, 0.2f);
            var playback = player.Play(montage);
            Run(0.5f);
            Assert.AreEqual(own ? 1f : 0.5f, playback.weight, 1e-3f);
        }

        [Test] public void Checks_find_a_section_outside_its_clip_and_events_outside_the_section()
        {
            var montage = Montage(("A", 1f, ""));
            montage.mask = Keep(new AvatarMask());
            Assert.IsEmpty(MontageChecks.Problems(montage, null));
            montage.sections[0].start = 0.5f;
            montage.sections[0].notifies = new AnimNotify[] { new EventNotify { time = 0.2f, tag = new GameplayTag("Event.One") } };
            StringAssert.Contains("begins before the section", string.Join("|", MontageChecks.Problems(montage, null)));
            montage.sections[0].end = 0.4f;
            StringAssert.Contains("is not a part of the clip", string.Join("|", MontageChecks.Problems(montage, null)));
        }

        [Test] public void Loop_ends_when_told_to()
        {
            var montage = Montage(("Loop", 0.3f, "Loop"), ("End", 1f, ""));
            var playback = player.Play(montage);
            Run(2f);
            Assert.AreEqual("Loop", playback.Section.name);
            playback.SetNextSection("End");
            Run(0.3f);
            Assert.AreEqual("End", playback.Section.name);
        }

        [Test] public void Jump_closes_the_windows_of_the_old_section()
        {
            var montage = Montage(("A", 1f, ""), ("B", 1f, ""));
            montage.sections[0].notifies = new AnimNotify[] { new Probe { log = log, id = "w", time = 0f, duration = 0.9f } };
            player.Play(montage, "A");
            Run(0.2f);
            Assert.IsTrue(player.JumpToSection("B"));
            Assert.IsFalse(player.JumpToSection("Missing"));
            Assert.AreEqual(2, log.Count);
            Assert.AreEqual(0f, player.Current.Time);
        }

        [Test] public void Jump_into_the_middle_opens_the_windows_there_and_leaves_out_what_was_before()
        {
            var montage = Montage(("A", 1f, ""), ("B", 1f, ""));
            var safe = new GameplayTag("State.Safe");
            var tags = owner.Tags;
            foreach (var section in montage.sections) section.notifies = new AnimNotify[]
            {
                new TagWindowNotify { time = 0.1f, duration = 0.4f, tags = new GameplayTagContainer(safe) },
                new EventNotify { time = 0.15f, tag = new GameplayTag("Event." + section.name) },
                new Probe { log = log, id = "over", time = 0f, duration = 0.12f }
            };
            var playback = player.Play(montage, "A");
            Run(0.2f);
            Assert.IsTrue(tags.HasTag(safe));
            log.Clear();
            Assert.IsTrue(player.JumpToSection("B", playback.Time));
            Assert.AreEqual(0.2f, playback.Time, 1e-4f);
            Assert.IsTrue(tags.HasTag(safe), "at once, not only with the next frame");
            Run(0.25f);
            Assert.IsTrue(tags.HasTag(safe));
            Assert.IsEmpty(log, "what lies before the jump stays silent");
            Run(0.1f);
            Assert.IsFalse(tags.HasTag(safe), "it ends when it would have ended without the jump");
            player.JumpToSection("A", 5f);
            Assert.AreEqual(1f, playback.Time, 1e-4f);
        }

        [Test] public void Tag_window_gives_and_takes_its_tags([Values] bool interrupted)
        {
            var tag = new GameplayTag("State.Safe");
            var montage = Montage(("A", 1f, ""));
            montage.sections[0].notifies = new AnimNotify[] { new TagWindowNotify { time = 0.1f, duration = 0.3f, tags = new GameplayTagContainer(tag) } };
            player.Play(montage);
            Assert.IsFalse(owner.Tags.HasTag(tag));
            Run(0.2f);
            Assert.IsTrue(owner.Tags.HasTag(tag));
            if (interrupted) player.Stop(); else Run(0.3f);
            Assert.IsFalse(owner.Tags.HasTag(tag));
        }

        [Test] public void Rate_of_section_and_run_multiply()
        {
            var montage = Montage(("A", 5f, ""));
            montage.sections[0].rate = 2f;
            var playback = player.Play(montage, "A", 1.5f);
            Run(1f);
            Assert.AreEqual(3f, playback.Time, 1e-3f);
        }

        [Test] public void Masked_montage_leaves_the_movement_alone()
        {
            var montage = Montage(("A", 1f, ""));
            montage.mask = Keep(new AvatarMask());
            player.Play(montage);
            Run(0.5f);
            Assert.IsFalse(player.FullBodyActive);
            Assert.IsEmpty(player.RootMotion);
            Assert.AreEqual(1f, graph.ControllerShare);
        }

        [Test] public void A_notify_may_start_another_montage()
        {
            var second = Montage(("B", 1f, ""));
            var montage = Montage(("A", 1f, ""));
            montage.sections[0].notifies = new AnimNotify[]
            {
                new Probe { log = log, id = "w", time = 0.1f, duration = 0.5f, onBegin = () => player.Play(second) },
                new EventNotify { time = 0.15f, tag = new GameplayTag("Event.Late") },
            };
            player.Play(montage);
            Run(0.5f, 0.25f);
            Assert.IsTrue(player.IsPlaying(second));
            Assert.AreEqual(1, log.Count(l => l.StartsWith("+")));
            Assert.AreEqual(1, log.Count(l => l.StartsWith("-")), "the window that started it must close too: " + string.Join("|", log));
            Assert.IsFalse(log.Contains("Event.Late"));
        }

        // What belongs to the locomotion is covered by a montage, also when it comes while the montage plays.
        [Test] public void TheLowestLayerGoesUnderAMontage()
        {
            player.Play(Montage(("A", 1f, "")));
            var arms = graph.AddLayer(ClipPose.Create(graph.Graph, Clip(1f)), null, 0.25f, lowest: true);
            var top = graph.AddLayer(ClipPose.Create(graph.Graph, Clip(1f)), null, 0.5f);
            var mixer = graph.Graph.GetOutput(0).GetSourcePlayable();
            Assert.AreEqual(4, mixer.GetInputCount());
            Assert.IsTrue(mixer.GetInput(1).Equals(arms.Source));
            Assert.IsTrue(mixer.GetInput(3).Equals(top.Source));
            Assert.AreEqual(0.25f, mixer.GetInputWeight(1));
            arms.Weight = 0.75f;
            Assert.AreEqual(0.75f, mixer.GetInputWeight(1), "its weight is still its own");
            graph.RemoveLayer(arms);
            Assert.AreEqual(3, mixer.GetInputCount());
        }

        [Test] public void Unknown_section_plays_nothing()
        {
            Assert.IsNull(player.Play(Montage(("A", 1f, "")), "B"));
            Assert.IsNull(player.Play(null));
            Assert.IsNull(player.Current);
        }

        [Test] public void ADatabaseKnowsTheClipsOfOthers()
        {
            var own = ScriptableObject.CreateInstance<AnimationDatabase>();
            var pack = ScriptableObject.CreateInstance<AnimationDatabase>();
            AnimationClip here = new AnimationClip(), there = new AnimationClip(), nowhere = new AnimationClip();
            try
            {
                own.clips = new[] { new ClipInfo { name = "Here", clip = here } };
                pack.clips = new[] { new ClipInfo { name = "There", clip = there }, new ClipInfo { name = "Again", clip = here } };
                Assert.IsNull(own.Find(there));
                own.more = new[] { null, pack };   // null: a pack that is not in this project
                Assert.AreEqual("Here", own.Find(here).name, "its own come first");
                Assert.AreEqual("There", own.Find(there).name);
                Assert.IsNull(own.Find(nowhere));
                Assert.IsNull(own.Find(null));
            }
            finally { foreach (var o in new Object[] { own, pack, here, there, nowhere }) Object.DestroyImmediate(o); }
        }
    }
}

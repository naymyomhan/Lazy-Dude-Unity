using System.Collections.Generic;
using LazyDude.Abilities;
using LazyDude.Animation;
using LazyDude.Gameplay;
using LazyDude.Tags;
using NUnit.Framework;
using UnityEngine;

namespace LazyDude.Tests
{
    /// <summary>What a player feels: the shaking picture, the trembling gamepad, and the cues that cause them.</summary>
    public class FeltTests
    {
        static readonly GameplayTag Blow = new GameplayTag("Cue.Hit");

        readonly List<Object> made = new List<Object>();
        CameraShake shake;
        Rumble rumble;
        AbilitySystemComponent hero, foe;

        [SetUp] public void Make()
        {
            foreach (var other in new List<CameraShake>(CameraShake.All)) other.Call("OnDisable");
            shake = Object("Camera").AddComponent<CameraShake>().Wake();
            shake.Call("OnEnable");
            (hero, foe) = (Object("Hero").AddComponent<AbilitySystemComponent>(), Object("Foe").AddComponent<AbilitySystemComponent>());
            rumble = hero.gameObject.AddComponent<Rumble>();
            rumble.Call("OnEnable");
            shake.Owner = hero.gameObject;
        }

        [TearDown] public void Clean()
        {
            shake.Call("OnDisable");
            rumble.Call("OnDisable");
            foreach (var item in made) if (item) UnityEngine.Object.DestroyImmediate(item);
            made.Clear();
        }

        GameObject Object(string name) { var item = new GameObject(name); made.Add(item); return item; }

        /// <summary>The farthest that the picture is turned, and when it stands still again.</summary>
        (float most, float rest) Watch(float dt, float seconds = 1f)
        {
            float most = 0f, rest = 0f;
            for (float t = dt; t < seconds; t += dt)
            {
                shake.Turn(dt);
                var turn = shake.transform.rotation;
                float angle = 2f * Mathf.Asin(new Vector3(turn.x, turn.y, turn.z).magnitude) * Mathf.Rad2Deg;   // Quaternion.Angle says 0 below 0.16 degrees
                Assert.AreEqual(shake.Angle, angle, 0.002f);
                if (angle > 0.001f) (most, rest) = (Mathf.Max(most, angle), t);
                shake.TurnBack();
                Assert.AreEqual(Quaternion.identity, shake.transform.rotation, "between two pictures it looks where it looked before");
            }
            return (most, rest);
        }

        #region Camera
        [Test] public void The_picture_goes_as_far_as_it_was_told_and_comes_to_rest([Values(0.12f, 0.35f, 1f)] float degrees, [Values(0.12f, 0.3f)] float seconds)
        {
            shake.Shake(degrees, seconds);
            var (most, rest) = Watch(0.001f);
            Assert.That(most, Is.InRange(degrees * 0.93f, degrees * 1.001f));
            Assert.That(rest, Is.InRange(seconds * 0.8f, seconds));
        }

        [Test] public void It_is_seen_at_any_usual_frame_rate([Values(60f, 90f, 144f)] float fps)
        {
            shake.Shake(1f, 0.2f);
            Assert.That(Watch(1f / fps).most, Is.InRange(0.8f, 1.001f));
        }

        [Test] public void Several_at_once_are_as_strong_as_the_strongest()
        {
            for (int i = 0; i < 5; i++) shake.Shake(0.3f, 0.2f);
            Assert.That(Watch(0.002f).most, Is.InRange(0.28f, 0.301f), "in the same frame");
            shake.Shake(0.3f, 0.2f);
            shake.Shake(0.8f, 0.1f);
            Assert.That(Watch(0.002f).most, Is.InRange(0.74f, 0.801f));
            for (int i = 0; i < 5; i++) { shake.Shake(0.3f, 0.2f); shake.Turn(0.01f); }
            Assert.LessOrEqual(Watch(0.002f).most, 0.301f, "one after another");
        }

        [Test] public void It_never_goes_beyond_the_limit_and_can_be_turned_off()
        {
            shake.Limit = 0.5f;
            shake.Shake(20f, 0.3f);
            Assert.That(Watch(0.002f).most, Is.InRange(0.49f, 0.501f));
            shake.Scale = 0f;
            shake.Shake(20f, 0.3f);
            Assert.AreEqual(0f, Watch(0.002f).most);
        }

        [Test] public void Whoever_turns_the_camera_meanwhile_is_right()
        {
            shake.Shake(1f, 0.3f);
            shake.Turn(0.02f);
            var way = Quaternion.Euler(10f, 80f, 0f);
            shake.transform.SetPositionAndRotation(Vector3.one, way);
            shake.TurnBack();
            Assert.AreEqual(way, shake.transform.rotation);
            Assert.AreEqual(Vector3.one, shake.transform.position);
        }
        #endregion

        #region Gamepad
        [Test] public void Each_motor_follows_the_strongest_and_stops_in_time()
        {
            rumble.Tremble(0.2f, 0.8f, 0.1f);
            rumble.Tremble(0.6f, 0.1f, 0.3f);
            Assert.AreEqual((0.6f, 0.8f), (rumble.Low, rumble.High));
            rumble.Go(0.11f);
            Assert.AreEqual((0.6f, 0.1f), (rumble.Low, rumble.High));
            rumble.Go(0.2f);
            Assert.AreEqual((0f, 0f), (rumble.Low, rumble.High));
        }

        [Test] public void Its_scale_counts_at_once_and_0_is_off()
        {
            rumble.Tremble(0.4f, 1f, 1f);
            rumble.Scale = 0.5f;
            Assert.AreEqual((0.2f, 0.5f), (rumble.Low, rumble.High));
            rumble.Scale = 2f;
            Assert.AreEqual((0.8f, 1f), (rumble.Low, rumble.High));
            rumble.Scale = 0f;
            Assert.AreEqual((0f, 0f), (rumble.Low, rumble.High));
        }

        [Test] public void Nothing_goes_on_trembling([Values("OnApplicationPause", "OnApplicationFocus", "OnDisable")] string what)
        {
            rumble.Tremble(1f, 1f, 100f);
            if (what == "OnDisable") rumble.Call(what); else rumble.Call(what, what == "OnApplicationPause");
            Assert.AreEqual((0f, 0f), (rumble.Low, rumble.High));
            rumble.Go(0.01f);
            Assert.AreEqual((0f, 0f), (rumble.Low, rumble.High));
        }

        [Test] public void In_a_pause_it_stands_still()
        {
            float was = Time.timeScale;
            try
            {
                rumble.Tremble(1f, 1f, 100f);
                Time.timeScale = 0f;
                rumble.Go(0f);
                Assert.AreEqual(0f, rumble.Low);
            }
            finally { Time.timeScale = was; }
        }
        #endregion

        #region Cues
        class Shaft : MonoBehaviour, IHeldLine
        {
            public void GetLine(out Vector3 from, out Vector3 to) => (from, to) = (transform.position, transform.position + transform.up * 0.8f);
        }

        [Test] public void An_effect_lies_along_what_he_holds([Values(false, true)] bool holds, [Values(1f, 1.3f)] float size)
        {
            var library = ScriptableObject.CreateInstance<GameplayCueLibrary>();
            made.Add(library);
            var fire = Object("Fire").AddComponent<ParticleSystem>();
            library.entries = new[] { new GameplayCueLibrary.Entry { tag = Blow, actions = new CueAction[] { new ParticleCue { effect = fire, lasting = true, on = CuePlace.HeldItem } } } };
            hero.CueLibrary = library;
            hero.transform.localScale = Vector3.one * size;
            var item = new GameObject("Item").transform;
            item.SetParent(hero.transform, false);
            item.localPosition = Vector3.right;
            if (holds) item.gameObject.AddComponent<Shaft>();
            var cue = hero.AddCue(Blow);
            var shown = hero.GetComponentInChildren<ParticleSystem>();
            Assert.That(shown, Is.Not.Null);
            made.Add(shown.gameObject);
            Assert.AreEqual(holds ? item : hero.transform, shown.transform.parent);
            if (holds)
            {
                Assert.Less(Vector3.Distance(item.position + Vector3.up * 0.4f, shown.transform.position), 0.001f, "in the middle");
                Assert.Less(Vector3.Angle(Vector3.up, shown.transform.forward), 0.1f, "along it");
                Assert.AreEqual(0.8f, shown.transform.lossyScale.z, 0.001f, "as long as it is, however big he is");
            }
            hero.RemoveCue(cue);
            Assert.IsNull(shown.transform.parent);
        }

        /// <summary>Shows a cue that shakes and trembles, and says how much of it he felt: 0 to 1.</summary>
        (float eyes, float hands) Feels(CueFeeler who, AbilitySystemComponent target, AbilitySystemComponent instigator, Vector3 place = default, float strength = 1f)
        {
            var library = ScriptableObject.CreateInstance<GameplayCueLibrary>();
            made.Add(library);
            var grows = AnimationCurve.Linear(0f, 0f, 1f, 1f);
            var fade = new FloatRange(4f, 12f);
            library.entries = new[] { new GameplayCueLibrary.Entry { tag = Blow, actions = new CueAction[]
            {
                new ShakeCue { who = who, fade = fade, degrees = grows, seconds = AnimationCurve.Constant(0f, 1f, 0.3f) },
                new RumbleCue { who = who, fade = fade, low = grows, high = grows, seconds = AnimationCurve.Constant(0f, 1f, 0.3f) },
            } } };
            target.CueLibrary = library;
            target.ExecuteCue(Blow, new EffectContext { instigator = instigator, point = place, strength = strength });
            float hands = rumble.Low;
            rumble.Stop();
            return (Watch(0.002f).most, hands);
        }

        [Test] public void A_cue_is_felt_by_whom_it_is_meant_for()
        {
            var (all, none) = ((1f, 1f), (0f, 0f));
            void Same((float eyes, float hands) wanted, (float eyes, float hands) felt) { Assert.AreEqual(wanted.eyes, felt.eyes, 0.07f); Assert.AreEqual(wanted.hands, felt.hands, 0.001f); }
            Same(all, Feels(CueFeeler.Target, hero, foe));
            Same(none, Feels(CueFeeler.Target, foe, hero));
            Same(all, Feels(CueFeeler.Instigator, foe, hero));
            Same(none, Feels(CueFeeler.Instigator, hero, foe));
            Same(all, Feels(CueFeeler.Both, hero, foe));
            Same(all, Feels(CueFeeler.Both, foe, hero));
            Same(none, Feels(CueFeeler.Both, foe, foe));
            Same(none, Feels(CueFeeler.Both, foe, null));
        }

        [Test] public void A_stronger_blow_is_felt_more() => Assert.AreEqual(0.4f, Feels(CueFeeler.Target, hero, foe, strength: 0.4f).hands, 0.001f);

        [Test] public void Near_is_less_from_farther_away()
        {
            Assert.AreEqual(1f, Feels(CueFeeler.Near, foe, foe, Vector3.forward * 3f).hands, 0.001f);
            var (eyes, hands) = Feels(CueFeeler.Near, foe, foe, Vector3.forward * 8f);
            Assert.AreEqual(0.5f, hands, 0.001f);
            Assert.AreEqual(0.5f, eyes, 0.05f);
            Assert.AreEqual(0f, Feels(CueFeeler.Near, foe, foe, Vector3.forward * 13f).hands);
        }
        #endregion
    }
}

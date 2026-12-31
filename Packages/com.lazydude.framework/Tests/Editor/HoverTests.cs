using System.Collections.Generic;
using System.Linq;
using LazyDude.Gameplay;
using LazyDude.Gameplay.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LazyDude.Tests
{
    public class HoverTests
    {
        const int Bodies = 4, Walls = 0;
        const float Dt = 1f / 60f;

        class Mage : MonoBehaviour, IHoverOwner, IHoverAim, IProjectileHandler
        {
            public Transform target;
            public bool refuses, ended;
            public int handlers;
            public readonly List<Vector3> hits = new List<Vector3>();
            public IHoverAim Summon(Hovering group) { group.Ended += () => ended = true; return refuses ? null : this; }
            public bool Aim(ref ProjectileLaunch launch) { if (!target) return false; (launch.to, launch.target) = (target.position, target); return true; }
            public IProjectileHandler Handler() { handlers++; return this; }
            public ProjectileAnswer Touch(Projectile projectile, in ProjectileTouch touch) { hits.Add(touch.Point); return ProjectileAnswer.Ends; }
        }

        static readonly Vector3 Here = new Vector3(5000f, 0f, 5000f);
        readonly List<Object> made = new List<Object>();
        ProjectileAsset blade;
        HoverAsset asset;
        Mage mage;

        T Keep<T>(T item) where T : Object { made.Add(item); return item; }

        [SetUp] public void Make()
        {
            blade = Keep(ScriptableObject.CreateInstance<ProjectileAsset>());
            blade.look = Keep(new GameObject("Blade"));
            blade.look.transform.localScale = Vector3.one * 2f;
            (blade.speed, blade.radius, blade.turnRate, blade.touches, blade.stoppedBy) = (12f, 0.2f, 360f, 1 << Bodies, 1 << Walls);
            asset = Keep(ScriptableObject.CreateInstance<HoverAsset>());
            (asset.projectile, asset.sways) = (blade, 0f);
            mage = Keep(new GameObject("Mage")).AddComponent<Mage>();
            mage.transform.position = Here;
            var target = Keep(new GameObject("Target") { layer = Bodies }).AddComponent<SphereCollider>();
            target.radius = 0.4f;
            target.transform.position = Here + new Vector3(0f, 1f, 8f);
            mage.target = target.transform;
        }

        [TearDown] public void Clean()
        {
            foreach (var group in Hovering.All.ToArray()) if (group) Object.DestroyImmediate(group.gameObject);
            foreach (var flies in Object.FindObjectsByType<Projectile>(FindObjectsInactive.Include)) Object.DestroyImmediate(flies.gameObject);
            foreach (var item in made) if (item) Object.DestroyImmediate(item);
            made.Clear();
            ((List<Projectile>)Projectile.Flying).Clear();
            ((List<Hovering>)Hovering.All).Clear();   // outside of Play Mode nobody hears that he is destroyed
        }

        Transform Wall(Vector3 at, Vector3 size)
        {
            var wall = Keep(new GameObject("Wall") { layer = Walls }).AddComponent<BoxCollider>();
            wall.size = size;
            wall.transform.position = Here + at;
            return wall.transform;
        }

        // Runs until all are gone; when each of them went, and which place it came from.
        List<(float at, int from)> Run(Hovering group, float seconds = 20f, float dt = Dt, System.Action<float> each = null)
        {
            var went = new List<(float, int)>();
            for (float t = dt; t < seconds && group; t += dt)
            {
                each?.Invoke(t);
                if (!group) break;
                var held = Held(group);
                int before = group.Gone;
                group.Tick(dt);
                foreach (int gone in Enumerable.Range(0, held.Length).Where(i => held[i] && Projectile.Flying.Contains(held[i])).Take(100)) went.Add((t, gone));
                foreach (var flies in Projectile.Flying.ToArray()) flies.Rest();
            }
            return went;
        }

        static Projectile[] Held(Hovering group)
        {
            var ones = (System.Array)typeof(Hovering).GetField("ones", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(group);
            return ones.Cast<object>().Select(o => o == null ? null : (Projectile)o.GetType().GetField("held").GetValue(o)).ToArray();
        }

        [Test] public void Appears_where_the_shape_says([Values(HoverShape.Arc, HoverShape.Bowl, HoverShape.Circle, HoverShape.Line)] HoverShape shape)
        {
            asset.shape = shape;
            mage.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            var group = Hovering.Begin(asset, mage.transform);
            for (int i = 0; i < 90; i++) group.Tick(Dt);
            var held = Held(group);
            for (int i = 1; i < 8; i++)   // the first one draws back already
                Assert.AreEqual(0f, Vector3.Distance(mage.transform.TransformPoint(asset.Place(i)), held[i].transform.position), 1e-3f);
            Assert.AreEqual(8, group.Left);
            Assert.AreEqual(2f, held[1].transform.localScale.x, 1e-3f, "as big as its look");
        }

        [Test] public void Shapes_are_what_they_are_called()
        {
            Vector3[] Of(HoverShape shape) { asset.shape = shape; asset.count = 7; return Enumerable.Range(0, 7).Select(asset.Place).ToArray(); }
            var arc = Of(HoverShape.Arc);
            Assert.AreEqual(2.7f, arc[3].y, 1e-3f);
            Assert.AreEqual(2f, arc[0].y, 1e-3f);
            Assert.AreEqual(-1.5f, arc[0].x, 1e-3f);
            Assert.AreEqual(1.5f, arc[6].x, 1e-3f);
            var bowl = Of(HoverShape.Bowl);
            Assert.Less(bowl[3].y, bowl[0].y);
            Assert.Greater(bowl[3].z, bowl[0].z);
            Assert.IsTrue(Of(HoverShape.Circle).All(p => Mathf.Abs(new Vector2(p.x, p.z + 0.3f).magnitude - 1.5f) < 1e-3f));
            asset.tilt = 90f;
            Assert.IsTrue(Of(HoverShape.Circle).All(p => Mathf.Abs(p.z + 0.3f) < 1e-3f), "it stands upright");
        }

        [Test] public void They_go_in_order([Values] HoverOrder order, [Values(5, 6)] int count)
        {
            (asset.order, asset.count) = (order, count);
            var went = Run(Hovering.Begin(asset, mage.transform)).Select(w => w.from).ToArray();
            CollectionAssert.AreEquivalent(Enumerable.Range(0, count), went);
            if (order == HoverOrder.Random) return;
            var expected = order switch
            {
                HoverOrder.LeftToRight => Enumerable.Range(0, count).ToArray(),
                HoverOrder.RightToLeft => Enumerable.Range(0, count).Reverse().ToArray(),
                HoverOrder.MiddleOut => count == 5 ? new[] { 2, 1, 3, 0, 4 } : new[] { 2, 3, 1, 4, 0, 5 },
                _ => count == 5 ? new[] { 0, 4, 1, 3, 2 } : new[] { 0, 5, 1, 4, 2, 3 },
            };
            CollectionAssert.AreEqual(expected, went);
        }

        [Test] public void They_go_on_time([Values(30, 60, 144)] int fps)
        {
            var went = Run(Hovering.Begin(asset, mage.transform), dt: 1f / fps);
            for (int i = 0; i < 8; i++) Assert.AreEqual(asset.GoesAt(i), went[i].at, 1.1f / fps, $"the {i + 1}.");
            Assert.AreEqual(8, mage.handlers, "every one is a shot of its own");
            Assert.IsTrue(mage.ended);
            Assert.IsEmpty(Hovering.All);
        }

        [Test] public void All_at_once()
        {
            (asset.appearsEvery, asset.goesEvery) = (0f, 0f);
            var went = Run(Hovering.Begin(asset, mage.transform));
            Assert.AreEqual(8, went.Count);
            Assert.AreEqual(1, went.Select(w => w.at).Distinct().Count());
        }

        [Test] public void Goes_with_its_owner()
        {
            asset.points = HoverFacing.Ahead;
            var group = Hovering.Begin(asset, mage.transform);
            for (int i = 0; i < 60; i++) group.Tick(Dt);
            mage.transform.SetPositionAndRotation(Here + Vector3.right * 4f, Quaternion.Euler(0f, 90f, 0f));
            for (int i = 0; i < 40; i++) group.Tick(Dt);
            Assert.AreEqual(0f, Vector3.Distance(mage.transform.TransformPoint(asset.Place(5)), Held(group)[5].transform.position), 0.03f);
            Assert.AreEqual(0f, Vector3.Angle(mage.transform.forward, Held(group)[5].transform.forward), 1f);
        }

        [Test] public void Draws_back_before_it_goes()
        {
            asset.points = HoverFacing.Ahead;
            var group = Hovering.Begin(asset, mage.transform);
            float goes = asset.GoesAt(0);
            for (float t = Dt; t < goes - 0.02f; t += Dt) group.Tick(Dt);
            var first = Held(group)[0].transform;
            Vector3 way = (mage.target.position - mage.transform.TransformPoint(asset.Place(0))).normalized;
            Assert.AreEqual(-0.3f, Vector3.Dot(first.position - mage.transform.TransformPoint(asset.Place(0)), way), 0.03f);
            Assert.AreEqual(0f, Vector3.Angle(way, first.forward), 1.5f, "it points at the target, though the others look ahead");
            Assert.AreEqual(0f, Vector3.Distance(mage.transform.TransformPoint(asset.Place(4)), Held(group)[4].transform.position), 1e-3f);
        }

        [Test] public void Waits_behind_a_wall_and_warns_again()
        {
            var wall = Wall(new Vector3(0f, 2f, 5f), new Vector3(20f, 8f, 0.2f));
            var group = Hovering.Begin(asset, mage.transform);
            var went = Run(group, each: t => { if (t > 4f && wall) { Assert.IsTrue(group.Waits); Object.DestroyImmediate(wall.gameObject); } });
            Assert.AreEqual(4f + asset.warns, went[0].at, 0.05f, "not at once: he has to see it come");
            Assert.AreEqual(asset.goesEvery, went[1].at - went[0].at, 0.03f);
            Assert.AreEqual(8, went.Count);
        }

        [Test] public void Is_gone_when_it_waited_too_long()
        {
            mage.target = null;
            float ends = 0f;
            Run(Hovering.Begin(asset, mage.transform), each: t => ends = t);
            Assert.IsTrue(mage.ended);
            Assert.AreEqual(7 * 0.08f + 0.75f + 5f + 0.2f, ends, 0.08f);
            Assert.IsEmpty(Projectile.Flying);
            Assert.IsFalse(Object.FindObjectsByType<Projectile>().Any(), "nothing stays in the air");
        }

        [Test] public void Those_that_are_there_go_on_when_no_more_appear()
        {
            var group = Hovering.Begin(asset, mage.transform);
            for (float t = 0f; t < 0.2f; t += Dt) group.Tick(Dt);
            int there = group.Left;
            Assert.AreEqual(3, there);
            group.StopAppearing();
            Assert.AreEqual(3, Run(group).Count);
        }

        [Test] public void Breaks_at_once()
        {
            var group = Hovering.Begin(asset, mage.transform);
            for (int i = 0; i < 70; i++) group.Tick(Dt);
            group.Break();
            Assert.IsTrue(mage.ended);
            Assert.IsFalse(Object.FindObjectsByType<Projectile>().Any());
            Assert.IsEmpty(Hovering.All);
        }

        [Test] public void Breaks_with_its_owner()
        {
            var group = Hovering.Begin(asset, mage.transform);
            for (int i = 0; i < 70; i++) group.Tick(Dt);
            Object.DestroyImmediate(mage.gameObject);
            group.Tick(Dt);
            Assert.IsFalse(Object.FindObjectsByType<Projectile>().Any());
        }

        [Test] public void Nothing_comes_when_the_owner_refuses()
        {
            mage.refuses = true;
            Assert.IsNull(Hovering.Begin(asset, mage.transform));
            Assert.IsEmpty(Hovering.All);
            Assert.IsFalse(Object.FindObjectsByType<Hovering>().Any());
        }

        [Test] public void One_that_went_flies_and_is_as_big_as_before()
        {
            asset.count = 1;
            var group = Hovering.Begin(asset, mage.transform);
            while (group) group.Tick(Dt);
            var flies = Projectile.Flying.Single();
            Assert.AreEqual(2f, flies.transform.localScale.x);
            for (int i = 0; i < 120 && flies.isActiveAndEnabled; i++) flies.Fly(Dt);
            Assert.AreEqual(1, mage.hits.Count);
        }

        #region When it follows
        Projectile Shoot(float far, Vector3 velocity = default)
        {
            mage.target.position = Here + Vector3.forward * far;
            return Projectile.Launch(new ProjectileLaunch { asset = blade, from = Here, to = mage.target.position, target = mage.target, targetVelocity = velocity, handler = mage });
        }

        // Seconds from the moment it stops following until it touches.
        float Fly(Projectile flies, System.Action<float> each = null, float dt = Dt)
        {
            float t = 0f, commits = -1f;
            while (flies.isActiveAndEnabled && t < 4f) { t += dt; each?.Invoke(t); flies.Fly(dt); if (commits < 0f && !flies.Follows) commits = t; }
            return t - commits;
        }

        [Test] public void Commits_the_same_time_before_it_arrives([Values(5f, 8f, 12f)] float far, [Values(12f, 20f)] float speed, [Values(0f, 4f)] float runs)
        {
            (blade.commitsBefore, blade.aimsAhead, blade.speed) = (0.2f, 1f, speed);
            float straight = Fly(Shoot(far, Vector3.right * runs), t => mage.target.position = Here + new Vector3(runs * t, 0f, far), 1f / 120f);
            Assert.AreEqual(1, mage.hits.Count);
            Assert.AreEqual(0.2f, straight, 0.02f);
        }

        [Test] public void Misses_whoever_steps_aside_after_that([Values(0.15f, 0.5f)] float before)
        {
            (blade.commitsBefore, blade.aimsAhead) = (0.2f, 1f);
            float arrives = (8f - 0.6f) / 12f, from = arrives - before;
            Fly(Shoot(8f), t => { if (t >= from) mage.target.position = Here + new Vector3(Mathf.Min(1.6f, (t - from) * 12f), 0f, 8f); });
            Assert.AreEqual(before > 0.2f ? 1 : 0, mage.hits.Count);
        }

        [Test] public void Running_aside_is_enough_only_when_it_does_not_aim_ahead([Values(0f, 1f)] float ahead, [Values(3.5f, 5.85f)] float speed)
        {
            (blade.commitsBefore, blade.aimsAhead) = (0.25f, ahead);
            Fly(Shoot(10f), t => mage.target.position = Here + new Vector3(speed * t, 0f, 10f));
            Assert.AreEqual(ahead == 1f ? 1 : 0, mage.hits.Count);
        }

        [Test] public void Without_a_turn_rate_it_is_aimed_ahead_once()
        {
            (blade.turnRate, blade.aimsAhead) = (0f, 1f);
            Fly(Shoot(10f, Vector3.right * 4f), t => mage.target.position = Here + new Vector3(4f * t, 0f, 10f));
            Assert.AreEqual(1, mage.hits.Count);
        }

        [Test] public void One_that_goes_far_beside_it_first_still_follows()
        {
            blade.commitsBefore = 0.2f;
            mage.target.position = Here + Vector3.forward * 8f;
            var flies = Projectile.Launch(new ProjectileLaunch { asset = blade, from = Here, to = mage.target.position, target = mage.target, aside = 85f, handler = mage });
            Fly(flies);
            Assert.AreEqual(1, mage.hits.Count);
        }
        #endregion

        #region Inspectors
        [Test] public void The_border_of_the_flight_gives_the_seconds()
        {
            Assert.AreEqual(0.2f, FlightBar.CommitsAt(0.8f, 1f), 1e-4f);
            Assert.AreEqual(0f, FlightBar.CommitsAt(1.2f, 1f));
            Assert.AreEqual(0.67f, FlightBar.CommitsAt(-1f, 0.6667f), 1e-4f);
        }

        [Test] public void Both_inspectors_open()
        {
            foreach (var item in new Object[] { asset, blade })
            {
                var editor = Keep(Editor.CreateEditor(item));
                Assert.IsNotNull(editor.CreateInspectorGUI());
            }
            Assert.IsInstanceOf<HoverAssetEditor>(Editor.CreateEditor(asset));
            StringAssert.Contains("8 x", HoverAssetEditor.Describe(asset));
            blade.commitsBefore = 0.2f;
            StringAssert.Contains("0.2 s before", ProjectileEditor.Describe(blade));
        }
        #endregion

        [Test] public void Says_what_is_wrong()
        {
            var problems = new List<string>();
            ((IValidated)asset).Validate(problems);
            Assert.IsEmpty(problems);
            (asset.shape, asset.places) = (HoverShape.Custom, new Vector3[0]);
            ((IValidated)asset).Validate(problems);
            Assert.AreEqual(1, problems.Count);
            problems.Clear();
            (blade.turnRate, blade.commitsBefore) = (0f, 0.2f);
            ((IValidated)blade).Validate(problems);
            Assert.AreEqual(1, problems.Count);
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using LazyDude.Animation;
using LazyDude.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace LazyDude.Tests
{
    public class ProjectileTests
    {
        const int Bodies = 4, Walls = 0;

        class Archer : MonoBehaviour, ILauncher, IProjectileHandler
        {
            public readonly List<ProjectileTouch> touches = new List<ProjectileTouch>();
            public readonly List<ProjectileLaunch> launches = new List<ProjectileLaunch>();
            public System.Func<Collider, ProjectileAnswer> answer = _ => ProjectileAnswer.Ends;
            public bool refuses;
            public ProjectileAnswer Touch(Projectile projectile, in ProjectileTouch touch) { touches.Add(touch); return answer(touch.Collider); }
            public bool Aim(ref ProjectileLaunch launch) { if (refuses) return false; launch.to = launch.from + Vector3.forward * 10f; launches.Add(launch); return true; }
        }

        readonly List<Object> made = new List<Object>();
        ProjectileAsset asset;
        Archer archer;
        // Far away from whatever lies in the open scene.
        static readonly Vector3 Here = new Vector3(5000f, 0f, 5000f);

        T Keep<T>(T item) where T : Object { made.Add(item); return item; }

        [SetUp] public void Make()
        {
            asset = Keep(ScriptableObject.CreateInstance<ProjectileAsset>());
            asset.look = Keep(new GameObject("Bolt"));
            (asset.speed, asset.radius, asset.touches, asset.stoppedBy) = (16f, 0.25f, 1 << Bodies, 1 << Walls);
            archer = Keep(new GameObject("Archer")).AddComponent<Archer>();
        }

        [TearDown] public void Clean()
        {
            foreach (var flies in Projectile.Flying.ToArray()) if (flies) Object.DestroyImmediate(flies.gameObject);
            foreach (var rests in Object.FindObjectsByType<Projectile>(FindObjectsInactive.Include)) Object.DestroyImmediate(rests.gameObject);
            foreach (var item in made) if (item) Object.DestroyImmediate(item);
            made.Clear();
            ((List<Projectile>)Projectile.Flying).Clear();
        }

        Transform Body(Vector3 at, float radius = 0.3f)
        {
            var body = Keep(new GameObject("Body") { layer = Bodies }).AddComponent<SphereCollider>();
            body.radius = radius;
            body.transform.position = Here + at;
            return body.transform;
        }

        void Wall(Vector3 at, Vector3 size)
        {
            var wall = Keep(new GameObject("Wall") { layer = Walls }).AddComponent<BoxCollider>();
            wall.size = size;
            wall.transform.position = Here + at;
        }

        Projectile Shoot(Vector3 to, Transform target = null, float roll = 0f, float aside = 0f)
            => Projectile.Launch(new ProjectileLaunch { asset = asset, from = Here, to = Here + to, target = target, roll = roll, aside = aside, handler = archer });

        static float Fly(Projectile projectile, float seconds, float dt, System.Action<float> each = null)
        {
            float t = 0f;
            while (t < seconds && projectile.gameObject.activeSelf) { t += dt; each?.Invoke(dt); projectile.Fly(dt); }
            return t;
        }

        [Test] public void Arrives_at_the_same_time_at_every_frame_rate([Values(30, 60, 144)] int fps, [Values(5f, 10f, 14f)] float far)
        {
            Body(Vector3.forward * far);
            Assert.AreEqual((far - 0.55f) / 16f, Fly(Shoot(Vector3.forward * far), 2f, 1f / fps), 1f / fps + 1e-3f);
            Assert.AreEqual(1, archer.touches.Count);
            Assert.AreEqual(0f, Vector3.Distance(Here + Vector3.forward * (far - 0.3f), archer.touches[0].Point), 0.01f);
            Assert.AreEqual(0f, Vector3.Angle(Vector3.forward, archer.touches[0].Direction), 0.01f);
        }

        [Test] public void Jumps_over_nothing_however_fast([Values(16f, 60f, 200f)] float speed)
        {
            asset.speed = speed;
            asset.radius = 0.05f;
            Wall(Vector3.forward * 6f, new Vector3(4f, 4f, 0.02f));
            Body(Vector3.forward * 7f);
            Fly(Shoot(Vector3.forward * 7f), 1f, 1f / 30f);
            Assert.IsEmpty(archer.touches);
            Assert.IsEmpty(Projectile.Flying);
        }

        [Test] public void Falls_onto_what_it_is_aimed_at([Values(-3f, 0f, 3f)] float up, [Values(30, 144)] int fps)
        {
            (asset.gravity, asset.speed) = (9.8f, 20f);
            var to = new Vector3(8f, up, 12f);
            Body(to, 0.05f);
            asset.radius = 0.05f;
            Fly(Shoot(to), 3f, 1f / fps);
            Assert.AreEqual(1, archer.touches.Count);
        }

        [Test] public void Takes_the_longest_shot_at_what_is_too_far_away()
        {
            (asset.gravity, asset.speed) = (9.8f, 5f);
            Assert.AreEqual(45f, Vector3.Angle(Vector3.forward, asset.Aim(Vector3.zero, Vector3.forward * 100f)), 0.01f);
        }

        [Test] public void Follows_whoever_runs_away([Values(30, 60, 144)] int fps, [Values(-1f, 1f)] float side)
        {
            (asset.turnRate, asset.speed) = (180f, 16f);
            var target = Body(Vector3.forward * 10f);
            Fly(Shoot(Vector3.forward * 10f, target), 3f, 1f / fps, dt => target.position += Vector3.right * (side * 5.85f * dt));
            Assert.AreEqual(1, archer.touches.Count);
        }

        [Test] public void Flies_straight_on_without_a_turn_rate()
        {
            asset.turnRate = 0f;
            var target = Body(Vector3.forward * 10f);
            Fly(Shoot(Vector3.forward * 10f, target), 3f, 1f / 60f, dt => target.position += Vector3.right * (5.85f * dt));
            Assert.IsEmpty(archer.touches);
        }

        [Test] public void Never_turns_back_once_it_has_passed()
        {
            (asset.turnRate, asset.speed) = (720f, 16f);
            var target = Body(Vector3.forward * 6f);
            archer.answer = _ => ProjectileAnswer.FliesOn;
            var bolt = Shoot(Vector3.forward * 6f, target);
            Fly(bolt, 1f, 1f / 60f);
            Assert.IsNotEmpty(archer.touches);
            Assert.IsFalse(bolt.Follows);
            Assert.AreEqual(0f, Vector3.Angle(Vector3.forward, bolt.Velocity), 1f);
            Assert.AreEqual(16f, bolt.transform.position.z - Here.z, 0.3f);
        }

        [Test] public void Turns_to_a_target_that_is_not_ahead_when_it_starts()
        {
            (asset.turnRate, asset.speed) = (360f, 8f);
            var target = Body(Vector3.back * 8f);
            Fly(Projectile.Launch(new ProjectileLaunch { asset = asset, from = Here, to = Here + Vector3.forward + Vector3.right * 0.2f, target = target, handler = archer }), 3f, 1f / 60f);
            Assert.AreEqual(1, archer.touches.Count);
        }

        [Test] public void Asks_again_while_it_touches()
        {
            Body(Vector3.forward * 3f, 1f);
            int left = 3;
            archer.answer = _ => --left > 0 ? ProjectileAnswer.FliesOn : ProjectileAnswer.Ends;
            var bolt = Shoot(Vector3.forward * 3f);
            Fly(bolt, 1f, 1f / 60f);
            Assert.AreEqual(3, archer.touches.Count);
            Assert.IsFalse(bolt.gameObject.activeSelf);
        }

        [Test] public void Touches_the_nearest_one_first()
        {
            Body(Vector3.forward * 4f);
            var near = Body(Vector3.forward * 3f);
            Fly(Shoot(Vector3.forward * 4f), 1f, 0.5f);
            Assert.AreEqual(near, archer.touches.Single().Collider.transform);
        }

        [Test] public void A_wide_one_touches_along_its_whole_edge([Values(-0.95f, 0.95f)] float side, [Values(0f, 90f)] float roll)
        {
            asset.width = 1.8f;
            Body(new Vector3(side, 0f, 5f), 0.1f);
            Fly(Shoot(Vector3.forward * 5f, roll: roll), 1f, 1f / 60f);
            Assert.AreEqual(roll == 0f ? 1 : 0, archer.touches.Count, "an upright one is narrow");
        }

        [Test] public void The_edge_of_a_wide_one_reaches_around_no_corner()
        {
            asset.width = 1.8f;
            Wall(new Vector3(0.7f, 0f, 5f), new Vector3(0.2f, 4f, 4f));
            Body(new Vector3(1f, 0f, 5f), 0.1f);
            var blade = Shoot(Vector3.forward * 5f);
            Fly(blade, 1f, 1f / 60f);
            Assert.IsEmpty(archer.touches);
            Assert.IsTrue(blade.gameObject.activeSelf, "only a wall before its middle stops it");
        }

        [Test] public void Is_gone_after_its_lifetime()
        {
            asset.lifetime = 0.5f;
            var bolt = Shoot(Vector3.forward);
            Assert.AreEqual(0.5f, Fly(bolt, 2f, 1f / 60f), 0.05f);
            Assert.AreEqual(8f, bolt.transform.position.z - Here.z, 0.01f);
        }

        [Test] public void Does_not_start_inside_of_a_wall()
        {
            Wall(Vector3.zero, Vector3.one);
            Assert.IsNull(Shoot(Vector3.forward));
            Assert.IsEmpty(Projectile.Flying);
        }

        [Test] public void Is_used_again_and_starts_anew()
        {
            var first = Shoot(Vector3.forward);
            Fly(first, 0.3f, 0.1f);
            first.Rest();
            first.Rest();
            var again = Shoot(Vector3.right);
            Assert.AreSame(first, again);
            Assert.AreNotSame(first, Shoot(Vector3.right));
            Assert.AreEqual(Here, again.transform.position);
            Assert.AreEqual(0f, Vector3.Angle(Vector3.right, again.transform.forward), 0.01f);
        }

        [Test] public void Fifty_in_flight_make_no_garbage()
        {
            (asset.turnRate, asset.width) = (180f, 1f);
            var target = Body(Vector3.forward * 500f);
            archer.answer = _ => ProjectileAnswer.FliesOn;
            var all = Enumerable.Range(0, 50).Select(i => Shoot(Vector3.forward * 500f, target, aside: i)).ToArray();
            all[0].Fly(0.01f);
            Assert.That(() => { foreach (var one in all) one.Fly(0.01f); }, Is.Not.AllocatingGCMemory());
        }

        [Test] public void Says_what_is_wrong_with_it()
        {
            var problems = new List<string>();
            ((IValidated)asset).Validate(problems);
            Assert.IsEmpty(problems);
            asset.look.AddComponent<SphereCollider>();
            asset.touches = 0;
            ((IValidated)asset).Validate(problems);
            Assert.AreEqual(2, problems.Count);
            asset.touches = asset.stoppedBy = 1;
            ((IValidated)asset).Validate(problems);
            Assert.AreEqual(4, problems.Count);
        }

        #region Launch window
        MontagePlayer Play(LaunchWindow window, float rate = 1f)
        {
            var clip = Keep(new AnimationClip());
            clip.SetCurve("", typeof(Transform), "localPosition.x", AnimationCurve.Linear(0f, 0f, 1f, 1f));
            var montage = Keep(ScriptableObject.CreateInstance<MontageAsset>());
            montage.sections = new[] { new MontageSection { name = "A", clip = clip, end = 1f, rate = rate, notifies = new AnimNotify[] { window } } };
            var controller = Keep(new AnimatorController());
            controller.AddLayer("Base");
            controller.layers[0].stateMachine.AddState("Idle").motion = clip;
            archer.gameObject.AddComponent<Animator>().runtimeAnimatorController = controller;
            archer.transform.position = Here;
            var graph = archer.gameObject.AddComponent<AnimatorGraph>();
            var player = archer.gameObject.AddComponent<MontagePlayer>();
            var serialized = new SerializedObject(player);
            serialized.FindProperty("graph").objectReferenceValue = graph;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            player.Play(montage);
            return player;
        }

        void End() { var graph = archer.GetComponent<AnimatorGraph>(); if (graph.Graph.IsValid()) graph.Graph.Destroy(); }

        [Test] public void Lets_them_go_evenly([Values(0.3f, 0.07f, 0.008f)] float dt)
        {
            var player = Play(new LaunchWindow { projectile = asset, time = 0.2f, duration = 0.3f, count = 3, spread = 40f, roll = 30f }, 0.5f);
            float t = 0f;
            var gone = new List<float>();
            while (t < 1.5f)
            {
                player.Tick(dt);
                t += dt;
                while (gone.Count < archer.launches.Count) gone.Add(t - archer.launches[gone.Count].late);
            }
            End();
            Assert.That(gone, NUnit.Framework.Is.EqualTo(new[] { 0.4f, 0.6f, 0.8f }).Within(1e-3f));
            Assert.That(archer.launches.Select(l => l.aside), NUnit.Framework.Is.EqualTo(new[] { -20f, 0f, 20f }).Within(1e-3f));
            Assert.IsTrue(archer.launches.All(l => l.roll == 30f));
            Assert.AreEqual(3, Projectile.Flying.Count);
        }

        [Test] public void One_that_is_cut_short_lets_no_more_go()
        {
            var player = Play(new LaunchWindow { projectile = asset, time = 0.2f, duration = 0.3f, count = 3 });
            for (int i = 0; i < 25; i++) player.Tick(0.01f);
            Assert.AreEqual(1, archer.launches.Count);
            player.Stop();
            for (int i = 0; i < 80; i++) player.Tick(0.01f);
            End();
            Assert.AreEqual(1, archer.launches.Count);
        }

        [Test] public void Nothing_goes_when_the_launcher_refuses()
        {
            archer.refuses = true;
            var player = Play(new LaunchWindow { projectile = asset, count = 2 });
            for (int i = 0; i < 80; i++) player.Tick(0.01f);
            End();
            Assert.IsEmpty(Projectile.Flying);
        }
        #endregion
    }
}

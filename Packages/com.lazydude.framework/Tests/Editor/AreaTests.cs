using System.Collections.Generic;
using System.Linq;
using LazyDude.Gameplay;
using LazyDude.Gameplay.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace LazyDude.Tests
{
    public class AreaTests
    {
        const int Bodies = 4, World = 0;
        const float Dt = 1f / 60f;

        class Giant : MonoBehaviour, IAreaOwner, IAreaSource, IProjectileHandler
        {
            class Blow : IAreaHandler
            {
                public Giant giant;
                public int number;
                readonly Dictionary<Collider, float> next = new Dictionary<Collider, float>();
                public void Touch(in AreaTouch touch) { if (next.TryGetValue(touch.Collider, out float at) && giant.now < at) return; next[touch.Collider] = giant.now + touch.Again; giant.hits.Add((touch.Collider.name, giant.now, number, touch.Direction)); }
            }
            public Transform target;
            public float now;
            public int blows;
            public readonly List<(string who, float at, int blow, Vector3 way)> hits = new List<(string, float, int, Vector3)>();
            public IAreaSource Begin(AreaAsset area) => this;
            public Transform Target => target;
            public Vector3 Weapon => transform.position + Vector3.right * 2f + Vector3.up;
            public IAreaHandler Strike() => new Blow { giant = this, number = blows++ };
            public ProjectileAnswer Touch(Projectile projectile, in ProjectileTouch touch) => ProjectileAnswer.Ends;
        }

        static readonly Vector3 Here = new Vector3(-5000f, 0f, 5000f);
        readonly List<Object> made = new List<Object>();
        AreaAsset area;
        Giant giant;

        T Keep<T>(T item) where T : Object { made.Add(item); return item; }

        [SetUp] public void Make()
        {
            area = Keep(ScriptableObject.CreateInstance<AreaAsset>());
            (area.touches, area.world, area.warns) = (1 << Bodies, 1 << World, 0.3f);
            giant = Keep(new GameObject("Giant")).AddComponent<Giant>();
            giant.transform.position = Here;
            Block("Floor", new Vector3(0f, -0.5f, 0f), new Vector3(60f, 1f, 60f));
        }

        [TearDown] public void Clean()
        {
            foreach (var wave in Object.FindObjectsByType<AreaWave>(FindObjectsInactive.Include)) Object.DestroyImmediate(wave.gameObject);
            foreach (var view in Object.FindObjectsByType<AreaView>(FindObjectsInactive.Include)) Object.DestroyImmediate(view.gameObject);
            foreach (var flies in Object.FindObjectsByType<Projectile>(FindObjectsInactive.Include)) Object.DestroyImmediate(flies.gameObject);
            foreach (var trail in made.OfType<GameObject>().Where(g => g).Select(g => g.GetComponent<WeaponTrail>()).Where(t => t)) Object.DestroyImmediate(trail);
            foreach (var item in made) if (item) Object.DestroyImmediate(item);
            foreach (var band in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include)) if (band.name == "Weapon Trail") Object.DestroyImmediate(band.gameObject);
            made.Clear();
            ((List<AreaWave>)AreaWave.All).Clear();
            ((List<Projectile>)Projectile.Flying).Clear();
        }

        Transform Block(string name, Vector3 at, Vector3 size)
        {
            var block = Keep(new GameObject(name) { layer = World }).AddComponent<BoxCollider>();
            block.size = size;
            block.transform.position = Here + at;
            return block.transform;
        }

        // 1.8 m high and 0.3 m around its middle; its feet are at this place.
        Transform Body(Vector3 feet, string name = "Body")
        {
            var body = Keep(new GameObject(name) { layer = Bodies }).AddComponent<CapsuleCollider>();
            (body.height, body.radius, body.center) = (1.8f, 0.3f, Vector3.up * 0.9f);
            body.transform.position = Here + feet;
            return body.transform;
        }

        static Vector3 Beside(float degrees, float away) => Quaternion.Euler(0f, degrees, 0f) * Vector3.forward * away;

        AreaCall Go(System.Action<float> each = null, float seconds = 6f, float dt = Dt)
        {
            Physics.SyncTransforms();
            // The frame in which it begins counts as over.
            var call = AreaWave.Begin(area, giant.transform, UnityEngine.Time.deltaTime);
            Run(each, seconds, dt);
            return call;
        }

        void Run(System.Action<float> each = null, float seconds = 6f, float dt = Dt)
        {
            for (float t = dt; t < seconds && AreaWave.All.Count > 0; t += dt)
            {
                giant.now = t;
                each?.Invoke(t);
                Physics.SyncTransforms();
                foreach (var wave in AreaWave.All.ToArray()) wave.Tick(dt);
            }
        }

        [Test] public void It_strikes_up_to_its_edge([Values(90f, 180f, 270f, 360f)] float angle, [Values(0f, 6f)] float grows)
        {
            (area.angle, area.grows, area.outer) = (angle, grows, 5f);
            giant.transform.rotation = Quaternion.Euler(0f, 40f, 0f);
            Body(Quaternion.Euler(0f, 40f, 0f) * Beside(0f, 5f + 0.3f - 0.05f), "inside");
            Body(Quaternion.Euler(0f, 40f, 0f) * Beside(20f, 5f + 0.3f + 0.05f), "outside");
            if (angle < 360f)
            {
                // Beside its edge, measured straight away from it.
                float half = angle * 0.5f;
                Vector3 edge = Beside(half, 3f), away = Beside(half + 90f, 1f);
                Body(Quaternion.Euler(0f, 40f, 0f) * (edge + away * 0.25f), "at the side inside");
                Body(Quaternion.Euler(0f, 40f, 0f) * (edge + away * 0.35f), "at the side outside");
            }
            Go();
            CollectionAssert.AreEquivalent(angle < 360f ? new[] { "inside", "at the side inside" } : new[] { "inside" }, giant.hits.Select(h => h.who));
        }

        [Test] public void A_strip_and_a_ring_strike_up_to_their_edges()
        {
            (area.shape, area.length, area.width) = (AreaShape.Strip, 8f, 1.2f);
            Body(new Vector3(0.85f, 0f, 4f), "strip");
            Body(new Vector3(-0.95f, 0f, 4f), "beside");
            Body(new Vector3(0f, 0f, 8.25f), "end");
            Body(new Vector3(0f, 0f, -0.35f), "behind");
            Go();
            CollectionAssert.AreEquivalent(new[] { "strip", "end" }, giant.hits.Select(h => h.who));
            giant.hits.Clear();
            (area.shape, area.inner, area.outer) = (AreaShape.Round, 2f, 5f);
            foreach (var body in made.OfType<GameObject>().Where(g => g.layer == Bodies).ToArray()) Object.DestroyImmediate(body);
            Body(new Vector3(0f, 0f, 1.65f), "in the hole");
            Body(new Vector3(0f, 0f, -1.75f), "at its edge");
            Go();
            CollectionAssert.AreEquivalent(new[] { "at its edge" }, giant.hits.Select(h => h.who));
        }

        [Test] public void A_wave_arrives_in_time_and_strikes_once([Values(1f / 20f, 1f / 60f, 1f / 144f)] float dt)
        {
            (area.grows, area.outer, area.thick) = (14f, 12f, 0.1f);
            foreach (float away in new[] { 2f, 6f, 11f }) Body(Beside(away * 20f, away), away.ToString("0"));
            Go(dt: dt);
            Assert.AreEqual(3, giant.hits.Count);
            foreach (var hit in giant.hits) Assert.AreEqual(0.3f + (float.Parse(hit.who) - 0.3f) / 14f, hit.at, dt + 0.005f);
            Assert.AreEqual(1, giant.blows);
        }

        [Test] public void What_the_wave_has_passed_is_safe_unless_it_lasts([Values(0f, 1.2f)] float lasts)
        {
            (area.grows, area.outer, area.lasts, area.strikesEvery) = (10f, 5f, lasts, 0.5f);
            var body = Body(new Vector3(0f, 0f, 20f));
            Go(t => { if (t > 0.7f) body.position = Here + Vector3.forward * 2f; });
            if (lasts == 0f) Assert.AreEqual(0, giant.hits.Count);
            else
            {
                // From 0.7 s to 2.0 s, every half second.
                Assert.AreEqual(3, giant.hits.Count);
                Assert.AreEqual(0.7f, giant.hits[0].at, 0.04f);
                Assert.AreEqual(1.7f, giant.hits[2].at, 0.08f);
            }
        }

        [Test] public void Whoever_is_higher_or_lower_is_safe()
        {
            (area.low, area.high) = (0f, 0.4f);
            Body(new Vector3(0f, 0.45f, 2f), "jumps");
            Body(new Vector3(0f, 0.35f, -2f), "jumps too low");
            Go();
            CollectionAssert.AreEquivalent(new[] { "jumps too low" }, giant.hits.Select(h => h.who));
        }

        [Test] public void It_comes_again_and_gets_larger()
        {
            (area.times, area.comesEvery, area.larger, area.outer) = (3, 0.7f, 2f, 3f);
            Body(new Vector3(0f, 0f, 2f), "near");
            Body(new Vector3(0f, 0f, 6f), "far");
            Go();
            CollectionAssert.AreEqual(new[] { "near", "near", "near" }, giant.hits.Where(h => h.who == "near").Select(h => h.who));
            var near = giant.hits.Where(h => h.who == "near").ToArray();
            for (int i = 0; i < 3; i++) Assert.AreEqual(0.3f + 0.7f * i, near[i].at, Dt + 0.001f);
            Assert.AreEqual(1.7f, giant.hits.Single(h => h.who == "far").at, Dt + 0.001f);
        }

        [Test] public void Under_the_target_it_follows_until_it_commits([Values(0.4f, 0.15f)] float leaves)
        {
            (area.place, area.warns, area.outer, area.commitsBefore) = (AreaPlace.Target, 0.9f, 1.5f, 0.25f);
            giant.target = Body(new Vector3(0f, 0f, 6f));
            Go(t => { if (t > 0.9f - leaves) giant.target.position = Here + new Vector3(4f, 0f, 6f); });
            Assert.AreEqual(leaves > 0.25f ? 1 : 0, giant.hits.Count);
        }

        [Test] public void Without_a_target_nothing_comes_to_its_feet()
        {
            area.place = AreaPlace.Target;
            Body(new Vector3(0f, 0f, 1f));
            Go();
            Assert.AreEqual(0, giant.hits.Count);
            Assert.AreEqual(0, AreaWave.All.Count);
        }

        [Test] public void A_wall_shelters([Values] bool through)
        {
            area.throughWalls = through;
            Block("Wall", new Vector3(0f, 1.5f, 2f), new Vector3(3f, 3f, 0.2f));
            Body(new Vector3(0f, 0f, 3.5f));
            Go();
            Assert.AreEqual(through ? 1 : 0, giant.hits.Count);
        }

        [Test] public void It_goes_up_and_down_with_the_ground()
        {
            (area.high, area.outer, area.grows) = (0.4f, 6f, 8f);
            // A step of 1 m from 3 m on.
            Block("Step", new Vector3(0f, 0.5f, 6f), new Vector3(10f, 1f, 6f));
            Body(new Vector3(0f, 1f, 5f), "on the step");
            Body(new Vector3(1f, 1.5f, 5f), "jumps on the step");
            Go();
            CollectionAssert.AreEquivalent(new[] { "on the step" }, giant.hits.Select(h => h.who));
        }

        [Test] public void Stopped_what_has_not_struck_never_does()
        {
            (area.times, area.comesEvery, area.grows, area.outer) = (3, 0.5f, 5f, 4f);
            Body(new Vector3(0f, 0f, 3.8f));
            Physics.SyncTransforms();
            var call = AreaWave.Begin(area, giant.transform, UnityEngine.Time.deltaTime);
            Run(t => { if (t > 0.5f) call.Stop(); });
            Assert.AreEqual(1, giant.hits.Count);   // the first was on its way
            Assert.AreEqual(0, AreaWave.All.Count);
        }

        [Test] public void A_projectile_can_leave_one()
        {
            var bomb = Keep(ScriptableObject.CreateInstance<ProjectileAsset>());
            bomb.look = Keep(new GameObject("Bomb"));
            (bomb.speed, bomb.stoppedBy, bomb.area) = (20f, 1 << World, area);
            (area.outer, area.warns) = (2f, 0f);
            Body(new Vector3(0f, 0f, 6.5f));
            Physics.SyncTransforms();
            var flies = Projectile.Launch(new ProjectileLaunch { asset = bomb, from = Here + new Vector3(0f, 3f, 0f), to = Here + new Vector3(0f, 0f, 5f), handler = giant });
            for (int i = 0; i < 60 && flies.isActiveAndEnabled; i++) flies.Fly(Dt);
            Run();
            Assert.AreEqual(1, giant.hits.Count);
        }

        [Test] public void What_is_seen_is_what_strikes([Values(AreaShape.Round, AreaShape.Strip)] AreaShape shape)
        {
            var look = Keep(ScriptableObject.CreateInstance<AreaLook>());
            look.mark = Keep(new Material(Shader.Find("LazyDude/Area Mark")));
            look.leftover = look.mark;
            look.wave = Keep(new Material(Shader.Find("LazyDude/Glow")));
            look.spikes = new[] { Resources.GetBuiltinResource<Mesh>("Cube.fbx") };
            look.spikeMaterial = Keep(new Material(Shader.Find("Universal Render Pipeline/Lit")) { enableInstancing = true });
            (look.leftoverStays, look.leftoverFades, look.spikesStay) = (0.5f, 0.2f, 0.3f);
            (area.look, area.shape, area.grows, area.length, area.outer, area.angle, area.warns) = (look, shape, 8f, 6f, 6f, 200f, 0.2f);
            int waves = 0;
            Go(t =>
            {
                var wave = AreaWave.All.FirstOrDefault(w => w.Strikes);
                var front = Object.FindObjectsByType<MeshFilter>().FirstOrDefault(f => f.name == "Wave" && f.GetComponent<MeshRenderer>().enabled);
                if (!wave || !front) return;
                waves++;
                float reach = front.sharedMesh.vertices.Max(v => shape == AreaShape.Strip ? v.z : new Vector2(v.x, v.z).magnitude);
                Assert.AreEqual(wave.Front, reach, 0.01f);
            });
            Assert.Greater(waves, 20);
            Assert.AreEqual(0, AreaWave.All.Count, "it is gone when nothing is seen any more");
            // The second time nothing new is made.
            int before = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).Length;
            Go();
            Assert.AreEqual(before, Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).Length);
        }

        [Test] public void The_shaders_compile()
        {
            foreach (string name in new[] { "LazyDude/Area Mark", "LazyDude/Glow" })
            {
                var shader = Shader.Find(name);
                Assert.IsNotNull(shader, name);
                Assert.IsFalse(UnityEditor.ShaderUtil.ShaderHasError(shader), name);
            }
        }

        [Test] public void The_inspector_says_what_it_does()
        {
            (area.angle, area.grows, area.outer, area.low, area.high) = (180f, 14f, 12f, 0.8f, 1.3f);
            Assert.AreEqual("180 degrees, 12 m far. After 0.3 s a wave runs over it with 14 m a second, 0.86 s long. Whoever is lower than 0.8 m is safe.", AreaAssetEditor.Describe(area));
            Assert.IsTrue(AreaAssetEditor.Uses(area, nameof(AreaAsset.thick)));
            Assert.IsFalse(AreaAssetEditor.Uses(area, nameof(AreaAsset.length)));
            var problems = new List<string>();
            ((IValidated)area).Validate(problems);
            Assert.IsEmpty(problems);
        }

        [Test] public void A_trail_is_seen_while_the_blade_strikes([Values(1f / 30f, 1f / 60f)] float dt)
        {
            var look = Keep(ScriptableObject.CreateInstance<TrailLook>());
            look.material = Keep(new Material(Shader.Find("LazyDude/Glow")));
            (look.seconds, look.early, look.blade) = (0.2f, 0.05f, new FloatRange(0f, 1f));
            var sword = Keep(new GameObject("Sword"));
            Transform guard = new GameObject("Guard").transform, tip = new GameObject("Tip").transform;
            guard.SetParent(sword.transform, false);
            tip.SetParent(sword.transform, false);
            (guard.localPosition, tip.localPosition) = (Vector3.forward * 0.5f, Vector3.forward * 1.5f);
            var trail = WeaponTrail.Of(sword, guard, tip);
            Assert.AreSame(trail, WeaponTrail.Of(sword, guard, tip));
            float seenFrom = -1f, seenTo = -1f, off = 0f;
            for (float t = dt; t < 1f; t += dt)
            {
                // 600 degrees a second, open from 0.3 s to 0.5 s.
                sword.transform.rotation = Quaternion.Euler(0f, 600f * t, 0f);
                if (t >= 0.3f && !trail.IsOpen && t < 0.45f) trail.Open(look);
                if (t >= 0.5f) trail.Close();
                trail.Tick(dt);
                if (!trail.IsSeen) continue;
                if (seenFrom < 0f) seenFrom = t;
                seenTo = t;
                var mesh = Object.FindObjectsByType<MeshFilter>().Single(f => f.name == "Weapon Trail").sharedMesh;
                var colors = mesh.colors;
                off = Mathf.Max(off, mesh.vertices.Where((v, i) => i % 2 == 1 && colors[i].a > 0.02f).Select(v => Mathf.Abs(v.magnitude - 1.5f)).DefaultIfEmpty(0f).Max());
            }
            Assert.AreEqual(0.3f, seenFrom, dt + 0.001f);
            Assert.AreEqual(0.7f, seenTo, dt * 2f + 0.001f);
            Assert.Less(off, 0.03f, "the band is as round as the swing");
        }
    }
}

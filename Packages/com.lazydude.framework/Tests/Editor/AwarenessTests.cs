using System.Collections.Generic;
using System.Linq;
using LazyDude.Abilities;
using LazyDude.AI;
using LazyDude.Tags;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;

namespace LazyDude.Tests
{
    /// <summary>How an AI becomes sure of somebody: M1 to M14 of the test table.</summary>
    public class AwarenessTests
    {
        const System.Reflection.BindingFlags Own = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        static readonly Vector3 Origin = new Vector3(5000f, 0f, -5000f);
        readonly List<Object> made = new List<Object>();
        readonly List<MonoBehaviour> awake = new List<MonoBehaviour>();
        NavMeshDataInstance navMesh;

        [TearDown] public void TearDown()
        {
            foreach (var component in awake) if (component) component.GetType().GetMethod("OnDisable", Own)?.Invoke(component, null);
            awake.Clear();
            navMesh.Remove();
            foreach (var thing in made) if (thing) Object.DestroyImmediate(thing);
            made.Clear();
        }

        GameObject Make(string name, Vector3 at)
        {
            var thing = new GameObject(name);
            thing.transform.position = Origin + at;
            made.Add(thing);
            return thing;
        }

        T Wake<T>(T component) where T : MonoBehaviour
        {
            typeof(T).GetMethod("Awake", Own)?.Invoke(component, null);
            typeof(T).GetMethod("OnEnable", Own)?.Invoke(component, null);
            awake.Add(component);
            return component;
        }

        class Mind : MonoBehaviour, ISensesOwner, IAgent, IPathMover
        {
            public SensesAsset senses;
            public SensesAsset Senses => senses;
            public Transform Target => null;
            public PathFollower Mover { get; private set; }
            public Vector3? LookAt { get; set; }
            public Vector3 Feet => transform.position;
            public float Radius => 0.3f;
            public float Height => 1.8f;
            public void Walk(Vector3 direction) => transform.position += direction * (1f / 60f);
            public void Prepare() => Mover = new PathFollower(this);
        }

        // Eyes level with the middle of the targets, so that distances are those over the ground.
        Perception Watcher(float interval = 0f, bool gradual = true)
        {
            var asset = ScriptableObject.CreateInstance<SensesAsset>();
            made.Add(asset);
            asset.senses = new List<PerceptionSense> { new SightSense { radius = 20f, loseRadius = 25f, halfAngle = 60f, farHalfAngle = 25f, backwardOffset = 2f, blindRadius = 1.75f, memory = 2f }, new HearingSense { memory = 2f }, new DamageSense { memory = 2f } };
            asset.awareness.gradual = gradual;
            var thing = Make("watcher", Vector3.zero);
            thing.AddComponent<Mind>().senses = asset;
            thing.GetComponent<Mind>().Prepare();
            var perception = thing.AddComponent<Perception>();
            typeof(Perception).GetField("eyes", Own).SetValue(perception, Vector3.up);
            typeof(Perception).GetField("interval", Own).SetValue(perception, interval);
            return Wake(perception);
        }

        PerceptionTarget Target(Vector3 at, GameObject on = null) => Wake((on ? on : Make("target", at)).AddComponent<PerceptionTarget>());

        static float SecondsUntil(Perception watcher, AwarenessLevel level, float step = 1f / 60f, float most = 10f)
        {
            float took = 0f;
            while (watcher.Level < level && took < most) { watcher.Tick(step); took += step; }
            return took;
        }

        static void Pass(Perception watcher, float seconds) { for (int i = 0; i < Mathf.RoundToInt(seconds * 60f); i++) watcher.Tick(1f / 60f); }

        static Vector3 At(float metres, float degrees) => Quaternion.Euler(0f, degrees, 0f) * Vector3.forward * metres;

        [Test] public void IsSureTheSoonerTheCloser([Values(2f, 3f, 6f, 10f, 19.9f)] float metres)   // M1
        {
            var watcher = Watcher();
            Target(At(metres, 0f));
            float expected = metres <= 3f ? 0f : 2.5f * (metres - 3f) / 17f;
            Assert.That(SecondsUntil(watcher, AwarenessLevel.Alert), Is.EqualTo(expected).Within(0.05f));
        }

        [Test] public void TakesAsLongAtAnyFrameRate([Values(1f / 144f, 1f / 30f)] float step, [Values(0f, 0.1f)] float interval)   // M1
        {
            var watcher = Watcher(interval);
            Target(At(12f, 0f));
            Assert.That(SecondsUntil(watcher, AwarenessLevel.Alert, step), Is.EqualTo(2.5f * 9f / 17f).Within(0.1f + interval));
        }

        [Test] public void GoesThroughEveryLevel()   // M2
        {
            var watcher = Watcher();
            var target = Target(At(15f, 0f));
            var levels = new List<AwarenessLevel>();
            watcher.LevelChanged += (known, before) => { Assert.That(known.Target, Is.EqualTo(target)); levels.Add(known.Level); };
            watcher.Tick(1f / 60f);
            Assert.That(watcher.Sees(target), "it sees him");
            Assert.That(watcher.Level, Is.EqualTo(AwarenessLevel.Unaware), "but makes nothing of it yet");
            Pass(watcher, 3f);
            Assert.That(levels, Is.EqualTo(new[] { AwarenessLevel.Suspicious, AwarenessLevel.Search, AwarenessLevel.Alert }));
        }

        [Test] public void IsSlowerAtTheEdge()   // M3
        {
            var watcher = Watcher();
            var target = Target(At(8f, 0f));
            float middle = SecondsUntil(watcher, AwarenessLevel.Alert);
            watcher.ForgetAll();
            target.transform.position = Origin + At(8f, 52f);
            Assert.That(SecondsUntil(watcher, AwarenessLevel.Alert), Is.InRange(middle * 1.4f, middle * 2.1f));
        }

        [TestCase(4f, 50f, true), TestCase(15f, 20f, true), TestCase(15f, 45f, false), TestCase(19f, 30f, false), TestCase(5f, 180f, false)]
        public void SeesNarrowerFarAway(float metres, float degrees, bool seen)   // M4
        {
            var watcher = Watcher();
            var target = Target(At(metres, degrees));
            watcher.Tick(0.01f);
            Assert.That(watcher.Sees(target), Is.EqualTo(seen));
        }

        [Test] public void SomebodyCoveredSeemsFartherAway()   // M5
        {
            var watcher = Watcher();
            var target = Target(At(6f, 0f));
            target.Cover("crouch", 0.5f);
            Assert.That(SecondsUntil(watcher, AwarenessLevel.Alert), Is.EqualTo(2.5f * 9f / 17f).Within(0.05f), "6 m are like 12 m");
            watcher.ForgetAll();
            target.transform.position = Origin + At(11f, 0f);
            watcher.Tick(0.1f);
            Assert.That(watcher.Sees(target), Is.False, "like 22 m");
            target.Cover("grass", 0.3f);
            Assert.That(target.Visibility, Is.EqualTo(0.15f).Within(1e-4f));
            target.transform.position = Origin + At(3.5f, 0f);
            watcher.Tick(0.1f);
            Assert.That(watcher.Sees(target), Is.False, "both count");
            target.Uncover("grass");
            target.Uncover("crouch");
            Assert.That(target.Visibility, Is.EqualTo(1f));
            target.Cover("smoke", 0f);
            watcher.Tick(0.1f);
            Assert.That(watcher.Sees(target), Is.False, "not to be seen at all");
        }

        [Test] public void OnceSureItSeesThroughCover()   // M6
        {
            var watcher = Watcher();
            var target = Target(At(8f, 0f));
            SecondsUntil(watcher, AwarenessLevel.Alert);
            target.Cover("grass", 0.1f);
            target.transform.position = Origin + At(18f, 50f);
            Pass(watcher, 5f);
            Assert.That(watcher.Sees(target));
            Assert.That(watcher.Level, Is.EqualTo(AwarenessLevel.Alert));
        }

        [Test] public void LosesHimLittleByLittle()   // M7
        {
            var watcher = Watcher();
            var target = Target(At(8f, 0f));
            SecondsUntil(watcher, AwarenessLevel.Alert);
            target.transform.position = Origin + At(30f, 180f);
            Pass(watcher, 1.9f);
            Assert.That(watcher.Level, Is.EqualTo(AwarenessLevel.Alert), "its memory");
            Pass(watcher, 0.2f);
            Assert.That(watcher.Level, Is.EqualTo(AwarenessLevel.Search));
            Assert.That(watcher.IsOnGuard);
            Assert.That(watcher.MostSuspicious.LastPosition.z - Origin.z, Is.EqualTo(8f).Within(0.01f), "where it last saw him");
            watcher.HoldsAwareness = true;
            Pass(watcher, 4f);
            Assert.That(watcher.Level, Is.EqualTo(AwarenessLevel.Search), "as long as it searches");
            watcher.HoldsAwareness = false;
            Pass(watcher, 2f);
            Assert.That(watcher.Level, Is.EqualTo(AwarenessLevel.Suspicious));
            Pass(watcher, 3.2f);
            Assert.That(watcher.Find(target), Is.Null, "forgotten");
            target.transform.position = Origin + At(12f, 0f);
            Assert.That(SecondsUntil(watcher, AwarenessLevel.Alert), Is.EqualTo(2.5f * 9f / 17f / 2f).Within(0.05f), "on its guard it is twice as fast");
        }

        [Test] public void AGlimpseFadesAway()   // M7
        {
            var watcher = Watcher();
            var target = Target(At(10f, 0f));
            Pass(watcher, 0.5f);
            target.transform.position = Origin + At(30f, 180f);
            Assert.That(watcher.Level, Is.EqualTo(AwarenessLevel.Suspicious));
            Pass(watcher, 1.9f);
            Assert.That(watcher.Level, Is.EqualTo(AwarenessLevel.Suspicious), "it holds first");
            Pass(watcher, 3f);
            Assert.That(watcher.Find(target), Is.Null);
            Assert.That(watcher.IsOnGuard, Is.False, "it never was sure");
        }

        [Test] public void NoisesAloneMakeItSearch()   // M8
        {
            var watcher = Watcher();
            var target = Target(At(7f, 180f));
            Noise.Make(target.transform.position, 8f, target);
            Assert.That(watcher.Level, Is.EqualTo(AwarenessLevel.Suspicious));
            Assert.That(watcher.MostSuspicious.LastPosition, Is.EqualTo(target.transform.position));
            for (int i = 0; i < 20; i++) Noise.Make(target.transform.position, 8f, target);
            Assert.That(watcher.Level, Is.EqualTo(AwarenessLevel.Search), "never sure by that alone");
            watcher.CalmDown();
            Assert.That(watcher.Level, Is.EqualTo(AwarenessLevel.Unaware));
            target.transform.position = Origin + At(2f, 180f);
            Noise.Make(target.transform.position, 40f, target);
            Assert.That(watcher.Find(target).Awareness, Is.InRange(0.67f, 0.7f), "louder right beside it");
        }

        [Test] public void KeepsTrackOfWhomItKnowsByNoises()   // M8
        {
            var watcher = Watcher();
            var target = Target(At(5f, 0f));
            SecondsUntil(watcher, AwarenessLevel.Alert);
            target.transform.position = Origin + At(5f, 180f);
            for (int i = 0; i < 10; i++) { Noise.Make(target.transform.position, 8f, target); Pass(watcher, 1f); }
            Assert.That(watcher.Level, Is.EqualTo(AwarenessLevel.Alert));
            Assert.That(watcher.Find(target).LastPosition, Is.EqualTo(target.transform.position));
            Pass(watcher, 2.1f);
            Assert.That(watcher.Level, Is.LessThan(AwarenessLevel.Alert), "he keeps still");
        }

        [Test] public void DamageAndBeingToldMakeItSure()   // M9
        {
            var watcher = Watcher();
            var target = Target(At(9f, 180f));
            watcher.ReportDamage(target);
            Assert.That(watcher.Level, Is.EqualTo(AwarenessLevel.Alert));
            watcher.ForgetAll();
            Assert.That(watcher.Level, Is.EqualTo(AwarenessLevel.Unaware));
            watcher.Suspect(target, Origin + Vector3.right, 0.8f);
            Assert.That(watcher.Level, Is.EqualTo(AwarenessLevel.Search));
            watcher.Suspect(target, Origin + Vector3.right, 0.4f);
            Assert.That(watcher.Level, Is.EqualTo(AwarenessLevel.Search), "never less than before");
            watcher.Tell(target, 1f);
            Assert.That(watcher.Level, Is.EqualTo(AwarenessLevel.Alert));
        }

        [Test] public void WithoutTheMeterItIsSureAtOnce()   // M10
        {
            var watcher = Watcher(gradual: false);
            var target = Target(At(18f, 0f));
            watcher.Tick(0.01f);
            Assert.That(watcher.Level, Is.EqualTo(AwarenessLevel.Alert));
            target.transform.position = Origin + At(30f, 180f);
            Pass(watcher, 2.1f);
            Assert.That(watcher.Find(target), Is.Null, "its memory is over and nothing is left");
            Noise.Make(Origin + At(3f, 180f), 8f, target);
            Assert.That(watcher.Level, Is.EqualTo(AwarenessLevel.Alert));
        }

        [Test] public void ABoxHidesWhoStandsInIt()   // M13
        {
            var place = Make("haystack", new Vector3(4f, 2f, 0f)).AddComponent<Concealment>();
            Wake(place);
            place.Size = new Vector3(4f, 1.5f, 2f);
            Vector3 middle = place.transform.position;
            Assert.That(HidingPlaces.Around(middle), Is.EqualTo(1f));
            Assert.That(HidingPlaces.Around(middle + new Vector3(1.9f, 1.4f, 0.9f)), Is.EqualTo(1f), "in a corner");
            Assert.That(HidingPlaces.Around(middle + Vector3.down * 0.2f), Is.EqualTo(1f), "the ground is uneven");
            Assert.That(HidingPlaces.Around(middle + Vector3.forward * 1.1f), Is.Zero, "behind it");
            Assert.That(HidingPlaces.Around(middle + Vector3.up * 1.6f), Is.Zero, "on top of it");
            Assert.That(HidingPlaces.Around(middle + Vector3.down * 2f), Is.Zero, "in the cellar");
            place.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            place.transform.localScale = Vector3.one * 3f;
            Assert.That(HidingPlaces.Around(middle + Vector3.forward * 1.9f), Is.EqualTo(1f), "it turns with its object");
            Assert.That(HidingPlaces.Around(middle + Vector3.right * 1.1f), Is.Zero, "its size is in metres, whatever the scale");
        }

        class Smoke : IHidingPlace
        {
            public float thick;
            public float Around(Vector3 feet) => thick;
        }

        [Test] public void TheBestPlaceCounts()   // M14
        {
            var place = Make("bush", Vector3.zero).AddComponent<Concealment>();
            Wake(place);
            place.Amount = 0.4f;
            var smoke = new Smoke { thick = 0.7f };
            HidingPlaces.Add(smoke);
            HidingPlaces.Add(smoke);
            try
            {
                Assert.That(HidingPlaces.Around(Origin), Is.EqualTo(0.7f), "not both together");
                smoke.thick = 0.1f;
                Assert.That(HidingPlaces.Around(Origin), Is.EqualTo(0.4f));
            }
            finally { HidingPlaces.Remove(smoke); }
            smoke.thick = 1f;
            Assert.That(HidingPlaces.Around(Origin), Is.EqualTo(0.4f), "added twice, removed once, gone");
            Assert.That(HidingPlaces.Around(Origin + Vector3.right * 5f), Is.Zero);
        }

        [Test] public void FootstepsCarryFartherTheFasterHeIs()   // M11
        {
            var cue = new NoiseCue { radius = 3.5f, bySpeed = true, fastRadius = 14f, speed = new FloatRange(1.85f, 5.85f) };
            Assert.That(cue.RadiusAt(0f), Is.EqualTo(3.5f));
            Assert.That(cue.RadiusAt(3.5f), Is.EqualTo(7.83f).Within(0.01f));
            Assert.That(cue.RadiusAt(9f), Is.EqualTo(14f));

            var heard = new List<Noise>();
            var watcher = Watcher();
            watcher.Heard += heard.Add;
            var maker = Make("maker", At(3f, 180f));
            var body = maker.AddComponent<AbilitySystemComponent>();
            var target = Target(default, maker);
            var tag = new GameplayTag("Test.Quiet");
            cue.when.none.Add(tag);
            cue.OnExecute(new CueContext(new GameplayTag("Cue.Step"), body, null));
            Assert.That(heard.Count, Is.EqualTo(1));
            Assert.That(heard[0].Source, Is.EqualTo(target));
            body.Tags.Add(tag);
            cue.OnExecute(new CueContext(new GameplayTag("Cue.Step"), body, null));
            Assert.That(heard.Count, Is.EqualTo(1), "he is quiet now");
            body.Tags.Remove(tag);
            var victim = Make("victim", At(2f, 180f)).AddComponent<AbilitySystemComponent>();
            cue.OnExecute(new CueContext(new GameplayTag("Cue.Hit"), victim, new EffectContext { instigator = body, point = Origin + At(2f, 180f) }));
            Assert.That(heard[1].Source, Is.EqualTo(target), "the one who struck");
            Assert.That(heard[1].Position, Is.EqualTo(Origin + At(2f, 180f)));
        }

        #region In the state tree
        StateTreeInstance Run(Perception watcher, StateTask task)
        {
            var tree = ScriptableObject.CreateInstance<StateTree>();
            tree.Add("It").tasks.Add(task);
            var run = new StateTreeInstance(tree, watcher.gameObject);
            Object.DestroyImmediate(tree);
            run.Start();
            return run;
        }

        [Test] public void LooksWhereItNoticedSomething([Values(40f, 100f)] float side)   // M12
        {
            var watcher = Watcher();
            var mind = watcher.GetComponent<Mind>();
            var target = Target(At(5f, side));
            watcher.Suspect(target, target.Center, 0.5f);
            var run = Run(watcher, new LookWhereNoticedTask());
            // Without a Look At on the model only the body can turn.
            Assert.That(mind.LookAt, Is.EqualTo(target.Center));
            watcher.Suspect(target, Origin, 0.5f);
            run.Tick(0.5f);
            Assert.That(mind.LookAt, Is.EqualTo(Origin), "the place has changed");
            watcher.CalmDown();
            run.Tick(0.5f);
            Assert.That(mind.LookAt, Is.Null, "it is done");
            run.Dispose();
        }

        [Test] public void SearchesAtSomePlacesAround([NUnit.Framework.Range(1, 6)] int seed)   // M12
        {
            Random.InitState(seed);
            var sources = new List<NavMeshBuildSource>
            {
                new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Box, size = new Vector3(40f, 1f, 40f), transform = Matrix4x4.Translate(Origin + Vector3.down * 0.5f) },
                new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Box, size = new Vector3(40f, 3f, 1f), area = 1, transform = Matrix4x4.Translate(Origin + new Vector3(0f, 0.5f, 2f)) },   // a wall from one end to the other
            };
            navMesh = NavMesh.AddNavMeshData(NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByIndex(0), sources, new Bounds(Origin, Vector3.one * 50f), Vector3.zero, Quaternion.identity));
            var watcher = Watcher();
            var mind = watcher.GetComponent<Mind>();
            var run = Run(watcher, new SearchAroundTask { places = new FloatRange(3f, 3f), distance = new FloatRange(2.5f, 5f), looks = new FloatRange(1f, 1f), seconds = new FloatRange(0.5f, 0.5f) });
            var looked = new List<Vector3>();
            for (int i = 0; i < 60 * 60; i++)
            {
                run.Tick(1f / 60f);
                mind.Mover.Tick();
                if (mind.LookAt != null && (looked.Count == 0 || Vector3.Distance(looked[^1], mind.Feet) > 0.5f)) looked.Add(mind.Feet);
                if (looked.Count == 3 && mind.LookAt == null) break;
            }
            run.Dispose();
            Assert.That(looked.Count, Is.EqualTo(3), string.Join(" ", looked.Select(p => p - Origin)));
            foreach (var place in looked)
            {
                Assert.That(LazyMath.Flat(place - Origin).magnitude, Is.InRange(1.8f, 5.6f));
                Assert.That(place.z - Origin.z, Is.LessThan(1.6f), "not behind the wall");
            }
        }

        [Test] public void HoldsAndLetsGoInTheTree()   // M12
        {
            var watcher = Watcher();
            var target = Target(At(5f, 180f));
            watcher.Suspect(target, target.Center, 0.8f);
            var run = Run(watcher, new StayAwareTask());
            Assert.That(watcher.HoldsAwareness);
            run.Dispose();
            Assert.That(watcher.HoldsAwareness, Is.False);
            Run(watcher, new CalmDownTask()).Dispose();
            Assert.That(watcher.Level, Is.EqualTo(AwarenessLevel.Unaware));
        }
        #endregion

        [Test] public void SaysWhatMakesNoSense()   // M10
        {
            var asset = ScriptableObject.CreateInstance<SensesAsset>();
            made.Add(asset);
            var problems = new List<string>();
            asset.Validate(problems);
            Assert.That(problems, Is.Empty);
            asset.awareness = new AwarenessSettings { gradual = true, suspicious = 0.8f, search = 0.5f, drain = 0f };
            asset.senses = new List<PerceptionSense> { new SightSense { sureAtOnce = 30f }, new HearingSense { faint = 0.8f, loud = 0.2f } };
            asset.Validate(problems);
            Assert.That(problems.Count, Is.EqualTo(4), string.Join("\n", problems));
        }
    }
}

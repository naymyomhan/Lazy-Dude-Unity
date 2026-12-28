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
    /// <summary>Senses, places and walking: P1 to P7, Q1 to Q6, O1 to O3 and W1 to W4 of the test tables.</summary>
    public class AiTests
    {
        readonly List<GameObject> made = new List<GameObject>();
        NavMeshDataInstance navMesh;
        NavMeshLinkInstance link;

        // Far away from everything that the open scene may contain.
        static readonly Vector3 Origin = new Vector3(5000f, 0f, 5000f);

        [TearDown] public void TearDown()
        {
            navMesh.Remove();
            link.Remove();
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

        // Components do not wake up by themselves outside Play Mode.
        static T Wake<T>(T component) where T : MonoBehaviour
        {
            const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            typeof(T).GetMethod("Awake", any)?.Invoke(component, null);
            typeof(T).GetMethod("OnEnable", any)?.Invoke(component, null);
            return component;
        }

        static void Sleep(MonoBehaviour component)
            => component.GetType().GetMethod("OnDisable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(component, null);

        PerceptionTarget Target(Vector3 at) => Wake(Make("target", at).AddComponent<PerceptionTarget>());

        Perception Watcher(params PerceptionSense[] senses)
        {
            var perception = Make("watcher", Vector3.zero).AddComponent<Perception>();
            typeof(Perception).GetField("senses", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(perception, senses.ToList());
            typeof(Perception).GetField("interval", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(perception, 0f);
            return Wake(perception);
        }

        void Wall(Vector3 at, Vector3 size)
        {
            var wall = Make("wall", at);
            wall.AddComponent<BoxCollider>().size = size;
            Physics.SyncTransforms();
        }

        void Floor(float size, params (Vector3 at, Vector3 size)[] holes) => Floor(size, 1, holes);   // area 1: not walkable

        void Floor(float size, int area, params (Vector3 at, Vector3 size)[] boxes)
        {
            var sources = new List<NavMeshBuildSource> { Box(Vector3.down * 0.5f, new Vector3(size, 1f, size), 0) };
            foreach (var box in boxes) sources.Add(Box(box.at, box.size, area));
            var settings = NavMesh.GetSettingsByIndex(0);
            var data = NavMeshBuilder.BuildNavMeshData(settings, sources, new Bounds(Origin, Vector3.one * (size + 10f)), Vector3.zero, Quaternion.identity);
            navMesh = NavMesh.AddNavMeshData(data);

            static NavMeshBuildSource Box(Vector3 at, Vector3 size, int area)
                => new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Box, size = size, area = area, transform = Matrix4x4.Translate(Origin + at) };
        }

        #region Senses
        [Test] public void SeesInsideTheConeOnly()   // P1
        {
            var eyes = new SightSense { radius = 10f, loseRadius = 12f, halfAngle = 45f, backwardOffset = 0f, blindRadius = 0f, memory = 2f };
            var watcher = Watcher(eyes);
            var target = Target(new Vector3(0f, 0f, 8f));
            watcher.Tick(0.1f);
            Assert.That(watcher.Sees(target));
            target.transform.position = Origin + new Vector3(0f, 0f, 11f);
            watcher.Tick(0.1f);
            Assert.That(watcher.Sees(target), "still seen up to the lose radius");
            target.transform.position = Origin + new Vector3(8f, 0f, 2f);
            watcher.Tick(0.1f);
            Assert.That(watcher.Sees(target), Is.False, "beside the cone");
            Assert.That(watcher.Find(target), Is.Not.Null, "but remembered");
            Sleep(target);
        }

        [Test] public void AWallHides()   // P2
        {
            var watcher = Watcher(new SightSense { backwardOffset = 0f, blindRadius = 0f });
            var target = Target(new Vector3(0f, 0f, 8f));
            Wall(new Vector3(0f, 1f, 4f), new Vector3(4f, 4f, 0.2f));
            watcher.Tick(0.1f);
            Assert.That(watcher.Sees(target), Is.False);
            target.Points = new[] { Vector3.up, Vector3.up * 9f };
            watcher.Tick(0.1f);
            Assert.That(watcher.Sees(target), "one free point is enough");
            Sleep(target);
        }

        [Test] public void ForgetsAfterTheMemoryTime()   // P3
        {
            var watcher = Watcher(new SightSense { memory = 2f });
            var target = Target(new Vector3(0f, 0f, 5f));
            var log = new List<string>();
            watcher.Noticed += _ => log.Add("noticed");
            watcher.Lost += _ => log.Add("lost");
            watcher.Forgotten += _ => log.Add("forgotten");
            watcher.Tick(0.1f);
            Vector3 seenAt = target.Center;
            target.transform.position = Origin + new Vector3(0f, 0f, 100f);
            watcher.Tick(0.1f);
            watcher.Tick(1.7f);
            Assert.That(log, Is.EqualTo(new[] { "noticed", "lost" }));
            Assert.That(watcher.Find(target).LastPosition, Is.EqualTo(seenAt));
            watcher.Tick(0.3f);
            Assert.That(log, Is.EqualTo(new[] { "noticed", "lost", "forgotten" }));
            Assert.That(watcher.Targets, Is.Empty);
            Sleep(target);
        }

        [Test] public void ForgetsWhomItDoesNotCareAboutAnyMore()   // P7
        {
            GameplayTag dead = new GameplayTag("Test.Dead");
            var watcher = Watcher(new SightSense { memory = 2f }, new DamageSense { memory = 3f });
            var whom = new GameplayTagQuery();
            whom.none.Add(dead);
            typeof(Perception).GetField("whom", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(watcher, whom);
            var thing = Make("target", new Vector3(0f, 0f, 5f));
            var body = thing.AddComponent<AbilitySystemComponent>();
            var target = Wake(thing.AddComponent<PerceptionTarget>());
            int forgotten = 0;
            watcher.Forgotten += _ => forgotten++;
            watcher.Tick(0.1f);
            Assert.That(watcher.Sees(target), Is.True);
            body.Tags.Add(dead);
            watcher.Tick(0.1f);
            Assert.That(watcher.Find(target), Is.Null, "in full view, and still in its memory");
            Assert.That(forgotten, Is.EqualTo(1));
            watcher.ReportDamage(target);
            Assert.That(watcher.Find(target), Is.Null);
            body.Tags.Remove(dead);
            watcher.Tick(0.1f);
            Assert.That(watcher.Sees(target), Is.True, "it matters again");
            Sleep(target);
        }

        [Test] public void HearsNoises()   // P4
        {
            var watcher = Watcher(new HearingSense { throughWalls = 0.5f });
            var target = Target(new Vector3(0f, 0f, -8f));
            int heard = 0;
            watcher.Heard += _ => heard++;
            Noise.Make(target.transform.position, 6f, target);
            Assert.That(heard, Is.Zero, "too far");
            Noise.Make(target.transform.position, 10f, target);
            Assert.That(heard, Is.EqualTo(1), "behind the back is fine");
            Assert.That(watcher.Find(target).LastPosition, Is.EqualTo(target.transform.position));
            Wall(new Vector3(0f, 1f, -4f), new Vector3(6f, 6f, 0.2f));
            Noise.Make(target.transform.position, 10f, target);
            Assert.That(heard, Is.EqualTo(1), "a wall halves the distance");
            Noise.Make(target.transform.position, 20f);
            Assert.That(heard, Is.EqualTo(2), "nobody made it, still heard");
            Sleep(watcher);
            Noise.Make(target.transform.position, 20f);
            Assert.That(heard, Is.EqualTo(2));
            Sleep(target);
        }

        [Test] public void DamageTellsWhoItWas()   // P5
        {
            var watcher = Watcher(new DamageSense { memory = 3f });
            var target = Target(new Vector3(0f, 0f, -30f));
            watcher.ReportDamage(target);
            Assert.That(watcher.Find(target), Is.Not.Null);
            Assert.That(watcher.Find(target).IsNoticed, Is.False);
            watcher.Tick(3.1f);
            Assert.That(watcher.Find(target), Is.Null);
            Sleep(target);
        }

        [Test] public void ProximityKeepsTrack()   // P6
        {
            var watcher = Watcher(new DamageSense { memory = 1f }, new ProximitySense { radius = 5f, onlyKnown = true, memory = 1f });
            var target = Target(new Vector3(0f, 0f, -3f));
            watcher.Tick(1f);
            Assert.That(watcher.Find(target), Is.Null, "does not discover anybody");
            watcher.ReportDamage(target);
            watcher.Tick(0.5f);
            watcher.Tick(5f);
            Assert.That(watcher.Find(target), Is.Not.Null, "known and close: stays known");
            target.transform.position = Origin + Vector3.back * 10f;
            watcher.Tick(0.1f);
            watcher.Tick(1f);
            Assert.That(watcher.Find(target), Is.Null);
            Sleep(target);
        }
        #endregion

        #region Places
        EnvironmentQuery Query(QueryGenerator points, params QueryTest[] tests)
        {
            var query = ScriptableObject.CreateInstance<EnvironmentQuery>();
            (query.points, query.tests) = (points, tests.ToList());
            return query;
        }

        static RingGenerator Ring(float inner, float outer, int rings = 2) => new RingGenerator { innerRadius = inner, outerRadius = outer, rings = rings, navMeshDistance = 0f };

        [Test] public void RingAndGridMakeTheirPoints()   // Q1
        {
            Transform self = Make("self", Vector3.zero).transform, target = Make("target", Vector3.forward * 10f).transform;
            var ring = Query(Ring(3f, 6f)).FindAll(self, target);
            Assert.That(ring.Count, Is.EqualTo(32));
            Assert.That(ring.All(p => Mathf.Abs(Vector3.Distance(p.Position, target.position) - 3f) < 0.01f || Mathf.Abs(Vector3.Distance(p.Position, target.position) - 6f) < 0.01f));
            var piece = Query(new RingGenerator { rings = 1, outerRadius = 4f, arc = 90f, pointsPerRing = 5, navMeshDistance = 0f }).FindAll(self, target);
            Assert.That(piece.All(p => Vector3.Angle(p.Position - target.position, self.position - target.position) <= 45.1f), "the piece lies on the side of the other one");
            Assert.That(Query(new GridGenerator { halfSize = 4f, spacing = 2f, navMeshDistance = 0f }).FindAll(self, target).Count, Is.EqualTo(25));
        }

        [Test] public void TestsRuleOutAndScore()   // Q2
        {
            Transform self = Make("self", Vector3.zero).transform, target = Make("target", Vector3.forward * 10f).transform;
            var query = Query(Ring(4f, 4f, 1), new SideTest { best = 180f, min = 90f }, new DistanceTest { from = QuerySubject.Target, max = 5f, best = 4f, weight = 0f });
            Assert.That(query.FindBest(self, target, out var best));
            Assert.That(Vector3.Distance(best, target.position + Vector3.back * 4f), Is.LessThan(0.01f), "behind the target's back");
            var all = query.FindAll(self, target);
            Assert.That(all.Count(p => p.IsGood), Is.EqualTo(9));
            Assert.That(all[0].Score, Is.EqualTo(1f).Within(0.001f));
            query.tests.Add(new DistanceTest { from = QuerySubject.Target, max = 1f });
            Assert.That(query.FindBest(self, target, out _), Is.False);
        }

        class CountingTest : QueryTest
        {
            public int asked;
            public override bool IsExpensive => true;
            public override bool Judge(QueryRun run, Vector3 point, out float score) { asked++; score = 1f; return true; }
        }

        [Test] public void ExpensiveTestsStopEarly()   // Q3
        {
            Transform self = Make("self", Vector3.zero).transform, target = Make("target", Vector3.forward * 10f).transform;
            var counting = new CountingTest { weight = 0.1f };
            var query = Query(Ring(4f, 4f, 1), new SideTest(), counting);
            query.FindBest(self, target, out var best);
            Assert.That(counting.asked, Is.LessThan(4), "of 16");
            Assert.That(Vector3.Distance(best, query.FindAll(self, target)[0].Position), Is.LessThan(0.001f), "and finds the same point");
        }

        [Test] public void CoverIsBehindAWall()   // Q4
        {
            Transform self = Make("self", Vector3.zero).transform, target = Make("target", Vector3.forward * 10f).transform;
            Wall(new Vector3(0f, 1f, 5f), new Vector3(4f, 4f, 0.2f));
            Assert.That(Query(new GridGenerator { around = QuerySubject.Self, halfSize = 8f, spacing = 2f, navMeshDistance = 0f }, new SightTest { hidden = true }, new DistanceTest { max = 30f }).FindBest(self, target, out var place));
            Assert.That(place.z - Origin.z, Is.LessThan(5f));
            Assert.That(Mathf.Abs(place.x - Origin.x), Is.LessThan(4.1f));
        }

        [Test] public void PathsNeedAWay()   // Q5
        {
            Floor(40f, (new Vector3(0f, 0.5f, 5f), new Vector3(60f, 3f, 1f)));   // a trench across the whole floor
            Transform self = Make("self", Vector3.zero).transform, target = Make("target", new Vector3(0f, 0f, 10f)).transform;
            var points = new GridGenerator { around = QuerySubject.Self, halfSize = 10f, spacing = 2f };
            var good = Query(points, new PathTest()).FindAll(self, target).Where(p => p.IsGood).ToList();
            Assert.That(good, Is.Not.Empty);
            Assert.That(good.All(p => p.Position.z < Origin.z + 5f), "nothing beyond the trench");
            Assert.That(Vector3.Distance(good[0].Position, self.position), Is.LessThan(0.5f), "the shortest way is best");
        }

        [Test] public void SpacingKeepsAwayFromOthers()   // Q6
        {
            Transform self = Make("self", Vector3.zero).transform;
            var friend = Target(new Vector3(0f, 0f, 6f));
            var target = Make("target", Vector3.forward * 10f).transform;
            var query = Query(new RingGenerator { rings = 1, outerRadius = 4f, navMeshDistance = 0f }, new SpacingTest { min = 2f, enough = 20f });
            query.FindBest(self, target, out var best);
            Assert.That(Vector3.Distance(best, friend.transform.position), Is.GreaterThan(7f), "on the other side");
            Sleep(friend);
        }
        #endregion

        #region Smart objects
        SmartObject Bench(Vector3 at) => Wake(Make("bench", at).AddComponent<SmartObject>());

        [Test] public void OnePlaceForOneUser()   // O1
        {
            var bench = Bench(Vector3.forward * 3f);
            GameObject a = Make("a", Vector3.zero), b = Make("b", Vector3.zero);
            var claim = SmartObject.ClaimNearest(a, GameplayTag.None, 10f);
            Assert.That(claim, Is.Not.Null);
            Assert.That(SmartObject.ClaimNearest(b, GameplayTag.None, 10f), Is.Null);
            claim.Release();
            Assert.That(SmartObject.ClaimNearest(b, GameplayTag.None, 10f), Is.Not.Null, "never used, so free at once");
            Object.DestroyImmediate(b);
            Assert.That(bench.IsFree(0), "its user is gone");
            Sleep(bench);
        }

        [Test] public void FindsByActivityAndDistance()   // O2
        {
            var near = Bench(Vector3.forward * 3f);
            var far = Bench(Vector3.forward * 6f);
            far.Activities.Add(new GameplayTag("Activity.Sit.Bench"));
            var user = Make("a", Vector3.zero);
            Assert.That(SmartObject.ClaimNearest(user, new GameplayTag("Activity.Sit"), 4f), Is.Null, "too far away");
            Assert.That(SmartObject.ClaimNearest(user, new GameplayTag("Activity.Sit"), 10f).Object, Is.EqualTo(far));
            Assert.That(SmartObject.ClaimNearest(user, GameplayTag.None, 10f).Object, Is.EqualTo(near));
            Sleep(near);
            Sleep(far);
        }

        [Test] public void TellsWhenItIsUsed()   // O3
        {
            var bench = Bench(Vector3.forward * 3f);
            var log = new List<string>();
            bench.UseStarted += _ => log.Add("start");
            bench.UseEnded += _ => log.Add("end");
            var claim = bench.Claim(0, Make("a", Vector3.zero));
            claim.Use();
            claim.Release();
            claim.Release();
            Assert.That(log, Is.EqualTo(new[] { "start", "end" }));
            Assert.That(claim.IsValid, Is.False);
            Assert.That(bench.IsFree(0), Is.False, "waits for its cooldown");
            Sleep(bench);
        }
        #endregion

        class Walker : IPathMover
        {
            public Vector3 Feet { get; set; } = Origin;
            public float Radius => 0.4f;
            public float Height => 1.8f;
            public void Walk(Vector3 direction) => Feet += direction * 0.1f;
        }

        [Test] public void WalksAroundAHole()   // W1
        {
            Floor(40f, (new Vector3(0f, 0.5f, 5f), new Vector3(10f, 3f, 2f)));
            var walker = new Walker();
            var follower = new PathFollower(walker);
            follower.MoveTo(Origin + Vector3.forward * 10f, 0.1f);
            Assert.That(follower.Status, Is.EqualTo(MoveStatus.Moving));
            float side = 0f;
            for (int i = 0; i < 1000 && follower.IsMoving; i++) { follower.Tick(); side = Mathf.Max(side, Mathf.Abs(walker.Feet.x - Origin.x)); }
            Assert.That(follower.Status, Is.EqualTo(MoveStatus.Reached));
            Assert.That(side, Is.GreaterThan(4.5f));
            follower.MoveTo(Origin + Vector3.forward * 500f, 0.1f);
            Assert.That(follower.Status, Is.EqualTo(MoveStatus.Failed), "no NavMesh there");
        }

        class Climber : Walker, ILinkCrosser
        {
            public bool busy;
            public int asked, crossed;
            public Vector3 from, to;
            public bool IsCrossing { get; set; }
            public bool Cross(Vector3 from, Vector3 to)
            {
                asked++;
                if (busy) return false;
                (this.from, this.to, IsCrossing) = (from, to, true);
                crossed++;
                return true;
            }
            public void Arrive() => (Feet, IsCrossing) = (to, false);
        }

        // A block of 3 m with a way down in the middle of one side.
        void Ledge()
        {
            Floor(40f, 0, (new Vector3(0f, 1.5f, -8f), new Vector3(10f, 3f, 6f)));
            link = NavMesh.AddLink(new NavMeshLinkData
            {
                startPosition = Origin + new Vector3(0f, 3f, -5.5f), endPosition = Origin + new Vector3(0f, 0f, -3f),
                width = 4f, costModifier = -1f, area = 2, bidirectional = false, agentTypeID = NavMesh.GetSettingsByIndex(0).agentTypeID,
            });
        }

        [Test] public void HandsLinksOverToTheBody([Values(0f, 3f)] float side)   // W4
        {
            Ledge();
            var climber = new Climber { Feet = Origin + new Vector3(side, 3f, -9f), busy = true };
            var follower = new PathFollower(climber);
            follower.MoveTo(Origin + Vector3.forward * 6f, 0.1f);
            for (int i = 0; i < 200; i++) follower.Tick();
            Assert.That(climber.asked, Is.GreaterThan(10), "asks until it is not busy any more");
            Assert.That(LazyMath.Flat(climber.Feet - Origin).z, Is.EqualTo(-5.5f).Within(0.3f), "waits at the edge");
            climber.busy = false;
            follower.Tick();
            Assert.That(climber.crossed, Is.EqualTo(1));
            Assert.That(climber.from.y - Origin.y, Is.EqualTo(3f).Within(0.2f));
            Assert.That(climber.to.y - Origin.y, Is.EqualTo(0f).Within(0.2f));
            Vector3 onTheWay = climber.Feet;
            for (int i = 0; i < 50; i++) follower.Tick();
            Assert.That(climber.Feet, Is.EqualTo(onTheWay), "does not walk while it crosses");
            Assert.That(follower.IsCrossing && follower.IsMoving);
            climber.Arrive();
            for (int i = 0; i < 1000 && follower.IsMoving; i++) follower.Tick();
            Assert.That(follower.Status, Is.EqualTo(MoveStatus.Reached));
            Assert.That(climber.crossed, Is.EqualTo(1));
        }

        [Test] public void FindsANewWayAfterTheLink()   // W5
        {
            Ledge();
            var climber = new Climber { Feet = Origin + new Vector3(0f, 3f, -6f) };
            var follower = new PathFollower(climber);
            follower.MoveTo(Origin + Vector3.forward * 6f, 0.1f);
            for (int i = 0; i < 200 && !climber.IsCrossing; i++) follower.Tick();
            climber.Feet = Origin + new Vector3(0f, 9f, -4f);   // in the air, far from any ground
            follower.MoveTo(Origin + Vector3.right * 8f, 0.1f);
            Assert.That(follower.Status, Is.EqualTo(MoveStatus.Moving), "it goes there from where it lands");
            climber.Arrive();
            for (int i = 0; i < 1000 && follower.IsMoving; i++) follower.Tick();
            Assert.That(follower.Status, Is.EqualTo(MoveStatus.Reached));
            Assert.That(climber.Feet.x - Origin.x, Is.GreaterThan(7f));
        }

        [Test] public void TellsLinksFromGround([NUnit.Framework.Range(1, 12)] int seed)   // W6
        {
            Random.InitState(seed);
            var blocks = Enumerable.Range(0, 25).Select(_ => (new Vector3(Random.Range(-18f, 18f), 0f, Random.Range(-18f, 18f)), new Vector3(Random.Range(0.5f, 5f), Random.Range(0.4f, 4f), Random.Range(0.5f, 5f)))).ToArray();
            Floor(40f, 0, blocks);
            int legs = 0;
            var path = new NavMeshPath();
            for (int i = 0; i < 400; i++)
            {
                Vector3 a = Origin + new Vector3(Random.Range(-19f, 19f), 0f, Random.Range(-19f, 19f)), b = Origin + new Vector3(Random.Range(-19f, 19f), 0f, Random.Range(-19f, 19f));
                if (!NavMesh.SamplePosition(b, out var end, 1f, NavMesh.AllAreas) || !PathFollower.CalculatePath(a, end.position, path)) continue;
                for (int k = 0; k + 1 < path.corners.Length; k++, legs++) Assert.That(PathFollower.IsLink(path.corners[k], path.corners[k + 1]), Is.False, $"{path.corners[k]} to {path.corners[k + 1]}");
            }
            Assert.That(legs, Is.GreaterThan(500));
        }

        [Test] public void ALinkToTheFloorBelowIsOne()   // W6
        {
            Floor(40f, 0, (new Vector3(0f, 4f, 0f), new Vector3(8f, 0.4f, 8f)));   // a roof with ground below
            Assert.That(NavMesh.SamplePosition(Origin + new Vector3(1f, 4.2f, 0f), out var up, 0.5f, NavMesh.AllAreas));
            Assert.That(NavMesh.SamplePosition(Origin + new Vector3(-1f, 0f, 0f), out var down, 0.5f, NavMesh.AllAreas));
            Assert.That(PathFollower.IsLink(up.position, down.position));
            Assert.That(PathFollower.IsLink(down.position, up.position));
        }

        // Turns the body to where the task looks, as fast as a character does, and returns the turns it stopped at.
        List<float> LookAround(LookAroundTask task, float turnRate, out float took, out float farthest)
        {
            var circler = Make("looker", Vector3.zero).AddComponent<Circler>();
            circler.transform.rotation = Quaternion.Euler(0f, 30f, 0f);
            var tree = ScriptableObject.CreateInstance<StateTree>();
            var state = tree.Add("Look");
            state.tasks.Add(task);
            var run = new StateTreeInstance(tree, circler.gameObject);
            Object.DestroyImmediate(tree);
            run.Start();
            var stops = new List<float>();
            float before = 30f, still = 0f, total = 0f;
            (took, farthest) = (0f, 0f);
            while (run.Current != null && run.Current.tasks[0] is LookAroundTask && took < 30f && (circler.LookAt != null || took == 0f))
            {
                run.Tick(1f / 60f);
                took += 1f / 60f;
                if (circler.LookAt is not { } point) break;
                float yaw = Mathf.MoveTowardsAngle(before, LazyMath.Yaw(point - circler.transform.position), turnRate / 60f);
                total += Mathf.DeltaAngle(before, yaw);
                farthest = Mathf.Max(farthest, Mathf.Abs(total));
                still = Mathf.Abs(Mathf.DeltaAngle(before, yaw)) < 0.01f ? still + 1f / 60f : 0f;
                if (still > 0.3f && (stops.Count == 0 || Mathf.Abs(Mathf.DeltaAngle(stops[^1], yaw)) > 1f)) stops.Add(yaw);
                circler.transform.rotation = Quaternion.Euler(0f, before = yaw, 0f);
            }
            run.Dispose();
            Assert.That(circler.LookAt, Is.Null, "looks where it walks again");
            return stops;
        }

        [Test] public void LooksToBothSides([Values(1, 2, 3, 4)] int seed, [Values(2f, 3f)] float looks)   // W7
        {
            Random.InitState(seed);
            var stops = LookAround(new LookAroundTask { looks = new FloatRange(looks, looks), seconds = new FloatRange(0.8f, 1.2f) }, 180f, out float took, out _);
            var sides = stops.Select(s => Mathf.DeltaAngle(30f, s)).ToArray();
            Assert.That(sides.Length, Is.EqualTo((int)looks), string.Join(" ", sides));
            for (int i = 0; i < sides.Length; i++)
            {
                Assert.That(Mathf.Abs(sides[i]), Is.InRange(79f, 121f));
                if (i > 0) Assert.That(sides[i] * sides[i - 1], Is.LessThan(0f), "from one side to the other");
            }
            Assert.That(took, Is.InRange(looks * 1.1f, looks * 2.8f));
        }

        [Test] public void OneThatCannotTurnIsDoneAsWell()   // W7
        {
            LookAround(new LookAroundTask(), 0f, out float took, out float farthest);
            Assert.That(farthest, Is.EqualTo(0f));
            Assert.That(took, Is.InRange(5f, 11f));
        }

        class Circler : MonoBehaviour, IAgent, IPathMover
        {
            public Transform target;
            Transform IAgent.Target => target;
            public PathFollower Mover { get; private set; }
            public Vector3? LookAt { get; set; }
            public Vector3 Feet => transform.position;
            public float Radius => 0.4f;
            public float Height => 1.8f;
            public int walked;
            public void Walk(Vector3 direction) { transform.position += direction * (1.85f / 60f); walked++; }
            public void Prepare() => Mover = new PathFollower(this);
        }

        StateTreeInstance Circle(Vector3 from, out Circler circler, out CircleTargetTask task)
        {
            circler = Make("circler", from).AddComponent<Circler>();
            circler.target = Make("target", Vector3.zero).transform;
            circler.Prepare();
            var tree = ScriptableObject.CreateInstance<StateTree>();
            tree.Add("Circle").tasks.Add(new CircleTargetTask { minDistance = 3f, maxDistance = 4f });
            var run = new StateTreeInstance(tree, circler.gameObject);
            Object.DestroyImmediate(tree);
            run.Start();
            task = (CircleTargetTask)run.Current.tasks[0];
            return run;
        }

        [Test] public void CirclesAtItsDistance([Values(1f, 3.5f, 7f)] float from)   // W2
        {
            Floor(40f);
            var run = Circle(Vector3.forward * from, out var circler, out var task);
            int side = task.Side;
            float angle = 0f;
            Vector3 before = circler.Feet - Origin;
            for (int i = 0; i < 900; i++)
            {
                run.Tick(1f / 60f);
                Vector3 now = circler.Feet - Origin;
                angle += Vector3.SignedAngle(before, now, Vector3.up);
                before = now;
                if (i > 300) Assert.That(now.magnitude, Is.InRange(3f, 4f));
            }
            Assert.That(task.Side, Is.EqualTo(side), "nothing was in the way, so it stays on its side");
            Assert.That(-angle * side, Is.GreaterThan(200f), "around, to its own right against the clock");
            if (from != 3.5f) Assert.That(before.magnitude, Is.EqualTo(3.5f).Within(0.3f), "went back to the middle, not only to the limit");
            Assert.That(circler.LookAt, Is.EqualTo(Origin));
            run.Dispose();
            Assert.That(circler.LookAt, Is.Null, "looks where it walks again");
        }

        [Test] public void CirclesBackAtAnEdge()   // W3
        {
            Floor(40f, (new Vector3(0f, 0.5f, 12f), new Vector3(60f, 3f, 20f)));   // the ground ends 2 m behind the target
            var run = Circle(Vector3.back * 3.5f, out var circler, out var task);
            int turns = 0, side = task.Side;
            float farthest = float.NegativeInfinity;
            for (int i = 0; i < 3600; i++)
            {
                run.Tick(1f / 60f);
                if (task.Side != side) { side = task.Side; turns++; }
                farthest = Mathf.Max(farthest, circler.Feet.z - Origin.z);
            }
            Assert.That(farthest, Is.LessThan(2f));
            Assert.That(turns, Is.InRange(2, 12), "turns back at each end and does not tremble");
            run.Dispose();
        }

        [Test] public void GoesOnAlongTheEdgeOfAPlatform([Values(4f, 5f, 6f)] float size, [Values(1, 2, 3)] int seed)   // W3
        {
            Random.InitState(seed);
            Floor(size);   // smaller than its circle
            var run = Circle(new Vector3(0.3f, 0f, size * 0.5f - 0.6f), out var circler, out var task);
            int turns = 0, side = task.Side;
            float angle = 0f;
            Vector3 before = circler.Feet - Origin;
            for (int i = 0; i < 1200; i++)
            {
                run.Tick(1f / 60f);
                Vector3 now = circler.Feet - Origin;
                angle += Vector3.SignedAngle(before, now, Vector3.up);
                before = now;
                if (task.Side != side) { side = task.Side; turns++; }
            }
            Assert.That(turns, Is.EqualTo(0));
            Assert.That(Mathf.Abs(angle), Is.GreaterThan(360f), "all around the target");
            run.Dispose();
        }

        [Test] public void DoesNotTrembleInANarrowPlace([Values(1f, 1.5f, 2f, 3f)] float half)   // W3
        {
            Floor(half);
            var run = Circle(Vector3.zero, out var circler, out var task);
            circler.target.position = Origin + Vector3.forward * 3.5f;
            int turns = 0, side = task.Side;
            for (int i = 0; i < 1200; i++)
            {
                run.Tick(1f / 60f);
                if (task.Side != side) { side = task.Side; turns++; }
            }
            Assert.That(turns, Is.LessThanOrEqualTo(24), "in 20 s");
            run.Dispose();
        }

        [Test] public void GoesToAndFroWhereThereIsNoRoomToCircle()   // W4
        {
            Floor(40f, (new Vector3(-10.8f, 0.5f, 0f), new Vector3(20f, 3f, 40f)), (new Vector3(10.8f, 0.5f, 0f), new Vector3(20f, 3f, 40f)));   // a passage
            var run = Circle(Vector3.zero, out var circler, out _);
            circler.target.position = Origin + Vector3.forward * 3.5f;
            int turns = 0;
            float last = 0f, way = 0f;
            for (int i = 0; i < 1200; i++)
            {
                float before = circler.Feet.z;
                run.Tick(1f / 60f);
                float step = circler.Feet.z - before;
                if (step * last < 0f) turns++;
                (last, way) = (step, way + Mathf.Abs(step));
                Assert.That(Origin.z + 3.5f - circler.Feet.z, Is.InRange(2.9f, 4.1f), "between its two distances");
            }
            Assert.That(way, Is.GreaterThan(8f), "it does not stand there");
            Assert.That(turns, Is.InRange(5, 40), "and it does not tremble");
            run.Dispose();
        }

        [Test] public void StandsWhereItCannotGoAnywhere()   // W4
        {
            Floor(1.5f);
            var run = Circle(Vector3.zero, out var circler, out _);
            circler.target.position = Origin + Vector3.forward * 3.5f;
            for (int i = 0; i < 300; i++) run.Tick(1f / 60f);
            Assert.That(circler.walked, Is.EqualTo(0));
            Assert.That(circler.LookAt, Is.Not.Null, "it still looks");
            run.Dispose();
        }
    }
}

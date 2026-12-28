using System.Collections.Generic;
using System.Linq;
using LazyDude.AI;
using LazyDude.Tags;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using Range = NUnit.Framework.RangeAttribute;

namespace LazyDude.Tests
{
    /// <summary>Taking turns and sharing out the places around a target: T1 to T9 and R1 to R9 of the test tables.</summary>
    public class CrowdTests
    {
        class Fighter : MonoBehaviour, IAgent, IPathMover, IGameplayTagOwner
        {
            public Transform target;
            public float speed = 1.85f / 60f;
            public Vector3 lastStep;
            Transform IAgent.Target => target;
            public PathFollower Mover { get; private set; }
            public Vector3? LookAt { get; set; }
            public GameplayTagCounter Tags { get; } = new GameplayTagCounter();
            public Vector3 Feet => transform.position;
            public float Radius => 0.4f;
            public float Height => 1.8f;
            public void Walk(Vector3 direction) => transform.position += lastStep = direction * speed;
            public void Prepare(ActorClock clock = null) => Mover = new PathFollower(this, clock);
        }

        // Far away from everything that the open scene may contain.
        static readonly Vector3 Origin = new Vector3(6000f, 0f, 6000f);
        readonly List<Object> made = new List<Object>();
        CrowdSettings settings;
        NavMeshDataInstance navMesh;

        [SetUp] public void SetUp() => made.Add(settings = ScriptableObject.CreateInstance<CrowdSettings>());

        [TearDown] public void TearDown()
        {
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

        static Vector3 At(float angle, float distance) => LazyMath.YawToDirection(angle) * distance;

        #region Tokens
        AttackTokens Tokens()
        {
            var tokens = Make("target", Vector3.zero).AddComponent<AttackTokens>();
            tokens.Settings = settings;
            return tokens;
        }

        AttackTurn[] Turns(AttackTokens tokens, int count, float distance = 3f)
            => Enumerable.Range(0, count).Select(i => tokens.Join(Make($"attacker {i}", At(i * 360f / count, distance)))).ToArray();

        static int Held(AttackTurn[] turns) => turns.Count(t => t.IsHeld);

        [Test] public void NeverGivesOutMoreThanThereAre([Values(1, 2, 3)] int count)   // T1
        {
            settings.tokens = count;
            var tokens = Tokens();
            var turns = Turns(tokens, 5);
            for (int i = 0; i < 10; i++) { foreach (var turn in turns) turn.Ask(); tokens.Tick(0.1f); }
            Assert.That(Held(turns), Is.EqualTo(count));
            Assert.That(tokens.Taken, Is.EqualTo(count));
            Assert.That(turns[0].OthersWait);
        }

        [Test] public void ComesAtOnceWhileNobodyWaits()   // T1
        {
            settings.tokens = 1;
            var turns = Turns(Tokens(), 3);
            Assert.That(turns[0].Ask(), "alone it does not wait for a frame");
            Assert.That(turns[1].Ask(), Is.False);
            turns[0].Release();
            Assert.That(turns[2].Ask(), Is.False, "another one waits already");
            turns[1].Release();
            Assert.That(turns[2].Ask());
        }

        [Test] public void AnExpensiveAttackTakesMore()   // T2
        {
            var tokens = Tokens();
            var turns = Turns(tokens, 3);
            turns[0].Ask(2, true);
            turns[1].Ask();
            tokens.Tick(0.1f);
            Assert.That(turns[0].IsHeld);
            Assert.That(turns[1].IsHeld, Is.False);
            turns[0].Release();
            tokens.Tick(0.1f);
            Assert.That(turns[1].IsHeld);
            Assert.That(turns[1].CanAfford(2));
            turns[2].Ask();
            tokens.Tick(0.1f);
            Assert.That(turns[1].CanAfford(2), Is.False, "the other token is gone");
            Assert.That(turns[1].Pay(2), Is.False);
            turns[2].Release();
            Assert.That(turns[1].Pay(2));
            Assert.That(tokens.Taken, Is.EqualTo(2));
            turns[1].Release();
            turns[0].Ask(5);
            tokens.Tick(0.1f);
            Assert.That(turns[0].IsHeld, "more than there is takes all of them");
        }

        [Test] public void WhoeverIsGoneLosesItsTurn()   // T3
        {
            var tokens = Tokens();
            var turns = Turns(tokens, 4);
            turns[0].Ask();
            turns[1].Ask();
            tokens.Tick(0.1f);
            Assert.That(Held(turns), Is.EqualTo(2));
            Object.DestroyImmediate(turns[0].User);
            turns[1].User.SetActive(false);
            turns[2].Ask();
            turns[3].Ask();
            tokens.Tick(0.1f);
            Assert.That(turns[2].IsHeld && turns[3].IsHeld);
            Assert.That(tokens.Taken, Is.EqualTo(2));
            Assert.That(tokens.Turns.Count, Is.EqualTo(3), "the destroyed one is forgotten");
            tokens.Leave(turns[2]);
            Assert.That(tokens.Taken, Is.EqualTo(1));
        }

        [Test] public void EverybodyGetsATurn()   // T4
        {
            var tokens = Tokens();
            settings.timeBetweenBlows = 0f;
            var view = Make("camera", new Vector3(0f, 1f, -6f)).AddComponent<Camera>();
            tokens.View = view;
            var turns = Enumerable.Range(0, 6).Select(i => tokens.Join(Make($"attacker {i}", At(i * 60f, 1f + i)))).ToArray();   // up to 6 m away, some behind the camera
            var until = new float[6];
            var last = new float[6];
            var attacks = new int[6];
            float now = 0f, longest = 0f;
            while (now < 3000f)
            {
                now += 0.1f;
                tokens.Tick(0.1f);
                for (int i = 0; i < 6; i++)
                {
                    if (!turns[i].Ask()) continue;
                    if (until[i] == 0f)
                    {
                        until[i] = now + 1.7f;
                        turns[i].Strike(0.4f);
                        longest = Mathf.Max(longest, now - last[i]);
                        last[i] = now;
                        attacks[i]++;
                    }
                    else if (now >= until[i]) { until[i] = 0f; turns[i].Release(); }
                }
            }
            Assert.That(attacks.Sum(), Is.GreaterThan(3000), "the tokens are never idle");
            Assert.That(attacks.Min(), Is.GreaterThan(attacks.Average() * 0.5f), string.Join(" ", attacks));   // the farthest one, 5 m farther away than the nearest
            Assert.That(longest, Is.LessThan(15f));
        }

        [Test] public void NearSeenAndProvokedComeFirst()   // T5
        {
            settings.tokens = 1;
            var tokens = Tokens();
            AttackTurn Joined(string name, Vector3 at) => tokens.Join(Make(name, at));
            var far = Joined("far", new Vector3(0f, 0f, 5f));
            var near = Joined("near", new Vector3(0f, 0f, 3f));
            var behind = Joined("behind", new Vector3(0f, 0f, -2f));
            var view = Make("camera", new Vector3(0f, 1f, -1f)).AddComponent<Camera>();
            tokens.View = view;

            var last = Joined("last", new Vector3(0f, 0f, 40f));
            AttackTurn Next()
            {
                last.Release();   // had the token while the others asked
                tokens.Tick(0f);
                var held = tokens.Turns.Single(t => t.IsHeld);
                held.Release();
                return held;
            }
            last.Ask();
            far.Ask(); near.Ask(); behind.Ask();
            Assert.That(Next(), Is.EqualTo(near));
            Assert.That(Next(), Is.EqualTo(behind), "nearer than the far one by 3 m, unseen for 2");
            Assert.That(Next(), Is.EqualTo(far));
            last.Ask();
            far.Ask(1, true); near.Ask(); behind.Ask();
            Assert.That(Next(), Is.EqualTo(far), "it strikes back");
            near.Release();
            tokens.Tick(0f);
            behind.Release();
            tokens.Tick(10f);
            near.GoToTheBack();
            last.Ask();
            near.Ask(); far.Ask();
            Assert.That(Next(), Is.EqualTo(far), "it has waited 10 s longer");
        }

        [Test] public void OneThatIsFarAwayLosesItsTurn()   // T6
        {
            settings.tokens = 1;
            var tokens = Tokens();
            var holder = tokens.Join(Make("holder", Vector3.forward * 3f));
            var other = tokens.Join(Make("other", Vector3.back * 9f));
            void Tick() { holder.Ask(); other.Ask(); tokens.Tick(1f / 60f); }
            holder.Ask();
            tokens.Tick(0.1f);
            for (int i = 0; i < 60; i++) Tick();
            Assert.That(holder.IsHeld, "it is near enough");
            tokens.transform.position += Vector3.back * 6.5f;   // now 9.5 m and 2.5 m
            Tick();
            Assert.That(other.IsHeld && !holder.IsHeld);

            other.Strike(0.4f);
            tokens.transform.position += Vector3.forward * 6.5f;
            for (int i = 0; i < 60; i++) Tick();
            Assert.That(other.IsHeld, "an attack is never taken away");
        }

        [Test] public void BlowsKeepATimeBetweenThem()   // T7
        {
            var tokens = Tokens();
            var turns = Turns(tokens, 2);
            foreach (var turn in turns) turn.Ask();
            tokens.Tick(0f);
            Assert.That(turns[0].CanStrike(0.4f));
            turns[0].Strike(0.4f);
            Assert.That(turns[1].CanStrike(0.4f), Is.False);
            Assert.That(turns[1].CanStrike(1.5f), Is.False);
            Assert.That(turns[1].CanStrike(1.6f), "a slow one may begin already");
            tokens.Tick(1.1f);
            Assert.That(turns[1].CanStrike(0.4f), Is.False);
            Assert.That(turns[0].CanStrike(0.4f), "its own combo sets its own pace");
            tokens.Tick(0.1f);
            Assert.That(turns[1].CanStrike(0.4f));

            turns[1].Strike(0.8f);
            Assert.That(turns[0].CanStrike(0.1f), Is.False, "nor shortly before the other one");
            turns[1].Release();
            Assert.That(turns[0].CanStrike(0.1f), "a blow that was cut short does not come");
        }

        [Test] public void NobodyStrikesBetweenTheBlowsOfAnother()   // T7
        {
            var tokens = Tokens();
            var turns = Turns(tokens, 2);
            foreach (var turn in turns) turn.Ask();
            tokens.Tick(0f);
            turns[0].Strike(0.4f, 3f);
            Assert.That(turns[1].CanStrike(1.6f), Is.False, "between the first and the last one");
            Assert.That(turns[1].CanStrike(4.1f), Is.False);
            Assert.That(turns[1].CanStrike(4.2f));
            tokens.Tick(2f);
            Assert.That(turns[1].CanStrike(0.5f), Is.False, "the last one is still to come");
            turns[0].Release();
            Assert.That(turns[1].CanStrike(1.1f), Is.False, "one of them may just have landed");
            Assert.That(turns[1].CanStrike(1.2f), "the others do not come");

            turns[0].Ask();
            tokens.Tick(5f);
            turns[1].Strike(1.5f);
            Assert.That(turns[0].CanStrike(0.2f, 0.3f), "all of them before the other one");
            Assert.That(turns[0].CanStrike(0.2f, 0.5f), Is.False, "the last one too close to it");
            Assert.That(turns[0].CanStrike(0.2f, 4f), Is.False, "around it");
        }

        [Test] public void PausesWithTheTagsOfTheTarget()   // T8
        {
            var busy = new GameplayTag("Test.Busy");
            var owner = Make("target", Vector3.zero).AddComponent<Fighter>();
            var tokens = owner.gameObject.AddComponent<AttackTokens>();
            tokens.Settings = settings;
            typeof(AttackTokens).GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(tokens, null);
            settings.pausedBy.any.Add(busy);
            var turns = Turns(tokens, 2);
            turns[0].Ask();
            tokens.Tick(0.1f);
            Assert.That(turns[0].CanStrike(0.4f));
            owner.Tags.Add(busy);
            turns[1].Ask();
            tokens.Tick(0.1f);
            Assert.That(turns[1].IsHeld, Is.False);
            Assert.That(turns[0].IsHeld && !turns[0].CanStrike(0.4f), "keeps its turn, but does not begin");
            owner.Tags.Remove(busy);
            tokens.Tick(0.1f);
            Assert.That(turns[1].IsHeld);
        }

        [Test] public void FollowsItsSettingsAtOnce()   // T9
        {
            var tokens = Tokens();
            var turns = Turns(tokens, 4);
            void Tick() { foreach (var turn in turns) turn.Ask(); tokens.Tick(0.1f); }
            Tick();
            settings.tokens = 3;
            Tick();
            Assert.That(Held(turns), Is.EqualTo(3));
            settings.tokens = 1;
            turns.First(t => t.IsHeld).Release();
            Tick();
            Assert.That(Held(turns), Is.EqualTo(2), "nobody loses a turn it already has, but no new one is given out");
            var problems = new List<string>();
            settings.Validate(problems);
            Assert.That(problems, Is.Empty);
            settings.tokens = 0;
            settings.perSecondWaited = 0f;
            settings.Validate(problems);
            Assert.That(problems.Count, Is.EqualTo(2));
        }
        #endregion

        #region Places
        // Everybody shares one circle here: nobody watches.
        CrowdRing Ring()
        {
            settings.around = 99;
            var ring = Make("target", Vector3.zero).AddComponent<CrowdRing>();
            ring.Settings = settings;
            return ring;
        }

        [Test] public void EverybodyHasRoom([Range(1, 12)] int count, [Values(1, 2, 3, 4)] int seed)   // R1
        {
            Random.InitState(seed);
            var ring = Ring();
            float arc = seed == 1 ? 1f : seed == 2 ? 60f : 360f;   // in one spot, on one side, anywhere
            var users = Enumerable.Range(0, count).Select(i => Make($"user {i}", At(170f + Random.value * arc, 4f))).ToArray();
            foreach (var user in users) ring.Join(user);
            var places = users.Select(u => LazyMath.Yaw(u.transform.position - ring.transform.position) + ring.Offset(u)).Select(a => Mathf.Repeat(a, 360f)).OrderBy(a => a).ToArray();
            float wanted = count < 2 ? 0f : Mathf.Min(45f, 360f / count);
            for (int i = 0; i < count && count > 1; i++)
                Assert.That(Mathf.Repeat(places[(i + 1) % count] - places[i], 360f), Is.GreaterThan(wanted - 1f), string.Join(" ", places));
            if (count == 1) Assert.That(ring.Offset(users[0]), Is.EqualTo(0f));
        }

        [Test] public void NobodyMovesWithoutNeed()   // R2
        {
            var ring = Ring();
            var users = new[] { 0f, 50f, 200f, 210f }.Select(a => Make("user " + a, At(a, 4f))).ToArray();
            foreach (var user in users) ring.Join(user);
            Assert.That(ring.Offset(users[0]), Is.EqualTo(0f));
            Assert.That(ring.Offset(users[1]), Is.EqualTo(0f));
            Assert.That(ring.Offset(users[2]), Is.EqualTo(-17.5f).Within(0.2f), "both go the same way, and the order stays");
            Assert.That(ring.Offset(users[3]), Is.EqualTo(17.5f).Within(0.2f));
            Assert.That(ring.Room(users[0], 1), Is.EqualTo(50f).Within(0.1f));
            Assert.That(ring.Room(users[0], -1), Is.EqualTo(150f).Within(0.1f));

            ring.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            ring.Arrange();
            Assert.That(ring.Offset(users[0]), Is.EqualTo(0f), "the places do not turn with the target");
            Object.DestroyImmediate(users[3]);
            users[1].SetActive(false);
            ring.Arrange();
            Assert.That(ring.Count, Is.EqualTo(2));
            Assert.That(ring.Offset(users[2]), Is.EqualTo(0f));
        }

        [Test] public void APlaceIsOnTheGroundOfTheTarget()   // R3
        {
            Floor(6f);
            var ring = Ring();
            var user = Make("user", Vector3.forward * 8f);
            ring.Join(user);
            Vector3 place = ring.PlaceOf(user, 5f) - Origin;
            Assert.That(place.z, Is.InRange(2f, 3f), "at the edge, not beyond it");
            Assert.That((ring.PlaceOf(user, 1.5f) - Origin - Vector3.forward * 1.5f).magnitude, Is.LessThan(0.2f));
        }

        [Test] public void SeesWhoIsInTheWay()   // R4
        {
            var ring = Ring();
            var one = Make("one", Vector3.forward * 4f);
            var two = Make("two", new Vector3(1f, 0f, 4f));
            ring.Join(one);
            ring.Join(two);
            Assert.That(ring.IsBlocked(one, Vector3.right, 0.5f));
            Assert.That(ring.IsBlocked(one, Vector3.left, 0.5f), Is.False);
            Assert.That(ring.IsBlocked(one, Vector3.forward, 0.5f), Is.False, "beside it, not in its way");
            two.transform.position += Vector3.right;
            Assert.That(ring.IsBlocked(one, Vector3.right, 0.5f), Is.False);
            Assert.That(ring.IsBlocked(one, Vector3.right, 1f), "farther on it comes too close");
        }

        [Test] public void WalksPastTheOthers([Values(0f, 0.3f, -0.8f)] float beside)   // R9
        {
            Floor(30f);
            var ring = Ring();
            var walker = Make("walker", new Vector3(0f, 0f, 9f)).AddComponent<Fighter>();
            walker.Prepare();
            walker.speed = 3f / 60f;
            var other = Make("other", new Vector3(beside, 0f, 5f));
            ring.Join(walker.gameObject);
            ring.Join(other);
            walker.Mover.Detour = way => ring.WayPast(walker.gameObject, way);
            walker.Mover.MoveTo(ring.transform.position, 0f);
            float nearest = 99f;
            for (int i = 0; i < 60 * 6 && walker.Mover.Status == MoveStatus.Moving; i++)
            {
                walker.Mover.Tick();
                nearest = Mathf.Min(nearest, Vector3.Distance(walker.Feet, other.transform.position));
            }
            Assert.That(walker.Mover.Status, Is.EqualTo(MoveStatus.Reached));
            Assert.That(nearest, Is.GreaterThan(1.1f));
        }

        [Test] public void StandsWhenThereIsNoWayPast()   // R9
        {
            Floor(1.5f, 30f);
            var ring = Ring();
            var walker = Make("walker", new Vector3(0f, 0f, 9f)).AddComponent<Fighter>();
            walker.Prepare();
            var other = Make("other", new Vector3(0f, 0f, 5f));
            ring.Join(walker.gameObject);
            ring.Join(other);
            walker.Mover.Detour = way => ring.WayPast(walker.gameObject, way);
            walker.Mover.MoveTo(ring.transform.position, 0f);
            for (int i = 0; i < 60 * 4; i++) walker.Mover.Tick();
            Assert.That(Vector3.Distance(walker.Feet, other.transform.position), Is.InRange(1.1f, 2.7f));
        }

        Fighter Walker(string name, Vector3 at, params GameObject[] others)
        {
            var walker = Make(name, at).AddComponent<Fighter>();
            walker.Prepare(walker.gameObject.AddComponent<ActorClock>());
            walker.Mover.Bystanders = list => { foreach (var other in others) list.Add(new Bystander(other, 1.2f)); };
            return walker;
        }

        static float Apart(Fighter walker, GameObject other) => LazyMath.Flat(walker.Feet - other.transform.position).magnitude;

        static void Step(Fighter walker)
        {
            var clock = walker.GetComponent<ActorClock>();
            typeof(ActorClock).GetProperty("Now").SetValue(clock, clock.Now + 1f / 60f);
            walker.Mover.Tick();
        }

        static (float nearest, float seconds) Walk(Fighter walker, GameObject other, float most = 12f, System.Action<float> each = null)
        {
            float nearest = 99f;
            int i = 0;
            for (; i < 60 * most && walker.Mover.Status == MoveStatus.Moving; i++) { each?.Invoke(i / 60f); Step(walker); nearest = Mathf.Min(nearest, Apart(walker, other)); }
            return (nearest, i / 60f);
        }

        [Test] public void WalksAroundWhoeverStandsInTheWay([Values(0f, 0.3f, -0.8f)] float beside)   // R10
        {
            Floor(30f);
            var other = Make("other", new Vector3(beside, 0f, 5f));
            var walker = Walker("walker", new Vector3(0f, 0f, 9f), other);
            walker.Mover.MoveTo(Origin, 0f);
            var (nearest, seconds) = Walk(walker, other);
            Assert.That(walker.Mover.Status, Is.EqualTo(MoveStatus.Reached));
            Assert.That(nearest, Is.GreaterThan(1.1f));
            Assert.That(seconds, Is.LessThan(9f / 1.85f + 1.5f), "without a long way round");
        }

        [Test] public void BesideWhoeverStandsOnTheGoalIsNearEnough([Values(0f, 0.6f)] float beside)   // R10
        {
            Floor(30f);
            var other = Make("other", new Vector3(beside, 0f, 0f));
            var walker = Walker("walker", new Vector3(0f, 0f, 6f), other);
            walker.Mover.MoveTo(Origin, 0f);
            var (nearest, _) = Walk(walker, other);
            Assert.That(walker.Mover.Status, Is.EqualTo(MoveStatus.Reached), "it does not go around it for ever");
            Assert.That(nearest, Is.InRange(1.1f, 1.35f));
        }

        [Test] public void SaysWhoHoldsItUp([Values(1.5f, 3f)] float width, [Values(false, true)] bool sways)   // R10
        {
            Floor(width, 30f);
            var other = Make("other", new Vector3(0f, 0f, 5f));
            var walker = Walker("walker", new Vector3(0f, 0f, 9f), other);
            walker.Mover.MoveTo(Origin, 0f);
            Assert.That(walker.Mover.HeldUpBy, Is.Null);
            var (nearest, seconds) = Walk(walker, other, 9f, t => { if (sways) other.transform.position = Origin + new Vector3(Mathf.Sin(t * 5f) * 0.4f, 0f, 5f); });
            Assert.That(walker.Mover.Status, Is.EqualTo(MoveStatus.Failed), "to and fro in front of somebody is no progress");
            Assert.That(seconds, Is.LessThan(5f));
            Assert.That(nearest, Is.GreaterThan(0.8f), "it does not push");
            Assert.That(walker.Mover.HeldUpBy, Is.EqualTo(other));

            other.transform.position += Vector3.right * 9f;
            walker.Mover.MoveTo(Origin, 0f);
            Assert.That(walker.Mover.HeldUpBy, Is.Null);
            Walk(walker, other);
            Assert.That(walker.Mover.Status, Is.EqualTo(MoveStatus.Reached));
            Assert.That(walker.Mover.HeldUpBy, Is.Null);
        }

        [Test] public void TwoPassEachOther()   // R10
        {
            Floor(30f);
            Fighter one = Walker("one", new Vector3(0f, 0f, 5f)), two = Walker("two", new Vector3(0.1f, 0f, -5f), one.gameObject);
            one.Mover.Bystanders = list => list.Add(new Bystander(two.gameObject, 1.2f));
            one.Mover.MoveTo(Origin + Vector3.back * 5f, 0f);
            two.Mover.MoveTo(Origin + Vector3.forward * 5f, 0f);
            float nearest = 99f;
            for (int i = 0; i < 60 * 9; i++) { Step(one); Step(two); nearest = Mathf.Min(nearest, Apart(one, two.gameObject)); }
            Assert.That((one.Mover.Status, two.Mover.Status), Is.EqualTo((MoveStatus.Reached, MoveStatus.Reached)));
            Assert.That(nearest, Is.GreaterThan(1f));
        }

        [Test] public void SomebodyOnAnotherFloorIsNotInTheWay()   // R10
        {
            Floor(30f);
            var other = Make("other", new Vector3(0f, 3f, 5f));
            var walker = Walker("walker", new Vector3(0f, 0f, 9f), other);
            walker.Mover.MoveTo(Origin, 0f);
            Assert.That(Walk(walker, other).nearest, Is.LessThan(0.1f), "straight on below");
        }

        void Floor(float size, float depth = 0f)
        {
            var source = new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Box, size = new Vector3(size, 1f, depth > 0f ? depth : size), transform = Matrix4x4.Translate(Origin + Vector3.down * 0.5f) };
            var data = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByIndex(0), new List<NavMeshBuildSource> { source }, new Bounds(Origin, Vector3.one * (Mathf.Max(size, depth) + 10f)), Vector3.zero, Quaternion.identity);
            navMesh = NavMesh.AddNavMeshData(data);
        }

        // Lets them circle for a while and returns how close two of them were in the second half, and how often each turned back.
        (float angle, float distance, int turns, float walked) Circle(Vector3[] from, float seconds, System.Action<CrowdRing, int> each = null)
        {
            var ring = Ring();
            var tree = ScriptableObject.CreateInstance<StateTree>();
            made.Add(tree);
            tree.Add("Circle").tasks.Add(new CircleTargetTask { minDistance = 3.5f, maxDistance = 4.5f });
            var fighters = from.Select((at, i) => { var f = Make($"fighter {i}", at).AddComponent<Fighter>(); f.target = ring.transform; f.Prepare(); ring.Join(f.gameObject); return f; }).ToArray();
            var runs = fighters.Select(f => { var run = new StateTreeInstance(tree, f.gameObject); run.Start(); return run; }).ToArray();
            var sides = runs.Select(r => ((CircleTask)r.Current.tasks[0]).Side).ToArray();
            var turned = new int[from.Length];
            float angle = 360f, distance = 99f, walked = 0f;
            int frames = Mathf.RoundToInt(seconds * 60f);
            for (int frame = 0; frame < frames; frame++)
            {
                each?.Invoke(ring, frame);
                ring.Arrange();
                for (int i = 0; i < runs.Length; i++)
                {
                    Vector3 before = fighters[i].Feet;
                    runs[i].Tick(1f / 60f);
                    walked += (fighters[i].Feet - before).magnitude;
                    int side = ((CircleTask)runs[i].Current.tasks[0]).Side;
                    if (side != sides[i]) { sides[i] = side; turned[i]++; }
                }
                if (frame < frames / 2) continue;
                ring.Arrange();
                foreach (var one in fighters)
                {
                    angle = Mathf.Min(angle, ring.Room(one.gameObject, 1));
                    foreach (var other in fighters) if (other != one) distance = Mathf.Min(distance, Vector3.Distance(one.Feet, other.Feet));
                }
            }
            foreach (var run in runs) run.Dispose();
            return (angle, distance, turned.Max(), walked / from.Length);
        }

        [Test] public void ACrowdSpreadsOut([Values(2, 3, 5, 8, 11)] int count, [Values(1, 2, 3)] int seed)   // R5
        {
            Random.InitState(seed);
            Floor(40f);
            var (angle, distance, turns, walked) = Circle(Enumerable.Range(0, count).Select(i => new Vector3((i - count * 0.5f) * 0.9f, 0f, 6f)).ToArray(), 40f);
            Assert.That(angle, Is.GreaterThan(Mathf.Min(45f, 360f / count) - 10f));
            Assert.That(distance, Is.GreaterThan(1.2f));
            Assert.That(turns, Is.LessThan(35), "it goes on for more than a second before it turns back");
            if (count <= 5) Assert.That(walked, Is.GreaterThan(15f), "there is room, so they go on circling");
        }

        [Test] public void NobodyFallsOrPushesInANarrowPlace([Values(1.5f, 3f)] float width, [Values(1, 2)] int seed)   // R6
        {
            Random.InitState(seed);
            Floor(width, 30f);
            var (_, distance, turns, _) = Circle(new[] { new Vector3(0.1f, 0f, 4f), new Vector3(-0.1f, 0f, 5.5f), new Vector3(0f, 0f, 7f) }, 30f);
            Assert.That(distance, Is.GreaterThan(0.9f));
            Assert.That(turns, Is.LessThan(40), "in 30 s");
            foreach (var thing in made) if (thing is GameObject g && g.name.StartsWith("fighter")) Assert.That(Mathf.Abs(g.transform.position.x - Origin.x), Is.LessThan(width * 0.5f));
        }

        [Test] public void StepsBackFromATargetThatComesCloser()   // R7
        {
            Floor(60f);
            var from = Enumerable.Range(0, 8).Select(i => At(i * 45f, 4f)).ToArray();   // the circle is full: no side is free
            float nearest = 99f;
            Circle(from, 8f, (ring, frame) =>
            {
                if (frame < 60) ring.transform.position += Vector3.forward * (1f / 60f);
                else if (frame > 240) foreach (var thing in made) if (thing is GameObject g && g.name.StartsWith("fighter")) nearest = Mathf.Min(nearest, LazyMath.Flat(g.transform.position - ring.transform.position).magnitude);
            });
            Assert.That(nearest, Is.GreaterThan(3.3f));
        }

        static int With(CrowdRing ring, GameObject[] all, CrowdRole role) => all.Count(m => m && ring.RoleOf(m) == role);

        (CrowdRing ring, GameObject[] all) Fight(int count, float distance = 4f)
        {
            var ring = Make("target", Vector3.zero).AddComponent<CrowdRing>();
            ring.Settings = settings;
            var all = Enumerable.Range(0, count).Select(i => Make($"member {i}", At(i * 360f / count, distance + i * 0.1f))).ToArray();
            foreach (var one in all) ring.Join(one);
            return (ring, all);
        }

        [Test] public void SomePressAndTheOthersHoldBack([Range(1, 8)] int count)   // C1
        {
            var (ring, all) = Fight(count);
            for (int i = 0; i < 3000; i++)
            {
                Assert.That(With(ring, all, CrowdRole.Front), Is.EqualTo(Mathf.Min(count, 2)));
                Assert.That(With(ring, all, CrowdRole.Around), Is.EqualTo(Mathf.Clamp(count - 2, 0, 2)));
                ring.Tick(1f / 60f);
            }
            Assert.That(ring.RoleOf(Make("a stranger", Vector3.zero)), Is.EqualTo(CrowdRole.Front));
            Assert.That(CrowdRing.RoleAround(Make("without a ring", Vector3.zero).transform, all[0]), Is.EqualTo(CrowdRole.Front));
        }

        [Test] public void TheyTradePlaces([Values(3, 5)] int count)   // C2
        {
            var (ring, all) = Fight(count);
            var inFront = new float[count];
            var longest = new float[count];
            var now = new float[count];
            for (float t = 0f; t < 120f; t += 0.1f)
            {
                ring.Tick(0.1f);
                for (int i = 0; i < count; i++)
                {
                    bool front = ring.RoleOf(all[i]) == CrowdRole.Front;
                    now[i] = front ? now[i] + 0.1f : 0f;
                    if (front) inFront[i] += 0.1f;
                    longest[i] = Mathf.Max(longest[i], now[i]);
                }
            }
            Assert.That(inFront.Min(), Is.GreaterThan(120f * 2f / count * 0.5f), "everybody has its time in front");
            Assert.That(longest.Max(), Is.LessThanOrEqualTo(14.3f));

            settings.frontFor = default;
            for (int i = 0; i < 3; i++) ring.Tick(0.1f);
            var before = all.Select(ring.RoleOf).ToArray();
            for (int i = 0; i < 600; i++) ring.Tick(0.1f);
            Assert.That(all.Select(ring.RoleOf), Is.EqualTo(before), "without a time they stay");
        }

        [Test] public void WhomTheTargetGoesToStepsUp()   // C3
        {
            settings.frontFor = default;
            var (ring, all) = Fight(3);
            var back = all.Single(m => ring.RoleOf(m) == CrowdRole.Around);
            back.transform.position = Origin + (back.transform.position - Origin).normalized * 3.3f;
            for (int i = 0; i < 100; i++) ring.Tick(0.1f);
            Assert.That(ring.RoleOf(back), Is.EqualTo(CrowdRole.Around), "a little nearer is not enough");
            back.transform.position = Origin + (back.transform.position - Origin).normalized * 1.5f;
            for (int i = 0; i < 4; i++) ring.Tick(0.1f);
            Assert.That(ring.RoleOf(back), Is.EqualTo(CrowdRole.Around), "not for a moment only");
            for (int i = 0; i < 4; i++) ring.Tick(0.1f);
            Assert.That(ring.RoleOf(back), Is.EqualTo(CrowdRole.Front));
            Assert.That(With(ring, all, CrowdRole.Front), Is.EqualTo(2));
        }

        [Test] public void SomebodyComesForWhoeverFalls()   // C4
        {
            var (ring, all) = Fight(5);
            Object.DestroyImmediate(all.First(m => ring.RoleOf(m) == CrowdRole.Front));
            ring.Tick(0.1f);
            Assert.That(With(ring, all, CrowdRole.Front), Is.EqualTo(2));
            Assert.That(With(ring, all, CrowdRole.Around), Is.EqualTo(2));
            settings.inFront = 1;
            ring.Tick(0.1f);
            Assert.That(With(ring, all, CrowdRole.Front), Is.EqualTo(1), "a changed value counts at once");
        }

        [Test] public void ThoseWhoWatchHaveACircleOfTheirOwn()   // C5
        {
            (settings.spacing, settings.frontFor) = (60f, default);
            var (ring, all) = Fight(8);
            for (int i = 0; i < 5; i++) ring.Tick(0.1f);
            var watch = all.Where(m => ring.RoleOf(m) == CrowdRole.Watch).ToArray();
            var fight = all.Except(watch).ToArray();
            Assert.That(watch.Length, Is.EqualTo(4));
            Assert.That(ring.Spacing(watch[0]), Is.EqualTo(60f), "eight in one circle would have 45");
            foreach (var one in watch) one.transform.position = Origin + At(20f, 6f);
            foreach (var one in fight) one.transform.position = Origin + At(20f, 3f);
            ring.Tick(0f);
            foreach (var circle in new[] { watch, fight })
            {
                var places = circle.Select(m => LazyMath.Yaw(ring.PlaceOf(m, 5f) - ring.transform.position)).ToArray();
                for (int i = 0; i < 4; i++) for (int k = 0; k < i; k++) Assert.That(Mathf.Abs(Mathf.DeltaAngle(places[i], places[k])), Is.GreaterThan(59f));
            }
            Assert.That(ring.Room(watch[0], 1), Is.LessThan(1f), "those of its own circle are in the way");
            foreach (var one in watch.Skip(1)) one.transform.position = Origin + At(200f, 6f);
            ring.Tick(0f);
            Assert.That(ring.Room(watch[0], 1), Is.EqualTo(180f).Within(1f), "the others are not");
        }

        [Test] public void OneWhomTheTargetWalksUpToTakesOver()   // T10
        {
            settings.tokens = 1;
            var tokens = Tokens();
            var far = tokens.Join(Make("far", At(0f, 4f)));
            var near = tokens.Join(Make("near", At(90f, 1.5f)));
            var third = tokens.Join(Make("third", At(180f, 3f)));
            Assert.That(far.Ask(), Is.True);
            third.Ask();
            Assert.That(near.Ask(1, true), Is.False, "going first alone takes nothing away");
            near.Release();
            Assert.That(near.Ask(1, true, true), Is.True);
            Assert.That(far.IsHeld, Is.False);
            Assert.That(tokens.Taken, Is.EqualTo(1));

            near.Release(); third.Release();
            Assert.That(far.Ask(), Is.True);
            far.Strike(0.5f);
            Assert.That(near.Ask(1, true, true), Is.False, "never from one who strikes");
            far.Release(); near.Release();
            Assert.That(near.Ask(), Is.True);
            Assert.That(far.Ask(1, true, true), Is.False, "nor from one who is nearer");
        }

        [Test] public void MakesNoGarbage()   // R8, T1
        {
            var ring = Ring();
            var tokens = ring.gameObject.AddComponent<AttackTokens>();
            tokens.Settings = settings;
            var turns = Turns(tokens, 10);
            foreach (var turn in turns) ring.Join(turn.User);
            void Frame()
            {
                ring.Arrange();
                foreach (var turn in turns) { turn.Ask(); ring.Offset(turn.User); ring.Room(turn.User, 1); }
                tokens.Tick(0.01f);
            }
            for (int i = 0; i < 10; i++) Frame();
            Assert.That(Frame, new NUnit.Framework.Constraints.NotConstraint(new UnityEngine.TestTools.Constraints.AllocatingGCMemoryConstraint()));
            var watch = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 1000; i++) Frame();
            Assert.That(watch.Elapsed.TotalMilliseconds / 1000, Is.LessThan(0.1), "for ten of them");
        }
        #endregion
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace LazyDude.AI
{
    /// <summary>What somebody does in a fight of several against one. How it looks is up to its <see cref="Moveset"/>.</summary>
    public enum CrowdRole
    {
        /// <summary>It presses the target. Whoever fights alone does so too.</summary>
        Front,
        /// <summary>It surrounds the target and holds back, ready to step in.</summary>
        Around,
        /// <summary>It watches from farther away.</summary>
        Watch,
    }

    /// <summary>
    /// Shares out the directions around this object among those who fight it, so that they do not all stand in one spot.
    /// Everybody has a place of its own: the direction nearest to where it is that leaves the wanted angle to the ones
    /// beside it. The places do not turn with the object. <see cref="CircleTask"/> keeps to it by itself.
    /// It also gives everybody a <see cref="CrowdRole"/>: some press the object and the others hold back, and after a while
    /// they trade places. Put it on the target, for example the player.
    /// </summary>
    [DisallowMultipleComponent, AddComponentMenu("LazyDude/Crowd Ring")]
    [DefaultExecutionOrder(-40)]   // the places are there before the AIs of the same frame walk
    public class CrowdRing : MonoBehaviour, IDebugInfo
    {
        const int Rounds = 100;
        const float Exact = 0.05f;   // degrees
        // One who holds back takes the place of one in front when it is so much nearer, in metres, for so many seconds.
        // The one in front has had its place for so many seconds then: whoever has just come is still on its way.
        const float Nearer = 1f, NearerFor = 0.6f, Settled = 3f;

        class Member
        {
            public GameObject user;
            public float angle, place;   // degrees around the object, 0 to the north; the place may be more than a circle off
            public CrowdRole role = CrowdRole.Watch;
            public float since, stays;   // seconds since it went to the front or left it; how long it stays there
        }

        [SerializeField, Required] CrowdSettings settings;

        static readonly Comparison<Member> ByAngle = (a, b) => a.angle.CompareTo(b.angle);
        readonly List<Member> members = new List<Member>(), circle = new List<Member>();
        readonly List<Bystander> others = new List<Bystander>();
        AttackTokens tokens;
        float nearer;   // seconds that somebody who holds back has been nearer than one in front
        Func<Member, float> byScore, byDistance;   // kept, so that asking makes no garbage

        /// <summary>The values.</summary>
        public CrowdSettings Settings { get => settings; set => settings = value; }
        /// <summary>How many share it.</summary>
        public int Count => members.Count;
        /// <summary>
        /// Degrees that somebody and the next one should be apart now: what is wanted, or less when they are too many. Those who
        /// watch stand farther away and have a circle of their own.
        /// </summary>
        public float Spacing(GameObject user) => Find(user) is { } member ? SpacingOf(CountBeside(member)) : 0f;

        float SpacingOf(int count) => count < 2 ? 0f : Mathf.Min(settings.spacing, 360f / count);
        static bool AreBeside(Member one, Member other) => (one.role == CrowdRole.Watch) == (other.role == CrowdRole.Watch);

        int CountBeside(Member one)
        {
            int count = 0;
            foreach (var member in members) if (AreBeside(one, member)) count++;
            return count;
        }

        void Update() => Tick(Time.deltaTime);

        /// <summary>Works out everybody's place and role. Happens by itself in every frame.</summary>
        public void Tick(float dt)
        {
            ForgetWhoIsGone();
            GiveRoles(dt);
            Arrange();
        }

        void ForgetWhoIsGone()
        {
            for (int i = members.Count - 1; i >= 0; i--) if (!members[i].user || !members[i].user.activeInHierarchy) members.RemoveAt(i);
        }

        /// <summary>Somebody fights this object from now on.</summary>
        public void Join(GameObject user)
        {
            if (Find(user) != null) return;
            members.Add(new Member { user = user });
            Tick(0f);
        }

        /// <summary>Somebody does not fight it any more.</summary>
        public void Leave(GameObject user) => members.RemoveAll(m => m.user == user);

        /// <summary>It has a place here.</summary>
        public bool Contains(GameObject user) => Find(user) != null;

        Member Find(GameObject user)
        {
            foreach (var member in members) if (member.user == user) return member;
            return null;
        }

        /// <summary>Works out everybody's place.</summary>
        public void Arrange()
        {
            ForgetWhoIsGone();
            foreach (var member in members) member.angle = member.place = LazyMath.Yaw(member.user.transform.position - transform.position);
            Arrange(false);
            Arrange(true);
        }

        void Arrange(bool watch)
        {
            circle.Clear();
            foreach (var member in members) if (member.role == CrowdRole.Watch == watch) circle.Add(member);
            int count = circle.Count;
            if (count < 2) return;
            circle.Sort(ByAngle);
            float spacing = SpacingOf(count);
            if (spacing * count > 360f - Exact) { ShareEvenly(spacing); return; }

            // Two that are too close push each other apart, and they their neighbours, until everybody has room.
            for (int round = 0; round < Rounds; round++)
            {
                float worst = 0f;
                for (int n = 0; n < count; n++)
                {
                    int i = round % 2 == 0 ? n : count - 1 - n;
                    var one = circle[i];
                    var next = circle[(i + 1) % count];
                    float missing = spacing - (next.place + (i == count - 1 ? 360f : 0f) - one.place);
                    if (missing <= 0f) continue;
                    one.place -= missing * 0.5f;
                    next.place += missing * 0.5f;
                    worst = Mathf.Max(worst, missing);
                }
                if (worst < Exact) break;
            }
        }

        // There is only one way to stand, so only the turn of the whole circle is left to choose.
        void ShareEvenly(float spacing)
        {
            float turn = 0f;
            for (int i = 0; i < circle.Count; i++) turn += circle[i].angle - i * spacing;
            turn /= circle.Count;
            for (int i = 0; i < circle.Count; i++) circle[i].place = turn + i * spacing;
        }

        /// <summary>Degrees from where it is to its place, seen from above: more than 0 with the clock. 0 for somebody without a place.</summary>
        public float Offset(GameObject user) => Find(user) is { } member ? Mathf.DeltaAngle(member.angle, member.place) : 0f;

        /// <summary>Degrees to the next one on a side; 360 when there is nobody else. Between those who fight and those who watch only their bodies count.</summary>
        /// <param name="direction">1 with the clock, seen from above, -1 against it.</param>
        public float Room(GameObject user, int direction)
        {
            float room = 360f;
            if (!(Find(user) is { } self)) return room;
            foreach (var other in members)
                if (other != self && AreBeside(self, other)) room = Mathf.Min(room, Mathf.Repeat((other.angle - self.angle) * direction, 360f));
            return room;
        }

        /// <summary>Going straight on it would come closer to somebody than <see cref="CrowdSettings.elbowRoom"/>, or still closer to one who is too close already.</summary>
        /// <param name="direction">Level and one unit long.</param>
        /// <param name="distance">Looks so far ahead.</param>
        public bool IsBlocked(GameObject user, Vector3 direction, float distance) => IsBlocked(user, direction, distance, settings.elbowRoom);

        /// <summary>The same with another room than <see cref="CrowdSettings.elbowRoom"/>, for example the width of two bodies: somebody stands in the line.</summary>
        /// <param name="direction">Level and one unit long.</param>
        /// <param name="distance">Looks so far ahead.</param>
        /// <param name="room">From middle to middle.</param>
        public bool IsBlocked(GameObject user, Vector3 direction, float distance, float room)
            => Bystander.AnyBlocks(OthersThan(user, room), user.transform.position, direction, distance);

        List<Bystander> OthersThan(GameObject user, float room)
        {
            others.Clear();
            foreach (var member in members) if (member.user != user && member.user) others.Add(new Bystander(member.user, room));
            return others;
        }

        /// <summary>
        /// The direction to go on in when the others are in the way: as near as possible to the wanted one, past them.
        /// Zero when there is no way past, so that it stands instead of pushing. Give it to <see cref="PathFollower.Detour"/>.
        /// </summary>
        /// <param name="direction">Level and one unit long.</param>
        public Vector3 WayPast(GameObject user, Vector3 direction)
            => members.Count < 2 ? direction : Bystander.WayPast(OthersThan(user, settings.elbowRoom), user.transform.position, direction);

        /// <summary>A point in the direction of its place, on the ground that goes on from this object: nearer when a wall or an edge is in between.</summary>
        /// <param name="distance">From middle to middle.</param>
        public Vector3 PlaceOf(GameObject user, float distance)
        {
            float angle = Find(user) is { } member ? member.place : LazyMath.Yaw(user.transform.position - transform.position);
            Vector3 center = transform.position, place = center + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * distance;
            if (!NavMesh.SamplePosition(center, out var start, 1f, NavMesh.AllAreas)) return place;
            return NavMesh.Raycast(start.position, place, out var end, NavMesh.AllAreas) ? end.position : place;
        }

        /// <summary>Where to go to be so far from a target: to its own place when several share a ring around it, otherwise straight to the target.</summary>
        /// <param name="target">With or without a ring.</param>
        /// <param name="distance">From middle to middle.</param>
        public static Vector3 PlaceAround(Transform target, GameObject user, float distance)
            => target.GetComponentInParent<CrowdRing>() is { Count: > 1 } ring && ring.Contains(user) ? ring.PlaceOf(user, distance) : target.position;

        #region Roles
        /// <summary>What somebody does here. Somebody who is not here presses the target: nobody else does.</summary>
        public CrowdRole RoleOf(GameObject user) => Find(user)?.role ?? CrowdRole.Front;

        /// <summary>What somebody does in the fight against a target, with or without a ring.</summary>
        public static CrowdRole RoleAround(Transform target, GameObject user)
        {
            var ring = target ? target.GetComponentInParent<CrowdRing>() : null;
            return ring ? ring.RoleOf(user) : CrowdRole.Front;
        }

        void GiveRoles(float dt)
        {
            byScore ??= Score;
            byDistance ??= Distance;
            int inFront = Mathf.Max(1, settings.inFront);
            foreach (var member in members) member.since += dt;
            while (CountOf(CrowdRole.Front) > inFront) Leave(First(CrowdRole.Front, m => m.since));
            while (CountOf(CrowdRole.Front) < inFront && First(null, byScore) is { } next) StepUp(next);
            if (First(null, byScore) is { } waits)
            {
                // Its time is up: whoever comes first takes its place.
                var tired = First(CrowdRole.Front, m => m.since - m.stays);
                if (settings.frontFor.max > 0f && tired.since >= tired.stays) { Leave(tired); StepUp(waits); }
                // The target went to somebody who holds back, or the one in front was thrown away from it.
                var far = First(CrowdRole.Front, byDistance);
                Member near = null;
                foreach (var member in members) if (member.role != CrowdRole.Front && (near == null || Distance(member) < Distance(near))) near = member;
                nearer = far.since >= Settled && Distance(near) + Nearer < Distance(far) ? nearer + dt : 0f;
                if (nearer >= NearerFor) { nearer = 0f; Leave(far); StepUp(near); }
            }
            else nearer = 0f;
            while (CountOf(CrowdRole.Around) > settings.around) First(CrowdRole.Around, m => -Score(m)).role = CrowdRole.Watch;
            while (CountOf(CrowdRole.Around) < settings.around && First(CrowdRole.Watch, byScore) is { } comes) comes.role = CrowdRole.Around;
        }

        void StepUp(Member member) => (member.role, member.since, member.stays) = (CrowdRole.Front, 0f, settings.frontFor.Random());
        static void Leave(Member member) => (member.role, member.since) = (CrowdRole.Around, 0f);

        int CountOf(CrowdRole role)
        {
            int count = 0;
            foreach (var member in members) if (member.role == role) count++;
            return count;
        }

        // The one with the most points among those with a role; without one, among all who hold back.
        Member First(CrowdRole? role, Func<Member, float> points)
        {
            Member first = null;
            foreach (var member in members)
                if ((role == null ? member.role != CrowdRole.Front : member.role == role) && (first == null || points(member) > points(first))) first = member;
            return first;
        }

        // As for the attack tokens: rather somebody who has waited long, is near and in view.
        float Score(Member member)
        {
            if (!tokens) tokens = GetComponent<AttackTokens>();
            return member.since * settings.perSecondWaited - Distance(member) * settings.perMetreAway - (!tokens || tokens.IsInView(member.user) ? 0f : settings.outOfView);
        }

        float Distance(Member member) => LazyMath.Flat(member.user.transform.position - transform.position).magnitude;
        #endregion

        #region Debugging
        string IDebugInfo.DebugTitle => "Crowd Ring";
        int IDebugInfo.DebugOrder => 26;

        void IDebugInfo.Describe(DebugPage page)
        {
            page.Row("Around it", members.Count);
            if (members.Count < 2) return;
            foreach (var member in members)
            {
                if (!member.user) continue;
                float distance = LazyMath.Flat(member.user.transform.position - transform.position).magnitude;
                page.Row(member.user.name, member.role switch { CrowdRole.Front => $"in front, {member.since:0} s", CrowdRole.Around => $"around it, {member.since:0} s", _ => $"watches, {member.since:0} s" }, member.role == CrowdRole.Front ? DebugPage.Warn : member.role == CrowdRole.Around ? DebugPage.Plain : DebugPage.Quiet);
                page.Path(DebugPage.Quiet, member.user.transform.position, PlaceOf(member.user, distance));
                page.Point(PlaceOf(member.user, distance), DebugPage.Warn, member.user.name);
            }
        }
        #endregion
    }
}

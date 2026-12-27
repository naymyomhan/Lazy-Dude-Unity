using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace LazyDude.AI
{
    /// <summary>
    /// Shares out the directions around this object among those who fight it, so that they do not all stand in one spot.
    /// Everybody has a place of its own: the direction nearest to where it is that leaves the wanted angle to the ones
    /// beside it. The places do not turn with the object. <see cref="CircleTask"/> keeps to it by itself. Put it on the
    /// target, for example the player.
    /// </summary>
    [DisallowMultipleComponent, AddComponentMenu("LazyDude/Crowd Ring")]
    [DefaultExecutionOrder(-40)]   // the places are there before the AIs of the same frame walk
    public class CrowdRing : MonoBehaviour, IDebugInfo
    {
        const int Rounds = 100;
        const float Exact = 0.05f;   // degrees
        const float LookAhead = 1.5f, DetourStep = 15f, MaxDetour = 105f;
        const float Closer = 0.1f;   // about 6 degrees: going past somebody is not going towards it

        class Member
        {
            public GameObject user;
            public float angle, place;   // degrees around the object, 0 to the north; the place may be more than a circle off
        }

        [SerializeField, Required] CrowdSettings settings;

        static readonly Comparison<Member> ByAngle = (a, b) => a.angle.CompareTo(b.angle);
        readonly List<Member> members = new List<Member>();

        /// <summary>The values.</summary>
        public CrowdSettings Settings { get => settings; set => settings = value; }
        /// <summary>How many share it.</summary>
        public int Count => members.Count;
        /// <summary>Degrees between two of them now: what is wanted, or less when they are too many.</summary>
        public float Spacing => members.Count < 2 ? 0f : Mathf.Min(settings.spacing, 360f / members.Count);

        void Update() => Arrange();

        /// <summary>Somebody fights this object from now on.</summary>
        public void Join(GameObject user)
        {
            if (Find(user) != null) return;
            members.Add(new Member { user = user });
            Arrange();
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

        /// <summary>Works out everybody's place. Happens by itself in every frame.</summary>
        public void Arrange()
        {
            for (int i = members.Count - 1; i >= 0; i--) if (!members[i].user || !members[i].user.activeInHierarchy) members.RemoveAt(i);
            int count = members.Count;
            if (count == 0) return;
            foreach (var member in members) member.angle = member.place = LazyMath.Yaw(member.user.transform.position - transform.position);
            if (count == 1) return;
            members.Sort(ByAngle);
            float spacing = Spacing;
            if (spacing * count > 360f - Exact) { ShareEvenly(spacing); return; }

            // Two that are too close push each other apart, and they their neighbours, until everybody has room.
            for (int round = 0; round < Rounds; round++)
            {
                float worst = 0f;
                for (int n = 0; n < count; n++)
                {
                    int i = round % 2 == 0 ? n : count - 1 - n;
                    var one = members[i];
                    var next = members[(i + 1) % count];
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
            for (int i = 0; i < members.Count; i++) turn += members[i].angle - i * spacing;
            turn /= members.Count;
            for (int i = 0; i < members.Count; i++) members[i].place = turn + i * spacing;
        }

        /// <summary>Degrees from where it is to its place, seen from above: more than 0 with the clock. 0 for somebody without a place.</summary>
        public float Offset(GameObject user) => Find(user) is { } member ? Mathf.DeltaAngle(member.angle, member.place) : 0f;

        /// <summary>Degrees to the next one on a side; 360 when there is nobody else.</summary>
        /// <param name="direction">1 with the clock, seen from above, -1 against it.</param>
        public float Room(GameObject user, int direction)
        {
            float room = 360f;
            if (!(Find(user) is { } self)) return room;
            foreach (var other in members)
                if (other != self) room = Mathf.Min(room, Mathf.Repeat((other.angle - self.angle) * direction, 360f));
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
        {
            foreach (var other in members)
            {
                if (other.user == user || !other.user) continue;
                Vector3 way = LazyMath.Flat(other.user.transform.position - user.transform.position);
                float ahead = Vector3.Dot(way, direction);
                if (way.sqrMagnitude < room * room ? ahead > Closer * way.magnitude : (way - direction * Mathf.Clamp(ahead, 0f, distance)).sqrMagnitude < room * room) return true;
            }
            return false;
        }

        /// <summary>
        /// The direction to go on in when the others are in the way: as near as possible to the wanted one, past them.
        /// Zero when there is no way past, so that it stands instead of pushing. Give it to <see cref="PathFollower.Detour"/>.
        /// </summary>
        /// <param name="direction">Level and one unit long.</param>
        public Vector3 WayPast(GameObject user, Vector3 direction)
        {
            if (members.Count < 2 || !IsBlocked(user, direction, LookAhead)) return direction;
            int side = FreerSide(user, direction);
            for (float angle = DetourStep; angle <= MaxDetour; angle += DetourStep)
                for (int i = 0; i < 2; i++)
                {
                    Vector3 way = Quaternion.Euler(0f, angle * (i == 0 ? side : -side), 0f) * direction;
                    if (!IsBlocked(user, way, LookAhead) && PathFollower.IsFree(user.transform.position, way, LookAhead)) return way;
                }
            return Vector3.zero;
        }

        // Away from the nearest one ahead: 1 with the clock, -1 against it.
        int FreerSide(GameObject user, Vector3 direction)
        {
            float nearest = float.PositiveInfinity;
            int side = 1;
            foreach (var other in members)
            {
                if (other.user == user || !other.user) continue;
                Vector3 way = LazyMath.Flat(other.user.transform.position - user.transform.position);
                if (way.sqrMagnitude >= nearest || Vector3.Dot(way, direction) <= 0f) continue;
                nearest = way.sqrMagnitude;
                side = Vector3.Cross(direction, way).y > 0f ? -1 : 1;
            }
            return side;
        }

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

        #region Debugging
        string IDebugInfo.DebugTitle => "Crowd Ring";
        int IDebugInfo.DebugOrder => 26;

        void IDebugInfo.Describe(DebugPage page)
        {
            page.Row("Around it", members.Count);
            if (members.Count < 2) return;
            page.Row("Angle between two", $"{Spacing:0} deg");
            foreach (var member in members)
            {
                if (!member.user) continue;
                float distance = LazyMath.Flat(member.user.transform.position - transform.position).magnitude;
                page.Path(DebugPage.Quiet, member.user.transform.position, PlaceOf(member.user, distance));
                page.Point(PlaceOf(member.user, distance), DebugPage.Warn, member.user.name);
            }
        }
        #endregion
    }
}

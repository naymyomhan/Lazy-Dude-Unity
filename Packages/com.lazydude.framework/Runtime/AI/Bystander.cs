using System.Collections.Generic;
using UnityEngine;

namespace LazyDude.AI
{
    /// <summary>
    /// Somebody that a walker leaves room to instead of pushing against him. The ways past several of them are worked out
    /// here: a <see cref="CrowdRing"/> asks for its members, a <see cref="PathFollower"/> for everybody it is told about.
    /// </summary>
    public readonly struct Bystander
    {
        const float LookAhead = 1.5f, DetourStep = 15f, MaxDetour = 105f;
        const float Closer = 0.1f;   // about 6 degrees: going past somebody is not going towards it

        /// <summary>Who it is.</summary>
        public readonly GameObject who;
        /// <summary>The room it leaves to him, from middle to middle.</summary>
        public readonly float room;

        /// <summary>Somebody, and the room to leave.</summary>
        public Bystander(GameObject who, float room) => (this.who, this.room) = (who, room);

        /// <summary>Where he stands.</summary>
        public Vector3 Place => who.transform.position;

        /// <summary>Going straight on somebody would come closer to him than his room, or still closer when he is too close already.</summary>
        /// <param name="direction">Level and one unit long.</param>
        /// <param name="distance">Looks so far ahead.</param>
        public bool Blocks(Vector3 from, Vector3 direction, float distance)
        {
            Vector3 way = LazyMath.Flat(Place - from);
            float ahead = Vector3.Dot(way, direction);
            return way.sqrMagnitude < room * room ? ahead > Closer * way.magnitude : (way - direction * Mathf.Clamp(ahead, 0f, distance)).sqrMagnitude < room * room;
        }

        /// <summary>One of them is in the way.</summary>
        /// <param name="direction">Level and one unit long.</param>
        /// <param name="distance">Looks so far ahead.</param>
        public static bool AnyBlocks(List<Bystander> others, Vector3 from, Vector3 direction, float distance)
        {
            foreach (var other in others) if (other.Blocks(from, direction, distance)) return true;
            return false;
        }

        /// <summary>
        /// The direction to go on in when others are in the way: as near as possible to the wanted one, past them, and only
        /// where the NavMesh goes on. Zero when there is no way past, so that it stands instead of pushing.
        /// </summary>
        /// <param name="direction">Level and one unit long.</param>
        public static Vector3 WayPast(List<Bystander> others, Vector3 from, Vector3 direction) => WayPast(others, from, direction, out _);

        /// <summary>The same, and says who is in the way.</summary>
        /// <param name="blocker">The nearest one ahead; null when nobody is in the way.</param>
        public static Vector3 WayPast(List<Bystander> others, Vector3 from, Vector3 direction, out GameObject blocker)
        {
            blocker = null;
            if (!AnyBlocks(others, from, direction, LookAhead)) return direction;
            int side = FreerSide(others, from, direction, out blocker);
            for (float angle = DetourStep; angle <= MaxDetour; angle += DetourStep)
                for (int i = 0; i < 2; i++)
                {
                    Vector3 way = Quaternion.Euler(0f, angle * (i == 0 ? side : -side), 0f) * direction;
                    if (!AnyBlocks(others, from, way, LookAhead) && PathFollower.IsFree(from, way, LookAhead)) return way;
                }
            return Vector3.zero;
        }

        // Away from the nearest one ahead: 1 with the clock, -1 against it.
        static int FreerSide(List<Bystander> others, Vector3 from, Vector3 direction, out GameObject nearestOne)
        {
            float nearest = float.PositiveInfinity;
            int side = 1;
            nearestOne = null;
            foreach (var other in others)
            {
                Vector3 way = LazyMath.Flat(other.Place - from);
                if (way.sqrMagnitude >= nearest || Vector3.Dot(way, direction) <= 0f) continue;
                nearest = way.sqrMagnitude;
                nearestOne = other.who;
                side = Vector3.Cross(direction, way).y > 0f ? -1 : 1;
            }
            return side;
        }
    }
}

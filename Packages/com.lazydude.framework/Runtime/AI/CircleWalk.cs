using UnityEngine;

namespace LazyDude.AI
{
    /// <summary>
    /// The steps of somebody who goes around its target at a distance and keeps looking at it. It begins to the side that it
    /// is told, or to one by luck, and stays on it until a wall or an edge is in the way. Along an edge that leaves its circle it goes on as
    /// near to the circle as the ground allows. It turns back only when there is room to go on the other side. When there is
    /// none it goes to and fro between its two distances, so that it never just stands there. Too near or too far, it goes
    /// back to the middle between its two distances, so it does not cling to the limit it has just crossed. Around a target
    /// with a <see cref="CrowdRing"/> it keeps to its place: it goes there when the others are too close, and turns back
    /// before it comes too close to one of them. A <see cref="CircleTask"/> does nothing else; use it in tasks of your own
    /// for the time in which they wait. Make a new one for every walk.
    /// </summary>
    public class CircleWalk
    {
        // So much of the way ahead has to be free, and so much on the other side before it turns back: more, or it would tremble in a narrow place. From so far beside the middle it goes straight to it, and with this share of its speed at least.
        const float LookAhead = 0.75f, TurnRoom = 2f, Correction = 1.5f, LeastCorrection = 0.3f;

        // To keep to the ground it may leave its circle by so many degrees, inwards or outwards, and in such steps it looks for a free way.
        const float MaxDetour = 45f, DetourStep = 15f;

        // So many degrees beside its place in a crowd it goes back there, until it is this near. To turn back, the other side has to be freer by the margin.
        const float LeavesPlace = 8f, ReachesPlace = 1f, TurnMargin = 25f;

        readonly GameObject owner;
        readonly IAgent agent;
        int correcting;   // 1 outwards, -1 inwards, 0 not at all
        int sways;        // the same, while neither side is free
        bool toPlace;
        Transform known;
        CrowdRing ring;

        /// <summary>A walk that begins now.</summary>
        /// <param name="owner">Who goes.</param>
        /// <param name="agent">Its AI.</param>
        /// <param name="side">Where to: 1 to its own right, -1 to its left, 0 by luck. See <see cref="SideChoice"/>.</param>
        public CircleWalk(GameObject owner, IAgent agent, int side = 0) => (this.owner, this.agent, Side) = (owner, agent, side != 0 ? (int)Mathf.Sign(side) : Random.value < 0.5f ? 1 : -1);

        /// <summary>1 when it goes to its own right, -1 to its left.</summary>
        public int Side { get; private set; }

        /// <summary>Goes on for this frame and looks at the target. Needs one.</summary>
        /// <param name="min">Nearer than this it goes outwards; from middle to middle.</param>
        /// <param name="max">Farther than this it comes closer; from middle to middle.</param>
        /// <returns>False: there is no way to go, so it stands.</returns>
        public bool Step(float min, float max)
        {
            var target = agent.Target;
            if (target != known) (known, ring) = (target, target.GetComponentInParent<CrowdRing>());
            agent.LookAt = target.position;
            Vector3 position = owner.transform.position, away = LazyMath.Flat(position - target.position);
            float distance = away.magnitude;
            Vector3 outwards = distance > 0.01f ? away / distance : -owner.transform.forward;
            float toMiddle = (min + max) * 0.5f - distance;
            if (distance < min) correcting = 1;
            else if (distance > max) correcting = -1;
            else if (toMiddle * correcting <= 0f) correcting = 0;
            float correction = correcting * Mathf.Clamp(Mathf.Abs(toMiddle) / Correction, LeastCorrection, 1f);
            if (FindWay(position, outwards, correction, out var way)) sways = 0;
            else if (!Sway(position, outwards, distance, min, max, out way)) return false;
            agent.Mover.Steer(way);
            return true;
        }

        // Neither side is free: outwards to the one limit, then inwards to the other.
        bool Sway(Vector3 position, Vector3 outwards, float distance, float min, float max, out Vector3 way)
        {
            if (sways == 0) sways = distance < (min + max) * 0.5f ? 1 : -1;
            if (distance <= min) sways = 1;
            else if (distance >= max) sways = -1;
            way = outwards * sways;
            if (IsOpen(position, way, LookAhead)) return true;
            sways = -sways;
            way = -way;
            return IsOpen(position, way, LookAhead);
        }

        // The free way on its side that is nearest to the one it wants, and then the same on the other side.
        bool FindWay(Vector3 position, Vector3 outwards, float correction, out Vector3 way)
        {
            float offset = ring ? ring.Offset(owner) : 0f;
            toPlace = Mathf.Abs(offset) > (toPlace ? ReachesPlace : LeavesPlace);
            if (toPlace) Side = offset > 0f ? -1 : 1;   // its own right is against the clock
            float wanted = Mathf.Atan2(correction, 1f - Mathf.Abs(correction)) * Mathf.Rad2Deg;   // degrees outwards from the circle
            for (int i = 0; i < 2; i++, Side = -Side)
            {
                if (toPlace ? i > 0 : ring && ring.Room(owner, -Side) < ring.Spacing(owner) + (i == 0 ? 0f : TurnMargin)) continue;
                float room = i == 0 ? LookAhead : TurnRoom;
                Vector3 around = Vector3.Cross(outwards, Vector3.up) * Side;
                if (IsFree(wanted, out way)) return true;
                for (float detour = DetourStep; detour <= MaxDetour + Mathf.Abs(wanted); detour += DetourStep)
                {
                    if (wanted - detour >= -MaxDetour && IsFree(wanted - detour, out way)) return true;
                    if (wanted + detour <= MaxDetour && IsFree(wanted + detour, out way)) return true;
                }

                bool IsFree(float degrees, out Vector3 direction)
                {
                    direction = around * Mathf.Cos(degrees * Mathf.Deg2Rad) + outwards * Mathf.Sin(degrees * Mathf.Deg2Rad);
                    return IsOpen(position, direction, room);
                }
            }
            way = default;
            return false;
        }

        bool IsOpen(Vector3 position, Vector3 direction, float room)
            => PathFollower.IsFree(position, direction, room) && !(ring && ring.IsBlocked(owner, direction, LookAhead));
    }
}

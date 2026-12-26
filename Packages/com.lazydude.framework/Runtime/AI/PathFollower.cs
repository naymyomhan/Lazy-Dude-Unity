using System;
using UnityEngine;
using UnityEngine.AI;

namespace LazyDude.AI
{
    /// <summary>How far a walk is.</summary>
    public enum MoveStatus
    {
        /// <summary>It stands.</summary>
        Idle,
        /// <summary>It is on its way.</summary>
        Moving,
        /// <summary>It is there.</summary>
        Reached,
        /// <summary>There is no way, or something blocked it.</summary>
        Failed,
    }

    /// <summary>
    /// Walks a NavMesh path with the character's own movement, so that it accelerates and brakes like the player's does.
    /// (A NavMeshAgent would move the transform itself.) Create one per character and call <see cref="Tick"/> once per frame.
    /// </summary>
    public class PathFollower
    {
        const float CornerRadius = 0.2f;
        const float RepathInterval = 0.25f;
        const float RepathDistance = 0.5f;
        const float BlockedTime = 1.5f;
        const float StrayedRadius = 3f;

        readonly IPathMover body;
        readonly ActorClock clock;
        readonly NavMeshPath path = new NavMeshPath();
        Vector3[] corners;
        int corner;
        Vector3 goal, pathGoal, lastProgressPosition;
        float acceptance, nextRepathTime, lastProgressTime;

        /// <summary>A follower for a body.</summary>
        /// <param name="clock">The character's own time; null for the time of the world.</param>
        public PathFollower(IPathMover body, ActorClock clock = null) => (this.body, this.clock) = (body, clock);

        /// <summary>How far it is.</summary>
        public MoveStatus Status { get; private set; } = MoveStatus.Idle;
        /// <summary>It is on its way.</summary>
        public bool IsMoving => Status == MoveStatus.Moving;
        /// <summary>Where it goes.</summary>
        public Vector3 Goal => goal;
        /// <summary>The corners of the path; null before the first walk.</summary>
        public Vector3[] Corners => corners;

        /// <summary>Changes the direction of every step on a path, for example to walk past others: <see cref="CrowdRing.WayPast"/>. Zero lets it stand. None: straight along the path.</summary>
        public Func<Vector3, Vector3> Detour { get; set; }

        float Now => clock ? clock.Now : Time.time;

        /// <summary>Starts to walk.</summary>
        /// <param name="destination">Where to.</param>
        /// <param name="acceptanceRadius">How much room may be left between the edge of the body and the goal.</param>
        /// <param name="targetRadius">Radius of the character at the goal; 0 for a plain point.</param>
        public void MoveTo(Vector3 destination, float acceptanceRadius, float targetRadius = 0f)
        {
            goal = destination;
            acceptance = acceptanceRadius + body.Radius + targetRadius;
            lastProgressTime = Now;
            lastProgressPosition = body.Feet;
            Status = HasReachedGoal() ? MoveStatus.Reached : FindPath() ? MoveStatus.Moving : MoveStatus.Failed;
        }

        /// <summary>New position of a moving goal.</summary>
        public void UpdateGoal(Vector3 destination) => goal = destination;

        /// <summary>Stands still.</summary>
        public void Stop() => Status = MoveStatus.Idle;

        /// <summary>Walks straight in a direction in this frame, without a path; for a way that changes all the time.</summary>
        /// <param name="direction">Level and one unit long. Ask <see cref="IsFree"/> first.</param>
        public void Steer(Vector3 direction)
        {
            Stop();
            body.Walk(direction);
        }

        /// <summary>Walks on.</summary>
        public void Tick()
        {
            if (Status != MoveStatus.Moving) return;
            if (HasReachedGoal()) { Status = MoveStatus.Reached; return; }
            if (Now >= nextRepathTime && (goal - pathGoal).magnitude > RepathDistance && !FindPath()) { Status = MoveStatus.Failed; return; }

            Vector3 position = body.Feet;
            while (corner < corners.Length && LazyMath.Flat(corners[corner] - position).magnitude <= CornerRadius) corner++;
            if (corner >= corners.Length)
            {
                // End of a partial path: as close as it gets.
                Status = path.status == NavMeshPathStatus.PathPartial || (goal - pathGoal).magnitude <= RepathDistance ? MoveStatus.Reached : MoveStatus.Moving;
                return;
            }
            if (IsBlocked(position)) { Status = MoveStatus.Failed; return; }
            Vector3 direction = LazyMath.Flat(corners[corner] - position).normalized;
            if (Detour != null) direction = Detour(direction);
            if (direction != Vector3.zero) body.Walk(direction);
        }

        bool HasReachedGoal()
        {
            Vector3 toGoal = goal - body.Feet;
            return LazyMath.Flat(toGoal).magnitude <= acceptance && Mathf.Abs(toGoal.y) <= body.Height;
        }

        bool IsBlocked(Vector3 position)
        {
            if ((position - lastProgressPosition).magnitude > 0.1f)
            {
                lastProgressPosition = position;
                lastProgressTime = Now;
            }
            return Now - lastProgressTime > BlockedTime;
        }

        bool FindPath()
        {
            nextRepathTime = Now + RepathInterval;
            pathGoal = goal;
            if (!NavMesh.SamplePosition(goal, out var end, StrayedRadius, NavMesh.AllAreas)) return false;
            if (!CalculatePath(body.Feet, end.position, path)) return false;
            corners = path.corners;
            corner = Mathf.Min(1, corners.Length - 1);
            return corners.Length > 0;
        }

        /// <summary>The NavMesh goes on straight ahead: no wall and no edge is in the way.</summary>
        public static bool IsFree(Vector3 from, Vector3 direction, float distance)
            => NavMesh.SamplePosition(from, out var start, 1f, NavMesh.AllAreas)
               && !NavMesh.Raycast(start.position, start.position + direction * distance, out _, NavMesh.AllAreas);

        /// <summary>A path over the NavMesh; also from a place a little beside it, where an attack may carry a character.</summary>
        public static bool CalculatePath(Vector3 from, Vector3 to, NavMeshPath result)
            => NavMesh.SamplePosition(from, out var start, StrayedRadius, NavMesh.AllAreas)
               && NavMesh.CalculatePath(start.position, to, NavMesh.AllAreas, result)
               && result.status != NavMeshPathStatus.PathInvalid;
    }
}

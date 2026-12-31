using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

[assembly: InternalsVisibleTo("LazyDude.Tests")]

namespace LazyDude.Gameplay
{
    /// <summary>What a <see cref="Projectile"/> does next.</summary>
    public enum ProjectileAnswer
    {
        /// <summary>It flies on. While it touches the same thing it asks again.</summary>
        FliesOn,
        /// <summary>It ends here.</summary>
        Ends,
    }

    /// <summary>Something that a <see cref="Projectile"/> touched.</summary>
    public readonly struct ProjectileTouch
    {
        /// <summary>What it touched.</summary>
        public readonly Collider Collider;
        /// <summary>Where.</summary>
        public readonly Vector3 Point;
        /// <summary>The way it flies there, one metre long.</summary>
        public readonly Vector3 Direction;
        /// <summary>Describes a touch.</summary>
        public ProjectileTouch(Collider collider, Vector3 point, Vector3 direction) => (Collider, Point, Direction) = (collider, point, direction);
    }

    /// <summary>Decides what a projectile does to whatever it touches: damage, for example.</summary>
    public interface IProjectileHandler
    {
        /// <summary>It touched something on one of the layers it can touch.</summary>
        ProjectileAnswer Touch(Projectile projectile, in ProjectileTouch touch);
    }

    /// <summary>How a projectile starts.</summary>
    public struct ProjectileLaunch
    {
        /// <summary>What flies.</summary>
        public ProjectileAsset asset;
        /// <summary>Where it starts.</summary>
        public Vector3 from;
        /// <summary>Where it flies to; one that turns follows the target instead.</summary>
        public Vector3 to;
        /// <summary>Whom it follows if it can turn. None: it flies straight on.</summary>
        public Transform target;
        /// <summary>The place on the target that it follows, as seen from the target.</summary>
        public Vector3 targetOffset;
        /// <summary>How the target moves now, in metres per second, for one that <see cref="ProjectileAsset.aimsAhead">aims ahead</see>. On its way it sees that by itself.</summary>
        public Vector3 targetVelocity;
        /// <summary>Degrees beside its aim, around the vertical: one of several that spread out.</summary>
        public float aside;
        /// <summary>Degrees that a wide one is tilted around its way.</summary>
        public float roll;
        /// <summary>Seconds since the moment it should have started, because that lay within the last frame.</summary>
        public float late;
        /// <summary>Hears what it touches. None: it touches nobody.</summary>
        public IProjectileHandler handler;
    }

    /// <summary>Somebody who lets projectiles go, for example by a window of a montage. A component of the character.</summary>
    public interface ILauncher
    {
        /// <summary>Completes a launch whose asset and start are known: where to, whom it follows and who hears what it touches.</summary>
        /// <returns>False: nothing goes.</returns>
        bool Aim(ref ProjectileLaunch launch);
    }

    /// <summary>
    /// A <see cref="ProjectileAsset"/> on its way. Every frame it checks the whole way it went, so it jumps over nothing, however
    /// fast it is. The objects are kept and used again. They belong to the scene and are gone with it.
    /// </summary>
    [AddComponentMenu(""), DisallowMultipleComponent, NoAutoStaticsCleanup]
    public class Projectile : MonoBehaviour
    {
        // One that turns or falls goes in such short steps that its way is the same at every frame rate.
        const float StepsPerSecond = 120f;
        // Seconds in which it sees most of a change in how its target moves; what is faster than this was put somewhere else.
        const float SeesWithin = 0.05f, FastestTarget = 25f;

        static readonly Dictionary<ProjectileAsset, Stack<Projectile>> resting = new Dictionary<ProjectileAsset, Stack<Projectile>>();
        static readonly List<Projectile> flying = new List<Projectile>();
        static readonly RaycastHit[] found = new RaycastHit[32];
        static readonly IComparer<RaycastHit> nearestFirst = Comparer<RaycastHit>.Create((a, b) => a.distance.CompareTo(b.distance));

        // Static fields outlive Play Mode when the domain is not reloaded.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ForgetAll() { resting.Clear(); flying.Clear(); }

        /// <summary>All that are on their way now.</summary>
        public static IReadOnlyList<Projectile> Flying => flying;

        /// <summary>What flies.</summary>
        public ProjectileAsset Asset { get; private set; }
        /// <summary>Its way in metres per second.</summary>
        public Vector3 Velocity { get; private set; }
        /// <summary>It still follows its target: it has neither <see cref="ProjectileAsset.commitsBefore">committed</see> nor passed it.</summary>
        public bool Follows { get; private set; }
        /// <summary>Hears what it touches.</summary>
        public IProjectileHandler Handler => launch.handler;
        /// <summary>The two ends of a wide one; twice its middle when it is round.</summary>
        public (Vector3 left, Vector3 right) Edge
        {
            get
            {
                Vector3 half = transform.right * Mathf.Max(0f, Asset.width * 0.5f - Asset.radius);
                return (transform.position - half, transform.position + half);
            }
        }

        ProjectileLaunch launch;
        TrailRenderer[] trails;
        Vector3 targetSeen, size;
        float age, owed;
        int startFrame;
        bool faced;

        /// <summary>Lets one go.</summary>
        /// <returns>Null when it starts inside of something that stops it.</returns>
        public static Projectile Launch(in ProjectileLaunch launch) => Launch(launch, null);

        /// <summary>Lets one go that was seen before, see <see cref="Hold"/>.</summary>
        internal static Projectile Launch(in ProjectileLaunch launch, Projectile held)
        {
            var asset = launch.asset;
            Vector3 to = launch.target ? asset.Ahead(launch.from, launch.to, launch.targetVelocity) : launch.to;
            Vector3 way = Quaternion.AngleAxis(launch.aside, Vector3.up) * asset.Aim(launch.from, to);
            if (StartsInWall(asset, launch.from))
            {
                PlayImpact(asset, launch.from, -way);
                if (held) held.Rest();
                return null;
            }
            var projectile = held ? held : Take(asset);
            projectile.Begin(launch, way * asset.speed);
            return projectile;
        }

        /// <summary>Whether one that starts here is inside of something that stops it.</summary>
        internal static bool StartsInWall(ProjectileAsset asset, Vector3 from)
        {
            Physics.SyncTransforms();
            return Physics.CheckSphere(from, asset.radius, asset.stoppedBy, QueryTriggerInteraction.Ignore);
        }

        /// <summary>One that is only seen: it stays where it is put and touches nothing, until it is launched or rests.</summary>
        internal static Projectile Hold(ProjectileAsset asset)
        {
            var projectile = Take(asset);
            projectile.enabled = false;
            foreach (var trail in projectile.trails) trail.emitting = false;
            projectile.gameObject.SetActive(true);
            return projectile;
        }

        /// <summary>Puts one that is held somewhere.</summary>
        /// <param name="share">Of its usual size.</param>
        internal void Show(Vector3 place, Quaternion rotation, float share)
        {
            transform.SetPositionAndRotation(place, rotation);
            transform.localScale = size * share;
        }

        static Projectile Take(ProjectileAsset asset)
        {
            if (!resting.TryGetValue(asset, out var rest)) resting.Add(asset, rest = new Stack<Projectile>());
            // Those of a scene that is gone are gone too.
            while (rest.TryPop(out var used)) if (used) return used;
            var projectile = Instantiate(asset.look).AddComponent<Projectile>();
            projectile.name = asset.name;
            projectile.Asset = asset;
            projectile.trails = projectile.GetComponentsInChildren<TrailRenderer>(true);
            projectile.size = projectile.transform.localScale;
            return projectile;
        }

        void Begin(in ProjectileLaunch from, Vector3 velocity)
        {
            launch = from;
            Velocity = velocity;
            (age, faced, Follows, startFrame) = (0f, false, launch.target && Asset.turnRate > 0f, Time.frameCount);
            owed = launch.late;
            if (Follows) targetSeen = TargetPlace;
            transform.localScale = size;
            Place(launch.from);
            enabled = true;
            gameObject.SetActive(true);
            foreach (var trail in trails) { trail.emitting = true; trail.Clear(); }
            flying.Add(this);
        }

        void Place(Vector3 position) => transform.SetPositionAndRotation(position, Quaternion.LookRotation(Velocity) * Quaternion.Euler(0f, 0f, launch.roll));

        Vector3 TargetPlace => launch.target.TransformPoint(launch.targetOffset);

        void OnDisable() => flying.Remove(this);

        // After everybody has moved.
        void LateUpdate()
        {
            // In the frame it starts in, only what is left of it.
            if (startFrame == Time.frameCount) Go(launch.late);
            else Fly(Time.deltaTime + owed);
            owed = 0f;
        }

        /// <summary>Goes on for so many seconds. It does so by itself in every frame.</summary>
        internal void Fly(float dt)
        {
            if (Follows && launch.target && dt > 0f) Watch(dt);
            Go(dt);
        }

        // How the target moves, seen from where it was.
        void Watch(float dt)
        {
            Vector3 now = TargetPlace, moves = (now - targetSeen) / dt;
            targetSeen = now;
            if (moves.sqrMagnitude < FastestTarget * FastestTarget) launch.targetVelocity = Vector3.Lerp(launch.targetVelocity, moves, 1f - Mathf.Exp(-dt / SeesWithin));
        }

        void Go(float dt)
        {
            dt = Mathf.Min(dt, Asset.lifetime - age);
            if (dt <= 0f) { if (age >= Asset.lifetime) Rest(); return; }
            age += dt;
            Physics.SyncTransforms();
            int steps = Follows || Asset.gravity > 0f ? Mathf.CeilToInt(dt * StepsPerSecond) : 1;
            for (int i = 0; i < steps && isActiveAndEnabled; i++) Step(dt / steps);
        }

        void Step(float dt)
        {
            if (Follows) Turn(dt);
            Vector3 fall = Vector3.down * (Asset.gravity * dt), way = (Velocity + fall * 0.5f) * dt;
            if (!Sweep(transform.position, way)) return;
            Velocity += fall;
            Place(transform.position + way);
        }

        void Turn(float dt)
        {
            if (!launch.target) { Follows = false; return; }
            Vector3 place = TargetPlace, to = place - transform.position;
            bool ahead = Vector3.Dot(to, Velocity) > 0f;
            faced |= ahead;
            if (faced && !ahead || ArrivesWithin(Asset.commitsBefore, to)) { Follows = false; return; }   // it has passed its target, or flies straight from here on
            Velocity = Vector3.RotateTowards(Velocity, Asset.Ahead(transform.position, place, launch.targetVelocity) - transform.position, Asset.turnRate * Mathf.Deg2Rad * dt, 0f).normalized * Velocity.magnitude;
        }

        // Whether it touches the target so soon if both go on as they do now: the target stands still then and it comes with the difference.
        bool ArrivesWithin(float seconds, Vector3 to)
        {
            if (seconds <= 0f) return false;
            Vector3 closing = Velocity - launch.targetVelocity;
            float speed = closing.magnitude;
            if (speed < 0.01f) return false;
            // One that comes beside it still commits.
            if (Vector3.Dot(to, closing) > 0f && to.sqrMagnitude <= speed * speed * seconds * seconds) return true;
            var (left, right) = Edge;
            int count = left == right ? Physics.SphereCastNonAlloc(transform.position, Asset.radius, closing / speed, found, speed * seconds, Asset.touches, QueryTriggerInteraction.Collide)
                : Physics.CapsuleCastNonAlloc(left, right, Asset.radius, closing / speed, found, speed * seconds, Asset.touches, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++) if (found[i].collider.transform.IsChildOf(launch.target)) return true;
            return false;
        }

        // False when it ended on the way.
        bool Sweep(Vector3 from, Vector3 way)
        {
            float far = way.magnitude;
            Vector3 direction = way / far;
            bool stops = Physics.SphereCast(from, Asset.radius, direction, out var wall, far, Asset.stoppedBy, QueryTriggerInteraction.Ignore);
            if (stops) far = wall.distance;

            if (launch.handler != null)
            {
                var (left, right) = Edge;
                int count = left == right ? Physics.SphereCastNonAlloc(from, Asset.radius, direction, found, far, Asset.touches, QueryTriggerInteraction.Collide)
                    : Physics.CapsuleCastNonAlloc(left, right, Asset.radius, direction, found, far, Asset.touches, QueryTriggerInteraction.Collide);
                System.Array.Sort(found, 0, count, nearestFirst);
                for (int i = 0; i < count; i++)
                {
                    // What it touches from the start has no point.
                    Vector3 middle = from + direction * found[i].distance, point = found[i].distance > 0f ? found[i].point : found[i].collider.ClosestPoint(from);
                    // The end of a wide one may reach around a corner.
                    if (Physics.Linecast(middle, point, Asset.stoppedBy, QueryTriggerInteraction.Ignore)) continue;
                    if (launch.handler.Touch(this, new ProjectileTouch(found[i].collider, point, direction)) != ProjectileAnswer.Ends) continue;
                    End(point, -direction);
                    return false;
                }
            }
            if (!stops) return true;
            End(wall.point, wall.normal);
            return false;
        }

        void End(Vector3 place, Vector3 normal)
        {
            PlayImpact(Asset, place, normal);
            if (Asset.area && launch.handler is IAreaSource source) AreaWave.Begin(Asset.area, transform, source, place);
            Rest();
        }

        internal static void PlayImpact(ProjectileAsset asset, Vector3 place, Vector3 normal)
        {
            OneShot.Play(asset.impact, place, Quaternion.LookRotation(normal));
            asset.impactSound.Play(place);
        }

        /// <summary>It is gone, without an impact.</summary>
        public void Rest()
        {
            if (!gameObject.activeSelf) return;
            (launch.handler, launch.target) = (null, null);
            flying.Remove(this);
            gameObject.SetActive(false);
            resting[Asset].Push(this);
        }
    }
}

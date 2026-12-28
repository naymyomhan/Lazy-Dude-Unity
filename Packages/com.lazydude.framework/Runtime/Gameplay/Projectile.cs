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
        /// <summary>It still follows its target.</summary>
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
        float age, owed;
        int startFrame;
        bool faced;

        /// <summary>Lets one go.</summary>
        /// <returns>Null when it starts inside of something that stops it.</returns>
        public static Projectile Launch(in ProjectileLaunch launch)
        {
            var asset = launch.asset;
            Vector3 way = Quaternion.AngleAxis(launch.aside, Vector3.up) * asset.Aim(launch.from, launch.to);
            Physics.SyncTransforms();
            if (Physics.CheckSphere(launch.from, asset.radius, asset.stoppedBy, QueryTriggerInteraction.Ignore)) { PlayImpact(asset, launch.from, -way); return null; }
            var projectile = Take(asset);
            projectile.Begin(launch, way * asset.speed);
            return projectile;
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
            return projectile;
        }

        void Begin(in ProjectileLaunch from, Vector3 velocity)
        {
            launch = from;
            Velocity = velocity;
            (age, faced, Follows, startFrame) = (0f, false, launch.target && Asset.turnRate > 0f, Time.frameCount);
            owed = launch.late;
            Place(launch.from);
            gameObject.SetActive(true);
            foreach (var trail in trails) trail.Clear();
            flying.Add(this);
        }

        void Place(Vector3 position) => transform.SetPositionAndRotation(position, Quaternion.LookRotation(Velocity) * Quaternion.Euler(0f, 0f, launch.roll));

        void OnDisable() => flying.Remove(this);

        // After everybody has moved.
        void LateUpdate()
        {
            // In the frame it starts in, only what is left of it.
            Fly(startFrame == Time.frameCount ? launch.late : Time.deltaTime + owed);
            owed = 0f;
        }

        /// <summary>Goes on for so many seconds. It does so by itself in every frame.</summary>
        internal void Fly(float dt)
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
            Vector3 to = launch.target.TransformPoint(launch.targetOffset) - transform.position;
            bool ahead = Vector3.Dot(to, Velocity) > 0f;
            faced |= ahead;
            if (faced && !ahead) { Follows = false; return; }   // it has passed its target
            Velocity = Vector3.RotateTowards(Velocity, to, Asset.turnRate * Mathf.Deg2Rad * dt, 0f).normalized * Velocity.magnitude;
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
            Rest();
        }

        static void PlayImpact(ProjectileAsset asset, Vector3 place, Vector3 normal)
        {
            OneShot.Play(asset.impact, place, Quaternion.LookRotation(normal));
            asset.impactSound.Play(place);
        }

        /// <summary>It is gone, without an impact.</summary>
        public void Rest()
        {
            if (!gameObject.activeSelf) return;
            launch.handler = null;
            flying.Remove(this);
            gameObject.SetActive(false);
            resting[Asset].Push(this);
        }
    }
}

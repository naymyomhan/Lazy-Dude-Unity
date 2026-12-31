using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace LazyDude.Gameplay
{
    /// <summary>Something that an area touched.</summary>
    public readonly struct AreaTouch
    {
        /// <summary>What it touched.</summary>
        public readonly Collider Collider;
        /// <summary>Where.</summary>
        public readonly Vector3 Point;
        /// <summary>The middle of the area, on the ground.</summary>
        public readonly Vector3 Middle;
        /// <summary>The way that it goes there, over the ground and one metre long.</summary>
        public readonly Vector3 Direction;
        /// <summary>Seconds until the same body may be struck again; infinity: it is struck once.</summary>
        public readonly float Again;
        /// <summary>Describes a touch.</summary>
        public AreaTouch(Collider collider, Vector3 point, Vector3 middle, Vector3 direction, float again) => (Collider, Point, Middle, Direction, Again) = (collider, point, middle, direction, again);
    }

    /// <summary>One of the times that an area comes. It decides what that does to whatever it touches, and remembers whom it has struck: a body has several colliders, and it is touched in more than one frame.</summary>
    public interface IAreaHandler
    {
        /// <summary>The area is where this is. As long as that is so it is told again in every frame; <see cref="AreaTouch.Again"/> says when the same body may be struck again.</summary>
        void Touch(in AreaTouch touch);
    }

    /// <summary>Knows for whom an area is while it goes on.</summary>
    public interface IAreaSource
    {
        /// <summary>Whom it is for. Null: nobody, so it does not turn, and one whose place is the target does not come.</summary>
        Transform Target { get; }
        /// <summary>Where the weapon of the owner is.</summary>
        Vector3 Weapon { get; }
        /// <summary>It comes now. Asked once for every time that it does.</summary>
        IAreaHandler Strike();
    }

    /// <summary>Somebody who strikes areas, for example by a window of a montage. A component of the character.</summary>
    public interface IAreaOwner
    {
        /// <summary>An area begins.</summary>
        /// <returns>Null: it does not.</returns>
        IAreaSource Begin(AreaAsset area);
    }

    /// <summary>All the times that an area comes after it was started once.</summary>
    public class AreaCall
    {
        internal readonly List<AreaWave> waves = new List<AreaWave>();

        /// <summary>What has not struck yet never does. What has begun to strike goes on.</summary>
        public void Stop()
        {
            foreach (var wave in waves) if (wave && wave.call == this) wave.Cancel();
        }
    }

    /// <summary>
    /// An <see cref="AreaAsset"/> on the ground: one of the times that it comes. It strikes whoever is in it, and between two frames
    /// it leaves nothing out, however fast it grows. The objects are kept and used again.
    /// </summary>
    [AddComponentMenu(""), DisallowMultipleComponent, NoAutoStaticsCleanup, DefaultExecutionOrder(50)]
    public class AreaWave : MonoBehaviour
    {
        static readonly Stack<AreaWave> resting = new Stack<AreaWave>();
        static readonly List<AreaWave> all = new List<AreaWave>();
        static readonly Collider[] found = new Collider[256];

        // Static fields outlive Play Mode when the domain is not reloaded.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ForgetAll() { resting.Clear(); all.Clear(); }

        /// <summary>All that are on the ground now, or still to come.</summary>
        public static IReadOnlyList<AreaWave> All => all;

        /// <summary>What strikes.</summary>
        public AreaAsset Asset { get; private set; }
        /// <summary>Which time it is, from 0.</summary>
        public int Number { get; private set; }
        /// <summary>Seconds since it began to strike; below 0 while it only warns.</summary>
        public float Age { get; private set; }
        /// <summary>It is there: before that it waits for its turn.</summary>
        public bool Appeared { get; private set; }
        /// <summary>It has begun to strike and has not ended.</summary>
        public bool Strikes => Appeared && Age >= 0f && !struck;
        /// <summary>The end of what it has reached by now, in metres from its place.</summary>
        public float Front => FrontAt(Age);

        /// <summary>Whose it is.</summary>
        public IAreaSource Source => source;
        /// <summary>A place in it, on the ground or at its height. See <see cref="AreaAsset.Inside"/>.</summary>
        /// <param name="up">Metres above the ground there.</param>
        public Vector3 Point(float along, float across, float from, float to, float up)
        {
            Vector2 at = Asset.Inside(along, across, from, to);
            return transform.position + transform.rotation * new Vector3(at.x, Ground.At(at) + up, at.y);
        }

        internal AreaCall call;
        internal GroundLine Ground { get; } = new GroundLine();
        Transform owner;
        IAreaSource source;
        IAreaHandler handler;
        AreaView view;
        Vector3? fixedPlace;
        bool struck, cancelled, placed;

        /// <summary>Starts an area.</summary>
        /// <param name="owner">Has an <see cref="IAreaOwner"/>.</param>
        /// <param name="late">Seconds since the moment it should have started, because that lay within the last frame.</param>
        /// <returns>Null when nothing begins.</returns>
        public static AreaCall Begin(AreaAsset asset, Transform owner, float late = 0f)
            => asset && owner && owner.TryGetComponent(out IAreaOwner striker) && striker.Begin(asset) is { } source ? Begin(asset, owner, source, null, late) : null;

        /// <summary>Starts an area at a place in the world, for example where something came down.</summary>
        public static AreaCall Begin(AreaAsset asset, Transform owner, IAreaSource source, Vector3 place, float late = 0f) => Begin(asset, owner, source, (Vector3?)place, late);

        static AreaCall Begin(AreaAsset asset, Transform owner, IAreaSource source, Vector3? place, float late)
        {
            var call = new AreaCall();
            for (int i = 0; i < asset.times; i++)
            {
                var wave = Take();
                (wave.Asset, wave.Number, wave.owner, wave.source, wave.call, wave.fixedPlace) = (asset, i, owner, source, call, place);
                (wave.Appeared, wave.struck, wave.cancelled, wave.placed, wave.handler) = (false, false, false, false, null);
                // The frame that it begins in is over when its own turn comes.
                wave.Age = late - Time.deltaTime - asset.StrikesAt(i);
                wave.gameObject.name = asset.name;
                wave.gameObject.SetActive(true);
                all.Add(wave);
                call.waves.Add(wave);
            }
            return call;
        }

        static AreaWave Take()
        {
            // Those of a scene that is gone are gone too.
            while (resting.TryPop(out var used)) if (used) return used;
            return new GameObject("Area").AddComponent<AreaWave>();
        }

        void OnDisable() => all.Remove(this);

        // After everybody has moved.
        void LateUpdate() => Tick(Time.deltaTime);

        internal void Cancel()
        {
            if (Age >= 0f) return;
            if (!Appeared) Rest();
            else cancelled = true;
        }

        /// <summary>Goes on for so many seconds. It does so by itself in every frame.</summary>
        internal void Tick(float dt)
        {
            float before = Age;
            Age += dt;
            if (!Appeared)
            {
                if (Age < -Asset.warns) return;
                if (!Appear()) { Rest(); return; }
            }
            if (cancelled)
            {
                (Age, struck) = (Mathf.Min(before, -0.0001f), true);
                if (!view || !view.FadeAway(dt)) Rest();
                return;
            }
            if (!placed && !struck) Follow(before);
            if (Age >= 0f && !struck) Strike(Mathf.Max(before, 0f), before < 0f);
            if (view && view.Show(dt)) return;
            if (struck) Rest();
        }

        bool Appear()
        {
            if (!fixedPlace.HasValue && Asset.place == AreaPlace.Target && !source.Target) return false;
            Appeared = true;
            Settle();
            placed = fixedPlace.HasValue || Asset.place != AreaPlace.Target;
            if (Asset.look) (view = AreaView.Take(Asset.look)).Begin(this);
            return true;
        }

        // It moves along with the target until it commits: in a long frame only as far as the target had come then.
        void Follow(float before)
        {
            if (before < -Asset.commitsBefore && source.Target) Settle();
            if (Age >= -Asset.commitsBefore) placed = true;
        }

        void Settle()
        {
            Vector3 place = fixedPlace ?? Asset.place switch { AreaPlace.Weapon => source.Weapon, AreaPlace.Target => source.Target.position, _ => owner ? owner.position : transform.position };
            float yaw = owner ? owner.eulerAngles.y : 0f;
            if (Asset.turnsToTarget && source.Target)
            {
                Vector3 way = LazyMath.Flat(source.Target.position - (Asset.place == AreaPlace.Target && owner ? owner.position : place));
                if (way.sqrMagnitude > 0.0001f) yaw = LazyMath.Yaw(way);
            }
            place += LazyMath.YawToDirection(yaw) * Asset.ahead;
            // On the ground below it; over a hole it stays where it is.
            if (Physics.Raycast(place + Vector3.up, Vector3.down, out var ground, GroundLine.Deep + 1f, Asset.world, QueryTriggerInteraction.Ignore)) place = ground.point;
            transform.SetPositionAndRotation(place, Quaternion.Euler(0f, yaw, 0f));
        }

        float FrontAt(float age)
        {
            float far = Asset.Far(Number);
            return age < 0f ? Asset.Near : Asset.grows > 0f ? Mathf.Min(far, Asset.Near + Asset.grows * age) : far;
        }

        void Strike(float before, bool first)
        {
            if (first)
            {
                if (Asset.followsGround) Ground.Measure(transform, Asset, Asset.Far(Number));
                else Ground.Clear();
                handler = source.Strike();
            }
            float growsFor = Asset.GrowsFor(Number), ends = growsFor + Asset.lasts, to = FrontAt(Age);
            // A wave leaves the ground behind it alone, unless that stays dangerous.
            Touch(Asset.grows > 0f && Asset.lasts <= 0f ? Mathf.Max(Asset.Near, FrontAt(before) - Asset.thick) : Asset.Near, to);
            if (Age >= ends) struck = true;
        }

        // Everybody who is between two distances from its place.
        void Touch(float from, float to)
        {
            if (handler == null) return;
            Physics.SyncTransforms();
            Vector3 place = transform.position;
            var (lowest, highest) = Ground.Range;
            Vector3 middle, half;
            float up = (highest + Asset.high + lowest + Asset.low) * 0.5f, tall = (highest + Asset.high - lowest - Asset.low) * 0.5f;
            if (Asset.shape == AreaShape.Strip) (middle, half) = (place + transform.forward * ((from + to) * 0.5f), new Vector3(Asset.width * 0.5f, tall, (to - from) * 0.5f));
            else (middle, half) = (place, new Vector3(to, tall, to));
            int count = Physics.OverlapBoxNonAlloc(middle + Vector3.up * up, half, found, transform.rotation, Asset.touches, QueryTriggerInteraction.Collide);
            var strikes = handler;
            for (int i = 0; i < count; i++)
            {
                if (!Meets(found[i], from, to, out var point)) continue;
                Vector3 inside = found[i].bounds.center;
                // From a height at which steps and stones do not shelter.
                if (!Asset.throughWalls && Physics.Linecast(place + Vector3.up * Mathf.Max(1f, Asset.low), inside, Asset.world, QueryTriggerInteraction.Ignore)) continue;
                Vector3 way = LazyMath.Flat(inside - place);
                strikes.Touch(new AreaTouch(found[i], point, place, way.sqrMagnitude > 0.0001f ? way.normalized : transform.forward, Asset.lasts > 0f ? Asset.strikesEvery : float.PositiveInfinity));
            }
        }

        // Whether a body reaches into it: the nearest place of the area to the body, the nearest place of the body to that one, and so on until they meet or do not.
        bool Meets(Collider body, float from, float to, out Vector3 point)
        {
            const float Together = 0.01f;
            bool simple = body is not MeshCollider { convex: false };
            point = body.bounds.center;
            float gap = float.PositiveInfinity;
            for (int i = 0; i < 24; i++)
            {
                Vector3 local = Quaternion.Inverse(transform.rotation) * (point - transform.position);
                Vector2 at = Asset.Nearest(new Vector2(local.x, local.z), from, to);
                float ground = Ground.At(at);
                Vector3 mine = transform.position + transform.rotation * new Vector3(at.x, Mathf.Clamp(local.y, ground + Asset.low, ground + Asset.high), at.y);
                point = simple ? body.ClosestPoint(mine) : body.bounds.ClosestPoint(mine);
                float now = Vector3.Distance(point, mine);
                if (now <= Together) return true;
                if (gap - now < 0.0002f) return false;
                gap = now;
            }
            return false;
        }

        void Rest()
        {
            if (!gameObject.activeSelf) return;
            if (view) view.Rest();
            (view, handler, source, owner, call) = (null, null, null, null, null);
            all.Remove(this);
            gameObject.SetActive(false);
            resting.Push(this);
        }
    }

    /// <summary>How high the ground is around a place, measured once.</summary>
    class GroundLine
    {
        /// <summary>Metres that the ground may be above or below.</summary>
        public const float Deep = 3f;
        const int Most = 17;

        readonly float[] heights = new float[Most * Most];
        Vector2 start, step;
        int wide, deep;

        /// <summary>The lowest and the highest, in metres above its place.</summary>
        public (float lowest, float highest) Range { get; private set; }

        /// <summary>It is even.</summary>
        public void Clear() => (wide, deep, Range) = (0, 0, default);

        public void Measure(Transform place, AreaAsset area, float far)
        {
            var size = area.shape == AreaShape.Strip ? new Vector2(area.width, far) : new Vector2(far, far) * 2f;
            start = area.shape == AreaShape.Strip ? new Vector2(-area.width * 0.5f, 0f) : new Vector2(-far, -far);
            // About two for every metre.
            wide = Mathf.Clamp(Mathf.CeilToInt(size.x * 2f) + 1, 2, Most);
            deep = Mathf.Clamp(Mathf.CeilToInt(size.y * 2f) + 1, 2, Most);
            step = new Vector2(size.x / (wide - 1), size.y / (deep - 1));
            float lowest = 0f, highest = 0f;
            for (int z = 0; z < deep; z++)
                for (int x = 0; x < wide; x++)
                {
                    float height = Height(place, start + new Vector2(x * step.x, z * step.y), area.world);
                    heights[z * wide + x] = height;
                    (lowest, highest) = (Mathf.Min(lowest, height), Mathf.Max(highest, height));
                }
            Range = (lowest, highest);
        }

        /// <summary>Of one place, exactly.</summary>
        public static float Height(Transform place, Vector2 at, LayerMask world) => Height(place, at, world, out _);

        public static float Height(Transform place, Vector2 at, LayerMask world, out Vector3 normal)
        {
            Vector3 there = place.position + place.rotation * new Vector3(at.x, 0f, at.y);
            // From just above the head: what is higher is a wall or a roof, and the wave does not climb it.
            bool found = Physics.Raycast(there + Vector3.up * 2f, Vector3.down, out var ground, 2f + Deep, world, QueryTriggerInteraction.Ignore);
            normal = found ? ground.normal : Vector3.up;
            return found ? ground.point.y - place.position.y : 0f;
        }

        public float At(Vector2 place)
        {
            if (wide == 0) return 0f;
            float x = Mathf.Clamp((place.x - start.x) / step.x, 0f, wide - 1), z = Mathf.Clamp((place.y - start.y) / step.y, 0f, deep - 1);
            int left = Mathf.Min((int)x, wide - 2), near = Mathf.Min((int)z, deep - 2), first = near * wide + left;
            return Mathf.Lerp(Mathf.Lerp(heights[first], heights[first + 1], x - left), Mathf.Lerp(heights[first + wide], heights[first + wide + 1], x - left), z - near);
        }
    }
}

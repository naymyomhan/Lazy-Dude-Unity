using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace LazyDude.Gameplay
{
    /// <summary>Aims projectiles that hover, for as long as they do.</summary>
    public interface IHoverAim
    {
        /// <summary>Completes a launch whose asset and start are known: where to, and whom it follows. It is asked in every frame; what hears the touch comes from <see cref="Handler"/>.</summary>
        /// <returns>False: there is nobody to go for now, so they wait.</returns>
        bool Aim(ref ProjectileLaunch launch);
        /// <summary>One goes: who hears what it touches. Every one is a shot of its own.</summary>
        IProjectileHandler Handler();
    }

    /// <summary>Somebody around whom projectiles can hover. A component of the character.</summary>
    public interface IHoverOwner
    {
        /// <summary>
        /// They begin to appear. Whatever counts for them later has to be remembered now, because the owner may do something else
        /// when they go. Keep the group to <see cref="Hovering.Break"/> it, and listen to <see cref="Hovering.Ended"/>.
        /// </summary>
        /// <returns>Null: none appears.</returns>
        IHoverAim Summon(Hovering group);
    }

    /// <summary>
    /// Projectiles that hover around an owner and go one after the other, as a <see cref="HoverAsset"/> says. They live on by
    /// themselves: the owner can walk and strike meanwhile. They end when all are gone, when they are broken, or when they
    /// waited too long for a target.
    /// </summary>
    [AddComponentMenu(""), DisallowMultipleComponent, NoAutoStaticsCleanup, DefaultExecutionOrder(-10)]
    public class Hovering : MonoBehaviour
    {
        class One
        {
            public Projectile held;
            public float age, phase;
            public bool warned;
        }

        static readonly List<Hovering> all = new List<Hovering>();

        // Static fields outlive Play Mode when the domain is not reloaded.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ForgetAll() => all.Clear();

        /// <summary>All groups that hover now.</summary>
        public static IReadOnlyList<Hovering> All => all;

        /// <summary>What it does.</summary>
        public HoverAsset Asset { get; private set; }
        /// <summary>Around whom.</summary>
        public Transform Owner { get; private set; }
        /// <summary>How many hover now.</summary>
        public int Left { get; private set; }
        /// <summary>How many went.</summary>
        public int Gone { get; private set; }
        /// <summary>Its turn has come, but there is no target, or a wall is before it.</summary>
        public bool Waits { get; private set; }
        /// <summary>Raised once, when none is left.</summary>
        public event Action Ended;

        One[] ones;
        int[] turns;
        IHoverAim aim;
        Pose anchor;
        int appeared, wanted, turn;
        // clock: seconds until the first one goes, below 0, and since then. It stands still while they wait.
        float age, clock, waited, fades = -1f;
        bool ended;

        /// <summary>Calls projectiles that hover.</summary>
        /// <param name="owner">Has an <see cref="IHoverOwner"/>.</param>
        /// <returns>Null when the owner does not want them.</returns>
        public static Hovering Begin(HoverAsset asset, Transform owner)
        {
            if (!asset.projectile || asset.Count == 0 || !owner.TryGetComponent(out IHoverOwner whose)) return null;
            var group = new GameObject(asset.name).AddComponent<Hovering>();
            (group.Asset, group.Owner, group.turns) = (asset, owner, asset.Turns());
            group.ones = new One[asset.Count];
            group.wanted = asset.Count;
            group.clock = -Mathf.Max(asset.hovers, asset.warns);
            group.anchor = group.Anchor;
            group.aim = whose.Summon(group);
            if (group.aim == null) { group.ended = true; Remove(group.gameObject); return null; }
            all.Add(group);
            group.Appear(0f);
            return group;
        }

        static void Remove(GameObject what) { if (Application.isPlaying) Destroy(what); else DestroyImmediate(what); }

        Pose Anchor => new Pose(Owner.position, Quaternion.Euler(0f, Owner.eulerAngles.y, 0f));

        /// <summary>No more appear, for example because the owner was hit while it called them. Those that are there go on.</summary>
        public void StopAppearing()
        {
            if (appeared >= wanted) return;
            wanted = appeared;
            if (Left == 0) End();
        }

        /// <summary>All of them burst where they are.</summary>
        public void Break()
        {
            if (ended) return;
            foreach (var one in ones)
            {
                if (one == null || !one.held) continue;
                Projectile.PlayImpact(Asset.projectile, one.held.transform.position, one.held.transform.forward);
                one.held.Rest();
            }
            End();
        }

        /// <summary>All of them shrink and are gone.</summary>
        public void Vanish() { if (fades < 0f) fades = 0f; }

        void End()
        {
            if (ended) return;
            ended = true;
            Left = 0;
            all.Remove(this);
            Ended?.Invoke();
            Remove(gameObject);
        }

        void OnDestroy()
        {
            all.Remove(this);
            // With the scene, or by somebody else: nothing may stay in the air.
            if (ones != null) foreach (var one in ones) if (one != null && one.held) one.held.Rest();
            if (ended) return;
            ended = true;
            Ended?.Invoke();
        }

        // After everybody has moved, and before what flies.
        void LateUpdate() => Tick(Time.deltaTime);

        /// <summary>Goes on for so many seconds. It does so by itself in every frame.</summary>
        internal void Tick(float dt)
        {
            if (ended || dt <= 0f) return;
            if (!Owner) { Break(); return; }
            age += dt;
            anchor = anchor.To(Anchor, Asset.lags > 0f ? 1f - Mathf.Exp(-dt / Asset.lags) : 1f);
            Appear(dt);
            if (fades >= 0f)
            {
                fades += dt;
                if (fades >= Asset.growsIn) { foreach (var one in ones) if (one != null && one.held) one.held.Rest(); End(); return; }
            }
            else if (appeared >= wanted) Count(dt);
            if (!ended) Place();
        }

        void Appear(float dt)
        {
            foreach (var one in ones) if (one != null) one.age += dt;
            for (; appeared < wanted && fades < 0f && age >= appeared * Asset.appearsEvery; appeared++)
            {
                var one = ones[appeared] = new One { held = Projectile.Hold(Asset.projectile), age = age - appeared * Asset.appearsEvery, phase = appeared * 1.3f };
                Left++;
                Place(appeared, one);
                OneShot.Play(Asset.appearEffect, one.held.transform.position, one.held.transform.rotation);
                Asset.appearSound.Play(one.held.transform.position);
            }
        }

        // The numbers of those that never appeared are left out.
        int NextTurn { get { while (turn < turns.Length && turns[turn] >= wanted) turn++; return turn; } }

        void Count(float dt)
        {
            if (NextTurn >= turns.Length) { End(); return; }
            var next = ones[turns[turn]];
            float warnsAt = Gone * Asset.goesEvery - Asset.warns;
            if (clock + dt >= warnsAt && !Reaches(next, out _))
            {
                // It begins its warning anew when the way is free.
                Waits = true;
                clock = Mathf.Min(clock, warnsAt);
                foreach (var one in ones) if (one != null) one.warned = false;
                if ((waited += dt) >= Asset.patience) Vanish();
                return;
            }
            (Waits, waited) = (false, 0f);
            clock += dt;
            int ahead = 0;
            for (int i = turn; i < turns.Length; i++)
            {
                if (turns[i] >= wanted) continue;
                var one = ones[turns[i]];
                if (one.warned || clock < (Gone + ahead++) * Asset.goesEvery - Asset.warns) continue;
                one.warned = true;
                OneShot.Play(Asset.warnEffect, one.held.transform.position, one.held.transform.rotation);
                Asset.warnSound.Play(one.held.transform.position);
            }
            while (NextTurn < turns.Length && clock >= Gone * Asset.goesEvery && Reaches(ones[turns[turn]], out var launch)) Go(ones[turns[turn++]], launch);
            if (NextTurn >= turns.Length) End();
        }

        void Go(One one, ProjectileLaunch launch)
        {
            launch.late = clock - Gone * Asset.goesEvery;
            launch.handler = aim.Handler();
            var held = one.held;
            one.held = null;
            Gone++;
            Left--;
            Projectile.Launch(launch, held);
        }

        // Whom it goes for, if nothing is in its way.
        bool Reaches(One one, out ProjectileLaunch launch)
        {
            if (!Target(one, out launch) || Projectile.StartsInWall(Asset.projectile, launch.from)) return false;
            return !Physics.Linecast(launch.from, launch.to, Asset.projectile.stoppedBy, QueryTriggerInteraction.Ignore);
        }

        bool Target(One one, out ProjectileLaunch launch)
        {
            launch = new ProjectileLaunch { asset = Asset.projectile, from = one.held.transform.position };
            return aim.Aim(ref launch);
        }

        void Place() { for (int i = 0; i < ones.Length; i++) if (ones[i] != null && ones[i].held) Place(i, ones[i]); }

        void Place(int index, One one)
        {
            float size = Owner.lossyScale.y;
            Vector3 place = anchor.position + anchor.rotation * (Asset.Place(index) * size) + Vector3.up * (Mathf.Sin(one.age * 2f + one.phase) * Asset.sways);
            one.held.transform.position = place;
            // How far it is on the way from hovering to going.
            float draws = 0f;
            if (Asset.warns > 0f && appeared >= wanted)
            {
                int ahead = 0;
                for (int i = turn; i < turns.Length && turns[i] != index; i++) if (turns[i] < wanted) ahead++;
                draws = Mathf.Clamp01(1f + (clock - (Gone + ahead) * Asset.goesEvery) / Asset.warns);
            }
            Vector3 way = Asset.points == HoverFacing.Outward ? anchor.rotation * (Asset.Place(index) - new Vector3(0f, Asset.height, Asset.ahead)) : anchor.rotation * Vector3.forward;
            if (way.sqrMagnitude < 1e-6f) way = anchor.rotation * Vector3.forward;
            if ((Asset.points == HoverFacing.Target || draws > 0f) && Target(one, out var launch))
            {
                Vector3 to = Asset.projectile.Ahead(launch.from, launch.to, launch.targetVelocity) - place;
                if (to.sqrMagnitude > 1e-6f) way = Asset.points == HoverFacing.Target ? to : Vector3.Slerp(way.normalized, to.normalized, draws * 2f);
            }
            var rotation = Quaternion.LookRotation(way);
            float grown = Asset.growsIn > 0f ? Mathf.SmoothStep(0f, 1f, one.age / Asset.growsIn) * (fades >= 0f ? 1f - fades / Asset.growsIn : 1f) : 1f;
            one.held.Show(place - rotation * Vector3.forward * (Mathf.SmoothStep(0f, 1f, draws) * Asset.drawsBack), rotation, grown);
        }
    }
}

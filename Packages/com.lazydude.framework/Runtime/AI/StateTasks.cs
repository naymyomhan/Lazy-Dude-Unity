using System;
using System.Collections.Generic;
using LazyDude.Abilities;
using LazyDude.Animation;
using LazyDude.Tags;
using UnityEngine;

namespace LazyDude.AI
{
    /// <summary>Waits.</summary>
    [Serializable] public class WaitTask : StateTask
    {
        /// <summary>How long.</summary>
        [Min(0f)] public float seconds = 2f;
        /// <summary>Up to so much shorter or longer, at random.</summary>
        [Min(0f)] public float deviation;

        float left;

        /// <inheritdoc/>
        protected internal override TaskResult OnEnter()
        {
            left = Mathf.Max(0f, seconds + UnityEngine.Random.Range(-deviation, deviation));
            return TaskResult.Running;
        }

        /// <inheritdoc/>
        protected internal override TaskResult OnTick(float dt) => (left -= dt) <= 0f ? TaskResult.Succeeded : TaskResult.Running;
        /// <inheritdoc/>
        public override string Describe() => deviation > 0f ? $"wait {seconds:0.#} ± {deviation:0.#} s" : $"wait {seconds:0.#} s";
    }

    /// <summary>A place to go to. Derive from it for your own and mark the class [Serializable].</summary>
    [Serializable] public abstract class StatePlace
    {
        /// <summary>Finds it; false when there is none now.</summary>
        public abstract bool Find(StateTreeInstance tree, out Vector3 position);
        /// <summary>In words.</summary>
        public virtual string Describe() => StateTreePart.Words(GetType().Name).ToLowerInvariant();
        /// <summary>Adds one sentence per setting that makes no sense.</summary>
        public virtual void Validate(List<string> problems) { }
    }

    /// <summary>Where the target stands.</summary>
    [Serializable] public class TargetPlace : StatePlace
    {
        /// <inheritdoc/>
        public override bool Find(StateTreeInstance tree, out Vector3 position)
        {
            var target = tree.Agent?.Target;
            position = target ? target.position : default;
            return target;
        }
    }

    /// <summary>Where the owner stood when the tree started.</summary>
    [Serializable] public class StartPlace : StatePlace
    {
        /// <inheritdoc/>
        public override bool Find(StateTreeInstance tree, out Vector3 position) { position = tree.StartPosition; return true; }
    }

    /// <summary>The best place of an <see cref="EnvironmentQuery"/> about the target.</summary>
    [Serializable] public class QueryPlace : StatePlace
    {
        /// <summary>The query.</summary>
        public EnvironmentQuery query;

        /// <inheritdoc/>
        public override bool Find(StateTreeInstance tree, out Vector3 position)
        {
            position = default;
            var target = tree.Agent?.Target;
            return query && query.FindBest(tree.Owner.transform, target ? target : null, out position);
        }

        /// <inheritdoc/>
        public override string Describe() => query ? query.name : "?";
        /// <inheritdoc/>
        public override void Validate(List<string> problems) { if (!query) problems.Add("Move: choose the query that finds the place."); }
    }

    /// <summary>Walks to a place.</summary>
    [Serializable] public class MoveTask : StateTask
    {
        /// <summary>Where to.</summary>
        [SerializeReference, SubclassPicker] public StatePlace place = new TargetPlace();
        /// <summary>How much room may be left to it.</summary>
        [Tooltip("How much room may be left between the edge of the body and the place.")]
        [Min(0f)] public float acceptance = 0.5f;
        /// <summary>Asks for the place again and again, because it may move.</summary>
        [Tooltip("Seconds between two looks at where the place is now, for one that moves. 0 asks only once.")]
        [Min(0f)] public float follow = 0.2f;

        float nextLook;

        /// <inheritdoc/>
        protected internal override TaskResult OnEnter()
        {
            if (Agent == null || place == null || !place.Find(Tree, out var position)) return TaskResult.Failed;
            Agent.Mover.MoveTo(position, acceptance);
            nextLook = follow;
            return TaskResult.Running;
        }

        /// <inheritdoc/>
        protected internal override TaskResult OnTick(float dt)
        {
            if (follow > 0f && (nextLook -= dt) <= 0f)
            {
                nextLook = follow;
                if (!place.Find(Tree, out var position)) return TaskResult.Failed;
                Agent.Mover.UpdateGoal(position);
            }
            return Agent.Mover.Status switch { MoveStatus.Moving => TaskResult.Running, MoveStatus.Reached => TaskResult.Succeeded, _ => TaskResult.Failed };
        }

        /// <inheritdoc/>
        protected internal override void OnExit() => Agent?.Mover.Stop();
        /// <inheritdoc/>
        public override string Describe() => $"move to {place?.Describe() ?? "?"}";
        /// <inheritdoc/>
        public override void Validate(List<string> problems) { if (place == null) problems.Add("Move: choose a place."); else place.Validate(problems); }
    }

    /// <summary>Turns to the target, and is done when it looks at it.</summary>
    [Serializable] public class FaceTargetTask : StateTask
    {
        /// <summary>It is done within so many degrees.</summary>
        [Range(0f, 180f)] public float angle = 15f;
        /// <summary>Goes on looking at the target instead of ending.</summary>
        [Tooltip("Goes on looking at the target instead of ending; for a state whose other tasks decide.")]
        public bool keepLooking;

        /// <inheritdoc/>
        protected internal override TaskResult OnEnter() => OnTick(0f);

        /// <inheritdoc/>
        protected internal override TaskResult OnTick(float dt)
        {
            var target = Agent?.Target;
            if (!target) return TaskResult.Failed;
            Agent.LookAt = target.position;
            var body = Owner.transform;
            return !keepLooking && Vector3.Angle(LazyMath.Flat(body.forward), LazyMath.Flat(target.position - body.position)) <= angle ? TaskResult.Succeeded : TaskResult.Running;
        }

        /// <inheritdoc/>
        protected internal override void OnExit() { if (Agent != null) Agent.LookAt = null; }
        /// <inheritdoc/>
        public override string Describe() => keepLooking ? "keep looking at target" : "face target";
    }

    /// <summary>
    /// Goes around the target at a distance and keeps looking at it. It chooses a side when the state begins and stays on it
    /// until a wall or an edge is in the way. Along an edge that leaves its circle it goes on as near to the circle as the
    /// ground allows. It turns back only when there is room to go on the other side, and stands and
    /// looks when there is none. Too near or too far, it goes back to the middle between its two distances, so
    /// it does not cling to the limit it has just crossed. Around a target with a <see cref="CrowdRing"/> it keeps to its place: it
    /// goes there when the others are too close, and turns back before it comes too close to one of them. It never ends the state: put a
    /// <see cref="WaitTask"/> beside it or leave by a transition. Derive from it when the distances come from elsewhere.
    /// </summary>
    [Serializable] public abstract class CircleTask : StateTask
    {
        // So much of the way ahead has to be free, and so much on the other side before it turns back: more, or it would tremble in a narrow place. From so far beside the middle it goes straight to it, and with this share of its speed at least.
        const float LookAhead = 0.75f, TurnRoom = 2f, Correction = 1.5f, LeastCorrection = 0.3f;

        // To keep to the ground it may leave its circle by so many degrees, inwards or outwards, and in such steps it looks for a free way.
        const float MaxDetour = 45f, DetourStep = 15f;

        // So many degrees beside its place in a crowd it goes back there, until it is this near. To turn back, the other side has to be freer by the margin.
        const float LeavesPlace = 8f, ReachesPlace = 1f, TurnMargin = 25f;

        int correcting;   // 1 outwards, -1 inwards, 0 not at all
        bool toPlace;
        Transform known;
        CrowdRing ring;

        /// <summary>1 when it goes to its own right, -1 to its left.</summary>
        public int Side { get; private set; }

        /// <summary>The nearest and the farthest it wants to be, from middle to middle.</summary>
        protected abstract (float min, float max) Distance { get; }

        /// <inheritdoc/>
        protected internal override TaskResult OnEnter()
        {
            Side = UnityEngine.Random.value < 0.5f ? 1 : -1;
            (correcting, toPlace, known) = (0, false, null);
            if (Agent == null) return TaskResult.Failed;
            if (Agent.Target) Agent.LookAt = Agent.Target.position;
            return TaskResult.Running;
        }

        /// <inheritdoc/>
        protected internal override TaskResult OnTick(float dt)
        {
            var target = Agent.Target;
            if (!target) return TaskResult.Failed;
            if (target != known) (known, ring) = (target, target.GetComponentInParent<CrowdRing>());
            Agent.LookAt = target.position;
            Vector3 position = Owner.transform.position, away = LazyMath.Flat(position - target.position);
            var (min, max) = Distance;
            float distance = away.magnitude;
            Vector3 outwards = distance > 0.01f ? away / distance : -Owner.transform.forward;
            float toMiddle = (min + max) * 0.5f - distance;
            if (distance < min) correcting = 1;
            else if (distance > max) correcting = -1;
            else if (toMiddle * correcting <= 0f) correcting = 0;
            float correction = correcting * Mathf.Clamp(Mathf.Abs(toMiddle) / Correction, LeastCorrection, 1f);
            if (FindWay(position, outwards, correction, out var way)) Agent.Mover.Steer(way);
            return TaskResult.Running;
        }

        // The free way on its side that is nearest to the one it wants, and then the same on the other side.
        bool FindWay(Vector3 position, Vector3 outwards, float correction, out Vector3 way)
        {
            float offset = ring ? ring.Offset(Owner) : 0f;
            toPlace = Mathf.Abs(offset) > (toPlace ? ReachesPlace : LeavesPlace);
            if (toPlace) Side = offset > 0f ? -1 : 1;   // its own right is against the clock
            float wanted = Mathf.Atan2(correction, 1f - Mathf.Abs(correction)) * Mathf.Rad2Deg;   // degrees outwards from the circle
            for (int i = 0; i < 2; i++, Side = -Side)
            {
                if (toPlace ? i > 0 : ring && ring.Room(Owner, -Side) < ring.Spacing + (i == 0 ? 0f : TurnMargin)) continue;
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
            // No side is left to go to, but it can still keep its distance.
            way = outwards * Mathf.Sign(correction);
            return ring && correction != 0f && IsOpen(position, way, LookAhead);
        }

        bool IsOpen(Vector3 position, Vector3 direction, float room)
            => PathFollower.IsFree(position, direction, room) && !(ring && ring.IsBlocked(Owner, direction, LookAhead));

        /// <inheritdoc/>
        protected internal override void OnExit() { if (Agent != null) Agent.LookAt = null; }
    }

    /// <summary>Goes around the target at a distance, looks at it and never ends the state.</summary>
    [Serializable] public class CircleTargetTask : CircleTask
    {
        /// <summary>Nearer than this it steps back.</summary>
        [Tooltip("Nearer than this it steps back; from middle to middle.")]
        [Min(0f)] public float minDistance = 3f;
        /// <summary>Farther than this it comes closer.</summary>
        [Tooltip("Farther than this it comes closer; from middle to middle.")]
        [Min(0f)] public float maxDistance = 4f;

        /// <inheritdoc/>
        protected override (float min, float max) Distance => (minDistance, maxDistance);
        /// <inheritdoc/>
        public override string Describe() => $"circle target at {minDistance:0.#} to {maxDistance:0.#} m";
        /// <inheritdoc/>
        public override void Validate(List<string> problems) { if (minDistance > maxDistance) problems.Add("Circle Target: Min Distance must not be larger than Max Distance."); }
    }

    /// <summary>Plays a montage and is done when it ends.</summary>
    [Serializable] public class PlayMontageTask : StateTask, IMoveTask
    {
        /// <summary>The montage.</summary>
        public MontageAsset montage;
        /// <summary>Section where it starts; empty for the first one.</summary>
        [Tooltip("Section where it starts. Empty: the first one.")]
        public string section = "";
        /// <summary>As a move of a moveset: what it does, in one word.</summary>
        [Tooltip("As a move of a Moveset: what it does, in one word.")]
        public MoveKind kind = MoveKind.Other;

        MontagePlayer player;
        MontagePlayback playback;

        MoveKind IMoveTask.Kind => kind;
        bool IMoveTask.IsCommitted => playback is { IsPlaying: true, IsBlendingOut: false };
        string IMoveTask.WhyNot() => null;

        /// <inheritdoc/>
        protected override void OnBound() => player = Owner.GetComponentInChildren<MontagePlayer>();

        /// <inheritdoc/>
        protected internal override TaskResult OnEnter()
        {
            playback = !player ? null : section == "" ? player.Play(montage) : player.Play(montage, section);
            return playback == null ? TaskResult.Failed : TaskResult.Running;
        }

        /// <inheritdoc/>
        protected internal override TaskResult OnTick(float dt)
            => playback.IsPlaying && !playback.IsBlendingOut ? TaskResult.Running : playback.WasInterrupted ? TaskResult.Failed : TaskResult.Succeeded;

        /// <inheritdoc/>
        protected internal override void OnExit()
        {
            if (playback is { IsPlaying: true, IsBlendingOut: false } && player && player.Current == playback) player.Stop();
            playback = null;
        }

        /// <inheritdoc/>
        public override string Describe() => $"play {(montage ? montage.name : "?")}{(section == "" ? "" : ", " + section)}";

        /// <inheritdoc/>
        public override void Validate(List<string> problems)
        {
            if (!montage) problems.Add("Play Montage: choose a montage.");
            else if (section != "" && montage.Section(section) == null) problems.Add($"Play Montage: '{montage.name}' has no section '{section}'.");
        }
    }

    /// <summary>Starts an ability and is done when it ends.</summary>
    [Serializable] public class ActivateAbilityTask : StateTask, IMoveTask
    {
        /// <summary>A tag of the ability; the first one that can start is taken.</summary>
        public GameplayTag ability;
        /// <summary>As a move of a moveset: what it does, in one word.</summary>
        [Tooltip("As a move of a Moveset: what it does, in one word.")]
        public MoveKind kind = MoveKind.Other;

        AbilitySystemComponent abilities;
        AbilitySpec running;
        bool ended, cancelled;

        MoveKind IMoveTask.Kind => kind;
        bool IMoveTask.IsCommitted => running != null && !ended;
        string IMoveTask.WhyNot()
        {
            if (!abilities) return "no abilities";
            foreach (var spec in abilities.Abilities) if (spec.Ability.assetTags.HasTag(ability) && abilities.CanActivate(spec, out _)) return null;
            return "the ability cannot start";
        }

        /// <inheritdoc/>
        protected override void OnBound() => abilities = Owner.GetComponentInParent<AbilitySystemComponent>();

        /// <inheritdoc/>
        protected internal override TaskResult OnEnter()
        {
            (running, ended, cancelled) = (null, false, false);
            if (!abilities) return TaskResult.Failed;
            abilities.AbilityEnded += OnEnded;
            foreach (var spec in abilities.Abilities)
                if (spec.Ability.assetTags.HasTag(ability))
                {
                    running = spec;   // set first: a short ability ends while it is activated
                    if (abilities.TryActivate(spec)) return ended ? Outcome : TaskResult.Running;
                    running = null;
                }
            return TaskResult.Failed;
        }

        void OnEnded(AbilitySpec spec, bool wasCancelled) { if (spec == running) (ended, cancelled) = (true, wasCancelled); }
        TaskResult Outcome => cancelled ? TaskResult.Failed : TaskResult.Succeeded;

        /// <inheritdoc/>
        protected internal override TaskResult OnTick(float dt) => ended ? Outcome : TaskResult.Running;

        /// <inheritdoc/>
        protected internal override void OnExit()
        {
            if (!abilities) return;
            abilities.AbilityEnded -= OnEnded;
            if (running != null && !ended && running.IsActive) running.Ability.Cancel();
            running = null;
        }

        /// <inheritdoc/>
        public override string Describe() => $"ability {ability}";
        /// <inheritdoc/>
        public override void Validate(List<string> problems) { if (!ability.IsValid) problems.Add("Activate Ability: choose the tag of an ability."); }
    }

    /// <summary>Gives the owner gameplay tags for as long as the state runs. It never ends the state.</summary>
    [Serializable] public class GiveTagsTask : StateTask
    {
        /// <summary>The tags.</summary>
        public GameplayTagContainer tags = new GameplayTagContainer();

        GameplayTagCounter counter;

        /// <inheritdoc/>
        protected internal override TaskResult OnEnter()
        {
            counter = Owner.GetComponentInParent<IGameplayTagOwner>()?.Tags;
            counter?.Add(tags);
            return TaskResult.Running;
        }

        /// <inheritdoc/>
        protected internal override void OnExit() { counter?.Remove(tags); counter = null; }
        /// <inheritdoc/>
        public override string Describe() => $"tags {tags}";
        /// <inheritdoc/>
        public override void Validate(List<string> problems) { if (tags.IsEmpty) problems.Add("Give Tags: no tags are chosen."); }
    }

    /// <summary>
    /// Reserves the nearest free <see cref="SmartObject"/>, walks there, turns and does what the object says. Fails when
    /// there is none, so that the next state gets its turn.
    /// </summary>
    [Serializable] public class UseSmartObjectTask : StateTask
    {
        /// <summary>What it wants to do; None for anything.</summary>
        public GameplayTag activity;
        /// <summary>How far away the object may be.</summary>
        [Min(0f)] public float radius = 15f;

        const float Arrived = 0.1f, TurnedWithin = 10f, TurnTime = 2f;
        enum Step { Walk, Turn, Use }

        MontagePlayer player;
        MontagePlayback playback;
        SmartObjectClaim claim;
        Step step;
        float left;

        /// <inheritdoc/>
        protected override void OnBound() => player = Owner.GetComponentInChildren<MontagePlayer>();

        /// <inheritdoc/>
        protected internal override TaskResult OnEnter()
        {
            if (Agent == null) return TaskResult.Failed;
            var path = new UnityEngine.AI.NavMeshPath();
            claim = SmartObject.ClaimNearest(Owner, activity, radius,
                place => PathFollower.CalculatePath(Owner.transform.position, place, path) && path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete);
            if (claim == null) return TaskResult.Failed;
            step = Step.Walk;
            Agent.Mover.MoveTo(claim.Position, Arrived);
            return TaskResult.Running;
        }

        /// <inheritdoc/>
        protected internal override TaskResult OnTick(float dt)
        {
            if (!claim.IsValid) return TaskResult.Failed;
            switch (step)
            {
                case Step.Walk:
                    if (Agent.Mover.Status == MoveStatus.Moving) break;
                    if (Agent.Mover.Status != MoveStatus.Reached) return TaskResult.Failed;
                    (step, left) = (Step.Turn, TurnTime);
                    goto case Step.Turn;
                case Step.Turn:
                    var body = Owner.transform;
                    Agent.LookAt = body.position + LazyMath.YawToDirection(claim.Yaw) * 2f;
                    left -= dt;
                    if (left > 0f && Mathf.Abs(Mathf.DeltaAngle(body.eulerAngles.y, claim.Yaw)) > TurnedWithin) break;
                    Begin();
                    break;
                case Step.Use:
                    left -= dt;
                    if (playback != null && (!playback.IsPlaying || playback.IsBlendingOut)) return playback.WasInterrupted ? TaskResult.Failed : TaskResult.Succeeded;
                    if (left <= 0f) return TaskResult.Succeeded;
                    break;
            }
            return TaskResult.Running;
        }

        void Begin()
        {
            step = Step.Use;
            claim.Use();
            var thing = claim.Object;
            playback = !player || !thing.Montage ? null : thing.Section == "" ? player.Play(thing.Montage) : player.Play(thing.Montage, thing.Section);
            left = thing.RollSeconds();
            if (left <= 0f && playback != null) left = float.PositiveInfinity;
        }

        /// <inheritdoc/>
        protected internal override void OnExit()
        {
            if (claim == null) return;
            if (playback is { IsPlaying: true, IsBlendingOut: false } && player && player.Current == playback) player.Stop();
            Agent.Mover.Stop();
            Agent.LookAt = null;
            claim.Release();
            (claim, playback) = (null, null);
        }

        /// <inheritdoc/>
        public override string Describe() => activity.IsValid ? $"use {activity.ShortName} within {radius:0.#} m" : $"use anything within {radius:0.#} m";
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

namespace LazyDude.Animation
{
    /// <summary>What one character does in a <see cref="PairedAnimation"/>.</summary>
    [Serializable] public class PairedRole
    {
        /// <summary>Who it is, for example Attacker.</summary>
        public string name = "Role";
        /// <summary>What it plays.</summary>
        public MontageAsset montage;
        /// <summary>Section of the montage to start with; empty for the first one.</summary>
        [Tooltip("Section of the montage to start with. Empty: the first one.")]
        public string section = "";
        /// <summary>Where it stands at the start, seen from the middle of the scene.</summary>
        [Tooltip("Where it stands at the start, seen from the middle of the scene.")]
        public Vector3 position;
        /// <summary>Where it looks at the start, in degrees.</summary>
        [Range(-180f, 180f)] public float yaw;

        /// <summary>Its place at the start, in the scene.</summary>
        public Pose Place => new Pose(position, Quaternion.Euler(0f, yaw, 0f));
        /// <summary>The section that it starts with, or null.</summary>
        public MontageSection FirstSection => !montage || montage.sections.Length == 0 ? null : string.IsNullOrEmpty(section) ? montage.sections[0] : montage.Section(section);
    }

    /// <summary>
    /// A scene for several characters that touch each other: a backstab, a grab, a handshake. Every role has its montage
    /// and its place. While it plays, the characters follow the way of their clips exactly and stay in step, also when one
    /// of them is slowed down. The way of a clip grows with the scale of its character, the places at the start do not.
    /// </summary>
    [CreateAssetMenu(menuName = "LazyDude/Paired Animation")]
    public class PairedAnimation : ScriptableObject, IValidated
    {
        /// <summary>The characters.</summary>
        public List<PairedRole> roles = new List<PairedRole> { new PairedRole { name = "Attacker", position = Vector3.back }, new PairedRole { name = "Victim" } };
        /// <summary>Number of the role that stays where it is; the others come to it.</summary>
        [Tooltip("The role that stays where it is when the scene starts. The others come to it.")]
        [Min(0)] public int anchor = 1;
        /// <summary>Seconds in which the others slide to their place while the scene already plays.</summary>
        [Tooltip("Seconds in which the others slide to their place, while the scene already plays.")]
        [Min(0f)] public float alignTime = 0.15f;
        /// <summary>How far from its place somebody may stand for the scene to start.</summary>
        [Tooltip("How far from its place somebody may stand for the scene to start.")]
        [Min(0f)] public float maxDistance = 1.5f;
        /// <summary>How far somebody may look past its direction for the scene to start.</summary>
        [Tooltip("How many degrees somebody may look past its direction for the scene to start.")]
        [Range(0f, 180f)] public float maxAngle = 60f;
        /// <summary>The clips also set the height, for example when somebody is lifted.</summary>
        [Tooltip("The clips also set the height, for example when somebody is lifted. Off: everybody stays on the ground.")]
        public bool height;

        /// <summary>The middle of the scene, when the anchor stands here.</summary>
        public Pose SceneFor(Pose anchorActor)
        {
            var place = roles[anchor].Place;
            var rotation = Quaternion.Euler(0f, anchorActor.rotation.eulerAngles.y - roles[anchor].yaw, 0f);
            return new Pose(anchorActor.position - rotation * place.position, rotation);
        }

        /// <summary>Where a role starts, when the anchor stands here.</summary>
        public Pose PlaceOf(int role, Pose anchorActor) => roles[role].Place.GetTransformedBy(SceneFor(anchorActor));

        /// <summary>Everybody stands close enough to its place and looks in about the right direction.</summary>
        /// <param name="actors">One character per role, in order.</param>
        public bool CanPlay(params MontagePlayer[] actors)
        {
            if (actors.Length != roles.Count || anchor >= roles.Count) return false;
            foreach (var actor in actors) if (!actor || !actor.isActiveAndEnabled) return false;
            var fixedPlace = PairedPlayback.MoverOf(actors[anchor]).WorldPose();
            for (int i = 0; i < roles.Count; i++)
            {
                Pose now = PairedPlayback.MoverOf(actors[i]).WorldPose(), place = PlaceOf(i, fixedPlace);
                if (Vector3.Distance(now.position, place.position) > maxDistance) return false;
                if (Mathf.Abs(Mathf.DeltaAngle(now.rotation.eulerAngles.y, place.rotation.eulerAngles.y)) > maxAngle) return false;
            }
            return true;
        }

        /// <summary>Starts the scene, wherever everybody stands; ask <see cref="CanPlay"/> before.</summary>
        /// <param name="actors">One character per role, in order.</param>
        /// <returns>The run, or null when a montage is missing.</returns>
        public PairedPlayback Play(params MontagePlayer[] actors) => PairedPlayback.Start(this, actors);

        /// <inheritdoc/>
        public void Validate(List<string> problems)
        {
            if (roles.Count < 2) problems.Add("It needs at least two roles.");
            if (anchor >= roles.Count) problems.Add("Anchor: there is no role with this number.");
            foreach (var role in roles)
                if (!role.montage) problems.Add($"{role.name}: choose a montage.");
                else if (role.FirstSection == null) problems.Add($"{role.name}: '{role.montage.name}' has no section '{role.section}'.");
                else if (!role.montage.IsFullBody) problems.Add($"{role.name}: '{role.montage.name}' has a mask. Only montages of the whole body can move a character.");
        }
    }

    /// <summary>One run of a <see cref="PairedAnimation"/>.</summary>
    public class PairedPlayback
    {
        class Actor
        {
            public MontagePlayer player;
            public MotionWarping warping;
            public MontagePlayback playback;
            public ActorClock clock;
            public Pose path;
            public Vector3 aside;
            public float asideYaw, lived;
            public bool stepped, done;
        }

        readonly List<Actor> actors = new List<Actor>();
        readonly List<(Collider, Collider)> ignored = new List<(Collider, Collider)>();
        float total;

        PairedPlayback(PairedAnimation scene) => Scene = scene;

        /// <summary>The scene.</summary>
        public PairedAnimation Scene { get; }
        /// <summary>Seconds that the scene has played.</summary>
        public float Time => total;
        /// <summary>Somebody still plays.</summary>
        public bool IsPlaying { get; private set; } = true;
        /// <summary>The scene is over; true when it was cut short.</summary>
        public event Action<bool> Ended;

        /// <summary>The montage of a role.</summary>
        public MontagePlayback PlaybackOf(int role) => actors[role].playback;

        internal static Transform MoverOf(MontagePlayer player) => player.GetComponentInParent<IRootMotionReceiver>()?.transform ?? player.transform;

        internal static PairedPlayback Start(PairedAnimation scene, MontagePlayer[] players)
        {
            if (players.Length != scene.roles.Count) throw new ArgumentException($"{scene.name} has {scene.roles.Count} roles, but {players.Length} characters were given.");
            for (int i = 0; i < players.Length; i++) if (scene.roles[i].FirstSection == null) { Debug.LogError($"{scene.name}: the role {scene.roles[i].name} has nothing to play.", scene); return null; }
            var run = new PairedPlayback(scene);
            var fixedPlace = MoverOf(players[scene.anchor]).WorldPose();
            for (int i = 0; i < players.Length; i++)
            {
                Pose now = MoverOf(players[i]).WorldPose(), place = scene.PlaceOf(i, fixedPlace);
                run.actors.Add(new Actor
                {
                    player = players[i], warping = players[i].AnimatedRoot.GetComponent<MotionWarping>(), clock = ActorClock.Of(players[i]), path = place,
                    aside = now.position - place.position, asideYaw = Mathf.DeltaAngle(place.rotation.eulerAngles.y, now.rotation.eulerAngles.y),
                });
            }
            run.IgnoreCollisions();
            for (int i = 0; i < players.Length; i++)
            {
                var actor = run.actors[i];
                actor.playback = players[i].Play(scene.roles[i].montage, scene.roles[i].FirstSection.name);
                actor.playback.step = dt => run.Step(actor, dt);
                actor.playback.BlendingOut += interrupted => run.Finish(actor, interrupted);
                if (actor.warping) actor.warping.Follow(spans => run.Advance(actor, spans), scene.height);
            }
            return run;
        }

        /// <summary>Ends the scene for everybody.</summary>
        public void Stop()
        {
            foreach (var actor in actors) if (!actor.done) actor.player.Stop(actor.playback.Montage, actor.playback.Montage.blendOut);
        }

        // The slowest one leads. Whoever ticks first in a frame moves the scene on, the others catch up with it, so all
        // of them are at the same moment, in whatever order they tick.
        float Step(Actor actor, float dt)
        {
            if (actor.lived >= total)
            {
                float own = ScaleOf(actor), slowest = own;
                foreach (var other in actors) if (!other.done) slowest = Mathf.Min(slowest, ScaleOf(other));
                total += own > 0f ? dt * slowest / own : 0f;
            }
            float step = total - actor.lived;
            actor.lived = total;
            actor.stepped = true;
            return step;
        }

        static float ScaleOf(Actor actor) => actor.clock ? actor.clock.Scale : 1f;

        // Where the character belongs now: on the way of its clip, plus what is left of the way to its place.
        Pose Advance(Actor actor, IReadOnlyList<MontageSpan> spans)
        {
            // The Animator asks every frame, also while the clock of the character stands still and its montage is not moved on:
            // the way of a step counts once.
            bool stepped = actor.stepped;
            actor.stepped = false;
            foreach (var span in spans)
            {
                if (!stepped || span.Clip == null) continue;
                span.Clip.RootDelta(span.From, span.To, out var step, out float turn);
                actor.path = new Pose(actor.path.position + actor.path.rotation * step * (actor.warping ? actor.warping.Size : 1f), actor.path.rotation * Quaternion.Euler(0f, turn, 0f));
            }
            float left = Scene.alignTime > 0f ? 1f - Mathf.SmoothStep(0f, 1f, actor.lived / Scene.alignTime) : 0f;
            var pose = new Pose(actor.path.position + actor.aside * left, actor.path.rotation * Quaternion.Euler(0f, actor.asideYaw * left, 0f));
            // A montage that holds its last pose never blends out, but it is over.
            var playback = actor.playback;
            if (playback.Montage.holdAtEnd && playback.Time >= playback.Section.end && string.IsNullOrEmpty(playback.nextOverride ?? playback.Section.next)) Finish(actor, false);
            return pose;
        }

        void Finish(Actor actor, bool interrupted)
        {
            if (actor.done) return;
            actor.done = true;
            actor.playback.step = null;
            if (actor.warping) actor.warping.Follow(null, false);
            if (interrupted) foreach (var other in actors) if (!other.done) other.player.Stop(other.playback.Montage, other.playback.Montage.blendOut);
            foreach (var other in actors) if (!other.done) return;
            if (!IsPlaying) return;
            IsPlaying = false;
            foreach (var (a, b) in ignored) if (a && b) Physics.IgnoreCollision(a, b, false);
            Ended?.Invoke(interrupted);
        }

        // They stand closer to each other than their colliders allow.
        void IgnoreCollisions()
        {
            for (int i = 0; i < actors.Count; i++)
            for (int j = i + 1; j < actors.Count; j++)
                foreach (var a in MoverOf(actors[i].player).GetComponentsInChildren<Collider>())
                foreach (var b in MoverOf(actors[j].player).GetComponentsInChildren<Collider>())
                {
                    if (Physics.GetIgnoreCollision(a, b)) continue;
                    Physics.IgnoreCollision(a, b);
                    ignored.Add((a, b));
                }
        }
    }
}

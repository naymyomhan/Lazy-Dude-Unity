using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace LazyDude.Animation.EditorTools
{
    /// <summary>All characters of a <see cref="PairedAnimation"/> at one moment. The places where they start can be dragged.</summary>
    class PairedPreview : PreviewStage
    {
        const float DiscRadius = 0.3f;
        static readonly Color[] Colors = { new Color(0.95f, 0.55f, 0.35f), new Color(0.45f, 0.75f, 1f), new Color(0.6f, 0.9f, 0.5f), new Color(0.9f, 0.6f, 0.95f) };

        class Actor
        {
            public PairedRole role;
            public GameObject body;
            public Animator animator;
            public PlayableGraph graph;
            public AnimationPlayableOutput output;
            public AnimationClipPlayable playable;
            public AnimationDatabase database;
            public Pose now;
        }

        readonly PairedAnimation scene;
        readonly List<Actor> actors = new List<Actor>();
        int dragged = -1;
        float time;

        /// <summary>A place was dragged.</summary>
        public event Action<int, Vector3> Moved;

        public PairedPreview(PairedAnimation scene) : base(90f, 5f)
        {
            this.scene = scene;
            style.height = 300f;
            Overlay = DrawPlaces;
            CanGrab = mouse => PlaceAt(mouse) >= 0;
            Grab = mouse => dragged = PlaceAt(mouse);
            Drag = mouse => { if (OnPlane(mouse, scene.roles[dragged].position.y, out var place) && place.sqrMagnitude < 100f) Moved?.Invoke(dragged, place); };
            LooksAt = () => (actors.Count == 0 ? Vector3.zero : actors.Aggregate(Vector3.zero, (sum, a) => sum + a.now.position) / actors.Count) + Vector3.up * 0.9f;
        }

        public static Color ColorOf(int role) => Colors[role % Colors.Length];

        /// <summary>Seconds until everybody is done.</summary>
        public float Length => scene.roles.Max(r => Sections(r).Sum(s => s.Length / s.rate));

        /// <summary>The sections that a role plays one after the other.</summary>
        public static IEnumerable<MontageSection> Sections(PairedRole role)
        {
            var seen = new HashSet<MontageSection>();
            for (var section = role.FirstSection; section != null && seen.Add(section); section = string.IsNullOrEmpty(section.next) ? null : role.montage.Section(section.next)) yield return section;
        }

        /// <summary>Puts the characters on the stage; call it when a montage has changed.</summary>
        public void Rebuild()
        {
            Dispose();
            foreach (var role in scene.roles)
            {
                if (role.FirstSection == null) continue;
                var prefab = role.montage.previewCharacter ? role.montage.previewCharacter : MontageChecks.Users(role.montage).FirstOrDefault();
                var database = MontageChecks.DatabaseOf(role.montage, prefab);
                if (!prefab && database) prefab = database.import.character;
                if (!prefab) continue;
                var actor = new Actor { role = role, body = Add(prefab), database = database };
                actor.animator = actor.body.GetComponentInChildren<Animator>();
                actor.animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                actor.graph = PlayableGraph.Create("PairedPreview");
                actor.graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                actor.output = AnimationPlayableOutput.Create(actor.graph, "Pose", actor.animator);
                actors.Add(actor);
            }
            Show(time);
        }

        /// <summary>Shows a moment of the scene.</summary>
        public void Show(float moment)
        {
            time = moment;
            foreach (var actor in actors)
            {
                var path = actor.role.Place;
                float left = moment;
                foreach (var section in Sections(actor.role).ToArray())
                {
                    bool last = left <= section.Length / section.rate || section == Sections(actor.role).Last();
                    float at = Mathf.Clamp(section.start + left * section.rate, section.start, section.end);
                    var info = actor.database ? actor.database.Find(section.clip) : null;
                    if (info != null)
                    {
                        info.RootDelta(section.start, at, out var step, out float turn);
                        path = new Pose(path.position + path.rotation * step, path.rotation * Quaternion.Euler(0f, turn, 0f));
                    }
                    left -= section.Length / section.rate;
                    if (!last) continue;
                    ShowClip(actor, section.clip, at);
                    break;
                }
                actor.now = path;
                actor.body.transform.SetPositionAndRotation(path.position, path.rotation);
                actor.animator.transform.SetPositionAndRotation(path.position, path.rotation);
            }
            Refresh();
        }

        static void ShowClip(Actor actor, AnimationClip clip, float at)
        {
            if (!actor.playable.IsValid() || actor.playable.GetAnimationClip() != clip)
            {
                if (actor.playable.IsValid()) actor.playable.Destroy();
                actor.playable = AnimationClipPlayable.Create(actor.graph, clip);
                actor.playable.SetApplyFootIK(false);
                actor.output.SetSourcePlayable(actor.playable);
            }
            // Setting the time twice leaves no time step, so nothing is extracted as movement.
            actor.playable.SetTime(at);
            actor.playable.SetTime(at);
            actor.graph.Evaluate(0f);
        }

        void DrawPlaces()
        {
            for (int i = 0; i < scene.roles.Count; i++)
            {
                var place = scene.roles[i].Place;
                Handles.color = ColorOf(i);
                Handles.DrawWireDisc(place.position, Vector3.up, DiscRadius, i == dragged ? 4f : 2.5f);
                Handles.DrawAAPolyLine(4f, place.position, place.position + place.rotation * Vector3.forward * DiscRadius * 1.8f);
            }
        }

        int PlaceAt(Vector2 mouse)
        {
            if (!IsOpen) return -1;
            for (int i = 0; i < scene.roles.Count; i++)
                if (OnPlane(mouse, scene.roles[i].position.y, out var point) && Vector3.Distance(point, scene.roles[i].position) < DiscRadius * 1.2f) return i;
            return -1;
        }

        public override void Dispose()
        {
            foreach (var actor in actors)
            {
                if (actor.graph.IsValid()) actor.graph.Destroy();
                if (actor.body) UnityEngine.Object.DestroyImmediate(actor.body);
            }
            actors.Clear();
            base.Dispose();
        }
    }
}

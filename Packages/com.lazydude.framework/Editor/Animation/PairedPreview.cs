using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace LazyDude.Animation.EditorTools
{
    /// <summary>All characters of a <see cref="PairedAnimation"/> at one moment. The places where they start can be dragged.</summary>
    class PairedPreview : PreviewStage
    {
        const float DiscRadius = 0.3f;
        static readonly Color[] Colors = { new Color(0.95f, 0.55f, 0.35f), new Color(0.45f, 0.75f, 1f), new Color(0.6f, 0.9f, 0.5f), new Color(0.9f, 0.6f, 0.95f) };

        readonly PairedAnimation scene;
        readonly List<PairedActor> actors = new List<PairedActor>();   // one per role; null without a character
        readonly Dictionary<PairedRole, Pose> now = new Dictionary<PairedRole, Pose>();
        Dictionary<PairedContact, HeldLine> held = new Dictionary<PairedContact, HeldLine>();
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
            LooksAt = () => (now.Count == 0 ? Vector3.zero : now.Values.Aggregate(Vector3.zero, (sum, pose) => sum + pose.position) / now.Count) + Vector3.up * 0.9f;
        }

        public static Color ColorOf(int role) => Colors[role % Colors.Length];

        /// <summary>Seconds until everybody is done.</summary>
        public float Length => scene.roles.Max(r => PairedActor.Sections(r).Sum(s => s.Length / s.rate));

        /// <summary>How big the one is that stays in place, to see what the contacts make of it.</summary>
        public float AnchorSize { get; set; } = 1f;

        float SizeOf(int role) => role == scene.anchor ? AnchorSize : 1f;

        Pose PlaceOf(int role) => scene.PlaceIn(role, SizeOf, c => held.TryGetValue(c, out var line) ? line : (HeldLine?)null);

        /// <summary>The contacts say where it stands, so it cannot be dragged.</summary>
        public static bool IsPlaced(PairedAnimation scene, int role) => role != scene.anchor && scene.contacts.Exists(c => c.IsRecorded && (c.role == role && c.other == scene.anchor || c.other == role && c.role == scene.anchor));

        /// <summary>How a contact fits, in words.</summary>
        public string Describe(PairedContact contact, out bool isBad) => ContactChecks.Describe(scene, contact, held, SizeOf, out isBad);

        /// <summary>Puts the characters on the stage; call it when a montage has changed.</summary>
        public void Rebuild()
        {
            Dispose();
            foreach (var role in scene.roles) actors.Add(PairedActor.Make(role, Add, true));
            ReadHeld();
            Show(time);
        }

        /// <summary>Asks again what the hands hold; call it when a contact has changed.</summary>
        public void ReadHeld()
        {
            held = scene.contacts.Where(c => c.role < actors.Count && actors[c.role] is { } who && who.Animator.isHuman).ToDictionary(c => c, c =>
            {
                actors[c.role].Show(0f, Pose.identity);
                return actors[c.role].Held(c.limb);
            });
        }

        /// <summary>Shows a moment of the scene.</summary>
        public void Show(float moment)
        {
            time = moment;
            now.Clear();
            for (int i = 0; i < actors.Count; i++) if (actors[i] != null) now[actors[i].Role] = actors[i].Show(moment, PlaceOf(i), SizeOf(i));
            Refresh();
        }

        void DrawPlaces()
        {
            for (int i = 0; i < scene.roles.Count; i++)
            {
                var place = PlaceOf(i);
                Handles.color = ColorOf(i);
                Handles.DrawWireDisc(place.position, Vector3.up, DiscRadius, i == dragged ? 4f : 2.5f);
                Handles.DrawAAPolyLine(4f, place.position, place.position + place.rotation * Vector3.forward * DiscRadius * 1.8f);
            }
            foreach (var contact in scene.contacts) DrawContact(contact);
        }

        // The place on the body, and what the hand brings there: as the clip has it, and as the hand will hold it.
        void DrawContact(PairedContact contact)
        {
            if (!held.TryGetValue(contact, out var line) || contact.other >= actors.Count || actors[contact.other]?.Place(contact.bone) is not { } bone) return;
            float size = SizeOf(contact.other), own = SizeOf(contact.role);
            Vector3 point = bone.position + bone.rotation * contact.offset * size, slide = bone.rotation * Vector3.up * (contact.slack * size);
            Handles.color = Color.yellow;
            Handles.DrawAAPolyLine(3f, point - slide, point + slide);
            Handles.DrawWireDisc(point, Vector3.up, 0.03f, 3f);
            bool touches = scene.WindowsOf(contact).Any(w => time >= w.played.TimeOf(w.window.time) + w.window.blendIn && time <= w.played.TimeOf(w.window.End));
            line = line.On(actors[contact.role].Wrist(contact.limb));
            Handles.color = new Color(1f, 1f, 1f, 0.5f);
            Handles.DrawAAPolyLine(2f, line.at, line.at + line.way);
            if (!touches) return;
            line.Reach(point, slide, contact.Nearest, contact.maxShift * own, contact.maxTurn, out var shift, out var turn);
            line = new HeldLine { at = line.at + shift, way = turn * line.way };
            Handles.color = line.Miss(point, slide, contact.Nearest).magnitude < 0.03f ? Color.green : Color.red;
            Handles.DrawAAPolyLine(4f, line.at, line.at + line.way);
        }

        int PlaceAt(Vector2 mouse)
        {
            if (!IsOpen) return -1;
            for (int i = 0; i < scene.roles.Count; i++)
                if (!IsPlaced(scene, i) && OnPlane(mouse, scene.roles[i].position.y, out var point) && Vector3.Distance(point, scene.roles[i].position) < DiscRadius * 1.2f) return i;
            return -1;
        }

        public override void Dispose()
        {
            foreach (var actor in actors) actor?.Dispose();
            actors.Clear();
            now.Clear();
            base.Dispose();
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.UIElements;

namespace LazyDude.Animation.EditorTools
{
    /// <summary>
    /// Shows a character playing a clip, with its root motion, outside the scene. Drag to orbit, middle-drag to pan,
    /// scroll to zoom.
    /// </summary>
    public class ClipPreview : PreviewStage, IDisposable
    {
        const float SamplesPerSecond = 240f;   // a fast swing turns a lot in one frame
        const float TargetRadius = 0.35f, FastestRate = 60f;
        static readonly Color WayColor = new Color(0.75f, 0.75f, 0.8f, 0.8f), WarpColor = new Color(0.66f, 0.5f, 1f, 1f), TraceColor = new Color(0.95f, 0.3f, 0.25f, 0.9f), CapsuleColor = new Color(1f, 0.85f, 0.35f, 0.8f);

        PlayableGraph graph;
        AnimationPlayableOutput output;
        AnimationClipPlayable playable;
        GameObject character, weapon;
        Animator animator;
        ClipInfo info;
        bool showPaths = true;
        readonly List<Vector3[]> bladePaths = new List<Vector3[]>();
        GameObject weaponPrefab, prefabToRestore;
        string socket;
        ISweepNotify[] sweeps = Array.Empty<ISweepNotify>();
        float time;
        readonly Dictionary<string, WarpTarget> warpTargets = new Dictionary<string, WarpTarget>();
        IReadOnlyList<PlayedSection> run;
        Func<AnimationClip, ClipInfo> find;
        List<(float time, Pose stands)> ownWay, bentWay;
        int part = -1;
        float runTime;
        string draggedTarget;
        bool showWarp;

        readonly Toggle pathToggle, warpToggle;

        /// <summary>A warp target was moved in the picture.</summary>
        public event Action WarpTargetMoved;

        /// <summary>The character that is shown.</summary>
        public GameObject Prefab { get; private set; }

        /// <summary>Where the character stands at a moment of the clip, when that is not a matter of this clip alone. None: it begins at its place and goes as the clip does.</summary>
        internal Func<float, Pose> Stands { get; set; }

        /// <summary>An empty picture.</summary>
        /// <param name="distance">Metres from the camera to the character.</param>
        public ClipPreview(float distance = 4f) : base(distance: distance)
        {
            pathToggle = new Toggle { text = "Sweep Path", value = showPaths };
            pathToggle.RegisterValueChangedCallback(e => { showPaths = e.newValue; Refresh(); });
            warpToggle = new Toggle { text = "Warp to Target", value = showWarp, tooltip = "Plays it with a target for its Motion Warping windows. Drag the target over the ground." };
            warpToggle.RegisterValueChangedCallback(e => ShowWarp(e.newValue));
            warpToggle.style.display = DisplayStyle.None;
            Bar.Insert(0, warpToggle);
            Bar.Insert(1, pathToggle);
            LooksAt = () => animator.transform.position + Vector3.up * 0.95f;
            Overlay = DrawPaths;
            CanGrab = mouse => TargetAt(mouse) != null;
            Grab = mouse => draggedTarget = TargetAt(mouse);
            Drag = DragTarget;
            RegisterCallback<AttachToPanelEvent>(_ => EditorApplication.playModeStateChanged += OnPlayModeChanged);
            RegisterCallback<DetachFromPanelEvent>(_ => EditorApplication.playModeStateChanged -= OnPlayModeChanged);
        }

        // Unity counts a graph made during Play Mode as part of the game, so it may not outlive it.
        void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingPlayMode)
            {
                prefabToRestore = Prefab;
                Dispose();
            }
            if (change != PlayModeStateChange.EnteredEditMode || !prefabToRestore) return;
            SetCharacter(prefabToRestore, weaponPrefab, socket);
            prefabToRestore = null;
            if (run != null) { ShowRun(run, find); PoseRun(runTime); return; }
            SetClip(info);
            ShowSweeps(sweeps);
            Pose(time);
        }

        /// <summary>Shows a character, holding an item.</summary>
        public void SetCharacter(GameObject prefab, GameObject item = null, string itemSocket = "")
        {
            if (prefab == Prefab && item == weaponPrefab && itemSocket == socket && IsOpen) return;
            Dispose();
            Prefab = prefab;
            weaponPrefab = item;
            socket = itemSocket;
            if (!prefab) return;

            character = Add(prefab);
            character.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            animator = character.GetComponentInChildren<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.applyRootMotion = true;
            var hand = Find(socket);
            if (weaponPrefab && hand)
            {
                weapon = Add(weaponPrefab);
                weapon.transform.SetParent(hand, false);
                weapon.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            }

            graph = PlayableGraph.Create("ClipPreview");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            output = AnimationPlayableOutput.Create(graph, "Pose", animator);
        }

        /// <summary>Shows a clip of the database.</summary>
        public void SetClip(ClipInfo clip)
        {
            if (run != null) Stands = null;
            (run, ownWay, bentWay, part) = (null, null, null, -1);
            warpToggle.style.display = DisplayStyle.None;
            bladePaths.Clear();
            Play(clip);
        }

        void Play(ClipInfo clip)
        {
            info = clip;
            if (!graph.IsValid()) return;
            if (playable.IsValid()) playable.Destroy();
            if (clip == null || !clip.clip) return;
            playable = ClipPose.Create(graph, clip.clip);
            output.SetSourcePlayable(playable);
        }

        /// <summary>Shows sections that follow each other as one movement: the character goes on where the one before left it. Their Motion Warping windows can be tried out.</summary>
        /// <param name="played">The sections; see <see cref="MontageAsset.PlayedFrom"/>.</param>
        /// <param name="find">What is known of a clip.</param>
        public void ShowRun(IReadOnlyList<PlayedSection> played, Func<AnimationClip, ClipInfo> find)
        {
            SetClip(null);
            sweeps = Array.Empty<ISweepNotify>();
            pathToggle.style.display = played.Any(p => SweepsOf(p).Length > 0) ? DisplayStyle.Flex : DisplayStyle.None;
            if (played.Count == 0) return;
            (run, this.find) = (played, find);
            ownWay = MontagePicture.Walk(run, find, new Dictionary<string, WarpTarget>(), false);
            bool warps = Warps().Any();
            warpToggle.style.display = warps ? DisplayStyle.Flex : DisplayStyle.None;
            if (warps && showWarp)
            {
                foreach (var (at, window) in Warps())
                    if (!string.IsNullOrEmpty(window.target) && !warpTargets.ContainsKey(window.target)) warpTargets[window.target] = FirstTarget(at, window);
                bentWay = MontagePicture.Walk(run, find, warpTargets, false);
            }
            for (int i = 0; i < run.Count; i++)
            {
                if (SweepsOf(run[i]).Length == 0) continue;
                Enter(i);
                AddPaths();
            }
            part = -1;
        }

        /// <summary>Shows a moment of the run.</summary>
        /// <param name="time">Seconds after its start.</param>
        public void PoseRun(float time)
        {
            runTime = time;
            if (run == null) return;
            int now = 0;
            while (now + 1 < run.Count && run[now + 1].Begins <= time) now++;
            if (now != part) Enter(now);
            Pose(Mathf.Clamp(run[now].ClipTimeAt(time), run[now].Section.start, run[now].Section.end));
        }

        void Enter(int index)
        {
            var (entered, way) = (run[index], bentWay ?? ownWay);
            part = index;
            Play(find(entered.Section.clip));
            sweeps = SweepsOf(entered);
            Stands = moment => MontagePicture.StandsAt(way, entered.TimeOf(moment));
        }

        static ISweepNotify[] SweepsOf(PlayedSection played) => played.Section.notifies.OfType<ISweepNotify>().Where(s => s is AnimNotifyState).ToArray();
        IEnumerable<(PlayedSection part, MotionWarpWindow window)> Warps() => run.SelectMany(p => p.Section.notifies.OfType<MotionWarpWindow>().Select(w => (p, w)));

        // A little farther than the clips go by themselves, so there is something to see.
        WarpTarget FirstTarget(PlayedSection at, MotionWarpWindow window)
        {
            var stands = MontagePicture.StandsAt(ownWay, at.TimeOf(window.End));
            float yaw = stands.rotation.eulerAngles.y + 20f;
            return new WarpTarget { position = LazyMath.Flat(stands.position) + LazyMath.YawToDirection(yaw), rotation = Quaternion.Euler(0f, yaw, 0f) };
        }

        /// <summary>Whether the run plays with targets for its Motion Warping windows.</summary>
        public bool WarpShown => showWarp;

        /// <summary>Turns the targets on or off.</summary>
        public void ShowWarp(bool on)
        {
            showWarp = on;
            warpToggle.SetValueWithoutNotify(on);
            RefreshWarp();
            WarpTargetMoved?.Invoke();
        }

        /// <summary>Target of a Motion Warping window in the picture, seen from the start of the run.</summary>
        public bool TryGetWarpTarget(string name, out WarpTarget target) => warpTargets.TryGetValue(name ?? "", out target);

        /// <summary>Moves a target of the picture.</summary>
        public void SetWarpTarget(string name, Vector3 position, float yaw)
        {
            warpTargets[name] = new WarpTarget { position = position, rotation = Quaternion.Euler(0f, yaw, 0f) };
            RefreshWarp();
        }

        void RefreshWarp()
        {
            if (run == null) return;
            float shown = runTime;
            ShowRun(run, find);
            PoseRun(shown);
        }

        /// <summary>Draws where the edges of these windows go, and how thick each is at the moment that is shown.</summary>
        public void ShowSweeps(IEnumerable<ISweepNotify> windows)
        {
            bladePaths.Clear();
            sweeps = windows.Where(w => w is AnimNotifyState).ToArray();
            pathToggle.style.display = sweeps.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            AddPaths();
        }

        void AddPaths()
        {
            if (!playable.IsValid()) return;
            foreach (var sweep in sweeps)
            {
                Transform start = Find(sweep.Edge.start), end = Find(sweep.Edge.end);
                if (!start || !end) continue;
                float from = ((AnimNotifyState)sweep).time, to = ((AnimNotifyState)sweep).End;
                int count = Mathf.Max(2, Mathf.CeilToInt((to - from) * SamplesPerSecond) + 1);
                var path = new Vector3[count * 2];
                for (int i = 0; i < count; i++)
                {
                    Pose(Mathf.Lerp(from, to, i / (count - 1f)));
                    path[2 * i] = start.position;
                    path[2 * i + 1] = end.position;
                }
                bladePaths.Add(path);
            }
        }

        /// <summary>Shows a moment of the clip.</summary>
        public void Pose(float time)
        {
            this.time = time;
            if (!playable.IsValid()) return;
            // Setting the time twice leaves no time step, so nothing is extracted as movement.
            playable.SetTime(time);
            playable.SetTime(time);
            graph.Evaluate(0f);
            var root = RootAt(time);
            animator.transform.SetPositionAndRotation(root.position, root.rotation);
            Refresh();
        }

        Pose RootAt(float moment)
        {
            if (Stands != null) return Stands(moment);
            info.RootDelta(0f, moment, out var position, out float yaw);
            return new Pose(position, Quaternion.Euler(0f, yaw, 0f));
        }

        /// <summary>When something of the character or of what it holds moves fastest in a clip: the moment at which it strikes.</summary>
        /// <param name="clip">The clip, all of it.</param>
        /// <param name="name">Name of the object or of the bone, as <see cref="ISweepNotify.Edge"/> has it.</param>
        /// <returns>Seconds of the clip; null when there is nothing with that name, or when it does not move.</returns>
        internal float? Fastest(ClipInfo clip, string name)
        {
            float best = 0f;
            int at = 0;
            Along(clip, name, 0f, clip.length, places =>
            {
                var speeds = new float[places.Length - 1];
                for (int i = 0; i < speeds.Length; i++) speeds[i] = (places[i + 1].position - places[i].position).magnitude;
                for (int i = 0; i < speeds.Length; i++)
                {
                    float around = speeds[Mathf.Max(0, i - 1)] + speeds[i] + speeds[Mathf.Min(speeds.Length - 1, i + 1)];   // one frame alone may be a fault of the clip
                    if (around > best) (best, at) = (around, i);
                }
            });
            return best > 1e-3f ? at / FastestRate : null;
        }

        /// <summary>Metres that something of the character reaches ahead of the place where it stands then, at most within a stretch of a clip; 0 when there is no such thing.</summary>
        internal float Ahead(ClipInfo clip, string name, float from, float to)
        {
            float most = 0f;
            Along(clip, name, from, to, places => most = Mathf.Max(0f, places.Max(p => p.position.z)), true);
            return most;
        }

        // Goes through a clip without a trace in the picture.
        void Along(ClipInfo clip, string name, float from, float to, Action<Pose[]> places, bool fromItsPlace = false)
        {
            if (Find(name) is not { } thing || !thing) return;
            var (shownClip, shownRun, shownSweeps, shownTime, shownRunTime, stands) = (info, run, sweeps, time, runTime, Stands);
            Stands = null;
            SetClip(clip);
            int count = Mathf.Max(2, Mathf.CeilToInt((to - from) * FastestRate) + 1);
            var found = new Pose[count];
            for (int i = 0; i < count; i++)
            {
                Pose(Mathf.Min(from + i / FastestRate, to));
                found[i] = fromItsPlace ? thing.WorldPose().RelativeTo(animator.transform.WorldPose()) : thing.WorldPose();
            }
            Stands = stands;
            if (shownRun != null) { ShowRun(shownRun, find); PoseRun(shownRunTime); }
            else { SetClip(shownClip); ShowSweeps(shownSweeps); Pose(shownTime); }
            places(found);
        }

        Transform Find(string name)
        {
            if (!character || string.IsNullOrEmpty(name)) return null;
            var found = character.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);
            return !found && Enum.TryParse(name, out HumanBodyBones bone) && bone != HumanBodyBones.LastBone ? animator.GetBoneTransform(bone) : found;
        }

        void DrawPaths()
        {
            if (bentWay != null) DrawWarp();
            if (!showPaths) return;
            foreach (var path in bladePaths) DrawBladePath(path);
            foreach (var sweep in sweeps)
            {
                var window = (AnimNotifyState)sweep;
                Transform start = Find(sweep.Edge.start), end = Find(sweep.Edge.end);
                if (start && end && time >= window.time && time <= window.End) DrawCapsule(start.position, end.position, sweep.RadiusWith(weapon));
            }
        }

        static void DrawCapsule(Vector3 start, Vector3 end, float radius)
        {
            if (radius <= 0f) return;
            Handles.color = CapsuleColor;
            var lines = CapsuleLines.Of(start, end, radius);
            for (int i = 0; i + 1 < lines.Count; i += 2) Handles.DrawLine(lines[i], lines[i + 1], 1.5f);
        }

        void DragTarget(Vector2 mouse)
        {
            var old = warpTargets[draggedTarget];
            if (!OnPlane(mouse, old.position.y, out var place) || place.sqrMagnitude >= 400f) return;
            SetWarpTarget(draggedTarget, place, old.rotation.eulerAngles.y);
            WarpTargetMoved?.Invoke();
        }

        /// <summary>The surface the blade sweeps, with the way of its tip and its two ends.</summary>
        static void DrawBladePath(Vector3[] path)
        {
            Handles.color = new Color(TraceColor.r, TraceColor.g, TraceColor.b, 0.1f);
            for (int i = 2; i < path.Length; i += 2) Handles.DrawAAConvexPolygon(path[i - 2], path[i - 1], path[i + 1], path[i]);
            Handles.color = TraceColor;
            Handles.DrawAAPolyLine(3f, path.Where((_, i) => i % 2 == 1).ToArray());
            Handles.DrawAAPolyLine(2f, path[0], path[1]);
            Handles.DrawAAPolyLine(2f, path[^2], path[^1]);
        }

        /// <summary>The clip's own way in grey, the bent one in colour, and the targets with the direction to stand in.</summary>
        void DrawWarp()
        {
            Handles.color = WayColor;
            Handles.DrawAAPolyLine(2f, ownWay.Select(p => p.stands.position).ToArray());
            Handles.color = WarpColor;
            Handles.DrawAAPolyLine(4f, bentWay.Select(p => p.stands.position).ToArray());
            foreach (string name in Warps().Select(w => w.window.target).Distinct())
            {
                if (!warpTargets.TryGetValue(name ?? "", out var target)) continue;
                Handles.DrawWireDisc(target.position, Vector3.up, TargetRadius, 3f);
                Handles.DrawAAPolyLine(4f, target.position, target.position + target.rotation * Vector3.forward * TargetRadius * 1.8f);
                if (target.position.y > 0.01f) Handles.DrawDottedLine(target.position, LazyMath.Flat(target.position), 3f);
            }
        }

        // The target under the mouse, if any.
        string TargetAt(Vector2 mouse)
        {
            if (bentWay == null) return null;
            foreach (string name in Warps().Select(w => w.window.target))
                if (warpTargets.TryGetValue(name ?? "", out var target) && OnPlane(mouse, target.position.y, out var point) && Vector3.Distance(point, target.position) < TargetRadius * 1.3f) return name;
            return null;
        }

        /// <summary>Frees the preview scene; call it when the window closes.</summary>
        public override void Dispose()
        {
            if (graph.IsValid()) graph.Destroy();
            if (weapon) UnityEngine.Object.DestroyImmediate(weapon);
            if (character) UnityEngine.Object.DestroyImmediate(character);
            base.Dispose();
            Prefab = null;
        }
    }
}

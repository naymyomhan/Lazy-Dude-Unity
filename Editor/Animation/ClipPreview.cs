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
    public class ClipPreview : VisualElement, IDisposable
    {
        const float SamplesPerSecond = 240f;   // a fast swing turns a lot in one frame
        const float WarpStep = 1f / 60f, TargetRadius = 0.35f;
        static readonly Color GroundColor = new Color(1f, 1f, 1f, 0.12f), WayColor = new Color(0.75f, 0.75f, 0.8f, 0.8f), WarpColor = new Color(0.66f, 0.5f, 1f, 1f), TraceColor = new Color(0.95f, 0.3f, 0.25f, 0.9f);
        static readonly Vector2 StartOrbit = new Vector2(145f, 12f);
        const float StartDistance = 4f;

        PreviewRenderUtility scene;
        PlayableGraph graph;
        AnimationPlayableOutput output;
        AnimationClipPlayable playable;
        GameObject character, weapon;
        Animator animator;
        ClipInfo info;
        Vector2 orbit = StartOrbit;
        Vector3 pan;
        float distance = StartDistance;
        bool showPaths = true;
        readonly List<Vector3[]> bladePaths = new List<Vector3[]>();
        GameObject weaponPrefab, prefabToRestore;
        string socket;
        (string start, string end) edge;
        (float from, float to)[] bladeSpans = Array.Empty<(float, float)>();
        float time;
        readonly Dictionary<string, WarpTarget> warpTargets = new Dictionary<string, WarpTarget>();
        Pose[] warpedWay;
        MontageSection section;
        string draggedTarget;
        bool showWarp;

        readonly Toggle pathToggle, warpToggle;

        /// <summary>A warp target was moved in the picture.</summary>
        public event Action WarpTargetMoved;

        /// <summary>The character that is shown.</summary>
        public GameObject Prefab { get; private set; }

        /// <summary>An empty picture.</summary>
        public ClipPreview()
        {
            AddToClassList("clip-preview");
            var view = new IMGUIContainer(Draw);
            view.AddToClassList("clip-preview__view");
            Add(view);
            var bar = new VisualElement { pickingMode = PickingMode.Ignore };
            bar.AddToClassList("clip-preview__bar");
            pathToggle = new Toggle { text = "Sweep Path", value = showPaths };
            pathToggle.RegisterValueChangedCallback(e => { showPaths = e.newValue; view.MarkDirtyRepaint(); });
            warpToggle = new Toggle { text = "Warp to Target", value = showWarp, tooltip = "Plays the section with a target for its Motion Warping windows. Drag the target over the ground." };
            warpToggle.RegisterValueChangedCallback(e => ShowWarp(e.newValue));
            warpToggle.style.display = DisplayStyle.None;
            bar.Add(warpToggle);
            bar.Add(pathToggle);
            bar.Add(new Button(ResetView) { text = "Reset View", tooltip = "Drag: orbit. Middle-drag: pan. Wheel: zoom.", focusable = false });
            Add(bar);
            RegisterCallback<AttachToPanelEvent>(_ => EditorApplication.playModeStateChanged += OnPlayModeChanged);
            RegisterCallback<DetachFromPanelEvent>(_ => EditorApplication.playModeStateChanged -= OnPlayModeChanged);
        }

        void ResetView()
        {
            (orbit, pan, distance) = (StartOrbit, Vector3.zero, StartDistance);
            this.Q<IMGUIContainer>().MarkDirtyRepaint();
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
            var spans = bladeSpans;
            SetClip(info);
            SetSection(section);
            ShowSweeps(spans, edge);
            Pose(time);
        }

        /// <summary>Shows a character, holding an item.</summary>
        public void SetCharacter(GameObject prefab, GameObject item = null, string itemSocket = "")
        {
            if (prefab == Prefab && item == weaponPrefab && itemSocket == socket && scene != null) return;
            Dispose();
            Prefab = prefab;
            weaponPrefab = item;
            socket = itemSocket;
            if (!prefab) return;

            scene = new PreviewRenderUtility();
            scene.camera.fieldOfView = 35f;
            scene.camera.nearClipPlane = 0.05f;
            scene.camera.farClipPlane = 100f;
            scene.camera.clearFlags = CameraClearFlags.SolidColor;
            scene.camera.backgroundColor = new Color(0.16f, 0.17f, 0.19f);
            scene.lights[0].intensity = 1.1f;
            scene.lights[0].transform.rotation = Quaternion.Euler(45f, 160f, 0f);
            scene.ambientColor = new Color(0.35f, 0.36f, 0.4f);

            character = scene.InstantiatePrefabInScene(prefab);
            character.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            animator = character.GetComponentInChildren<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.applyRootMotion = true;
            var hand = Find(socket);
            if (weaponPrefab && hand)
            {
                weapon = scene.InstantiatePrefabInScene(weaponPrefab);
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
            info = clip;
            warpedWay = null;
            bladePaths.Clear();
            if (!graph.IsValid()) return;
            if (playable.IsValid()) playable.Destroy();
            if (clip == null || !clip.clip) return;
            playable = AnimationClipPlayable.Create(graph, clip.clip);
            playable.SetApplyFootIK(false);
            output.SetSourcePlayable(playable);
        }

        /// <summary>Tells the section the clip plays in, whose Motion Warping windows can then be tried out.</summary>
        public void SetSection(MontageSection shown)
        {
            section = shown;
            bool warps = section != null && section.notifies.OfType<MotionWarpWindow>().Any();
            warpToggle.style.display = warps ? DisplayStyle.Flex : DisplayStyle.None;
            warpedWay = null;
            if (!warps || !showWarp || info == null || info.length <= 0f) return;

            // The same steps as in the game, at 60 frames per second.
            foreach (var window in section.notifies.OfType<MotionWarpWindow>())
                if (!string.IsNullOrEmpty(window.target) && !warpTargets.ContainsKey(window.target)) warpTargets[window.target] = FirstTarget(window);
            warpedWay = new Pose[Mathf.CeilToInt(section.length / WarpStep) + 1];
            warpedWay[0] = UnityEngine.Pose.identity;
            for (int i = 1; i < warpedWay.Length; i++)
            {
                var span = new MontageSpan(section, info, (i - 1) * WarpStep, Mathf.Min(i * WarpStep, section.length));
                MotionWarping.Step(span, warpedWay[i - 1], warpTargets, WarpStep / section.rate, out var step, out float turn);
                warpedWay[i] = new Pose(warpedWay[i - 1].position + step, Quaternion.Euler(0f, turn, 0f) * warpedWay[i - 1].rotation);
            }
        }

        // A little farther than the clip goes by itself, so there is something to see.
        WarpTarget FirstTarget(MotionWarpWindow window)
        {
            info.SampleRoot(window.End, out var position, out float yaw);
            return new WarpTarget { position = LazyMath.Flat(position) + LazyMath.YawToDirection(yaw + 20f) * 1f, rotation = Quaternion.Euler(0f, yaw + 20f, 0f) };
        }

        /// <summary>Whether the section plays with targets for its Motion Warping windows.</summary>
        public bool WarpShown => showWarp;

        /// <summary>Turns the targets on or off.</summary>
        public void ShowWarp(bool on)
        {
            showWarp = on;
            warpToggle.SetValueWithoutNotify(on);
            RefreshWarp();
            WarpTargetMoved?.Invoke();
        }

        /// <summary>Target of a Motion Warping window in the picture, seen from the start of the section.</summary>
        public bool TryGetWarpTarget(string name, out WarpTarget target) => warpTargets.TryGetValue(name ?? "", out target);

        /// <summary>Moves a target of the picture.</summary>
        public void SetWarpTarget(string name, Vector3 position, float yaw)
        {
            warpTargets[name] = new WarpTarget { position = position, rotation = Quaternion.Euler(0f, yaw, 0f) };
            RefreshWarp();
        }

        void RefreshWarp()
        {
            float shown = time;
            SetSection(section);
            ShowSweeps(bladeSpans, edge);
            Pose(shown);
        }

        /// <summary>Draws where an edge between two objects goes during these time spans.</summary>
        public void ShowSweeps(IEnumerable<(float from, float to)> spans, (string start, string end) between)
        {
            bladePaths.Clear();
            bladeSpans = spans.ToArray();
            edge = between;
            pathToggle.style.display = bladeSpans.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            Transform start = Find(between.start), end = Find(between.end);
            if (!playable.IsValid() || !start || !end) return;
            foreach (var (from, to) in bladeSpans)
            {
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
            this.Q<IMGUIContainer>().MarkDirtyRepaint();
        }

        Pose RootAt(float moment)
        {
            if (warpedWay == null)
            {
                info.SampleRoot(moment, out var position, out float yaw);
                return new Pose(position, Quaternion.Euler(0f, yaw, 0f));
            }
            float index = Mathf.Clamp(moment / WarpStep, 0f, warpedWay.Length - 1);
            int from = Mathf.Min((int)index, warpedWay.Length - 2);
            return new Pose(Vector3.Lerp(warpedWay[from].position, warpedWay[from + 1].position, index - from), Quaternion.Slerp(warpedWay[from].rotation, warpedWay[from + 1].rotation, index - from));
        }

        Transform Find(string bone) => character && !string.IsNullOrEmpty(bone) ? character.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == bone) : null;

        void Draw()
        {
            var rect = new Rect(0f, 0f, resolvedStyle.width, resolvedStyle.height);
            if (scene == null || rect.width < 2f || rect.height < 2f) return;
            HandleMouse(rect);
            if (warpedWay != null) EditorGUIUtility.AddCursorRect(rect, TargetAt(rect, Event.current.mousePosition) != null ? MouseCursor.MoveArrow : MouseCursor.Arrow);
            if (Event.current.type != EventType.Repaint) return;

            var focus = animator.transform.position + Vector3.up * 0.95f + pan;
            var rotation = Quaternion.Euler(orbit.y, orbit.x, 0f);
            scene.camera.transform.SetPositionAndRotation(focus - rotation * Vector3.forward * distance, rotation);
            scene.BeginPreview(rect, GUIStyle.none);
            scene.Render(true);
            using (new Handles.DrawingScope(Matrix4x4.identity))
            {
                Handles.SetCamera(scene.camera);
                DrawGround();
                if (warpedWay != null) DrawWarp();
                if (showPaths) foreach (var path in bladePaths) DrawBladePath(path);
            }
            GUI.DrawTexture(rect, scene.EndPreview(), ScaleMode.StretchToFill, false);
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
            var own = new Vector3[warpedWay.Length];
            for (int i = 0; i < own.Length; i++) info.SampleRoot(Mathf.Min(i * WarpStep, section.length), out own[i], out _);
            Handles.color = WayColor;
            Handles.DrawAAPolyLine(2f, own);
            Handles.color = WarpColor;
            Handles.DrawAAPolyLine(4f, warpedWay.Select(p => p.position).ToArray());
            foreach (string name in section.notifies.OfType<MotionWarpWindow>().Select(w => w.target).Distinct())
            {
                if (!warpTargets.TryGetValue(name ?? "", out var target)) continue;
                Handles.DrawWireDisc(target.position, Vector3.up, TargetRadius, 3f);
                Handles.DrawAAPolyLine(4f, target.position, target.position + target.rotation * Vector3.forward * TargetRadius * 1.8f);
                if (target.position.y > 0.01f) Handles.DrawDottedLine(target.position, LazyMath.Flat(target.position), 3f);
            }
        }

        // The target under the mouse, if any.
        string TargetAt(Rect rect, Vector2 mouse)
        {
            if (warpedWay == null) return null;
            foreach (string name in section.notifies.OfType<MotionWarpWindow>().Select(w => w.target))
                if (warpTargets.TryGetValue(name ?? "", out var target) && OnPlane(rect, mouse, target.position.y, out var point) && Vector3.Distance(point, target.position) < TargetRadius * 1.3f) return name;
            return null;
        }

        bool OnPlane(Rect rect, Vector2 mouse, float height, out Vector3 point)
        {
            var ray = scene.camera.ViewportPointToRay(new Vector3(mouse.x / rect.width, 1f - mouse.y / rect.height, 0f));
            bool hit = new Plane(Vector3.up, Vector3.up * height).Raycast(ray, out float far);
            point = ray.GetPoint(far);
            return hit;
        }

        static void DrawGround()
        {
            Handles.color = GroundColor;
            for (int i = -6; i <= 6; i++)
            {
                Handles.DrawLine(new Vector3(i, 0f, -6f), new Vector3(i, 0f, 6f));
                Handles.DrawLine(new Vector3(-6f, 0f, i), new Vector3(6f, 0f, i));
            }
        }

        void HandleMouse(Rect rect)
        {
            var e = Event.current;
            int id = GUIUtility.GetControlID(FocusType.Passive);
            switch (e.GetTypeForControl(id))
            {
                case EventType.MouseDown when rect.Contains(e.mousePosition):
                    GUIUtility.hotControl = id;
                    draggedTarget = e.button == 0 ? TargetAt(rect, e.mousePosition) : null;
                    e.Use();
                    break;
                case EventType.MouseDrag when GUIUtility.hotControl == id && draggedTarget != null:
                    var old = warpTargets[draggedTarget];
                    if (OnPlane(rect, e.mousePosition, old.position.y, out var place) && place.sqrMagnitude < 400f)
                    {
                        SetWarpTarget(draggedTarget, place, old.rotation.eulerAngles.y);
                        WarpTargetMoved?.Invoke();
                    }
                    e.Use();
                    break;
                case EventType.MouseDrag when GUIUtility.hotControl == id && e.button == 2:
                    var view = Quaternion.Euler(orbit.y, orbit.x, 0f);
                    pan += view * new Vector3(-e.delta.x, e.delta.y, 0f) * (distance * 2f * Mathf.Tan(scene.camera.fieldOfView * 0.5f * Mathf.Deg2Rad) / rect.height);
                    e.Use();
                    break;
                case EventType.MouseDrag when GUIUtility.hotControl == id:
                    orbit += e.delta * 0.5f;
                    orbit.y = Mathf.Clamp(orbit.y, -10f, 89f);
                    e.Use();
                    break;
                case EventType.MouseUp when GUIUtility.hotControl == id:
                    GUIUtility.hotControl = 0;
                    e.Use();
                    break;
                case EventType.ScrollWheel when rect.Contains(e.mousePosition):
                    distance = Mathf.Clamp(distance * (1f + e.delta.y * 0.04f), 1.2f, 15f);
                    e.Use();
                    break;
            }
        }

        /// <summary>Frees the preview scene; call it when the window closes.</summary>
        public void Dispose()
        {
            if (graph.IsValid()) graph.Destroy();
            if (weapon) UnityEngine.Object.DestroyImmediate(weapon);
            if (character) UnityEngine.Object.DestroyImmediate(character);
            scene?.Cleanup();
            scene = null;
            Prefab = null;
        }
    }
}

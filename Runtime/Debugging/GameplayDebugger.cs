using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
#if LAZYDUDE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace LazyDude.Debugging
{
    /// <summary>
    /// Shows over the game what a character is doing: attributes, tags, effects, abilities, montages and AI. It is there
    /// by itself in the editor and in development builds. F1 shows it, F2 goes to the next character, F3 to the next part.
    /// </summary>
    [AddComponentMenu("")]
    public class GameplayDebugger : MonoBehaviour
    {
        const float TextRefresh = 0.1f, SearchRefresh = 1f;

        /// <summary>The debugger; null in release builds.</summary>
        public static GameplayDebugger Instance { get; private set; }

        readonly DebugPage page = new DebugPage();
        readonly List<Label> texts = new List<Label>();
        List<DebugTarget> targets = new List<DebugTarget>();
        PanelSettings settings;
        VisualElement root;
        Label title, keys;
        DebugPageView view;
        float nextText, nextSearch;
        string part;

        /// <summary>It is on the screen.</summary>
        public bool IsShown { get; private set; }
        /// <summary>What it shows; null when nothing was found.</summary>
        public DebugTarget Target { get; private set; }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Create()
        {
            var holder = new GameObject("Gameplay Debugger") { hideFlags = HideFlags.HideInHierarchy | HideFlags.DontSave };
            DontDestroyOnLoad(holder);
            Instance = holder.AddComponent<GameplayDebugger>();
        }
#endif

        /// <summary>Shows or hides it.</summary>
        public void Show(bool show)
        {
            if (show == IsShown) return;
            IsShown = show;
            if (show && root == null) Build();
            root.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            nextText = nextSearch = 0f;
        }

        /// <summary>Looks at an object from now on.</summary>
        public void Select(GameObject target)
        {
            Search();
            Target = targets.FirstOrDefault(t => t.Object == target) ?? Target;
            part = null;
            nextText = 0f;
        }

        void OnDestroy() { if (settings) Destroy(settings); }

        void Build()
        {
            settings = ScriptableObject.CreateInstance<PanelSettings>();
            settings.themeStyleSheet = Resources.Load<ThemeStyleSheet>("LazyDude/DebuggerTheme");
            settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            settings.referenceResolution = new Vector2Int(1920, 1080);
            settings.match = 1f;
            settings.sortingOrder = 1000f;
            var document = gameObject.AddComponent<UIDocument>();
            document.panelSettings = settings;

            root = document.rootVisualElement;
            root.styleSheets.Add(DebugPageView.Styles);
            root.AddToClassList("debugger");
            root.generateVisualContent += DrawShapes;
            var panel = new VisualElement();
            panel.AddToClassList("debugger__panel");
            panel.Add(title = new Label());
            title.AddToClassList("debugger__name");
            panel.Add(keys = new Label());
            keys.AddToClassList("debugger__keys");
            panel.Add(view = new DebugPageView());
            root.Add(panel);
            root.Query().ForEach(e => e.pickingMode = PickingMode.Ignore);
        }

        void LateUpdate()
        {
            if (Pressed(0)) Show(!IsShown);
            if (!IsShown) return;
            float now = Time.unscaledTime;
            if (now >= nextSearch || Target == null || !Target.Object) Search();
            if (Pressed(1)) NextTarget();
            if (Pressed(2)) NextPart();

            if (now >= nextText) { nextText = now + TextRefresh; Refresh(); }
            root.MarkDirtyRepaint();
            PlaceTexts();
        }

        void Search()
        {
            nextSearch = Time.unscaledTime + SearchRefresh;
            targets = DebugTarget.FindAll();
            var now = Target?.Object;
            Target = targets.FirstOrDefault(t => t.Object == now) ?? targets.OrderBy(Distance).FirstOrDefault();
        }

        static float Distance(DebugTarget target)
        {
            var camera = Camera.main;
            return camera ? Vector3.Distance(camera.transform.position, target.Object.transform.position) : 0f;
        }

        void NextTarget()
        {
            if (targets.Count == 0) return;
            var ordered = targets.Where(t => t.Object).OrderBy(Distance).ToList();
            Target = ordered[(ordered.IndexOf(Target) + 1) % ordered.Count];
            nextText = 0f;
        }

        void NextPart()
        {
            if (Target == null) return;
            var parts = Target.Parts.Select(p => p.DebugTitle).Distinct().ToList();
            int next = part == null ? 0 : parts.IndexOf(part) + 1;
            part = next < parts.Count ? parts[next] : null;
            nextText = 0f;
        }

        void Refresh()
        {
            page.Clear();
            Target?.Describe(page, part);
            title.text = Target == null ? "Nothing to show" : Target.Object.name;
            keys.text = $"F1 hide  ·  F2 next character ({targets.Count})  ·  F3 {(part == null ? "one part at a time" : "next part")}";
            view.Show(page);
        }

        static bool Pressed(int key)
        {
#if LAZYDUDE_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
            var keyboard = Keyboard.current;
            return keyboard != null && keyboard[Key.F1 + key].wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.F1 + key);
#else
            return false;
#endif
        }

        #region Shapes in the world
        // Projected onto the panel, so they work in every render pipeline and are never hidden by walls.
        bool Project(Camera camera, Vector3 world, out Vector2 point)
        {
            Vector3 view = camera.WorldToViewportPoint(world);
            var area = root.contentRect;
            point = new Vector2(view.x * area.width, (1f - view.y) * area.height);
            return view.z > camera.nearClipPlane;
        }

        void DrawShapes(MeshGenerationContext context)
        {
            var camera = Camera.main;
            if (!camera) return;
            var painter = context.painter2D;
            painter.lineWidth = 2f;
            foreach (var shape in page.Shapes)
            {
                painter.strokeColor = painter.fillColor = shape.Color;
                if (shape.Points.Length == 1)
                {
                    if (!Project(camera, shape.Points[0], out var dot)) continue;
                    painter.BeginPath();
                    painter.Arc(dot, 4f, 0f, 360f);
                    painter.Fill();
                    continue;
                }
                bool drawing = false;
                painter.BeginPath();
                foreach (var corner in shape.Points)
                {
                    if (!Project(camera, corner, out var point)) { drawing = false; continue; }
                    if (drawing) painter.LineTo(point);
                    else painter.MoveTo(point);
                    drawing = true;
                }
                painter.Stroke();
            }
        }

        void PlaceTexts()
        {
            var camera = Camera.main;
            int used = 0;
            if (camera)
                foreach (var shape in page.Shapes)
                {
                    if (string.IsNullOrEmpty(shape.Text) || !Project(camera, shape.Points[0], out var point)) continue;
                    if (used == texts.Count)
                    {
                        var label = new Label { pickingMode = PickingMode.Ignore };
                        label.AddToClassList("debugger__text");
                        root.Insert(0, label);
                        texts.Add(label);
                    }
                    var text = texts[used++];
                    text.text = shape.Text;
                    text.style.color = shape.Color;
                    text.style.left = point.x + 7f;
                    text.style.top = point.y - 9f;
                }
            for (int i = 0; i < texts.Count; i++) texts[i].style.display = i < used ? DisplayStyle.Flex : DisplayStyle.None;
        }
        #endregion
    }
}

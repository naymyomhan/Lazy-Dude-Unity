using System.Linq;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

namespace LazyDude.Debugging
{
    /// <summary>
    /// The cheats over the game: F4 opens them. The game is paused meanwhile, so typing does not steer the character.
    /// Switches that are on stay visible at the edge of the screen. It is there by itself in the editor and in
    /// development builds.
    /// </summary>
    [AddComponentMenu("")]
    [NoAutoStaticsCleanup]
    public class CheatMenu : MonoBehaviour
    {
        const string OpenKey = "F4";

        /// <summary>The menu; null in release builds.</summary>
        public static CheatMenu Instance { get; private set; }

        PanelSettings settings;
        VisualElement panel;
        CheatView view;
        Label active;
        bool pausedBefore, cursorBefore;
        CursorLockMode lockBefore;
        CheatCommand[] withKeys;
        float nextLook;

        /// <summary>It is on the screen.</summary>
        public bool IsOpen { get; private set; }

#if DEBUG   // the editor and development builds
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Create()
        {
            var holder = new GameObject("Cheat Menu") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(holder);
            Instance = holder.AddComponent<CheatMenu>();
        }
#endif

        void Start() => withKeys = Cheats.All.Where(c => c.Key != "").ToArray();
        void OnDestroy() { if (settings) Destroy(settings); }

        void Update()
        {
            if (DebugKeys.Pressed(OpenKey)) { if (IsOpen) Close(); else Open(); }
            if (!IsOpen)
                foreach (var cheat in withKeys)
                    if (DebugKeys.Pressed(cheat.Key)) { Run(cheat); break; }
            if (Time.unscaledTime < nextLook) return;
            nextLook = Time.unscaledTime + 0.25f;
            ShowActive();
        }

        static void Run(CheatCommand cheat)
        {
            cheat.TryRun("", out string message);
            Debug.Log("Cheat: " + message);
        }

        /// <summary>Pauses the game and shows the cheats.</summary>
        public void Open()
        {
            if (IsOpen) return;
            Build();
            IsOpen = true;
            (pausedBefore, cursorBefore, lockBefore) = (WorldClock.Paused, Cursor.visible, Cursor.lockState);
            WorldClock.Paused = true;
            (Cursor.visible, Cursor.lockState) = (true, CursorLockMode.None);
            panel.style.display = DisplayStyle.Flex;
            view.Begin();
        }

        /// <summary>Goes back to the game.</summary>
        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            panel.style.display = DisplayStyle.None;
            WorldClock.Paused = pausedBefore;
            (Cursor.visible, Cursor.lockState) = (cursorBefore, lockBefore);
            ShowActive();
        }

        void ShowActive()
        {
            string on = string.Join("  ·  ", Cheats.All.Where(c => c.IsOn).Select(c => c.Name));
            if (on == "" && active == null) return;
            Build();
            active.text = on;
            active.style.display = on == "" ? DisplayStyle.None : DisplayStyle.Flex;
        }

        void Build()
        {
            if (panel != null) return;
            settings = GameplayDebugger.OverlaySettings(1100f);
            var document = gameObject.AddComponent<UIDocument>();
            document.panelSettings = settings;
            var root = document.rootVisualElement;
            root.styleSheets.Add(DebugPageView.Styles);
            root.pickingMode = PickingMode.Ignore;
            root.AddToClassList("debugger");

            root.Add(active = new Label { pickingMode = PickingMode.Ignore });
            active.AddToClassList("cheat-menu__active");
            active.style.display = DisplayStyle.None;

            panel = new VisualElement();
            panel.AddToClassList("cheat-menu");
            panel.style.display = DisplayStyle.None;
            var keys = new Label("Cheats  ·  type to search  ·  ↑ ↓ choose  ·  Enter run  ·  F4 or Esc back to the game");
            keys.AddToClassList("debugger__keys");
            panel.Add(keys);
            panel.Add(view = new CheatView());
            // Switches stay open, so several can be set at once; everything else is worth watching at once.
            view.Ran += cheat => { if (!cheat.IsToggle) Close(); };
            view.Cancelled += Close;
            root.Add(panel);
        }
    }
}

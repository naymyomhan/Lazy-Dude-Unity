using LazyDude.EditorTools;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.Debugging.EditorTools
{
    /// <summary>The cheats as a window beside the game, which then goes on while one is chosen.</summary>
    class CheatWindow : EditorWindow
    {
        CheatView view;
        VisualElement empty;

        [MenuItem(EditorUi.Menu + "Cheats")]
        static void Open() => GetWindow<CheatWindow>("Cheats").minSize = new Vector2(280f, 240f);

        void OnEnable() => EditorApplication.playModeStateChanged += OnPlayMode;
        void OnDisable() => EditorApplication.playModeStateChanged -= OnPlayMode;
        void OnPlayMode(PlayModeStateChange change) => Refresh();

        void CreateGUI()
        {
            EditorUi.Style(rootVisualElement);
            view = new CheatView();
            view.AddToClassList("cheats--window");
            empty = EditorUi.Empty("Cheats work while the game runs. In the game, F4 opens them.", "Play", () => EditorApplication.isPlaying = true);
            rootVisualElement.Add(view);
            rootVisualElement.Add(empty);
            // Cheats come and go with what is loaded.
            int known = -1;
            view.schedule.Execute(() =>
            {
                int count = System.Linq.Enumerable.Count(Cheats.All);
                if (count == known) return;
                known = count;
                view.Refresh();
            }).Every(500);
            Refresh();
        }

        void Refresh()
        {
            if (view == null) return;
            EditorUi.Show(view, Application.isPlaying);
            EditorUi.Show(empty, !Application.isPlaying);
            view.Refresh();
        }
    }
}

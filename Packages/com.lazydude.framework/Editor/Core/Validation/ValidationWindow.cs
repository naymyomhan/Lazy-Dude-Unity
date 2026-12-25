using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace LazyDude.EditorTools
{
    /// <summary>
    /// Tools > LazyDude > Data Validation: checks all prefabs, data assets and open scenes and lists the mistakes. A click
    /// shows the object, a double-click opens it. It can also run by itself before Play Mode.
    /// </summary>
    class ValidationWindow : EditorWindow
    {
        const string BeforePlayKey = "LazyDude.ValidateBeforePlay";

        List<ValidationProblem> problems = new List<ValidationProblem>(), shown = new List<ValidationProblem>();
        ListView list;
        Label state;
        ProgressBar progress;
        VisualElement empty;
        ToolbarSearchField filter;
        IEnumerator<float> work;
        string summary = "";
        bool ran;

        /// <summary>Checks before Play Mode starts; a setting of this computer.</summary>
        static bool BeforePlay { get => EditorPrefs.GetBool(BeforePlayKey, false); set => EditorPrefs.SetBool(BeforePlayKey, value); }

        [MenuItem(EditorUi.Menu + "Data Validation")]
        static ValidationWindow Open()
        {
            var window = GetWindow<ValidationWindow>("Data Validation");
            window.minSize = new Vector2(420f, 220f);
            return window;
        }

        [InitializeOnLoadMethod]
        static void Watch() => EditorApplication.playModeStateChanged += change =>
        {
            if (change != PlayModeStateChange.ExitingEditMode || !BeforePlay) return;
            var found = CheckAll(out _);
            if (found.Count == 0) return;
            EditorApplication.isPlaying = false;
            Open().Show(found, "Play Mode did not start: ");
        };

        static List<ValidationProblem> CheckAll(out int files)
        {
            var found = new List<ValidationProblem>();
            var assets = DataValidation.Assets();
            foreach (string path in assets) found.AddRange(DataValidation.CheckAsset(path));
            for (int i = 0; i < SceneManager.sceneCount; i++) found.AddRange(DataValidation.CheckScene(SceneManager.GetSceneAt(i)));
            files = assets.Count + SceneManager.sceneCount;
            return found;
        }

        void OnDisable() => EditorApplication.update -= Work;

        void CreateGUI()
        {
            EditorUi.Style(rootVisualElement);
            var check = EditorUi.Button("Check Everything", "Checks all prefabs and data assets of the project, and the open scenes.", Begin);
            check.AddToClassList("tool__main-button");
            var before = new Toggle("Before Play Mode") { value = BeforePlay, tooltip = "Checks each time Play is pressed, and does not start while something is wrong." };
            before.AddToClassList("tool__inline-toggle");
            before.RegisterValueChangedCallback(e => BeforePlay = e.newValue);
            filter = new ToolbarSearchField { tooltip = "Show only lines with this text" };
            filter.AddToClassList("tool__grow");
            filter.style.width = StyleKeyword.Auto;
            filter.RegisterValueChangedCallback(_ => Filter());
            var bar = EditorUi.Box("tool__toolbar", check, before, filter);

            list = new ListView { fixedItemHeight = 38f, selectionType = SelectionType.Single, makeItem = MakeRow, bindItem = BindRow };
            list.AddToClassList("tool__list");
            list.selectionChanged += _ => { if (Chosen is { } problem) Reveal(problem, false); };
            list.itemsChosen += _ => { if (Chosen is { } problem) Reveal(problem, true); };
            empty = EditorUi.Empty("");
            state = EditorUi.Hint("");
            progress = new ProgressBar { lowValue = 0f, highValue = 1f };
            rootVisualElement.Add(EditorUi.Box("tool__pane", bar, progress, list, empty, state));
            Refresh();
        }

        ValidationProblem Chosen => list.selectedIndex >= 0 && list.selectedIndex < shown.Count ? shown[list.selectedIndex] : null;

        static VisualElement MakeRow()
        {
            var text = new Label { name = "text" };
            var place = new Label { name = "place" };
            return EditorUi.Box("problem", new Image { name = "icon" }, EditorUi.Box("problem__lines", text, place));
        }

        void BindRow(VisualElement row, int index)
        {
            var problem = shown[index];
            row.Q<Image>("icon").image = AssetDatabase.GetCachedIcon(problem.Path);
            row.Q<Label>("text").text = problem.Text;
            row.Q<Label>("place").text = System.IO.Path.GetFileNameWithoutExtension(problem.Path) + (problem.Place == "" ? "" : "  ›  " + problem.Place);
            row.tooltip = problem.Path + "\nDouble-click to open it.";
        }

        // In slices, so the editor stays usable and shows how far it is.
        void Begin()
        {
            work = Run();
            EditorApplication.update -= Work;
            EditorApplication.update += Work;
            Refresh();
        }

        void Work()
        {
            var watch = Stopwatch.StartNew();
            while (watch.ElapsedMilliseconds < 25)
                if (!work.MoveNext()) { EditorApplication.update -= Work; work = null; Refresh(); return; }
            progress.value = work.Current;
        }

        IEnumerator<float> Run()
        {
            var found = new List<ValidationProblem>();
            var assets = DataValidation.Assets();
            for (int i = 0; i < SceneManager.sceneCount; i++) if (SceneManager.GetSceneAt(i).isLoaded) found.AddRange(DataValidation.CheckScene(SceneManager.GetSceneAt(i)));
            for (int i = 0; i < assets.Count; i++)
            {
                found.AddRange(DataValidation.CheckAsset(assets[i]));
                yield return (i + 1f) / assets.Count;
            }
            Take(found, $"Checked {assets.Count} assets and {SceneManager.sceneCount} open scene{(SceneManager.sceneCount == 1 ? "" : "s")}: ");
        }

        void Show(List<ValidationProblem> found, string start)
        {
            Take(found, start);
            Refresh();
        }

        void Take(List<ValidationProblem> found, string start)
        {
            (problems, ran) = (found, true);
            summary = start + (found.Count == 0 ? "nothing is wrong." : found.Count == 1 ? "1 problem." : $"{found.Count} problems.");
        }

        void Refresh()
        {
            EditorUi.Show(progress, work != null);
            state.text = summary;
            Filter();
        }

        void Filter()
        {
            shown = problems.Where(p => p.ToString().IndexOf(filter.value ?? "", StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            list.itemsSource = shown;
            list.Rebuild();
            bool any = shown.Count > 0;
            EditorUi.Show(list, any);
            EditorUi.Show(empty, !any);
            EditorUi.Show(state, any);
            empty.Q<Label>().text = work != null ? "Checking…" : !ran ? "Finds lost scripts, broken references, empty required fields and wrong settings before you play." : problems.Count == 0 ? "✓  " + summary : "No problem contains this text.";
        }

        static void Reveal(ValidationProblem problem, bool open)
        {
            var asset = AssetDatabase.LoadMainAssetAtPath(problem.Path);
            var target = problem.Target ? problem.Target : asset;
            if (!target) return;
            if (open && asset && !(asset is SceneAsset)) AssetDatabase.OpenAsset(asset);
            var holder = target is Component component ? component.gameObject : target;
            Selection.activeObject = holder;
            EditorGUIUtility.PingObject(EditorUtility.IsPersistent(target) ? asset : holder);
        }
    }
}

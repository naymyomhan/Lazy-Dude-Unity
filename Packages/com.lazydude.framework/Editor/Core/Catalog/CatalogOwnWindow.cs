using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace LazyDude.EditorTools
{
    /// <summary>Shows which files an entry gets for itself, and asks what they are called.</summary>
    class CatalogOwnWindow : EditorWindow
    {
        CatalogOwn plan;
        Action<IReadOnlyList<Object>> made;
        Label problem;
        Button create;
        readonly List<Action> rows = new List<Action>();

        /// <param name="catalogs">All lists.</param>
        /// <param name="entry">The entry that gets it.</param>
        /// <param name="asset">What it shares with others.</param>
        /// <param name="made">Gets what was done, with the new files.</param>
        public static CatalogOwnWindow Open(IReadOnlyList<DataCatalog> catalogs, Object entry, Object asset, Action<CatalogOwn, IReadOnlyList<Object>> made)
        {
            var window = CreateInstance<CatalogOwnWindow>();
            window.titleContent = new GUIContent("Make Its Own");
            window.minSize = new Vector2(520f, 260f);
            window.ShowUtility();
            window.Begin(new CatalogOwn(new CatalogGraph(catalogs), CatalogGraph.Main(entry), CatalogGraph.Main(asset)), made);
            return window;
        }

        // After the scripts were compiled it does not know any more what it was opened for.
        void OnEnable() => EditorApplication.delayCall += () => { if (this && plan == null) Close(); };

        void Begin(CatalogOwn own, Action<CatalogOwn, IReadOnlyList<Object>> then)
        {
            (plan, made) = (own, files => then(own, files));
            var root = rootVisualElement;
            EditorUi.Style(root);
            root.AddToClassList("catalog-form");
            if (plan.Obstacle != null)
            {
                root.Add(EditorUi.Empty(plan.Obstacle));
                root.Add(EditorUi.Box("catalog-form__foot", EditorUi.Button("Close", "", Close)));
                return;
            }
            var list = new ScrollView();
            list.AddToClassList("tool__grow");
            list.Add(EditorUi.Heading($"{plan.Entry.name} gets its own"));
            foreach (var file in plan.Files) list.Add(Row(file));
            create = EditorUi.Button(plan.Files.Count == 1 ? "Create" : $"Create {plan.Files.Count} Files", "Makes the files and uses them here. The others keep what they have.", Create);
            root.Add(list);
            var follow = plan.Changed.Where(c => c != plan.Entry).Select(c => c.name).ToList();
            root.Add(EditorUi.Hint($"{(follow.Count == 0 ? plan.Entry.name : string.Join(", ", follow))} {(follow.Count > 1 ? "refer" : "refers")} to {(plan.Files.Count == 1 ? "it" : "them")} from then on. All others keep what they have. Undo takes it back, but leaves the files."));
            foreach (string text in plan.With) root.Add(EditorUi.Hint(text));
            root.Add(problem = EditorUi.Text("", "catalog-form__problem"));
            root.Add(EditorUi.Box("catalog-form__foot", EditorUi.Button("Cancel", "", Close), create));
            Show();
        }

        VisualElement Row(CatalogFile file)
        {
            var name = EditorUi.Text(file.Asset.name, "catalog-form__name");
            name.tooltip = AssetDatabase.GetAssetPath(file.Asset);
            var to = new TextField { value = file.Name, tooltip = file.Folder };
            to.AddToClassList("catalog-form__to");
            to.RegisterValueChangedCallback(e => { file.Name = e.newValue; Show(); });
            var wrong = EditorUi.Text("", "catalog-form__problem");
            rows.Add(() =>
            {
                wrong.text = plan.ProblemOf(file) ?? "";
                EditorUi.Show(wrong, wrong.text != "");
            });
            var row = EditorUi.Box("catalog-form__part", EditorUi.Box("catalog-form__row", name, to));
            if (file.Asset != plan.Asset) row.Add(EditorUi.Hint($"It leads to {plan.Asset.name}, and {string.Join(", ", file.Users.Take(3))}{(file.Users.Count > 3 ? $" and {file.Users.Count - 3} more use" : file.Users.Count > 1 ? " use" : " uses")} it as well."));
            row.Add(wrong);
            return row;
        }

        void Show(string failed = "")
        {
            foreach (var row in rows) row();
            problem.text = failed;
            EditorUi.Show(problem, failed != "");
            create.SetEnabled(plan.IsRight && !EditorApplication.isPlayingOrWillChangePlaymode);
        }

        void Create()
        {
            IReadOnlyList<Object> files;
            try { files = plan.Make(); }
            catch (Exception e)
            {
                Debug.LogException(e);
                Show($"Nothing was made. {e.Message}");
                return;
            }
            Close();
            made(files);
        }
    }
}

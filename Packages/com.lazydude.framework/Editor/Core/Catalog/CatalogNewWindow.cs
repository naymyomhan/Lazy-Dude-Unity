using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace LazyDude.EditorTools
{
    /// <summary>Asks what a new entry is made like, what it is called and which files it gets for itself.</summary>
    class CatalogNewWindow : EditorWindow
    {
        DataCatalog catalog;
        CatalogGraph graph;
        CatalogCopy copy;
        Action<Object> made;
        string folder;
        TextField nameField;
        Label prefab, problem;
        VisualElement own, shared;
        Foldout sharedFold;
        Button create;
        readonly List<Action> rows = new List<Action>();

        /// <summary>Opens it for a list. <paramref name="made"/> gets the new entry.</summary>
        public static CatalogNewWindow Open(DataCatalog catalog, IReadOnlyList<DataCatalog> catalogs, Object like, Action<Object> made)
        {
            var window = CreateInstance<CatalogNewWindow>();
            window.titleContent = new GUIContent($"New in {catalog.Title}");
            window.minSize = new Vector2(560f, 420f);
            window.ShowUtility();
            window.Begin(catalog, catalogs, like, made);
            return window;
        }

        // After the scripts were compiled it does not know any more what it was opened for.
        void OnEnable() => EditorApplication.delayCall += () => { if (this && catalog == null) Close(); };

        void Begin(DataCatalog which, IReadOnlyList<DataCatalog> catalogs, Object like, Action<Object> then)
        {
            (catalog, made, graph) = (which, then, new CatalogGraph(catalogs));
            var entries = catalog.Entries();
            folder = (like ? like : entries.FirstOrDefault()) is { } near ? System.IO.Path.GetDirectoryName(AssetDatabase.GetAssetPath(near)).Replace('\\', '/') : "Assets";
            var choices = entries.Cast<object>().Concat(EmptyKinds(catalog.EntryType)).ToList();
            var root = rootVisualElement;
            EditorUi.Style(root);
            root.AddToClassList("catalog-form");
            if (choices.Count == 0)
            {
                root.Add(EditorUi.Empty($"There is no prefab yet that a new one could be made like. Make the first one yourself, with the component {catalog.EntryType.Name} on its root."));
                return;
            }
            object first = like && entries.Contains(like) ? like : choices[0];
            var likeField = new PopupField<object>("Like", choices, first, Say, Say) { tooltip = "The new one begins as this one is." };
            likeField.RegisterValueChangedCallback(e => Take(e.newValue));
            nameField = new TextField("Name") { tooltip = "The names of its files follow." };
            nameField.RegisterValueChangedCallback(e => { copy.Name = e.newValue; Show(); });
            sharedFold = new Foldout { value = false };
            var list = new ScrollView();
            list.AddToClassList("tool__grow");
            list.Add(own = new VisualElement());
            list.Add(sharedFold);
            sharedFold.Add(shared = new VisualElement());
            create = EditorUi.Button("Create", "Makes the files. Nothing that exists is changed.", Create);
            root.Add(likeField);
            root.Add(nameField);
            root.Add(prefab = EditorUi.Hint(""));
            root.Add(list);
            root.Add(problem = EditorUi.Text("", "catalog-form__problem"));
            root.Add(EditorUi.Box("catalog-form__foot", EditorUi.Button("Cancel", "", Close), create));
            Take(first);
            nameField.schedule.Execute(() => { nameField.Focus(); nameField.SelectAll(); });
        }

        // An asset can also begin empty; a prefab without its parts would be of no use.
        static IEnumerable<object> EmptyKinds(Type type) => !typeof(ScriptableObject).IsAssignableFrom(type) ? Enumerable.Empty<object>()
            : TypeCache.GetTypesDerivedFrom(type).Prepend(type).Where(t => !t.IsAbstract && !t.ContainsGenericParameters).OrderBy(t => t.Name, StringComparer.Ordinal);

        string Say(object like) => like is Type type ? $"Nothing: an empty {ObjectNames.NicifyVariableName(type.Name)}" : like is Object entry && entry ? catalog.Name(entry) : "";

        void Take(object like)
        {
            copy = like is Type type ? new CatalogCopy(type, folder) : new CatalogCopy(graph, CatalogGraph.Main((Object)like));
            nameField.SetValueWithoutNotify(copy.Name);
            own.Clear();
            shared.Clear();
            rows.Clear();
            if (copy.Count > 1) own.Add(EditorUi.Heading("Gets its own"));
            // Its place in the list stays the same when it is turned on or off, so that nothing jumps away under the mouse.
            foreach (var part in copy.Parts) (part.On ? own : shared).Add(Row(part));
            sharedFold.text = $"Stays shared with others ({shared.childCount})";
            EditorUi.Show(sharedFold, shared.childCount > 0);
            Show();
        }

        VisualElement Row(CatalogCopy.Part part)
        {
            bool mine = part.On;
            var on = new Toggle { tooltip = "On: the new one gets a copy. Off: it uses the same, and what is changed there changes for both." };
            on.RegisterValueChangedCallback(e => { copy.Turn(part, e.newValue); Show(); });
            on.SetEnabled(!part.IsEntry);
            var name = EditorUi.Text(part.Asset.name, "catalog-form__name");
            name.tooltip = AssetDatabase.GetAssetPath(part.Asset);
            if (mine) name.style.paddingLeft = 14f * part.Depth;
            var to = new TextField();
            to.AddToClassList("catalog-form__to");
            to.RegisterValueChangedCallback(e => { copy.Rename(part, e.newValue); Show(); });
            var note = EditorUi.Text(part.IsEntry ? "in a list itself" : part.Users.Count == 0 ? "" : part.Users.Count > 3 ? $"{string.Join(", ", part.Users.Take(3))} and {part.Users.Count - 3} more" : string.Join(", ", part.Users), "catalog-form__note");
            note.tooltip = string.Join("\n", part.Users);
            var wrong = EditorUi.Text("", "catalog-form__problem");
            rows.Add(() =>
            {
                on.SetValueWithoutNotify(part.On);
                EditorUi.Show(to, part.On);
                EditorUi.Show(note, !part.On);
                to.tooltip = part.Folder;
                if (to.value != part.Name) to.SetValueWithoutNotify(part.Name);
                // While the entry has no name of its own, none of its files has one; to say it once is enough.
                wrong.text = copy.Problem == null ? copy.ProblemOf(part) ?? "" : "";
                EditorUi.Show(wrong, wrong.text != "");
            });
            return EditorUi.Box("catalog-form__part", EditorUi.Box("catalog-form__row", on, name, to, note), wrong);
        }

        void Show(string failed = null)
        {
            foreach (var row in rows) row();
            prefab.text = copy.Prefab ?? "";
            EditorUi.Show(prefab, prefab.text != "");
            problem.text = failed ?? (copy.Problem is { } text ? $"{copy.Name}: {text}" : "");
            EditorUi.Show(problem, problem.text != "");
            create.text = copy.Count == 1 ? "Create" : $"Create {copy.Count} Files";
            create.SetEnabled(copy.IsRight && !EditorApplication.isPlayingOrWillChangePlaymode);
        }

        void Create()
        {
            Object entry;
            try { entry = copy.Make(); }
            catch (Exception e)
            {
                Debug.LogException(e);
                Show($"Nothing was made. {e.Message}");
                return;
            }
            Close();
            made(entry is GameObject root ? root.GetComponent(catalog.EntryType) : entry);
        }
    }
}

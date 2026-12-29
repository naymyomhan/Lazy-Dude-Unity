using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace LazyDude.EditorTools
{
    /// <summary>Shows who still uses an entry, or what goes to the trash with it, and asks once.</summary>
    class CatalogRemovalWindow : EditorWindow
    {
        IReadOnlyList<DataCatalog> catalogs;
        Object entry;
        string entryName;
        CatalogRemoval removal;

        /// <summary>Opens it for an entry, given by the asset or the root of the prefab.</summary>
        public static CatalogRemovalWindow Open(IReadOnlyList<DataCatalog> catalogs, Object entry, string name)
        {
            var window = CreateInstance<CatalogRemovalWindow>();
            window.titleContent = new GUIContent($"Delete {name}");
            window.minSize = new Vector2(520f, 360f);
            (window.catalogs, window.entry, window.entryName) = (catalogs, entry, name);
            window.ShowUtility();
            EditorUi.Style(window.rootVisualElement);
            window.rootVisualElement.AddToClassList("catalog-form");
            window.Look();
            return window;
        }

        // After the scripts were compiled it does not know any more what it was opened for.
        void OnEnable() => EditorApplication.delayCall += () => { if (this && catalogs == null) Close(); };

        void Look()
        {
            if (!entry) { Close(); return; }
            removal = new CatalogRemoval(new CatalogGraph(catalogs), entry);
            Show();
        }

        void Show(string said = "")
        {
            var root = rootVisualElement;
            root.Clear();
            var list = new ScrollView();
            list.AddToClassList("tool__grow");
            root.Add(EditorUi.Text(entryName, "catalog__title catalog-form__title"));
            root.Add(list);
            if (said != "") root.Add(EditorUi.Text(said, "catalog-form__problem"));
            if (removal.Users.Count > 0)
            {
                list.Add(CatalogCard.Problem("It is still used, and what uses it would be broken without it. Take it out there first."));
                foreach (var (path, how) in removal.Users) list.Add(EditorUi.Box("catalog-form__row", Link(path), EditorUi.Text(how, "catalog-form__note")));
                root.Add(EditorUi.Box("catalog-form__foot", EditorUi.Button("Close", "", Close), EditorUi.Button("Look Again", "After something was changed.", Look)));
                return;
            }
            if (removal.Parts.Any(p => p.IsFree)) list.Add(EditorUi.Heading("Goes with it, because nobody else uses it"));
            var stays = new Foldout { value = false };
            foreach (var part in removal.Parts) (part.IsFree ? (VisualElement)list : stays).Add(Row(part));
            stays.text = $"Stays ({stays.childCount})";
            if (stays.childCount > 0) list.Add(stays);
            root.Add(EditorUi.Hint("There is no Undo for this. The files are in the trash of the system afterwards, and in your version control. What finds one by its name, in code or by an address, cannot be seen here."));
            int count = removal.Files.Length;
            var go = EditorUi.Button(count == 1 ? "Move It to the Trash" : $"Move {count} Files to the Trash", "", Do);
            go.SetEnabled(!EditorApplication.isPlayingOrWillChangePlaymode);
            root.Add(EditorUi.Box("catalog-form__foot", EditorUi.Button("Cancel", "", Close), go));
        }

        internal static VisualElement Link(string path)
        {
            if (!AssetDatabase.LoadMainAssetAtPath(path)) return EditorUi.Text(path, "catalog-form__name");
            var link = EditorUi.AssetLink(path);
            link.AddToClassList("catalog-form__name");
            return link;
        }

        VisualElement Row(CatalogRemoval.Part part)
        {
            var on = new Toggle { value = part.On, tooltip = "On: it goes to the trash as well." };
            on.RegisterValueChangedCallback(e => { removal.Turn(part, e.newValue); Show(); });
            on.SetEnabled(part.On || part.IsFree && !part.wanted);
            var link = Link(part.Path);
            if (part.IsFree) link.style.marginLeft = 14f * part.Depth;
            var by = part.KeptBy.Select(System.IO.Path.GetFileNameWithoutExtension).ToList();
            var note = EditorUi.Text(by.Count == 0 ? "" : "used by " + string.Join(", ", by.Take(3)) + (by.Count > 3 ? $" and {by.Count - 3} more" : ""), "catalog-form__note");
            note.tooltip = string.Join("\n", part.KeptBy);
            return EditorUi.Box("catalog-form__row", on, link, note);
        }

        void Do()
        {
            // Something may have been changed since it was looked at.
            var seen = removal;
            removal = new CatalogRemoval(new CatalogGraph(catalogs), entry);
            foreach (var part in seen.Parts.Where(p => !p.wanted))
                if (removal.Parts.FirstOrDefault(p => p.Path == part.Path) is { } same) removal.Turn(same, false);
            if (removal.Users.Count > 0 || !removal.Files.SequenceEqual(seen.Files)) { Show("Something has changed in the meantime. Look at it again."); return; }
            var failed = removal.Do();
            Close();
            if (failed.Count > 0) EditorUtility.DisplayDialog("Data Catalog", "These could not be moved to the trash:\n" + string.Join("\n", failed), "OK");
        }
    }
}

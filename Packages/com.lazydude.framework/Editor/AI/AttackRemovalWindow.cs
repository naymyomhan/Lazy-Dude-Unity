using System;
using System.Collections.Generic;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.AI.EditorTools
{
    /// <summary>Shows who still needs an attack, or what goes to the trash with it, and asks once.</summary>
    sealed class AttackRemovalWindow : EditorWindow
    {
        Func<AttackRemoval> look;
        AttackRemoval removal;

        /// <summary>Opens it.</summary>
        /// <param name="look">Looks at how things are now.</param>
        public static AttackRemovalWindow Open(Func<AttackRemoval> look)
        {
            var window = CreateInstance<AttackRemovalWindow>();
            window.look = look;
            window.minSize = new Vector2(520f, 300f);
            window.ShowUtility();
            EditorUi.Style(window.rootVisualElement);
            window.rootVisualElement.AddToClassList("catalog-form");
            window.Look();
            return window;
        }

        // After the scripts were compiled it does not know any more what it was opened for.
        void OnEnable() => EditorApplication.delayCall += () => { if (this && look == null) Close(); };

        void Look()
        {
            removal = look();
            if (removal == null) { Close(); return; }
            titleContent = new GUIContent($"Delete {removal.Attack.name}");
            Show("");
        }

        void Show(string said)
        {
            var root = rootVisualElement;
            root.Clear();
            var list = new ScrollView();
            list.AddToClassList("tool__grow");
            root.Add(EditorUi.Text(removal.Attack.name, "catalog__title catalog-form__title"));
            root.Add(list);
            if (said != "") root.Add(EditorUi.Text(said, "catalog-form__problem"));
            if (removal.Obstacles.Count > 0)
            {
                list.Add(CatalogCard.Problem("It is still needed, and what needs it would be broken without it."));
                foreach (var (path, how) in removal.Obstacles) list.Add(EditorUi.Box("catalog-form__row", CatalogRemovalWindow.Link(path), EditorUi.Text(how, "catalog-form__note")));
                root.Add(EditorUi.Box("catalog-form__foot", EditorUi.Button("Close", "", Close), EditorUi.Button("Look Again", "After something was changed.", Look)));
                return;
            }
            if (removal.Goes.Count > 0) list.Add(EditorUi.Heading("Goes with it"));
            foreach (string text in removal.Goes) list.Add(EditorUi.Text(text, "attack__goes"));
            foreach (string text in removal.Notes) list.Add(EditorUi.Hint(text));
            root.Add(EditorUi.Hint("There is no Undo for this, and none any more for what was changed before in the assets above. The file is in the trash of the system afterwards, and in your version control. Its clips stay."));
            var go = EditorUi.Button("Delete", "Moves the attack to the trash, and takes out what goes with it.", Do);
            go.SetEnabled(!EditorApplication.isPlayingOrWillChangePlaymode);
            root.Add(EditorUi.Box("catalog-form__foot", EditorUi.Button("Cancel", "", Close), go));
        }

        internal void Do()
        {
            // Something may have been changed since it was looked at.
            var seen = removal;
            removal = look();
            if (removal == null) { Close(); return; }
            if (removal.Obstacles.Count > 0 || string.Join("\n", removal.Goes) != string.Join("\n", seen.Goes)) { Show("Something has changed in the meantime. Look at it again."); return; }
            try { removal.Do(); }
            catch (Exception e)
            {
                Debug.LogException(e);
                Look();
                if (this && removal != null) Show($"Nothing was changed. {e.Message}");
                return;
            }
            Close();
        }
    }
}

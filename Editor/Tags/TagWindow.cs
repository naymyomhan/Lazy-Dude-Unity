using System.Linq;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.Tags.EditorTools
{
    /// <summary>All tags of the project: add, describe, rename everywhere, and find where one is used.</summary>
    public class TagWindow : EditorWindow
    {
        TagTree tree;
        VisualElement side;
        TextField newName, newComment;
        [SerializeField] string selected = "";

        [MenuItem(EditorUi.Menu + "Gameplay Tags", false, 0)]
        static void Open() => GetWindow<TagWindow>("Gameplay Tags").Show();

        void OnEnable() => TagDatabase.Changed += ShowSide;
        void OnDisable() => TagDatabase.Changed -= ShowSide;

        void CreateGUI()
        {
            minSize = new Vector2(520f, 300f);
            EditorUi.Style(rootVisualElement);
            tree = new TagTree();
            tree.Selected += node => Show(node.tag.Name);

            newName = new TextField("New Tag") { tooltip = "Levels are separated by dots, for example State.Attacking" };
            newName.textEdition.placeholder = "State.Attacking";
            newComment = new TextField("Comment");
            var add = EditorUi.Button("Add Tag", "", Add);
            add.SetEnabled(false);
            newName.RegisterValueChangedCallback(e => add.SetEnabled(CanAdd(e.newValue)));
            newName.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode is KeyCode.Return or KeyCode.KeypadEnter) Add(); }, TrickleDown.TrickleDown);

            var left = EditorUi.Box("tool__pane", tree, newName, newComment, add);
            side = new ScrollView();
            side.AddToClassList("tool__side");
            rootVisualElement.Add(EditorUi.Split(1, 290f, TwoPaneSplitViewOrientation.Horizontal, "tags", left, side));
            ShowSide();
        }

        static bool CanAdd(string name) => GameplayTag.IsValidName(name) && TagDatabase.Find(new GameplayTag(name)) is not { Implied: false };

        void Add()
        {
            string name = newName.value;
            if (!CanAdd(name) || !TagDatabase.Add(name, newComment.value)) return;
            newName.value = newComment.value = "";
            Show(name);
            tree.Select(new GameplayTag(name));
        }

        void Show(string name)
        {
            selected = name;
            ShowSide();
        }

        void ShowSide()
        {
            if (side == null) return;
            side.Clear();
            var node = GameplayTag.IsValidName(selected) ? TagDatabase.Find(new GameplayTag(selected)) : null;
            if (node == null)
            {
                side.Add(EditorUi.Hint("Select a tag to describe or rename it, or to see where it is used."));
                return;
            }

            side.Add(EditorUi.Heading(node.tag.Name));
            if (node.library) ShowLibraryTag(node);
            else side.Add(EditorUi.Hint(node.Implied ? "Exists as the parent of the tags below it." : $"Defined in code, in the class {node.code.Name}. Rename it there."));
            if (node.comment.Length > 0 && !node.library) side.Add(new Label(node.comment));

            side.Add(EditorUi.Button("Add Tag Below", "Starts a new tag with this one as its parent", () => { newName.value = node.tag.Name + "."; newName.Focus(); newName.SelectRange(newName.value.Length, newName.value.Length); }));

            side.Add(EditorUi.Heading("Used by"));
            var users = new VisualElement();
            side.Add(EditorUi.Button("Find Assets", "Searches scenes, prefabs and assets for this tag and the ones below it", () => ShowUsers(users, node.tag)));
            side.Add(users);
        }

        void ShowLibraryTag(TagDatabase.Node node)
        {
            var entry = node.library.entries.First(e => e.tagName == node.tag.Name);
            var name = new TextField("Name") { value = node.tag.Name };
            var rename = EditorUi.Button("Rename Everywhere", "Also renames the tags below it, in every scene, prefab and asset", () => Rename(node.tag, name.value));
            rename.SetEnabled(false);
            name.RegisterValueChangedCallback(e => rename.SetEnabled(TagRenamer.CanRead && e.newValue != node.tag.Name && GameplayTag.IsValidName(e.newValue)));
            side.Add(name);
            var comment = new TextField("Comment") { value = entry.comment, multiline = true, isDelayed = true };
            comment.RegisterValueChangedCallback(e =>
            {
                Undo.RecordObject(node.library, "Describe Tag");
                entry.comment = e.newValue;
                TagDatabase.Save(node.library);
            });
            side.Add(comment);

            side.Add(EditorUi.Row(rename, EditorUi.Button("Delete", "Takes the tag out of its library", () => Delete(node))));
            if (!TagRenamer.CanRead) side.Add(new HelpBox("Renaming needs Project Settings > Editor > Asset Serialization > Force Text.", HelpBoxMessageType.Info));
            side.Add(EditorUi.AssetLink(AssetDatabase.GetAssetPath(node.library)));
        }

        void Rename(GameplayTag from, string to)
        {
            int users = TagRenamer.FindUsers(from).Count;
            if (!EditorUtility.DisplayDialog("Rename Tag", $"{from} becomes {to} in its library and in {users} asset(s). Tags written in code stay as they are. This cannot be undone.", "Rename", "Cancel")) return;
            if (TagRenamer.Rename(from, new GameplayTag(to)) < 0) return;
            Show(to);
            tree.Select(new GameplayTag(to));
        }

        void Delete(TagDatabase.Node node)
        {
            int users = TagRenamer.FindUsers(node.tag).Count;
            if (users > 0 && !EditorUtility.DisplayDialog("Delete Tag", $"{users} asset(s) use {node.tag} or a tag below it. They keep the name, but the pickers will mark it as unknown.", "Delete", "Cancel")) return;
            Undo.RecordObject(node.library, "Delete Tag");
            node.library.entries.RemoveAll(e => e.tagName == node.tag.Name);
            TagDatabase.Save(node.library);
        }

        static void ShowUsers(VisualElement list, GameplayTag tag)
        {
            list.Clear();
            var users = TagRenamer.FindUsers(tag);
            if (users.Count == 0) list.Add(EditorUi.Hint("No asset uses it. Code is not searched."));
            foreach (string path in users) list.Add(EditorUi.AssetLink(path));
        }
    }
}

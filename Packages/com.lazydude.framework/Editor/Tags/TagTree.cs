using System;
using System.Collections.Generic;
using System.Linq;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.Tags.EditorTools
{
    /// <summary>All tags as a tree with a search field; with check boxes when several can be chosen.</summary>
    public class TagTree : VisualElement
    {
        readonly ToolbarSearchField search = new ToolbarSearchField();
        readonly TreeView tree = new TreeView { fixedItemHeight = 20, selectionType = SelectionType.Single };
        readonly VisualElement empty = EditorUi.Empty("No tag fits. Type a name below to add one.");
        readonly Func<GameplayTag, bool> isChecked;
        readonly string[] filter;
        bool expanded;

        /// <summary>A row was selected with the mouse or the arrow keys.</summary>
        public event Action<TagDatabase.Node> Selected;
        /// <summary>A row was double-clicked or Enter was pressed.</summary>
        public event Action<TagDatabase.Node> Chosen;
        /// <summary>A check box was changed.</summary>
        public event Action<GameplayTag, bool> Toggled;

        /// <param name="isChecked">State of the check boxes; null for a tree without them.</param>
        /// <param name="filter">Only these tags and everything below them; null for all.</param>
        public TagTree(Func<GameplayTag, bool> isChecked = null, string[] filter = null)
        {
            this.isChecked = isChecked;
            this.filter = filter;
            AddToClassList("tag-tree");
            search.RegisterValueChangedCallback(_ => Rebuild());
            search.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode == KeyCode.DownArrow) { tree.Focus(); e.StopPropagation(); } }, TrickleDown.TrickleDown);
            tree.AddToClassList("tool__list");
            tree.makeItem = MakeRow;
            tree.bindItem = BindRow;
            tree.selectionChanged += items => { if (items.FirstOrDefault() is TagDatabase.Node node) Selected?.Invoke(node); };
            tree.itemsChosen += items => { if (items.FirstOrDefault() is TagDatabase.Node node) Chosen?.Invoke(node); };
            Add(search);
            Add(tree);
            Add(empty);
            RegisterCallback<AttachToPanelEvent>(_ => { TagDatabase.Changed += Rebuild; Rebuild(); });
            RegisterCallback<DetachFromPanelEvent>(_ => TagDatabase.Changed -= Rebuild);
        }

        /// <summary>What is typed in the search field.</summary>
        public string SearchText => search.value;
        /// <summary>Puts the cursor in the search field.</summary>
        public void FocusSearch() => search.schedule.Execute(() => search.Focus());

        /// <summary>Selects a tag and scrolls to it.</summary>
        public void Select(GameplayTag tag)
        {
            if (!TagDatabase.Knows(tag)) return;
            tree.SetSelectionByIdWithoutNotify(new[] { tag.GetHashCode() });
            tree.ScrollToItemById(tag.GetHashCode());
        }

        VisualElement MakeRow()
        {
            var row = EditorUi.Box("tag-tree__row");
            if (isChecked != null)
            {
                var toggle = new Toggle();
                toggle.RegisterValueChangedCallback(e => { if (row.userData is TagDatabase.Node node) Toggled?.Invoke(node.tag, e.newValue); });
                row.Add(toggle);
            }
            row.Add(new Label { name = "name" });
            row.Add(new Label { name = "comment" });
            row.Q("name").AddToClassList("tag-tree__name");
            row.Q("comment").AddToClassList("tag-tree__comment");
            return row;
        }

        void BindRow(VisualElement row, int index)
        {
            var node = tree.GetItemDataForIndex<TagDatabase.Node>(index);
            row.userData = node;
            row.tooltip = node.comment.Length > 0 ? $"{node.tag}\n{node.comment}" : node.tag.Name;
            row.Q<Toggle>()?.SetValueWithoutNotify(isChecked(node.tag));
            row.Q<Label>("name").text = node.tag.ShortName;
            row.Q("name").EnableInClassList("tag-tree__name--implied", node.Implied);
            row.Q<Label>("comment").text = node.comment;
        }

        /// <summary>Shows the current list again.</summary>
        public void Rebuild()
        {
            string wanted = search.value?.Trim() ?? "";
            var items = Items(TagDatabase.Roots, wanted, false);
            tree.SetRootItems(items);
            tree.Rebuild();
            if (wanted.Length > 0 || !expanded) tree.ExpandAll();
            expanded = true;
            bool none = items.Count == 0;
            empty.style.display = none ? DisplayStyle.Flex : DisplayStyle.None;
            tree.style.display = none ? DisplayStyle.None : DisplayStyle.Flex;
        }

        List<TreeViewItemData<TagDatabase.Node>> Items(IEnumerable<TagDatabase.Node> nodes, string wanted, bool parentFits)
        {
            var items = new List<TreeViewItemData<TagDatabase.Node>>();
            foreach (var node in nodes)
            {
                bool fits = parentFits || node.tag.Name.IndexOf(wanted, StringComparison.OrdinalIgnoreCase) >= 0;
                var children = Items(node.children, wanted, fits);
                if ((fits && Allowed(node.tag)) || children.Count > 0) items.Add(new TreeViewItemData<TagDatabase.Node>(node.tag.GetHashCode(), node, children));
            }
            return items;
        }

        bool Allowed(GameplayTag tag) => filter == null || filter.Any(parent => tag.Matches(new GameplayTag(parent)));
    }

    /// <summary>Drop-down to choose one tag, or to check several.</summary>
    public class TagPicker : EditorWindow
    {
        TagTree tree;

        /// <summary>Opens below a field; closes once a tag was chosen.</summary>
        public static void PickOne(VisualElement below, GameplayTag current, string[] filter, Action<GameplayTag> picked)
        {
            var picker = CreateInstance<TagPicker>();
            var tree = new TagTree(null, filter);
            tree.Chosen += node => { picked(node.tag); picker.Close(); };
            // A click chooses; the arrow keys only move, and Enter chooses.
            tree.RegisterCallback<ClickEvent>(e => { if ((e.target as VisualElement)?.GetFirstOfType<TreeView>() != null && picker.last != null) { picked(picker.last.tag); picker.Close(); } });
            tree.Selected += node => picker.last = node;
            picker.Show(below, tree, name => { picked(new GameplayTag(name)); picker.Close(); });
            tree.schedule.Execute(() => tree.Select(current));
        }

        /// <summary>Opens below a field with check boxes; stays open until a click outside.</summary>
        public static void PickMany(VisualElement below, Func<GameplayTag, bool> isChecked, string[] filter, Action<GameplayTag, bool> toggled)
        {
            var picker = CreateInstance<TagPicker>();
            var tree = new TagTree(isChecked, filter);
            tree.Toggled += toggled;
            tree.Chosen += node => { toggled(node.tag, !isChecked(node.tag)); tree.Rebuild(); };
            picker.Show(below, tree, name => { toggled(new GameplayTag(name), true); tree.Rebuild(); });
        }

        TagDatabase.Node last;

        void Show(VisualElement below, TagTree content, Action<string> added)
        {
            tree = content;
            EditorUi.Style(rootVisualElement);
            var name = new TextField { tooltip = "Levels are separated by dots, for example State.Attacking" };
            name.textEdition.placeholder = "New tag, for example State.Attacking";
            var add = EditorUi.Button("Add", "Adds the tag to the project's tag library", () => { string text = name.value; if (TagDatabase.Add(text)) { name.value = ""; added(text); } });
            void Check() => add.SetEnabled(GameplayTag.IsValidName(name.value) && TagDatabase.Find(new GameplayTag(name.value)) is not { Implied: false });
            name.RegisterValueChangedCallback(_ => Check());
            Check();
            rootVisualElement.Add(EditorUi.Box("tag-picker", tree, EditorUi.Box("tag-picker__add", name, add)));
            var area = GUIUtility.GUIToScreenRect(below.worldBound);
            ShowAsDropDown(area, new Vector2(Mathf.Clamp(area.width, 280f, 460f), 340f));
            tree.FocusSearch();
        }
    }
}

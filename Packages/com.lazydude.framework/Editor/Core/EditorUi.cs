using System;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.EditorTools
{
    /// <summary>The look and the small elements that all LazyDude windows share.</summary>
    public static class EditorUi
    {
        /// <summary>Menu folder of every window.</summary>
        public const string Menu = "Tools/LazyDude/";
        const string StylePath = "Packages/com.lazydude.framework/Editor/Core/EditorUi.uss";

        /// <summary>Adds the shared styles; call it on the root of a window or a property drawer.</summary>
        public static void Style(VisualElement root)
        {
            root.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>(StylePath));
            root.AddToClassList(EditorGUIUtility.isProSkin ? "lazy-dark" : "lazy-light");
        }

        /// <summary>An element with USS classes and children.</summary>
        public static VisualElement Box(string classes, params VisualElement[] children)
        {
            var box = new VisualElement();
            foreach (string name in classes.Split(' ')) box.AddToClassList(name);
            foreach (var child in children) if (child != null) box.Add(child);
            return box;
        }

        /// <summary>Two panes with a border that can be dragged; its position is remembered under the key.</summary>
        public static TwoPaneSplitView Split(int fixedPane, float size, TwoPaneSplitViewOrientation orientation, string key, VisualElement first, VisualElement second)
        {
            var split = new TwoPaneSplitView(fixedPane, size, orientation) { viewDataKey = "lazydude-" + key };
            split.Add(first);
            split.Add(second);
            return split;
        }

        /// <summary>A label with USS classes.</summary>
        public static Label Text(string text, string classes)
        {
            var label = new Label(text);
            foreach (string name in classes.Split(' ')) label.AddToClassList(name);
            return label;
        }

        /// <summary>Title of a group of fields.</summary>
        public static Label Heading(string text) => Text(text, "tool__heading");
        /// <summary>A quiet line of help.</summary>
        public static Label Hint(string text) => Text(text, "tool__hint");
        /// <summary>Elements beside each other; buttons share the width.</summary>
        public static VisualElement Row(params VisualElement[] children) => Box("tool__row", children);
        /// <summary>A text button.</summary>
        public static Button Button(string text, string tooltip, Action click) => new Button(click) { text = text, tooltip = tooltip };

        /// <summary>A small button with one of the editor's own icons.</summary>
        public static Button IconButton(string icon, string tooltip, Action click)
        {
            var button = new Button(click) { tooltip = tooltip, focusable = false };
            button.AddToClassList("tool__icon-button");
            button.Add(new Image { image = EditorGUIUtility.IconContent(icon).image, pickingMode = PickingMode.Ignore });
            return button;
        }

        /// <summary>List row: a name with a detail at the right end.</summary>
        public static VisualElement ListItem() => Box("tool__list-item", new Label { name = "name" }, new Label { name = "detail" });

        /// <summary>Fills a <see cref="ListItem"/>.</summary>
        public static void Bind(VisualElement item, string name, string detail)
        {
            item.Q<Label>("name").text = name;
            item.Q<Label>("detail").text = detail;
        }

        /// <summary>The number of a part in the colour of its group; null for one without a label.</summary>
        public static Label Badge(PartLabel label)
        {
            if (label == null) return null;
            var badge = Text(label.number, "badge");
            badge.tooltip = label.says == "" ? label.title : $"{label.title}: {label.says}";
            var color = PartLabels.GroupOf(label)?.color ?? Color.gray;
            badge.style.backgroundColor = color;
            badge.style.color = color.grayscale > 0.45f ? new Color(0.08f, 0.08f, 0.08f) : Color.white;
            return badge;
        }

        /// <summary>Only the digits of a number, where there is no room for more; its tooltip says all.</summary>
        public static Label SmallBadge(PartLabel label)
        {
            var badge = Badge(label);
            if (badge == null) return null;
            badge.tooltip = $"{label.number} {badge.tooltip}";
            badge.text = label.number.Substring(label.number.IndexOf('_') + 1);
            badge.AddToClassList("badge--small");
            return badge;
        }

        /// <summary>Number and name of a part, to click on.</summary>
        internal static Button Chip(PartLabel label, Action<Button> click)
        {
            Button chip = null;
            chip = new Button(() => click(chip)) { tooltip = label.says };
            chip.AddToClassList("part-chip");
            chip.Add(Badge(label));
            chip.Add(new Label(label.title));
            return chip;
        }

        /// <summary>Says whether a class comes from a package or was written in this project.</summary>
        public static Label Origin(Type type)
        {
            string from = PartTypes.OriginOf(type);
            bool own = from == PartTypes.Project;
            var origin = Text(from, own ? "origin origin--own" : "origin");
            origin.tooltip = own ? $"Written in this project: {type.Name}" : $"Comes with {from}: {type.Name}";
            return origin;
        }

        /// <summary>A number that is taken over when the field is left or Enter is pressed.</summary>
        public static FloatField Number(string label, float value, Action<float> changed)
        {
            var field = new FloatField(label) { value = value, isDelayed = true };
            field.RegisterValueChangedCallback(e => changed(e.newValue));
            return field;
        }

        /// <summary>The field of a property, found by name.</summary>
        public static PropertyField Field(SerializedObject from, string name, string label = null) => new PropertyField(from.FindProperty(name), label) { name = name };

        /// <summary>A field with the number of the part that it is; the field alone when it is none.</summary>
        public static VisualElement Numbered(VisualElement field, PartLabel label)
        {
            if (label == null) return field;
            field.AddToClassList("numbered__field");
            return Box("numbered", field, Badge(label));
        }

        /// <summary>Shows an element only while something is so.</summary>
        public static void Show(VisualElement element, bool visible) => element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;

        /// <summary>A framed group of an Inspector: a title and its fields.</summary>
        public static VisualElement Section(string title, params VisualElement[] children)
        {
            var section = Box("section", Text(title, "section__title"));
            foreach (var child in children) section.Add(child);
            return section;
        }

        /// <summary>The same for a group that is a part with a number; null for one without.</summary>
        public static VisualElement Section(string title, PartLabel label, params VisualElement[] children)
        {
            var section = Section(title, children);
            if (label == null) return section;
            var name = section[0];
            name.RemoveFromHierarchy();
            section.Insert(0, Box("section__head", Badge(label), name));
            return section;
        }

        /// <summary>Opens a dropdown menu below a button.</summary>
        public static void DropDown(VisualElement below, params (string text, bool on, Action chosen)[] items)
        {
            var menu = new GenericMenu();
            foreach (var (text, on, chosen) in items)
                if (chosen == null) menu.AddDisabledItem(new GUIContent(text));
                else menu.AddItem(new GUIContent(text), on, () => chosen());
            menu.DropDown(below.worldBound);
        }

        /// <summary>Whole line that opens or shows an asset.</summary>
        public static Button AssetLink(string path)
        {
            var asset = AssetDatabase.LoadMainAssetAtPath(path);
            var button = new Button(() => { EditorGUIUtility.PingObject(asset); Selection.activeObject = asset; }) { tooltip = path };
            button.AddToClassList("tool__link");
            button.Add(new Image { image = AssetDatabase.GetCachedIcon(path) });
            button.Add(new Label(System.IO.Path.GetFileNameWithoutExtension(path)));
            return button;
        }

        /// <summary>What a list shows when there is nothing in it, with the one thing to do next.</summary>
        public static VisualElement Empty(string text, string action = null, Action click = null)
            => Box("tool__empty", Text(text, "tool__hint"), action == null ? null : Button(action, "", click));
    }
}

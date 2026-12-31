using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.EditorTools
{
    /// <summary>One line of the <see cref="PartPicker"/>.</summary>
    public sealed class PartChoice
    {
        /// <summary>The class; null for none at all.</summary>
        public Type Type;
        /// <summary>Its name, its explanation, and the heading that it stands below.</summary>
        public string Name = "", Says = "", Group = "";
        /// <summary>What speaks against it, in a few words; empty when nothing does. It cannot be chosen then.</summary>
        public string Not = "";
        /// <summary>It is what is chosen now.</summary>
        public bool IsNow;
        /// <summary>Its label; null for one without.</summary>
        public PartLabel Label;

        /// <summary>A class with its label, or by its name.</summary>
        /// <param name="kind">The base class, whose name the names in the menu do not repeat.</param>
        public static PartChoice Of(Type type, Type kind)
        {
            var label = PartLabels.Of(type);
            var group = label == null ? null : PartLabels.GroupOf(label);
            return new PartChoice { Type = type, Label = label, Name = label?.title ?? SubclassPicker.NameOf(type, kind), Says = label?.says ?? "", Group = group?.name ?? "" };
        }

        /// <summary>What it looks like; null when nobody has drawn it.</summary>
        internal PartPicture Picture => Label != null ? PartPictures.Of(Type) ?? PartPictures.Of(Label) : PartPictures.Of(Type);

        internal bool Has(string text) => text == "" || Name.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0 || Says.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0
            || Label != null && Label.number.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0 || Type != null && Type.Name.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    /// <summary>
    /// Drop-down to choose a kind of thing: what it does is said below its name, and typing finds it by name, number or
    /// explanation. The arrow keys move, Enter chooses.
    /// </summary>
    public sealed class PartPicker : EditorWindow
    {
        const float Width = 380f, Beside = 236f, Height = 400f, HeadHeight = 24f, RowHeight = 25f, TallRow = 41f, PictureRow = 43f;
        const string Rest = "Others";

        List<PartChoice> choices;
        Action<PartChoice> chosen;
        readonly List<(PartChoice choice, VisualElement row)> rows = new List<(PartChoice, VisualElement)>();
        ToolbarSearchField search;
        ScrollView list;
        PartPictureView picture;   // of the one that is marked; null when none has any
        Label heading, about;
        int at = -1;

        /// <summary>Opens below a button.</summary>
        /// <param name="choices">In the order in which the headings and what is below them appear; those without a heading come last.</param>
        public static void Show(VisualElement below, IEnumerable<PartChoice> choices, Action<PartChoice> chosen)
        {
            var picker = CreateInstance<PartPicker>();
            picker.Fill(choices, chosen);
            var area = GUIUtility.GUIToScreenRect(below.worldBound);
            float needs = 40f + picker.choices.Sum(c => c.Picture != null ? PictureRow : c.Says == "" && c.Not == "" ? RowHeight : TallRow) + picker.choices.Select(c => c.Group).Distinct().Count() * HeadHeight;
            picker.ShowAsDropDown(area, new Vector2(Mathf.Max(area.width, Width) + (picker.picture != null ? Beside : 0f), picker.picture != null ? Mathf.Clamp(needs, 250f, Height) : Mathf.Min(needs, Height)));
            picker.search.Focus();
        }

        /// <summary>The choices for a field of an asset: every class that fits, those with a number first. What the asset has no use for says why.</summary>
        internal static IEnumerable<PartChoice> For(Type kind, UnityEngine.Object asset)
        {
            var not = PartGate.For(asset);
            foreach (var choice in For(kind))
            {
                choice.Not = not(choice.Type) ?? "";
                yield return choice;
            }
        }

        /// <summary>The choices for a field: every class that fits, those with a number first.</summary>
        public static IEnumerable<PartChoice> For(Type kind) => SubclassPicker.TypesFor(kind).Select(t => PartChoice.Of(t, kind)).OrderBy(c => c.Label == null ? 1 : 0).ThenBy(c => c.Label?.number, StringComparer.Ordinal);

        internal void Fill(IEnumerable<PartChoice> from, Action<PartChoice> then)
        {
            (choices, chosen) = (from.ToList(), then);
            rootVisualElement.Clear();
            EditorUi.Style(rootVisualElement);
            search = new ToolbarSearchField { tooltip = "Finds it by name, number or explanation" };
            search.style.width = StyleKeyword.Auto;
            search.RegisterValueChangedCallback(_ => Build());
            list = new ScrollView();
            list.AddToClassList("tool__grow");
            var all = EditorUi.Box("part-picker__all", list);
            if (choices.Exists(c => c.Picture != null))
            {
                picture = new PartPictureView(null, true);
                all.Add(EditorUi.Box("part-picker__beside", picture, heading = EditorUi.Text("", "part-picker__title"), about = EditorUi.Text("", "part-picker__all-says")));
            }
            var root = EditorUi.Box("part-picker", search, all);
            // Before the field takes the arrow keys for itself.
            root.RegisterCallback<KeyDownEvent>(OnKey, TrickleDown.TrickleDown);
            rootVisualElement.Add(root);
            Build();
        }

        /// <summary>What is shown for a text, in its order.</summary>
        internal IReadOnlyList<PartChoice> Find(string text) { search.SetValueWithoutNotify(text); Build(); return rows.Select(r => r.choice).ToList(); }

        void Build()
        {
            list.Clear();
            rows.Clear();
            string text = (search.value ?? "").Trim();
            var fit = choices.Where(c => c.Has(text)).ToList();
            bool grouped = fit.Any(c => c.Group != "");
            foreach (var group in fit.GroupBy(c => c.Group).OrderBy(g => g.Key == "" && grouped && g.All(c => c.Type != null) ? 1 : 0))
            {
                if (grouped && (group.Key != "" || group.Any(c => c.Type != null))) list.Add(EditorUi.Text(group.Key == "" ? Rest : group.Key, "part-picker__group"));
                foreach (var choice in group) list.Add(Row(choice));
            }
            if (rows.Count == 0) list.Add(EditorUi.Hint(choices.Count == 0 ? "No class of this kind exists yet." : $"Nothing is called or does \"{text}\"."));
            Mark(rows.FindIndex(r => text != "" ? r.choice.Not == "" : r.choice.IsNow));
        }

        VisualElement Row(PartChoice choice)
        {
            var head = EditorUi.Box("part-picker__head", EditorUi.Badge(choice.Label), EditorUi.Text(choice.Name, "part-picker__name"), choice.Type == null ? null : EditorUi.Origin(choice.Type));
            string below = choice.Not != "" ? choice.Not : choice.Says;
            var words = EditorUi.Box("part-picker__words", head, below == "" ? null : EditorUi.Text(below, "part-picker__says"));
            var row = EditorUi.Box("part-picker__row", picture == null ? null : new PartPictureView(choice.Picture, false), words);
            row.EnableInClassList("part-picker__row--not", choice.Not != "");
            row.tooltip = choice.Not == "" ? choice.Says : $"{choice.Says}\n{choice.Not}";
            int index = rows.Count;
            row.RegisterCallback<PointerDownEvent>(e => { if (e.button == 0) Choose(choice); });
            row.RegisterCallback<PointerMoveEvent>(_ => { if (at != index) Mark(index, false); });
            rows.Add((choice, row));
            return row;
        }

        void Mark(int index, bool scroll = true)
        {
            at = index;
            for (int i = 0; i < rows.Count; i++) rows[i].row.EnableInClassList("part-picker__row--at", i == at);
            if (picture != null)
            {
                var choice = at >= 0 ? rows[at].choice : null;
                picture.Show(choice?.Picture);
                (heading.text, about.text) = (choice?.Name ?? "", choice == null ? "Point at one to see what it does." : choice.Not == "" ? choice.Says : $"{choice.Says}\n\n{choice.Not}");
            }
            if (at >= 0 && scroll) list.schedule.Execute(() => { if (at >= 0 && at < rows.Count) list.ScrollTo(rows[at].row); });
        }

        void OnKey(KeyDownEvent e)
        {
            int step = e.keyCode == KeyCode.DownArrow ? 1 : e.keyCode == KeyCode.UpArrow ? -1 : 0;
            if (step != 0 && rows.Count > 0) Mark(Mathf.Clamp(at + step, 0, rows.Count - 1));
            else if (e.keyCode is KeyCode.Return or KeyCode.KeypadEnter) { if (at >= 0) Choose(rows[at].choice); }
            else if (e.keyCode == KeyCode.Escape) Close();
            else return;
            e.StopPropagation();
            rootVisualElement.focusController?.IgnoreEvent(e);
        }

        internal void Choose(PartChoice choice)
        {
            if (choice.Not != "") return;
            var then = chosen;
            Close();
            then(choice);
        }
    }
}

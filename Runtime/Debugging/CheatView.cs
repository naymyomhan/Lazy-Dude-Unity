using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.Debugging
{
    /// <summary>
    /// The cheats as a list that is searched by typing. Arrow keys choose, Enter runs. A cheat that asks for a value
    /// shows a field for it first. Used by the menu in the game and by the editor window.
    /// </summary>
    public class CheatView : VisualElement
    {
        readonly TextField search = new TextField(), arguments = new TextField();
        readonly ListView list;
        readonly Label help = new Label(), result = new Label();
        List<CheatCommand> shown = new List<CheatCommand>();

        /// <summary>A cheat ran.</summary>
        public event Action<CheatCommand> Ran;
        /// <summary>Escape was pressed.</summary>
        public event Action Cancelled;

        /// <summary>Builds the list.</summary>
        public CheatView()
        {
            styleSheets.Add(DebugPageView.Styles);
            AddToClassList("cheats");
            search.textEdition.placeholder = "Search cheats…";
            search.AddToClassList("cheats__search");
            search.RegisterValueChangedCallback(_ => Refresh());
            search.RegisterCallback<KeyDownEvent>(OnKey, TrickleDown.TrickleDown);
            search.RegisterCallback<NavigationMoveEvent>(e => e.StopPropagation(), TrickleDown.TrickleDown);
            arguments.RegisterCallback<KeyDownEvent>(OnKey, TrickleDown.TrickleDown);
            arguments.AddToClassList("cheats__arguments");
            list = new ListView { fixedItemHeight = 24f, selectionType = SelectionType.Single, makeItem = MakeRow, bindItem = BindRow, focusable = false };
            list.AddToClassList("cheats__list");
            list.selectionChanged += _ => ShowChosen();
            help.AddToClassList("cheats__help");
            result.AddToClassList("cheats__result");
            Add(search);
            Add(list);
            Add(help);
            Add(arguments);
            Add(result);
            Refresh();
        }

        CheatCommand Chosen => list.selectedIndex >= 0 && list.selectedIndex < shown.Count ? shown[list.selectedIndex] : null;

        /// <summary>Empties the search and puts the cursor into it.</summary>
        public void Begin()
        {
            result.text = "";
            search.value = "";
            Refresh();
            schedule.Execute(() => search.Focus());
        }

        /// <summary>Shows what there is now; cheats come and go with what is loaded.</summary>
        public void Refresh()
        {
            var before = Chosen;
            shown = Cheats.Find(search.value);
            list.itemsSource = shown;
            list.Rebuild();
            list.selectedIndex = Mathf.Max(0, shown.IndexOf(before));
            ShowChosen();
        }

        VisualElement MakeRow()
        {
            var row = new VisualElement();
            row.AddToClassList("cheats__row");
            foreach (string part in new[] { "state", "name", "category", "key" })
            {
                var label = new Label { name = part };
                label.AddToClassList("cheats__" + part);
                row.Add(label);
            }
            row.RegisterCallback<ClickEvent>(_ => { list.selectedIndex = shown.IndexOf(row.userData as CheatCommand); Go(); });
            return row;
        }

        void BindRow(VisualElement row, int index)
        {
            var cheat = shown[index];
            row.userData = cheat;
            row.Q<Label>("state").text = !cheat.IsToggle ? "" : cheat.IsOn ? "ON" : "off";
            row.Q<Label>("state").EnableInClassList("cheats__state--on", cheat.IsOn);
            row.Q<Label>("name").text = cheat.Parameters.Length > 0 ? cheat.Name + "…" : cheat.Name;
            row.Q<Label>("category").text = cheat.Category;
            row.Q<Label>("key").text = cheat.Key;
        }

        void ShowChosen()
        {
            var cheat = Chosen;
            help.text = cheat != null ? cheat.Description : Cheats.All.Any() ? "No cheat has this name." : "Mark a static method with [Cheat], and it appears here.";
            bool asks = cheat != null && cheat.Parameters.Length > 0;
            arguments.style.display = asks ? DisplayStyle.Flex : DisplayStyle.None;
            if (!asks || arguments.userData == cheat) return;
            arguments.userData = cheat;
            arguments.label = cheat.Usage;
            arguments.value = cheat.DefaultArguments;
        }

        void OnKey(KeyDownEvent e)
        {
            switch (e.keyCode)
            {
                case KeyCode.DownArrow: Move(1); break;
                case KeyCode.UpArrow: Move(-1); break;
                case KeyCode.Escape: Cancelled?.Invoke(); break;
                case KeyCode.Return: case KeyCode.KeypadEnter:
                    if (ReferenceEquals(e.currentTarget, arguments)) Run(); else Go();
                    break;
                default: return;
            }
            e.StopImmediatePropagation();
            focusController?.IgnoreEvent(e);
        }

        void Move(int by)
        {
            if (shown.Count == 0) return;
            list.selectedIndex = (list.selectedIndex + by + shown.Count) % shown.Count;
            list.ScrollToItem(list.selectedIndex);
            search.Focus();
        }

        // Runs it, or asks for its values first.
        void Go()
        {
            if (Chosen == null) return;
            if (Chosen.Parameters.Length == 0) { Run(); return; }
            arguments.Focus();
            arguments.SelectAll();
        }

        void Run()
        {
            var cheat = Chosen;
            if (cheat == null) return;
            bool ran = cheat.TryRun(arguments.value, out string message);
            result.text = message;
            result.EnableInClassList("cheats__result--wrong", !ran);
            list.RefreshItems();
            if (ran) Ran?.Invoke(cheat);
        }
    }
}

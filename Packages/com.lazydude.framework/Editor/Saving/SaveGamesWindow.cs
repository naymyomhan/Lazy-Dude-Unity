using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.Saving.EditorTools
{
    /// <summary>The save games on this computer, and everything that is in them.</summary>
    class SaveGamesWindow : EditorWindow
    {
        List<SaveSlot> slots = new List<SaveSlot>();
        SaveSlot selected;
        string wanted = "";
        ListView list;
        VisualElement content, empty, details, playing;
        TextField newName;
        string search = "";

        [MenuItem(EditorUi.Menu + "Save Games")]
        static void Open() => GetWindow<SaveGamesWindow>("Save Games").minSize = new Vector2(620f, 320f);

        void OnEnable() => EditorApplication.playModeStateChanged += OnPlayMode;
        void OnDisable() => EditorApplication.playModeStateChanged -= OnPlayMode;
        void OnPlayMode(PlayModeStateChange change) => Refresh();
        void OnFocus() => Refresh();

        void CreateGUI()
        {
            EditorUi.Style(rootVisualElement);
            newName = new TextField { value = "Test", tooltip = "Name of the save game" };
            newName.style.flexGrow = 1f;
            newName.style.flexBasis = 0f;
            playing = EditorUi.Row(newName, EditorUi.Button("Save Now", "Saves the running game under this name.", SaveNow));
            list = new ListView { fixedItemHeight = 38f, makeItem = SlotItem, bindItem = Bind, selectionType = SelectionType.Single };
            list.AddToClassList("tool__list");
            list.selectionChanged += _ => { selected = list.selectedIndex >= 0 && list.selectedIndex < slots.Count ? slots[list.selectedIndex] : null; wanted = selected?.Name; ShowDetails(); };
            var folder = EditorUi.Button("Open Folder", SaveFiles.Folder, () => EditorUtility.RevealInFinder(SaveFiles.Folder));
            var left = EditorUi.Box("tool__pane", playing, list, folder);
            details = EditorUi.Box("tool__pane");
            content = EditorUi.Split(0, 250f, TwoPaneSplitViewOrientation.Horizontal, "save-games", left, details);
            empty = EditorUi.Empty("There are no save games yet. They appear here when the game calls SaveGame.Save, or when you save in Play Mode.", "Play", () => EditorApplication.isPlaying = true);
            rootVisualElement.Add(content);
            rootVisualElement.Add(empty);
            Refresh();
        }

        static VisualElement SlotItem()
        {
            var item = EditorUi.Box("problem", EditorUi.Box("problem__lines", new Label { name = "name" }, new Label { name = "place" }));
            item.Q("name").style.unityFontStyleAndWeight = FontStyle.Bold;
            return item;
        }

        void Bind(VisualElement item, int i)
        {
            var header = slots[i].Header;
            item.Q<Label>("name").text = slots[i].Name + (string.IsNullOrEmpty(header?.title) ? "" : $"  ·  {header.title}");
            item.Q<Label>("place").text = header == null ? "The file is damaged" : $"{header.SavedAt:d MMM yyyy, HH:mm}  ·  {header.scene}";
        }

        void Refresh()
        {
            if (content == null) return;
            slots = SaveFiles.List();
            bool any = slots.Count > 0 || Application.isPlaying;
            EditorUi.Show(content, any);
            EditorUi.Show(empty, !any);
            EditorUi.Show(playing, Application.isPlaying);
            list.itemsSource = slots;
            list.RefreshItems();
            int index = Mathf.Max(slots.FindIndex(s => s.Name == wanted), slots.Count > 0 ? 0 : -1);
            selected = index < 0 ? null : slots[index];
            list.SetSelectionWithoutNotify(index < 0 ? new int[0] : new[] { index });
            ShowDetails();
        }

        async void SaveNow()
        {
            try
            {
                string problem = await SaveGame.Save(newName.value, "Test");
                if (problem != null) EditorUtility.DisplayDialog("Save Games", problem, "OK");
                else wanted = newName.value;
            }
            catch (ArgumentException mistake) { EditorUtility.DisplayDialog("Save Games", mistake.Message, "OK"); }
            Refresh();
        }

        void LoadNow()
        {
            if (!SaveGame.Load(selected.Name, out string problem) || problem != null) EditorUtility.DisplayDialog("Save Games", problem, "OK");
        }

        void DeleteSelected()
        {
            if (!EditorUtility.DisplayDialog("Save Games", $"Delete the save game '{selected.Name}' and its backup? This cannot be undone.", "Delete", "Cancel")) return;
            SaveFiles.Delete(selected.Name);
            wanted = "";
            Refresh();
        }

        void ShowDetails()
        {
            details.Clear();
            if (selected == null) { details.Add(EditorUi.Empty("Save the running game to see what is in it.")); return; }
            var load = EditorUi.Button("Load", "Loads it into the running game and opens its scene.", LoadNow);
            load.SetEnabled(Application.isPlaying);
            details.Add(EditorUi.Row(load, EditorUi.Button("Delete", "Deletes it with its backup.", DeleteSelected)));
            if (!Application.isPlaying) details.Add(EditorUi.Hint("It can be loaded in Play Mode."));

            var data = SaveFiles.Read(selected.Name, out string problem);
            if (problem != null) details.Add(EditorUi.Text(problem, "required__note"));
            if (data == null) return;
            var header = data.header;
            details.Add(EditorUi.Hint($"{TimeSpan.FromSeconds(header.playSeconds):h\\:mm\\:ss} played  ·  version {header.version}  ·  {selected.Bytes / 1024f:0.#} KB  ·  {data.Records.Count} states  ·  {data.Gone.Count} gone"));

            var filter = new UnityEditor.UIElements.ToolbarSearchField { value = search, tooltip = "Find an object or a value" };
            filter.style.width = StyleKeyword.Auto;
            var states = new ScrollView();
            states.style.flexGrow = 1f;
            filter.RegisterValueChangedCallback(e => { search = e.newValue; ShowStates(states, data); });
            details.Add(filter);
            details.Add(states);
            ShowStates(states, data);
        }

        void ShowStates(VisualElement to, SaveData data)
        {
            to.Clear();
            var names = Resources.FindObjectsOfTypeAll<SavedObject>().Where(s => s.Id != "" && s.gameObject.scene.IsValid()).GroupBy(s => s.Id).ToDictionary(g => g.Key, g => g.First());
            foreach (var group in data.Records.GroupBy(r => r.id).OrderBy(g => g.Key == "" ? "" : NameOf(g.Key)))
            {
                var found = group.Where(r => Fits(NameOf(group.Key)) || Fits(r.key) || Fits(r.json)).ToList();
                if (found.Count == 0) continue;
                var section = EditorUi.Section(NameOf(group.Key));
                section.tooltip = group.Key;
                if (names.TryGetValue(group.Key, out var item)) section.Q<Label>().RegisterCallback<ClickEvent>(_ => { if (item) EditorGUIUtility.PingObject(item); });
                foreach (var record in found) section.Add(Row(record.key == "" ? "Active" : ObjectNames.NicifyVariableName(record.key), record.key == "" ? record.json : Pretty(record.json)));
                to.Add(section);
            }
            if (data.Gone.Count > 0 && (search == "" || data.Gone.Any(g => Fits(NameOf(g)))))
                to.Add(EditorUi.Section("Gone", data.Gone.Where(g => Fits(NameOf(g))).Select(g => (VisualElement)new Label(NameOf(g)) { tooltip = g }).ToArray()));

            // Only the open scenes know their objects by name.
            string NameOf(string id) => id == "" ? "Whole Game" : names.TryGetValue(id, out var known) ? known.name : $"Object {id.Substring(0, Mathf.Min(8, id.Length))}…";
            bool Fits(string text) => text.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        static VisualElement Row(string name, string value)
        {
            var title = new Label(name);
            title.style.width = 130f;
            title.style.flexShrink = 0f;
            title.style.opacity = 0.75f;
            var text = new Label(value);
            text.style.whiteSpace = WhiteSpace.Normal;
            text.style.flexShrink = text.style.flexGrow = 1f;
            text.selection.isSelectable = true;
            var row = EditorUi.Box("tool__row", title, text);
            row.style.marginBottom = 3f;
            return row;
        }

        // Without the signs of the format it reads as a list of values, and with the names of the assets in it.
        static string Pretty(string json)
        {
            if (json.Length < 2) return json;
            string text = json.Substring(1, json.Length - 2).Replace("\"", "").Replace(":", ": ").Replace(",", ", ");
            return Regex.Replace(text, "[0-9a-f]{32}", id => AssetDatabase.GUIDToAssetPath(id.Value) is { Length: > 0 } path ? Path.GetFileNameWithoutExtension(path) : id.Value);
        }
    }
}

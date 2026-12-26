using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LazyDude.EditorTools;
using LazyDude.Tags;
using LazyDude.Tags.EditorTools;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.Animation.EditorTools
{
    /// <summary>
    /// Brings animation FBX files into an <see cref="AnimationDatabase"/> and shows what was read from them. Footfalls
    /// found by the tool can be corrected on the timeline.
    /// </summary>
    public class ClipImportWindow : EditorWindow
    {
        static readonly Color LeftColor = new Color32(70, 130, 180, 255), RightColor = new Color32(190, 110, 60, 255);
        static readonly string[] Tracks = { "Left foot", "Right foot" };   // in the order of Foot

        [SerializeField] AnimationDatabase database;
        [SerializeField] string selected, footfallTag = "Event.Footstep", search = "";
        [SerializeField] int markerIndex = -1;

        readonly List<string> names = new List<string>();
        readonly Dictionary<string, (ClipKind kind, bool loop)> guesses = new Dictionary<string, (ClipKind, bool)>();
        AnimationFrame frame;
        ObjectField databaseField;
        ListView list;

        [MenuItem(EditorUi.Menu + "Animation Import", false, 20)]
        static void Open() => GetWindow<ClipImportWindow>("Animation Import").Show();

        ClipInfo Info => database ? database.clips.FirstOrDefault(c => c.name == selected) : null;
        bool HasFootfalls => Info?.kind is ClipKind.Cycle or ClipKind.Stop;

        void OnEnable()
        {
            Undo.undoRedoPerformed += Refresh;
            EditorApplication.projectChanged += Refresh;
        }

        void OnDisable()
        {
            Undo.undoRedoPerformed -= Refresh;
            EditorApplication.projectChanged -= Refresh;
            frame?.preview.Dispose();
        }

        void CreateGUI()
        {
            frame = new AnimationFrame(this);
            databaseField = new ObjectField { objectType = typeof(AnimationDatabase), tooltip = "The clips of one skeleton" };
            databaseField.RegisterValueChangedCallback(e => { database = (AnimationDatabase)e.newValue; selected = null; Refresh(); });
            var searchField = new ToolbarSearchField { value = search };
            searchField.style.width = StyleKeyword.Auto;
            searchField.RegisterValueChangedCallback(e => { search = e.newValue; Refresh(); });
            list = new ListView { itemsSource = names, fixedItemHeight = 22, selectionType = SelectionType.Single, makeItem = EditorUi.ListItem, bindItem = BindName };
            list.AddToClassList("tool__list");
            list.selectionChanged += items => { if (items.FirstOrDefault() is string name && name != selected) Select(name); };
            frame.list.Add(databaseField);
            frame.list.Add(EditorUi.Row(EditorUi.Button("Add FBX Files...", "Copies files into the clip folder", AddFiles), EditorUi.Button("Settings", "Skeleton, folder and recorded bones", () => Select(null))));
            frame.list.Add(searchField);
            frame.list.Add(list);

            frame.timeline.Selected += index => { markerIndex = index; BuildSide(); };
            frame.timeline.Moved += MoveMarker;
            frame.timeline.TrackMenu = (menu, track, time) =>
            {
                if (HasFootfalls) menu.AppendAction("Add Footfall", _ => AddMarker((Foot)track, time));
            };
            frame.timeline.ItemMenu = (menu, _) => menu.AppendAction("Remove", _ => RemoveMarker());
            frame.main.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode == KeyCode.Delete && markerIndex >= 0) RemoveMarker(); });
            Refresh();
        }

        void BindName(VisualElement element, int index)
        {
            var info = database.clips.FirstOrDefault(c => c.name == names[index]);
            EditorUi.Bind(element, names[index], info == null ? "new" : info.kind.ToString());
            element.EnableInClassList("anim__list-item--new", info == null);
        }

        /// <summary>Shows a clip, or the settings for null.</summary>
        public void Select(string name)
        {
            selected = name;
            markerIndex = -1;
            Refresh();
        }

        void Refresh()
        {
            if (list == null) return;
            if (!database) database = ClipImporter.Databases().FirstOrDefault();
            databaseField.SetValueWithoutNotify(database);
            names.Clear();
            bool ready = database && ClipImporter.Missing(database) == null;
            if (ready) names.AddRange(Directory.GetFiles(database.import.clipFolder, "*.fbx").Select(Path.GetFileNameWithoutExtension)
                .Where(n => n.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0).OrderBy(n => n));
            list.RefreshItems();
            int index = names.IndexOf(selected);
            if (index >= 0) list.SetSelectionWithoutNotify(new[] { index });
            else list.ClearSelection();
            frame.preview.SetCharacter(ready ? database.import.character : null);
            frame.preview.SetClip(Info);
            RefreshTimeline();
            BuildSide();
        }

        void RefreshTimeline()
        {
            frame.timeline.SetItems(Info?.length ?? 1f, Tracks, (Info?.markers ?? Array.Empty<SyncMarker>()).Select(m => new TimelineItem
            {
                label = "", tooltip = TimelineView.Clock(m.time), track = (int)m.foot, color = m.foot == Foot.Left ? LeftColor : RightColor, start = m.time,
            }), markerIndex);
            frame.transport.Refresh();
        }

        void BuildSide()
        {
            var side = frame.side;
            side.Clear();
            if (!database)
            {
                side.Add(EditorUi.Empty("An Animation Database keeps what gameplay needs to know about the clips of one skeleton.", "Create Database...", CreateDatabase));
                return;
            }
            if (string.IsNullOrEmpty(selected) || ClipImporter.Missing(database) != null) { BuildSettings(side); return; }
            if (!File.Exists(ClipImporter.PathOf(database, selected))) return;

            var info = Info;
            if (info == null && !guesses.ContainsKey(selected))
            {
                bool looks = selected.Contains("Loop") || selected.Contains("Idle");
                guesses[selected] = (ClipAnalyzer.Guess(ClipImporter.Read(database, selected), looks), looks);
            }
            var (kind, loop) = info != null ? (info.kind, info.loop) : guesses[selected];

            side.Add(EditorUi.Heading(selected));
            var kindField = new EnumField("Kind", kind) { tooltip = "Pose: root movement stays in the pose.\nCycle: footfalls.\nStop: remaining distance and footfalls.\nTurn: remaining turn angle.\nAction: moves the character with its root motion." };
            var loopField = new Toggle("Loop") { value = loop };
            side.Add(kindField);
            side.Add(loopField);
            side.Add(EditorUi.Button(info == null ? "Import" : "Import Again", "", () => Import((ClipKind)kindField.value, loopField.value)));
            if (info == null) return;

            side.Add(EditorUi.Heading("Read from the clip"));
            side.Add(new Label($"Length: {info.length:0.000} s"));
            info.SampleRoot(info.length, out var travel, out float turn);
            side.Add(new Label($"Root motion: {travel.magnitude:0.00} m, {turn:0.#}°"));
            if (info.remainingDistance.length > 0) side.Add(new Label($"Stops after {info.remainingDistance[0].value:0.00} m"));
            if (info.remainingTurnYaw.length > 0) side.Add(new Label($"Turns {info.remainingTurnYaw[0].value:0.#}°"));
            if (info.bonePaths.Length > 0) side.Add(new Label("Recorded: " + string.Join(", ", info.bonePaths.Select(p => ObjectNames.NicifyVariableName(p.bone.ToString())))));
            if (HasFootfalls) BuildFootfalls(side, info);
        }

        void BuildSettings(VisualElement side)
        {
            side.Add(EditorUi.Heading("Import Settings"));
            if (ClipImporter.Missing(database) is { } missing) side.Add(new HelpBox(missing, HelpBoxMessageType.Info));
            var serialized = new SerializedObject(database);
            foreach (SerializedProperty property in serialized.FindProperty(nameof(AnimationDatabase.import)))
            {
                if (property.depth != 1) continue;
                side.Add(new PropertyField(property.Copy()));
            }
            side.Bind(serialized);
            side.Add(EditorUi.Button("Apply", "Reads the clip folder again", Refresh));
        }

        void BuildFootfalls(VisualElement side, ClipInfo info)
        {
            side.Add(EditorUi.Heading("Footfalls"));
            var locked = new Toggle("Set by hand") { value = info.handMadeMarkers, tooltip = "Importing again keeps the footfalls." };
            locked.RegisterValueChangedCallback(e => Edit("Lock Footfalls", () => info.handMadeMarkers = e.newValue));
            side.Add(locked);
            var remove = EditorUi.Button("Remove", "Delete key", RemoveMarker);
            remove.SetEnabled(markerIndex >= 0);
            side.Add(EditorUi.Row(
                EditorUi.Button("Add Left", "At the playhead", () => AddMarker(Foot.Left, frame.timeline.Time)),
                EditorUi.Button("Add Right", "At the playhead", () => AddMarker(Foot.Right, frame.timeline.Time)), remove));
            var tag = new GameplayTagField("Event") { value = footfallTag, tooltip = "Sent to the ClipEvents component of the character" };
            var write = EditorUi.Button("Send It at Every Footfall", "Writes the events into the clip; its events with other tags stay", () =>
            {
                ClipImporter.WriteFootfalls(database, selected, new GameplayTag(footfallTag));
                Refresh();
            });
            write.SetEnabled(GameplayTag.IsValidName(footfallTag));
            tag.RegisterValueChangedCallback(e => { footfallTag = e.newValue; write.SetEnabled(GameplayTag.IsValidName(footfallTag)); });
            side.Add(tag);
            side.Add(write);
        }

        void CreateDatabase()
        {
            string path = EditorUtility.SaveFilePanelInProject("New Animation Database", "AnimationDatabase", "asset", "");
            if (path.Length == 0) return;
            AssetDatabase.CreateAsset(database = CreateInstance<AnimationDatabase>(), path);
            Refresh();
        }

        void Import(ClipKind kind, bool loop)
        {
            try { ClipImporter.Import(database, selected, kind, loop); }
            catch (InvalidDataException problem) { EditorUtility.DisplayDialog("Animation Import", problem.Message, "OK"); return; }
            BlendTreeSync.Run(database);
            Refresh();
        }

        void AddFiles()
        {
            if (!database || ClipImporter.Missing(database) != null) { Select(null); return; }
            string file = EditorUtility.OpenFilePanel("Animation FBX", "", "fbx");
            if (file.Length == 0) return;
            string name = Path.GetFileNameWithoutExtension(file), target = ClipImporter.PathOf(database, name);
            if (File.Exists(target) && !EditorUtility.DisplayDialog("Animation Import", $"{name} exists. Replace it?", "Replace", "Cancel")) return;
            File.Copy(file, target, true);
            AssetDatabase.Refresh();
            Select(name);
        }

        #region Footfalls
        void Edit(string what, Action change)
        {
            Undo.RecordObject(database, what);
            change();
            EditorUtility.SetDirty(database);
        }

        void ChangeMarkers(string what, Func<IEnumerable<SyncMarker>, IEnumerable<SyncMarker>> change)
        {
            var info = Info;
            Edit(what, () => { info.markers = change(info.markers).OrderBy(m => m.time).ToArray(); info.handMadeMarkers = true; });
            BlendTreeSync.Run(database);   // the first left footfall sets the cycle offset
            RefreshTimeline();
            BuildSide();
        }

        void AddMarker(Foot foot, float time) => ChangeMarkers("Add Footfall", markers => markers.Append(new SyncMarker { foot = foot, time = time }));

        void RemoveMarker()
        {
            int index = markerIndex;
            markerIndex = -1;
            ChangeMarkers("Remove Footfall", markers => markers.Where((_, i) => i != index));
        }

        void MoveMarker(int index, float start, float duration, bool finished)
        {
            if (!finished || Info.markers[index].time == start) return;
            var foot = Info.markers[index].foot;
            markerIndex = Info.markers.Count(m => m.time < start && !m.Equals(Info.markers[index]));
            ChangeMarkers("Move Footfall", markers => markers.Where((_, i) => i != index).Append(new SyncMarker { foot = foot, time = start }));
        }
        #endregion
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using LazyDude.EditorTools;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.Animation.EditorTools
{
    /// <summary>
    /// Edits a montage: sections on the left, picture and event tracks in the middle, the section and the selected
    /// event on the right.
    /// </summary>
    [NoAutoStaticsCleanup]
    public class MontageWindow : EditorWindow
    {
        const string EndOfMontage = "End";
        static AnimNotify copied;

        [SerializeField] MontageAsset montage;
        [SerializeField] int sectionIndex, notifyIndex = -1;

        readonly List<MontageSection> sections = new List<MontageSection>();
        VisualElement montageFields, sectionFields, notifyFields, problems, badges;
        string[] tracks = Array.Empty<string>();
        AnimationFrame frame;
        ObjectField assetField;
        ListView sectionList;
        ToolbarMenu addMenu;
        VisualElement sectionButtons;
        AnimationDatabase database;

        [MenuItem(EditorUi.Menu + "Montage Editor", false, 10)]
        static void Open() => GetWindow<MontageWindow>("Montage").Show();

        /// <summary>Opens the window with a montage.</summary>
        public static MontageWindow Open(MontageAsset asset)
        {
            var window = GetWindow<MontageWindow>("Montage");
            window.Load(asset);
            return window;
        }

        [OnOpenAsset]
        static bool OnOpenAsset(EntityId id, int line)
        {
            if (EditorUtility.EntityIdToObject(id) is not MontageAsset asset) return false;
            Open(asset);
            return true;
        }

        MontageSection Section => montage && sectionIndex >= 0 && sectionIndex < montage.sections.Length ? montage.sections[sectionIndex] : null;
        AnimNotify Notify => Section != null && notifyIndex >= 0 && notifyIndex < Section.notifies.Length ? Section.notifies[notifyIndex] : null;

        void OnEnable() => Undo.undoRedoPerformed += Refresh;

        void OnDisable()
        {
            Undo.undoRedoPerformed -= Refresh;
            frame?.preview.Dispose();
        }

        void CreateGUI()
        {
            frame = new AnimationFrame(this);
            montageFields = new VisualElement();
            sectionFields = new VisualElement();
            notifyFields = new VisualElement();
            problems = new VisualElement();
            badges = new VisualElement { pickingMode = PickingMode.Ignore };
            assetField = new ObjectField { objectType = typeof(MontageAsset), value = montage };
            assetField.RegisterValueChangedCallback(e => Load((MontageAsset)e.newValue));
            sectionList = new ListView
            {
                itemsSource = sections, fixedItemHeight = 22, selectionType = SelectionType.Single, reorderable = true,
                makeItem = EditorUi.ListItem, bindItem = (item, i) => EditorUi.Bind(item, sections[i].name, $"{sections[i].Length:0.00} s"),
            };
            sectionList.AddToClassList("tool__list");
            sectionList.selectionChanged += _ => { if (sectionList.selectedIndex >= 0 && sectionList.selectedIndex != sectionIndex) SelectSection(sectionList.selectedIndex); };
            sectionList.itemIndexChanged += (_, to) => { Edit("Move Section", () => montage.sections = sections.ToArray()); SelectSection(to); };
            sectionButtons = EditorUi.Row(
                EditorUi.Button("Add", "", AddSection), EditorUi.Button("Duplicate", "", DuplicateSection), EditorUi.Button("Remove", "", RemoveSection));
            frame.list.Add(assetField);
            frame.list.Add(montageFields);
            frame.list.Add(EditorUi.Heading("Sections"));
            frame.list.Add(sectionList);
            frame.list.Add(sectionButtons);

            addMenu = new ToolbarMenu { text = "Add Event", tooltip = "Adds an event at the playhead. Right-click a track to add one there." };
            addMenu.AddToClassList("transport__add");
            foreach (var kind in NotifyTypes.All) addMenu.menu.AppendAction(kind.name, _ => AddNotify(kind.type, frame.timeline.Time));
            frame.transport.Insert(frame.transport.childCount - 1, addMenu);

            frame.timeline.Selected += index => { notifyIndex = index; BuildNotifyFields(); };
            frame.timeline.Moved += MoveNotify;
            frame.preview.WarpTargetMoved += BuildNotifyFields;
            frame.timeline.TimeChanged += ShowBadges;
            frame.timeline.TrackMenu = BuildTrackMenu;
            frame.timeline.ItemMenu = BuildItemMenu;
            badges.AddToClassList("badges");
            frame.preview.Add(badges);

            frame.side.Add(problems);
            frame.side.Add(sectionFields);
            frame.side.Add(notifyFields);

            frame.main.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode == KeyCode.Delete) RemoveNotify(); });
            frame.main.RegisterCallback<ValidateCommandEvent>(e => { if (CommandOf(e.commandName) != null) e.StopPropagation(); });
            frame.main.RegisterCallback<ExecuteCommandEvent>(e => { if (CommandOf(e.commandName) is { } command) { command(); e.StopPropagation(); } });
            Refresh();
        }

        /// <summary>Shows another montage.</summary>
        public void Load(MontageAsset asset)
        {
            montage = asset;
            SelectSection(0);
        }

        /// <summary>Shows a section by its place in the list.</summary>
        public void SelectSection(int index)
        {
            sectionIndex = index;
            notifyIndex = -1;
            Refresh();
        }

        /// <summary>Every edit goes through here, so it can be undone and is saved with the project.</summary>
        void Edit(string what, Action change)
        {
            Undo.RegisterCompleteObjectUndo(montage, what);
            change();
            EditorUtility.SetDirty(montage);
        }

        #region Building the view
        void Refresh()
        {
            if (sectionList == null) return;
            assetField.SetValueWithoutNotify(montage);
            sections.Clear();
            if (montage) sections.AddRange(montage.sections);
            sectionList.RefreshItems();
            if (Section != null) sectionList.SetSelectionWithoutNotify(new[] { sectionIndex });
            sectionButtons.SetEnabled(montage);
            ShowCharacter();
            BuildMontageFields();
            BuildSectionFields();
            frame.preview.SetClip(Section == null ? null : database ? database.Find(Section.clip) ?? Unknown(Section) : Unknown(Section));
            RefreshTimeline();
            BuildNotifyFields();
        }

        // A clip that was never imported is shown where it stands.
        static ClipInfo Unknown(MontageSection section) => new ClipInfo { clip = section.clip, length = section.end };

        void ShowCharacter()
        {
            if (!montage) { frame.preview.SetCharacter(null); return; }
            var character = montage.previewCharacter ? montage.previewCharacter : MontageChecks.Users(montage).FirstOrDefault();
            database = MontageChecks.DatabaseOf(montage, character);
            if (!character && database) character = database.import.character;
            frame.preview.SetCharacter(character, montage.previewItem, montage.previewSocket);
        }

        void RefreshTimeline()
        {
            var notifies = Section?.notifies.Where(n => n != null).ToArray() ?? Array.Empty<AnimNotify>();
            frame.preview.SetSection(Section);
            // Only the tracks in use, in a fixed order, and one more row to add other kinds.
            var used = notifies.Select(n => NotifyTypes.Of(n).track).Distinct().OrderBy(t => t).ToList();
            used.Add("Right-click to add");
            tracks = used.ToArray();
            frame.timeline.SetItems(Section?.end ?? 1f, tracks, (Section?.notifies ?? Array.Empty<AnimNotify>()).Select(Item), notifyIndex);
            frame.timeline.Start = Section?.start ?? 0f;
            frame.timeline.SetBlend(!montage ? 0f : Section is { ownBlend: true } ? Section.blendIn : montage.blendIn, montage && !montage.holdAtEnd ? montage.blendOut : 0f);
            frame.timeline.SetEnabled(Section != null);
            addMenu.SetEnabled(Section != null);

            var sweeps = notifies.OfType<ISweepNotify>().ToArray();
            frame.preview.ShowSweeps(sweeps.OfType<AnimNotifyState>().Select(s => (s.time, s.End)), sweeps.Length > 0 ? sweeps[0].Edge : default);
            frame.transport.Refresh();
            BuildProblems();
        }

        TimelineItem Item(AnimNotify notify)
        {
            if (notify == null) return new TimelineItem { label = "Missing class", tooltip = "The class of this event is gone.", track = tracks.Length - 1, color = Color.red };
            var kind = NotifyTypes.Of(notify);
            var window = notify as AnimNotifyState;
            return new TimelineItem
            {
                label = NotifyTypes.Label(notify), track = Array.IndexOf(tracks, kind.track), color = kind.color,
                tooltip = $"{kind.name}\n{TimelineView.Clock(notify.time)}" + (window != null ? $"\nlasts {TimelineView.Clock(window.duration)}" : ""),
                start = notify.time, duration = window?.duration ?? 0f, window = window != null,
            };
        }

        /// <summary>Names the windows that are open at the playhead, on top of the picture.</summary>
        void ShowBadges(float time)
        {
            badges.Clear();
            if (Section == null) return;
            foreach (var window in Section.notifies.OfType<AnimNotifyState>().Where(w => time >= w.time && time <= w.End))
            {
                var badge = EditorUi.Text(NotifyTypes.Label(window), "badge");
                badge.pickingMode = PickingMode.Ignore;
                badge.style.backgroundColor = NotifyTypes.Of(window).color;
                badges.Add(badge);
            }
        }

        void BuildTrackMenu(DropdownMenu menu, int track, float time)
        {
            if (Section == null) return;
            // A track offers its own kinds first; the last row offers all.
            foreach (var kind in NotifyTypes.All)
                if (track == tracks.Length - 1 || kind.track == tracks[track]) menu.AppendAction($"Add {kind.name}", _ => AddNotify(kind.type, time));
            if (copied == null) return;
            menu.AppendSeparator();
            menu.AppendAction($"Paste {NotifyTypes.Label(copied)}", _ => Paste(time));
        }

        void BuildItemMenu(DropdownMenu menu, int index)
        {
            if (Notify != null)
            {
                menu.AppendAction("Copy", _ => copied = NotifyTypes.Clone(Notify));
                float duration = Notify is AnimNotifyState window ? window.duration : 0f;
                menu.AppendAction("Move to Playhead", _ => MoveNotify(index, Mathf.Clamp(frame.timeline.Time, Section.start, Section.end - duration), duration, true));
            }
            menu.AppendAction("Remove", _ => RemoveNotify());
        }

        void BuildMontageFields()
        {
            montageFields.Clear();
            if (!montage) { montageFields.Add(EditorUi.Hint("Choose a montage above, or double-click one in the Project window.")); return; }
            var serialized = new SerializedObject(montage);
            var fields = new VisualElement();   // an element can be bound to one montage only
            montageFields.Add(fields);
            foreach (string field in new[] { nameof(MontageAsset.mask), nameof(MontageAsset.blendIn), nameof(MontageAsset.blendOut), nameof(MontageAsset.holdAtEnd) })
                fields.Add(new PropertyField(serialized.FindProperty(field)));
            var picture = new Foldout { text = "Picture", value = false, viewDataKey = "lazydude-montage-picture" };
            foreach (string field in new[] { nameof(MontageAsset.previewCharacter), nameof(MontageAsset.previewItem), nameof(MontageAsset.previewSocket) })
                picture.Add(new PropertyField(serialized.FindProperty(field), field switch { nameof(MontageAsset.previewCharacter) => "Character", nameof(MontageAsset.previewItem) => "Item", _ => "Socket" }));
            fields.Add(picture);
            fields.Bind(serialized);
            fields.TrackSerializedObjectValue(serialized, _ => { ShowCharacter(); frame.preview.SetClip(database && Section != null ? database.Find(Section.clip) ?? Unknown(Section) : null); RefreshTimeline(); });
        }

        void BuildSectionFields()
        {
            sectionFields.Clear();
            if (Section == null) return;
            sectionFields.Add(EditorUi.Heading("Section"));
            var name = new TextField("Name") { value = Section.name, isDelayed = true };
            name.RegisterValueChangedCallback(e => { RenameSection(e.newValue); Refresh(); });
            var clip = new ObjectField("Clip") { objectType = typeof(AnimationClip), value = Section.clip };
            clip.RegisterValueChangedCallback(e =>
            {
                var chosen = (AnimationClip)e.newValue;
                Edit("Change Clip", () => { Section.clip = chosen; if (chosen) (Section.start, Section.end) = (0f, chosen.length); });
                Refresh();
            });
            var names = montage.sections.Select(s => s.name).Prepend(EndOfMontage).ToList();
            var next = new DropdownField("Then", names, Mathf.Max(0, names.IndexOf(Section.next))) { tooltip = "What follows by itself. The section's own name repeats it." };
            next.RegisterValueChangedCallback(e => { Edit("Change Next Section", () => Section.next = e.newValue == EndOfMontage ? "" : e.newValue); BuildProblems(); });
            sectionFields.Add(name);
            sectionFields.Add(clip);
            sectionFields.Add(EditorUi.Number("From (s)", Section.start, v => { Edit("Change Start", () => Section.start = Mathf.Clamp(v, 0f, Section.end)); Refresh(); }));
            sectionFields.Add(EditorUi.Number("To (s)", Section.end, v => { Edit("Change End", () => Section.end = Mathf.Clamp(v, Section.start, Section.clip ? Section.clip.length : v)); Refresh(); }));
            sectionFields.Add(EditorUi.Number("Speed", Section.rate, v => { Edit("Change Speed", () => Section.rate = Mathf.Max(0.01f, v)); BuildSectionFields(); }));
            var ownBlend = new Toggle("Own Blend In") { value = Section.ownBlend, tooltip = "How fast the pose changes to this section. Off: with the blend of the montage." };
            ownBlend.AddToClassList(Toggle.alignedFieldUssClassName);
            ownBlend.RegisterValueChangedCallback(e => { Edit("Change Blend", () => { Section.ownBlend = e.newValue; if (e.newValue) Section.blendIn = montage.blendIn; }); Refresh(); });
            sectionFields.Add(ownBlend);
            if (Section.ownBlend) sectionFields.Add(EditorUi.Number("Blend In (s)", Section.blendIn, v => { Edit("Change Blend", () => Section.blendIn = Mathf.Max(0f, v)); Refresh(); }));
            sectionFields.Add(next);
        }

        void BuildNotifyFields()
        {
            notifyFields.Clear();
            if (Section == null) return;
            notifyFields.Add(EditorUi.Heading("Event"));
            var notify = Notify;
            if (notify == null)
            {
                if (notifyIndex < 0) notifyFields.Add(EditorUi.Hint("Click an event on the timeline, or right-click a track to add one."));
                else notifyFields.Add(EditorUi.Button("Remove", "The class of this event is gone", RemoveNotify));
                return;
            }

            var kind = NotifyTypes.Of(notify);
            notifyFields.Add(EditorUi.Text(kind.name, "anim__kind"));
            if (kind.description.Length > 0) notifyFields.Add(EditorUi.Hint(kind.description));
            notifyFields.Add(EditorUi.Number("Time (s)", notify.time, v => MoveNotify(notifyIndex, Mathf.Clamp(v, Section.start, Section.end), Notify is AnimNotifyState w ? w.duration : 0f, true)));
            if (notify is AnimNotifyState window)
                notifyFields.Add(EditorUi.Number("Duration (s)", window.duration, v => MoveNotify(notifyIndex, Notify.time, Mathf.Max(v, AnimNotifyState.Shortest), true)));

            var serialized = new SerializedObject(montage);
            var property = serialized.FindProperty(nameof(MontageAsset.sections)).GetArrayElementAtIndex(sectionIndex)
                .FindPropertyRelative(nameof(MontageSection.notifies)).GetArrayElementAtIndex(notifyIndex);
            var fields = new VisualElement();   // an element can be bound to one montage only
            notifyFields.Add(fields);
            var end = property.GetEndProperty();
            for (bool more = property.NextVisible(true); more && !SerializedProperty.EqualContents(property, end); more = property.NextVisible(false))
                if (property.name != nameof(AnimNotify.time) && property.name != nameof(AnimNotifyState.duration)) fields.Add(new PropertyField(property.Copy()));
            fields.Bind(serialized);
            fields.TrackSerializedObjectValue(serialized, _ => RefreshTimeline());
            notifyFields.Add(EditorUi.Button("Remove", "Delete key", RemoveNotify));
            if (notify is MotionWarpWindow warp) AddWarpTry(warp);
        }

        /// <summary>A target only for the picture, to see how the window bends the movement.</summary>
        void AddWarpTry(MotionWarpWindow warp)
        {
            notifyFields.Add(EditorUi.Heading("Try a Target"));
            var preview = frame.preview;
            var on = new Toggle("Show") { value = preview.WarpShown, tooltip = "Plays the section with a target. It is only for the picture and is not saved." };
            on.AddToClassList(Toggle.alignedFieldUssClassName);
            on.RegisterValueChangedCallback(e => preview.ShowWarp(e.newValue));
            notifyFields.Add(on);
            if (!preview.WarpShown) return;
            if (!preview.TryGetWarpTarget(warp.target, out var target)) { notifyFields.Add(EditorUi.Hint("Name the target first.")); return; }
            var place = target.position;
            float yaw = Mathf.DeltaAngle(0f, target.rotation.eulerAngles.y);
            void Move(Vector3 position, float angle) { preview.SetWarpTarget(warp.target, position, angle); BuildNotifyFields(); }
            notifyFields.Add(EditorUi.Number("Right (m)", place.x, v => Move(new Vector3(v, place.y, place.z), yaw)));
            notifyFields.Add(EditorUi.Number("Ahead (m)", place.z, v => Move(new Vector3(place.x, place.y, v), yaw)));
            notifyFields.Add(EditorUi.Number("Height (m)", place.y, v => Move(new Vector3(place.x, v, place.z), yaw)));
            notifyFields.Add(EditorUi.Number("Direction", yaw, v => Move(place, v)));
            notifyFields.Add(EditorUi.Hint("Or drag the ring in the picture. Grey: the clip's own way. Purple: with the target."));
        }

        void BuildProblems()
        {
            problems.Clear();
            if (!montage) return;
            foreach (string problem in MontageChecks.Problems(montage, database)) problems.Add(new HelpBox(problem, HelpBoxMessageType.Error));
        }
        #endregion

        #region Edits
        string UniqueName(string wanted) => ObjectNames.GetUniqueName(montage.sections.Select(s => s.name).ToArray(), wanted);

        void AddSection()
        {
            var clip = Section?.clip;
            Edit("Add Section", () => montage.sections = montage.sections.Append(new MontageSection { name = UniqueName("Section"), clip = clip, end = clip ? clip.length : 1f }).ToArray());
            SelectSection(montage.sections.Length - 1);
        }

        void DuplicateSection()
        {
            if (Section == null) return;
            var copy = new MontageSection
            {
                name = UniqueName(Section.name), clip = Section.clip, start = Section.start, end = Section.end, rate = Section.rate, next = Section.next,
                ownBlend = Section.ownBlend, blendIn = Section.blendIn,
                notifies = Section.notifies.Where(n => n != null).Select(NotifyTypes.Clone).ToArray(),
            };
            Edit("Duplicate Section", () => montage.sections = montage.sections.Append(copy).ToArray());
            SelectSection(montage.sections.Length - 1);
        }

        void RemoveSection()
        {
            if (Section == null) return;
            Edit("Remove Section", () => montage.sections = montage.sections.Where((_, i) => i != sectionIndex).ToArray());
            SelectSection(Mathf.Max(0, sectionIndex - 1));
        }

        void RenameSection(string name)
        {
            string old = Section.name;
            Edit("Rename Section", () =>
            {
                Section.name = name;
                foreach (var section in montage.sections) if (section.next == old) section.next = name;
            });
        }

        Action CommandOf(string name) => name switch
        {
            "Copy" when Notify != null => () => copied = NotifyTypes.Clone(Notify),
            "Paste" when copied != null && Section != null => () => Paste(frame.timeline.Time),
            _ => null,
        };

        void Paste(float time)
        {
            var notify = NotifyTypes.Clone(copied);
            notify.time = time;
            Insert(notify, "Paste Event");
        }

        /// <summary>Adds an event to the shown section and selects it.</summary>
        public void AddNotify(Type type, float time)
        {
            if (Section == null) return;
            var notify = (AnimNotify)Activator.CreateInstance(type);
            notify.time = time;
            Insert(notify, "Add Event");
        }

        void Insert(AnimNotify notify, string what)
        {
            if (notify is AnimNotifyState window)
            {
                window.duration = Mathf.Min(window.duration, Section.Length);
                window.time = Mathf.Min(window.time, Section.end - window.duration);   // a window has to end inside the section
            }
            notify.time = Mathf.Max(notify.time, Section.start);
            Edit(what, () => Section.notifies = Section.notifies.Append(notify).ToArray());
            SortNotifies(notify);
        }

        void RemoveNotify()
        {
            if (Section == null || notifyIndex < 0) return;
            Edit("Remove Event", () => Section.notifies = Section.notifies.Where((_, i) => i != notifyIndex).ToArray());
            notifyIndex = -1;
            RefreshTimeline();
            BuildNotifyFields();
        }

        void MoveNotify(int index, float start, float duration, bool finished)
        {
            var notify = Section.notifies[index];
            if (notify == null) return;
            var window = notify as AnimNotifyState;
            if (notify.time != start || (window != null && window.duration != duration))
                Edit("Move Event", () => { notify.time = start; if (window != null) window.duration = duration; });
            if (finished) SortNotifies(notify);
        }

        // They fire in the order of the list, so it has to be the order of time.
        void SortNotifies(AnimNotify selected)
        {
            Section.notifies = Section.notifies.OrderBy(n => n?.time ?? 0f).ToArray();
            EditorUtility.SetDirty(montage);
            notifyIndex = Array.IndexOf(Section.notifies, selected);
            RefreshTimeline();
            BuildNotifyFields();
        }
        #endregion
    }
}

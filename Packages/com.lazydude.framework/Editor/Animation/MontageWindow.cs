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
    /// event on the right. The middle shows the whole run that the section belongs to, all sections that follow each
    /// other by themselves, in the seconds that a player sees.
    /// </summary>
    [NoAutoStaticsCleanup]
    public class MontageWindow : EditorWindow
    {
        const string EndOfMontage = "End", SectionsRow = "Sections";
        static readonly Color SectionColor = new Color(0.36f, 0.42f, 0.5f), OtherSectionColor = new Color(0.29f, 0.35f, 0.43f);
        static AnimNotify copied;

        [SerializeField] MontageAsset montage;
        [SerializeField] int sectionIndex, notifyIndex = -1;
        [SerializeField] string runFrom;   // several runs may share a section: the one that was looked at last

        readonly List<MontageSection> sections = new List<MontageSection>();
        VisualElement montageFields, sectionFields, notifyFields, problems, badges;
        string[] tracks = Array.Empty<string>();
        List<PlayedSection> run = new List<PlayedSection>();
        readonly List<(int section, int notify)> places = new List<(int, int)>();   // what each bar stands for; notify -1: the section itself
        MontageAsset shown;
        GameObject character;
        bool knowsCharacter;
        AnimationFrame frame;
        ObjectField assetField;
        ListView sectionList;
        Button addMenu;
        PartReader reader = new PartReader(Array.Empty<PartLabel>());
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

        PlayedSection? Part => Section is { } section && run.FindIndex(p => p.Section == section) is >= 0 and var at ? run[at] : null;

        void OnEnable()
        {
            Undo.undoRedoPerformed += Refresh;
            EditorApplication.projectChanged += ForgetCharacter;
        }

        void ForgetCharacter() => knowsCharacter = false;

        void OnDisable()
        {
            Undo.undoRedoPerformed -= Refresh;
            EditorApplication.projectChanged -= ForgetCharacter;
            frame?.preview.Dispose();
        }

        void CreateGUI()
        {
            (frame, shown) = (new AnimationFrame(this, time => frame.preview.PoseRun(time)), null);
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
                makeItem = EditorUi.ListItem, bindItem = (item, i) =>
                {
                    // One that follows another is a later part of the same movement.
                    EditorUi.Bind(item, (MontageChecks.Before(montage, sections[i].name) == null ? "" : "    ↳ ") + sections[i].name, $"{sections[i].Length / sections[i].rate:0.00} s");
                    item.tooltip = sections[i].next == "" ? null : $"{sections[i].next} follows by itself.";
                },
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

            addMenu = new Button(() => PartPicker.Show(addMenu, NotifyTypes.Choices(), choice => AddAt(choice.Type, frame.timeline.Time))) { text = "Add Event", tooltip = "Adds an event at the playhead. Right-click a track to add one there." };
            addMenu.AddToClassList("transport__add");
            frame.transport.Insert(frame.transport.ToolsAt, addMenu);

            frame.timeline.Selected += Choose;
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
            (montage, runFrom) = (asset, null);
            SelectSection(0);
        }

        /// <summary>Shows a section by its place in the list.</summary>
        public void SelectSection(int index)
        {
            sectionIndex = index;
            notifyIndex = -1;
            Refresh();
            if (Part is { } part && frame != null) frame.timeline.SetTime(part.Begins, true);
        }

        /// <summary>What was clicked on the timeline: an event, a section, or nothing.</summary>
        void Choose(int index)
        {
            int before = sectionIndex;
            if (index >= 0) (sectionIndex, notifyIndex) = places[index];
            else notifyIndex = -1;
            if (sectionIndex != before)
            {
                sectionList.SetSelectionWithoutNotify(new[] { sectionIndex });
                BuildSectionFields();
            }
            BuildNotifyFields();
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
            if (shown != montage || !montage)
            {
                (shown, knowsCharacter) = (montage, false);
                BuildMontageFields();
            }
            ShowCharacter();
            BuildSectionFields();
            RefreshTimeline();
            BuildNotifyFields();
        }

        // A clip that was never imported is shown where it stands.
        ClipInfo InfoOf(AnimationClip clip) => (database ? database.Find(clip) : null) ?? new ClipInfo { clip = clip, length = clip ? clip.length : 0f };

        void ShowCharacter()
        {
            if (!montage) { frame.preview.SetCharacter(null); return; }
            var chosen = montage.previewCharacter;
            if (!knowsCharacter || chosen && chosen != character)
            {
                character = chosen ? chosen : MontageChecks.Users(montage).FirstOrDefault();
                database = MontageChecks.DatabaseOf(montage, character);
                if (!character && database) character = database.import.character;
                knowsCharacter = true;
            }
            frame.preview.SetCharacter(character, montage.previewItem, montage.previewSocket);
        }

        void ShowChange()
        {
            if (frame.timeline.IsDragging) { frame.timeline.schedule.Execute(ShowChange).StartingIn(100); return; }
            ShowCharacter();
            RefreshTimeline();
        }

        // Its class, or a value of it, such as the tag of a tag window.
        List<PartLabel> PartsOf(AnimNotify notify) => reader.In(notify).Select(f => f.Label).Distinct().ToList();

        void RefreshTimeline()
        {
            reader = new PartReader(PartLabels.All.SelectMany(a => a.labels));
            string before = runFrom;
            run = Section == null ? new List<PlayedSection>() : MontageChecks.RunOf(montage, Section.name, runFrom);
            runFrom = run.Count == 0 ? null : run[0].Section.name;
            frame.preview.ShowRun(run, InfoOf);
            // Only the tracks in use, in a fixed order, and one more row to add other kinds.
            var used = run.SelectMany(p => p.Section.notifies).Where(n => n != null).Select(n => NotifyTypes.Of(n).track).Distinct().OrderBy(t => t).ToList();
            used.Insert(0, SectionsRow);
            used.Add("Right-click to add");
            tracks = used.ToArray();

            places.Clear();
            var items = new List<TimelineItem>();
            for (int i = 0; i < run.Count; i++)
            {
                var (section, place) = (run[i].Section, Array.IndexOf(montage.sections, run[i].Section));
                places.Add((place, -1));
                items.Add(new TimelineItem
                {
                    label = section.rate == 1f ? section.name : $"{section.name}  ×{section.rate:0.##}", tooltip = $"Section {section.name}\n{section.start:0.00} to {section.end:0.00} s of {(section.clip ? section.clip.name : "no clip")}\nClick it to change its clip and its speed.",
                    color = i % 2 == 0 ? SectionColor : OtherSectionColor, start = run[i].Begins, duration = run[i].Ends - run[i].Begins, window = true, still = true,
                });
                for (int n = 0; n < section.notifies.Length; n++) { places.Add((place, n)); items.Add(Item(section.notifies[n], run[i])); }
            }
            frame.timeline.SetItems(run.Count == 0 ? 1f : run[^1].Ends, tracks, items, places.IndexOf((sectionIndex, notifyIndex)), before == runFrom);
            frame.timeline.SetBlend(!montage ? 0f : run.Count > 0 && run[0].Section.ownBlend ? run[0].Section.blendIn : montage.blendIn, montage && !montage.holdAtEnd ? montage.blendOut : 0f);
            frame.timeline.SetEnabled(Section != null);
            addMenu.SetEnabled(Section != null);

            frame.transport.Refresh();
            BuildProblems();
        }

        TimelineItem Item(AnimNotify notify, PlayedSection part)
        {
            if (notify == null) return new TimelineItem { label = "Missing class", tooltip = "The class of this event is gone.", track = tracks.Length - 1, color = Color.red, start = part.Begins, still = true };
            var kind = NotifyTypes.Of(notify);
            var label = PartsOf(notify).FirstOrDefault();
            var window = notify as AnimNotifyState;
            float begins = part.TimeOf(notify.time), lasts = window == null ? 0f : part.TimeOf(window.End) - begins;
            return new TimelineItem
            {
                label = label == null ? NotifyTypes.Label(notify) : $"{label.number}  {NotifyTypes.Label(notify)}", track = Array.IndexOf(tracks, kind.track), color = kind.color,
                tooltip = (label == null ? "" : label + "\n") + $"{kind.name}, section {part.Section.name}\n{TimelineView.Clock(begins)}" + (window != null ? $"\nlasts {TimelineView.Clock(lasts)}" : ""),
                start = begins, duration = lasts, window = window != null, from = part.Begins, to = part.Ends, limit = $"it stays inside {part.Section.name}",
            };
        }

        /// <summary>Names the windows that are open at the playhead, on top of the picture.</summary>
        void ShowBadges(float time)
        {
            badges.Clear();
            if (Section == null) return;
            foreach (var window in run.SelectMany(p => p.Section.notifies.OfType<AnimNotifyState>().Where(w => time >= p.TimeOf(w.time) && time <= p.TimeOf(w.End))))
            {
                var badge = new Label(NotifyTypes.Label(window));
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
                if (track == 0 || track == tracks.Length - 1 || kind.track == tracks[track]) menu.AppendAction(PartLabels.Of(kind.type) is { } part ? $"Add {kind.name}   ({part.number})" : $"Add {kind.name}", _ => AddAt(kind.type, time));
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
                menu.AppendAction("Move to Playhead", _ => { if (Part is { } part) SetTimes(Mathf.Clamp(part.ClipTimeAt(frame.timeline.Time), Section.start, Section.end - duration), duration, true); });
            }
            menu.AppendAction(Notify == null && notifyIndex < 0 ? "Remove Section" : "Remove", _ => { if (notifyIndex < 0) RemoveSection(); else RemoveNotify(); });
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
            var chooses = serialized.FindProperty(nameof(MontageAsset.previewCharacter));
            fields.TrackPropertyValue(chooses, _ => ForgetCharacter());
            fields.TrackSerializedObjectValue(serialized, _ => ShowChange());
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
            next.RegisterValueChangedCallback(e => { Edit("Change Next Section", () => Section.next = e.newValue == EndOfMontage ? "" : e.newValue); Refresh(); });
            sectionFields.Add(name);
            sectionFields.Add(clip);
            sectionFields.Add(EditorUi.Number("From (s)", Section.start, v => { Edit("Change Start", () => Section.start = Mathf.Clamp(v, 0f, Section.end)); Refresh(); }));
            sectionFields.Add(EditorUi.Number("To (s)", Section.end, v => { Edit("Change End", () => Section.end = Mathf.Clamp(v, Section.start, Section.clip ? Section.clip.length : v)); Refresh(); }));
            sectionFields.Add(EditorUi.Numbered(EditorUi.Number("Speed", Section.rate, v => { Edit("Change Speed", () => Section.rate = Mathf.Max(0.01f, v)); Refresh(); }), PartLabels.Of(typeof(MontageSection), nameof(MontageSection.rate))));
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
            var head = EditorUi.Box("parts__title");
            foreach (var label in PartsOf(notify)) head.Add(EditorUi.Badge(label));
            head.Add(EditorUi.Text(kind.name, "anim__kind"));
            head.Add(EditorUi.Origin(kind.type));
            notifyFields.Add(head);
            if (kind.description.Length > 0) notifyFields.Add(EditorUi.Hint(kind.description));
            // The same seconds as on the timeline.
            if (Part is { } part)
            {
                var begins = EditorUi.Number("Time (s)", Round(part.TimeOf(notify.time)), v => SetTimes(Mathf.Clamp(part.ClipTimeAt(v), Section.start, Section.end), Notify is AnimNotifyState w ? w.duration : 0f, true));
                begins.tooltip = $"Seconds on the timeline. It is at {notify.time:0.###} s of the clip.";
                notifyFields.Add(begins);
                if (notify is AnimNotifyState window) notifyFields.Add(EditorUi.Number("Duration (s)", Round(window.duration / Section.rate), v => SetTimes(Notify.time, Mathf.Max(v * Section.rate, AnimNotifyState.Shortest), true)));
            }

            notifyFields.Add(NotifyTypes.Fields(montage, sectionIndex, notifyIndex, ShowChange));
            notifyFields.Add(EditorUi.Button("Remove", "Delete key", RemoveNotify));
            if (notify is MotionWarpWindow warp) AddWarpTry(warp);
        }

        static float Round(float seconds) => Mathf.Round(seconds * 1000f) / 1000f;

        /// <summary>A target only for the picture, to see how the window bends the movement.</summary>
        void AddWarpTry(MotionWarpWindow warp)
        {
            notifyFields.Add(EditorUi.Heading("Try a Target"));
            var preview = frame.preview;
            var on = new Toggle("Show") { value = preview.WarpShown, tooltip = "Plays it with a target. It is only for the picture and is not saved." };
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
            notify.time = Under(time);
            Insert(notify, "Paste Event");
        }

        void AddAt(Type type, float time) => AddNotify(type, Under(time));

        /// <summary>Goes to the section under a moment of the timeline; returns the second of its clip.</summary>
        float Under(float time)
        {
            if (run.Count == 0) return time;
            var part = run[Mathf.Max(0, run.FindLastIndex(p => p.Begins <= time))];
            sectionIndex = Array.IndexOf(montage.sections, part.Section);
            return Mathf.Clamp(part.ClipTimeAt(time), part.Section.start, part.Section.end);
        }

        /// <summary>Adds an event to the chosen section and selects it.</summary>
        /// <param name="type">Its class.</param>
        /// <param name="time">Seconds of the clip.</param>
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
            sectionList.SetSelectionWithoutNotify(new[] { sectionIndex });
            BuildSectionFields();
        }

        void RemoveNotify()
        {
            if (Section == null || notifyIndex < 0) return;
            Edit("Remove Event", () => Section.notifies = Section.notifies.Where((_, i) => i != notifyIndex).ToArray());
            notifyIndex = -1;
            RefreshTimeline();
            BuildNotifyFields();
        }

        /// <summary>Takes over where a bar was dragged to.</summary>
        /// <param name="index">Which one.</param>
        /// <param name="start">Seconds on the timeline.</param>
        /// <param name="duration">Seconds on the timeline.</param>
        /// <param name="finished">The mouse was let go.</param>
        void MoveNotify(int index, float start, float duration, bool finished)
        {
            if (Notify == null || Part is not { } part) return;
            float time = Mathf.Clamp(part.ClipTimeAt(start), Section.start, Section.end);
            SetTimes(time, Mathf.Min(part.ClipTimeAt(start + duration), Section.end) - time, finished);
        }

        /// <summary>Puts the chosen event somewhere else in its section, in seconds of the clip.</summary>
        void SetTimes(float time, float duration, bool finished)
        {
            const float Same = 1e-4f;   // going from the clip to the timeline and back is not a change
            var notify = Notify;
            if (notify == null) return;
            var window = notify as AnimNotifyState;
            if (window != null) duration = Mathf.Max(duration, AnimNotifyState.Shortest);
            if (Mathf.Abs(notify.time - time) > Same || window != null && Mathf.Abs(window.duration - duration) > Same)
                Edit("Move Event", () => { notify.time = time; if (window != null) window.duration = duration; });
            if (finished) SortNotifies(notify);
        }

        // They fire in the order of the list, so it has to be the order of time.
        void SortNotifies(AnimNotify selected)
        {
            var sorted = Section.notifies.OrderBy(n => n?.time ?? 0f).ToArray();
            if (!sorted.SequenceEqual(Section.notifies)) { Section.notifies = sorted; EditorUtility.SetDirty(montage); }
            notifyIndex = Array.IndexOf(Section.notifies, selected);
            RefreshTimeline();
            BuildNotifyFields();
        }
        #endregion
    }
}

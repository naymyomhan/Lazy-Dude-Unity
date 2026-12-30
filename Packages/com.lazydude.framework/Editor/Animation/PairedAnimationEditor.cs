using System.Collections.Generic;
using System.Linq;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.Animation.EditorTools
{
    /// <summary>Plays the scene in the Inspector, so that the places can be set by eye.</summary>
    [CustomEditor(typeof(PairedAnimation))]
    class PairedAnimationEditor : Editor
    {
        PairedPreview preview;
        TimelineView timeline;
        PreviewTransport transport;
        string built;
        readonly List<System.Action> fitting = new List<System.Action>();

        PairedAnimation Scene => (PairedAnimation)target;

        void OnDisable()
        {
            EditorApplication.playModeStateChanged -= OnPlayMode;
            preview?.Dispose();
        }

        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement();
            fitting.Clear();
            EditorUi.Style(root);
            root.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>(AnimationFrame.StylePath));
            root.Add(new SummaryBox(serializedObject, Describe, () => { var found = new List<string>(); Scene.Validate(found); return found; }));

            preview = new PairedPreview(Scene);
            preview.Moved += Move;
            timeline = new TimelineView();
            timeline.style.height = 90f;
            transport = new PreviewTransport(timeline, preview.Show);
            var size = new Slider("Size of Who Stays", 0.5f, 3f) { value = 1f, showInputField = true, tooltip = "To see what the contacts make of a bigger or smaller body. It changes only the picture." };
            size.AddToClassList(BaseField<float>.alignedFieldUssClassName);
            size.RegisterValueChangedCallback(e => { preview.AnchorSize = Mathf.Max(0.1f, e.newValue); Show(); });
            var picture = EditorUi.Box("section", preview, transport, timeline, size, EditorUi.Hint("Drag a circle to change where somebody starts. Where a contact brings them together, it says where they start."));
            picture.focusable = true;
            picture.RegisterCallback<PointerDownEvent>(_ => picture.Focus(), TrickleDown.TrickleDown);
            picture.RegisterCallback<KeyDownEvent>(e => { if (transport.HandleKey(e.keyCode)) e.StopPropagation(); });
            root.Add(picture);

            root.Add(EditorUi.Section("Roles", new CardList(serializedObject.FindProperty(nameof(PairedAnimation.roles)), "Role", null, RoleCard)));
            root.Add(EditorUi.Section("Where They Touch", new CardList(serializedObject.FindProperty(nameof(PairedAnimation.contacts)), "Contact", null, ContactCard)));
            root.Add(EditorUi.Section("How They Come Together", AnchorField(), EditorUi.Field(serializedObject, nameof(PairedAnimation.alignTime)), EditorUi.Field(serializedObject, nameof(PairedAnimation.height))));
            root.Add(EditorUi.Section("May Start When", EditorUi.Field(serializedObject, nameof(PairedAnimation.maxDistance), "Closer Than"), EditorUi.Field(serializedObject, nameof(PairedAnimation.maxAngle), "Angle Below")));
            root.TrackSerializedObjectValue(serializedObject, _ => Show());
            EditorApplication.playModeStateChanged -= OnPlayMode;
            EditorApplication.playModeStateChanged += OnPlayMode;
            Show();
            return root;
        }

        // Unity counts a graph made during Play Mode as part of the game, so it may not outlive it.
        void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingPlayMode || change == PlayModeStateChange.ExitingEditMode) preview.Dispose();
            else { built = null; Show(); }
        }

        VisualElement RoleCard(SerializedProperty role)
        {
            var section = new VisualElement();
            var montage = role.FindPropertyRelative("montage").Copy();
            var name = role.FindPropertyRelative("section").Copy();
            var card = EditorUi.Box("", new PropertyField(role.FindPropertyRelative("name")), new PropertyField(montage), section, new PropertyField(role.FindPropertyRelative("position"), "Stands At"), new PropertyField(role.FindPropertyRelative("yaw"), "Looks To"));
            FillSection();
            card.TrackPropertyValue(montage, _ => FillSection());
            return card;

            void FillSection()
            {
                section.Clear();
                if (montage.objectReferenceValue is MontageAsset asset) section.Add(MontageChecks.SectionField("Section", asset, name));
            }
        }

        VisualElement ContactCard(SerializedProperty contact)
        {
            contact = contact.Copy();
            var name = contact.FindPropertyRelative("name");
            var fits = EditorUi.Hint("");
            Button suggest = null;
            suggest = EditorUi.Button("Suggest", "Looks through the clips for the moments in which the hand stays with the other body, and offers the parts of it that could be meant.", () => Suggest(suggest, IndexOf(contact)));
            var card = EditorUi.Box("", new PropertyField(name), RoleField("Whose Hand", contact.FindPropertyRelative("role")), RoleField("Touches", contact.FindPropertyRelative("other")));
            foreach (string field in new[] { "bone", "offset", "slack", "fromHand", "keepBack", "maxShift", "maxTurn" }) card.Add(new PropertyField(contact.FindPropertyRelative(field)));
            card.Add(EditorUi.Row(suggest));
            card.Add(fits);
            fitting.Add(() =>
            {
                int index = IndexOf(contact);
                if (index >= Scene.contacts.Count) return;
                fits.text = preview.Describe(Scene.contacts[index], out bool isBad);
                fits.EnableInClassList("tool__hint--problem", isBad);
            });
            return card;
        }

        static int IndexOf(SerializedProperty entry) => int.Parse(entry.propertyPath[(entry.propertyPath.LastIndexOf('[') + 1)..^1]);

        VisualElement RoleField(string label, SerializedProperty role)
        {
            role = role.Copy();
            var field = new PopupField<int>(label, Enumerable.Range(0, Mathf.Max(Scene.roles.Count, role.intValue + 1)).ToList(), role.intValue, NameOf, NameOf);
            field.AddToClassList(BaseField<int>.alignedFieldUssClassName);
            field.RegisterValueChangedCallback(e => { role.intValue = e.newValue; role.serializedObject.ApplyModifiedProperties(); });
            field.TrackPropertyValue(role, p => field.SetValueWithoutNotify(p.intValue));
            return field;
        }

        string NameOf(int role) => role < Scene.roles.Count ? Scene.roles[role].name : "?";

        void Suggest(VisualElement below, int index)
        {
            var contact = Scene.contacts[index];
            var limb = Scene.WindowsOf(contact).Select(w => w.window.limb).DefaultIfEmpty(Limb.RightHand).First();
            var found = ContactFinder.Find(Scene, contact, limb);
            if (found.Count == 0) { EditorUi.DropDown(below, ("In these clips the hand never stays with the other body", false, null)); return; }
            EditorUi.DropDown(below, found.Select(f => ($"{f.bone}: {f.from:0.00} to {f.to:0.00} s, {f.apart:0.00} m apart{(f.missed > 0.03f ? $", passes {f.missed * 100f:0} cm beside it" : "")}", false, (System.Action)(() => Take(contact, limb, f)))).ToArray());
        }

        // The place goes into the contact and the moments into the montage.
        void Take(PairedContact contact, Limb limb, ContactFinder.Found found)
        {
            var montage = Scene.roles[contact.role].montage;
            Undo.RecordObjects(new Object[] { Scene, montage }, "Suggest Contact");
            (contact.bone, contact.fromHand, contact.offset) = (found.bone, Mathf.Round(found.fromHand * 100f) / 100f, Vector3.zero);
            var played = montage.PlayedFrom(Scene.roles[contact.role].FirstSection.name).Last(p => p.Begins <= found.from);
            float ClipTime(float moment) => Mathf.Min(played.Section.start + (moment - played.Begins) * played.Section.rate, played.Section.end);
            var window = Scene.WindowsOf(contact).Select(w => w.window).FirstOrDefault();
            if (window != null) foreach (var section in montage.sections) section.notifies = section.notifies.Where(n => n != window).ToArray();
            window ??= new LimbIKWindow { limb = limb, target = contact.name };
            window.time = Mathf.Max(played.Section.start, ClipTime(found.from) - window.blendIn * played.Section.rate);
            window.duration = Mathf.Max(AnimNotifyState.Shortest, ClipTime(found.to) - window.time);
            played.Section.notifies = played.Section.notifies.Append(window).OrderBy(n => n.time).ToArray();
            EditorUtility.SetDirty(montage);
            EditorUtility.SetDirty(Scene);
            serializedObject.Update();
            Show();
        }

        VisualElement AnchorField()
        {
            var anchor = serializedObject.FindProperty(nameof(PairedAnimation.anchor));
            var field = new PopupField<int>("Stays in Place", Enumerable.Range(0, Mathf.Max(Scene.roles.Count, anchor.intValue + 1)).ToList(), anchor.intValue, NameOf, NameOf) { tooltip = "The others come to this one." };
            field.AddToClassList(BaseField<int>.alignedFieldUssClassName);
            field.RegisterValueChangedCallback(e => { anchor.intValue = e.newValue; serializedObject.ApplyModifiedProperties(); });
            field.TrackSerializedObjectValue(serializedObject, _ => { field.choices = Enumerable.Range(0, Scene.roles.Count).ToList(); field.SetValueWithoutNotify(Scene.anchor); });
            return field;
        }

        string Describe()
        {
            if (Scene.roles.Count < 2 || Scene.anchor >= Scene.roles.Count) return "Not ready yet.";
            var others = Scene.roles.Select((r, i) => (r, i)).Where(o => o.i != Scene.anchor).Select(o => PairedPreview.IsPlaced(Scene, o.i) ? $"{o.r.name} starts where it touches" : $"{o.r.name} starts {(o.r.position - Scene.roles[Scene.anchor].position).magnitude:0.##} m away");
            return $"{Scene.roles[Scene.anchor].name} stays in place; {string.Join(", ", others)}.";
        }

        void Move(int role, Vector3 place)
        {
            serializedObject.Update();
            serializedObject.FindProperty(nameof(PairedAnimation.roles)).GetArrayElementAtIndex(role).FindPropertyRelative("position").vector3Value = new Vector3(Mathf.Round(place.x * 100f) / 100f, place.y, Mathf.Round(place.z * 100f) / 100f);
            serializedObject.ApplyModifiedProperties();
        }

        void Show()
        {
            if (Scene.roles.Count == 0) return;
            ContactRecorder.Update(Scene);
            string now = string.Join("|", Scene.roles.Select(r => $"{(r.montage ? r.montage.GetEntityId().ToString() : "")}/{r.section}/{r.name}"));
            if (now != built)
            {
                built = now;
                preview.Rebuild();
                timeline.SetItems(Mathf.Max(preview.Length, 0.1f), Scene.roles.Select(r => r.name).ToArray(), Scene.roles.SelectMany((r, i) => Bars(r, i)), -1);
            }
            preview.ReadHeld();
            preview.Show(timeline.Time);
            foreach (var fits in fitting) fits();
        }

        static IEnumerable<TimelineItem> Bars(PairedRole role, int track)
        {
            float start = 0f;
            foreach (var section in PairedActor.Sections(role).ToArray())
            {
                float length = section.Length / section.rate;
                yield return new TimelineItem { label = section.name, tooltip = $"{role.name}: {section.name}", track = track, color = PairedPreview.ColorOf(track) * 0.75f + Color.black * 0.25f, start = start, duration = length, window = true };
                start += length;
            }
        }
    }
}

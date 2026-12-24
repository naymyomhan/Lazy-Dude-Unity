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

        PairedAnimation Scene => (PairedAnimation)target;

        void OnDisable()
        {
            EditorApplication.playModeStateChanged -= OnPlayMode;
            preview?.Dispose();
        }

        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement();
            EditorUi.Style(root);
            root.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>(AnimationFrame.StylePath));
            root.Add(new SummaryBox(serializedObject, Describe, () => { var found = new List<string>(); Scene.Validate(found); return found; }));

            preview = new PairedPreview(Scene);
            preview.Moved += Move;
            timeline = new TimelineView();
            timeline.style.height = 90f;
            transport = new PreviewTransport(timeline, preview.Show);
            var picture = EditorUi.Box("section", preview, transport, timeline, EditorUi.Hint("Drag a circle to change where somebody starts."));
            picture.focusable = true;
            picture.RegisterCallback<PointerDownEvent>(_ => picture.Focus(), TrickleDown.TrickleDown);
            picture.RegisterCallback<KeyDownEvent>(e => { if (transport.HandleKey(e.keyCode)) e.StopPropagation(); });
            root.Add(picture);

            root.Add(EditorUi.Section("Roles", new CardList(serializedObject.FindProperty(nameof(PairedAnimation.roles)), "Role", null, RoleCard)));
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

        VisualElement AnchorField()
        {
            var anchor = serializedObject.FindProperty(nameof(PairedAnimation.anchor));
            var field = new PopupField<int>("Stays in Place", Enumerable.Range(0, Mathf.Max(Scene.roles.Count, anchor.intValue + 1)).ToList(), anchor.intValue, Name, Name) { tooltip = "The others come to this one." };
            field.AddToClassList(BaseField<int>.alignedFieldUssClassName);
            field.RegisterValueChangedCallback(e => { anchor.intValue = e.newValue; serializedObject.ApplyModifiedProperties(); });
            field.TrackSerializedObjectValue(serializedObject, _ => { field.choices = Enumerable.Range(0, Scene.roles.Count).ToList(); field.SetValueWithoutNotify(Scene.anchor); });
            return field;
            string Name(int role) => role < Scene.roles.Count ? Scene.roles[role].name : "?";
        }

        string Describe()
        {
            if (Scene.roles.Count < 2 || Scene.anchor >= Scene.roles.Count) return "Not ready yet.";
            var others = Scene.roles.Where((_, i) => i != Scene.anchor).Select(r => $"{r.name} starts {(r.position - Scene.roles[Scene.anchor].position).magnitude:0.##} m away");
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
            string now = string.Join("|", Scene.roles.Select(r => $"{(r.montage ? r.montage.GetEntityId().ToString() : "")}/{r.section}/{r.name}"));
            if (now != built)
            {
                built = now;
                preview.Rebuild();
                timeline.SetItems(Mathf.Max(preview.Length, 0.1f), Scene.roles.Select(r => r.name).ToArray(), Scene.roles.SelectMany((r, i) => Bars(r, i)), -1);
            }
            preview.Show(timeline.Time);
        }

        static IEnumerable<TimelineItem> Bars(PairedRole role, int track)
        {
            float start = 0f;
            foreach (var section in PairedPreview.Sections(role).ToArray())
            {
                float length = section.length / section.rate;
                yield return new TimelineItem { label = section.name, tooltip = $"{role.name}: {section.name}", track = track, color = PairedPreview.ColorOf(track) * 0.75f + Color.black * 0.25f, start = start, duration = length, window = true };
                start += length;
            }
        }
    }
}

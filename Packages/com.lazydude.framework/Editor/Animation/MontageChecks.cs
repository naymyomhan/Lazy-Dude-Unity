using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.Animation.EditorTools
{
    /// <summary>Finds everything that would make a montage fail silently in the game.</summary>
    public static class MontageChecks
    {
        /// <summary>Prefabs with a <see cref="MontagePlayer"/> that refer to the montage.</summary>
        public static List<GameObject> Users(MontageAsset montage)
        {
            string path = AssetDatabase.GetAssetPath(montage);
            return AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => AssetDatabase.GetDependencies(p, true).Contains(path))
                .Select(AssetDatabase.LoadAssetAtPath<GameObject>)
                .Where(p => p.GetComponentInChildren<MontagePlayer>(true)).ToList();
        }

        /// <summary>The database that knows the montage's clips: that of a user, or the one with the most of them.</summary>
        public static AnimationDatabase DatabaseOf(MontageAsset montage, GameObject user)
        {
            var player = user ? user.GetComponentInChildren<MontagePlayer>(true) : null;
            if (player && player.Database) return player.Database;
            return ClipImporter.Databases().OrderByDescending(d => montage.sections.Count(s => d.Find(s.clip) != null)).FirstOrDefault();
        }

        /// <summary>A list of the montage's sections for a property that holds a section name, so none has to be typed.</summary>
        public static VisualElement SectionField(string label, MontageAsset montage, SerializedProperty property)
        {
            property = property.Copy();
            var names = montage.sections.Select(s => s.name).Prepend("").ToList();
            if (!names.Contains(property.stringValue)) names.Add(property.stringValue);
            var pick = new PopupField<string>(label, names, property.stringValue, Shown, Shown);
            pick.AddToClassList(BaseField<string>.alignedFieldUssClassName);
            pick.RegisterValueChangedCallback(e => { property.stringValue = e.newValue; property.serializedObject.ApplyModifiedProperties(); });
            pick.TrackPropertyValue(property, p => pick.SetValueWithoutNotify(p.stringValue));
            return pick;

            static string Shown(string name) => name == "" ? "First Section" : name;
        }

        /// <summary>One sentence per mistake.</summary>
        public static List<string> Problems(MontageAsset montage, AnimationDatabase database)
        {
            var problems = new List<string>();
            foreach (var group in montage.sections.GroupBy(s => s.name).Where(g => g.Count() > 1))
                problems.Add($"Two sections are called '{group.Key}'.");
            foreach (var section in montage.sections)
            {
                if (!section.clip) { problems.Add($"{section.name}: choose a clip."); continue; }
                float clipLength = section.clip.length;
                if (section.start < 0f || section.end <= section.start || section.end > clipLength + 0.001f)
                    problems.Add($"{section.name}: {section.start:0.###} to {section.end:0.###} s is not a part of the clip ({clipLength:0.###} s).");
                if (!string.IsNullOrEmpty(section.next) && montage.Section(section.next) == null) problems.Add($"{section.name}: the next section '{section.next}' does not exist.");
                if (montage.IsFullBody && (!database || database.Find(section.clip) == null))
                    problems.Add($"{section.name}: {section.clip.name} is in no Animation Database, so it does not move the character. Import it in Tools > LazyDude > Animation Import.");
                foreach (var notify in section.notifies)
                {
                    if (notify == null) { problems.Add($"{section.name}: the class of an event is gone. Restore it, or remove the event."); continue; }
                    string name = $"{section.name}, {NotifyTypes.Label(notify)}";
                    if ((notify is AnimNotifyState window ? window.End : notify.time) > section.end + 0.001f) problems.Add($"{name}: ends after the section.");
                    if (notify.time < section.start - 0.001f) problems.Add($"{name}: begins before the section.");
                    if (notify is MotionWarpWindow && !montage.IsFullBody) problems.Add($"{name}: only a whole-body montage moves the character.");
                    if (notify.Problem is { } problem) problems.Add($"{name}: {problem}");
                }
            }
            return problems;
        }
    }
}

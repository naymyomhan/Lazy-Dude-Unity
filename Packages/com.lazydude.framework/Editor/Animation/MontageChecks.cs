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
            var prefabs = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath).ToList();
            // Every asset is asked once for what it refers to. Asking each prefab for all that it needs goes through the same assets again and again.
            var referrers = new Dictionary<string, List<string>>();
            var seen = new HashSet<string>(prefabs);
            var open = new Queue<string>(prefabs);
            while (open.Count > 0)
            {
                string asset = open.Dequeue();
                foreach (string used in AssetDatabase.GetDependencies(asset, false))
                {
                    if (!referrers.TryGetValue(used, out var by)) referrers[used] = by = new List<string>();
                    by.Add(asset);
                    if (seen.Add(used)) open.Enqueue(used);
                }
            }
            var users = new HashSet<string>();
            open.Enqueue(AssetDatabase.GetAssetPath(montage));
            while (open.Count > 0)
                if (referrers.TryGetValue(open.Dequeue(), out var by))
                    foreach (string user in by) if (users.Add(user)) open.Enqueue(user);
            return prefabs.Where(users.Contains).Select(AssetDatabase.LoadAssetAtPath<GameObject>).Where(p => p.GetComponentInChildren<MontagePlayer>(true)).ToList();
        }

        /// <summary>The run that a section is played in: from the section that nothing leads to, through all that follow by themselves.</summary>
        /// <param name="montage">The montage.</param>
        /// <param name="section">Name of the section.</param>
        /// <param name="from">Where the run began that was looked at last. It is kept when the section is a part of it, because several runs may share their end.</param>
        public static List<PlayedSection> RunOf(MontageAsset montage, string section, string from = null)
        {
            if (!string.IsNullOrEmpty(from) && montage.PlayedFrom(from) is var last && last.Exists(p => p.Section.name == section) && Before(montage, from) == null) return last;
            string first = section;
            var passed = new HashSet<string> { section };
            while (Before(montage, first) is { } before && passed.Add(before)) first = before;
            return montage.PlayedFrom(first);
        }

        /// <summary>The first section that goes on with this one by itself; null when none does.</summary>
        public static string Before(MontageAsset montage, string section) => montage.sections.FirstOrDefault(s => s.next == section && s.name != section)?.name;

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

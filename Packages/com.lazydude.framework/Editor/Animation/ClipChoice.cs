using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace LazyDude.Animation.EditorTools
{
    /// <summary>
    /// The clips that a character can play: every FBX in the folders of its Animation Databases, also those that were not
    /// imported yet. One that is taken is imported then.
    /// </summary>
    static class ClipChoice
    {
        /// <summary>A clip that can be taken.</summary>
        public readonly struct Entry
        {
            public readonly string Name;
            public readonly AnimationDatabase Database;
            /// <summary>Null when it was not imported yet.</summary>
            public readonly ClipInfo Info;
            public Entry(string name, AnimationDatabase database, ClipInfo info) => (Name, Database, Info) = (name, database, info);
        }

        /// <summary>A database with those that it takes more clips from.</summary>
        public static List<AnimationDatabase> Family(AnimationDatabase database)
        {
            var all = new List<AnimationDatabase>();
            void Add(AnimationDatabase one) { if (one && !all.Contains(one)) { all.Add(one); foreach (var more in one.more) Add(more); } }
            Add(database);
            return all;
        }

        /// <summary>All clips, by name.</summary>
        public static List<Entry> All(AnimationDatabase database)
        {
            var all = new List<Entry>();
            foreach (var one in Family(database))
            {
                var known = one.clips.Where(c => c.clip).GroupBy(c => c.name).ToDictionary(g => g.Key, g => g.First());
                string folder = FolderOf(one);
                var files = folder != null ? Directory.GetFiles(folder, "*.fbx").Select(Path.GetFileNameWithoutExtension) : Enumerable.Empty<string>();
                all.AddRange(files.Union(known.Keys).Select(name => new Entry(name, one, known.TryGetValue(name, out var info) ? info : null)));
            }
            return all.OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase).ToList();
        }

        static string FolderOf(AnimationDatabase database) => (database.import.clipFolder ?? "").TrimEnd('/') is { Length: > 0 } folder && AssetDatabase.IsValidFolder(folder) ? folder : null;

        /// <summary>The clip as gameplay knows it. One that was not imported yet is imported as an Action.</summary>
        /// <exception cref="InvalidDataException">It cannot be taken; the message says why.</exception>
        public static ClipInfo Take(Entry entry)
        {
            var info = entry.Info;
            if (info == null)
            {
                if (ClipImporter.Missing(entry.Database) is { } missing) throw new InvalidDataException($"{entry.Database.name}: {missing}");
                info = ClipImporter.Import(entry.Database, entry.Name, ClipKind.Action, false);
            }
            if (info.kind != ClipKind.Action) throw new InvalidDataException($"{entry.Name} was imported as a {info.kind}, so nobody knows where its hands and feet go. Import it as an Action in Tools > LazyDude > Animation Import.");
            return info;
        }

        /// <summary>What was dragged from the Project window, as a clip to take.</summary>
        /// <exception cref="InvalidDataException">It is no clip of the character; the message says why.</exception>
        public static Entry Of(Object dragged, AnimationDatabase database)
        {
            string path = AssetDatabase.GetAssetPath(dragged), name = Path.GetFileNameWithoutExtension(path);
            if (!path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException($"{(dragged ? dragged.name : "That")} is no FBX with an animation.");
            string folder = Path.GetDirectoryName(path).Replace('\\', '/');
            var folders = Family(database).Select(d => (database: d, folder: FolderOf(d))).Where(d => d.folder != null).ToList();
            foreach (var (one, its) in folders)
                if (string.Equals(its, folder, StringComparison.OrdinalIgnoreCase)) return new Entry(name, one, one.clips.FirstOrDefault(c => c.name == name && c.clip));
            throw new InvalidDataException($"{name} lies in {folder}. Move it to {(folders.Count == 0 ? "the Clip Folder of an Animation Database" : string.Join(" or ", folders.Select(f => f.folder)))} first.");
        }

        /// <summary>Records the way of a bone in a clip that has none yet, so that a blow with it can be followed in the game.</summary>
        public static void Record(AnimationDatabase database, AnimationClip clip, HumanBodyBones bone)
        {
            var info = database.Find(clip);
            if (info == null || info.HasPath(bone)) return;
            var owner = Family(database).First(d => d.clips.Contains(info));
            Undo.RecordObject(owner, "Record Bone");
            if (!owner.import.recordedBones.Contains(bone)) owner.import.recordedBones = owner.import.recordedBones.Append(bone).ToArray();
            info.bonePaths = BonePathBaker.Bake(owner.import, info);
            EditorUtility.SetDirty(owner);
            AssetDatabase.SaveAssetIfDirty(owner);
            if (!info.HasPath(bone)) throw new InvalidDataException($"The character of {owner.name} has no {ObjectNames.NicifyVariableName(bone.ToString())}, so a blow with it hits nothing.");
        }
    }

    /// <summary>The list of clips below a button, with a field to look for a name.</summary>
    class ClipChoiceWindow : EditorWindow
    {
        List<ClipChoice.Entry> all, shown;
        Action<ClipChoice.Entry> chosen;
        ListView list;

        /// <summary>Opens it; it closes when something is chosen, or something else is clicked.</summary>
        public static ClipChoiceWindow Open(VisualElement below, AnimationDatabase database, Action<ClipChoice.Entry> chosen)
        {
            var window = CreateInstance<ClipChoiceWindow>();
            (window.all, window.chosen) = (ClipChoice.All(database), chosen);
            window.ShowAsDropDown(GUIUtility.GUIToScreenRect(below.worldBound), new Vector2(360f, 420f));
            return window;
        }

        void CreateGUI()
        {
            if (all == null) { Close(); return; }
            EditorUi.Style(rootVisualElement);
            var search = new ToolbarSearchField { tooltip = "Several words find the names that have all of them." };
            search.style.width = StyleKeyword.Auto;
            search.RegisterValueChangedCallback(e => Find(e.newValue));
            list = new ListView { fixedItemHeight = 20, selectionType = SelectionType.Single, makeItem = EditorUi.ListItem, bindItem = (item, i) => EditorUi.Bind(item, shown[i].Name, shown[i].Info is { } info ? info.kind == ClipKind.Action ? $"{info.length:0.00} s" : $"{info.kind}" : "not imported yet") };
            list.AddToClassList("tool__list");
            list.itemsChosen += _ => Choose();
            list.selectionChanged += _ => Choose();
            rootVisualElement.Add(search);
            rootVisualElement.Add(list);
            Find("");
            search.schedule.Execute(() => search.Focus());
        }

        /// <summary>Shows the names that have all of these words.</summary>
        internal void Find(string text)
        {
            string[] words = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            shown = all.Where(e => words.All(w => e.Name.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
            list.itemsSource = shown;
            list.Rebuild();
        }

        internal IReadOnlyList<ClipChoice.Entry> Shown => shown;

        void Choose()
        {
            if (list.selectedIndex < 0) return;
            var entry = shown[list.selectedIndex];
            Close();
            chosen(entry);
        }
    }
}

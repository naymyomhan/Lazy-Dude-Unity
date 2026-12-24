using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace LazyDude.Tags.EditorTools
{
    /// <summary>Finds and renames tags in every scene, prefab and asset of the project. Works on their text form.</summary>
    public static class TagRenamer
    {
        static readonly string[] Extensions = { ".unity", ".prefab", ".asset", ".controller", ".playable" };

        /// <summary>Tags are only readable in files when assets are serialized as text (the project's default).</summary>
        public static bool CanRead => EditorSettings.serializationMode == SerializationMode.ForceText;

        // A field "tagName: X", or a prefab override of such a field with its value on the next line. The tag's
        // children are found too.
        static Regex Pattern(string tag)
            => new Regex($@"((?:\btagName: )|(?:propertyPath: [^\r\n]*\btagName\r?\n\s*value: )){Regex.Escape(tag)}(?=\.|\r?$)", RegexOptions.Multiline);

        /// <summary>Renames a tag and its children in a text.</summary>
        public static string Replace(string text, string from, string to, out int count)
        {
            int found = 0;
            string result = Pattern(from).Replace(text, m => { found++; return m.Groups[1].Value + to; });
            count = found;
            return result;
        }

        /// <summary>Assets that use the tag or a child of it. Libraries, which only list it, are left out.</summary>
        public static List<string> FindUsers(GameplayTag tag)
        {
            var pattern = Pattern(tag.Name);
            return Files().Where(p => pattern.IsMatch(File.ReadAllText(p)) && AssetDatabase.GetMainAssetTypeAtPath(p) != typeof(GameplayTagLibrary)).ToList();
        }

        /// <summary>Renames a tag and its children everywhere. Unsaved work is saved first, because the files are rewritten.</summary>
        /// <returns>Number of changed files, or -1 when the user cancelled.</returns>
        public static int Rename(GameplayTag from, GameplayTag to)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return -1;
            AssetDatabase.SaveAssets();
            int files = 0;
            foreach (string path in Files())
            {
                string text = File.ReadAllText(path), changed = Replace(text, from.Name, to.Name, out int count);
                if (count == 0) continue;
                File.WriteAllText(path, changed);
                files++;
            }
            AssetDatabase.Refresh();
            TagDatabase.Refresh();
            return files;
        }

        static IEnumerable<string> Files()
            => AssetDatabase.GetAllAssetPaths().Where(p => p.StartsWith("Assets/") && Extensions.Contains(Path.GetExtension(p)) && File.Exists(p));
    }
}

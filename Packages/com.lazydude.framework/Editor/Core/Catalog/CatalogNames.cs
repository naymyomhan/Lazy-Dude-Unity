using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace LazyDude.EditorTools
{
    /// <summary>
    /// How the names around one entry become those around another: when "Enemy_Guard" becomes "Enemy_Captain", "Moves_Guard"
    /// becomes "Moves_Captain", and "Thrust", which does not name it, "Thrust_Captain".
    /// </summary>
    sealed class CatalogNames
    {
        const string Forbidden = "\\/:*?\"<>|";
        // Words begin at a capital letter, at a number and after a sign.
        static readonly Regex Word = new Regex(@"\p{Lu}+(?!\p{Ll})|\p{Lu}?\p{Ll}+|\p{Lo}[\p{Lo}\p{M}]*|\d+|[^\p{L}\d]+|.", RegexOptions.Singleline);

        readonly List<string> before;
        readonly string now;

        public CatalogNames(string from, string to)
        {
            List<string> a = Words(from), b = Words(to);
            int same = 0, end = 0;
            while (same < a.Count && same < b.Count && a[same] == b[same]) same++;
            while (end < a.Count - same && end < b.Count - same && a[^(end + 1)] == b[^(end + 1)]) end++;
            before = Trim(a.GetRange(same, a.Count - same - end));
            now = string.Concat(Trim(b.GetRange(same, b.Count - same - end)));
            if (now == "") (before, now) = (new List<string>(), to);
        }

        /// <summary>For a file that an entry shares with others, and that it gets a copy of: named after one of them, it gets the name of this one instead.</summary>
        /// <param name="file">Name of the file.</param>
        /// <param name="users">Names of the others.</param>
        /// <param name="entry">Name of the entry.</param>
        public static CatalogNames For(string file, IEnumerable<string> users, string entry)
        {
            var names = users.Select(u => new CatalogNames(u, entry)).ToList();
            return names.FirstOrDefault(n => n.IsIn(file)) ?? names[0];
        }

        /// <summary>The new name of a file that is copied.</summary>
        public string File(string name) => Replaced(name) ?? name + (name.Contains(' ') && !name.Contains('_') ? " " : "_") + now;

        /// <summary>The name of a file is made of that of the entry.</summary>
        public bool IsIn(string name) => Replaced(name) != null;

        /// <summary>The folder of the copy: another one where the folder is named after the entry.</summary>
        public string Folder(string path) => string.Join("/", path.Split('/').Select((part, i) => i == 0 ? part : Replaced(part) ?? part));

        // Whole words only: a "Rat" is not in a "Pirate". Null when the name does not have them.
        string Replaced(string name)
        {
            if (before.Count == 0) return null;
            var words = Words(name);
            bool found = false;
            for (int i = 0; i + before.Count <= words.Count; i++)
            {
                if (!before.Where((word, k) => !word.Equals(words[i + k], StringComparison.OrdinalIgnoreCase)).Any()) { words.RemoveRange(i, before.Count); words.Insert(i, now); found = true; }
            }
            return found ? string.Concat(words) : null;
        }

        static List<string> Words(string name) => Word.Matches(name).Select(m => m.Value).ToList();

        static List<string> Trim(List<string> words)
        {
            while (words.Count > 0 && !words[0].Any(char.IsLetterOrDigit)) words.RemoveAt(0);
            while (words.Count > 0 && !words[^1].Any(char.IsLetterOrDigit)) words.RemoveAt(words.Count - 1);
            return words;
        }

        /// <summary>Why a file cannot have this name; null when it can.</summary>
        public static string Problem(string folder, string name, string extension)
        {
            if (string.IsNullOrWhiteSpace(name)) return "It needs a name.";
            if (name != name.Trim() || name[0] == '.' || name[^1] == '.' || name[^1] == '~' || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.IndexOfAny(Forbidden.ToCharArray()) >= 0)
                return "A file cannot be called that.";
            return System.IO.File.Exists($"{folder}/{name}{extension}") ? "There is one with that name already." : null;
        }
    }
}

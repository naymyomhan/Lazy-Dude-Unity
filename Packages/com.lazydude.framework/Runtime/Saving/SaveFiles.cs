using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace LazyDude.Saving
{
    /// <summary>One save game on the disk.</summary>
    public class SaveSlot
    {
        /// <summary>Name of the slot.</summary>
        public string Name { get; internal set; }
        /// <summary>What a menu shows; null when it cannot be read.</summary>
        public SaveHeader Header { get; internal set; }
        /// <summary>Size of the file in bytes.</summary>
        public long Bytes { get; internal set; }
    }

    /// <summary>
    /// Save games as files. A file is never changed: a new one is written beside it and takes its place when it is
    /// complete, and the one before stays as a backup. So a crash or a power cut at any moment costs at most the last
    /// save. Files are written one after the other in the background.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class SaveFiles
    {
        const string Extension = ".save", Backup = ".backup", Unfinished = ".new";
        static readonly object Lock = new object();
        static Task last = Task.CompletedTask;
        static string folder;

        /// <summary>Where they are; a folder of the player's own by default.</summary>
        public static string Folder { get => folder ??= Path.Combine(Application.persistentDataPath, "Saves"); set => folder = value; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            folder = null;
            Application.quitting -= Finish;
            Application.quitting += Finish;
        }

        /// <summary>Waits until everything is on the disk.</summary>
        public static void Finish() { try { last.Wait(); } catch (AggregateException) { } }

        static string PathOf(string slot)
        {
            if (string.IsNullOrWhiteSpace(slot) || slot.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) throw new ArgumentException($"'{slot}' cannot be the name of a save game.");
            return Path.Combine(Folder, slot + Extension);
        }

        /// <summary>Writes a save game in the background.</summary>
        /// <returns>What went wrong, or null.</returns>
        public static Task<string> Write(string slot, SaveData data)
        {
            string path = PathOf(slot), body = JsonUtility.ToJson(data);
            data.header.checksum = ChecksumOf(body);
            string text = JsonUtility.ToJson(data.header) + "\n" + body;
            lock (Lock)
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                var write = Task.FromResult(WriteNow(path, text));   // it has no threads
#else
                var write = last.ContinueWith(_ => WriteNow(path, text), TaskScheduler.Default);
#endif
                last = write;
                return write;
            }
        }

        static string WriteNow(string path, string text)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                using (var file = new FileStream(path + Unfinished, FileMode.Create, FileAccess.Write))
                {
                    var bytes = Encoding.UTF8.GetBytes(text);
                    file.Write(bytes, 0, bytes.Length);
                    file.Flush(true);   // onto the disk and not only to the system, or a power cut could leave an empty file
                }
                if (File.Exists(path)) File.Replace(path + Unfinished, path, path + Backup);
                else File.Move(path + Unfinished, path);
                return null;
            }
            catch (Exception mistake) when (mistake is IOException || mistake is UnauthorizedAccessException) { return mistake.Message; }
        }

        /// <summary>Reads a save game. When the file is damaged, its backup is read.</summary>
        /// <param name="slot">Name of the slot.</param>
        /// <param name="problem">What went wrong; also set when the backup had to help. Otherwise null.</param>
        /// <returns>The save game, or null.</returns>
        public static SaveData Read(string slot, out string problem)
        {
            Finish();
            string path = PathOf(slot);
            if (TryRead(path, out var data, out problem)) return data;
            string first = problem;
            if (!TryRead(path + Backup, out data, out _)) return null;
            problem = $"{first} The save before it was used.";
            return data;
        }

        static bool TryRead(string path, out SaveData data, out string problem)
        {
            data = null;
            problem = $"There is no save game '{Path.GetFileNameWithoutExtension(path)}'.";
            if (!File.Exists(path)) return false;
            problem = $"The file '{Path.GetFileName(path)}' is damaged.";
            try
            {
                string text = File.ReadAllText(path);
                int end = text.IndexOf('\n');
                if (end < 0) return false;
                var header = JsonUtility.FromJson<SaveHeader>(text.Substring(0, end));
                string body = text.Substring(end + 1);
                if (header == null || header.checksum != ChecksumOf(body)) return false;
                data = JsonUtility.FromJson<SaveData>(body);
                data.header = header;
                problem = null;
                return true;
            }
            catch (ArgumentException) { return false; }   // no JSON
            catch (Exception mistake) when (mistake is IOException || mistake is UnauthorizedAccessException) { problem = mistake.Message; return false; }
        }

        /// <summary>All save games, the latest first. Fast: it reads only the first line of each.</summary>
        public static List<SaveSlot> List()
        {
            Finish();
            if (!Directory.Exists(Folder)) return new List<SaveSlot>();
            return Directory.GetFiles(Folder, "*" + Extension).Select(path => new SaveSlot { Name = Path.GetFileNameWithoutExtension(path), Header = HeaderOf(path), Bytes = new FileInfo(path).Length })
                .OrderByDescending(s => s.Header?.SavedAt ?? default).ToList();
        }

        static SaveHeader HeaderOf(string path)
        {
            try { using var file = new StreamReader(path); return JsonUtility.FromJson<SaveHeader>(file.ReadLine() ?? ""); }
            catch (Exception mistake) when (mistake is IOException || mistake is ArgumentException || mistake is UnauthorizedAccessException) { return null; }
        }

        /// <summary>There is a save game with this name.</summary>
        public static bool Exists(string slot) { Finish(); return File.Exists(PathOf(slot)); }

        /// <summary>Deletes a save game with its backup.</summary>
        public static void Delete(string slot)
        {
            Finish();
            if (!Directory.Exists(Folder)) return;   // File.Delete accepts a missing file, but not a missing folder
            string path = PathOf(slot);
            foreach (string file in new[] { path, path + Backup, path + Unfinished }) File.Delete(file);
        }

        static string ChecksumOf(string text)
        {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text)), 0, 16).Replace("-", "");
        }
    }
}

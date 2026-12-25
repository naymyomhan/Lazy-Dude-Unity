using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LazyDude.Saving
{
    /// <summary>
    /// The game that is being played, and how it gets onto the disk and back. Every <see cref="SavedObject"/> takes part
    /// by itself; the states of scenes that are closed stay in <see cref="Current"/>.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class SaveGame
    {
        static readonly Dictionary<int, Action<SaveData>> upgrades = new Dictionary<int, Action<SaveData>>();
        static double playedBefore, startedAt;

        /// <summary>
        /// Version of your data. Raise it when old save games need work to be read, and tell <see cref="AddUpgrade"/> what
        /// to do. New fields need neither.
        /// </summary>
        public static int Version { get; set; } = 1;
        /// <summary>The game that is being played.</summary>
        public static SaveData Current { get; private set; } = new SaveData();
        /// <summary>Seconds that this game was played, with those before it was loaded.</summary>
        public static double PlaySeconds => playedBefore + Time.realtimeSinceStartupAsDouble - startedAt;

        // Changes with every game, so that objects of the game before do not write into the new one.
        internal static int Session { get; private set; }

        /// <summary>A game is about to be saved: the last moment to <see cref="Set"/> something.</summary>
        public static event Action Saving;
        /// <summary>A game was loaded; its scene is not open yet.</summary>
        public static event Action Loaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            upgrades.Clear();
            Version = 1;
            Saving = Loaded = null;
            New();
        }

        /// <summary>Begins a new game. Call it before its first scene is opened.</summary>
        public static void New() => Play(new SaveData());

        static void Play(SaveData data)
        {
            Current = data;
            Session++;
            playedBefore = data.header.playSeconds;
            startedAt = Time.realtimeSinceStartupAsDouble;
        }

        /// <summary>Says how save games of an old version become those of the next one.</summary>
        /// <param name="from">The old version.</param>
        /// <param name="step">Changes the data; it finds records, reads the old class and writes the new one.</param>
        public static void AddUpgrade(int from, Action<SaveData> step) => upgrades[from] = step;

        /// <summary>Remembers a value of the whole game, for example which bosses are dead.</summary>
        public static void Set<T>(string key, T state) where T : class, new() => Current.Set("", key, JsonUtility.ToJson(state));
        /// <summary>A value of the whole game; a new one when it was never set.</summary>
        public static T Get<T>(string key) where T : class, new() => Current.Find("", key)?.Read<T>() ?? new T();

        /// <summary>Saves the game. It goes on meanwhile: only collecting the states takes time in this frame.</summary>
        /// <param name="slot">Name of the save game; one that is there is replaced.</param>
        /// <param name="title">What the player sees, for example the place.</param>
        /// <returns>What went wrong, or null: <c>string problem = await SaveGame.Save("1");</c></returns>
        public static Task<string> Save(string slot, string title = "")
        {
            Saving?.Invoke();
            foreach (var item in SavedObject.All) item.Capture();
            Current.header = new SaveHeader { version = Version, title = title, scene = SceneManager.GetActiveScene().name, playSeconds = PlaySeconds, savedAt = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture) };
            return SaveFiles.Write(slot, Current);
        }

        /// <summary>Loads a game and opens the scene it was saved in.</summary>
        /// <param name="slot">Name of the save game.</param>
        /// <param name="problem">What went wrong; also set when the backup had to help. Otherwise null.</param>
        /// <param name="openScene">False when you open the scenes yourself, for example behind a loading screen.</param>
        /// <returns>It was loaded.</returns>
        public static bool Load(string slot, out string problem, bool openScene = true)
        {
            var data = SaveFiles.Read(slot, out problem);
            if (data == null) return false;
            if (data.header.version > Version) { problem = $"'{slot}' was saved by a newer version of the game."; return false; }
            try
            {
                for (int version = data.header.version; version < Version; version++) if (upgrades.TryGetValue(version, out var step)) step(data);
            }
            catch (Exception mistake) { Debug.LogException(mistake); problem = $"'{slot}' could not be brought up to date: {mistake.Message}"; return false; }
            data.header.version = Version;
            Play(data);
            Loaded?.Invoke();
            if (openScene) SceneManager.LoadScene(data.header.scene);
            return true;
        }

        [Cheat("Save Game", Category = "Save Games", Description = "Saves into a slot.")]
        static async void SaveNow(string slot = "Test")
        {
            string problem = await Save(slot, "Test");
            if (problem != null) Debug.LogError(problem);
        }

        [Cheat("Load Game", Category = "Save Games", Description = "Loads a slot and opens its scene.")]
        static void LoadNow(string slot = "Test")
        {
            if (!Load(slot, out string problem) || problem != null) Debug.LogError(problem);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace LazyDude.Saving
{
    /// <summary>What a menu shows about a save game. It can be read without the rest of the file.</summary>
    [Serializable] public class SaveHeader
    {
        /// <summary>Version of the game's data; see <see cref="SaveGame.Version"/>.</summary>
        public int version = 1;
        /// <summary>A name for the player, for example the place.</summary>
        public string title = "";
        /// <summary>The scene that was open.</summary>
        public string scene = "";
        /// <summary>Seconds that were played.</summary>
        public double playSeconds;
        /// <summary>When it was saved, in universal time.</summary>
        public string savedAt = "";
        /// <summary>Finds damage to the file.</summary>
        public string checksum = "";

        /// <summary>When it was saved, in the time zone of the player.</summary>
        public DateTime SavedAt => DateTime.TryParse(savedAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var time) ? time.ToLocalTime() : default;
    }

    /// <summary>The state of one component, or a value of the whole game.</summary>
    [Serializable] public class SaveRecord
    {
        /// <summary>The <see cref="SavedObject"/>; empty for a value of the whole game.</summary>
        public string id = "";
        /// <summary>Which part of it.</summary>
        public string key = "";
        /// <summary>The state.</summary>
        public string json = "";

        /// <summary>The state as a class; upgrades use the old one here.</summary>
        public T Read<T>() where T : class, new()
        {
            var state = new T();
            JsonUtility.FromJsonOverwrite(json, state);
            return state;
        }

        /// <summary>Replaces the state.</summary>
        public void Write<T>(T state) => json = JsonUtility.ToJson(state);
    }

    /// <summary>A whole save game.</summary>
    [Serializable] public class SaveData : ISerializationCallbackReceiver
    {
        /// <summary>What a menu shows.</summary>
        [NonSerialized] public SaveHeader header = new SaveHeader();
        [SerializeField] List<SaveRecord> records = new List<SaveRecord>();
        [SerializeField] List<string> gone = new List<string>();

        readonly Dictionary<(string, string), SaveRecord> byKey = new Dictionary<(string, string), SaveRecord>();
        readonly HashSet<string> goneIds = new HashSet<string>();

        /// <summary>Every state. Use <see cref="Set"/> and <see cref="Remove"/> to change which there are.</summary>
        public IReadOnlyList<SaveRecord> Records => records;
        /// <summary>Objects that were destroyed and stay so.</summary>
        public IReadOnlyList<string> Gone => gone;

        /// <summary>A state; null when there is none.</summary>
        public SaveRecord Find(string id, string key) => byKey.TryGetValue((id, key), out var record) ? record : null;

        /// <summary>Adds or replaces a state.</summary>
        public SaveRecord Set(string id, string key, string json)
        {
            var record = Find(id, key);
            if (record == null)
            {
                records.Add(record = new SaveRecord { id = id, key = key });
                byKey.Add((id, key), record);
            }
            record.json = json;
            return record;
        }

        /// <summary>Forgets the states that fit, for example those of the enemies when the player rests.</summary>
        public void Remove(Predicate<SaveRecord> which)
        {
            records.RemoveAll(which);
            Index();
        }

        /// <summary>The object was destroyed.</summary>
        public bool IsGone(string id) => goneIds.Contains(id);

        /// <summary>Remembers that an object is destroyed, or lets it come back.</summary>
        public void SetGone(string id, bool isGone)
        {
            if (isGone ? !goneIds.Add(id) : !goneIds.Remove(id)) return;
            if (isGone) gone.Add(id); else gone.Remove(id);
        }

        void Index()
        {
            byKey.Clear();
            foreach (var record in records) byKey[(record.id, record.key)] = record;
        }

        void ISerializationCallbackReceiver.OnBeforeSerialize() { }
        void ISerializationCallbackReceiver.OnAfterDeserialize()
        {
            Index();
            goneIds.Clear();
            goneIds.UnionWith(gone);
        }
    }
}

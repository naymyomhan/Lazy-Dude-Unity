using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LazyDude.Saving
{
    /// <summary>
    /// An object of a scene that save games remember: whether it is there, whether it is active, and the states of all
    /// <see cref="ISaved{TState}"/> components on and below it. The editor gives each one an identity of its own.
    /// </summary>
    [DefaultExecutionOrder(1000)]   // its Start comes after those of the others, so a loaded state is not overwritten
    [DisallowMultipleComponent, AddComponentMenu("LazyDude/Saved Object")]
    [NoAutoStaticsCleanup]
    public class SavedObject : MonoBehaviour
    {
        [SerializeField, HideInInspector] string id = "";
        [Tooltip("When the game destroys it or marks it as gone, it is gone for good, like something that was picked up or a boss that was beaten. Off: it is back as new when the scene opens again.")]
        [SerializeField] bool staysGone = true;

        const string ActiveKey = "";

        static readonly List<SavedObject> all = new List<SavedObject>();
        (string key, ISaved part)[] parts;
        int session = -1;
        bool isGone;

        /// <summary>Its identity in save games.</summary>
        public string Id => id;
        /// <summary>Those that are there now.</summary>
        internal static IReadOnlyList<SavedObject> All => all;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Prepare()
        {
            all.Clear();
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        // Before the first Start: what is gone or off never begins. One that is off cannot look after itself.
        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            foreach (var root in scene.GetRootGameObjects())
                foreach (var item in root.GetComponentsInChildren<SavedObject>(true)) item.Settle();
        }

        internal void Settle()
        {
            if (id == "") return;
            if (SaveGame.Current.IsGone(id)) { gameObject.SetActive(false); Destroy(gameObject); }
            else if (SaveGame.Current.Find(id, ActiveKey) is { } record && record.json == "on" != gameObject.activeSelf) gameObject.SetActive(record.json == "on");
        }

        /// <summary>Its components that are saved, with their names in the file.</summary>
        public IReadOnlyList<(string key, ISaved part)> Parts => parts ??= FindParts();

        (string, ISaved)[] FindParts()
        {
            var counts = new Dictionary<string, int>();
            // A saved object inside another one looks after itself.
            return GetComponentsInChildren<ISaved>(true).Where(p => ((Component)p).GetComponentInParent<SavedObject>(true) == this).Select(p =>
            {
                counts[p.SaveKey] = counts.GetValueOrDefault(p.SaveKey) + 1;
                return (counts[p.SaveKey] == 1 ? p.SaveKey : $"{p.SaveKey}#{counts[p.SaveKey]}", p);
            }).ToArray();
        }

        void OnEnable() => all.Add(this);

        void Start()
        {
            session = SaveGame.Session;
            if (id == "") { Debug.LogError($"{name}: it has no identity yet. Save the scene in the editor. Things made while playing have to be saved by whoever makes them.", this); return; }
            Restore();
        }

        /// <summary>Takes its state from the current game.</summary>
        internal void Restore()
        {
            var game = SaveGame.Current;
            foreach (var (key, part) in Parts)
            {
                if (game.Find(id, key) is not { } record) continue;
                // A mistake in one component must not cost the others their state.
                try { part.Read(record.json); }
                catch (Exception mistake) { Debug.LogException(mistake, this); }
            }
        }

        /// <summary>Writes its state into the current game.</summary>
        internal void Capture()
        {
            // One that has not started yet still has to get its state, and one of the game before has nothing to say.
            if (id == "" || session != SaveGame.Session || isGone) return;
            foreach (var (key, part) in Parts)
            {
                if (!(Component)part) continue;
                try { SaveGame.Current.Set(id, key, part.Write()); }
                catch (Exception mistake) { Debug.LogException(mistake, this); }
            }
            // While its scene closes, Unity has already switched it off; it is asked only because it was on until then.
            SaveGame.Current.Set(id, ActiveKey, gameObject.activeSelf || !gameObject.scene.isLoaded ? "on" : "off");
        }

        // Also when its scene is closed: the state then waits in the current game.
        void OnDisable()
        {
            all.Remove(this);
            Capture();
        }

        /// <summary>
        /// The game is done with it, as if it was destroyed now, although it stays here until its scene closes, such as the
        /// body of a boss. With Stays Gone it is not there when the scene opens again, otherwise it is back as new.
        /// </summary>
        public void MarkGone()
        {
            if (id == "" || session != SaveGame.Session) return;
            isGone = true;
            SaveGame.Current.Remove(record => record.id == id);
            if (staysGone) SaveGame.Current.SetGone(id, true);
        }

        // When a scene is closed it no longer counts as loaded; otherwise the game destroyed this object.
        void OnDestroy()
        {
            if (gameObject.scene.isLoaded) MarkGone();
        }
    }
}

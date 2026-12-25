using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace LazyDude.Debugging
{
    /// <summary>A character that was recorded.</summary>
    public class RecordedCharacter
    {
        internal DebugTarget target;
        internal Transform[] bones;
        int hierarchy;

        /// <summary>The object; null when it is gone.</summary>
        public GameObject Object => target.Object;
        /// <summary>Its name, also when it is gone.</summary>
        public string Name { get; internal set; }

        // A weapon in the hand or a new effect changes what there is to record.
        internal void Refresh()
        {
            int now = Object.transform.hierarchyCount;
            if (bones != null && now == hierarchy) return;
            hierarchy = now;
            bones = Object.GetComponentsInChildren<Transform>(true);
        }
    }

    /// <summary>What one character did in one frame.</summary>
    public class Snapshot
    {
        internal Transform[] bones;
        internal Vector3[] positions = System.Array.Empty<Vector3>();
        internal Quaternion[] rotations = System.Array.Empty<Quaternion>();

        /// <summary>Who.</summary>
        public RecordedCharacter Character { get; internal set; }
        /// <summary>What its components said about themselves.</summary>
        public DebugPage Page { get; } = new DebugPage();

        internal void Take(RecordedCharacter who)
        {
            Character = who;
            bones = who.bones;
            if (positions.Length != bones.Length) (positions, rotations) = (new Vector3[bones.Length], new Quaternion[bones.Length]);
            for (int i = 0; i < bones.Length; i++)
                if (!bones[i]) continue;
                else if (i == 0) bones[i].GetPositionAndRotation(out positions[i], out rotations[i]);
                else bones[i].GetLocalPositionAndRotation(out positions[i], out rotations[i]);
        }

        internal void Apply()
        {
            for (int i = 0; i < bones.Length; i++)
                if (!bones[i]) continue;
                else if (i == 0) bones[i].SetPositionAndRotation(positions[i], rotations[i]);
                else bones[i].SetLocalPositionAndRotation(positions[i], rotations[i]);
        }
    }

    /// <summary>One recorded frame.</summary>
    public class Moment
    {
        internal Transform camera;
        internal Vector3 cameraPosition;
        internal Quaternion cameraRotation;

        /// <summary>Seconds of real play since the recording began.</summary>
        public float Time { get; internal set; }
        /// <summary>Number of the frame, as in Unity's Time.frameCount.</summary>
        public int Frame { get; internal set; }
        /// <summary>The characters that were there.</summary>
        public List<Snapshot> Snapshots { get; } = new List<Snapshot>();

        /// <summary>What a character did; null when it was not there.</summary>
        public Snapshot Of(RecordedCharacter who)
        {
            foreach (var snapshot in Snapshots) if (snapshot.Character == who) return snapshot;
            return null;
        }

        internal void Apply()
        {
            foreach (var snapshot in Snapshots) snapshot.Apply();
            if (camera) camera.SetPositionAndRotation(cameraPosition, cameraRotation);
        }
    }

    /// <summary>
    /// Remembers the last seconds of the game: the pose of every character, and what its components said about
    /// themselves (<see cref="IDebugInfo"/>). While the game is paused, any moment can be shown again on the real
    /// characters. When the game goes on, everything is as it was.
    /// </summary>
    [DefaultExecutionOrder(32000), AddComponentMenu("")]   // the pose is finished by then
    [NoAutoStaticsCleanup]
    public class Recorder : MonoBehaviour
    {
        const float SearchTime = 0.25f;

        readonly List<Moment> moments = new List<Moment>();
        readonly Stack<Moment> freeMoments = new Stack<Moment>();
        readonly Stack<Snapshot> freeSnapshots = new Stack<Snapshot>();
        readonly List<RecordedCharacter> characters = new List<RecordedCharacter>();
        readonly List<Renderer> hidden = new List<Renderer>();
        internal System.Func<List<DebugTarget>> find = DebugTarget.FindAll;
        Moment present;
        float time, nextSearch;

        /// <summary>The recorder that runs; null when nothing is recorded.</summary>
        public static Recorder Instance { get; private set; }
        /// <summary>Seconds that are remembered.</summary>
        public float Seconds { get; set; } = 30f;
        /// <summary>Recorded frames, the oldest first.</summary>
        public IReadOnlyList<Moment> Moments => moments;
        /// <summary>Everybody who appears in the recording.</summary>
        public IReadOnlyList<RecordedCharacter> Characters => characters;
        /// <summary>The recorded frame that is shown now; null while the game runs.</summary>
        public Moment Shown { get; private set; }

        /// <summary>Begins to record, or goes on with what there is.</summary>
        public static Recorder Begin(float seconds)
        {
            if (!Instance)
            {
                var holder = new GameObject("Recorder") { hideFlags = HideFlags.HideInHierarchy };
                DontDestroyOnLoad(holder);
                Instance = holder.AddComponent<Recorder>();
                holder.AddComponent<RecorderGuard>().recorder = Instance;
            }
            Instance.Seconds = seconds;
            return Instance;
        }

        /// <summary>Stops, and forgets everything.</summary>
        public static void End()
        {
            if (!Instance) return;
            Instance.Release();
            Destroy(Instance.gameObject);
            Instance = null;
        }

        void LateUpdate() => Record(Mathf.Min(Time.unscaledDeltaTime, Time.maximumDeltaTime));

        internal void Record(float dt)
        {
            time += dt;
            if (time >= nextSearch) Search();
            var moment = Take(true);
            (moment.Time, moment.Frame) = (time, Time.frameCount);
            moments.Add(moment);
            while (moments.Count > 0 && moments[0].Time < time - Seconds) { Free(moments[0]); moments.RemoveAt(0); }
        }

        void Search()
        {
            nextSearch = time + SearchTime;
            foreach (var target in find())
            {
                var known = characters.Find(c => c.Object == target.Object);
                if (known == null) characters.Add(known = new RecordedCharacter { Name = target.Object.name });
                known.target = target;
            }
            // Whoever is gone stays as long as somebody can look back at it.
            characters.RemoveAll(c => !c.Object && !moments.Exists(m => m.Of(c) != null));
        }

        Moment Take(bool withPages)
        {
            var moment = freeMoments.Count > 0 ? freeMoments.Pop() : new Moment();
            foreach (var character in characters)
            {
                if (!character.Object || !character.Object.activeInHierarchy) continue;
                character.Refresh();
                var snapshot = freeSnapshots.Count > 0 ? freeSnapshots.Pop() : new Snapshot();
                snapshot.Take(character);
                if (withPages) character.target.Describe(snapshot.Page);
                moment.Snapshots.Add(snapshot);
            }
            var camera = Camera.main;
            moment.camera = camera ? camera.transform : null;
            if (camera) moment.camera.GetPositionAndRotation(out moment.cameraPosition, out moment.cameraRotation);
            return moment;
        }

        // The memory is used again, so that recording does not make the garbage collector stop the game.
        void Free(Moment moment)
        {
            foreach (var snapshot in moment.Snapshots) freeSnapshots.Push(snapshot);
            moment.Snapshots.Clear();
            freeMoments.Push(moment);
        }

        /// <summary>Puts the characters and the camera where they were. Only while the game is paused.</summary>
        public void Show(Moment moment)
        {
            if (Shown == null) present = Take(false);
            ShowHidden();
            Shown = moment;
            moment.Apply();
            foreach (var character in characters)
            {
                if (!character.Object || moment.Of(character) != null) continue;
                foreach (var renderer in character.Object.GetComponentsInChildren<Renderer>())
                    if (!renderer.forceRenderingOff) { renderer.forceRenderingOff = true; hidden.Add(renderer); }
            }
        }

        /// <summary>Puts everything back to where it is now. Happens by itself when the game goes on.</summary>
        public void Release()
        {
            if (Shown == null) return;
            ShowHidden();
            present.Apply();
            Free(present);
            present = Shown = null;
        }

        void ShowHidden()
        {
            foreach (var renderer in hidden) if (renderer) renderer.forceRenderingOff = false;
            hidden.Clear();
        }
    }
}

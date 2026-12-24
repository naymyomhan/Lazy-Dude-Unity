using LazyDude.AI;
using LazyDude.Gameplay;
using LazyDude.Saving;
using LazyDude.Tags;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace LazyDude.Samples
{
    /// <summary>The rules: rest at the fire to heal and save, and wake up there when you die.</summary>
    [DefaultExecutionOrder(-500)]   // a save game has to be loaded before anybody asks for its state
    public class ArenaGame : MonoBehaviour
    {
        const string Slot = "LazyDude Arena";
        const float FireReach = 2.2f, WakeTime = 3f;

        /// <summary>Numbers that belong to the whole game and not to an object.</summary>
        [System.Serializable] public class Score { public int kills, deaths; }

        [SerializeField, Required] Fighter player;
        [SerializeField, Required] ArenaCamera view;
        [SerializeField, Required, Tooltip("The campfire.")] Transform fire;
        [SerializeField, Required, Tooltip("Everything below it is what the enemies can walk on and around.")] Transform level;

        NavMeshDataInstance navMesh;
        float wakeIn;
        bool busy;

        public Score Current { get; private set; } = new Score();
        /// <summary>The player can rest now.</summary>
        public bool CanRest => !busy && player.IsUp && Vector3.Distance(player.transform.position, fire.position) < FireReach;

        void Awake()
        {
            BuildNavMesh();
            SaveGame.New();
            if (!SaveFiles.Exists(Slot)) return;
            // The scene is already open, so the objects only have to take their state, which they do in Start.
            if (!SaveGame.Load(Slot, out string problem, false)) Debug.LogWarning(problem);
            Current = SaveGame.Get<Score>("Score") ?? new Score();
        }

        void Start()
        {
            GameplayMessages.Listen<Fighter>(this, ArenaTags.FighterDied, OnFighterDied);
            Say(SaveFiles.Exists(Slot) ? "You wake up at the fire" : "Two guards, and neither looks this way");
        }

        void OnDestroy() => navMesh.Remove();

        void Update()
        {
            if (CanRest && ArenaInput.Use) Rest();
            if (wakeIn > 0f && (wakeIn -= Time.deltaTime) <= 0f) WakeUp();
        }

        /// <summary>A project would bake this in the editor; a sample should work without another package.</summary>
        void BuildNavMesh()
        {
            var sources = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(level, 1, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), sources);
            var settings = NavMesh.GetSettingsByIndex(0);
            settings.agentRadius = 0.35f;
            navMesh = NavMesh.AddNavMeshData(NavMeshBuilder.BuildNavMeshData(settings, sources, new Bounds(level.position, new Vector3(60f, 20f, 60f)), Vector3.zero, Quaternion.identity));
        }

        static void Say(string text) => GameplayMessages.Send(ArenaTags.Notice, text);

        void OnFighterDied(Fighter fighter)
        {
            if (fighter == player) { Current.deaths++; wakeIn = WakeTime; Say("You died"); }
            else { Current.kills++; Say("Enemy felled"); }
        }

        async void Rest()
        {
            busy = true;
            RespawnAll();
            player.Stats.Restore();
            SaveGame.Set("Score", Current);
            string problem = await SaveGame.Save(Slot, "At the fire");
            busy = false;
            Say(problem ?? "Rested and saved");
        }

        void WakeUp()
        {
            RespawnAll();
            player.Revive(fire.position + new Vector3(0f, 0f, -1.6f), 0f);
            view.Snap();
        }

        static void RespawnAll()
        {
            foreach (var fighter in Fighter.All) if (fighter.TryGetComponent(out ArenaEnemy enemy)) enemy.Respawn();
        }

        [Cheat("Forget The Arena's Save Game", Category = "Arena", Description = "The next start of the scene begins anew.")]
        static void Forget() => SaveFiles.Delete(Slot);
    }
}

using LazyDude.Tags;
using UnityEngine;

namespace LazyDude.AI
{
    /// <summary>Runs a <see cref="StateTree"/> on this object.</summary>
    [DisallowMultipleComponent, AddComponentMenu("LazyDude/State Tree Runner")]
    public class StateTreeRunner : MonoBehaviour, IDebugInfo
    {
        [SerializeField, Required] StateTree tree;
        [Tooltip("Runs by itself. Switch it off when a script calls Tick, to fix the order with its own work.")]
        [SerializeField] bool automatic = true;

        readonly DebugLog log = new DebugLog(6);
        ActorClock clock;
        bool hasEnded;   // by a transition of its own; it stays so until the component is switched on again

        /// <summary>The running tree; null before it starts.</summary>
        public StateTreeInstance Instance { get; private set; }
        /// <summary>The asset. A new one starts from the top.</summary>
        public StateTree Tree
        {
            get => tree;
            set
            {
                if (tree == value) return;
                tree = value;
                Drop();
            }
        }

        /// <summary>Name of the innermost active state; empty while nothing runs.</summary>
        public string StateName => Instance?.Current?.name ?? "";

        void Awake() => clock = ActorClock.Of(this);
        void OnEnable() => hasEnded = false;
        void Update() { if (automatic) Tick(clock.Delta()); }
        void OnDisable() => Instance?.Stop();
        void OnDestroy() => Drop();

        /// <summary>Advances the tree; starts it the first time and after this component was switched off.</summary>
        public void Tick(float dt)
        {
            if (!tree || !isActiveAndEnabled) return;
            if (Instance == null)
            {
                Instance = new StateTreeInstance(tree, gameObject);
                Instance.Changed += (from, to, why) => log.Add($"{from?.name ?? "–"} → {to?.name ?? "–"}: {why}");
            }
            if (!Instance.IsRunning)
            {
                if (hasEnded) return;
                Instance.Start();
            }
            Instance.Tick(dt);
            hasEnded = !Instance.IsRunning;
        }

        /// <summary>Tells the tree that something happened.</summary>
        public void SendEvent(GameplayTag tag) => Instance?.SendEvent(tag);

        void Drop()
        {
            Instance?.Dispose();
            Instance = null;
        }

        string IDebugInfo.DebugTitle => "State Tree";
        int IDebugInfo.DebugOrder => 15;

        void IDebugInfo.Describe(DebugPage page)
        {
            if (Instance == null || !Instance.IsRunning) { page.Row(tree ? tree.name : "Tree", "does not run", DebugPage.Quiet); return; }
            for (int i = 0; i < Instance.Active.Count; i++)
            {
                var state = Instance.Active[i];
                page.Row(new string(' ', i * 3) + state.name, $"{state.ActiveTime:0.0} s", i == Instance.Active.Count - 1 ? DebugPage.Good : DebugPage.Plain);
            }
            if (Instance.Moves is { } moves)
            {
                page.Group("Moves");
                if (moves.Asset && moves.Asset.Phases.Count > 0) page.Row("Phase", $"{moves.Phase} of {moves.Asset.Phases.Count + 1}, {moves.InUse.name}");
                for (int i = moves.Decisions.Count - 1; i >= Mathf.Max(0, moves.Decisions.Count - 4); i--)
                {
                    var choice = moves.Decisions[i];
                    page.Row(choice.Move, $"{choice.Situation} at {choice.Gap:0.0} m, {choice.Share:0} %: {choice.Outcome}", choice.End == MoveEnd.None ? DebugPage.Good : DebugPage.Quiet);
                }
            }
            page.Group("Last changes");
            log.Describe(page);
        }
    }
}

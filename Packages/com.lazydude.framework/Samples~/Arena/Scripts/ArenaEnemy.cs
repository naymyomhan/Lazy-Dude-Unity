using LazyDude.AI;
using UnityEngine;

namespace LazyDude.Samples
{
    /// <summary>
    /// Connects a fighter with the ready-made AI: Perception finds the target, and the state tree "Arena Enemy" decides.
    /// Open the tree with a double-click while the game runs to watch it think.
    /// </summary>
    [DefaultExecutionOrder(-10)]   // the fighter walks in the same frame
    [RequireComponent(typeof(Fighter), typeof(Perception), typeof(StateTreeRunner))]
    public class ArenaEnemy : MonoBehaviour, IAgent
    {
        [SerializeField, Min(0f), Tooltip("Runs when the target is farther away than this.")] float runDistance = 4.5f;

        Fighter fighter;
        Perception perception;
        StateTreeRunner tree;
        PathFollower mover;
        Vector3 home;
        float homeYaw;

        public Transform Target { get; private set; }
        public PathFollower Mover => mover ??= new PathFollower(fighter, fighter.Clock);
        public Vector3? LookAt { get; set; }

        void Awake()
        {
            fighter = GetComponent<Fighter>();
            perception = GetComponent<Perception>();
            tree = GetComponent<StateTreeRunner>();
            (home, homeYaw) = (transform.position, transform.eulerAngles.y);
        }

        void Update()
        {
            tree.enabled = perception.enabled = fighter.IsUp;
            Target = null;
            foreach (var known in perception.Targets)
                if (known.Target.TryGetComponent(out Fighter other) && !other.IsDead) { Target = other.transform; break; }

            fighter.Look.Point = Target ? Target.position + Vector3.up * 1.5f : null;
            fighter.Look.Weight = fighter.Montages.FullBodyActive && !Target ? 0f : 1f;
            fighter.Facing = LookAt;
            fighter.Runs = Target && Vector3.Distance(Target.position, transform.position) > runDistance;
            if (fighter.IsUp) Mover.Tick();
        }

        /// <summary>Back to where it began.</summary>
        public void Respawn()
        {
            fighter.Revive(home, homeYaw);
            tree.enabled = false;   // starts from the top
        }
    }
}

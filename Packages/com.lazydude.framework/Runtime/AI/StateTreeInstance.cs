using System;
using System.Collections.Generic;
using LazyDude.Tags;
using UnityEngine;

namespace LazyDude.AI
{
    /// <summary>
    /// A state tree that runs on one object. In every tick it first looks for transitions that interrupt, from the
    /// innermost state outwards, then lets the tasks work, and then follows the transitions of a state that is over.
    /// </summary>
    public class StateTreeInstance
    {
        const int SubtreeIds = 100000;

        readonly List<StateTreeState> states = new List<StateTreeState>(), top = new List<StateTreeState>();
        readonly List<StateTreeState> active = new List<StateTreeState>();
        readonly List<UnityEngine.Object> copies = new List<UnityEngine.Object>();
        readonly List<GameplayTag> events = new List<GameplayTag>();
        bool ticking;

        /// <summary>The object it runs on.</summary>
        public GameObject Owner { get; }
        /// <summary>The AI on that object; null when nothing there implements <see cref="IAgent"/>.</summary>
        public IAgent Agent { get; }
        /// <summary>The asset it was made from.</summary>
        public StateTree Asset { get; }
        /// <summary>The active states, from the outermost to the innermost; empty while it does not run.</summary>
        public IReadOnlyList<StateTreeState> Active => active;
        /// <summary>The innermost active state; null while it does not run.</summary>
        public StateTreeState Current => active.Count > 0 ? active[active.Count - 1] : null;
        /// <summary>It has been started and has not stopped.</summary>
        public bool IsRunning { get; private set; }
        /// <summary>Seconds it has run. It goes on where it was when the tree is started again, because cooldowns count by it.</summary>
        public float Time { get; private set; }
        /// <summary>The moveset that a <see cref="MovesetTask"/> runs now; null for none.</summary>
        public MovesetInstance Moves { get; internal set; }
        internal MoveMemory MoveMemory { get; } = new MoveMemory();
        /// <summary>Which phase of its <see cref="Moveset"/> the fight has come to: 1 is the first one. It stays while the character does something else, until <see cref="ForgetFight"/>.</summary>
        public int FightPhase => MoveMemory.Phase + 1;
        /// <summary>The next fight begins anew: in the first phase, and with every move and answer ready. For a character that has gone home and is as good as new.</summary>
        public void ForgetFight() => MoveMemory.Clear();
        /// <summary>Where the object stood when the tree started.</summary>
        public Vector3 StartPosition { get; private set; }

        /// <summary>It was stopped for good.</summary>
        internal event Action Disposed;
        /// <summary>The innermost state changed: the one before, the one now and why.</summary>
        public event Action<StateTreeState, StateTreeState, string> Changed;

        /// <summary>Makes a copy of the tree for one object. It does not run before <see cref="Start"/>.</summary>
        public StateTreeInstance(StateTree asset, GameObject owner)
        {
            (Asset, Owner, Agent) = (asset, owner, owner.GetComponent<IAgent>());
            Build(asset, null, 0, new HashSet<StateTree>());
            foreach (var state in states)
            {
                foreach (var part in state.conditions) part?.Bind(this, state);
                foreach (var part in state.tasks) part?.Bind(this, state);
                foreach (var transition in state.transitions) foreach (var part in transition.conditions) part?.Bind(this, state);
            }
        }

        // The parts keep their state in fields, so every character needs its own copy of the asset.
        void Build(StateTree asset, StateTreeState above, int offset, HashSet<StateTree> around)
        {
            if (!around.Add(asset)) { Debug.LogError($"The state tree '{asset.name}' runs below itself.", asset); return; }
            var copy = UnityEngine.Object.Instantiate(asset);
            copies.Add(copy);
            foreach (var state in copy.states)
            {
                state.Parent = state.parent == 0 ? above : copy.Find(state.parent);
                if (state.Parent == null) top.Add(state); else state.Parent.children.Add(state);
                states.Add(state);
            }
            foreach (var state in copy.states)
            {
                (state.Source, state.SourceId) = (asset, state.id);
                state.id += offset;
                foreach (var transition in state.transitions) if (transition.state != 0) transition.state += offset;
                if (state.subtree) Build(state.subtree, state, offset + SubtreeIds * copies.Count, around);
            }
            around.Remove(asset);
        }

        /// <summary>The state with an id.</summary>
        public StateTreeState Find(int id) => states.Find(s => s.id == id);
        /// <summary>A state of this name is active.</summary>
        public bool IsIn(string stateName) => active.Exists(s => s.name == stateName);

        /// <summary>Starts it: chooses a state from the top.</summary>
        public void Start()
        {
            if (IsRunning) return;
            (IsRunning, StartPosition) = (true, Owner.transform.position);
            events.Clear();
            Go(ChooseFromTop(), 0, "start");
        }

        /// <summary>Stops it: every active state ends.</summary>
        public void Stop()
        {
            if (!IsRunning) return;
            var before = Current;
            IsRunning = false;
            Leave(0);
            Changed?.Invoke(before, null, "stopped");
        }

        /// <summary>Stops it for good and frees its copy of the asset.</summary>
        public void Dispose()
        {
            Stop();
            Disposed?.Invoke();
            foreach (var copy in copies)
                if (Application.isPlaying) UnityEngine.Object.Destroy(copy); else UnityEngine.Object.DestroyImmediate(copy);
            copies.Clear();
        }

        /// <summary>Tells the tree that something happened. In the next tick the transitions see it, and when none of them takes it, the tasks do.</summary>
        public void SendEvent(GameplayTag tag) { if (IsRunning) events.Add(tag); }

        /// <summary>Advances the tree.</summary>
        public void Tick(float dt)
        {
            if (!IsRunning || ticking) return;
            ticking = true;
            try
            {
                Time += dt;
                foreach (var state in active) state.ActiveTime += dt;
                if (active.Count == 0)
                {
                    if (!(ChooseFromTop() is { } path)) return;   // nothing can be entered yet
                    Go(path, 0, "start");
                }
                int heard = events.Count;
                if (!Interrupt(heard)) Tell(heard);
                events.RemoveRange(0, Mathf.Min(heard, events.Count));
                if (!IsRunning) return;
                Work(dt);
            }
            finally { ticking = false; }
        }

        #region Transitions
        // Whether a transition was followed.
        bool Interrupt(int heard)
        {
            for (int i = active.Count - 1; i >= 0; i--)
                foreach (var transition in active[i].transitions)
                {
                    if (transition.trigger == TransitionTrigger.Event)
                    {
                        bool happened = false;
                        for (int e = 0; e < heard && !happened; e++) happened = events[e].Matches(transition.eventTag);
                        if (happened && Follow(active[i], transition, transition.eventTag.ToString(), false)) return true;
                    }
                    else if (transition.trigger == TransitionTrigger.WhileActive && Follow(active[i], transition, "condition", true)) return true;
                }
            return false;
        }

        void Tell(int heard)
        {
            for (int e = 0; e < heard; e++)
                foreach (var state in active)
                    foreach (var task in state.tasks) if (task is { Result: TaskResult.Running }) task.OnEvent(events[e]);
        }

        void Work(float dt)
        {
            for (int i = 0; i < active.Count; i++)
            {
                var state = active[i];
                foreach (var task in state.tasks)
                {
                    if (task == null || task.Result != TaskResult.Running) continue;
                    task.Result = task.OnTick(dt);
                    if (!IsRunning || i >= active.Count || active[i] != state) return;   // the task stopped the tree
                }
            }
            // The innermost state that is over decides; one without tasks is over at once.
            for (int i = active.Count - 1; i >= 0; i--)
                if (ResultOf(active[i], i == active.Count - 1) is { } succeeded) { Complete(i, succeeded); return; }
        }

        static bool? ResultOf(StateTreeState state, bool innermost)
        {
            bool any = false, all = true, failed = false;
            foreach (var task in state.tasks)
            {
                if (task == null) continue;
                bool over = task.Result != TaskResult.Running;
                if (over && state.completion == StateCompletion.AnyTask) return task.Result == TaskResult.Succeeded;
                (any, all, failed) = (true, all && over, failed || task.Result == TaskResult.Failed);
            }
            if (!any) return innermost ? true : (bool?)null;
            return all ? !failed : (bool?)null;
        }

        void Complete(int index, bool succeeded)
        {
            string why = succeeded ? "succeeded" : "failed";
            for (int i = index; i >= 0; i--)
                foreach (var transition in active[i].transitions)
                {
                    bool fits = transition.trigger == TransitionTrigger.Completed || transition.trigger == (succeeded ? TransitionTrigger.Succeeded : TransitionTrigger.Failed);
                    if (fits && Follow(active[i], transition, why, false)) return;
                }
            Go(ChooseFromTop(), int.MaxValue, why);
        }

        bool Follow(StateTreeState from, StateTransition transition, string why, bool onlyIfNew)
        {
            foreach (var condition in transition.conditions) if (condition != null && !condition.Holds) return false;
            switch (transition.target)
            {
                case TransitionTarget.StopTree: Stop(); return true;
                case TransitionTarget.StartOver: return Try(ChooseFromTop(), int.MaxValue);
                case TransitionTarget.State: return Find(transition.state) is { } state && Try(Choose(state), state.Depth);
                default:
                    var level = from.Parent == null ? top : from.Parent.children;
                    for (int i = level.IndexOf(from) + 1; i < level.Count; i++) if (Try(Choose(level[i]), level[i].Depth)) return true;
                    return false;
            }

            // Asked every tick, so it must not restart what already runs.
            bool Try(List<StateTreeState> path, int depth)
            {
                if (path == null || onlyIfNew && Same(path)) return false;
                Go(path, depth, why);
                return true;
            }
        }

        bool Same(List<StateTreeState> path)
        {
            if (path.Count != active.Count) return false;
            for (int i = 0; i < path.Count; i++) if (path[i] != active[i]) return false;
            return true;
        }
        #endregion

        #region Choosing
        List<StateTreeState> ChooseFromTop()
        {
            foreach (var state in top) if (Choose(state) is { } path) return path;
            return null;
        }

        // The states from the top down to the innermost one that can be entered; null when there is none.
        List<StateTreeState> Choose(StateTreeState state)
        {
            var path = new List<StateTreeState>();
            for (var above = state.Parent; above != null; above = above.Parent) path.Insert(0, above);
            return Descend(state, path) ? path : null;
        }

        static bool Descend(StateTreeState state, List<StateTreeState> path)
        {
            if (!state.CanEnter()) return false;
            path.Add(state);
            if (state.children.Count == 0) return true;
            if (state.selection == StateSelection.InOrder)
            {
                foreach (var child in state.children) if (Descend(child, path)) return true;
            }
            else
            {
                // A state whose own children cannot be entered drops out, and another one is drawn.
                var left = new List<StateTreeState>(state.children);
                while (left.Count > 0)
                {
                    float total = 0f;
                    foreach (var child in left) total += child.weight;
                    float roll = UnityEngine.Random.value * total;
                    int pick = 0;
                    while (pick < left.Count - 1 && (roll -= left[pick].weight) >= 0f) pick++;
                    if (left[pick].weight > 0f && Descend(left[pick], path)) return true;
                    left.RemoveAt(pick);
                }
            }
            path.RemoveAt(path.Count - 1);
            return false;
        }
        #endregion

        // States that both paths share go on; from `restartDepth` on, and always the innermost one, they begin anew.
        void Go(List<StateTreeState> path, int restartDepth, string why)
        {
            var before = Current;
            int keep = 0;
            if (path != null)
            {
                while (keep < path.Count && keep < active.Count && path[keep] == active[keep]) keep++;
                keep = Mathf.Min(keep, restartDepth, path.Count - 1);
            }
            Leave(keep);
            if (path == null) { Changed?.Invoke(before, null, why + ", but no state can be entered"); return; }
            for (int i = keep; i < path.Count; i++)
            {
                var state = path[i];
                (state.IsActive, state.ActiveTime) = (true, 0f);
                active.Add(state);
            }
            Changed?.Invoke(before, Current, why);
            for (int i = keep; i < path.Count; i++)
                foreach (var task in path[i].tasks)
                {
                    if (task == null) continue;
                    task.Result = TaskResult.Running;
                    task.Result = task.OnEnter();
                    if (!IsRunning || !path[i].IsActive) return;
                }
        }

        void Leave(int keep)
        {
            for (int i = active.Count - 1; i >= keep; i--)
            {
                var state = active[i];
                active.RemoveAt(i);
                (state.IsActive, state.LeftAt) = (false, Time);
                for (int t = state.tasks.Count - 1; t >= 0; t--) state.tasks[t]?.OnExit();
            }
        }
    }
}

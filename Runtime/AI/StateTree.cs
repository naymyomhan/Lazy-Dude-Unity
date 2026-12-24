using System;
using System.Collections.Generic;
using LazyDude.Tags;
using UnityEngine;

namespace LazyDude.AI
{
    /// <summary>How a state with states below it picks one of them.</summary>
    public enum StateSelection
    {
        /// <summary>The first one, from above, whose conditions hold.</summary>
        InOrder,
        /// <summary>Any one whose conditions hold, by weight.</summary>
        Random,
    }

    /// <summary>When a state is over.</summary>
    public enum StateCompletion
    {
        /// <summary>When one of its tasks ends.</summary>
        AnyTask,
        /// <summary>When all of its tasks have ended; it failed if one of them did.</summary>
        AllTasks,
    }

    /// <summary>What makes a transition happen.</summary>
    public enum TransitionTrigger
    {
        /// <summary>The state is over, no matter how.</summary>
        Completed,
        /// <summary>The state is over and did what it should.</summary>
        Succeeded,
        /// <summary>The state is over without success.</summary>
        Failed,
        /// <summary>Asked in every tick, as long as the state or one below it runs.</summary>
        WhileActive,
        /// <summary>An event with a tag was sent to the tree.</summary>
        Event,
    }

    /// <summary>Where a transition goes.</summary>
    public enum TransitionTarget
    {
        /// <summary>To a certain state.</summary>
        State,
        /// <summary>To the next state on the same level whose conditions hold.</summary>
        NextState,
        /// <summary>Chooses anew from the top of the tree.</summary>
        StartOver,
        /// <summary>Ends the tree.</summary>
        StopTree,
    }

    /// <summary>A way out of a state.</summary>
    [Serializable] public class StateTransition
    {
        /// <summary>What makes it happen.</summary>
        public TransitionTrigger trigger = TransitionTrigger.Completed;
        /// <summary>The event it waits for; one with a tag below it counts too.</summary>
        public GameplayTag eventTag;
        /// <summary>Where it goes.</summary>
        public TransitionTarget target = TransitionTarget.StartOver;
        /// <summary>Id of the state it goes to.</summary>
        public int state;
        /// <summary>It only happens while all of these hold.</summary>
        [SerializeReference, SubclassPicker] public List<StateCondition> conditions = new List<StateCondition>();
    }

    /// <summary>One state of a <see cref="StateTree"/>. Together with a state, all the states above it are active.</summary>
    [Serializable] public class StateTreeState
    {
        /// <summary>Its name.</summary>
        public string name = "State";
        /// <summary>Its number inside the asset; never changes.</summary>
        public int id;
        /// <summary>Id of the state above it; 0 for one at the top.</summary>
        public int parent;
        /// <summary>A state that is switched off is never entered.</summary>
        public bool enabled = true;
        /// <summary>How it picks one of the states below it.</summary>
        public StateSelection selection;
        /// <summary>Its share when the state above picks at random.</summary>
        [Min(0f)] public float weight = 1f;
        /// <summary>When it is over.</summary>
        public StateCompletion completion;
        /// <summary>Another tree whose states run below this one.</summary>
        public StateTree subtree;
        /// <summary>It can be entered while all of these hold.</summary>
        [SerializeReference, SubclassPicker] public List<StateCondition> conditions = new List<StateCondition>();
        /// <summary>What it does.</summary>
        [SerializeReference, SubclassPicker] public List<StateTask> tasks = new List<StateTask>();
        /// <summary>The ways out, asked from above; without one, the state above is asked.</summary>
        public List<StateTransition> transitions = new List<StateTransition>();

        /// <summary>The asset that the running state was copied from.</summary>
        public StateTree Source { get; internal set; }
        /// <summary>Its id in that asset.</summary>
        public int SourceId { get; internal set; }
        /// <summary>The state above; null at the top.</summary>
        public StateTreeState Parent { get; internal set; }
        /// <summary>The states below, in order.</summary>
        public IReadOnlyList<StateTreeState> Children => children;
        /// <summary>It runs now.</summary>
        public bool IsActive { get; internal set; }
        /// <summary>Seconds since it was entered.</summary>
        public float ActiveTime { get; internal set; }
        /// <summary>Time of the tree when it was last left; negative infinity when it never ran.</summary>
        public float LeftAt { get; internal set; } = float.NegativeInfinity;

        internal readonly List<StateTreeState> children = new List<StateTreeState>();
        internal int Depth => Parent == null ? 0 : Parent.Depth + 1;

        /// <summary>All conditions hold.</summary>
        internal bool CanEnter()
        {
            if (!enabled) return false;
            foreach (var condition in conditions) if (condition != null && !condition.Holds) return false;
            return true;
        }
    }

    /// <summary>
    /// Behaviour as data: states inside states, each with conditions to enter it, tasks it does, and transitions out of
    /// it. Give it to a <see cref="StateTreeRunner"/>. Your game adds its own <see cref="StateTask"/> and
    /// <see cref="StateCondition"/> classes; they show up in the State Tree window (double-click the asset).
    /// </summary>
    [CreateAssetMenu(menuName = "LazyDude/State Tree")]
    public class StateTree : ScriptableObject, IValidated
    {
        /// <summary>All states. Those with the same parent are in the order in which they are asked.</summary>
        public List<StateTreeState> states = new List<StateTreeState>();

        /// <summary>The state with an id; null when there is none.</summary>
        public StateTreeState Find(int id) => id == 0 ? null : states.Find(s => s.id == id);
        /// <summary>The first state with a name; null when there is none.</summary>
        public StateTreeState Find(string stateName) => states.Find(s => s.name == stateName);
        /// <summary>The states below another one, in order; those at the top for 0.</summary>
        public IEnumerable<StateTreeState> ChildrenOf(int id) { foreach (var state in states) if (state.parent == id) yield return state; }

        /// <summary>Adds a state after the others of its parent.</summary>
        public StateTreeState Add(string stateName, StateTreeState parent = null)
        {
            var state = new StateTreeState { name = stateName, id = NewId(), parent = parent?.id ?? 0 };
            states.Add(state);
            return state;
        }

        /// <summary>An id that no state has.</summary>
        public int NewId() { int id = 0; foreach (var state in states) id = Mathf.Max(id, state.id); return id + 1; }

        /// <summary>It runs somewhere below itself.</summary>
        bool Contains(StateTree other, HashSet<StateTree> seen)
        {
            if (!seen.Add(this)) return false;
            foreach (var state in states) if (state.subtree && (state.subtree == other || state.subtree.Contains(other, seen))) return true;
            return false;
        }

        /// <inheritdoc/>
        public void Validate(List<string> problems)
        {
            if (states.Count == 0) problems.Add("The tree has no states. Double-click it and add one.");
            if (Contains(this, new HashSet<StateTree>())) problems.Add("The tree runs below itself. Take the subtree away that leads back to it.");
            foreach (var state in states)
            {
                string at = $"State '{state.name}': ";
                if (state.parent != 0 && Find(state.parent) == null) problems.Add(at + "the state above it is gone. Remove it.");
                if (state.conditions.Contains(null) || state.tasks.Contains(null)) problems.Add(at + "a condition or task has lost its class. Remove it.");
                var texts = new List<string>();
                foreach (var part in state.conditions) part?.Validate(texts);
                foreach (var part in state.tasks) part?.Validate(texts);
                foreach (var transition in state.transitions)
                {
                    if (transition.target == TransitionTarget.State && Find(transition.state) == null) texts.Add("a transition does not say to which state it goes.");
                    if (transition.trigger == TransitionTrigger.Event && !transition.eventTag.IsValid) texts.Add("a transition waits for an event without a tag.");
                    if (transition.conditions.Contains(null)) texts.Add("a condition of a transition has lost its class. Remove it.");
                    foreach (var part in transition.conditions) part?.Validate(texts);
                }
                foreach (string text in texts) problems.Add(at + text);
            }
        }
    }
}

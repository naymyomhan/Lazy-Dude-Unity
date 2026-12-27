using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using LazyDude.Tags;
using UnityEngine;

namespace LazyDude.AI
{
    /// <summary>How far a task is.</summary>
    public enum TaskResult
    {
        /// <summary>It goes on.</summary>
        Running,
        /// <summary>It has done what it should.</summary>
        Succeeded,
        /// <summary>It could not.</summary>
        Failed,
    }

    /// <summary>What the conditions and tasks of a state tree share. Every character has its own copy of each.</summary>
    [Serializable] public abstract class StateTreePart
    {
        /// <summary>The running tree.</summary>
        public StateTreeInstance Tree { get; private set; }
        /// <summary>The state it belongs to.</summary>
        public StateTreeState State { get; private set; }
        /// <summary>The object the tree runs on.</summary>
        protected GameObject Owner => Tree.Owner;
        /// <summary>The AI on that object, for movement and its target; null when nothing implements <see cref="IAgent"/>.</summary>
        protected IAgent Agent => Tree.Agent;

        internal void Bind(StateTreeInstance tree, StateTreeState state) { (Tree, State) = (tree, state); OnBound(); }

        /// <summary>Called once before the tree starts; the place to look for components.</summary>
        protected virtual void OnBound() { }

        /// <summary>A few words for the State Tree window, for example "Wait 3 s".</summary>
        public virtual string Describe() => Words(GetType().Name);

        /// <summary>Adds one sentence per setting that makes no sense.</summary>
        public virtual void Validate(List<string> problems) { }

        /// <summary>A class name as words, without the kind at its end.</summary>
        public static string Words(string className) => Regex.Replace(Regex.Replace(className, "(?<=.)(Task|Condition|Sense|Generator|Test|Place)$", ""), "(?<=[a-z0-9])(?=[A-Z])", " ");
    }

    /// <summary>
    /// Something a state does while it runs. Derive from it, mark the class [Serializable], and return Succeeded or
    /// Failed when it is over. A task that only accompanies the state never ends: it leaves the state to the others.
    /// </summary>
    [Serializable] public abstract class StateTask : StateTreePart
    {
        /// <summary>How far it is.</summary>
        public TaskResult Result { get; internal set; }

        /// <summary>The state begins.</summary>
        protected internal virtual TaskResult OnEnter() => TaskResult.Running;
        /// <summary>Called every tick until it ends.</summary>
        protected internal virtual TaskResult OnTick(float dt) => TaskResult.Running;
        /// <summary>An event was sent to the tree while the state runs, and no transition took it.</summary>
        protected internal virtual void OnEvent(GameplayTag tag) { }
        /// <summary>The state ends, also when it is cut short. Undo here what <see cref="OnEnter"/> started.</summary>
        protected internal virtual void OnExit() { }
    }

    /// <summary>A question that a state or a transition asks. Derive from it and mark the class [Serializable].</summary>
    [Serializable] public abstract class StateCondition : StateTreePart
    {
        /// <summary>Turns the answer around.</summary>
        [Tooltip("Holds when the answer is no.")]
        public bool not;

        /// <summary>The answer.</summary>
        protected abstract bool Test();
        /// <summary>The answer, turned around if asked for.</summary>
        public bool Holds => Test() != not;
        /// <summary>In words, with "not" where it belongs.</summary>
        public string Text => (not ? "not " : "") + Describe();
    }
}

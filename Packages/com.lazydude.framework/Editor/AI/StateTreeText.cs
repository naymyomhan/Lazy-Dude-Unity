using System.Collections.Generic;
using System.Linq;

namespace LazyDude.AI.EditorTools
{
    /// <summary>What a state tree says, in words.</summary>
    static class StateTreeText
    {
        public const string NextState = "Next State", StartOver = "Start Over", StopTree = "Stop the Tree";

        public static string Conditions(IEnumerable<StateCondition> conditions) => string.Join(" and ", conditions.Select(c => c == null ? "?" : c.Text));

        public static string Tasks(StateTreeState state)
        {
            var parts = state.tasks.Select(t => t == null ? "?" : t.Describe()).ToList();
            if (state.subtree) parts.Add($"runs {state.subtree.name}");
            return string.Join(", ", parts);
        }

        public static string Transitions(StateTree tree, StateTreeState state) => string.Join(";  ", state.transitions.Select(t => Transition(tree, t)));

        public static string Transition(StateTree tree, StateTransition transition)
        {
            string when = transition.trigger switch
            {
                TransitionTrigger.Completed => "then",
                TransitionTrigger.Succeeded => "success",
                TransitionTrigger.Failed => "failure",
                TransitionTrigger.Event => transition.eventTag.IsValid ? transition.eventTag.ShortName : "event ?",
                _ => "",
            };
            string only = Conditions(transition.conditions);
            if (only != "") when += when == "" ? only : $", if {only}";
            return $"{(when == "" ? "at once" : when)} → {Target(tree, transition)}";
        }

        public static string Target(StateTree tree, StateTransition transition) => transition.target switch
        {
            TransitionTarget.State => tree.Find(transition.state)?.name ?? "?",
            TransitionTarget.NextState => NextState,
            TransitionTarget.StartOver => StartOver,
            _ => StopTree,
        };

        /// <summary>The names of the states above it and its own.</summary>
        public static string Path(StateTree tree, StateTreeState state)
        {
            string path = state.name;
            for (var above = tree.Find(state.parent); above != null && path.Length < 500; above = tree.Find(above.parent)) path = above.name + " / " + path;
            return path;
        }
    }
}

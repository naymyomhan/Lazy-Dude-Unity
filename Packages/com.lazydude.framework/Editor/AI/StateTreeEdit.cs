using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;

namespace LazyDude.AI.EditorTools
{
    /// <summary>Changes the shape of a state tree. Every change can be undone.</summary>
    public static class StateTreeEdit
    {
        static void Change(StateTree tree, string what, Action change)
        {
            Undo.RegisterCompleteObjectUndo(tree, what);
            change();
            EditorUtility.SetDirty(tree);
        }

        /// <summary>Adds a state right after another one, or as the last one below a parent.</summary>
        public static StateTreeState Add(StateTree tree, StateTreeState after, int parent)
        {
            StateTreeState added = null;
            Change(tree, "Add State", () =>
            {
                added = new StateTreeState { id = tree.NewId(), parent = parent, name = FreeName(tree, "State") };
                int index = after == null ? -1 : tree.states.IndexOf(after);
                if (index < 0) tree.states.Add(added); else tree.states.Insert(index + 1, added);
            });
            return added;
        }

        static string FreeName(StateTree tree, string name)
        {
            if (tree.Find(name) == null) return name;
            int number = 2;
            while (tree.Find($"{name} {number}") != null) number++;
            return $"{name} {number}";
        }

        /// <summary>A state and everything below it.</summary>
        public static List<StateTreeState> Family(StateTree tree, StateTreeState state)
        {
            var family = new List<StateTreeState> { state };
            for (int i = 0; i < family.Count; i++) family.AddRange(tree.ChildrenOf(family[i].id));
            return family;
        }

        /// <summary>Copies a state with everything below it. Transitions inside the copied part lead to the copies.</summary>
        public static StateTreeState Duplicate(StateTree tree, StateTreeState state)
        {
            // A copy of the whole asset has conditions and tasks of its own; the states move over from it.
            var copy = UnityEngine.Object.Instantiate(tree);
            var family = Family(copy, copy.Find(state.id));
            Change(tree, "Duplicate State", () =>
            {
                int next = tree.NewId();
                var ids = family.ToDictionary(s => s.id, _ => next++);
                family[0].name = FreeName(tree, family[0].name);
                foreach (var member in family)
                {
                    member.id = ids[member.id];
                    if (ids.TryGetValue(member.parent, out int parent)) member.parent = parent;
                    foreach (var transition in member.transitions) if (ids.TryGetValue(transition.state, out int target)) transition.state = target;
                }
                tree.states.InsertRange(tree.states.IndexOf(state) + 1, family);
            });
            UnityEngine.Object.DestroyImmediate(copy);
            return family[0];
        }

        /// <summary>Removes a state with everything below it. Transitions to it start over instead.</summary>
        public static void Remove(StateTree tree, StateTreeState state) => Change(tree, "Remove State", () =>
        {
            var gone = new HashSet<int>(Family(tree, state).Select(s => s.id));
            tree.states.RemoveAll(s => gone.Contains(s.id));
            foreach (var transition in tree.states.SelectMany(s => s.transitions))
                if (transition.target == TransitionTarget.State && gone.Contains(transition.state)) (transition.target, transition.state) = (TransitionTarget.StartOver, 0);
        });

        /// <summary>Takes over a new order, as pairs of a state and its parent from top to bottom.</summary>
        public static void Arrange(StateTree tree, List<(int id, int parent)> order) => Change(tree, "Move State", () =>
        {
            var states = order.Select(o => (state: tree.Find(o.id), o.parent)).Where(o => o.state != null).ToList();
            foreach (var (state, parent) in states) state.parent = parent;
            tree.states = states.Select(o => o.state).ToList();
        });
    }
}

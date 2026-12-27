using System;
using System.Collections.Generic;
using System.Linq;
using LazyDude.EditorTools;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.AI.EditorTools
{
    /// <summary>All settings of one state, in the order in which they matter: when it is entered, what it does, how it is left.</summary>
    [NoAutoStaticsCleanup]
    class StateDetails : VisualElement
    {
        static readonly (TransitionTrigger trigger, string text)[] Triggers =
        {
            (TransitionTrigger.Completed, "When it is over"), (TransitionTrigger.Succeeded, "When it succeeds"), (TransitionTrigger.Failed, "When it fails"),
            (TransitionTrigger.WhileActive, "As soon as"), (TransitionTrigger.Event, "On event"),
        };

        readonly StateTree tree;

        /// <param name="tree">The asset.</param>
        /// <param name="serialized">The asset, for its fields.</param>
        /// <param name="index">Place of the state in the list of the asset.</param>
        public StateDetails(StateTree tree, SerializedObject serialized, int index)
        {
            this.tree = tree;
            var state = tree.states[index];
            var property = serialized.FindProperty("states").GetArrayElementAtIndex(index);
            var children = tree.ChildrenOf(state.id).ToList();
            SerializedProperty Of(string field) => property.FindPropertyRelative(field);

            var name = new TextField("Name") { bindingPath = Of("name").propertyPath, isDelayed = true };
            Add(EditorUi.Box("section", name, new PropertyField(Of("enabled"), "Enabled") { tooltip = "A state that is switched off is never entered." }));

            var enter = EditorUi.Section("Enter When", Quiet(state.conditions.Count == 0 ? "Always, when its turn comes." : "All of these hold."), new CardList(Of("conditions"), "Condition", typeof(StateCondition)));
            if (tree.Find(state.parent) is { selection: StateSelection.Random }) enter.Add(new PropertyField(Of("weight")) { tooltip = "Its share beside the other states of this level." });
            Add(enter);

            var does = EditorUi.Section("Do", new CardList(Of("tasks"), "Task", typeof(StateTask)));
            if (state.tasks.OfType<MovesetTask>().FirstOrDefault() is { } fight) does.Add(EditorUi.Button("Open Moveset", "Shows what it chooses from. Without a moveset of its own, every character brings its own one.", () => MovesetWindow.Open(fight.moveset)));
            var completion = new PropertyField(Of("completion"), "Is Over After") { tooltip = "When the state is over: after the first task that ends, or after all of them." };
            does.Add(completion);
            does.Add(new PropertyField(Of("subtree")) { tooltip = "Another state tree that runs below this state." });
            if (children.Count > 0) does.Add(new PropertyField(Of("selection"), "Pick a State Below") { tooltip = "In Order takes the first one that can be entered. Random draws by weight." });
            Add(does);

            Add(EditorUi.Section("Then", Quiet(state.transitions.Count > 0 ? "The first one that fits is taken; without one, the state above is asked."
                : tree.Find(state.parent) is { } above ? $"The state above, {above.name}, says how it goes on." : "When it is over, the tree starts over."),
                new CardList(Of("transitions"), "Transition", null, TransitionCard)));
            this.Bind(serialized);
        }

        static Label Quiet(string text) => EditorUi.Hint(text);

        VisualElement TransitionCard(SerializedProperty transition)
        {
            transition = transition.Copy();
            SerializedProperty trigger = transition.FindPropertyRelative("trigger"), target = transition.FindPropertyRelative("target"), state = transition.FindPropertyRelative("state");
            var tag = new PropertyField(transition.FindPropertyRelative("eventTag"), "");
            tag.AddToClassList("tool__grow");
            var when = new PopupField<string>(Triggers.Select(t => t.text).ToList(), TextOf(trigger));
            when.AddToClassList("transition__when");
            var hint = EditorUi.Hint("");
            when.RegisterValueChangedCallback(e =>
            {
                trigger.enumValueIndex = (int)Triggers.First(t => t.text == e.newValue).trigger;
                trigger.serializedObject.ApplyModifiedProperties();
            });
            when.TrackPropertyValue(trigger, p => { when.SetValueWithoutNotify(TextOf(p)); ShowTag(); });

            var targets = new List<(string text, TransitionTarget kind, int state)>
            {
                (StateTreeText.NextState, TransitionTarget.NextState, 0), (StateTreeText.StartOver, TransitionTarget.StartOver, 0), (StateTreeText.StopTree, TransitionTarget.StopTree, 0),
            };
            Button go = null;
            go = EditorUi.Button("", "Where it goes.", () =>
            {
                var menu = new GenericMenu();
                foreach (var (text, kind, _) in targets) menu.AddItem(new GUIContent(text), target.enumValueIndex == (int)kind, () => Go(kind, 0));
                menu.AddSeparator("");
                foreach (var goal in InTreeOrder())
                    menu.AddItem(new GUIContent(StateTreeText.Path(tree, goal).Replace(" / ", " › ")), target.enumValueIndex == (int)TransitionTarget.State && state.intValue == goal.id, () => Go(TransitionTarget.State, goal.id));
                menu.DropDown(go.worldBound);
            });
            go.AddToClassList("transition__target");
            go.TrackPropertyValue(target, _ => ShowTarget());
            go.TrackPropertyValue(state, _ => ShowTarget());
            ShowTag();
            ShowTarget();
            var card = EditorUi.Box("", EditorUi.Box("transition__line", when, tag), EditorUi.Box("transition__line", EditorUi.Text("go to", "transition__word"), go), hint,
                new CardList(transition.FindPropertyRelative("conditions"), "Only If", typeof(StateCondition)));
            return card;

            string TextOf(SerializedProperty p) => Triggers.First(t => (int)t.trigger == p.enumValueIndex).text;

            void ShowTag()
            {
                bool isEvent = trigger.enumValueIndex == (int)TransitionTrigger.Event;
                EditorUi.Show(tag, isEvent);
                hint.text = trigger.enumValueIndex == (int)TransitionTrigger.WhileActive ? "Asked in every tick; it can cut the state short." : "";
                EditorUi.Show(hint, hint.text != "");
            }

            void ShowTarget()
            {
                var goal = tree.Find(state.intValue);
                bool lost = target.enumValueIndex == (int)TransitionTarget.State && goal == null;
                go.text = lost ? "Choose a state…" : target.enumValueIndex == (int)TransitionTarget.State ? goal.name : targets.First(t => (int)t.kind == target.enumValueIndex).text;
                go.EnableInClassList("picker__type--none", lost);
            }

            void Go(TransitionTarget kind, int id)
            {
                transition.serializedObject.Update();
                target.enumValueIndex = (int)kind;
                state.intValue = id;
                transition.serializedObject.ApplyModifiedProperties();
                ShowTarget();
            }
        }

        IEnumerable<StateTreeState> InTreeOrder(int parent = 0)
        {
            foreach (var state in tree.ChildrenOf(parent).ToList())
            {
                yield return state;
                foreach (var below in InTreeOrder(state.id)) yield return below;
            }
        }
    }
}

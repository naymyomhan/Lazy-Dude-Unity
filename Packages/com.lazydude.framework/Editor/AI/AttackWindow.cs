using System;
using System.Collections.Generic;
using System.Linq;
using LazyDude.Animation.EditorTools;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace LazyDude.AI.EditorTools
{
    /// <summary>
    /// Makes a new attack from a clip: like one that the entry has, which is there complete when the window opens; then the clip
    /// is exchanged, and what follows from it can be dragged.
    /// </summary>
    sealed class AttackWindow : AttackForm
    {
        const string NoMove = "Nothing yet";

        AttackPlan plan;
        Action<CatalogMade> made;
        TextField nameField;
        PopupField<string> moveField;
        VisualElement choices;
        Label also;

        /// <summary>Opens it.</summary>
        /// <param name="plan">The new attack, as it is made like another one.</param>
        /// <param name="kind">How the attacks of the game play their montage.</param>
        /// <param name="made">Gets what was made.</param>
        public static AttackWindow Open(AttackPlan plan, AttackKind kind, Action<CatalogMade> made)
        {
            var window = Open<AttackWindow>($"New Attack: {plan.Entry.name}", kind, plan.Entry);
            window.Begin(plan, made);
            return window;
        }

        void Begin(AttackPlan of, Action<CatalogMade> then)
        {
            (plan, made) = (of, then);
            if (plan.Attacks.Count == 0 || !plan.Database)
            {
                rootVisualElement.Add(EditorUi.Empty(plan.Attacks.Count == 0 ? $"{plan.Entry.name} has no attack yet that plays a montage, and a new one is made like another one." : "The character has no Animation Database, so nobody knows its clips. Give its Montage Player one."));
                return;
            }
            nameField = new TextField("Name") { value = plan.Name, tooltip = "The move is called so; its file and its sections follow." };
            nameField.RegisterValueChangedCallback(e => { plan.Name = e.newValue; Say(); });
            var like = new PopupField<Object>("Like", plan.Attacks.ToList(), plan.Like, NameOf, NameOf) { tooltip = "The new one begins as this one is: its damage, what it hits with, its sounds and its times." };
            like.RegisterValueChangedCallback(e => { plan.SetLike(e.newValue); nameField.SetValueWithoutNotify(plan.Name); ShowLike(); });
            moveField = new PopupField<string>("Like", new List<string> { NoMove }, 0) { tooltip = "The new attack takes the place of the other one in a copy of this move; the rest of a combo stays. Nothing Yet: only the attack is made." };
            moveField.RegisterValueChangedCallback(e => { plan.SetMove(e.newValue == NoMove ? null : e.newValue); ShowChoices(); Say(); });
            EditorUi.Show(moveField, plan.Order == null);
            Build(EditorUi.Box("attack__head", nameField, like), "Create", "Makes the attack, its sections and its place. What exists stays as it is.",
                EditorUi.Heading(plan.Order == null ? "As a Move" : "In Its Order"), moveField, choices = new VisualElement(), also = EditorUi.Hint(""));
            ShowLike();
            nameField.schedule.Execute(() => { nameField.Focus(); nameField.SelectAll(); });
        }

        static string NameOf(Object one) => one ? one.name : "";

        void ShowLike()
        {
            ShowRun(plan.Montage);
            moveField.choices = plan.Users.Append(NoMove).ToList();
            moveField.SetValueWithoutNotify(plan.Move ?? NoMove);
            ShowChoices();
            Say();
        }

        void ShowChoices()
        {
            choices.Clear();
            if (plan.Order != null)
            {
                var on = new Toggle { text = $"Behind {plan.Like.name} in {plan.Order.Title}", value = plan.InOrder, tooltip = "Off: only the attack is made. It can be put into the list later." };
                on.RegisterValueChangedCallback(e => { plan.InOrder = e.newValue; Say(); });
                choices.Add(EditorUi.Box("attack__choice", on));
                return;
            }
            foreach (var choice in plan.Choices)
            {
                string metres = float.IsPositiveInfinity(choice.to) ? $"from {choice.from:0.#} m on" : $"{choice.from:0.#} to {choice.to:0.#} m";
                var on = new Toggle { text = choice.situation, value = choice.on };
                var share = EditorUi.Text("", "attack__share");
                void Share() => share.text = $"{metres}: {plan.Move} {choice.before:0} %" + (choice.on ? $" → both {choice.after:0} %" : "");
                on.tooltip = $"Where {plan.Move} is chosen. The new move is chosen there as often as that one.";
                on.RegisterValueChangedCallback(e => { choice.on = e.newValue; Share(); });
                Share();
                choices.Add(EditorUi.Box("attack__choice", on, share));
            }
            if (plan.Move == null) choices.Add(EditorUi.Hint(plan.Moves ? "Only the attack is made. A move of the moveset can use it later." : "It has no moveset, so only the attack is made."));
            else if (plan.Choices.Count == 0) choices.Add(EditorUi.Hint($"No situation chooses {plan.Move}, so the new move is there, but nobody chooses it yet."));
        }

        protected override RunDraft Draft => plan.Draft;
        protected override List<string> Problems => plan.Problems();
        protected override string Files => $"Makes {System.IO.Path.GetFileNameWithoutExtension(plan.Path)}, with its clips in {plan.Into}{(plan.IsIntoNew ? ", which is new" : "")}.";

        protected override void Follow()
        {
            var others = plan.AlsoFor();
            also.text = others.Count == 0 ? "" : plan.Order != null ? $"{Several(others, "takes", "take")} the list over, and {(others.Count > 1 ? "get" : "gets")} it too."
                : $"{Several(others, "fights", "fight")} by {plan.Moves.name} as well, and {(others.Count > 1 ? "get" : "gets")} the move too.";
        }

        protected override void Do()
        {
            var files = plan.Make(Farther);
            // An attack that nobody does is on no page, so there is nothing that could be left over after Undo.
            if (plan.IsUsed) made?.Invoke(files); else EditorGUIUtility.PingObject(files.files[0]);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using LazyDude.Animation.EditorTools;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace LazyDude.AI.EditorTools
{
    /// <summary>
    /// Makes a new attack from a clip: like one that the entry has, which is there complete when the window opens; then the clip
    /// is exchanged, and what follows from it can be dragged.
    /// </summary>
    class AttackWindow : EditorWindow
    {
        const string NoMove = "Nothing yet";

        AttackPlan plan;
        AttackKind kind;
        Action<CatalogMade> made;
        RunDraftView view;
        float? reached;   // how far the other one reaches
        TextField nameField;
        PopupField<string> moveField;
        VisualElement choices, problems;
        Label files, also;
        Button create;

        /// <summary>Opens it.</summary>
        /// <param name="plan">The new attack, as it is made like another one.</param>
        /// <param name="kind">How the attacks of the game play their montage.</param>
        /// <param name="made">Gets what was made.</param>
        public static AttackWindow Open(AttackPlan plan, AttackKind kind, Action<CatalogMade> made)
        {
            var window = CreateInstance<AttackWindow>();
            window.titleContent = new GUIContent($"New Attack: {plan.Entry.name}");
            window.minSize = new Vector2(900f, 560f);
            window.ShowUtility();
            window.Begin(plan, kind, made);
            return window;
        }

        // After the scripts were compiled it does not know any more what it was opened for.
        void OnEnable() => EditorApplication.delayCall += () => { if (this && plan == null) Close(); };
        void OnDisable() => view?.Dispose();

        void Begin(AttackPlan of, AttackKind how, Action<CatalogMade> then)
        {
            (plan, kind, made) = (of, how, then);
            var root = rootVisualElement;
            EditorUi.Style(root);
            if (plan.Attacks.Count == 0 || !plan.Database)
            {
                root.Add(EditorUi.Empty(plan.Attacks.Count == 0 ? $"{plan.Entry.name} has no attack yet that plays a montage, and a new one is made like another one." : "The character has no Animation Database, so nobody knows its clips. Give its Montage Player one."));
                return;
            }
            nameField = new TextField("Name") { value = plan.Name, tooltip = "The move is called so; its file and its sections follow." };
            nameField.RegisterValueChangedCallback(e => { plan.Name = e.newValue; Say(); });
            var like = new PopupField<Object>("Like", plan.Attacks.ToList(), plan.Like, NameOf, NameOf) { tooltip = "The new one begins as this one is: its damage, what it hits with, its sounds and its times." };
            like.RegisterValueChangedCallback(e => { plan.SetLike(e.newValue); nameField.SetValueWithoutNotify(plan.Name); ShowLike(); });

            view = new RunDraftView();
            view.Changed += Say;
            var side = new ScrollView();
            side.AddToClassList("tool__side");
            side.Add(view.Details);
            side.Add(EditorUi.Heading("As a Move"));
            side.Add(moveField = new PopupField<string>("Like", new List<string> { NoMove }, 0) { tooltip = "The new attack takes the place of the other one in a copy of this move; the rest of a combo stays. Nothing Yet: only the attack is made." });
            moveField.RegisterValueChangedCallback(e => { plan.SetMove(e.newValue == NoMove ? null : e.newValue); ShowChoices(); Say(); });
            side.Add(choices = new VisualElement());
            side.Add(also = EditorUi.Hint(""));

            create = EditorUi.Button("Create", "Makes the attack, its sections and its move. What exists stays as it is.", Create);
            root.Add(EditorUi.Box("attack__head", nameField, like));
            var split = EditorUi.Split(1, 330f, TwoPaneSplitViewOrientation.Horizontal, "attack-side", view, side);
            split.AddToClassList("attack");
            root.Add(split);
            root.Add(problems = new VisualElement());
            root.Add(EditorUi.Box("attack__foot", files = EditorUi.Hint(""), EditorUi.Button("Cancel", "", Close), create));
            ShowLike();
            nameField.schedule.Execute(() => { nameField.Focus(); nameField.SelectAll(); });
        }

        static string NameOf(Object one) => one ? one.name : "";

        internal RunDraftView View => view;

        void ShowLike()
        {
            var montage = plan.Montage;
            var character = plan.Entry is GameObject body && body.GetComponentInChildren<Animator>() ? body : montage.previewCharacter ? montage.previewCharacter : MontageChecks.Users(montage).FirstOrDefault();
            view.Show(plan.Draft, character, kind.Item(plan.Entry, montage), montage.previewSocket);
            reached = view.ReachOf(plan.Draft);
            moveField.choices = plan.Users.Append(NoMove).ToList();
            moveField.SetValueWithoutNotify(plan.Move ?? NoMove);
            ShowChoices();
            Say();
        }

        void ShowChoices()
        {
            choices.Clear();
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

        void Say()
        {
            var wrong = plan.Problems();
            problems.Clear();
            foreach (string text in wrong) problems.Add(EditorUi.Box("summary summary--problem", new Label(text)));
            var others = plan.AlsoFor();
            also.text = others.Count == 0 ? "" : $"{string.Join(", ", others.Take(4))}{(others.Count > 4 ? $" and {others.Count - 4} more fight" : others.Count > 1 ? " fight" : " fights")} by {plan.Moves.name} as well, and get{(others.Count > 1 ? "" : "s")} the move too.";
            files.text = wrong.Count > 0 ? "" : $"Makes {System.IO.Path.GetFileNameWithoutExtension(plan.Path)}, with its clips in {plan.Into}{(plan.IsIntoNew ? ", which is new" : "")}.";
            create.SetEnabled(wrong.Count == 0 && !EditorApplication.isPlayingOrWillChangePlaymode);
        }

        /// <summary>Metres that it reaches farther than the one that it is made like, in steps that one would type.</summary>
        internal float Farther => reached is { } before && view.ReachOf(plan.Draft) is { } now ? Mathf.Round((now - before) * 20f) / 20f : 0f;

        internal void Create()
        {
            CatalogMade files;
            try { files = plan.Make(Farther); }
            catch (Exception e)
            {
                Debug.LogException(e);
                Say();
                problems.Add(EditorUi.Box("summary summary--problem", new Label($"Nothing was made. {e.Message}")));
                return;
            }
            Close();
            // An attack that no move uses is on no page, so there is nothing that could be left over after Undo.
            if (plan.Move != null) made?.Invoke(files); else EditorGUIUtility.PingObject(files.files[0]);
        }
    }
}

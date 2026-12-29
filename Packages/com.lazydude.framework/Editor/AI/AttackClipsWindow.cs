using System.Collections.Generic;
using System.Linq;
using LazyDude.Animation.EditorTools;
using LazyDude.EditorTools;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.AI.EditorTools
{
    /// <summary>Edits the clips and times of an attack that exists, in the way in which a new one is made.</summary>
    sealed class AttackClipsWindow : AttackForm
    {
        AttackClips clips;
        Toggle fit;

        /// <summary>Opens it.</summary>
        /// <param name="clips">The attack.</param>
        /// <param name="kind">How the attacks of the game play their montage.</param>
        public static AttackClipsWindow Open(AttackClips clips, AttackKind kind)
        {
            var window = Open<AttackClipsWindow>($"Clips: {clips.Attack.name}", kind, clips.Entry);
            window.Begin(clips);
            return window;
        }

        void Begin(AttackClips of)
        {
            clips = of;
            if (!clips.Draft.Database)
            {
                rootVisualElement.Add(EditorUi.Empty("The character has no Animation Database, so nobody knows its clips. Give its Montage Player one."));
                return;
            }
            var who = new VisualElement();
            if (clips.Users.Count > 0) who.Add(EditorUi.Hint($"{Several(clips.Users, "has", "have")} this attack too, and what is changed here changes there as well. Make Its Own on the page gives this one its own."));
            if (clips.Others.Count > 0) who.Add(EditorUi.Hint($"{Several(clips.Others, "plays", "play")} the same clips and windows, and stays as it is: {clips.Attack.name} gets sections of its own."));
            fit = new Toggle { value = clips.FitMoves, tooltip = "The distance from which these moves are begun changes by as much: " + string.Join(", ", clips.Moves.Select(m => $"{m.move.name} ({m.set.name})")) };
            fit.AddToClassList("attack__fit");
            fit.RegisterValueChangedCallback(e => clips.FitMoves = e.newValue);
            Build(null, "Save", "Writes the clips and windows of the attack. It can be undone.", who, fit);
            ShowRun(clips.Montage);
            Say();
        }

        protected override RunDraft Draft => clips.Draft;
        protected override List<string> Problems => clips.Problems();
        protected override bool IsReady => clips.HasChanged;
        protected override string Files => clips.HasChanged ? $"Writes {string.Join(", ", clips.Names())} of {clips.Montage.name}." : "Nothing is changed yet.";

        protected override void Follow()
        {
            float farther = Farther;
            EditorUi.Show(fit, farther != 0f && clips.Moves.Count > 0);
            fit.text = $"It reaches {Mathf.Abs(farther):0.00} m {(farther > 0f ? "farther" : "less far")}, and its {(clips.Moves.Count == 1 ? "move is" : "moves are")} begun from as much {(farther > 0f ? "farther away" : "nearer")}";
        }

        protected override void Do() => clips.Save(Farther);
    }
}

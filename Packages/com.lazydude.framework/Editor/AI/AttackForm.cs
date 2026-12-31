using System;
using System.Collections.Generic;
using System.Linq;
using LazyDude.Animation;
using LazyDude.Animation.EditorTools;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace LazyDude.AI.EditorTools
{
    /// <summary>What the windows for a new attack and for the clips of one that exists have in common: the run in the middle, the values beside it, what speaks against it, and the button that does it.</summary>
    abstract class AttackForm : EditorWindow
    {
        AttackKind kind;
        Object entry;
        float? reached;   // how far it reached in the beginning
        VisualElement problems;
        Label files;
        Button go;

        internal RunDraftView View { get; private set; }
        /// <summary>The run that is edited.</summary>
        protected abstract RunDraft Draft { get; }
        /// <summary>What speaks against doing it.</summary>
        protected abstract List<string> Problems { get; }
        /// <summary>What is going to be written, in a sentence.</summary>
        protected abstract string Files { get; }
        /// <summary>There is something to do.</summary>
        protected virtual bool IsReady => true;
        /// <summary>Brings the parts of its own up to date.</summary>
        protected abstract void Follow();
        /// <summary>Does it. The window is closed when it worked.</summary>
        protected abstract void Do();

        /// <summary>Metres that it reaches farther than in the beginning, in steps that one would type.</summary>
        internal float Farther => reached is { } before && View.ReachOf(Draft) is { } now ? Mathf.Round((now - before) * 20f) / 20f : 0f;

        // After the scripts were compiled it does not know any more what it was opened for.
        void OnEnable() => EditorApplication.delayCall += () => { if (this && kind == null) Close(); };
        void OnDisable() => View?.Dispose();

        /// <summary>Opens it.</summary>
        protected static T Open<T>(string title, AttackKind kind, Object entry) where T : AttackForm
        {
            var window = CreateInstance<T>();
            (window.kind, window.entry) = (kind, entry);
            window.titleContent = new GUIContent(title);
            window.minSize = new Vector2(900f, 560f);
            window.ShowUtility();
            EditorUi.Style(window.rootVisualElement);
            return window;
        }

        /// <summary>Builds it.</summary>
        /// <param name="head">What stands above the run; null for nothing.</param>
        /// <param name="verb">The text of the button.</param>
        /// <param name="tooltip">What the button does.</param>
        /// <param name="beside">What stands below the values of the run.</param>
        protected void Build(VisualElement head, string verb, string tooltip, params VisualElement[] beside)
        {
            View = new RunDraftView();
            View.Changed += Say;
            var side = new ScrollView();
            side.AddToClassList("tool__side");
            side.Add(View.Details);
            foreach (var part in beside) side.Add(part);
            if (head != null) rootVisualElement.Add(head);
            var split = EditorUi.Split(1, 330f, TwoPaneSplitViewOrientation.Horizontal, "attack-side", View, side);
            split.AddToClassList("attack");
            rootVisualElement.Add(split);
            rootVisualElement.Add(problems = new VisualElement());
            rootVisualElement.Add(EditorUi.Box("attack__foot", files = EditorUi.Hint(""), EditorUi.Button("Cancel", "", Close), go = EditorUi.Button(verb, tooltip, Try)));
        }

        /// <summary>Shows the run as it is in the beginning.</summary>
        protected void ShowRun(MontageAsset montage)
        {
            var character = entry is GameObject body && body.GetComponentInChildren<Animator>() ? body : montage.previewCharacter ? montage.previewCharacter : MontageChecks.Users(montage).FirstOrDefault();
            var (item, socket) = MoveFilms.InHand(entry, kind, montage);
            View.Show(Draft, character, item, socket);
            reached = View.ReachOf(Draft);
        }

        /// <summary>Says what is going to happen, and what speaks against it.</summary>
        protected void Say()
        {
            Follow();
            var wrong = Problems;
            problems.Clear();
            foreach (string text in wrong) problems.Add(Problem(text));
            files.text = wrong.Count > 0 ? "" : Files;
            go.SetEnabled(wrong.Count == 0 && IsReady && !EditorApplication.isPlayingOrWillChangePlaymode);
        }

        static VisualElement Problem(string text) => EditorUi.Box("summary summary--problem", new Label(text));

        /// <summary>Does it, as the button does.</summary>
        internal void Try()
        {
            try { Do(); }
            catch (Exception e)
            {
                Debug.LogException(e);
                Say();
                problems.Add(Problem($"Nothing was changed. {e.Message}"));
                return;
            }
            Close();
        }

        /// <summary>"A, B, C and 2 more fight", for a sentence about who gets something too.</summary>
        protected static string Several(IReadOnlyList<string> names, string one, string more)
            => string.Join(", ", names.Take(4)) + (names.Count > 4 ? $" and {names.Count - 4} more " : " ") + (names.Count > 1 ? more : one);
    }
}

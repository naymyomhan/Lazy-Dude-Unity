using System;
using System.Collections.Generic;
using System.Linq;
using LazyDude.Animation;
using LazyDude.Animation.EditorTools;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.AI.EditorTools
{
    /// <summary>
    /// Plays a move with the character that does it, above a strip that says when it winds up, hits and is open. The strip can
    /// be dragged through. It stands still while the game runs, so that it takes nothing from it.
    /// </summary>
    class MoveFilmView : VisualElement, IDisposable
    {
        const float Rests = 0.5f;   // seconds between two rounds
        const float Letter = 6.2f;
        static readonly List<float> Speeds = new List<float> { 0.1f, 0.25f, 0.5f, 1f };

        readonly ClipPreview preview = new ClipPreview(3f);
        readonly VisualElement strip = EditorUi.Box("film__strip"), playhead = EditorUi.Box("film__playhead"), ticks = EditorUi.Box("film__ticks"), shown = EditorUi.Box("tool__grow"), controls;
        readonly Label title = EditorUi.Text("", "film__title"), words = EditorUi.Text("", "film__words"), clock = EditorUi.Text("", "film__clock"), nothing = EditorUi.Hint("");
        readonly Button play, open;
        MoveFilm film;
        MoveFilm.Shot shot;
        GameObject entry;
        string known;
        double last;
        float time, speed = 1f, rested;
        bool playing = true;

        public MoveFilmView()
        {
            styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>(AnimationFrame.StylePath));
            AddToClassList("film");
            preview.ShowSweeps(Array.Empty<ISweepNotify>());   // so near, the way of a blade would hide the character
            playhead.pickingMode = PickingMode.Ignore;
            play = EditorUi.IconButton("PauseButton", "Play or pause", () => SetPlaying(!playing));
            var speeds = new PopupField<float>(Speeds, 1f, v => $"{v * 100f:0} %", v => $"{v * 100f:0} %") { tooltip = "Playback speed" };
            speeds.RegisterValueChangedCallback(e => speed = e.newValue);
            open = EditorUi.Button("Montage", "Opens the clip and the windows that are shown now in the Montage Editor.", () => { if (MontageNow is { } at) AssetDatabase.OpenAsset(at); });
            controls = EditorUi.Box("film__controls", play, speeds, clock, EditorUi.Box("tool__grow"), open);
            var bar = EditorUi.Box("film__bar", strip, ticks, playhead);
            bar.RegisterCallback<PointerDownEvent>(e => { if (e.button != 0 || film == null) return; bar.CapturePointer(e.pointerId); SetPlaying(false); Scrub(e.localPosition.x, bar); e.StopPropagation(); });
            bar.RegisterCallback<PointerMoveEvent>(e => { if (bar.HasPointerCapture(e.pointerId)) Scrub(e.localPosition.x, bar); });
            bar.RegisterCallback<PointerUpEvent>(e => { if (bar.HasPointerCapture(e.pointerId)) bar.ReleasePointer(e.pointerId); });
            bar.RegisterCallback<GeometryChangedEvent>(e => { if (e.oldRect.width != e.newRect.width) FillTicks(e.newRect.width); });
            shown.Add(preview);
            shown.Add(controls);
            shown.Add(bar);
            foreach (var part in new VisualElement[] { title, nothing, shown, words }) Add(part);
            RegisterCallback<DetachFromPanelEvent>(_ => Dispose());
            schedule.Execute(Tick).Every(16);
        }

        /// <summary>What is shown; null for nothing.</summary>
        internal MoveFilm Film => film;
        MontageAsset MontageNow => film == null || film.Shots.Count == 0 ? null : montages.TryGetValue(film.At(time).part.Section, out var at) ? at : null;
        readonly Dictionary<MontageSection, MontageAsset> montages = new Dictionary<MontageSection, MontageAsset>();

        /// <summary>Shows a move.</summary>
        /// <param name="set">The moveset, whose attacks say what the character holds.</param>
        /// <param name="move">The move; null for none.</param>
        /// <param name="who">The prefab of the character that does it; null when nobody is known.</param>
        /// <param name="stamp">Another number when something that the move is made of was changed.</param>
        public void Show(Moveset set, Move move, GameObject who, int stamp)
        {
            string now = move == null ? "" : $"{set.GetHashCode()} {move.name} {(who ? who.name : "")} {stamp}";
            if (now == known) return;
            bool same = known != null && move != null && title.text == Title(move, who);
            (known, shot, entry) = (now, null, who);
            film = move == null ? null : MoveFilm.Of(move.does, who, MoveFilms.All);
            title.text = move == null ? "" : Title(move, who);
            bool sees = film is { Shots: { Count: > 0 } };
            if (sees) SetCharacter(set, move);
            sees &= preview.IsOpen;
            EditorUi.Show(shown, sees);
            EditorUi.Show(nothing, !sees);
            nothing.text = move == null ? "Select a move to see it." : film.WhyNot ?? "Nobody in the Data Catalog fights by this moveset, so there is no character to show it with.";
            words.text = !sees ? "" : film.InWords() + (film.Attacks.Count > 1 ? "\n" + string.Join(", then ", film.Attacks.Select((a, i) => i == 0 ? a.attack.name : $"{a.attack.name} ({a.chance:0.#} %)")) : "");
            if (!sees) { film = null; return; }
            FillStrip();
            // One that is being changed stays at its moment.
            (time, rested) = (same ? Mathf.Min(time, film.Length) : 0f, 0f);
            Pose(time);
        }

        static string Title(Move move, GameObject who) => who ? $"{move.name}, {who.name}" : move.name;

        void SetCharacter(Moveset set, Move move)
        {
            montages.Clear();
            foreach (var asset in set.AllMoves.Select(m => m.does).OfType<AttackMove>().SelectMany(m => m.followUps.Select(f => f.attack).Prepend(m.attack)).Where(a => a && a.montage)) foreach (var section in asset.montage.sections) montages[section] = asset.montage;
            var first = (move.does as AttackMove)?.attack;
            if (!first || !first.montage) first = set.AllMoves.Select(m => (m.does as AttackMove)?.attack).FirstOrDefault(a => a && a.montage);
            var montage = first ? first.montage : null;
            var body = entry && entry.GetComponentInChildren<Animator>() ? entry : montage ? montage.previewCharacter : null;
            var (item, socket) = MoveFilms.InHand(entry, montage ? AttackKind.Of(first) : null, montage);
            preview.SetCharacter(body, item, socket);
        }

        #region Playing
        void SetPlaying(bool value)
        {
            if (value && film != null && time >= film.Length) time = 0f;
            playing = value;
            play.Q<Image>().image = EditorGUIUtility.IconContent(playing ? "PauseButton" : "Animation.Play").image;
            last = EditorApplication.timeSinceStartup;
        }

        void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            float passed = Mathf.Min(0.1f, (float)(now - last)) * speed;
            last = now;
            if (!playing || film == null || !preview.IsOpen || Application.isPlaying || !UnityEditorInternal.InternalEditorUtility.isApplicationActive || resolvedStyle.display == DisplayStyle.None) return;
            if (time < film.Length) { Pose(Mathf.Min(time + passed, film.Length)); return; }
            if (!film.Repeats && (rested += passed) < Rests) return;
            rested = 0f;
            Pose(0f);
        }

        void Scrub(float x, VisualElement bar) => Pose(Mathf.Clamp01(x / Mathf.Max(1f, bar.contentRect.width)) * film.Length);

        /// <summary>Shows a moment.</summary>
        internal void Pose(float at)
        {
            if (film == null) return;
            time = at;
            var here = film.At(at);
            if (here != shot)
            {
                shot = here;
                preview.Stands = null;
                preview.SetClip(here.clip);
                preview.Stands = moment => MoveFilm.StandsAt(here, here.TimeOf(moment));
            }
            if (here.clip != null) preview.Pose(here.ClipTimeAt(at));
            playhead.style.left = Length.Percent(at / film.Length * 100f);
            clock.text = $"{at:0.00} s";
            EditorUi.Show(open, MontageNow);
        }
        #endregion

        #region The strip
        static string Word(MovePhase phase) => phase switch { MovePhase.WindsUp => "winds up", MovePhase.Hits => "hits", MovePhase.Open => "open", _ => "free" };
        static string Says(MovePhase phase) => phase switch
        {
            MovePhase.WindsUp => "A blow is on its way: the player sees it coming.", MovePhase.Hits => "The blade, the fist or what was thrown can hit.",
            MovePhase.Open => "The blows are over and it cannot do anything else yet: the time to strike back.", _ => "It can do something else.",
        };

        void FillStrip()
        {
            strip.Clear();
            foreach (var (from, to, phase) in film.Phases)
            {
                var label = new Label { pickingMode = PickingMode.Ignore };
                var piece = EditorUi.Box("film__piece film__piece--" + phase.ToString().ToLowerInvariant(), label);
                piece.style.flexGrow = (to - from) * 100f;   // below 1 in all they would not fill the strip
                piece.tooltip = $"{Word(phase)}, {to - from:0.00} s ({from:0.00} to {to:0.00} s)\n{Says(phase)}";
                piece.RegisterCallback<GeometryChangedEvent>(e => label.text = e.newRect.width >= Word(phase).Length * Letter + 4f ? Word(phase) : "");
                strip.Add(piece);
            }
            FillTicks(strip.contentRect.width);
        }

        // Where something begins, as far as there is room for the number.
        void FillTicks(float width)
        {
            ticks.Clear();
            if (film == null || !(width > 0f)) return;
            const float Room = 28f;
            float free = 0f;
            foreach (var (from, _, _) in film.Phases)
            {
                float x = from / film.Length * width;
                if (x < free || x > width - Room) continue;
                var tick = EditorUi.Text($"{from:0.00}", "film__tick");
                tick.style.left = x;
                ticks.Add(tick);
                free = x + Room;
            }
        }
        #endregion

        public void Dispose()
        {
            preview.Dispose();
            (known, film, shot) = (null, null, null);
        }
    }
}

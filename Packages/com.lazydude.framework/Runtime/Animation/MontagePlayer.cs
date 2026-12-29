using System;
using System.Collections.Generic;
using LazyDude.Tags;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace LazyDude.Animation
{
    /// <summary>One run of a montage.</summary>
    public class MontagePlayback
    {
        /// <summary>A window that is open, with what its OnBegin returned.</summary>
        internal struct OpenWindow { public AnimNotifyState notify; public object state; public float ticked; }   // ticked: clip time

        internal AnimatorGraph.Layer layer;
        internal AnimationClipPlayable playable;
        internal float weight, blendIn, blendOutDuration, blendOutLeft;
        internal readonly List<OpenWindow> openWindows = new List<OpenWindow>();
        internal readonly List<MontageSpan> spans = new List<MontageSpan>();
        internal string nextOverride;
        internal Func<float, float> step;   // a paired animation keeps several characters in step

        /// <summary>The montage.</summary>
        public MontageAsset Montage { get; internal set; }
        /// <summary>The section that plays now.</summary>
        public MontageSection Section { get; internal set; }
        /// <summary>Where the clip of the section is, in its own seconds: from the start of the section to its end.</summary>
        public float Time { get; internal set; }
        /// <summary>Speed on top of the section's own.</summary>
        public float Rate { get; set; } = 1f;
        /// <summary>False once the montage left the pose completely.</summary>
        public bool IsPlaying { get; internal set; } = true;
        /// <summary>The montage is on its way out and no longer controls the character.</summary>
        public bool IsBlendingOut { get; internal set; }
        /// <summary>Something else cut the montage short.</summary>
        public bool WasInterrupted { get; internal set; }

        /// <summary>The way out begins; true when the montage was interrupted.</summary>
        public event Action<bool> BlendingOut;
        /// <summary>The montage is gone; true when it was interrupted.</summary>
        public event Action<bool> Ended;

        internal void RaiseBlendingOut() => BlendingOut?.Invoke(WasInterrupted);
        internal void RaiseEnded() => Ended?.Invoke(WasInterrupted);

        /// <summary>Changes what follows the current section: empty ends the montage after it.</summary>
        public void SetNextSection(string section) => nextOverride = section;
    }

    /// <summary>A stretch of a section that was played in one frame.</summary>
    public readonly struct MontageSpan
    {
        /// <summary>The section.</summary>
        public readonly MontageSection Section;
        /// <summary>Gameplay data of its clip; null when the clip is not in the database.</summary>
        public readonly ClipInfo Clip;
        /// <summary>Seconds of the clip at the start of the frame.</summary>
        public readonly float From;
        /// <summary>Seconds of the clip at the end of the frame.</summary>
        public readonly float To;
        /// <summary>Describes a stretch.</summary>
        public MontageSpan(MontageSection section, ClipInfo clip, float from, float to) => (Section, Clip, From, To) = (section, clip, from, to);
    }

    /// <summary>
    /// Plays montages on top of whatever the Animator Controller does, fires their notifies and tells when they end.
    /// Starting a montage interrupts the one that is playing. The character's code calls <see cref="Tick"/> once per
    /// frame before the Animator updates.
    /// </summary>
    public partial class MontagePlayer : MonoBehaviour
    {
        [SerializeField] AnimatorGraph graph;
        [Tooltip("Gives clips their root motion.")]
        [SerializeField] AnimationDatabase database;
        [Tooltip("Smooths the change of whole-body montages. Without it they are cross-faded.")]
        [SerializeField] PoseInertializer inertializer;

        readonly List<MontagePlayback> playbacks = new List<MontagePlayback>(), ticking = new List<MontagePlayback>();

        /// <summary>A notify sent a tag.</summary>
        public event Action<GameplayTag> EventReceived;
        /// <summary>A montage began.</summary>
        public event Action<MontagePlayback> Started;

        /// <summary>The montage that controls the character, or null.</summary>
        public MontagePlayback Current { get; private set; }
        /// <summary>Every montage that still has a share of the pose.</summary>
        public IReadOnlyList<MontagePlayback> Playbacks => playbacks;
        /// <summary>A whole-body montage controls the pose and is not on its way out.</summary>
        public bool FullBodyActive => Current != null && !Current.IsBlendingOut && Current.Montage.IsFullBody;
        /// <summary>Blend time of the last way out; locomotion takes the pose back with it.</summary>
        public float LastBlendOut { get; private set; } = 0.25f;
        /// <summary>The Animator that shows the montages.</summary>
        public Animator Animator => graph.Animator;
        /// <summary>The object the clips move; bone paths in the <see cref="AnimationDatabase"/> are relative to it.</summary>
        public Transform AnimatedRoot => graph.transform;
        /// <summary>The clips' gameplay data.</summary>
        public AnimationDatabase Database => database;

        void OnDisable()
        {
            foreach (var playback in playbacks.ToArray())
            {
                playback.WasInterrupted = true;
                End(playback);
            }
        }

        /// <summary>True while this montage controls the character.</summary>
        public bool IsPlaying(MontageAsset montage) => Current != null && Current.Montage == montage;

        /// <summary>Starts a section and interrupts the montage that is playing.</summary>
        /// <returns>The run, or null when there is no such section.</returns>
        public MontagePlayback Play(MontageAsset montage, string section, float rate = 1f)
        {
            var first = montage ? montage.Section(section) : null;
            if (first == null || !first.clip) return null;
            if (Current != null) BeginBlendOut(Current, BlendInto(montage, first), true);

            var playback = new MontagePlayback { Montage = montage, Rate = rate, blendIn = BlendInto(montage, first), weight = Snaps(montage) ? 1f : 0f };
            Current = playback;
            playbacks.Add(playback);
            EnterSection(playback, first);
            if (Snaps(montage)) inertializer.Request(playback.blendIn);
            Show(playback, 0f);
            Started?.Invoke(playback);
            return playback;
        }

        /// <summary>Starts the first section.</summary>
        public MontagePlayback Play(MontageAsset montage) => montage && montage.sections.Length > 0 ? Play(montage, montage.sections[0].name) : null;

        /// <summary>Ends a montage early. Nothing happens when another one plays.</summary>
        public void Stop(MontageAsset montage, float blendOut)
        {
            if (IsPlaying(montage)) BeginBlendOut(Current, blendOut, true);
        }

        /// <summary>Ends whatever plays, with its own blend time.</summary>
        public void Stop() { if (Current != null) Stop(Current.Montage, Current.Montage.blendOut); }

        /// <summary>Goes to another section of the montage that plays.</summary>
        /// <param name="section">Its name.</param>
        /// <param name="into">
        /// Seconds of clip into the section, for one that takes the place of another in the middle of it, such as a dodge
        /// that changes its way: the windows that are open there begin at once, and the events before it stay silent.
        /// </param>
        /// <returns>False when nothing plays, or there is no such section.</returns>
        public bool JumpToSection(string section, float into = 0f)
        {
            var target = Current is { IsBlendingOut: false } ? Current.Montage.Section(section) : null;
            if (target == null || !target.clip) return false;
            CloseWindows(Current);
            if (Snaps(Current.Montage)) inertializer.Request(BlendInto(Current.Montage, target));
            var playback = Current;
            EnterSection(playback, target);
            playback.Time = Mathf.Clamp(target.start + into, target.start, target.end);
            Show(playback, 0f);
            OpenWindowsAt(playback, playback.Time);
            return true;
        }

        /// <summary>What the whole-body montage played this frame, for root motion; empty when none controls the character.</summary>
        public IReadOnlyList<MontageSpan> RootMotion => FullBodyActive ? Current.spans : (IReadOnlyList<MontageSpan>)Array.Empty<MontageSpan>();

        /// <summary>Seconds of clip that the whole-body montage played this frame; 0 when none controls the character.</summary>
        public float PlayedTime
        {
            get
            {
                float time = 0f;
                foreach (var span in RootMotion) time += span.To - span.From;
                return time;
            }
        }

        /// <summary>
        /// Where the clip puts a recorded bone at a moment of this frame, as seen from <see cref="AnimatedRoot"/>. A
        /// fast swing turns far within one frame; this gives the way in between. In metres: a character of twice the size
        /// has its hand twice as far away.
        /// </summary>
        /// <param name="bone">One of the recorded bones of the <see cref="AnimationDatabase"/>.</param>
        /// <param name="fraction">0 at the start of the frame, 1 at its end.</param>
        /// <returns>The identity when no whole-body montage plays or the bone was not recorded.</returns>
        public Pose SampleBone(HumanBodyBones bone, float fraction)
        {
            float left = PlayedTime * fraction;
            var spans = RootMotion;
            for (int i = 0; i < spans.Count; i++)
            {
                float length = spans[i].To - spans[i].From;
                if (left > length && i < spans.Count - 1) { left -= length; continue; }
                if (spans[i].Clip == null) return Pose.identity;
                var pose = spans[i].Clip.SampleBone(bone, spans[i].From + left);
                return new Pose(pose.position * AnimatedRoot.lossyScale.y, pose.rotation);
            }
            return Pose.identity;
        }

        /// <summary>Passes an event to the character, as an <see cref="EventNotify"/> does.</summary>
        public void SendEvent(GameplayTag tag) => EventReceived?.Invoke(tag);

        /// <summary>Moves all montages on. Call it once per frame before the Animator updates.</summary>
        public void Tick(float dt)
        {
            // A notify may start another montage, which begins to move with the next frame.
            ticking.Clear();
            ticking.AddRange(playbacks);
            foreach (var playback in ticking) if (playback.IsPlaying) Advance(playback, dt);
            foreach (var playback in playbacks) Show(playback, dt);
        }

        void Advance(MontagePlayback playback, float dt)
        {
            playback.spans.Clear();
            if (playback.step != null) dt = playback.step(dt);
            float left = dt;
            while (playback.IsPlaying)
            {
                var section = playback.Section;
                float speed = section.rate * playback.Rate, from = playback.Time, to = Mathf.Min(from + left * speed, section.end);
                playback.Time = to;
                playback.spans.Add(new MontageSpan(section, database ? database.Find(section.clip) : null, from, to));
                FireNotifies(playback, from, to);
                if (playback.Section != section || !playback.IsPlaying) return;   // a notify went somewhere else

                string next = playback.nextOverride ?? section.next;
                if (playback.IsBlendingOut || to < section.end || section.Length <= 0f || string.IsNullOrEmpty(next) || playback.Montage.Section(next) is not { } target) break;
                left -= speed > 0f ? (to - from) / speed : left;
                playback.nextOverride = null;
                CloseWindows(playback);
                if (Snaps(playback.Montage) && !Continues(section, target)) inertializer.Request(BlendInto(playback.Montage, target));
                EnterSection(playback, target);
                if (left <= 1e-6f) break;
            }
            BlendOut(playback, dt);
        }

        void BlendOut(MontagePlayback playback, float dt)
        {
            var section = playback.Section;
            bool goesOn = playback.Montage.holdAtEnd || !string.IsNullOrEmpty(playback.nextOverride ?? section.next);
            if (!playback.IsBlendingOut && !goesOn && playback.Time >= section.end - playback.Montage.blendOut * section.rate * playback.Rate)
                BeginBlendOut(playback, playback.Montage.blendOut, false);
            if (!playback.IsBlendingOut) return;
            playback.blendOutLeft -= dt;
            if (playback.blendOutLeft <= 0f || (playback.Time >= section.end && !goesOn)) End(playback);
        }

        void EnterSection(MontagePlayback playback, MontageSection section)
        {
            playback.Section = section;
            playback.Time = section.start;
            playback.playable = ClipPose.Create(graph.Graph, section.clip);
            playback.playable.SetSpeed(0);   // Show sets the time
            if (playback.layer == null) playback.layer = graph.AddLayer(playback.playable, playback.Montage.mask, playback.weight);
            else playback.layer.Source = playback.playable;
        }

        static float BlendInto(MontageAsset montage, MontageSection section) => section.ownBlend ? section.blendIn : montage.blendIn;

        // The pose goes on by itself: a section that repeats, or one that takes the same clip up where the other left it.
        static bool Continues(MontageSection from, MontageSection to) => from.clip == to.clip && (from == to || Mathf.Approximately(from.end, to.start));

        // Whole-body montages take the pose at once and the inertializer hides the change; others fade by weight.
        bool Snaps(MontageAsset montage) => montage.IsFullBody && inertializer;

        void Show(MontagePlayback playback, float dt)
        {
            var montage = playback.Montage;
            float share;
            if (Snaps(montage)) share = playback.IsBlendingOut ? 0f : 1f;
            else
            {
                float duration = playback.IsBlendingOut ? playback.blendOutDuration : playback.blendIn;
                playback.weight = Mathf.MoveTowards(playback.weight, playback.IsBlendingOut ? 0f : 1f, dt / Mathf.Max(duration, 0.01f));
                share = Mathf.SmoothStep(0f, 1f, playback.weight);
            }
            playback.layer.Weight = share;
            // Setting the time twice leaves no time step, so nothing is extracted as movement.
            playback.playable.SetTime(playback.Time);
            playback.playable.SetTime(playback.Time);
        }

        void FireNotifies(MontagePlayback playback, float from, float to)
        {
            if (playback.WasInterrupted) return;   // an interrupted montage stays silent
            var section = playback.Section;
            for (int i = playback.openWindows.Count - 1; i >= 0; i--)
            {
                var open = playback.openWindows[i];
                float until = Mathf.Min(to, open.notify.End), speed = section.rate * playback.Rate, seconds = speed > 0f ? (until - open.ticked) / speed : 0f;
                open.ticked = until;
                playback.openWindows[i] = open;
                open.notify.OnTick(new NotifyContext(this, playback, 1f, seconds), open.state);
            }
            foreach (var notify in section.notifies)
            {
                // The end belongs to the next frame, except for the very end of the section, which has none.
                if (notify == null || notify.time < from || (notify.time >= to && !(to >= section.end && from < to))) continue;
                var context = new NotifyContext(this, playback, Fraction(notify.time));
                if (notify is AnimNotifyState window) playback.openWindows.Add(new MontagePlayback.OpenWindow { notify = window, state = window.OnBegin(context), ticked = window.time });
                else notify.OnNotify(context);
                if (playback.WasInterrupted || playback.Section != section) return;
            }
            for (int i = playback.openWindows.Count - 1; i >= 0; i--)
            {
                var open = playback.openWindows[i];
                if (to < open.notify.End) continue;
                playback.openWindows.RemoveAt(i);
                open.notify.OnEnd(new NotifyContext(this, playback, Fraction(open.notify.End)), open.state);
            }

            float Fraction(float time) => Mathf.Clamp01(Mathf.InverseLerp(from, to, time));
        }

        // Those that begin exactly here are left to the next Tick, as at the start of a section.
        void OpenWindowsAt(MontagePlayback playback, float time)
        {
            var section = playback.Section;
            foreach (var notify in section.notifies)
            {
                if (notify is not AnimNotifyState window || window.time >= time || window.End <= time) continue;
                playback.openWindows.Add(new MontagePlayback.OpenWindow { notify = window, state = window.OnBegin(new NotifyContext(this, playback, 0f)), ticked = time });
                if (playback.WasInterrupted || playback.Section != section) return;
            }
        }

        void CloseWindows(MontagePlayback playback)
        {
            var open = playback.openWindows.ToArray();
            playback.openWindows.Clear();
            foreach (var window in open) window.notify.OnEnd(new NotifyContext(this, playback, 1f), window.state);
        }

        void BeginBlendOut(MontagePlayback playback, float duration, bool interrupted)
        {
            // A montage can still be interrupted while it blends out by itself.
            if (interrupted && !playback.WasInterrupted)
            {
                playback.WasInterrupted = true;
                CloseWindows(playback);
            }
            if (playback.IsBlendingOut) return;
            playback.IsBlendingOut = true;
            playback.blendOutDuration = playback.blendOutLeft = duration;
            LastBlendOut = duration;
            if (Snaps(playback.Montage))
            {
                // Now and not with the next Tick: the inertializer takes the pose of this frame for the new one.
                inertializer.Request(duration);
                Show(playback, 0f);
            }
            playback.RaiseBlendingOut();
        }

        void End(MontagePlayback playback)
        {
            if (!playbacks.Remove(playback)) return;
            CloseWindows(playback);
            playback.IsPlaying = false;
            if (Current == playback) Current = null;
            graph.RemoveLayer(playback.layer);
            playback.RaiseEnded();
        }
    }
}

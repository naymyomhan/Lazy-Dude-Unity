using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace LazyDude.Animation.EditorTools
{
    /// <summary>
    /// A run of montage sections in the making, such as a new attack. It begins as another run, its model; then clips are
    /// exchanged, cut and added, and the blows find their place. Everything else keeps the seconds that it has in the model to the
    /// nearest mark: where a clip begins or ends, where the aim stays, where a blow begins or ends. Nothing is written into a
    /// montage; <see cref="Build"/> says what the sections would be.
    /// Times are seconds after the start of the run, as a player sees them; those of a clip are called so.
    /// </summary>
    sealed class RunDraft
    {
        /// <summary>Seconds that a blow opens before the edge is fastest, where one is found by itself.</summary>
        internal const float Before = 0.03f;
        // Shorter pieces of a window are left out, and so near to each other two equal events are one.
        const float Least = 0.002f, Same = 0.05f, ShortestPiece = 0.05f, FarAway = 100f;

        /// <summary>A stretch of a clip. Becomes a section.</summary>
        public sealed class Piece
        {
            public AnimationClip clip;
            /// <summary>Seconds of the clip.</summary>
            public float from, to;
            public float speed = 1f, blend;
            /// <summary>It has a blend of its own, instead of that of the montage.</summary>
            public bool ownBlend;
            /// <summary>Its height was set here: it ends so many metres above the target, or null for on the ground as the clip has it. Otherwise it is that of the model.</summary>
            public bool ownHeight;
            public float? above;
            /// <summary>Metres that this piece alone may come closer than its clip; null: it has its share of <see cref="RunDraft.Extra"/>.</summary>
            public float? closer;
            internal int group = -1;   // which clip of the model it stands for

            public float Seconds => (to - from) / speed;
            internal Piece Clone() => (Piece)MemberwiseClone();
        }

        /// <summary>A window that hits or shoots. It lies in one piece.</summary>
        public sealed class Blow
        {
            /// <summary>What strikes. Its own time says nothing.</summary>
            public AnimNotifyState window;
            public Piece piece;
            /// <summary>Seconds of the clip.</summary>
            public float from, to;
            /// <summary>Nobody has put it there: it is where the edge is fastest.</summary>
            public bool found;
            internal int number = -1;   // which blow of the model it is

            public float Seconds => (to - from) / piece.speed;
        }

        /// <summary>Anything else that happens.</summary>
        public sealed class Happening
        {
            /// <summary>What it is. Its own time says nothing.</summary>
            public AnimNotify notify;
            internal Anchor start, end;
            internal (Piece piece, float clip)? ownStart, ownEnd;
            internal float extra;      // of a warp window: metres that it may go farther than its clip
            internal bool unlimited;
            public bool IsWindow => notify is AnimNotifyState;
        }

        internal enum Mark { ClipBegins, ClipEnds, Aimed, BlowBegins, BlowEnds }
        internal struct Anchor { public Mark mark; public int index; public float seconds, inModel; }

        /// <summary>A part of a warp window inside of one piece.</summary>
        sealed class Warp { public MotionWarpWindow window; public int piece; public float from, to, extra; public bool unlimited; }

        readonly MontageAsset montage;
        readonly string section;
        readonly List<(Mark mark, int index, float time)> marks = new List<(Mark, int, float)>();
        readonly List<Happening> others = new List<Happening>();
        MotionWarpWindow template;
        AnimNotifyState strike;   // the first blow of the model
        int lastBlow;             // number of the last one
        int back = -1;            // the section of the model that its last one leads back to
        Anchor aimed;
        (Piece piece, float clip)? ownAimed;

        /// <summary>A copy of a run.</summary>
        /// <param name="montage">The montage of the model.</param>
        /// <param name="section">Where the model begins.</param>
        /// <param name="database">Knows the clips of the character.</param>
        public RunDraft(MontageAsset montage, string section, AnimationDatabase database)
        {
            (this.montage, this.section, Database) = (montage, section, database);
            StartOver();
        }

        /// <summary>Knows the clips.</summary>
        public AnimationDatabase Database { get; }
        /// <summary>The stretches of clips, in their order.</summary>
        public List<Piece> Pieces { get; } = new List<Piece>();
        /// <summary>What hits, in the order of time.</summary>
        public List<Blow> Blows { get; } = new List<Blow>();
        /// <summary>Everything else, also what turns and carries it. What belonged to a clip that is gone is not among them.</summary>
        public IEnumerable<Happening> Others => others.Where(o => !IsGone(o.start) || o.IsWindow && !IsGone(o.end));
        /// <summary>Metres that it may come closer than its clips go by themselves; null: as the model.</summary>
        public float? Extra { get; set; }
        /// <summary>The same of the model.</summary>
        public float ModelExtra { get; private set; }
        /// <summary>The windows of the model have no limit.</summary>
        public bool Unlimited { get; private set; }
        /// <summary>It can be told to come closer and to rise: the model has a window that names a target.</summary>
        public bool CanWarp => template != null;

        #region The model
        /// <summary>Becomes the model again.</summary>
        public void StartOver()
        {
            Pieces.Clear();
            Blows.Clear();
            others.Clear();
            marks.Clear();
            (strike, template, ownAimed, Extra, ModelExtra, Unlimited) = (null, null, null, null, 0f, false);
            var played = montage ? montage.PlayedFrom(section) : new List<PlayedSection>();
            back = played.Count == 0 ? -1 : played.FindIndex(p => p.Section.name == played[^1].Section.next);
            if (back == played.Count - 1 && back >= 0) back = int.MaxValue;   // the last one repeats itself, however many there are
            int group = -1;
            foreach (var part in played)
            {
                var s = part.Section;
                if (Pieces.Count == 0 || !GoesOn(Pieces[^1], s.clip, s.start)) group++;
                Pieces.Add(new Piece { clip = s.clip, from = s.start, to = s.end, speed = s.rate, ownBlend = s.ownBlend, blend = s.blendIn, group = group });
            }
            for (int i = 0; i <= group; i++) { marks.Add((Mark.ClipBegins, i, Begins(Pieces.First(p => p.group == i)))); marks.Add((Mark.ClipEnds, i, Ends(Pieces.Last(p => p.group == i)))); }

            for (int i = 0; i < played.Count; i++)
                foreach (var notify in Happens(played[i], i == played.Count - 1).Where(IsBlow).OrderBy(n => n.time))
                {
                    var window = (AnimNotifyState)notify;
                    var blow = new Blow { window = (AnimNotifyState)Copy(notify), piece = Pieces[i], from = window.time, to = Mathf.Min(window.End, Pieces[i].to), number = Blows.Count };
                    Blows.Add(blow);
                    marks.Add((Mark.BlowBegins, blow.number, TimeOf(blow.piece, blow.from)));
                    marks.Add((Mark.BlowEnds, blow.number, TimeOf(blow.piece, blow.to)));
                }
            (strike, lastBlow) = (Blows.FirstOrDefault()?.window, Blows.Count - 1);

            // The aim stays where the last window closes that follows the target, or else turns to it.
            var all = played.SelectMany((p, i) => Happens(p, i == played.Count - 1).Select(n => (part: p, notify: n))).ToList();
            template = all.Select(a => a.notify).OfType<MotionWarpWindow>().FirstOrDefault(w => !string.IsNullOrEmpty(w.target));
            var follows = all.Where(a => a.notify is TrackTargetWindow).DefaultIfEmpty(all.LastOrDefault(a => a.notify is MotionWarpWindow { rotation: not WarpRotation.Keep })).Where(a => a.notify != null).ToList();
            HasAim = follows.Count > 0;
            if (HasAim)
            {
                float at = follows.Max(a => a.part.TimeOf(EndOf((AnimNotifyState)a.notify, a.part)));
                aimed = Nearest(at, true);
                marks.Add((Mark.Aimed, 0, at));
            }

            foreach (var (part, notify) in all.Where(a => !IsBlow(a.notify)))
            {
                var other = new Happening { notify = Copy(notify), start = Nearest(part.TimeOf(notify.time), false) };
                if (notify is AnimNotifyState window) other.end = Nearest(part.TimeOf(EndOf(window, part)), true);
                if (notify is MotionWarpWindow { translation: true } warp)
                {
                    other.unlimited = warp.maxDistance <= 0f;
                    Unlimited |= other.unlimited;
                    if (!other.unlimited) ModelExtra += other.extra = warp.maxDistance - Way(part.Section.clip, warp.time, EndOf(warp, part));
                }
                others.Add(other);
            }
        }

        // What a section does while it is played; the last one also what lies on its last moment. A window ends with its section.
        static IEnumerable<AnimNotify> Happens(PlayedSection part, bool isLast)
            => part.Section.notifies.Where(n => n != null && n.time >= part.Section.start - 1e-4f && (isLast ? n.time <= part.Section.end + 1e-4f : n.time < part.Section.end - 1e-4f));
        static float EndOf(AnimNotifyState window, PlayedSection part) => Mathf.Min(window.End, part.Section.end);

        /// <summary>It hits or shoots.</summary>
        internal static bool IsBlow(AnimNotify notify) => notify is AnimNotifyState and (ISweepNotify or LaunchWindow);

        static bool GoesOn(Piece piece, AnimationClip clip, float from) => piece.clip == clip && Mathf.Abs(piece.to - from) < 0.001f;

        // At a border a window begins with the clip after it, and ends with the one before it.
        Anchor Nearest(float time, bool isEnd)
        {
            var best = marks.OrderBy(m => Mathf.Round(Mathf.Abs(m.time - time) * 10000f)).ThenBy(m => m.mark == (isEnd ? Mark.ClipBegins : Mark.ClipEnds) ? 1 : 0).First();
            return new Anchor { mark = best.mark, index = best.index, seconds = time - best.time, inModel = time };
        }
        #endregion

        #region Times
        /// <summary>Seconds that all of it takes.</summary>
        public float Length => Pieces.Sum(p => p.Seconds);
        /// <summary>When a piece begins.</summary>
        public float Begins(Piece piece) => Pieces.TakeWhile(p => p != piece).Sum(p => p.Seconds);
        /// <summary>When a piece ends.</summary>
        public float Ends(Piece piece) => Begins(piece) + piece.Seconds;
        /// <summary>When a moment of a clip is shown.</summary>
        public float TimeOf(Piece piece, float clip) => Begins(piece) + (clip - piece.from) / piece.speed;

        /// <summary>What is shown at a time; at a cut, what comes after it.</summary>
        public (Piece piece, float clip) At(float time)
        {
            float begins = 0f;
            for (int i = 0; ; begins += Pieces[i++].Seconds)
            {
                var piece = Pieces[i];
                if (i < Pieces.Count - 1 && time >= begins + piece.Seconds - 1e-4f) continue;
                return (piece, Mathf.Clamp(piece.from + (time - begins) * piece.speed, piece.from, piece.to));
            }
        }

        /// <summary>It turns to its target, for a while.</summary>
        public bool HasAim { get; private set; }

        /// <summary>When the aim stays where it is: it no longer follows its target.</summary>
        public float Aimed
        {
            get => !HasAim ? 0f : ownAimed is { } own ? TimeOf(own.piece, own.clip) : Mathf.Clamp(TimeOf(aimed), 0f, Length);
            set => ownAimed = At(Mathf.Clamp(value, 0f, Length));
        }

        float TimeOf(Anchor anchor)
        {
            switch (anchor.mark)
            {
                case Mark.Aimed: return Aimed + anchor.seconds;
                case Mark.BlowBegins or Mark.BlowEnds:
                    // What follows the last blow follows every one that was added behind it. And what belonged to one that is
                    // gone goes to the one before it.
                    var blow = anchor.mark == Mark.BlowEnds && anchor.index == lastBlow ? Blows.OrderBy(b => TimeOf(b).to).LastOrDefault() : Blows.LastOrDefault(b => b.number >= 0 && b.number <= anchor.index) ?? Blows.FirstOrDefault(b => b.number >= 0) ?? Blows.FirstOrDefault();
                    return blow == null ? anchor.inModel : TimeOf(blow.piece, anchor.mark == Mark.BlowBegins ? blow.from : blow.to) + anchor.seconds;
                default:
                    var some = Pieces.Where(p => p.group == anchor.index).ToList();
                    if (some.Count > 0) return (anchor.mark == Mark.ClipBegins ? Begins(some[0]) : Ends(some[^1])) + anchor.seconds;
                    var before = Pieces.LastOrDefault(p => p.group >= 0 && p.group < anchor.index);
                    return before == null ? 0f : Ends(before);
            }
        }

        bool IsGone(Anchor anchor) => anchor.mark is Mark.ClipBegins or Mark.ClipEnds && !Pieces.Any(p => p.group == anchor.index);

        /// <summary>When something happens; the end is the same as the start when it has no length.</summary>
        public (float from, float to) TimeOf(Happening other)
        {
            float from = other.ownStart is { } a ? TimeOf(a.piece, a.clip) : TimeOf(other.start);
            float to = !other.IsWindow ? from : other.ownEnd is { } b ? TimeOf(b.piece, b.clip) : TimeOf(other.end);
            return (Mathf.Clamp(from, 0f, Length), Mathf.Clamp(to, 0f, Length));
        }

        /// <summary>When a blow can hit.</summary>
        public (float from, float to) TimeOf(Blow blow) => (TimeOf(blow.piece, blow.from), TimeOf(blow.piece, blow.to));
        #endregion

        #region Changing it
        /// <summary>
        /// Another clip in place of that of a piece, and of the pieces that the same clip was cut into. Of the blows that lay in it
        /// the first one stays, with those that hit at the same time, where the new clip strikes.
        /// </summary>
        /// <param name="piece">One of the pieces.</param>
        /// <param name="clip">The new clip. All of it is played.</param>
        /// <param name="strikes">When in the clip, in its seconds, this window has its fastest moment; null when nobody can say.</param>
        /// <returns>The new piece.</returns>
        public Piece Exchange(Piece piece, ClipInfo clip, Func<AnimNotifyState, float?> strikes)
        {
            int first = Pieces.IndexOf(piece), last = first;
            while (first > 0 && GoesOn(Pieces[first - 1], Pieces[first].clip, Pieces[first].from)) first--;
            while (last < Pieces.Count - 1 && GoesOn(Pieces[last], Pieces[last + 1].clip, Pieces[last + 1].from)) last++;
            var old = Pieces.GetRange(first, last - first + 1);
            float begins = Begins(old[0]);
            var struck = Blows.Where(b => old.Contains(b.piece)).OrderBy(b => TimeOf(b).from).Select(b => (blow: b, time: TimeOf(b))).ToList();

            var made = new Piece { clip = clip.clip, to = clip.length, ownBlend = old[0].ownBlend, blend = old[0].blend, ownHeight = old[^1].ownHeight, above = old[^1].above, closer = old.Any(o => o.closer != null) ? old.Sum(o => o.closer ?? 0f) : (float?)null, group = old[0].group };
            Pieces.RemoveRange(first, old.Count);
            Pieces.Insert(first, made);
            Forget(old);
            if (struck.Count == 0) return made;

            var kept = new List<(Blow blow, (float from, float to) time)>();
            float until = struck[0].time.to;
            foreach (var one in struck)
                if (one.time.from <= until) { kept.Add(one); until = Mathf.Max(until, one.time.to); } else Blows.Remove(one.blow);
            var lead = kept.FirstOrDefault(k => k.blow.window is ISweepNotify);
            if (lead.blow == null) lead = kept[0];
            float? fastest = strikes?.Invoke(lead.blow.window);
            float moved = (fastest - Before ?? lead.time.from - begins) - (lead.time.from - begins);
            foreach (var (blow, time) in kept)
            {
                float length = Mathf.Min(time.to - time.from, made.to);
                (blow.piece, blow.found) = (made, fastest != null);
                blow.from = Mathf.Clamp(time.from - begins + moved, 0f, made.to - length);
                blow.to = blow.from + length;
            }
            return made;
        }

        /// <summary>One more clip behind a piece. All of it is played.</summary>
        public Piece Add(Piece after, ClipInfo clip)
        {
            var made = new Piece { clip = clip.clip, to = clip.length };
            Pieces.Insert(Pieces.IndexOf(after) + 1, made);
            return made;
        }

        /// <summary>Whether <see cref="Cut"/> does anything there: both pieces need some length.</summary>
        public bool CanCut(float time) => At(time) is var (piece, clip) && clip - piece.from >= ShortestPiece && piece.to - clip >= ShortestPiece;

        /// <summary>Cuts a piece in two, so that each can have a speed of its own.</summary>
        /// <returns>The second one.</returns>
        public Piece Cut(float time)
        {
            if (!CanCut(time)) return null;
            var (piece, clip) = At(time);
            var second = piece.Clone();
            second.from = clip;
            second.ownBlend = false;   // the same clip goes on
            if (piece.closer is { } metres)
            {
                second.closer = metres * (piece.to - clip) / (piece.to - piece.from);
                piece.closer = metres - second.closer;
            }
            piece.to = clip;
            Pieces.Insert(Pieces.IndexOf(piece) + 1, second);
            foreach (var blow in Blows) if (blow.piece == piece && blow.from >= clip - 1e-4f) blow.piece = second;
            (Piece, float)? Moved((Piece piece, float clip)? own) => own is { } o && o.piece == piece && o.clip >= clip ? (second, o.clip) : own;
            ownAimed = Moved(ownAimed);
            foreach (var other in others) (other.ownStart, other.ownEnd) = (Moved(other.ownStart), Moved(other.ownEnd));
            return second;
        }

        /// <summary>Takes a piece out, with the blows in it.</summary>
        public void Remove(Piece piece)
        {
            if (Pieces.Count < 2) return;
            Pieces.Remove(piece);
            Blows.RemoveAll(b => b.piece == piece);
            Forget(new List<Piece> { piece });
        }

        // What was put at a moment of a clip that is gone finds its place by itself again.
        void Forget(List<Piece> gone)
        {
            if (ownAimed is { } own && gone.Contains(own.piece)) ownAimed = null;
            foreach (var other in others)
                if (other.ownStart is { } a && gone.Contains(a.piece) || other.ownEnd is { } b && gone.Contains(b.piece)) (other.ownStart, other.ownEnd) = (null, null);
        }

        /// <summary>Which stretch of its clip a piece plays, in seconds of the clip. What was put outside of it moves to its edge.</summary>
        public void SetStretch(Piece piece, float from, float to)
        {
            piece.from = Mathf.Clamp(from, 0f, piece.clip.length - ShortestPiece);
            piece.to = Mathf.Clamp(to, piece.from + ShortestPiece, piece.clip.length);
            foreach (var blow in Blows.Where(b => b.piece == piece))
            {
                float length = Mathf.Min(blow.to - blow.from, piece.to - piece.from);
                blow.from = Mathf.Clamp(blow.from, piece.from, piece.to - length);
                blow.to = blow.from + length;
            }
            (Piece, float)? Inside((Piece piece, float clip)? own) => own is { } o && o.piece == piece ? (piece, Mathf.Clamp(o.clip, piece.from, piece.to)) : own;
            ownAimed = Inside(ownAimed);
            foreach (var other in others) (other.ownStart, other.ownEnd) = (Inside(other.ownStart), Inside(other.ownEnd));
        }

        /// <summary>One more blow like the first one.</summary>
        public Blow AddBlow(float time)
        {
            if (strike == null) return null;
            var blow = new Blow { window = (AnimNotifyState)Copy(strike) };
            Move(blow, time, Blows.FirstOrDefault()?.Seconds ?? strike.duration);
            Blows.Add(blow);
            return blow;
        }

        /// <summary>Puts a blow somewhere. It may reach over a cut, which is then one of the <see cref="Problems"/>.</summary>
        public void Move(Blow blow, float time, float seconds)
        {
            (blow.piece, blow.from) = At(time);
            blow.to = blow.from + Mathf.Max(AnimNotifyState.Shortest, seconds * blow.piece.speed);
            blow.found = false;
        }

        /// <summary>Puts a blow where its edge is fastest.</summary>
        public void Strike(Blow blow, float fastest)
        {
            float length = Mathf.Min(blow.to - blow.from, blow.piece.to - blow.piece.from);
            blow.from = Mathf.Clamp(fastest - Before * blow.piece.speed, blow.piece.from, blow.piece.to - length);
            (blow.to, blow.found) = (blow.from + length, true);
        }

        /// <summary>Puts something else somewhere; it stays at that moment of the clip.</summary>
        public void Move(Happening other, float time, float seconds)
        {
            other.ownStart = At(time);
            if (!other.IsWindow) return;
            // Its end lies before the cut, its start behind it.
            var end = At(time + Mathf.Max(AnimNotifyState.Shortest, seconds));
            int index = Pieces.IndexOf(end.piece);
            other.ownEnd = index > 0 && end.clip <= end.piece.from + 1e-4f ? (Pieces[index - 1], Pieces[index - 1].to) : end;
        }
        #endregion

        #region What becomes of it
        /// <summary>Its sections. The first one has the name, the others a number behind it.</summary>
        public MontageSection[] Build(string name) => Build(Pieces.Select((_, i) => i == 0 ? name : $"{name}_{i + 1}").ToList());

        /// <summary>Its sections, by names of their own: one for each piece.</summary>
        public MontageSection[] Build(IReadOnlyList<string> names)
        {
            var events = Pieces.Select(_ => new List<AnimNotify>()).ToArray();
            foreach (var blow in Blows) events[Pieces.IndexOf(blow.piece)].Add(Timed(blow.window, blow.from, Mathf.Min(blow.to, blow.piece.to)));
            foreach (var other in Others)
            {
                if (other.notify is MotionWarpWindow) continue;
                var (from, to) = TimeOf(other);
                if (other.IsWindow) foreach (var (piece, a, b) in Stretches(from, to)) Join(events[piece], Timed(other.notify, a, b));
                else if (At(from) is var (at, clip) && events[Pieces.IndexOf(at)] is var list && !list.Any(n => n is not AnimNotifyState && Mathf.Abs(n.time - clip) < Same * at.speed && AreEqual(n, other.notify))) list.Add(Timed(other.notify, clip, clip));
            }
            foreach (var warp in Warps()) events[warp.piece].Add(Timed(warp.window, warp.from, warp.to));
            string After(int i) => i + 1 < Pieces.Count ? names[i + 1] : back >= 0 ? names[Mathf.Min(back, i)] : "";
            return Pieces.Select((p, i) => new MontageSection
            {
                name = names[i], clip = p.clip, start = p.from, end = p.to, rate = p.speed, ownBlend = p.ownBlend, blendIn = p.blend, next = After(i),
                notifies = events[i].OrderBy(n => n.time).ToArray()
            }).ToArray();
        }

        // The parts of a time in the pieces, in seconds of their clips. A window ends with its section.
        IEnumerable<(int piece, float from, float to)> Stretches(float from, float to)
        {
            float begins = 0f;
            for (int i = 0; i < Pieces.Count; begins += Pieces[i++].Seconds)
            {
                var piece = Pieces[i];
                float a = Mathf.Max(piece.from, piece.from + (from - begins) * piece.speed), b = Mathf.Min(piece.to, piece.from + (to - begins) * piece.speed);
                if (b - a >= Least) yield return (i, a, b);
            }
        }

        static AnimNotify Timed(AnimNotify notify, float from, float to)
        {
            var copy = Copy(notify);
            copy.time = from;
            if (copy is AnimNotifyState window) window.duration = to - from;
            return copy;
        }

        // Two windows of the same kind where a cut of the model was, or two blows, are one.
        static void Join(List<AnimNotify> list, AnimNotify notify)
        {
            var added = (AnimNotifyState)notify;
            if (list.OfType<AnimNotifyState>().FirstOrDefault(w => added.time <= w.End + Least && w.time <= added.End + Least && AreEqual(w, added)) is not { } with) { list.Add(added); return; }
            float end = Mathf.Max(with.End, added.End);
            with.time = Mathf.Min(with.time, added.time);
            with.duration = end - with.time;
        }

        static bool AreEqual(AnimNotify a, AnimNotify b)
        {
            if (a.GetType() != b.GetType()) return false;
            return JsonUtility.ToJson(Timed(a, 0f, 0f)) == JsonUtility.ToJson(Timed(b, 0f, 0f));
        }

        static AnimNotify Copy(AnimNotify notify) => NotifyTypes.Clone(notify);

        // Metres over the ground that a clip goes by itself.
        float Way(AnimationClip clip, float from, float to)
        {
            if (!Database || Database.Find(clip) is not { } info) return 0f;
            info.RootDelta(from, to, out var way, out _);
            return LazyMath.Flat(way).magnitude;
        }
        float Way(Warp warp) => Way(Pieces[warp.piece].clip, warp.from, warp.to);

        // The windows that carry it: those of the model, cut at the cuts, then what the pieces say themselves, then the metres.
        List<Warp> Warps()
        {
            var all = new List<Warp>();
            foreach (var other in Others)
            {
                if (other.notify is not MotionWarpWindow window) continue;
                var (from, to) = TimeOf(other);
                foreach (var (piece, a, b) in Stretches(from, to))
                    all.Add(new Warp { window = (MotionWarpWindow)Copy(window), piece = piece, from = a, to = b, unlimited = other.unlimited, extra = other.extra * (b - a) / Pieces[piece].speed / (to - from) });
            }
            if (template == null) return all;
            for (int i = 0; i < Pieces.Count; i++) if (Pieces[i].ownHeight) SetHeight(all, i);
            float blow = FirstBlow;
            for (int i = 0; i < Pieces.Count; i++)
                if (Pieces[i].closer is { } metres) Carry(all, all.Where(w => w.piece == i).ToList(), Pieces[i].from, Pieces[i].to, i, metres);
            var rest = all.Where(w => Pieces[w.piece].closer == null).ToList();
            if (Extra is { } extra && (extra > 0f || rest.Any(w => w.window.translation)))
            {
                // Without a window that carries it, those until the blow begin to.
                var some = rest.Any(w => w.window.translation) ? rest : rest.Where(w => TimeOf(Pieces[w.piece], w.from) < blow - Least).ToList();
                if (some.Count > 0) Carry(all, some, 0f, 0f, 0, extra);
                else foreach (var (piece, a, b) in Stretches(0f, blow).Where(s => Pieces[s.piece].closer == null).Take(1)) Carry(all, some, a, b, piece, extra);
            }
            else foreach (var warp in rest) if (warp.window.translation) warp.window.maxDistance = warp.unlimited ? 0f : Mathf.Max(0.01f, Way(warp) + warp.extra);
            return Joined(all.Where(w => w.window.translation || w.window.height || w.window.rotation != WarpRotation.Keep));
        }

        // Those that were cut in the model and are in one piece now.
        static List<Warp> Joined(IEnumerable<Warp> all)
        {
            var joined = new List<Warp>();
            foreach (var warp in all.OrderBy(w => w.piece).ThenBy(w => w.from))
            {
                var last = joined.LastOrDefault();
                float metres = warp.window.maxDistance, before = last?.window.maxDistance ?? 0f;
                bool fits = last != null && last.piece == warp.piece && Mathf.Abs(last.to - warp.from) < Least && metres > 0f == before > 0f && !warp.window.height && !MotionWarpWindow.HasKeys(warp.window.progress);
                if (fits)
                {
                    warp.window.maxDistance = before;
                    fits = AreEqual(last.window, warp.window);
                    warp.window.maxDistance = metres;
                }
                if (fits) (last.to, last.window.maxDistance) = (warp.to, before + metres);
                else joined.Add(warp);
            }
            return joined;
        }

        // Shares metres between windows by the way that their clips go.
        void Carry(List<Warp> all, List<Warp> some, float from, float to, int piece, float extra)
        {
            if (some.Count == 0)
            {
                var made = new Warp { window = new MotionWarpWindow { target = template.target, rotation = WarpRotation.Keep }, piece = piece, from = from, to = to };
                some.Add(made);
                all.Add(made);
            }
            if (some.All(w => !w.window.translation)) foreach (var warp in some) warp.window.translation = true;
            some = some.Where(w => w.window.translation).ToList();
            float way = some.Sum(Way), seconds = some.Sum(w => (w.to - w.from) / Pieces[w.piece].speed), missing = extra - some.Sum(w => w.extra);
            foreach (var warp in some)
            {
                float share = way > 0.05f ? Way(warp) / way : (warp.to - warp.from) / Pieces[warp.piece].speed / seconds;
                warp.window.maxDistance = Mathf.Max(0.01f, Way(warp) + warp.extra + missing * share);
            }
        }

        // A height belongs to a whole piece, so one window takes the place of those that were in it.
        void SetHeight(List<Warp> all, int index)
        {
            var piece = Pieces[index];
            var here = all.Where(w => w.piece == index).ToList();
            if (piece.above is not { } above)
            {
                foreach (var warp in here) (warp.window.height, warp.window.above, warp.window.arc, warp.window.climb) = (false, 0f, 0f, new AnimationCurve());
                return;
            }
            float before = index == 0 ? 0f : HeightAfter(all, index - 1);
            all.RemoveAll(here.Contains);
            all.Add(new Warp
            {
                piece = index, from = piece.from, to = piece.to, extra = here.Sum(w => w.extra), unlimited = here.Any(w => w.unlimited),
                window = new MotionWarpWindow
                {
                    target = template.target, maxTurnRate = template.maxTurnRate, translation = here.Any(w => w.window.translation), height = true, above = above,
                    rotation = HasAim && Aimed > Begins(piece) + 0.01f ? WarpRotation.MatchTarget : WarpRotation.Keep, climb = Climb(before, above)
                }
            });
        }

        // It rises fast and slows down, and falls faster and faster.
        static AnimationCurve Climb(float from, float to) => Mathf.Approximately(from, to) ? new AnimationCurve()
            : to > from ? new AnimationCurve(new Keyframe(0f, 0f, 2f, 2f), new Keyframe(1f, 1f, 0f, 0f)) : new AnimationCurve(new Keyframe(0f, 0f, 0f, 0f), new Keyframe(1f, 1f, 2f, 2f));

        float HeightAfter(List<Warp> all, int index) => Pieces[index].ownHeight ? Pieces[index].above ?? 0f : all.Where(w => w.piece == index && w.window.height).OrderBy(w => w.from).Select(w => w.window.above).LastOrDefault();

        /// <summary>How many metres above the target a piece ends; null when nothing decides its height.</summary>
        public float? HeightOf(Piece piece)
        {
            if (piece.ownHeight) return piece.above;
            int index = Pieces.IndexOf(piece);
            return Warps().Where(w => w.piece == index && w.window.height).OrderBy(w => w.from).Select(w => (float?)w.window.above).LastOrDefault();
        }

        /// <summary>The sections with the time that each begins at.</summary>
        public static List<PlayedSection> Played(IEnumerable<MontageSection> sections)
        {
            var played = new List<PlayedSection>();
            foreach (var one in sections) played.Add(new PlayedSection(one, played.Count == 0 ? 0f : played[^1].Ends));
            return played;
        }

        /// <summary>What sweeps through the air in a piece, with the times of its clip.</summary>
        public IEnumerable<ISweepNotify> Sweeps(Piece piece) => Blows.Where(b => b.piece == piece && b.window is ISweepNotify).Select(b => (ISweepNotify)Timed(b.window, b.from, Mathf.Min(b.to, piece.to)));

        /// <summary>When the first blow can hit; the end of the run when there is none.</summary>
        public float FirstBlow => Blows.Count > 0 ? Blows.Min(b => TimeOf(b).from) : Length;

        /// <summary>Metres over the ground until the first blow: by itself, and to a target that is far away. Without a limit the second one is endless.</summary>
        public (float byItself, float atMost) Reach()
        {
            var sections = Build("Run");
            var played = Played(sections);
            float blow = FirstBlow;
            float At(float? ahead)
            {
                var way = MontagePicture.Way(played, Database, ahead);
                int next = way.FindIndex(p => p.time >= blow);
                return LazyMath.Flat(next < 0 ? way[^1].place : next == 0 ? way[0].place : Vector3.Lerp(way[next - 1].place, way[next].place, Mathf.InverseLerp(way[next - 1].time, way[next].time, blow))).magnitude;
            }
            float far = At(FarAway);
            return (At(null), far > FarAway * 0.9f ? float.PositiveInfinity : far);
        }

        /// <summary>One sentence for everything that speaks against it.</summary>
        public List<string> Problems()
        {
            var problems = new List<string>();
            foreach (var clip in Pieces.Select(p => p.clip).Distinct())
                if (!clip) problems.Add("A clip is gone.");
                else if (!Database || Database.Find(clip) == null) problems.Add($"{clip.name} is in no Animation Database of the character any more. Choose it again.");
            if (Blows.Count == 0) problems.Add("It has no blow, so it hits nothing. Add one.");
            foreach (var blow in Blows)
                if (blow.to > blow.piece.to + 0.001f) problems.Add($"The blow at {TimeOf(blow).from:0.00} s goes over a cut, so it would hit twice. Move the blow, or the cut.");
            return problems;
        }

        /// <summary>The bones that strike by themselves. A game follows their way in the clip, so the import has to record it.</summary>
        public IEnumerable<(AnimationClip clip, HumanBodyBones bone)> Striking()
        {
            foreach (var blow in Blows)
                if (blow.window is ISweepNotify sweep && Enum.TryParse(sweep.Edge.start, out HumanBodyBones bone) && bone != HumanBodyBones.LastBone) yield return (blow.piece.clip, bone);
        }
        #endregion
    }
}

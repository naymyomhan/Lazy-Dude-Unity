using System;
using System.Collections.Generic;
using System.Linq;
using LazyDude.Animation;
using LazyDude.Animation.EditorTools;
using LazyDude.Tags;
using UnityEngine;

namespace LazyDude.AI.EditorTools
{
    /// <summary>What happens in a stretch of a <see cref="MoveFilm"/>.</summary>
    enum MovePhase
    {
        /// <summary>A blow is on its way.</summary>
        WindsUp,
        /// <summary>It hits.</summary>
        Hits,
        /// <summary>The last blow is over and it cannot do anything else yet: the time to strike back.</summary>
        Open,
        /// <summary>It is free again, or the move has no blow.</summary>
        Free,
    }

    /// <summary>
    /// A move from its beginning to its end, as the montages have it: which clip when, where the character stands, and when it
    /// winds up, hits and is open. Of a combo the way that it goes on most often.
    /// </summary>
    sealed class MoveFilm
    {
        const float Lingers = 0.35f;   // seconds that are shown after it is free

        /// <summary>A section of a montage in the film.</summary>
        public sealed class Shot
        {
            public PlayedSection part;   // times of its own run
            public ClipInfo clip;
            public float starts;         // of its run in the film
            public float from, to;       // in the film
            public List<(float time, Pose stands)> walk;   // of its run
            public Pose begins;          // where the run begins
            public float ClipTimeAt(float time) => Mathf.Min(part.Section.end, part.ClipTimeAt(time - starts));
            public float TimeOf(float clipTime) => starts + part.TimeOf(clipTime);
        }

        readonly List<Shot> shots = new List<Shot>();
        readonly List<(float from, float to)> blows = new List<(float, float)>();

        /// <summary>The sections, one after the other.</summary>
        public IReadOnlyList<Shot> Shots => shots;
        /// <summary>When it hits, in seconds of the film.</summary>
        public IReadOnlyList<(float from, float to)> Blows => blows;
        /// <summary>The film without gaps: from where to where it does what.</summary>
        public IReadOnlyList<(float from, float to, MovePhase phase)> Phases { get; private set; } = Array.Empty<(float, float, MovePhase)>();
        /// <summary>The attacks, and per cent of the times that each follows the one before.</summary>
        public IReadOnlyList<(AttackAsset attack, float chance)> Attacks { get; private set; } = Array.Empty<(AttackAsset, float)>();
        /// <summary>Seconds.</summary>
        public float Length { get; private set; }
        /// <summary>Seconds after which it can do something else.</summary>
        public float FreeAt { get; private set; }
        /// <summary>It repeats itself, as a walk does.</summary>
        public bool Repeats { get; private set; }
        /// <summary>Why there is nothing to see; null when there is.</summary>
        public string WhyNot { get; private set; }

        /// <summary>The film of a move.</summary>
        /// <param name="entry">The prefab of the character; null when nobody is known.</param>
        /// <param name="films">What the game knows about its characters.</param>
        public static MoveFilm Of(StateTask does, GameObject entry, IReadOnlyList<MoveFilms> films)
        {
            var film = new MoveFilm();
            if (does is AttackMove move) film.Take(move, entry, films);
            else
            {
                var play = does is PlayMontageTask plays ? new MovePlay(plays.montage, plays.section) : entry && does != null ? films.Select(f => f.Plays(entry, does)).FirstOrDefault(p => p != null) : null;
                if (play is { montage: { } montage } && montage) film.Add(Run(montage, play.Value.section), MontageChecks.DatabaseOf(montage, entry), Times(films.SelectMany(f => f.IsFree)), true);
                else if (play is { clip: { } clip } && clip) film.Loop(clip, entry);
            }
            if (film.shots.Count > 0 && film.shots.TrueForAll(s => s.clip == null)) { film.shots.Clear(); film.WhyNot = "The montage that it plays has no clip."; }
            if (film.shots.Count == 0) film.WhyNot ??= "There is no picture of this move.";
            else film.Divide();
            return film;
        }

        static List<PlayedSection> Run(MontageAsset montage, string section) => montage.PlayedFrom(string.IsNullOrEmpty(section) && montage.sections.Length > 0 ? montage.sections[0].name : section);
        static HashSet<GameplayTag> Times(IEnumerable<GameplayTag> tags) => tags.Where(t => t.IsValid).ToHashSet();

        void Take(AttackMove move, GameObject entry, IReadOnlyList<MoveFilms> films)
        {
            var way = Way(move);
            Attacks = way;
            for (int i = 0; i < way.Count; i++)
            {
                bool last = i == way.Count - 1;
                var attack = way[i].attack;
                if (!attack || !attack.montage || Run(attack.montage, attack.section) is not { Count: > 0 } run) { WhyNot = attack ? $"{attack.name} plays nothing." : "It has no attack yet."; return; }
                Add(run, MontageChecks.DatabaseOf(attack.montage, entry), Times(last ? films.SelectMany(f => f.IsFree) : films.Select(f => f.GoesOn)), last);
            }
        }

        /// <summary>The attacks of a combo when it always goes on, each time as it does most often.</summary>
        internal static List<(AttackAsset attack, float chance)> Way(AttackMove move)
        {
            var way = new List<(AttackAsset, float)> { (move.attack, 100f) };
            var taken = new HashSet<int>();
            for (var at = move.attack; at;)
            {
                int next = Enumerable.Range(0, move.followUps.Length).Where(i => !taken.Contains(i) && move.followUps[i].attack && move.followUps[i].chance > 0f && move.Before(i) == at).OrderByDescending(i => move.followUps[i].chance).DefaultIfEmpty(-1).First();
                if (next < 0) break;
                taken.Add(next);
                at = move.followUps[next].attack;
                way.Add((at, move.followUps[next].chance));
            }
            return way;
        }

        // One run of a montage, up to the event that ends it. The last one goes on a little, so that one sees how it comes to rest.
        void Add(List<PlayedSection> run, AnimationDatabase database, HashSet<GameplayTag> ends, bool last)
        {
            if (run.Count == 0) return;
            float end = run[^1].Ends, over = end;
            foreach (var part in run)
                foreach (var notify in part.Section.notifies)
                    if (notify is EventNotify sent && ends.Contains(sent.tag)) over = Mathf.Min(over, part.TimeOf(notify.time));
            FreeAt = Length + over;
            Repeats = last && run.Exists(p => p.Section.name == run[^1].Section.next);   // held, as a guard is
            end = last ? Mathf.Min(end, over + Lingers) : over;

            var hits = run.SelectMany(p => p.Section.notifies.SelectMany(n => HitsOf(n, p, over))).ToList();
            blows.AddRange(hits.Select(h => (Length + h.from, Length + h.to)));
            // What goes later than it is free is still seen to strike.
            if (last && hits.Count > 0) end = Mathf.Max(end, hits.Max(h => h.to) + Lingers * 0.5f);
            // It stands where a target would be that it reaches as it goes by itself: then its clips show, and also the height.
            var own = MontagePicture.Way(run, database, null);
            float blow = hits.Count > 0 ? hits.Min(h => h.from) : end;
            var walk = MontagePicture.Walk(run, database, Mathf.Max(0.01f, LazyMath.Flat(own.LastOrDefault(w => w.time <= blow).place).magnitude));
            var begins = shots.Count == 0 ? Pose.identity : StandsAt(shots[^1], Length);
            foreach (var part in run.Where(p => p.Begins < end))
                shots.Add(new Shot { part = part, clip = InfoOf(database, part.Section.clip), starts = Length, from = Length + part.Begins, to = Length + (part.Section == run[^1].Section ? end : part.Ends), walk = walk, begins = begins });
            Length += end;
        }

        // One that was never imported is played as well: it moves nobody.
        static ClipInfo InfoOf(AnimationDatabase database, AnimationClip clip) => !clip ? null : database && database.Find(clip) is { } known ? known : new ClipInfo { name = clip.name, clip = clip, length = clip.length, loop = clip.isLooping };

        void Loop(AnimationClip clip, GameObject entry)
        {
            var player = entry.GetComponentInChildren<MontagePlayer>(true);
            if (!player || !player.Database || player.Database.Find(clip) is not { length: > 0f } info) return;
            var section = new MontageSection { name = clip.name, clip = clip, end = info.length };
            Add(new List<PlayedSection> { new PlayedSection(section, 0f) }, player.Database, new HashSet<GameplayTag>(), true);
            Repeats = info.loop;
        }

        // What hovers or comes out of the ground strikes by a clock of its own, whatever the character does meanwhile.
        static IEnumerable<(float from, float to)> HitsOf(AnimNotify notify, PlayedSection part, float over)
        {
            const float Moment = 0.06f;
            float at = part.TimeOf(notify.time);
            if (at >= over) yield break;
            switch (notify)
            {
                case ISweepNotify when notify is AnimNotifyState window: yield return (at, Mathf.Min(over, part.TimeOf(window.End))); break;
                case LaunchWindow launch when launch.projectile:
                    for (int i = 0; i < launch.count && part.TimeOf(launch.TimeOf(i)) < over; i++) yield return (part.TimeOf(launch.TimeOf(i)), part.TimeOf(launch.TimeOf(i)) + Moment);
                    break;
                case HoverWindow { hover: var hover } when hover:
                    for (int i = 0; i < hover.Count; i++) yield return (at + hover.GoesAt(i), at + hover.GoesAt(i) + Moment);
                    break;
                case AreaWindow { area: var area } when area:
                    for (int i = 0; i < area.times; i++) yield return (at + area.warns + i * area.comesEvery, at + area.warns + i * area.comesEvery + Mathf.Max(Moment, area.lasts));
                    break;
            }
        }

        void Divide()
        {
            // Blows that overlap are one stretch.
            var hits = new List<(float from, float to)>();
            foreach (var one in blows.Where(b => b.from < Length).OrderBy(b => b.from))
                if (hits.Count > 0 && one.from <= hits[^1].to) hits[^1] = (hits[^1].from, Mathf.Max(hits[^1].to, one.to));
                else hits.Add(one);
            var phases = new List<(float, float, MovePhase)>();
            float at = 0f;
            void Until(float to, MovePhase phase) { to = Mathf.Min(to, Length); if (to > at + 1e-4f) { phases.Add((at, to, phase)); at = to; } }
            foreach (var hit in hits) { Until(hit.from, MovePhase.WindsUp); Until(hit.to, MovePhase.Hits); }
            if (hits.Count > 0) Until(FreeAt, MovePhase.Open);
            Until(Length, MovePhase.Free);
            Phases = phases;
        }

        /// <summary>What is seen at a moment.</summary>
        public Shot At(float time) => shots.LastOrDefault(s => s.from <= time) ?? shots[0];

        /// <summary>Where the character stands at a moment of a shot, in metres from where the film begins.</summary>
        public static Pose StandsAt(Shot shot, float time)
        {
            float own = time - shot.starts;
            int next = shot.walk.FindIndex(w => w.time >= own);
            var place = next <= 0 ? next < 0 ? shot.walk[^1].stands : shot.walk[0].stands : Between(shot.walk[next - 1], shot.walk[next], own);
            return new Pose(shot.begins.position + shot.begins.rotation * place.position, shot.begins.rotation * place.rotation);
        }

        static Pose Between((float time, Pose stands) a, (float time, Pose stands) b, float time)
        {
            float share = Mathf.InverseLerp(a.time, b.time, time);
            return new Pose(Vector3.Lerp(a.stands.position, b.stands.position, share), Quaternion.Slerp(a.stands.rotation, b.stands.rotation, share));
        }

        /// <summary>In a few words: how long it winds up, how often it hits, how long it is open.</summary>
        public string InWords()
        {
            if (shots.Count == 0) return WhyNot;
            if (Repeats) return "It goes on like this.";
            if (blows.Count == 0) return $"It takes {FreeAt:0.00} s and has no blow.";
            float open = Phases.Where(p => p.phase == MovePhase.Open).Sum(p => p.to - p.from);
            return $"First blow after {blows.Min(b => b.from):0.00} s, {(blows.Count == 1 ? "1 blow" : $"{blows.Count} blows")}, " + (open > 0f ? $"then open for {open:0.00} s." : $"and it is free after {FreeAt:0.00} s, before the last one.");
        }
    }
}

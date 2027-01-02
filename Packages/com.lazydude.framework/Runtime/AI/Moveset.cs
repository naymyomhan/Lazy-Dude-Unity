using System;
using System.Collections.Generic;
using LazyDude.Tags;
using UnityEngine;

namespace LazyDude.AI
{
    /// <summary>One thing that a character can do in a fight: a task with a name and a time to cool down.</summary>
    [Serializable] public class Move
    {
        /// <summary>Its name; the situations choose it by this.</summary>
        public string name = "Move";
        /// <summary>What it does. Every task of a State Tree can be a move.</summary>
        [Tooltip("What it does. Every task that a State Tree knows can be a move.")]
        [SerializeReference, SubclassPicker] public StateTask does;
        /// <summary>What it does at the same time. None of these ends the move.</summary>
        [Tooltip("What it does at the same time, such as holding a guard up. None of these ends the move.")]
        [SerializeReference, SubclassPicker] public List<StateTask> beside = new List<StateTask>();
        /// <summary>Seconds until it is chosen as often as before.</summary>
        [Tooltip("Seconds until it is chosen as often as before. An attack counts from its first swing, everything else from its start. 0: at once.")]
        [Min(0f)] public float cooldown;
        /// <summary>Up to so many seconds more, at random.</summary>
        [Tooltip("Up to so many seconds more, at random, so that nobody can count along.")]
        [Min(0f)] public float cooldownExtra;
        /// <summary>Per cent of its weight that is left while it cools down.</summary>
        [Tooltip("Per cent of its weight that is left while it cools down. 0: it is not chosen at all.")]
        [Range(0f, 100f)] public float whileCooling;
        /// <summary>It belongs to the attack that follows it, so the longest rest counts it as one.</summary>
        [Tooltip("It belongs to the attack that follows it, for example a step back with the guard up before a rush. Longest Rest then takes it for an attack: it can be chosen when only attacks can, it is not cut short, and what follows it comes first.")]
        public bool announces;

        /// <summary>What it does, in one word.</summary>
        public MoveKind Kind => does is IMoveTask task ? task.Kind : MoveKind.Other;
        internal bool IsCommitted => does is IMoveTask { IsCommitted: true };

        /// <summary>What a character lacks to do it, as the first of its tasks that needs something says; null when nothing. See <see cref="IMoveNeeds"/>.</summary>
        public string Missing(UnityEngine.Object entry)
        {
            if ((does as IMoveNeeds)?.Missing(entry) is { Length: > 0 } text) return text;
            foreach (var task in beside) if ((task as IMoveNeeds)?.Missing(entry) is { Length: > 0 } other) return other;
            return null;
        }
    }

    /// <summary>A move that may be chosen, and how often.</summary>
    [Serializable] public class MoveChoice
    {
        /// <summary>Name of the move.</summary>
        public string move = "";
        /// <summary>How often it is chosen, compared with the others beside it.</summary>
        [Min(0f)] public float weight = 1f;
    }

    /// <summary>What a character chooses from while its target is within a stretch of distance.</summary>
    [Serializable] public class MoveBand
    {
        /// <summary>It ends here: metres between the two bodies. It begins where the one before ends.</summary>
        [Min(0f)] public float until = 4f;
        /// <summary>The moves, by weight.</summary>
        public List<MoveChoice> choices = new List<MoveChoice>();
    }

    /// <summary>When a situation is asked.</summary>
    public enum SituationTrigger
    {
        /// <summary>Whenever the next move is chosen.</summary>
        NextMove,
        /// <summary>After a move of its own, by itself after every attack: each of these once, one after the other, before the usual ones.</summary>
        AfterMove,
        /// <summary>As soon as an event is sent to the State Tree. It cuts the move short that runs now, unless that one is past the point.</summary>
        Event,
    }

    /// <summary>Where the target is, seen from the character: each a quarter of the circle.</summary>
    [Flags] public enum TargetSides
    {
        /// <summary>Up to 45 degrees off its front.</summary>
        Front = 1,
        /// <summary>To its left.</summary>
        Left = 2,
        /// <summary>To its right.</summary>
        Right = 4,
        /// <summary>In its back.</summary>
        Behind = 8,
        /// <summary>All around.</summary>
        Anywhere = Front | Left | Right | Behind,
    }

    /// <summary>
    /// A row of the table: when it holds, and what is chosen then, by the distance of the target.
    /// </summary>
    [Serializable] public class Situation
    {
        /// <summary>Its name.</summary>
        public string name = "Situation";
        /// <summary>When it is asked.</summary>
        public SituationTrigger when;
        /// <summary>The event that it answers; one with a tag below it counts too.</summary>
        public GameplayTag eventTag;
        /// <summary>Per cent of the times that it answers to an event or follows a move of its own.</summary>
        [Tooltip("Per cent of the times. When it does not, an event passes: no other situation is asked instead. After a move the next one is asked.")]
        [Range(0f, 100f)] public float chance = 100f;
        /// <summary>So much is added to the chance every time it lets an event pass or does not follow a move of its own; when it has answered, it begins anew.</summary>
        [Tooltip("Per cent that are added every time it lets the event pass, or does not follow the move, for example for a guard that is struck again and again: 50 and 25 more answer to the third blow at the latest. When it has answered, it begins anew.")]
        [Range(0f, 100f)] public float moreEachTime;
        /// <summary>Seconds after which it forgets what it let pass, and the chance begins anew. 0: never.</summary>
        [Tooltip("Seconds. When the last time it let pass is longer ago, the chance begins anew: it answers to blows that come one after the other, not to one now and one much later. 0: it never forgets.")]
        [Min(0f)] public float forgetsAfter;
        /// <summary>It hears the event also while it is busy, with an attack of its own or because it reels, and answers as soon as it is free, if that is within <see cref="triesFor"/>.</summary>
        [Tooltip("It hears the event also while it is busy, with an attack of its own or because it reels, and answers as soon as it is free, if that is within Tries For. What it does at that moment goes on as it is. Off: an event that finds it busy passes.")]
        public bool evenWhileBusy;
        /// <summary>It hears the event while something keeps the character busy, such as a blow that makes it reel, and does not wait until that is over. The move decides whether it can be done then; one of its own that is past the point goes on.</summary>
        [Tooltip("It hears the event also while something keeps it busy that is no move of its own, for example because it reels from a blow, and does not wait until that is over: the move cuts it short, if it can be done then. For an ability its tags say so. A move of its own that is past the point goes on.")]
        public bool breaksFree;
        /// <summary>Only after these moves of its own; empty: after every attack. A move that is no attack has to be done to its end: nothing follows one that was cut short.</summary>
        [Tooltip("Only after these moves of its own. None: after every attack. A move that is no attack has to be done to its end: nothing follows one that was cut short.")]
        public List<string> afterMoves = new List<string>();
        /// <summary>Seconds from the event until it acts.</summary>
        [Tooltip("Seconds from the event until it acts.")]
        [Min(0f)] public float delay;
        /// <summary>Goes on trying for so many seconds when nothing can be chosen yet.</summary>
        [Tooltip("When none of its moves can be done yet, for example because it is not its turn, it tries for so many seconds.")]
        [Min(0f)] public float triesFor;
        /// <summary>Seconds until it answers again to an event or follows a move of its own.</summary>
        [Tooltip("Seconds until it does so again.")]
        [Min(0f)] public float cooldown;
        /// <summary>Where the target is.</summary>
        [Tooltip("Where the target is, seen from the character.")]
        public TargetSides sides = TargetSides.Anywhere;
        /// <summary>It holds only while all of these do.</summary>
        [SerializeReference, SubclassPicker] public List<StateCondition> conditions = new List<StateCondition>();
        /// <summary>A walk that was chosen here is over as soon as the conditions do not hold any more.</summary>
        [Tooltip("A walk that was chosen here is over as soon as the conditions do not hold any more, for example when it is its turn. They are asked in every frame then. Off: the walk goes on to its end.")]
        public bool breaksOff;
        /// <summary>The first band begins here: metres between the two bodies.</summary>
        [Min(0f)] public float from;
        /// <summary>The stretches of distance, from near to far.</summary>
        public List<MoveBand> bands = new List<MoveBand>();
        /// <summary>The last band has no end.</summary>
        [Tooltip("The last stretch has no end.")]
        public bool endless;
        /// <summary>Name of the inherited situation that comes after this one; empty puts it before all of them.</summary>
        [Tooltip("Only for a moveset that is based on another one: this situation is asked before that one. Empty: before all of them.")]
        public string before = "";

        /// <summary>Where a band begins.</summary>
        public float StartOf(int band) => band <= 0 ? from : bands[band - 1].until;
        /// <summary>Where a band ends; infinity for an endless one.</summary>
        public float EndOf(int band) => endless && band == bands.Count - 1 ? float.PositiveInfinity : bands[band].until;

        /// <summary>The band for a distance; -1 when it has none for it.</summary>
        public int BandAt(float gap)
        {
            if (gap < from) return -1;
            for (int i = 0; i < bands.Count; i++) if (gap < EndOf(i)) return i;
            return -1;
        }
    }

    /// <summary>
    /// A stage of a fight after the first one. It comes when its conditions hold and the character is free: never in the
    /// middle of an attack. It begins with a move that announces it, and from then on the character fights by another
    /// moveset. In the same fight there is no way back.
    /// </summary>
    [Serializable] public class FightPhase
    {
        /// <summary>What it is called in the editor.</summary>
        public string name = "Phase 2";
        /// <summary>It comes when all of these hold, for example health below 60 %. None: never by itself, only when a script says so.</summary>
        [SerializeReference, SubclassPicker] public List<StateCondition> when = new List<StateCondition>();
        /// <summary>Name of the move of its moveset that announces it. It is done again until it was done to its end. Empty: none.</summary>
        public string beginsWith = "";
        /// <summary>How the character fights from then on. Base it on the one before, and it only holds what is different.</summary>
        public Moveset moveset;

        /// <summary>When it comes and how it begins, in a few words.</summary>
        public string Describe()
        {
            var texts = when.ConvertAll(c => c == null ? "?" : c.Text);
            return (texts.Count == 0 ? "never by itself" : string.Join(" and ", texts)) + (beginsWith == "" ? "" : $", begins with {beginsWith}");
        }
    }

    /// <summary>
    /// How a character fights, as one table: the moves it knows, and for every situation how often it chooses which of
    /// them, by the distance of its target. Based on another one it only holds what is different, so a hundred kinds of
    /// enemies can share what they have in common. Open it with a double click; a <see cref="MovesetTask"/> in a State Tree
    /// runs it.
    /// </summary>
    [CreateAssetMenu(menuName = "LazyDude/Moveset")]
    public class Moveset : ScriptableObject, IValidated
    {
        const int MaxAncestors = 16;

        /// <summary>It knows and does everything that this one does, except what it says itself.</summary>
        [Tooltip("It knows and does everything that this one does, except what it says itself: a move or a situation with the same name takes the place of the inherited one.")]
        public Moveset basedOn;
        /// <summary>It has a personal space of its own, instead of the inherited one.</summary>
        public bool ownSpace;
        /// <summary>Metres: when the target comes closer than this, walking is over and it chooses anew.</summary>
        [Tooltip("Metres between the two bodies. When the target comes closer than this, whatever walking it does is over and it chooses anew at once.")]
        [Min(0f)] public float personalSpace = 1.5f;
        /// <summary>When larger, the personal space changes between the two while it fights, so nobody can learn where it begins.</summary>
        [Tooltip("When larger than the personal space, it changes between the two while the character fights, so nobody can learn where it begins. 0: it is always the same.")]
        [Min(0f)] public float widerSpace;
        /// <summary>Seconds until the personal space changes, with <see cref="widerSpace"/>.</summary>
        [Tooltip("Seconds until it changes.")]
        public FloatRange spaceKeeps = new FloatRange(4f, 7f);
        /// <summary>It has a limit of its own for how long it rests, instead of the inherited one.</summary>
        public bool ownRest;
        /// <summary>Seconds in total that it goes without an attack while its target is near. 0: as long as the table says.</summary>
        [Tooltip("Seconds in total that it goes without an attack while its target is near. Then only the attacks of its situation count, and a walk is over as soon as one of them can be done. Where the situation has none, for example because it is not its turn, it goes on as usual. 0: there is no limit.")]
        [Min(0f)] public float longestRest;
        /// <summary>Metres: the time counts while the target is this near.</summary>
        [Tooltip("Metres between the two bodies. The time counts while the target is this near.")]
        [Min(0f)] public float restWithin = 3f;
        /// <summary>It has a beginning and phases of its own, instead of the inherited ones.</summary>
        public bool ownPhases;
        /// <summary>Name of the move with which a fight begins, once, as soon as the character is free. Empty: it begins as the table says.</summary>
        public string beginsWith = "";
        /// <summary>The stages of the fight after the first one, in their order. The first one is this moveset itself.</summary>
        public List<FightPhase> phases = new List<FightPhase>();
        /// <summary>The moves it adds, or has in its own way.</summary>
        public List<Move> moves = new List<Move>();
        /// <summary>The situations it adds, or answers in its own way. The first one that fits is taken.</summary>
        public List<Situation> situations = new List<Situation>();
        /// <summary>Names of inherited moves and situations that it does not have.</summary>
        public List<string> without = new List<string>();
        /// <summary>Names of situations that are switched off, its own and inherited ones. They keep what they say, but are never asked.</summary>
        [Tooltip("Situations that are switched off, its own and inherited ones. They keep what they say, but are never asked.")]
        public List<string> off = new List<string>();

        [NonSerialized] int version;
        [NonSerialized] int builtFor;
        [NonSerialized] List<Move> allMoves;
        [NonSerialized] List<Situation> allSituations, knownSituations;
        [NonSerialized] HashSet<string> offNames;

        void OnValidate() => Changed();

        /// <summary>Call it after a script has changed something, so that whoever uses it takes over the change.</summary>
        public void Changed() => version++;

        /// <summary>Changes with every change to this one or to one it is based on.</summary>
        internal int Stamp
        {
            get
            {
                int stamp = 1, depth = 0;
                for (var set = this; set && depth < MaxAncestors; set = set.basedOn, depth++) stamp = unchecked(stamp * 397 + set.version * 31 + set.GetHashCode());
                return stamp;
            }
        }

        /// <summary>All moves, with the inherited ones.</summary>
        public IReadOnlyList<Move> AllMoves { get { Build(); return allMoves; } }
        /// <summary>All situations that are asked, with the inherited ones, in their order. One that is switched off is not among them.</summary>
        public IReadOnlyList<Situation> AllSituations { get { Build(); return allSituations; } }
        /// <summary>All situations in their order, also those that are switched off.</summary>
        public IReadOnlyList<Situation> KnownSituations { get { Build(); return knownSituations; } }
        /// <summary>A situation is switched off: here, or in the one it is inherited from.</summary>
        public bool IsOff(string situation) { Build(); return offNames.Contains(situation); }
        /// <summary>Metres: the personal space that counts, its own or the inherited one.</summary>
        public float Space => WithSpace.personalSpace;
        /// <summary>The one whose personal space counts: this one, or one that it is based on.</summary>
        public Moveset WithSpace { get { var set = this; for (int depth = 0; !set.ownSpace && set.basedOn && depth < MaxAncestors; depth++) set = set.basedOn; return set; } }

        /// <summary>The one whose limit for resting counts: this one, or one that it is based on.</summary>
        public Moveset WithRest { get { var set = this; for (int depth = 0; !set.ownRest && set.basedOn && depth < MaxAncestors; depth++) set = set.basedOn; return set; } }

        /// <summary>The one whose phases count: this one, or one that it is based on.</summary>
        public Moveset WithPhases { get { var set = this; for (int depth = 0; !set.ownPhases && set.basedOn && depth < MaxAncestors; depth++) set = set.basedOn; return set; } }
        /// <summary>Name of the move with which a fight begins, its own or the inherited one; empty for none.</summary>
        public string Opening => WithPhases.beginsWith;
        /// <summary>The stages of the fight after the first one, its own or the inherited ones. None for a moveset that is one of these stages itself.</summary>
        public IReadOnlyList<FightPhase> Phases
        {
            get
            {
                var all = WithPhases.phases;
                foreach (var phase in all) if (phase.moveset == this) return Array.Empty<FightPhase>();
                return all;
            }
        }

        /// <summary>All by which it fights, one after the other: itself, and those of its later phases.</summary>
        public IEnumerable<Moveset> Stages
        {
            get
            {
                yield return this;
                foreach (var phase in Phases) if (phase.moveset) yield return phase.moveset;
            }
        }

        /// <summary>A move by name, also an inherited one; null when there is none.</summary>
        public Move FindMove(string move) { foreach (var known in AllMoves) if (known.name == move) return known; return null; }
        /// <summary>A situation by name, also an inherited one and one that is switched off; null when there is none.</summary>
        public Situation FindSituation(string situation) { foreach (var known in KnownSituations) if (known.name == situation) return known; return null; }

        /// <summary>It is based on that one, directly or not.</summary>
        public bool DescendsFrom(Moveset other)
        {
            var set = basedOn;
            for (int depth = 0; set && depth < MaxAncestors; depth++, set = set.basedOn) if (set == other) return true;
            return false;
        }

        void Build()
        {
            int stamp = Stamp;
            if (allMoves != null && builtFor == stamp) return;
            (allMoves, knownSituations, offNames) = (new List<Move>(), new List<Situation>(), new HashSet<string>());
            builtFor = stamp;
            if (basedOn && !DescendsFrom(this))
            {
                foreach (var move in basedOn.AllMoves) if (!without.Contains(move.name)) allMoves.Add(move);
                foreach (var situation in basedOn.KnownSituations)
                {
                    if (without.Contains(situation.name)) continue;
                    knownSituations.Add(situation);
                    if (basedOn.IsOff(situation.name)) offNames.Add(situation.name);
                }
            }
            foreach (var move in moves)
            {
                int inherited = allMoves.FindIndex(m => m.name == move.name && !moves.Contains(m));
                if (inherited < 0) allMoves.Add(move); else allMoves[inherited] = move;
            }
            int front = 0;
            foreach (var situation in situations)
            {
                int inherited = knownSituations.FindIndex(s => s.name == situation.name && !situations.Contains(s));
                if (inherited >= 0) { knownSituations[inherited] = situation; offNames.Remove(situation.name); continue; }
                int next = situation.before == "" ? -1 : knownSituations.FindIndex(s => s.name == situation.before);
                knownSituations.Insert(next < 0 ? front : next, situation);
                if (next < 0 || next < front) front++;
            }
            // Only now, so that the order is the same whether one of them is switched off or not.
            offNames.UnionWith(off);
            allSituations = knownSituations.FindAll(s => !offNames.Contains(s.name));
        }

        #region Checking
        /// <inheritdoc/>
        public void Validate(List<string> problems)
        {
            if (DescendsFrom(this)) { problems.Add("It is based on itself. Choose another one for Based On, or none."); return; }
            foreach (string name in without)
                if (!basedOn || basedOn.FindMove(name) == null && basedOn.FindSituation(name) == null) problems.Add($"It goes without '{name}', but inherits nothing with that name. Take it back.");
            foreach (string name in off)
                if (FindSituation(name) == null) problems.Add($"It switches '{name}' off, but has no situation with that name. Take it back.");

            if ((ownRest || !basedOn) && longestRest > 0f && restWithin <= 0f) problems.Add("It has a Longest Rest, but counts it within 0 m, so never. Say within how many metres.");

            var names = new HashSet<string>();
            foreach (var move in moves)
            {
                string at = $"Move '{move.name}': ";
                if (string.IsNullOrWhiteSpace(move.name)) problems.Add("A move has no name.");
                else if (!names.Add(move.name)) problems.Add(at + "there is another one with that name.");
                if (move.does == null) { problems.Add(at + "choose what it does."); continue; }
                Tell(at, move.does.Validate, problems);
                if (move.beside.Contains(null)) problems.Add(at + "something that it does at the same time has lost its class. Remove it.");
                foreach (var task in move.beside) if (task != null) Tell(at, task.Validate, problems);
            }
            names.Clear();
            foreach (var situation in situations)
            {
                if (string.IsNullOrWhiteSpace(situation.name)) problems.Add("A situation has no name.");
                else if (!names.Add(situation.name)) problems.Add($"Situation '{situation.name}': there is another one with that name.");
            }
            foreach (var situation in AllSituations) Check(situation, problems);
            if (AllMoves.Count == 0) problems.Add("It has no moves. Add one.");
            else CheckCover(problems);
            CheckRings(problems);
            CheckPhases(problems);
        }

        void CheckPhases(List<string> problems)
        {
            if (WithPhases != this) return;
            if (beginsWith != "" && FindMove(beginsWith) == null) problems.Add($"A fight begins with '{beginsWith}', but it has no such move.");
            for (int i = 0; i < phases.Count; i++)
            {
                var phase = phases[i];
                string at = $"Phase {i + 2} '{phase.name}': ";
                if (!phase.moveset) problems.Add(at + "choose the moveset that it fights by from then on.");
                else if (phase.moveset == this) problems.Add(at + "it fights by this same moveset, so nothing changes. Make one that is based on it.");
                else if (phase.beginsWith != "" && phase.moveset.FindMove(phase.beginsWith) == null) problems.Add(at + $"it begins with '{phase.beginsWith}', but {phase.moveset.name} has no such move.");
                if (phase.when.Count == 0) problems.Add(at + "it does not say when it comes, so it never does by itself. Add a condition.");
                if (phase.when.Contains(null)) problems.Add(at + "a condition has lost its class. Remove it.");
                foreach (var condition in phase.when) if (condition != null) Tell(at, condition.Validate, problems);
            }
        }

        static void Tell(string at, Action<List<string>> validate, List<string> problems)
        {
            var texts = new List<string>();
            validate(texts);
            foreach (string text in texts) problems.Add(at + text);
        }

        void Check(Situation situation, List<string> problems)
        {
            string at = $"Situation '{situation.name}': ";
            if (situation.when == SituationTrigger.AfterMove)
                foreach (string move in situation.afterMoves) if (FindMove(move) == null) problems.Add(at + $"it comes after '{move}', which is not one of its moves.");
            if (situation.bands.Count == 0) problems.Add(at + "it has no moves for any distance.");
            for (int i = 0; i < situation.bands.Count; i++)
            {
                if (situation.StartOf(i) >= situation.EndOf(i)) problems.Add(at + $"a stretch of distance ends at {situation.EndOf(i):0.##} m, before it begins.");
                float total = 0f;
                foreach (var choice in situation.bands[i].choices)
                {
                    if (FindMove(choice.move) == null) problems.Add(at + $"it chooses '{choice.move}', but there is no such move.");
                    else total += choice.weight;
                }
                if (total <= 0f) problems.Add(at + $"nothing can be chosen from {situation.StartOf(i):0.##} m on.");
            }
            if (situation.sides == 0) problems.Add(at + "it holds for no side. Choose at least one.");
            if (situation.when == SituationTrigger.Event && !situation.eventTag.IsValid) problems.Add(at + "it waits for an event without a tag.");
            if (situation.when == SituationTrigger.Event && situation.evenWhileBusy && situation.triesFor <= 0f) problems.Add(at + "it hears the event even while busy, but Tries For is 0, so it never waits until it is free.");
            if (situation.when != SituationTrigger.NextMove && situation.chance <= 0f && situation.moreEachTime <= 0f) problems.Add(at + "its Chance is 0, so it never does anything.");
            if (situation.conditions.Contains(null)) problems.Add(at + "a condition has lost its class. Remove it.");
            foreach (var condition in situation.conditions) if (condition != null) Tell(at, condition.Validate, problems);
            if (basedOn && situation.before != "" && situations.Contains(situation) && basedOn.FindSituation(situation.before) == null) problems.Add(at + $"it comes before '{situation.before}', but inherits no such situation.");
        }

        // Whatever happens, it has to find something to do that is not an attack: attacks can be impossible.
        void CheckCover(List<string> problems)
        {
            for (float gap = 0f; !float.IsPositiveInfinity(gap);)
            {
                float next = gap;
                foreach (var situation in AllSituations) next = Mathf.Max(next, CoversUntil(situation, gap));
                if (next <= gap)
                {
                    Situation off = null;
                    foreach (var situation in KnownSituations) if (off == null && IsOff(situation.name) && CoversUntil(situation, gap) > gap) off = situation;
                    problems.Add($"At {gap:0.##} m it may find nothing to do. {(off == null ? "Add" : $"Switch '{off.name}' on again, or add")} a situation for that distance without conditions and for all sides, with a move that is not an attack.");
                    return;
                }
                gap = next;
            }
        }

        // How far from a distance on a situation always has something to do; the distance itself when it has not.
        float CoversUntil(Situation situation, float gap)
        {
            if (situation.when != SituationTrigger.NextMove || situation.sides != TargetSides.Anywhere || situation.conditions.Count > 0) return gap;
            int band = situation.BandAt(gap);
            return band >= 0 && situation.bands[band].choices.Exists(c => c.weight > 0f && FindMove(c.move) is { } move && move.Kind != MoveKind.Attack) ? situation.EndOf(band) : gap;
        }

        // Moves that always follow each other and among which is no attack: once begun, it does nothing else as long as the target
        // is at a distance for which they are.
        void CheckRings(List<string> problems)
        {
            var always = new Dictionary<string, List<string>>();
            foreach (var move in AllMoves) if (move.Kind != MoveKind.Attack && !CoolsDown(move) && AlwaysAfter(move) is { } next) always[move.name] = next;
            // Whatever leads out of the ring, perhaps, is none of it.
            while (true)
            {
                string leadsOut = null;
                foreach (var (move, next) in always) if (next.Exists(n => !always.ContainsKey(n))) { leadsOut = move; break; }
                if (leadsOut == null) break;
                always.Remove(leadsOut);
            }
            foreach (var move in AllMoves)
            {
                if (!always.ContainsKey(move.name)) continue;
                var ring = new List<string>();
                string at = move.name;
                for (; !ring.Contains(at); at = always[at][0]) ring.Add(at);
                ring.RemoveRange(0, ring.IndexOf(at));
                ring.Add(at);
                problems.Add($"After '{at}' it may never do anything else: always {string.Join(", then ", ring.ConvertAll(m => $"'{m}'"))}. Give one of the situations that follow them a Chance below 100, or an attack.");
                return;
            }
        }

        static bool CoolsDown(Move move) => move.cooldown > 0f && move.whileCooling <= 0f;

        // What can follow a move that is no attack, when something always does; null when it may go back to the usual situations.
        List<string> AlwaysAfter(Move move)
        {
            var next = new List<string>();
            foreach (var situation in AllSituations)
            {
                if (situation.when != SituationTrigger.AfterMove || !situation.afterMoves.Contains(move.name)) continue;
                foreach (var band in situation.bands) foreach (var choice in band.choices) if (choice.weight > 0f) next.Add(choice.move);
                if (situation.chance >= 100f && situation.cooldown <= 0f && situation.sides == TargetSides.Anywhere && situation.conditions.Count == 0) return next.Count > 0 ? next : null;
            }
            return null;
        }
        #endregion
    }
}

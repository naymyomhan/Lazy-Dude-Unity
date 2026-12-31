using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LazyDude.AI.EditorTools
{
    /// <summary>
    /// What a moveset chooses for a target at a place, and how often: the first situation that fits there decides, as in the
    /// game. Conditions cannot be asked without a game, so only one situation that has some counts, the one that is asked about;
    /// beside it those that always hold. That a move cools down or cannot be done at that moment is not in it.
    /// </summary>
    sealed class MovesetOdds
    {
        /// <summary>A move, and per cent of the times that it is chosen.</summary>
        public readonly struct Share
        {
            public readonly Move move;
            public readonly float percent;
            public Share(Move move, float percent) => (this.move, this.percent) = (move, percent);
        }

        /// <summary>The quarters around it, to the right.</summary>
        public static IReadOnlyList<TargetSides> Sides => Quarters;
        static readonly TargetSides[] Quarters = { TargetSides.Front, TargetSides.Right, TargetSides.Behind, TargetSides.Left };

        MovesetOdds(Situation situation, int band, IReadOnlyList<Share> shares) => (Situation, Band, Shares) = (situation, band, shares);

        /// <summary>The situation that decides, and which of its stretches of distance.</summary>
        public Situation Situation { get; }
        /// <inheritdoc cref="Situation"/>
        public int Band { get; }
        /// <summary>What it chooses from, the most frequent one first.</summary>
        public IReadOnlyList<Share> Shares { get; }

        /// <summary>Per cent of the times that one of these is chosen.</summary>
        public float Of(System.Func<Move, bool> which) => Shares.Where(s => which(s.move)).Sum(s => s.percent);

        /// <summary>It holds whatever happens: asked for the next move, without conditions.</summary>
        public static bool IsUsual(Situation situation) => situation.when == SituationTrigger.NextMove && situation.conditions.Count == 0;

        /// <summary>The quarter in which the target is, for degrees off the front, to the right.</summary>
        public static TargetSides SideOf(float degrees) => Quarters[Mathf.RoundToInt(Mathf.Repeat(degrees, 360f) / 90f) % 4];

        /// <param name="asked">The situation that is asked about: it holds. Null: nothing special happens.</param>
        /// <param name="gap">Metres between the two bodies.</param>
        /// <param name="side">One quarter.</param>
        /// <returns>Null when nothing can be chosen there.</returns>
        public static MovesetOdds At(Moveset set, Situation asked, float gap, TargetSides side)
        {
            // What answers to something or follows a move goes before the usual ones.
            if (asked != null && asked.when != SituationTrigger.NextMove && In(set, asked, gap, side) is { } first) return first;
            foreach (var situation in set.AllSituations)
                if ((situation == asked || IsUsual(situation)) && situation.when == SituationTrigger.NextMove && In(set, situation, gap, side) is { } found) return found;
            return null;
        }

        static MovesetOdds In(Moveset set, Situation situation, float gap, TargetSides side)
        {
            int band = (situation.sides & side) == 0 ? -1 : situation.BandAt(gap);
            return band < 0 ? null : Of(set, situation, band);
        }

        /// <summary>The situation to ask about, so that a move can be seen: the one that is asked about, none, or the first one that chooses it.</summary>
        public static Situation AskFor(Moveset set, Situation asked, Move move)
        {
            bool Chosen(Situation about) => Sides.Any(side => Edges(set, about, side).Prepend(0f).Any(gap => At(set, about, gap, side)?.Shares.Any(s => s.move == move) == true));
            if (move == null || Chosen(asked)) return asked;
            return Chosen(null) ? null : set.AllSituations.FirstOrDefault(s => !IsUsual(s) && Chosen(s));
        }

        /// <summary>What is chosen in a stretch of distance; null when nothing can be.</summary>
        public static MovesetOdds Of(Moveset set, Situation situation, int band)
        {
            var known = situation.bands[band].choices.Where(c => c.weight > 0f).Select(c => (move: set.FindMove(c.move), c.weight)).Where(c => c.move?.does != null).ToList();
            float total = known.Sum(c => c.weight);
            return total <= 0f ? null : new MovesetOdds(situation, band, known.Select(c => new Share(c.move, c.weight / total * 100f)).OrderByDescending(s => s.percent).ToList());
        }

        /// <summary>The distances at which something else may be chosen on a side, from near to far, with the place that decides it.</summary>
        public static List<float> Edges(Moveset set, Situation asked, TargetSides side)
        {
            var all = set.AllSituations.Where(s => (s == asked || IsUsual(s)) && (s.sides & side) != 0).SelectMany(s => Enumerable.Range(0, s.bands.Count).Select(s.EndOf).Prepend(s.from))
                .Where(e => e > 0f && !float.IsPositiveInfinity(e)).Distinct().OrderBy(e => e).ToList();
            // An edge of a situation that does not decide there is none.
            return all.Where(e => At(set, asked, e - 0.001f, side) is var near && At(set, asked, e, side) is var far && (near?.Situation != far?.Situation || near?.Band != far?.Band)).ToList();
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using LazyDude.EditorTools;
using UnityEditor;

namespace LazyDude.AI.EditorTools
{
    /// <summary>What the moves and the situations of a moveset are made of, by their labels. Every file is read once, so make a new one after a change.</summary>
    sealed class MoveParts
    {
        readonly PartReader reader = new PartReader(PartLabels.All.SelectMany(a => a.labels));
        readonly Dictionary<Move, List<PartFind>> moves = new Dictionary<Move, List<PartFind>>();
        readonly Dictionary<Situation, List<PartLabel>> situations = new Dictionary<Situation, List<PartLabel>>();

        public MoveParts(Moveset set)
        {
            foreach (var one in set.KnownSituations) situations[one] = reader.In(one).Select(f => f.Label).Distinct().OrderBy(l => l.number, System.StringComparer.Ordinal).ToList();
            // What every one has, such as distances, tells nothing about this one.
            var common = situations.Values.Aggregate((IEnumerable<PartLabel>)null, (all, some) => all == null ? some : all.Intersect(some))?.ToHashSet();
            if (situations.Count > 1) foreach (var some in situations.Values) some.RemoveAll(common.Contains);
        }

        /// <summary>The label of a move itself; null for one without.</summary>
        public static PartLabel Main(Move move) => PartLabels.Of(move.does?.GetType());

        /// <summary>What a move is made of besides, of the same sort as the move itself: how its attack hits, for example.</summary>
        public IReadOnlyList<PartFind> Of(Move move)
        {
            if (moves.TryGetValue(move, out var found)) return found;
            var main = Main(move);
            return moves[move] = main == null ? new List<PartFind>()
                : reader.Below(move).Where(f => f.Asset && f.Label != main && f.Label.Letters == main.Letters).GroupBy(f => f.Label).Select(g => g.First()).OrderBy(f => f.Label.number, System.StringComparer.Ordinal).ToList();
        }

        /// <summary>When a situation holds, as far as that has a label and is not the same for all.</summary>
        public IReadOnlyList<PartLabel> Of(Situation situation) => situations.TryGetValue(situation, out var found) ? found : new List<PartLabel>();
    }
}

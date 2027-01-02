using System.Collections.Generic;
using System.Linq;
using LazyDude.Animation;
using LazyDude.EditorTools;
using Object = UnityEngine.Object;

namespace LazyDude.AI.EditorTools
{
    /// <summary>Of a moveset the situations that are asked count, the moves that they choose, with which a fight or a phase begins, and the later phases, its own and inherited ones.</summary>
    sealed class MovesetParts : PartSource
    {
        internal override bool Knows(Object asset) => asset is Moveset;

        internal override IEnumerable<object> Used(Object asset)
        {
            var set = (Moveset)asset;
            var chosen = set.AllSituations.SelectMany(s => s.bands).SelectMany(b => b.choices).Where(c => c.weight > 0f).Select(c => c.move).ToHashSet();
            if (set.Phases.Count > 0 || set.WithPhases.phases.Count == 0) chosen.Add(set.Opening);
            return set.AllSituations.Concat<object>(set.AllMoves.Where(m => chosen.Contains(m.name))).Concat(set.Phases).Concat(set.Phases.Select(p => p.moveset ? p.moveset.FindMove(p.beginsWith) : null).Where(m => m != null));
        }

        internal override bool Open(Object asset, string place) { MovesetWindow.Open((Moveset)asset).Select(place); return true; }
    }

    /// <summary>Of the montage of an attack only the sections that it plays count; other attacks play the others.</summary>
    sealed class PlayedParts : PartSource
    {
        internal override bool Knows(Object asset) => AttackKind.Of(asset) != null;

        internal override IEnumerable<object> Used(Object asset)
        {
            var kind = AttackKind.Of(asset);
            yield return asset;
            if (kind.Start(asset) is { } start) foreach (var played in kind.Montage(asset).PlayedFrom(start)) yield return played.Section;
        }

        internal override bool LeadsTo(Object asset, Object to) => !(to is MontageAsset);

        internal override bool Open(Object asset, string place)
        {
            var kind = AttackKind.Of(asset);
            return place != "" && kind.Montage(asset) is { } montage && montage && montage.Section(place) != null && Of(montage).Open(montage, place);
        }
    }
}

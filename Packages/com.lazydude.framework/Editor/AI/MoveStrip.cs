using System;
using System.Collections.Generic;
using System.Linq;
using LazyDude.Animation;
using LazyDude.EditorTools;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.AI.EditorTools
{
    /// <summary>The phases of an attack as a small strip, all on one scale, so that one sees which is quick and which is slow.</summary>
    public static class MoveStrip
    {
        const float Width = 190f;

        /// <summary>A column that shows of each attack when it winds up, hits and is open. The longest one fills it.</summary>
        /// <param name="table">Of attacks.</param>
        /// <param name="entry">The prefab of the character that does them; null when nobody is known.</param>
        public static CatalogTable<T> Times<T>(this CatalogTable<T> table, GameObject entry = null) where T : AttackAsset
        {
            var films = new Lazy<Dictionary<T, MoveFilm>>(() => table.Rows.ToDictionary(a => a, a => Of(a, entry)));
            return table.Picture("Winds up, hits, open", a => films.Value[a] is { Phases: { Count: > 0 } phases } film ? string.Join(" ", phases.Select(p => $"{p.phase}{p.from:0.000}-{p.to:0.000}")) + " " + Longest(films.Value.Values).ToString("0.000") : films.Value[a].WhyNot,
                a => Strip(films.Value[a], Longest(films.Value.Values)), "Yellow: a blow is on its way. Red: it can hit. Green: it cannot do anything else yet, the time to strike back. All on one scale. It comes from the montage: change it with Clips….", Width);
        }

        internal static MoveFilm Of(AttackAsset attack, GameObject entry) => MoveFilm.Of(new AttackMove { attack = attack }, entry, MoveFilms.All);

        static float Longest(IEnumerable<MoveFilm> films) => films.Max(Ends);
        // What comes after it is free says nothing about the attack.
        static float Ends(MoveFilm film) => film.Phases.Count == 0 ? 0f : film.Phases.Where(p => p.phase != MovePhase.Free).Select(p => p.to).DefaultIfEmpty(film.Length).Max();

        static VisualElement Strip(MoveFilm film, float longest)
        {
            if (film.Phases.Count == 0 || !(longest > 0f)) return new Label("–");
            var strip = EditorUi.Box("move-strip");
            strip.tooltip = film.InWords();
            foreach (var (from, to, phase) in film.Phases.Where(p => p.phase != MovePhase.Free))
            {
                var piece = EditorUi.Box("move-strip__piece film__piece--" + phase.ToString().ToLowerInvariant());
                (piece.style.left, piece.style.width) = (Length.Percent(from / longest * 100f), Length.Percent((to - from) / longest * 100f));
                piece.pickingMode = PickingMode.Ignore;
                strip.Add(piece);
            }
            return strip;
        }
    }
}

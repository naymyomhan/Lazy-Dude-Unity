using System;
using System.Collections.Generic;
using System.Linq;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace LazyDude.AI.EditorTools
{
    /// <summary>What attacks add to a table in the Data Catalog.</summary>
    public static class AttackCatalog
    {
        /// <summary>
        /// Lets new attacks be made from clips, with a button below the table, and lets one be done at once while the game runs,
        /// with a button in its row.
        /// </summary>
        /// <param name="table">A table with the attacks of the entry.</param>
        /// <param name="kind">How they play their montage.</param>
        /// <param name="moveset">The moveset that uses them.</param>
        public static CatalogTable<T> New<T>(this CatalogTable<T> table, AttackKind<T> kind, Moveset moveset) where T : ScriptableObject
        {
            var orders = new OrderLine();
            table.With = moveset;
            table.Foot = now =>
            {
                var button = EditorUi.Button("New Attack…", "Makes one from a clip, like one of these.", () => AttackWindow.Open(new AttackPlan(kind, new CatalogGraph(now().Page.Catalogs), now().Page.Entry, now().Rows, (Moveset)now().With), kind, now().Page.Made));
                // Files are not made while the game runs.
                button.schedule.Execute(() => button.SetEnabled(!EditorApplication.isPlayingOrWillChangePlaymode)).Every(200);
                return EditorUi.Box("catalog__foot", button, orders);
            };
            table.Live = ("Do It Now", "The nearest one of this kind to its target does it as soon as it can, whatever its share, its cooldown and the situation say.", (now, attack, button) =>
            {
                var set = (Moveset)now.With;
                var moves = MovesetEdit.Uses<T>(set).TryGetValue(attack, out var some) ? some : new List<string>();
                if (moves.Count == 1) orders.Give(set, moves[0]);
                else EditorUi.DropDown(button, moves.Select(m => (m, false, (Action)(() => orders.Give(set, m)))).DefaultIfEmpty(("No move uses it", false, null)).ToArray());
            });
            return table;
        }
    }

    /// <summary>Gives the order to do a move, and says what becomes of it.</summary>
    sealed class OrderLine : Label
    {
        const double Stays = 4.0;   // seconds that the end of it can be read
        StateTreeRunner runner;
        string move;
        double until;

        public OrderLine()
        {
            AddToClassList("tool__hint");
            schedule.Execute(Follow).Every(100);
        }

        /// <summary>The nearest one to its target that fights by a moveset; null when nobody does.</summary>
        internal static StateTreeRunner Nearest(Moveset set) => Object.FindObjectsByType<StateTreeRunner>()
            .Where(r => r.Instance?.Moves is { } moves && moves.Asset == set && r.Instance.Agent is IFighter { Target: { } target } && target)
            .OrderBy(r => ((IFighter)r.Instance.Agent).TargetGap).FirstOrDefault();

        public void Give(Moveset set, string which)
        {
            (runner, move) = (Nearest(set), which);
            if (!runner) { End("None of them is in the scene and has a target."); return; }
            runner.Instance.Moves.Order(move);
            Follow();
        }

        void End(string said) => (text, move, until) = (said, null, EditorApplication.timeSinceStartup + Stays);

        void Follow()
        {
            if (move == null)
            {
                if (text != "" && EditorApplication.timeSinceStartup > until) text = "";
                return;
            }
            if (!runner || runner.Instance?.Moves is not { } moves) { End(""); return; }
            if (moves.Ordered != null) text = $"{runner.name}, {move}: {(moves.OrderWaitsFor == null ? "as soon as it is free" : "waits, " + moves.OrderWaitsFor)}";
            else End($"{runner.name}, {move}: {(moves.OrderWaitsFor == null ? "does it" : "gave up, " + moves.OrderWaitsFor)}");
        }
    }
}

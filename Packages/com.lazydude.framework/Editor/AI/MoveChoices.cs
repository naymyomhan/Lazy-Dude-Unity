using System;
using System.Collections.Generic;
using System.Linq;
using LazyDude.EditorTools;

namespace LazyDude.AI.EditorTools
{
    /// <summary>What a new move of a moveset can be, for a menu: below what it is for, and every other task last.</summary>
    static class MoveChoices
    {
        /// <summary>The headings, in their order.</summary>
        public static readonly string[] Groups = { "Attacks", "Footwork", "Defence", "Other Moves" };

        /// <summary>The heading for a kind of move.</summary>
        public static string GroupOf(MoveKind kind) => kind switch
        {
            MoveKind.Attack => Groups[0],
            MoveKind.Approach or MoveKind.Circle or MoveKind.Retreat => Groups[1],
            MoveKind.Defend => Groups[2],
            _ => Groups[3],
        };

        /// <summary>All of them.</summary>
        public static IEnumerable<PartChoice> All()
        {
            foreach (var choice in PartPicker.For(typeof(StateTask)))
            {
                choice.Group = Activator.CreateInstance(choice.Type) is IMoveTask move ? GroupOf(move.Kind) : "";
                yield return choice;
            }
        }

        /// <summary>In the order of the headings.</summary>
        public static IEnumerable<PartChoice> Sorted() => All().OrderBy(c => c.Group == "" ? Groups.Length : Array.IndexOf(Groups, c.Group));
    }
}

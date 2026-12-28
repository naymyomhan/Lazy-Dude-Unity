using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

namespace LazyDude.AI
{
    /// <summary>
    /// One way in which a combo may go on after a blow: how often it is taken, and what has to hold at that moment. Derive
    /// from it to say what follows. An attack of your own asks <see cref="IsOpen"/> of every branch when its next blow may
    /// start, and lets <see cref="Draw{T}"/> choose from the open ones, or stop.
    /// </summary>
    [Serializable] public class ComboBranch
    {
        /// <summary>Per cent of the times that it is taken while it is open.</summary>
        [Tooltip("Per cent of the times that it goes on like this. With several ways that are open: 50 and 30 stop in 20 per cent of the times; more than 100 together never stop.")]
        [Range(0f, 100f)] public float chance = 50f;
        /// <summary>Only while the target is at least this far away.</summary>
        [Tooltip("Only while the target is at least this far away.")]
        [Min(0f)] public float from;
        /// <summary>Only while the target is this close.</summary>
        [Tooltip("Only while the target is this close.")]
        [Min(0f)] public float range = 2.5f;
        /// <summary>Only while the target is on one of these sides.</summary>
        [Tooltip("Only while the target is on one of these sides, each a quarter of the circle. Without Behind, whoever gets into its back is safe.")]
        public TargetSides sides = TargetSides.Anywhere;
        /// <summary>What else has to hold, for example that the guard of the target is broken.</summary>
        [SerializeReference, SubclassPicker] public List<StateCondition> conditions = new List<StateCondition>();

        /// <summary>Before the first question; from OnBound of the task that has the branches.</summary>
        public void Bind(StateTreePart owner) { foreach (var condition in conditions) condition?.Bind(owner.Tree, owner.State); }

        /// <summary>It may be taken now.</summary>
        /// <param name="gap">How far away the target is, measured as in <see cref="IFighter.TargetGap"/>.</param>
        /// <param name="side">Where it is, one side; see <see cref="MovesetInstance.SideOfTarget"/>.</param>
        public bool IsOpen(float gap, TargetSides side)
            => chance > 0f && gap >= from && gap <= range && (sides & side) != 0 && conditions.TrueForAll(c => c == null || c.Holds);

        /// <summary>Chooses one of the branches that are open; null: the combo stops.</summary>
        public static T Draw<T>(IReadOnlyList<T> open) where T : ComboBranch
        {
            float roll = Random.value * Mathf.Max(100f, open.Sum(b => b.chance));
            foreach (var branch in open) if ((roll -= branch.chance) < 0f) return branch;
            return null;
        }

        /// <summary>In a few words, for example "50 %, 0 to 2.5 m, front".</summary>
        public string Describe()
            => $"{chance:0.#} %, {from:0.#} to {range:0.#} m" + (sides == TargetSides.Anywhere ? "" : ", " + sides.ToString().ToLowerInvariant())
               + string.Concat(conditions.Where(c => c != null).Select(c => ", " + c.Text));

        /// <summary>Adds one sentence per setting that makes no sense.</summary>
        public virtual void Validate(List<string> problems)
        {
            if (from >= range) problems.Add($"It goes on from {from:0.##} m to {range:0.##} m, so never. The second has to be larger.");
            if (sides == 0) problems.Add("It goes on on no side of the target, so never. Choose one.");
            foreach (var condition in conditions) condition?.Validate(problems);
        }
    }
}

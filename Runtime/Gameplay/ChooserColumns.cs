using System;
using System.Globalization;
using LazyDude.Tags;
using UnityEngine;

namespace LazyDude.Gameplay
{
    /// <summary>
    /// One question that a <see cref="ChooserTable"/> asks of every row. Derive from <see cref="ChooserColumn{T}"/> to
    /// add a kind of your own; mark it [Serializable] and it appears in the table's menu.
    /// </summary>
    [Serializable] public abstract class ChooserColumn
    {
        /// <summary>Name of the value it asks for, as the code sets it.</summary>
        [Tooltip("Name of the value, as the game's code sets it.")]
        public string input = "";

        /// <summary>Whether it needs <see cref="input"/>.</summary>
        public virtual bool UsesInput => true;
        /// <summary>False when the row does not fit.</summary>
        public virtual bool Passes(int row, ChooserInputs inputs) => true;
        /// <summary>How badly the row fits; of the rows that pass, the best one wins.</summary>
        public virtual float Distance(int row, ChooserInputs inputs) => 0f;
        /// <summary>How often the row is taken, among equally good ones; null when the column does not decide that.</summary>
        public virtual float? Weight(int row) => null;
        /// <summary>The cell as text.</summary>
        public abstract string Describe(int row);
        /// <summary>Gives it a cell for each row.</summary>
        internal abstract void Resize(int rows);

        /// <summary>A number as text.</summary>
        protected static string Text(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);
    }

    /// <summary>A column with one cell per row.</summary>
    [Serializable] public abstract class ChooserColumn<T> : ChooserColumn where T : new()
    {
        /// <summary>One per row.</summary>
        public T[] cells = Array.Empty<T>();

        internal override void Resize(int rows)
        {
            int before = cells.Length;
            if (before == rows) return;
            Array.Resize(ref cells, rows);
            for (int i = before; i < rows; i++) cells[i] = new T();
        }
    }

    /// <summary>The value lies in a range.</summary>
    [Serializable] public class NumberColumn : ChooserColumn<NumberColumn.Cell>
    {
        /// <summary>How the value is compared.</summary>
        public enum Test
        {
            /// <summary>Every value fits.</summary>
            Any,
            /// <summary>Smaller than Max.</summary>
            Below,
            /// <summary>At least Min.</summary>
            From,
            /// <summary>At least Min and smaller than Max.</summary>
            Between,
        }

        /// <summary>The range of a row.</summary>
        [Serializable] public class Cell
        {
            /// <summary>How the value is compared.</summary>
            public Test test;
            /// <summary>Smallest value that fits.</summary>
            public float min;
            /// <summary>First value that is too large.</summary>
            public float max = 1f;
        }

        /// <inheritdoc/>
        public override bool Passes(int row, ChooserInputs inputs)
        {
            var cell = cells[row];
            if (cell.test == Test.Any) return true;
            float value = inputs.Get(input);
            return (cell.test == Test.Below || value >= cell.min) && (cell.test == Test.From || value < cell.max);
        }

        /// <inheritdoc/>
        public override string Describe(int row)
        {
            var cell = cells[row];
            return cell.test == Test.Any ? "any" : cell.test == Test.Below ? "< " + Text(cell.max) : cell.test == Test.From ? "≥ " + Text(cell.min) : $"{Text(cell.min)} to {Text(cell.max)}";
        }
    }

    /// <summary>The value is a direction in degrees: 0 is ahead, 90 right, -90 left, 180 behind.</summary>
    [Serializable] public class DirectionColumn : ChooserColumn<DirectionColumn.Cell>
    {
        /// <summary>The slice of a row, clockwise. It may go through 180.</summary>
        [Serializable] public class Cell
        {
            /// <summary>Every direction fits.</summary>
            public bool any;
            /// <summary>Where the slice begins.</summary>
            public float from = -45f;
            /// <summary>Where it ends; this direction belongs to the next slice.</summary>
            public float to = 45f;
        }

        /// <inheritdoc/>
        public override bool Passes(int row, ChooserInputs inputs)
        {
            var cell = cells[row];
            return cell.any || Mathf.Repeat(inputs.Get(input) - cell.from, 360f) < Mathf.Repeat(cell.to - cell.from, 360f);
        }

        /// <inheritdoc/>
        public override string Describe(int row) => cells[row].any ? "any" : $"{Text(cells[row].from)}° to {Text(cells[row].to)}°";
    }

    /// <summary>The value is set or not.</summary>
    [Serializable] public class YesNoColumn : ChooserColumn<YesNoColumn.Cell>
    {
        /// <summary>What a row asks for.</summary>
        public enum Answer
        {
            /// <summary>Does not matter.</summary>
            Any,
            /// <summary>It has to be so.</summary>
            Yes,
            /// <summary>It may not be so.</summary>
            No,
        }

        /// <summary>What a row asks for.</summary>
        [Serializable] public class Cell
        {
            /// <summary>What it has to be.</summary>
            public Answer answer;
        }

        /// <inheritdoc/>
        public override bool Passes(int row, ChooserInputs inputs) => cells[row].answer == Answer.Any || inputs.Get(input) != 0f == (cells[row].answer == Answer.Yes);
        /// <inheritdoc/>
        public override string Describe(int row) => cells[row].answer.ToString().ToLowerInvariant();
    }

    /// <summary>The character has these tags.</summary>
    [Serializable] public class TagsColumn : ChooserColumn<GameplayTagQuery>
    {
        /// <inheritdoc/>
        public override bool UsesInput => false;

        /// <inheritdoc/>
        public override bool Passes(int row, ChooserInputs inputs)
        {
            if (cells[row].IsEmpty) return true;
            if (inputs.Tags != null) return cells[row].Matches(inputs.Tags);
            Debug.LogError("A chooser asks for tags, but its inputs have no Tags.");
            return false;
        }

        /// <inheritdoc/>
        public override string Describe(int row) => cells[row].IsEmpty ? "any" : cells[row].ToString();
    }

    /// <summary>The row whose number is closest to the value wins, for example the stop clip that fits the speed best.</summary>
    [Serializable] public class NearestColumn : ChooserColumn<NearestColumn.Cell>
    {
        /// <summary>The number of a row.</summary>
        [Serializable] public class Cell
        {
            /// <summary>The number.</summary>
            public float value;
        }

        /// <inheritdoc/>
        public override float Distance(int row, ChooserInputs inputs) => Mathf.Abs(inputs.Get(input) - cells[row].value);
        /// <inheritdoc/>
        public override string Describe(int row) => "near " + Text(cells[row].value);
    }

    /// <summary>Of the rows that fit equally well, one is taken at random; twice the weight is taken twice as often.</summary>
    [Serializable] public class RandomColumn : ChooserColumn<RandomColumn.Cell>
    {
        /// <summary>The weight of a row.</summary>
        [Serializable] public class Cell
        {
            /// <summary>How often it is taken compared with the others.</summary>
            [Min(0f)] public float weight = 1f;
        }

        /// <inheritdoc/>
        public override bool UsesInput => false;
        /// <inheritdoc/>
        public override float? Weight(int row) => cells[row].weight;
        /// <inheritdoc/>
        public override string Describe(int row) => "weight " + Text(cells[row].weight);
    }
}

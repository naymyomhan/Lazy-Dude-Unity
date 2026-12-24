using System;
using System.Collections.Generic;
using LazyDude.Tags;
using UnityEngine;

namespace LazyDude.Gameplay
{
    /// <summary>The values a <see cref="ChooserTable"/> asks for. Keep one per character and set the values anew.</summary>
    public class ChooserInputs
    {
        readonly Dictionary<string, float> values = new Dictionary<string, float>();
        internal readonly Dictionary<ChooserTable, int> lastRow = new Dictionary<ChooserTable, int>();

        /// <summary>The tags that tag columns ask about.</summary>
        public IGameplayTagged Tags { get; set; }

        /// <summary>Sets a number or a direction.</summary>
        public ChooserInputs Set(string name, float value) { values[name] = value; return this; }
        /// <summary>Sets a yes or no.</summary>
        public ChooserInputs Set(string name, bool value) => Set(name, value ? 1f : 0f);

        /// <summary>A value; a missing one is reported and counts as 0.</summary>
        public float Get(string name)
        {
            if (values.TryGetValue(name, out float value)) return value;
            Debug.LogError($"A chooser asks for '{name}', which the code did not set.");
            return 0f;
        }
    }

    /// <summary>What a table chose.</summary>
    public readonly struct ChooserResult
    {
        /// <summary>The asset of the row; may be null when the row only has a name.</summary>
        public readonly UnityEngine.Object Asset;
        /// <summary>The name of the row, for example a section of the montage.</summary>
        public readonly string Name;
        /// <summary>A row was found.</summary>
        public readonly bool Found;
        internal ChooserResult(ChooserTable.Row row) => (Asset, Name, Found) = (row.result, row.name, true);
    }

    /// <summary>
    /// Picks an asset by conditions: a montage by the side of the hit, a clip by speed, a sound by tags. The first row
    /// that fits every column wins, so put special cases above general ones; Nearest and Random columns refine that.
    /// The result of a row may be another table.
    /// </summary>
    [CreateAssetMenu(menuName = "LazyDude/Chooser")]
    public class ChooserTable : ScriptableObject, IValidated
    {
        const int MaxDepth = 8;

        /// <summary>What is chosen.</summary>
        [Serializable] public class Row
        {
            /// <summary>The asset, or another table.</summary>
            public UnityEngine.Object result;
            /// <summary>A name that goes with it, for example a section of the montage.</summary>
            public string name = "";
        }

        /// <summary>The conditions.</summary>
        [SerializeReference] public List<ChooserColumn> columns = new List<ChooserColumn>();
        /// <summary>The results.</summary>
        public List<Row> rows = new List<Row>();

        /// <summary>Row of the last choice, for the editor; -1 when none fitted.</summary>
        public int LastRow { get; private set; } = -1;
        /// <summary>Counts the choices, for the editor.</summary>
        public int Choices { get; private set; }

        /// <summary>The asset of the row that fits; null when there is none or it is of another type.</summary>
        public T Choose<T>(ChooserInputs inputs) where T : UnityEngine.Object => Choose(inputs).Asset as T;

        /// <summary>Chooses a row and, when its result is a table, goes on there.</summary>
        public ChooserResult Choose(ChooserInputs inputs)
        {
            var table = this;
            for (int depth = 0; depth < MaxDepth; depth++)
            {
                int row = table.ChooseRow(inputs);
                if (row < 0) return default;
                var result = new ChooserResult(table.rows[row]);
                if (!(result.Asset is ChooserTable next)) return result;
                table = next;
            }
            Debug.LogError($"The choosers below '{name}' lead to each other in a circle.", this);
            return default;
        }

        /// <summary>The row that fits; -1 when none does.</summary>
        public int ChooseRow(ChooserInputs inputs)
        {
            Fit();
            int best = -1;
            float bestDistance = float.PositiveInfinity, total = 0f;
            if (!inputs.lastRow.TryGetValue(this, out int last)) last = -1;
            bool lastFits = false;
            float lastWeight = 0f;
            for (int row = 0; row < rows.Count; row++)
            {
                if (!Judge(row, inputs, out float distance, out float? weight) || distance > bestDistance) continue;
                if (distance < bestDistance) { (best, bestDistance, total, lastFits) = (-1, distance, 0f, false); }
                if (weight is not { } share) { if (best < 0) best = row; continue; }
                if (share <= 0f) continue;
                // The same row twice in a row is noticed, so the last one only counts when nothing else fits.
                if (row == last) { (lastFits, lastWeight) = (true, share); continue; }
                total += share;
                if (best < 0 || UnityEngine.Random.value * total < share) best = row;
            }
            if (best < 0 && lastFits && lastWeight > 0f) best = last;
            inputs.lastRow[this] = best;
            LastRow = best;
            Choices++;
            return best;
        }

        bool Judge(int row, ChooserInputs inputs, out float distance, out float? weight)
        {
            (distance, weight) = (0f, null);
            foreach (var column in columns)
            {
                if (column == null) continue;
                if (!column.Passes(row, inputs)) return false;
                distance += column.Distance(row, inputs);
                if (column.Weight(row) is { } share) weight = (weight ?? 1f) * share;
            }
            return true;
        }

        /// <summary>Gives every column a cell for each row.</summary>
        public void Fit() { foreach (var column in columns) column?.Resize(rows.Count); }
        void OnValidate() => Fit();

        /// <inheritdoc/>
        public void Validate(List<string> problems)
        {
            Fit();
            for (int i = 0; i < columns.Count; i++)
            {
                if (columns[i] == null) problems.Add($"Condition {i + 1} has lost its class. Remove it.");
                else if (columns[i].UsesInput && columns[i].input == "") problems.Add($"Condition {i + 1}: write the name of the value it asks for.");
            }
            for (int i = 0; i < rows.Count; i++) if (!rows[i].result && rows[i].name == "") problems.Add($"Row {i + 1} has no result.");
            // Nothing can come after a row that always fits, unless the best or a random one is taken.
            if (columns.Exists(c => c is NearestColumn || c is RandomColumn)) return;
            int always = -1;
            for (int i = 0; i < rows.Count && always < 0; i++) if (columns.TrueForAll(c => c != null && c.Describe(i) == "any")) always = i;
            if (always >= 0 && always < rows.Count - 1) problems.Add($"Row {always + 1} fits always, so the rows below it are never chosen. Move it to the end.");
        }
    }
}

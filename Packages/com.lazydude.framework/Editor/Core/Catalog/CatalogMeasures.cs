using System.Collections.Generic;

namespace LazyDude.EditorTools
{
    /// <summary>The few numbers that say at first sight what an entry of the Data Catalog is like. A bar is full for the entry with the most.</summary>
    public sealed class CatalogMeasures
    {
        readonly List<(string name, float value, string text, string tooltip)> bars = new List<(string, float, string, string)>();
        internal IReadOnlyList<(string name, float value, string text, string tooltip)> Bars => bars;

        /// <summary>Adds a bar. Every entry gives the same ones, in the same order.</summary>
        /// <param name="name">In front of it.</param>
        /// <param name="value">How long it is, 0 or more.</param>
        /// <param name="unit">Behind the number, such as " m".</param>
        /// <param name="tooltip">Where the number comes from.</param>
        public void Bar(string name, float value, string unit = "", string tooltip = "") => bars.Add((name, value, value.ToString("0.##") + unit, tooltip));
    }
}

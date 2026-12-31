using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace LazyDude.EditorTools
{
    /// <summary>A picture of an entry with its <see cref="CatalogMeasures"/>, and another one beside it to compare. On the page of all it shows all.</summary>
    sealed class GlanceCard : CatalogCard
    {
        const int Tries = 60;   // Unity draws the pictures of assets when it has time

        readonly DataCatalog catalog;
        readonly IReadOnlyList<Object> entries;
        readonly bool all;
        readonly Object with;
        readonly Action<Object> show, compare;
        readonly List<(Object entry, string name, VisualElement fill, Label number)> bars = new List<(Object, string, VisualElement, Label)>();

        /// <param name="entries">One, or all of them.</param>
        /// <param name="with">The one to compare it with; null for none.</param>
        /// <param name="show">Shows the page of one.</param>
        /// <param name="compare">Chooses the one to compare with.</param>
        public GlanceCard(DataCatalog catalog, IReadOnlyList<Object> entries, bool all, Object with, Action<Object> show, Action<Object> compare) : base("At a Glance")
            => (this.catalog, this.entries, this.all, this.with, this.show, this.compare) = (catalog, entries, all, with, show, compare);

        /// <summary>The bars of all entries of a list, and how much each is for the one that has the most.</summary>
        internal static (Dictionary<Object, CatalogMeasures> of, Dictionary<string, float> most) Measure(DataCatalog catalog)
        {
            var of = catalog.Entries().ToDictionary(e => e, catalog.MeasureOf);
            return (of, of.Values.SelectMany(m => m.Bars).GroupBy(b => b.name).ToDictionary(g => g.Key, g => g.Max(b => b.value)));
        }

        /// <inheritdoc/>
        public override VisualElement Build()
        {
            bars.Clear();
            var content = EditorUi.Box("glance");
            var (of, most) = Measure(catalog);
            foreach (var entry in all ? entries : with ? new[] { entries[0], with } : new[] { entries[0] })
                if (of.TryGetValue(entry, out var measures)) content.Add(One(entry, measures));
            if (!all)
            {
                Button choose = null;
                choose = EditorUi.Button(with ? "Another…" : "Compare With…", "Shows another one beside it.", () => EditorUi.DropDown(choose, of.Keys.Where(e => e != entries[0]).Select(e => (catalog.Name(e), e == with, (Action)(() => compare(e)))).ToArray()));
                content.Add(EditorUi.Box("glance__side", of.Count > 1 ? choose : null, with ? EditorUi.Button("Alone", "Takes the other one away.", () => compare(null)) : null));
            }
            Write(of, most);
            return content;
        }

        VisualElement One(Object entry, CatalogMeasures measures)
        {
            var picture = new Image { scaleMode = ScaleMode.ScaleToFit };
            picture.AddToClassList("glance__picture");
            Draw(picture, entry is Component part ? part.gameObject : entry);
            var rows = EditorUi.Box("glance__rows");
            if (all || entry == with)
            {
                var name = EditorUi.Button(catalog.Name(entry), "Shows its page.", () => show(entry));
                name.AddToClassList("glance__name");
                rows.Add(name);
            }
            else rows.Add(EditorUi.Text(catalog.Name(entry), "glance__name glance__name--this"));
            foreach (var (name, _, _, tooltip) in measures.Bars)
            {
                var fill = EditorUi.Box("glance__fill");
                var number = EditorUi.Text("", "glance__number");
                var row = EditorUi.Box("glance__row", EditorUi.Text(name, "glance__label"), EditorUi.Box("glance__bar", fill), number);
                row.tooltip = tooltip;
                rows.Add(row);
                bars.Add((entry, name, fill, number));
            }
            return EditorUi.Box("glance__one", picture, rows);
        }

        static void Draw(Image picture, Object of)
        {
            picture.image = AssetPreview.GetMiniThumbnail(of);
            int tries = 0;
            bool Done()
            {
                if (!of || AssetPreview.GetAssetPreview(of) is not { } drawn) return ++tries > Tries;
                picture.image = drawn;
                return true;
            }
            if (!Done()) picture.schedule.Execute(() => { }).Every(250).Until(Done);
        }

        /// <summary>Takes over values that were changed.</summary>
        public void Follow() { if (bars.Count > 0) { var (of, most) = Measure(catalog); Write(of, most); } }

        void Write(Dictionary<Object, CatalogMeasures> of, Dictionary<string, float> most)
        {
            foreach (var (entry, name, fill, number) in bars)
            {
                if (!of.TryGetValue(entry, out var measures)) continue;
                var bar = measures.Bars.FirstOrDefault(b => b.name == name);
                fill.style.width = Length.Percent(most.TryGetValue(name, out float top) && top > 0f ? Mathf.Clamp01(bar.value / top) * 100f : 0f);
                number.text = bar.text;
            }
        }
    }
}

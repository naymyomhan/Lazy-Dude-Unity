using System.Collections.Generic;
using System.Linq;
using LazyDude.EditorTools;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.AI.EditorTools
{
    /// <summary>What a moveset adds to a page of the Data Catalog.</summary>
    public static class MovesetCatalog
    {
        /// <summary>
        /// A card with the situations of a moveset: each can be switched on and off, and shows what is done in it at which
        /// distance and how often. A click opens it in the Moveset window.
        /// </summary>
        public static void Moveset(this CatalogPage page, string title, Moveset moveset) => page.Add(new MovesetCard(title, moveset));
    }

    /// <summary>The situations of a moveset as a card in the Data Catalog.</summary>
    sealed class MovesetCard : CatalogCard
    {
        readonly Moveset set;
        readonly VisualElement rows = new VisualElement();

        public MovesetCard(string title, Moveset set) : base(title) => this.set = set;

        /// <inheritdoc/>
        public override IEnumerable<Object> Assets { get { if (set) yield return set; } }

        /// <inheritdoc/>
        public override VisualElement Build()
        {
            if (!set) return EditorUi.Hint("It has no moveset.");
            Fill();
            return EditorUi.Box("moveset__card", rows, EditorUi.Button("Open the Moveset Window", "To change moves, distances, shares and conditions.", () => MovesetWindow.Open(set)).Also(b => b.AddToClassList("cards__add")));
        }

        /// <inheritdoc/>
        public override void Refresh(CatalogCard now) => Fill();

        void Fill()
        {
            rows.Clear();
            foreach (var group in new[] { SituationTrigger.Event, SituationTrigger.AfterAttack, SituationTrigger.NextMove })
            {
                var some = set.KnownSituations.Where(s => s.when == group).ToList();
                if (some.Count == 0) continue;
                rows.Add(EditorUi.Text(MovesetText.Group(group), "ruler__group"));
                foreach (var situation in some) rows.Add(Row(situation));
            }
        }

        VisualElement Row(Situation situation)
        {
            bool own = set.situations.Contains(situation), off = set.IsOff(situation.name);
            var name = EditorUi.Box("moveset__card-name", new Label(situation.name));
            string when = MovesetText.When(situation);
            if (when != "") name.Add(EditorUi.Text(when, "ruler__when"));
            var does = EditorUi.Box("moveset__card-does");
            for (int i = 0; i < situation.bands.Count; i++) does.Add(EditorUi.Box("moveset__card-band", EditorUi.Text(MovesetText.Distance(situation, i), "moveset__card-distance"), new Label(MovesetText.Shares(situation.bands[i]))));
            var row = EditorUi.Box("moveset__card-row", MovesetText.Switch(off, on => { MovesetEdit.Switch(set, situation.name, on); Fill(); }), name, does);
            row.EnableInClassList("moveset__card-row--inherited", !own);
            row.EnableInClassList("moveset__card-row--off", off);
            row.tooltip = (own ? "" : $"Comes from {MovesetEdit.OwnerOf(set, situation)?.name}. ") + "Click to open it in the Moveset window.";
            foreach (var part in new[] { name, does }) part.RegisterCallback<ClickEvent>(_ => MovesetWindow.Open(set, situation.name));
            return row;
        }
    }
}

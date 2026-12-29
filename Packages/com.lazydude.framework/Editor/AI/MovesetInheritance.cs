using System.Collections.Generic;
using LazyDude.EditorTools;
using Object = UnityEngine.Object;

namespace LazyDude.AI.EditorTools
{
    /// <summary>Tells the Data Catalog what a moveset takes over from the one that it is based on.</summary>
    sealed class MovesetInheritance : CatalogInheritance<Moveset>
    {
        protected override Moveset BaseOf(Moveset set) => set.basedOn;
        protected override IEnumerable<Object> Takes(Moveset set) => MovesetEdit.Inherited(set);
        protected override void Own(Moveset set, Object asset) => MovesetEdit.OverrideWith(set, asset);
    }
}

using System;
using System.Collections.Generic;
using LazyDude.EditorTools;
using Object = UnityEngine.Object;

namespace LazyDude.Animation.EditorTools
{
    /// <summary>A montage opens in its window, at the section with the part.</summary>
    sealed class MontageParts : PartSource
    {
        internal override bool Knows(Object asset) => asset is MontageAsset;
        internal override IEnumerable<object> Used(Object asset) => new object[] { asset };

        internal override bool Open(Object asset, string place)
        {
            var montage = (MontageAsset)asset;
            MontageWindow.Open(montage).SelectSection(Math.Max(0, Array.FindIndex(montage.sections, s => s.name == place)));
            return true;
        }
    }
}

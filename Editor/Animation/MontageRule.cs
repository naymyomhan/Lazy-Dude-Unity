using System.Collections.Generic;
using System.Linq;
using LazyDude.EditorTools;
using UnityEngine;

namespace LazyDude.Animation.EditorTools
{
    /// <summary>What the Montage window warns about, for Data Validation.</summary>
    class MontageRule : ValidationRule
    {
        public override IEnumerable<string> Check(Object target) => target is MontageAsset montage ? MontageChecks.Problems(montage, MontageChecks.DatabaseOf(montage, null)) : Enumerable.Empty<string>();
    }
}

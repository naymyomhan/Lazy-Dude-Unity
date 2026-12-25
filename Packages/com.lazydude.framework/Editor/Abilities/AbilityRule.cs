using System.Collections.Generic;
using System.Linq;
using LazyDude.EditorTools;
using UnityEngine;

namespace LazyDude.Abilities.EditorTools
{
    /// <summary>What the Inspectors of effects and abilities warn about, for Data Validation.</summary>
    class AbilityRule : ValidationRule
    {
        public override IEnumerable<string> Check(Object target) => target is GameplayEffect effect ? EffectText.Problems(effect)
            : target is GameplayAbility ability ? EffectText.Problems(ability) : Enumerable.Empty<string>();
    }
}

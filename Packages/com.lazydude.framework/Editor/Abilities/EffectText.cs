using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LazyDude.Tags;
using UnityEditor;

namespace LazyDude.Abilities.EditorTools
{
    /// <summary>Says in plain words what an effect or an ability does, and what is wrong with its settings.</summary>
    public static class EffectText
    {
        static string Number(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);

        static string Describe(EffectMagnitude magnitude)
        {
            switch (magnitude.source)
            {
                case MagnitudeSource.LevelCurve: return "(by level)";
                case MagnitudeSource.Attribute:
                    string text = $"{Number(magnitude.coefficient)} × {(magnitude.owner == AttributeOwner.Source ? "source's" : "target's")} {AttributeDrawer.Name(magnitude.attribute)}";
                    return magnitude.offset == 0f ? $"({text})" : $"({text} {(magnitude.offset < 0f ? "−" : "+")} {Number(System.Math.Abs(magnitude.offset))})";
                case MagnitudeSource.SetByCaller: return magnitude.dataTag.IsValid ? $"[{magnitude.dataTag.ShortName}]" : "[?]";
                case MagnitudeSource.Calculation: return magnitude.calculation == null ? "(?)" : $"({ObjectNames.NicifyVariableName(magnitude.calculation.GetType().Name)})";
                default: return Number(magnitude.value);
            }
        }

        static string Describe(EffectModifier modifier)
        {
            string name = AttributeDrawer.Name(modifier.attribute);
            string amount = Describe(modifier.magnitude);
            bool adds = modifier.operation == ModifierOperation.Add || modifier.operation == ModifierOperation.AddFinal;
            if (adds && modifier.magnitude.source == MagnitudeSource.Attribute && modifier.magnitude.coefficient < 0f && modifier.magnitude.offset == 0f)
                return $"{name} − {Describe(new EffectMagnitude(modifier.magnitude.owner, modifier.magnitude.attribute, -modifier.magnitude.coefficient))}";
            switch (modifier.operation)
            {
                case ModifierOperation.Multiply:
                case ModifierOperation.MultiplyCompound: return $"{name} × {amount}";
                case ModifierOperation.Divide: return $"{name} ÷ {amount}";
                case ModifierOperation.Override: return $"{name} = {amount}";
                default: return amount.StartsWith("-") ? $"{name} − {amount.Substring(1)}" : $"{name} + {amount}";
            }
        }

        /// <summary>What an effect does, as one or two sentences.</summary>
        public static string Describe(GameplayEffect effect)
        {
            var parts = new List<string>();
            var changes = effect.modifiers.Select(Describe).ToList();
            if (effect.duration == EffectDuration.Instant || effect.IsPeriodic)
                changes.AddRange(effect.calculations.Where(c => c != null).Select(c => ObjectNames.NicifyVariableName(c.GetType().Name)));
            string change = string.Join(", ", changes);
            string time = effect.duration == EffectDuration.Instant ? "Once" : effect.duration == EffectDuration.Infinite ? "Until removed" : $"For {Describe(effect.seconds)} s";
            if (effect.IsPeriodic) time += $", every {Number(effect.period)} s";
            parts.Add(change == "" ? time + ": no attribute changes." : $"{time}: {change}.");
            if (effect.duration != EffectDuration.Instant)
            {
                if (!effect.grantedTags.IsEmpty) parts.Add($"Gives {effect.grantedTags}.");
                if (!effect.endTags.IsEmpty) parts.Add($"Ends when the target fulfils: {effect.endTags}.");
                if (effect.stacking != EffectStacking.None) parts.Add(effect.stackLimit > 0 ? $"Stacks up to {effect.stackLimit} times." : "Stacks without limit.");
                var abilities = effect.grantedAbilities.Where(a => a).Select(a => a.name).ToList();
                if (abilities.Count > 0) parts.Add($"Gives the ability {string.Join(", ", abilities)}.");
            }
            if (!effect.removeEffects.IsEmpty) parts.Add($"Removes {effect.removeEffects}.");
            return string.Join(" ", parts);
        }

        /// <summary>What is wrong with an effect.</summary>
        public static IEnumerable<string> Problems(GameplayEffect effect)
        {
            for (int i = 0; i < effect.modifiers.Length; i++)
            {
                var modifier = effect.modifiers[i];
                if (!modifier.attribute.IsValid) yield return $"Change {i + 1} has no attribute.";
                else if (!AttributeDrawer.Exists(modifier.attribute)) yield return $"Change {i + 1}: no attribute set has {modifier.attribute}.";
                foreach (string problem in Problems(modifier.magnitude, $"Change {i + 1}")) yield return problem;
                if (modifier.operation == ModifierOperation.Divide && modifier.magnitude.source == MagnitudeSource.Number && modifier.magnitude.value == 0f) yield return $"Change {i + 1} divides by 0 and is ignored.";
            }
            if (effect.duration == EffectDuration.HasDuration)
            {
                if (effect.seconds.source == MagnitudeSource.Number && effect.seconds.value <= 0f) yield return "The effect lasts 0 seconds, so it is never applied.";
                foreach (string problem in Problems(effect.seconds, "Seconds")) yield return problem;
            }
            if (effect.duration != EffectDuration.Instant && !effect.IsPeriodic && effect.calculations.Length > 0) yield return "Calculations only run in instant and periodic effects.";
            if (effect.duration == EffectDuration.Instant && !effect.grantedTags.IsEmpty) yield return "An instant effect is gone at once and gives no tags.";
            if (effect.calculations.Any(c => c == null)) yield return "Choose the class of every calculation.";
            if (effect.grantedTags.Any(tag => effect.ongoingTags.none.Any(tag.Matches))) yield return "The effect pauses because of a tag it gives itself.";
            if (effect.endTags.any.Concat(effect.endTags.all).Any(tag => effect.grantedTags.Any(given => given.Matches(tag)))) yield return "The effect may end at once because of a tag it gives itself.";
        }

        static IEnumerable<string> Problems(EffectMagnitude magnitude, string where)
        {
            if (magnitude.source == MagnitudeSource.SetByCaller && !magnitude.dataTag.IsValid) yield return $"{where}: choose the tag that the code sets the number with.";
            if (magnitude.source == MagnitudeSource.Attribute && !AttributeDrawer.Exists(magnitude.attribute)) yield return $"{where}: choose the attribute the number comes from.";
            if (magnitude.source == MagnitudeSource.Calculation && magnitude.calculation == null) yield return $"{where}: choose the calculation.";
        }

        /// <summary>What an ability asks for and does to others, as short sentences.</summary>
        public static string Describe(GameplayAbility ability)
        {
            var parts = new List<string>();
            if (!ability.triggers.IsEmpty) parts.Add($"Starts by itself with {ability.triggers}.");
            if (!ability.activationTags.IsEmpty) parts.Add($"Needs {string.Join(", or ", ability.alsoFrom.Where(q => !q.IsEmpty).Prepend(ability.activationTags))}.");
            if (ability.cost) parts.Add($"Costs {string.Join(", ", ability.cost.modifiers.Select(Describe))}{(ability.costMayOverdraw ? ", or whatever is left" : "")}.");
            if (ability.cooldown) parts.Add($"Again after {Describe(ability.cooldown.seconds)} s.");
            if (!ability.cancelAbilities.IsEmpty) parts.Add($"Cancels {ability.cancelAbilities}.");
            if (!ability.blockAbilities.IsEmpty) parts.Add($"Blocks {ability.blockAbilities}.");
            return parts.Count == 0 ? "Can always start; costs nothing." : string.Join(" ", parts);
        }

        /// <summary>What is wrong with an ability.</summary>
        public static IEnumerable<string> Problems(GameplayAbility ability)
        {
            if (ability.cost && ability.cost.duration != EffectDuration.Instant) yield return "The cost has to be an instant effect.";
            if (ability.cooldown && ability.cooldown.duration != EffectDuration.HasDuration) yield return "The cooldown has to be an effect with a duration.";
            if (ability.assetTags.IsEmpty) yield return "Without a tag of its own, others cannot find, block or cancel it.";
            if (Array.Exists(ability.alsoFrom, q => q.IsEmpty)) yield return "Also From has a row without a tag. It does nothing: choose its tags or remove it.";
            if (ability.alsoFrom.Length > 0 && ability.activationTags.IsEmpty) yield return "Also From does nothing: without a condition above it, the ability may always start.";
        }
    }
}

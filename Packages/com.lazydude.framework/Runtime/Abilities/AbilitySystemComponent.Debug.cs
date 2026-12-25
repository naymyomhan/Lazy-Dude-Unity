using System.Linq;

namespace LazyDude.Abilities
{
    // What the Gameplay Debugger shows about the character.
    public partial class AbilitySystemComponent : IDebugInfo
    {
        DebugLog log;

        string IDebugInfo.DebugTitle => "Ability System";
        int IDebugInfo.DebugOrder => 0;

        void IDebugInfo.Describe(DebugPage page)
        {
            Initialize();
            if (log == null) Watch();
            foreach (var set in attributeSets)
            {
                if (set == null) continue;
                page.Group(set.GetType().Name);
                foreach (var value in set.Values)
                {
                    string name = value.Attribute.Field;
                    var max = set.Values.FirstOrDefault(v => string.Equals(v.Attribute.Field, "max" + name, System.StringComparison.OrdinalIgnoreCase));
                    bool changed = value.Current != value.Base;
                    if (max != null) page.Bar(name, value, max, value.Current > 0f ? DebugPage.Good : DebugPage.Bad);
                    else page.Row(name, changed ? $"{value.Current:0.##}  (base {value.Base:0.##})" : $"{value.Current:0.##}", changed ? DebugPage.Warn : DebugPage.Plain);
                }
            }

            page.Group("Tags");
            foreach (var tag in tags.Tags) page.Row(tag.Name, tags.CountOf(tag) > 1 ? $"× {tags.CountOf(tag)}" : "");

            page.Group("Effects");
            foreach (var effect in effects)
                page.Timer(effect.Effect.name + (effect.Stacks > 1 ? $" × {effect.Stacks}" : "") + (effect.IsPaused ? " (paused)" : ""), effect.TimeLeft, effect.Duration, effect.IsPaused ? DebugPage.Quiet : DebugPage.Warn);

            page.Group("Abilities");
            foreach (var spec in abilities)
            {
                if (spec.IsActive)
                {
                    page.Row(spec.Asset.name, $"running {spec.Ability.ActiveTime:0.0} s", DebugPage.Good);
                    foreach (var task in spec.Ability.Tasks) page.Row("└ waits for", task.Description, DebugPage.Quiet);
                }
                else if (CanActivate(spec, out var failure)) page.Row(spec.Asset.name, "ready");
                else if (failure == ActivationFailure.Cooldown) page.Timer(spec.Asset.name, spec.Ability.CooldownLeft, spec.Ability.CooldownLeft / UnityEngine.Mathf.Max(spec.Ability.CooldownFraction, 1e-4f));
                else page.Row(spec.Asset.name, $"no: {failure}", DebugPage.Quiet);
            }

            page.Group("Latest");
            log.Describe(page);
        }

        // Only from the moment somebody looks, so an unwatched character pays nothing.
        void Watch()
        {
            log = new DebugLog();
            AbilityActivated += spec => log.Add($"{spec.Asset.name} started", DebugPage.Good);
            AbilityEnded += (spec, cancelled) => log.Add($"{spec.Asset.name} {(cancelled ? "was cancelled" : "ended")}", cancelled ? DebugPage.Warn : DebugPage.Plain);
            ActivationFailed += (spec, failure) => log.Add($"{(spec == null ? "Unknown ability" : spec.Asset.name)} refused: {failure}", DebugPage.Bad);
            EventReceived += (tag, _) => log.Add(tag.Name, DebugPage.Quiet);
            EffectApplied += (spec, _) => log.Add($"{spec.Effect.name} from {(spec.Context.instigator ? spec.Context.instigator.name : "nobody")}");
            EffectBlocked += (spec, by) => log.Add($"{spec.Effect.name} kept off by {by.Effect.name}", DebugPage.Warn);
            AttributeChanged += (attribute, before) => log.Add($"{attribute.Attribute.Field} {before:0.##} → {attribute.Current:0.##}");
        }
    }
}

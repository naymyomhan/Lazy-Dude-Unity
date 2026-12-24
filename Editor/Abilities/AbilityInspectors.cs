using System;
using System.Collections.Generic;
using System.Linq;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace LazyDude.Abilities.EditorTools
{
    /// <summary>A box at the top of an Inspector that says what the asset does, and what is wrong with it.</summary>
    class SummaryBox : VisualElement
    {
        readonly Func<string> describe;
        readonly Func<IEnumerable<string>> problems;

        public SummaryBox(SerializedObject target, Func<string> describe, Func<IEnumerable<string>> problems)
        {
            (this.describe, this.problems) = (describe, problems);
            this.TrackSerializedObjectValue(target, _ => Refresh());
            Refresh();
        }

        void Refresh()
        {
            Clear();
            Add(EditorUi.Box("summary", new Label(describe())));
            foreach (string problem in problems()) Add(EditorUi.Box("summary summary--problem", new Label(problem)));
        }
    }

    /// <summary>Shows only the settings that count for the chosen duration and stacking.</summary>
    [CustomEditor(typeof(GameplayEffect)), CanEditMultipleObjects]
    class GameplayEffectEditor : Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement();
            EditorUi.Style(root);
            var effect = (GameplayEffect)target;
            if (targets.Length == 1) root.Add(new SummaryBox(serializedObject, () => EffectText.Describe(effect), () => EffectText.Problems(effect)));

            PropertyField Field(string name, string label = null) => EditorUi.Field(serializedObject, name, label);
            var duration = Field("duration");
            var (seconds, period, onApply) = (Field("seconds"), Field("period", "Every (seconds)"), Field("executeOnApply"));
            root.Add(EditorUi.Section("Time", duration, seconds, period, onApply));

            var calculations = new CardList(serializedObject.FindProperty("calculations"), "Calculation", typeof(EffectCalculation));
            root.Add(EditorUi.Section("Changes", new CardList(serializedObject.FindProperty("modifiers"), "Attribute Change"), calculations));

            var (granted, ongoing, immunity) = (Field("grantedTags", "Gives the Target"), Field("ongoingTags", "Works Only If"), Field("immunity", "Keeps Off"));
            root.Add(EditorUi.Section("Tags", Field("assetTags", "This Effect Is"), granted, Field("applicationTags", "Applied Only If"), ongoing, Field("removeEffects", "Removes"), immunity));

            var stacking = Field("stacking", "Counts");
            var stackFields = new[] { Field("stackLimit", "Limit"), Field("refreshDuration"), Field("resetPeriod"), Field("expiration", "When Time Is Over"), Field("overflowEffects", "Over the Limit"), Field("clearOnOverflow", "Clear Over the Limit") };
            var stacks = EditorUi.Section("Stacking", stacking);
            foreach (var field in stackFields) stacks.Add(field);
            root.Add(stacks);

            var abilities = Field("grantedAbilities", "Gives Abilities");
            root.Add(EditorUi.Section("Also", Field("cues", "Cues"), abilities));

            root.TrackSerializedObjectValue(serializedObject, _ => Refresh());
            Refresh();
            return root;

            void Refresh()
            {
                bool lasts = effect.duration != EffectDuration.Instant;
                EditorUi.Show(seconds, effect.duration == EffectDuration.HasDuration);
                EditorUi.Show(period, lasts);
                EditorUi.Show(onApply, effect.IsPeriodic);
                EditorUi.Show(calculations, !lasts || effect.IsPeriodic || effect.calculations.Length > 0);
                EditorUi.Show(granted, lasts || !effect.grantedTags.IsEmpty);
                EditorUi.Show(ongoing, lasts);
                EditorUi.Show(immunity, lasts);
                EditorUi.Show(stacks, lasts);
                EditorUi.Show(abilities, lasts);
                foreach (var field in stackFields) EditorUi.Show(field, effect.stacking != EffectStacking.None);
                EditorUi.Show(stackFields[2], effect.stacking != EffectStacking.None && effect.IsPeriodic);
                EditorUi.Show(stackFields[3], effect.stacking != EffectStacking.None && effect.duration == EffectDuration.HasDuration);
            }
        }
    }

    /// <summary>The common settings of every ability in groups, then those of its own class.</summary>
    [CustomEditor(typeof(GameplayAbility), true), CanEditMultipleObjects]
    class GameplayAbilityEditor : Editor
    {
        static readonly HashSet<string> Common = new HashSet<string>(typeof(GameplayAbility).GetFields().Select(f => f.Name)) { "m_Script" };

        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement();
            EditorUi.Style(root);
            var ability = (GameplayAbility)target;
            if (targets.Length == 1) root.Add(new SummaryBox(serializedObject, () => EffectText.Describe(ability), () => EffectText.Problems(ability)));

            var own = EditorUi.Section(ObjectNames.NicifyVariableName(target.GetType().Name));
            var property = serializedObject.GetIterator();
            for (bool enter = true; property.NextVisible(enter); enter = false)
                if (!Common.Contains(property.name)) own.Add(new PropertyField(property.Copy()));
            if (own.childCount > 1) root.Add(own);

            PropertyField Field(string name, string label = null) => EditorUi.Field(serializedObject, name, label);
            root.Add(EditorUi.Section("Starting", Field("assetTags", "This Ability Is"), Field("activationTags", "Starts Only If"), Field("triggers", "Started by Events"), Field("restartable")));
            root.Add(EditorUi.Section("While It Runs", Field("ownedTags", "Character Has"), Field("cancelAbilities", "Cancels"), Field("blockAbilities", "Blocks")));
            root.Add(EditorUi.Section("Cost and Cooldown", Field("cost"), Field("costMayOverdraw", "May Use the Rest"), Field("cooldown")));
            return root;
        }
    }

    /// <summary>The cues of a library as cards, with what happens for each.</summary>
    [CustomEditor(typeof(GameplayCueLibrary))]
    class CueLibraryEditor : Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement();
            EditorUi.Style(root);
            var library = (GameplayCueLibrary)target;
            root.Add(new SummaryBox(serializedObject, () => "A cue without an entry uses the one of its parent tag: Cue.Hit also covers Cue.Hit.Metal.", Problems));
            root.Add(new CardList(serializedObject.FindProperty("entries"), "Cue", null, entry => EditorUi.Box("cue",
                new PropertyField(entry.FindPropertyRelative("tag"), "Cue"),
                new CardList(entry.FindPropertyRelative("actions"), "Sound, Particles…", typeof(CueAction)))));
            return root;

            IEnumerable<string> Problems()
            {
                foreach (var group in library.entries.GroupBy(e => e.tag))
                {
                    if (!group.Key.IsValid) yield return "Choose the tag of every cue.";
                    else if (group.Count() > 1) yield return $"{group.Key} is there {group.Count()} times; only the first one is used.";
                }
            }
        }
    }
}

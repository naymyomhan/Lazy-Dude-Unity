using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using LazyDude.EditorTools;
using UnityEngine.UIElements;

namespace LazyDude.Animation.EditorTools
{
    /// <summary>The kinds of notify that exist in the project, with how they look.</summary>
    [NoAutoStaticsCleanup]
    static class NotifyTypes
    {
        public class Kind
        {
            public Type type;
            public string name, track, description;
            public Color color;
            public bool IsWindow => typeof(AnimNotifyState).IsAssignableFrom(type);
        }

        static readonly Dictionary<Type, Kind> Kinds = TypeCache.GetTypesDerivedFrom<AnimNotify>().Where(t => !t.IsAbstract && t.IsSerializable).Select(Describe).ToDictionary(k => k.type);

        /// <summary>All kinds, sorted for a menu.</summary>
        public static readonly List<Kind> All = Kinds.Values.OrderBy(k => k.name).ToList();

        public static Kind Of(AnimNotify notify) => Kinds[notify.GetType()];

        /// <summary>All kinds for a menu, below the tracks that they lie on.</summary>
        public static IEnumerable<PartChoice> Choices() => All.OrderBy(k => k.track, StringComparer.Ordinal)
            .Select(k => new PartChoice { Type = k.type, Name = k.name, Says = k.description, Group = k.track, Label = PartLabels.Of(k.type) });

        static Kind Describe(Type type)
        {
            var info = type.GetCustomAttribute<AnimNotifyInfoAttribute>() ?? new AnimNotifyInfoAttribute(ObjectNames.NicifyVariableName(type.Name.Replace("Notify", "")));
            ColorUtility.TryParseHtmlString(info.Color, out var color);
            return new Kind { type = type, name = info.Name, track = info.Track, description = info.Description, color = color };
        }

        /// <summary>Shown on the timeline.</summary>
        public static string Label(AnimNotify notify) => string.IsNullOrEmpty(notify.Label) ? Of(notify).name : notify.Label;

        /// <summary>The values of a notify, without its time and duration, which the timeline shows.</summary>
        /// <param name="changed">Something in the montage changed.</param>
        public static VisualElement Fields(MontageAsset montage, int section, int notify, Action changed = null)
        {
            var serialized = new SerializedObject(montage);
            var property = serialized.FindProperty(nameof(MontageAsset.sections)).GetArrayElementAtIndex(section)
                .FindPropertyRelative(nameof(MontageSection.notifies)).GetArrayElementAtIndex(notify);
            var fields = new VisualElement();   // an element can be bound to one montage only
            var end = property.GetEndProperty();
            for (bool more = property.NextVisible(true); more && !SerializedProperty.EqualContents(property, end); more = property.NextVisible(false))
                if (property.name != nameof(AnimNotify.time) && property.name != nameof(AnimNotifyState.duration)) fields.Add(EditorUi.Numbered(new PropertyField(property.Copy()), PartLabels.Of(montage.sections[section].notifies[notify].GetType(), property.name)));
            fields.Bind(serialized);
            if (changed != null) fields.TrackSerializedObjectValue(serialized, _ => changed());
            return fields;
        }

        public static AnimNotify Clone(AnimNotify notify) => (AnimNotify)JsonUtility.FromJson(JsonUtility.ToJson(notify), notify.GetType());
    }
}

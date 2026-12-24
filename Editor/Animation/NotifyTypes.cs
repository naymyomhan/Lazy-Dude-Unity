using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;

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

        static Kind Describe(Type type)
        {
            var info = type.GetCustomAttribute<AnimNotifyInfoAttribute>() ?? new AnimNotifyInfoAttribute(ObjectNames.NicifyVariableName(type.Name.Replace("Notify", "")));
            ColorUtility.TryParseHtmlString(info.Color, out var color);
            return new Kind { type = type, name = info.Name, track = info.Track, description = info.Description, color = color };
        }

        /// <summary>Shown on the timeline.</summary>
        public static string Label(AnimNotify notify) => string.IsNullOrEmpty(notify.Label) ? Of(notify).name : notify.Label;

        public static AnimNotify Clone(AnimNotify notify) => (AnimNotify)JsonUtility.FromJson(JsonUtility.ToJson(notify), notify.GetType());
    }
}

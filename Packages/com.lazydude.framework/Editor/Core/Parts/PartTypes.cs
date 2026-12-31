using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;

namespace LazyDude.EditorTools
{
    /// <summary>The classes behind the parts: by name, and where each of them was written.</summary>
    [NoAutoStaticsCleanup]
    public static class PartTypes
    {
        /// <summary>What <see cref="OriginOf"/> says of a class that belongs to the project itself.</summary>
        public const string Project = "Game";

        static readonly Dictionary<string, Type> known = new Dictionary<string, Type>();
        static readonly Dictionary<Assembly, string> origins = new Dictionary<Assembly, string>();

        /// <summary>A class by its name with the namespace; null when there is none.</summary>
        public static Type Find(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (!known.TryGetValue(name, out var type)) known[name] = type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).FirstOrDefault(t => t != null);
            return type;
        }

        /// <summary>Where a class was written: the name of the package, or <see cref="Project"/>. The class knows it itself, so nobody has to keep it up to date.</summary>
        public static string OriginOf(Type type)
        {
            if (!origins.TryGetValue(type.Assembly, out string origin))
                origins[type.Assembly] = origin = UnityEditor.PackageManager.PackageInfo.FindForAssembly(type.Assembly) is { } package ? package.displayName : Project;
            return origin;
        }

        /// <summary>The classes of a kind that can be chosen, without those of tests.</summary>
        public static IEnumerable<Type> Of(Type kind) => TypeCache.GetTypesDerivedFrom(kind).Append(kind).Where(t => !t.IsAbstract && !t.IsInterface && !t.IsGenericTypeDefinition && !TestCode.Holds(t.Assembly));

        /// <summary>A class is the part that a match names: that one, or any of a kind that is only a base.</summary>
        internal static bool Fits(Type match, Type type) => match != null && (match == type || (match.IsAbstract || match.IsInterface) && match.IsAssignableFrom(type));

        /// <summary>A value of a class that is saved, also one that it has from a base class.</summary>
        internal static FieldInfo Field(Type type, string name) => Saved(type).FirstOrDefault(f => f.Name == name);

        /// <summary>The values of a class that Unity saves.</summary>
        internal static IEnumerable<FieldInfo> Saved(Type type)
        {
            for (; type != null && !type.Assembly.GetName().Name.StartsWith("Unity") && type != typeof(object); type = type.BaseType)
                foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    if (!field.IsNotSerialized && !field.IsInitOnly && (field.IsPublic || field.IsDefined(typeof(SerializeField)) || field.IsDefined(typeof(SerializeReference)))) yield return field;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LazyDude.EditorTools
{
    /// <summary>
    /// Says in one line what a kind of asset is for. The Data Catalog shows it with every file that an entry is made of. Put it
    /// on an editor assembly, one for each kind; it also holds for the classes that derive from it. For a prefab, name the
    /// component on its root: <c>[assembly: DataPurpose(typeof(EnemyStats), "Body", "Health, stance and armor")]</c>.
    /// </summary>
    [AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
    public sealed class DataPurposeAttribute : Attribute
    {
        /// <param name="type">A class of assets, or a component on the root of prefabs.</param>
        /// <param name="name">What to call one of them.</param>
        /// <param name="purpose">What it is for, in a few words.</param>
        public DataPurposeAttribute(Type type, string name, string purpose) => (Type, Name, Purpose) = (type, name, purpose);

        /// <summary>The kind.</summary>
        public Type Type { get; }
        /// <summary>What to call one of them.</summary>
        public string Name { get; }
        /// <summary>What it is for.</summary>
        public string Purpose { get; }

        static Dictionary<Type, DataPurposeAttribute> known;
        static Dictionary<Type, DataPurposeAttribute> Known => known ??= AppDomain.CurrentDomain.GetAssemblies().SelectMany(a => a.GetCustomAttributes<DataPurposeAttribute>()).GroupBy(p => p.Type).ToDictionary(g => g.Key, g => g.First());

        /// <summary>What an asset is for; one that nobody has described gets the name of its class.</summary>
        internal static DataPurposeAttribute Of(Object asset)
        {
            if (asset is GameObject prefab)
            {
                foreach (var part in prefab.GetComponents<Component>()) if (part && !(part is Transform) && Of(part.GetType()) is { } its) return its;
                return prefab.GetComponentInChildren<ParticleSystem>(true) ? Effect : Prefab;
            }
            return Of(asset.GetType()) ?? new DataPurposeAttribute(asset.GetType(), ObjectNames.NicifyVariableName(asset.GetType().Name), "");
        }

        static readonly DataPurposeAttribute Effect = new DataPurposeAttribute(typeof(ParticleSystem), "Particle Effect", "Particles that appear"), Prefab = new DataPurposeAttribute(typeof(GameObject), "Prefab", "An object that it uses");

        internal static DataPurposeAttribute Of(Type type)
        {
            for (; type != null; type = type.BaseType) if (Known.TryGetValue(type, out var found)) return found;
            return null;
        }

        /// <summary>How a new one is made: the entry of the Create menu; null when there is none.</summary>
        internal static string MadeWith(Object asset) => asset.GetType().GetCustomAttribute<CreateAssetMenuAttribute>() is { } menu
            ? "Assets > Create > " + (string.IsNullOrEmpty(menu.menuName) ? ObjectNames.NicifyVariableName(asset.GetType().Name) : menu.menuName.Replace("/", " > ")) : null;
    }
}

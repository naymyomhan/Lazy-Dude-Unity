using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace LazyDude
{
    /// <summary>
    /// Makes a static method, or a static bool property, a cheat for testing: it appears in the cheat menu (F4 in the
    /// editor and in development builds). Parameters may be numbers, texts, yes/no values and enums; give them defaults.
    /// </summary>
    /// <remarks>Nothing else may call a cheat, so a build with high code stripping also needs Unity's [Preserve] on it.</remarks>
    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Property)]
    public sealed class CheatAttribute : Attribute
    {
        /// <summary>Name in the menu; null makes one from the member's name.</summary>
        public string Name { get; }
        /// <summary>Group in the menu.</summary>
        public string Category { get; set; } = "Game";
        /// <summary>What it does.</summary>
        public string Description { get; set; } = "";
        /// <summary>Key that runs it without the menu, for example "F6"; the name of a key of the Input System.</summary>
        public string Key { get; set; } = "";
        /// <summary>Names the cheat.</summary>
        public CheatAttribute(string name = null) => Name = name;
    }

    /// <summary>One cheat.</summary>
    public class CheatCommand
    {
        internal MethodInfo method;
        internal PropertyInfo toggle;
        internal Action action;

        /// <summary>Name in the menu.</summary>
        public string Name { get; internal set; }
        /// <summary>Group in the menu.</summary>
        public string Category { get; internal set; }
        /// <summary>What it does.</summary>
        public string Description { get; internal set; } = "";
        /// <summary>Key that runs it.</summary>
        public string Key { get; internal set; } = "";
        /// <summary>What it asks for; empty for most.</summary>
        public ParameterInfo[] Parameters { get; internal set; } = Array.Empty<ParameterInfo>();
        /// <summary>It is switched on and off.</summary>
        public bool IsToggle => toggle != null;
        /// <summary>A switch that is on.</summary>
        public bool IsOn => IsToggle && (bool)toggle.GetValue(null);

        /// <summary>The default values, as they are typed.</summary>
        public string DefaultArguments => string.Join(" ", Parameters.Where(p => p.HasDefaultValue).Select(p => Convert.ToString(p.DefaultValue, CultureInfo.InvariantCulture)));
        /// <summary>What it asks for, for example "speed".</summary>
        public string Usage => string.Join(" ", Parameters.Select(p => p.Name));

        /// <summary>Runs or switches it.</summary>
        /// <param name="arguments">Values separated by spaces; missing ones use their defaults.</param>
        /// <param name="message">What happened, or what is wrong with the arguments.</param>
        public bool TryRun(string arguments, out string message)
        {
            if (IsToggle)
            {
                toggle.SetValue(null, !IsOn);
                message = $"{Name}: {(IsOn ? "on" : "off")}";
                return true;
            }
            var words = (arguments ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var values = new object[Parameters.Length];
            if (words.Length > values.Length) { message = values.Length == 0 ? $"{Name} takes no value." : $"{Name} takes {values.Length}: {Usage}."; return false; }
            for (int i = 0; i < values.Length; i++)
            {
                var type = Parameters[i].ParameterType;
                if (i >= words.Length && !Parameters[i].HasDefaultValue) { message = $"{Name} needs: {Usage}."; return false; }
                if (i >= words.Length) { values[i] = Parameters[i].DefaultValue; continue; }
                try { values[i] = type.IsEnum ? Enum.Parse(type, words[i], true) : Convert.ChangeType(words[i], type, CultureInfo.InvariantCulture); }
                catch (Exception mistake) when (mistake is FormatException || mistake is OverflowException || mistake is ArgumentException || mistake is InvalidCastException)
                {
                    message = $"'{words[i]}' is not a value for {Parameters[i].Name} ({(type.IsEnum ? string.Join(", ", Enum.GetNames(type)) : type.Name)}).";
                    return false;
                }
            }
            if (action != null) action();
            else method.Invoke(null, values);
            message = values.Length == 0 ? Name : $"{Name} {string.Join(" ", values.Select(v => Convert.ToString(v, CultureInfo.InvariantCulture)))}";
            return true;
        }
    }

    /// <summary>All cheats of the project: those marked with <see cref="CheatAttribute"/> and those added while it runs.</summary>
    [NoAutoStaticsCleanup]
    public static class Cheats
    {
        static readonly List<CheatCommand> added = new List<CheatCommand>();
        static List<CheatCommand> declared;

        // Static fields outlive Play Mode when the domain is not reloaded.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            added.Clear();
            if (declared != null) foreach (var cheat in declared) if (cheat.IsOn) cheat.toggle.SetValue(null, false);
        }

        /// <summary>The cheats by group and name.</summary>
        public static IEnumerable<CheatCommand> All => (declared ??= Declared()).Concat(added).OrderBy(c => c.Category, StringComparer.Ordinal).ThenBy(c => c.Name, StringComparer.Ordinal);

        /// <summary>Adds a cheat that depends on what is loaded, for example one per enemy that can be spawned.</summary>
        public static CheatCommand Add(string category, string name, Action action, string description = "")
        {
            var cheat = new CheatCommand { Category = category, Name = name, action = action ?? throw new ArgumentNullException(nameof(action)), Description = description };
            added.Add(cheat);
            return cheat;
        }

        /// <summary>Takes a cheat of <see cref="Add"/> away.</summary>
        public static void Remove(CheatCommand cheat) => added.Remove(cheat);

        /// <summary>The cheats whose name or group contains every word, names that begin with the text first.</summary>
        public static List<CheatCommand> Find(string text)
        {
            var words = (text ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            return All.Where(c => words.All(w => Contains(c.Name, w) || Contains(c.Category, w)))
                .OrderBy(c => words.Length > 0 && c.Name.StartsWith(words[0], StringComparison.OrdinalIgnoreCase) ? 0 : 1).ToList();
        }

        static bool Contains(string text, string part) => text.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;

        static List<CheatCommand> Declared()
        {
            string home = typeof(CheatAttribute).Assembly.GetName().Name;
            return UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies().Where(a => (a.GetName().Name == home || a.GetReferencedAssemblies().Any(r => r.Name == home)) && !TestCode.Holds(a))
                .SelectMany(a => a.GetTypes()).SelectMany(DeclaredIn).ToList();
        }

        /// <summary>The cheats that one class declares.</summary>
        public static List<CheatCommand> DeclaredIn(Type type)
        {
            var found = new List<CheatCommand>();
            foreach (var member in type.GetMembers(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                if (!(member is MethodInfo) && !(member is PropertyInfo) || member.GetCustomAttribute<CheatAttribute>() is not { } info) continue;
                var cheat = new CheatCommand { Name = info.Name ?? Readable(member.Name), Category = info.Category, Description = info.Description, Key = info.Key };
                if (member is MethodInfo method) { cheat.method = method; cheat.Parameters = method.GetParameters(); }
                else if (member is PropertyInfo { CanRead: true, CanWrite: true } property && property.PropertyType == typeof(bool)) cheat.toggle = property;
                else { Debug.LogError($"The cheat {type.Name}.{member.Name} has to be a method or a bool property with get and set."); continue; }
                found.Add(cheat);
            }
            return found;
        }

        /// <summary>"KillTarget" as "Kill Target".</summary>
        static string Readable(string name) => string.Concat(name.Select((c, i) => i > 0 && char.IsUpper(c) && !char.IsUpper(name[i - 1]) ? " " + c : c.ToString()));
    }

    /// <summary>The cheats that every game has.</summary>
    [NoAutoStaticsCleanup]
    static class TimeCheats
    {
        static TimeScaleSource slow;

        [Cheat("World Speed", Category = "Time", Description = "0.25 is a quarter of the normal speed, 1 is normal.")]
        static void WorldSpeed(float speed = 0.25f)
        {
            slow?.Stop();
            slow = speed == 1f ? null : WorldClock.Slow(speed);
        }
    }
}

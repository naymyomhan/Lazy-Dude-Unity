using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Unity.Scripting.LifecycleManagement;

namespace LazyDude
{
    /// <summary>Tells the classes of tests from those of the game, so that menus do not offer them.</summary>
    [NoAutoStaticsCleanup]
    public static class TestCode
    {
        static readonly Dictionary<Assembly, bool> known = new Dictionary<Assembly, bool>();

        /// <summary>The assembly holds tests: it uses the NUnit framework.</summary>
        public static bool Holds(Assembly assembly)
        {
            if (!known.TryGetValue(assembly, out bool holds)) known[assembly] = holds = assembly.GetReferencedAssemblies().Any(a => a.Name == "nunit.framework");
            return holds;
        }
    }
}

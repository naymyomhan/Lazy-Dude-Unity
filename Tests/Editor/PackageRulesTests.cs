using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Unity.Scripting.LifecycleManagement;
using UnityEditor.PackageManager;

namespace LazyDude.Tests
{
    /// <summary>The package has to work in any project, so its code may not know the one it is developed in.</summary>
    [NoAutoStaticsCleanup]
    public class PackageRulesTests
    {
        static readonly Regex Namespaces = new Regex(@"^\s*(?:using(?: static)?|namespace)\s+(?:\w+\s*=\s*)?([A-Z]\w*)[\w.<>, ]*;?\s*\{?\s*$", RegexOptions.Multiline);
        static readonly HashSet<string> Known = new HashSet<string> { "System", "Unity", "UnityEngine", "UnityEditor", "UnityEditorInternal", "NUnit", "LazyDude" };

        /// <summary>What a source text knows about its project; empty when it is clean.</summary>
        static IEnumerable<string> Offences(string code)
        {
            foreach (Match match in Namespaces.Matches(code))
                if (!Known.Contains(match.Groups[1].Value)) yield return "namespace " + match.Groups[1].Value;
            if (Regex.IsMatch(code, "(?<!MenuItem\\()\"Assets/[A-Za-z_]")) yield return "a path inside Assets";
        }

        static IEnumerable<string> Sources()
        {
            string root = PackageInfo.FindForAssembly(typeof(LazyMath).Assembly).resolvedPath;
            return Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories).Where(f => !f.EndsWith(nameof(PackageRulesTests) + ".cs"));
        }

        [Test] public void CodeKnowsNoProject()
        {
            var found = Sources().SelectMany(f => Offences(File.ReadAllText(f)).Select(o => $"{Path.GetFileName(f)}: {o}")).ToList();
            Assert.That(found, Is.Empty);
        }

        // Unity finds the script of a component or asset by its file name; otherwise saved data loses its class.
        [Test] public void SavedClassesHaveAFileOfTheirOwn()
        {
            var files = new HashSet<string>(Sources().Select(Path.GetFileNameWithoutExtension));
            var lost = System.AppDomain.CurrentDomain.GetAssemblies().Where(a => a.GetName().Name.StartsWith("LazyDude") && !a.GetName().Name.Contains("Editor") && a != GetType().Assembly)
                .SelectMany(a => a.GetTypes()).Where(t => !t.IsAbstract && (typeof(UnityEngine.MonoBehaviour).IsAssignableFrom(t) || typeof(UnityEngine.ScriptableObject).IsAssignableFrom(t)))
                .Where(t => !files.Contains(t.Name)).Select(t => t.Name).ToList();
            Assert.That(lost, Is.Empty);
        }

        // An object that is not saved with its scene also outlives Play Mode, and works on in the next one.
        [Test] public void ObjectsOfTheGameEndWithPlayMode()
        {
            var found = Sources().Where(f => f.Replace('\\', '/').Contains("/Runtime/")).Where(f => Regex.IsMatch(File.ReadAllText(f), @"new GameObject\([^;]*DontSave")).Select(Path.GetFileName).ToList();
            Assert.That(found, Is.Empty);
        }

        [Test] public void TheRuleFindsOffences()
        {
            Assert.That(Offences("using MyGame;\nclass A {}"), Is.Not.Empty);
            Assert.That(Offences("namespace MyGame.Combat\n{\n}"), Is.Not.Empty);
            Assert.That(Offences("var p = \"Assets/Game/x.asset\";"), Is.Not.Empty);
            Assert.That(Offences("using UnityEngine;\nusing Object = UnityEngine.Object;\nnamespace LazyDude.Tags\n{\n}"), Is.Empty);
        }
    }
}

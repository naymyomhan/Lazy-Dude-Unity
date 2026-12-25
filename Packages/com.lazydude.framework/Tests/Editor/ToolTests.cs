using System.Collections.Generic;
using System.Linq;
using LazyDude.EditorTools;
using NUnit.Framework;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;

namespace LazyDude.Tests
{
    /// <summary>Cheats and Data Validation.</summary>
    [NoAutoStaticsCleanup]
    public class ToolTests
    {
        const string FolderName = "LazyDudeToolTests", Folder = "Assets" + "/" + FolderName;
        static float lastSpeed;
        static LogType lastKind;

        [Cheat("Test Values", Category = "Tests")] static void Values(float speed, LogType kind = LogType.Warning) => (lastSpeed, lastKind) = (speed, kind);
        [Cheat(Category = "Tests")] static bool TestSwitch { get; set; }

        static CheatCommand Cheat(string name) => Cheats.DeclaredIn(typeof(ToolTests)).Single(c => c.Name == name);

        // K1
        [Test] public void CheatsTakeValues()
        {
            var cheat = Cheat("Test Values");
            Assert.That(cheat.TryRun("0.5 error", out string message), Is.True, message);
            Assert.That((lastSpeed, lastKind, message), Is.EqualTo((0.5f, LogType.Error, "Test Values 0.5 Error")));
            Assert.That(cheat.TryRun("2", out _), Is.True);
            Assert.That((lastSpeed, lastKind), Is.EqualTo((2f, LogType.Warning)));
            foreach (string wrong in new[] { "", "fast", "1 purple", "1 error 3" }) Assert.That(cheat.TryRun(wrong, out _), Is.False, wrong);
        }

        // K2
        [Test] public void SwitchesAndSearch()
        {
            var cheat = Cheat("Test Switch");
            Assert.That(cheat.IsOn, Is.False);
            cheat.TryRun("", out string message);
            Assert.That((cheat.IsOn, message), Is.EqualTo((true, "Test Switch: on")));
            cheat.TryRun("", out _);
            Assert.That(cheat.IsOn, Is.False);
            Assert.That(Cheats.Find("time spe").Single().Name, Is.EqualTo("World Speed"));
            Assert.That(Cheats.Find("tests"), Is.Empty, "cheats of tests are not offered");
            int runs = 0;
            var added = Cheats.Add("Tests", "Loose Cheat", () => runs++);
            Cheats.Find("loose").Single().TryRun(null, out _);
            Cheats.Remove(added);
            Assert.That((runs, Cheats.Find("loose").Count), Is.EqualTo((1, 0)));
        }

        // V1 to V3
        [Test] public void MistakesInAssetsAreFound()
        {
            AssetDatabase.CreateFolder("Assets", FolderName);
            try
            {
                var asset = ScriptableObject.CreateInstance<ValidationSample>();
                asset.mistake = "Fix me.";
                asset.parts = new[] { new ValidationSample.Part { name = "set" }, new ValidationSample.Part() };
                var lost = new Material(Shader.Find("Hidden/Internal-Colored"));
                AssetDatabase.CreateAsset(lost, Folder + "/lost.mat");
                asset.reference = lost;
                AssetDatabase.CreateAsset(asset, Folder + "/sample.asset");
                AssetDatabase.DeleteAsset(Folder + "/lost.mat");
                AssetDatabase.ImportAsset(Folder + "/sample.asset", ImportAssetOptions.ForceUpdate);
                var texts = DataValidation.CheckAsset(Folder + "/sample.asset").Select(p => p.Text).ToList();
                Assert.That(texts, Has.Count.EqualTo(4), string.Join("\n", texts));
                Assert.That(texts, Has.Member("Fix me."));
                Assert.That(texts, Has.Some.StartsWith("Target is empty"));
                Assert.That(texts, Has.Some.StartsWith("Parts 2, Name is empty"));
                Assert.That(texts, Has.Some.StartsWith("Reference refers to something that is gone"));

                var holder = new GameObject("sample");
                new GameObject("Hand").transform.SetParent(holder.transform);
                holder.transform.GetChild(0).gameObject.AddComponent<BoxCollider>();
                PrefabUtility.SaveAsPrefabAsset(holder, Folder + "/sample.prefab");
                Object.DestroyImmediate(holder);
                Assert.That(DataValidation.CheckAsset(Folder + "/sample.prefab"), Is.Empty);
            }
            finally { AssetDatabase.DeleteAsset(Folder); }
        }
    }
}

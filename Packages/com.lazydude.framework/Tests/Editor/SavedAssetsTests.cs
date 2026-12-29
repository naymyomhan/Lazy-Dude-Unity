using System.Linq;
using System.Text.RegularExpressions;
using LazyDude.EditorTools;
using LazyDude.Saving;
using LazyDude.Saving.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace LazyDude.Tests
{
    public class SavedAssetsTests
    {
        const string Folder = "Assets" + "/SavedAssetsTest", Sword = Folder + "/Sword.prefab", Potion = Folder + "/Potion.asset";
        SavedAssets list;

        [SetUp] public void Begin()
        {
            AssetDatabase.CreateFolder("Assets", "SavedAssetsTest");
            MakePrefab(Sword, true);
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<SavedSampleData>(), Potion);
            MakePrefab(Folder + "/Rock.prefab", false);
            list = ScriptableObject.CreateInstance<SavedAssets>();
            AssetDatabase.CreateAsset(list, Folder + "/List.asset");
        }

        [TearDown] public void Clean() => AssetDatabase.DeleteAsset(Folder);

        static void MakePrefab(string path, bool saved)
        {
            var body = new GameObject("Body");
            if (saved) { body.AddComponent<SavedSample>(); body.AddComponent<SavedObject>(); }
            PrefabUtility.SaveAsPrefabAsset(body, path);
            Object.DestroyImmediate(body);
        }

        static GameObject Prefab(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(path);
        static string Guid(string path) => AssetDatabase.AssetPathToGUID(path);
        string[] Names => list.Entries.Select(e => e.asset.name).OrderBy(n => n).ToArray();

        [Test] public void A_new_list_knows_what_there_is() => CollectionAssert.AreEqual(new[] { "Potion", "Sword" }, Names);

        [Test] public void It_finds_an_asset_by_the_identity_that_it_gave()
        {
            string sword = list.IdOf(Prefab(Sword)), potion = list.IdOf(AssetDatabase.LoadAssetAtPath<SavedSampleData>(Potion));
            Assert.AreEqual(Guid(Sword), sword);
            Assert.AreEqual(sword, list.IdOf(Prefab(Sword).GetComponent<SavedSample>()));
            Assert.AreEqual(Prefab(Sword), list.Find<GameObject>(sword));
            Assert.AreEqual(Prefab(Sword).GetComponent<SavedSample>(), list.Find<SavedSample>(sword));
            Assert.AreEqual("Potion", list.Find<SavedSampleData>(potion).name);
            Assert.IsNull(list.Find<SavedSampleData>(sword));
            Assert.IsNull(list.Find<Camera>(sword));
            Assert.IsNull(list.Find<GameObject>("nothing"));
            Assert.IsNull(list.Find<GameObject>(""));
            Assert.AreEqual("", list.IdOf(Prefab(Folder + "/Rock.prefab")));
        }

        [Test] public void A_new_name_or_folder_changes_nothing()
        {
            string id = list.IdOf(Prefab(Sword));
            AssetDatabase.CreateFolder(Folder, "Blades");
            Assert.AreEqual("", AssetDatabase.MoveAsset(Sword, Folder + "/Blades/Long Sword.prefab"));
            Assert.AreEqual("Long Sword", list.Find<GameObject>(id).name);
            Assert.AreEqual(2, list.Entries.Count);
        }

        [Test] public void A_copy_is_another_one()
        {
            AssetDatabase.CopyAsset(Sword, Folder + "/Sword 2.prefab");
            CollectionAssert.AreEqual(new[] { "Potion", "Sword", "Sword 2" }, Names);
            Assert.AreNotEqual(list.IdOf(Prefab(Sword)), list.IdOf(Prefab(Folder + "/Sword 2.prefab")));
        }

        [Test] public void What_is_deleted_or_no_longer_meant_for_it_leaves_the_list()
        {
            string id = list.IdOf(Prefab(Sword));
            Assert.IsNotNull(list.Find<GameObject>(id));
            AssetDatabase.DeleteAsset(Sword);
            Assert.IsNull(list.Find<GameObject>(id));
            Assert.IsNull(list.Make<SavedSample>(id, Vector3.zero, Quaternion.identity));
            CollectionAssert.AreEqual(new[] { "Potion" }, Names);

            MakePrefab(Sword, true);
            CollectionAssert.AreEqual(new[] { "Potion", "Sword" }, Names);
            MakePrefab(Sword, false);
            CollectionAssert.AreEqual(new[] { "Potion" }, Names);
        }

        [Test] public void The_list_on_the_disk_is_complete_too()
        {
            StringAssert.Contains(Guid(Sword), System.IO.File.ReadAllText(Folder + "/List.asset"));
            AssetDatabase.CopyAsset(Sword, Folder + "/Sword 2.prefab");
            StringAssert.Contains(Guid(Folder + "/Sword 2.prefab"), System.IO.File.ReadAllText(Folder + "/List.asset"));
        }

        [Test] public void Data_Validation_says_what_is_missing()
        {
            var rule = new SavedAssetsRule();
            Assert.IsEmpty(rule.Check(list));
            Assert.IsEmpty(rule.Check(Prefab(Sword).GetComponent<SavedSample>()));
            list.Entries = list.Entries.Where(e => e.asset.name != "Sword").ToList();
            StringAssert.Contains("Sword.prefab is missing", rule.Check(list).Single());
            SavedAssetsFiller.Fill(list);
            Assert.IsEmpty(rule.Check(list));
            AssetDatabase.DeleteAsset(Folder + "/List.asset");
            StringAssert.Contains("no list", rule.Check(Prefab(Sword).GetComponent<SavedSample>()).Single());
        }

        [Test] public void Only_what_comes_with_the_scene_needs_an_identity()
        {
            var made = Object.Instantiate(Prefab(Sword)).GetComponent<SavedObject>();
            made.Call("OnEnable");
            made.Call("Start");
            made.Capture();
            made.MarkGone();
            Assert.IsNull(SaveGame.Current.Records.FirstOrDefault(r => r.id == "" && r.key == ""));
            Assert.IsFalse(SaveGame.Current.IsGone(""));
            LogAssert.Expect(LogType.Error, new Regex("no identity"));
            made.Settle();
            made.Call("OnDisable");
            Object.DestroyImmediate(made.gameObject);
        }

        [Test] public void An_object_knows_its_prefab_wherever_it_comes_from()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var placed = ((GameObject)PrefabUtility.InstantiatePrefab(Prefab(Sword), scene)).GetComponent<SavedObject>();
                var plain = new GameObject("Plain");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(plain, scene);
                plain.AddComponent<SavedObject>();
                SavedObjectIds.Complete(scene);
                Assert.AreEqual(Guid(Sword), placed.Prefab);
                Assert.AreEqual("", plain.GetComponent<SavedObject>().Prefab);
                Assert.AreEqual("", Prefab(Sword).GetComponent<SavedObject>().Prefab);

                var rule = new SavedObjectRule();
                Assert.IsEmpty(rule.Check(placed));
                Assert.IsEmpty(rule.Check(plain.GetComponent<SavedObject>()));
                PrefabUtility.UnpackPrefabInstance(placed.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                SavedObjectIds.Complete(scene);
                Assert.AreEqual("", placed.Prefab);
                StringAssert.Contains("not one of a prefab", rule.Check(placed).Single());
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }

            var made = list.Make<SavedSample>(Guid(Sword), new Vector3(1f, 2f, 3f), Quaternion.Euler(0f, 90f, 0f));
            Assert.AreEqual(Guid(Sword), made.GetComponent<SavedObject>().Prefab);
            Assert.AreEqual("", made.GetComponent<SavedObject>().Id);
            Assert.AreEqual(new Vector3(1f, 2f, 3f), made.transform.position);
            Object.DestroyImmediate(made.gameObject);
        }
    }
}

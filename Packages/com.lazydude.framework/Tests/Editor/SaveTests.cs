using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LazyDude.Abilities;
using LazyDude.Saving;
using LazyDude.Saving.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LazyDude.Tests
{
    public class SaveTests
    {
        class Chest : MonoBehaviour, ISaved<Chest.State>
        {
            [Serializable] public class State { public bool open; public int coins = 7; }
            public State state = new State();
            public State Save() => state;
            public void Load(State loaded) => state = loaded;
        }

        class Broken : MonoBehaviour, ISaved<Chest.State>
        {
            public Chest.State Save() => throw new InvalidOperationException("no");
            public void Load(Chest.State loaded) => throw new InvalidOperationException("no");
        }

        [Serializable] class OldQuest { public int step; }
        [Serializable] class Quest { public string stage = ""; }

        class Pool : AttributeSet { public AttributeValue maxHealth = new AttributeValue(100f), health = new AttributeValue(100f); }

        readonly List<GameObject> made = new List<GameObject>();
        string folder;

        [SetUp] public void Begin()
        {
            folder = Path.Combine(Path.GetTempPath(), "LazyDudeSaves-" + Guid.NewGuid().ToString("N"));
            SaveFiles.Folder = folder;
            SaveGame.Version = 1;
            SaveGame.New();
        }

        [TearDown] public void Clean()
        {
            foreach (var item in made) if (item) UnityEngine.Object.DestroyImmediate(item);
            made.Clear();
            SaveFiles.Finish();
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            SaveFiles.Folder = null;
            SaveGame.Version = 1;
            SaveGame.New();
        }

        T Make<T>(string id, Transform parent = null, bool start = true) where T : Component
        {
            var holder = new GameObject(id);
            holder.transform.SetParent(parent);
            made.Add(holder);
            var part = holder.AddComponent<T>();
            var item = holder.AddComponent<SavedObject>();
            var data = new SerializedObject(item);
            data.FindProperty("id").stringValue = id;
            data.ApplyModifiedPropertiesWithoutUndo();
            item.Call("Settle");
            if (start) { item.Call("OnEnable"); item.Call("Start"); }
            return part;
        }

        // What happens when the scene is closed and opened again.
        void Close(Component part) { part.GetComponent<SavedObject>().Call("OnDisable"); UnityEngine.Object.DestroyImmediate(part.gameObject); }

        static string Save(string slot = "1") => SaveGame.Save(slot, "Here").Result;
        static SaveData Load(string slot = "1") { Assert.IsTrue(SaveGame.Load(slot, out string problem, false), problem); return SaveGame.Current; }
        string FileOf(string slot) => Path.Combine(folder, slot + ".save");

        [Test] public void A_state_goes_to_the_disk_and_back()
        {
            var chest = Make<Chest>("chest");
            chest.state = new Chest.State { open = true, coins = 3 };
            SaveGame.Set("Quest", new Quest { stage = "find the key" });
            Assert.IsNull(Save());
            Close(chest);
            SaveGame.New();
            Assert.AreEqual("", SaveGame.Get<Quest>("Quest").stage);
            Load();
            chest = Make<Chest>("chest");
            Assert.IsTrue(chest.state.open);
            Assert.AreEqual(3, chest.state.coins);
            Assert.AreEqual("find the key", SaveGame.Get<Quest>("Quest").stage);
        }

        [Test] public void A_closed_scene_keeps_its_state_without_the_disk()
        {
            var chest = Make<Chest>("chest");
            chest.state.open = true;
            Close(chest);
            Assert.IsTrue(Make<Chest>("chest").state.open);
        }

        [Test] public void Objects_of_the_game_before_write_nothing_into_the_new_one()
        {
            var chest = Make<Chest>("chest");
            chest.state.open = true;
            SaveGame.New();
            Close(chest);
            Assert.IsEmpty(SaveGame.Current.Records);
        }

        [Test] public void One_that_has_not_started_keeps_what_was_saved()
        {
            var chest = Make<Chest>("chest");
            chest.state.open = true;
            Close(chest);
            Make<Chest>("chest", start: false).GetComponent<SavedObject>().Call("OnEnable");
            Save();
            StringAssert.Contains("true", SaveGame.Current.Find("chest", "Chest").json);
        }

        [Test] public void Switched_off_stays_off()
        {
            var chest = Make<Chest>("chest");
            chest.gameObject.SetActive(false);
            chest.GetComponent<SavedObject>().Call("OnDisable");
            Assert.IsFalse(Make<Chest>("chest").gameObject.activeSelf);
        }

        [Test] public void What_the_game_destroys_is_gone_or_comes_back_as_new([Values] bool stays)
        {
            var chest = Make<Chest>("chest");
            chest.state.open = true;
            var item = chest.GetComponent<SavedObject>();
            var data = new SerializedObject(item);
            data.FindProperty("staysGone").boolValue = stays;
            data.ApplyModifiedPropertiesWithoutUndo();
            item.Call("OnDisable");
            item.Call("OnDestroy");
            Assert.AreEqual(stays, SaveGame.Current.IsGone("chest"));
            Assert.IsEmpty(SaveGame.Current.Records);
        }

        [Test] public void What_is_marked_gone_stays_until_its_scene_is_opened_again([Values] bool stays)
        {
            var boss = Make<Chest>("boss");
            var item = boss.GetComponent<SavedObject>();
            var data = new SerializedObject(item);
            data.FindProperty("staysGone").boolValue = stays;
            data.ApplyModifiedPropertiesWithoutUndo();
            boss.state.coins = 0;
            item.MarkGone();
            Assert.IsTrue(boss && boss.gameObject.activeSelf);
            Assert.AreEqual(stays, SaveGame.Current.IsGone("boss"));

            Close(boss);
            Assert.IsEmpty(SaveGame.Current.Records, "What is done with leaves no state behind.");
            if (!stays) Assert.AreEqual(7, Make<Chest>("boss").state.coins, "It is back as new.");
        }

        [Test] public void Who_was_marked_gone_in_the_game_before_is_there_in_a_new_one()
        {
            var item = Make<Chest>("boss").GetComponent<SavedObject>();
            SaveGame.New();
            item.MarkGone();
            Assert.IsFalse(SaveGame.Current.IsGone("boss"));
        }

        [Test] public void New_fields_keep_their_initial_value()
        {
            SaveGame.Current.Set("chest", "Chest", "{\"open\":true}");
            Assert.AreEqual(7, Make<Chest>("chest").state.coins);
        }

        [Test] public void Parts_of_an_inner_object_belong_to_it()
        {
            var outer = Make<Chest>("outer");
            var inner = Make<Chest>("inner", outer.transform);
            Assert.AreEqual(1, outer.GetComponent<SavedObject>().Parts.Count);
            Assert.AreSame(inner, inner.GetComponent<SavedObject>().Parts[0].part);
        }

        [Test] public void Two_of_a_kind_are_told_apart()
        {
            var one = Make<Chest>("chest", start: false);
            one.gameObject.AddComponent<Chest>();
            Assert.AreEqual("Chest Chest#2", string.Join(" ", one.GetComponent<SavedObject>().Parts.Select(p => p.key)));
        }

        [Test] public void A_mistake_in_one_component_does_not_cost_the_others()
        {
            var chest = Make<Broken>("chest").gameObject.AddComponent<Chest>();
            typeof(SavedObject).GetField("parts", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(chest.GetComponent<SavedObject>(), null);
            UnityEngine.TestTools.LogAssert.Expect(LogType.Exception, "InvalidOperationException: no");
            Save();
            Assert.NotNull(SaveGame.Current.Find("chest", "Chest"));
        }

        [Test] public void A_damaged_file_is_noticed_and_its_backup_helps()
        {
            SaveGame.Set("Quest", new Quest { stage = "one" });
            Save();
            SaveGame.Set("Quest", new Quest { stage = "two" });
            Save();
            File.WriteAllText(FileOf("1"), File.ReadAllText(FileOf("1")).Replace("two", "six"));
            Assert.IsTrue(SaveGame.Load("1", out string problem, false));
            StringAssert.Contains("damaged", problem);
            Assert.AreEqual("one", SaveGame.Get<Quest>("Quest").stage);
        }

        [Test] public void Damaged_beyond_help_is_refused([Values("", "x", "{}\n{}", "not json\nnot json")] string text)
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(FileOf("1"), text);
            var before = SaveGame.Current;
            Assert.IsFalse(SaveGame.Load("1", out string problem, false));
            StringAssert.Contains("damaged", problem);
            Assert.AreSame(before, SaveGame.Current);
            Assert.DoesNotThrow(() => SaveFiles.List());
        }

        [Test] public void What_was_left_by_a_crash_does_no_harm()
        {
            SaveGame.Set("Quest", new Quest { stage = "one" });
            Save();
            File.WriteAllText(FileOf("1") + ".new", "half a fi");
            Assert.AreEqual(1, SaveFiles.List().Count);
            Load();
            Assert.IsNull(Save());
            Assert.IsFalse(File.Exists(FileOf("1") + ".new"));
        }

        [Test] public void An_old_save_is_brought_up_to_date_step_by_step()
        {
            SaveGame.Set("Quest", new OldQuest { step = 1 });
            Save();
            SaveGame.Version = 3;
            SaveGame.AddUpgrade(1, data => { var record = data.Find("", "Quest"); record.Write(new OldQuest { step = record.Read<OldQuest>().step + 1 }); });
            SaveGame.AddUpgrade(2, data => { var record = data.Find("", "Quest"); record.Write(new Quest { stage = "step " + record.Read<OldQuest>().step }); });
            Assert.AreEqual(3, Load().header.version);
            Assert.AreEqual("step 2", SaveGame.Get<Quest>("Quest").stage);
        }

        [Test] public void A_newer_save_is_refused()
        {
            SaveGame.Version = 2;
            Save();
            SaveGame.Version = 1;
            Assert.IsFalse(SaveGame.Load("1", out string problem, false));
            StringAssert.Contains("newer", problem);
        }

        [Test] public void Many_saves_at_once_end_with_the_last()
        {
            for (int i = 0; i < 20; i++) { SaveGame.Set("Quest", new Quest { stage = "s" + i }); SaveGame.Save("1"); }
            Load();
            Assert.AreEqual("s19", SaveGame.Get<Quest>("Quest").stage);
        }

        [Test] public void The_list_shows_the_latest_first()
        {
            Save("a");
            System.Threading.Thread.Sleep(20);
            Save("b");
            Assert.AreEqual("b a", string.Join(" ", SaveFiles.List().Select(s => s.Name)));
            Assert.AreEqual("Here", SaveFiles.List()[0].Header.title);
            SaveFiles.Delete("b");
            Assert.IsFalse(SaveFiles.Exists("b"));
            Assert.Throws<ArgumentException>(() => SaveFiles.Exists("../b"));
        }

        [Test] public void Before_the_first_save_there_is_nothing_to_delete()
        {
            Assert.IsFalse(Directory.Exists(folder));
            Assert.DoesNotThrow(() => SaveFiles.Delete("a"));
        }

        [Test] public void Gone_and_forgotten()
        {
            SaveGame.Current.SetGone("chest", true);
            Save();
            Assert.IsTrue(Load().IsGone("chest"));
            SaveGame.Current.SetGone("chest", false);
            Assert.IsFalse(SaveGame.Current.IsGone("chest"));
            SaveGame.Current.Set("enemy", "A", "{}");
            SaveGame.Current.Remove(r => r.id == "enemy");
            Assert.IsNull(SaveGame.Current.Find("enemy", "A"));
        }

        [Test] public void Attributes_come_back_whatever_their_order()
        {
            var system = new GameObject("Hero").AddComponent<AbilitySystemComponent>();
            made.Add(system.gameObject);
            system.AddSet(new Pool());
            var saved = system.gameObject.AddComponent<SavedAttributes>();
            var pool = system.GetSet<Pool>();
            system.SetBase(pool.maxHealth, 150f);
            system.SetBase(pool.health, 130f);
            string json = ((ISaved)saved).Write();
            system.SetBase(pool.health, 5f);
            system.SetBase(pool.maxHealth, 100f);
            ((ISaved)saved).Read(json);
            Assert.AreEqual(130f, pool.health.Current);
            Assert.AreEqual(150f, pool.maxHealth.Current);
        }

        [Test] public void Every_object_of_a_scene_gets_its_own_identity()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                SavedObject In(string name) { var item = new GameObject(name); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(item, scene); return item.AddComponent<SavedObject>(); }
                var one = In("one");
                SavedObjectIds.Complete(scene);
                string first = one.Id;
                Assert.AreEqual(32, first.Length);
                EditorUtility.CopySerialized(one, In("two"));
                SavedObjectIds.Complete(scene);
                Assert.AreEqual(first, one.Id);
                Assert.AreEqual(2, SavedObjectIds.In(scene).Select(s => s.Id).Distinct().Count());
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}

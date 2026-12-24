using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using LazyDude.Abilities;
using LazyDude.Gameplay;
using LazyDude.Tags;
using NUnit.Framework;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace LazyDude.Tests
{
    /// <summary>Messages, choosers and surfaces.</summary>
    [NoAutoStaticsCleanup]
    public class GameplayTests
    {
        static readonly GameplayTag Boss = new GameplayTag("Message.Boss"), Died = new GameplayTag("Message.Boss.Died"), Quest = new GameplayTag("Message.Quest");
        readonly List<Object> made = new List<Object>();

        T Make<T>() where T : ScriptableObject { var asset = ScriptableObject.CreateInstance<T>(); made.Add(asset); return asset; }
        GameObject Make(string name) { var thing = new GameObject(name); made.Add(thing); return thing; }
        [TearDown] public void CleanUp() { foreach (var thing in made) if (thing) Object.DestroyImmediate(thing); made.Clear(); }

        #region Messages
        // M1
        [Test] public void AParentChannelHearsItsChildren()
        {
            var heard = new List<string>();
            var owner = Make("owner");
            GameplayMessages.Listen<int>(owner, Boss, (tag, value) => heard.Add($"{tag.ShortName}{value}"));
            GameplayMessages.Listen<int>(owner, Died, value => heard.Add("own" + value));
            GameplayMessages.Send(Died, 3);
            GameplayMessages.Send(Boss, 4);
            GameplayMessages.Send(Quest, 5);
            Assert.That(heard, Is.EqualTo(new[] { "own3", "Died3", "Boss4" }));
        }

        // M2
        [Test] public void AListenerEndsWithItsOwnerOrWhenStopped()
        {
            int heard = 0;
            var owner = Make("owner");
            var stopped = GameplayMessages.Listen<int>(owner, Boss, _ => heard++);
            stopped.Stop();
            var gone = GameplayMessages.Listen<int>(owner, Boss, _ => heard++);
            Object.DestroyImmediate(owner);
            GameplayMessages.Send(Boss, 1);
            Assert.That((heard, stopped.IsListening, gone.IsListening), Is.EqualTo((0, false, false)));
        }

        // M3
        [Test] public void ListenersMayChangeWhileAMessageGoesRound()
        {
            var heard = new List<string>();
            var owner = Make("owner");
            MessageListener second = null;
            GameplayMessages.Listen<int>(owner, Boss, _ =>
            {
                heard.Add("first");
                second.Stop();
                GameplayMessages.Listen<int>(owner, Boss, _ => heard.Add("new"));
                if (heard.Count == 1) GameplayMessages.Send(Quest, 1);
            });
            second = GameplayMessages.Listen<int>(owner, Boss, _ => heard.Add("second"));
            GameplayMessages.Send(Boss, 1);
            Assert.That(heard, Is.EqualTo(new[] { "first" }));
        }

        // M4
        [Test] public void AMistakeDoesNotStopTheOthers()
        {
            int heard = 0;
            var owner = Make("owner");
            GameplayMessages.Listen<int>(owner, Boss, (int _) => throw new System.InvalidOperationException("oops"));
            GameplayMessages.Listen<string>(owner, Boss, _ => heard += 100);
            GameplayMessages.Listen<int>(owner, Boss, _ => heard++);
            LogAssert.Expect(LogType.Exception, new Regex("oops"));
            LogAssert.Expect(LogType.Error, new Regex("for String, but 'Message.Boss' was sent with Int32"));
            GameplayMessages.Send(Boss, 1);
            Assert.That(heard, Is.EqualTo(1));
        }
        #endregion

        #region Chooser
        ChooserTable Table(int rows, params ChooserColumn[] columns)
        {
            var table = Make<ChooserTable>();
            table.columns.AddRange(columns);
            for (int i = 0; i < rows; i++) table.rows.Add(new ChooserTable.Row { name = "row" + i });
            table.Fit();
            return table;
        }

        // H1
        [Test] public void DirectionsAreSlicesOfACircle()
        {
            var column = new DirectionColumn { input = "Angle" };
            var table = Table(4, column);
            column.cells[0] = new DirectionColumn.Cell { from = -45f, to = 45f };
            column.cells[1] = new DirectionColumn.Cell { from = 45f, to = 135f };
            column.cells[2] = new DirectionColumn.Cell { from = -135f, to = -45f };
            column.cells[3] = new DirectionColumn.Cell { from = 135f, to = -135f };
            string At(float angle) => table.Choose(new ChooserInputs().Set("Angle", angle)).Name;
            Assert.That(new[] { At(0f), At(-45f), At(45f), At(134.9f), At(135f), At(180f), At(-180f), At(-135f), At(-45.1f) },
                Is.EqualTo(new[] { "row0", "row0", "row1", "row1", "row3", "row3", "row3", "row2", "row2" }));
        }

        // H2
        [Test] public void TheFirstRowThatFitsWins()
        {
            var speed = new NumberColumn { input = "Speed" };
            var armed = new YesNoColumn { input = "Armed" };
            var tags = new TagsColumn();
            var table = Table(3, speed, armed, tags);
            speed.cells[0] = new NumberColumn.Cell { test = NumberColumn.Test.Between, min = 2f, max = 4f };
            armed.cells[0].answer = YesNoColumn.Answer.Yes;
            speed.cells[1] = new NumberColumn.Cell { test = NumberColumn.Test.From, min = 2f };
            tags.cells[1].none.Add(Boss);
            string At(float value, bool sword, params GameplayTag[] own) => table.Choose(new ChooserInputs { Tags = new GameplayTagContainer(own) }.Set("Speed", value).Set("Armed", sword)).Name;
            Assert.That(new[] { At(2f, true), At(4f, true), At(3f, false), At(3f, false, Died), At(1f, true) }, Is.EqualTo(new[] { "row0", "row1", "row1", "row2", "row2" }));
        }

        // H3
        [Test] public void NearestWinsAndNothingFitsIsNotFound()
        {
            var near = new NearestColumn { input = "Speed" };
            var armed = new YesNoColumn { input = "Armed" };
            var table = Table(3, near, armed);
            (near.cells[0].value, near.cells[1].value, near.cells[2].value) = (1f, 3f, 6f);
            foreach (var cell in armed.cells) cell.answer = YesNoColumn.Answer.Yes;
            Assert.That(table.Choose(new ChooserInputs().Set("Speed", 4.4f).Set("Armed", true)).Name, Is.EqualTo("row1"));
            Assert.That(table.Choose(new ChooserInputs().Set("Speed", 4.4f).Set("Armed", false)).Found, Is.False);
        }

        // H4
        [Test] public void RandomFollowsTheWeightsAndDoesNotRepeat()
        {
            var random = new RandomColumn();
            var table = Table(4, random);
            (random.cells[0].weight, random.cells[1].weight, random.cells[2].weight, random.cells[3].weight) = (1f, 1f, 2f, 0f);
            var inputs = new ChooserInputs();
            var counts = new int[4];
            int before = -1;
            for (int i = 0; i < 4000; i++)
            {
                int row = table.ChooseRow(inputs);
                Assert.That(row, Is.Not.EqualTo(before));
                counts[before = row]++;
            }
            Assert.That(counts[3], Is.Zero);
            Assert.That(counts[2], Is.GreaterThan(counts[0] * 1.2f).And.GreaterThan(counts[1] * 1.2f));
            (random.cells[0].weight, random.cells[1].weight) = (0f, 0f);
            Assert.That((table.ChooseRow(inputs), table.ChooseRow(inputs)), Is.EqualTo((2, 2)), "the only row that is left may repeat");
        }

        // H5
        [Test] public void AResultCanBeAnotherTable()
        {
            var inner = Table(1);
            inner.rows[0].name = "inner";
            var outer = Table(1);
            outer.rows[0].result = inner;
            Assert.That(outer.Choose(new ChooserInputs()).Name, Is.EqualTo("inner"));
            inner.rows[0].result = outer;
            LogAssert.Expect(LogType.Error, new Regex("circle"));
            Assert.That(outer.Choose(new ChooserInputs()).Found, Is.False);
        }

        // H6
        [Test] public void MistakesAreFound()
        {
            var table = Table(2, new DirectionColumn());
            table.rows[1].name = "";
            ((DirectionColumn)table.columns[0]).cells[0].any = true;
            var problems = new List<string>();
            table.Validate(problems);
            Assert.That(problems.Count, Is.EqualTo(3), string.Join("\n", problems));
            LogAssert.Expect(LogType.Error, new Regex("asks for 'Speed'"));
            new ChooserInputs().Get("Speed");
        }
        #endregion

        #region Surfaces
        static readonly GameplayTag Stone = new GameplayTag("Surface.Stone"), Wood = new GameplayTag("Surface.Wood"), Oak = new GameplayTag("Surface.Wood.Oak"), Earth = new GameplayTag("Surface.Earth"), Step = new GameplayTag("Cue.Footstep");

        SurfaceLibrary Surfaces(PhysicsMaterial stone)
        {
            var library = Make<SurfaceLibrary>();
            library.entries = new[] { new SurfaceLibrary.Entry { tag = Stone, materials = new[] { stone } } };
            library.fallback = Earth;
            return library;
        }

        // S1
        [Test] public void AColliderKnowsItsSurface()
        {
            var stone = new PhysicsMaterial("stone");
            made.Add(stone);
            var library = Surfaces(stone);
            var parent = Make("parent");
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube).GetComponent<BoxCollider>();
            box.transform.SetParent(parent.transform);
            Assert.That(library.At(box, Vector3.zero), Is.EqualTo(Earth));
            box.sharedMaterial = stone;
            Assert.That(library.At(box, Vector3.zero), Is.EqualTo(Stone));
            parent.AddComponent<SurfaceOverride>().Surface = Wood;
            Assert.That(library.At(box, Vector3.zero), Is.EqualTo(Wood));
        }

        // S2
        [Test] public void TerrainUsesTheLayerPaintedThere()
        {
            TerrainLayer Layer(string name) { var layer = new TerrainLayer { name = name }; made.Add(layer); return layer; }
            var (grass, rock) = (Layer("grass"), Layer("rock"));
            var data = new TerrainData { alphamapResolution = 16, size = new Vector3(16f, 1f, 16f), terrainLayers = new[] { grass, rock } };
            made.Add(data);
            var weights = new float[16, 16, 2];
            for (int y = 0; y < 16; y++) for (int x = 0; x < 16; x++) weights[y, x, x < 8 ? 0 : 1] = 1f;
            data.SetAlphamaps(0, 0, weights);
            var ground = Terrain.CreateTerrainGameObject(data);
            made.Add(ground);
            ground.transform.position = new Vector3(500f, 0f, 500f);
            Physics.SyncTransforms();
            var library = Surfaces(null);
            library.entries = new[] { new SurfaceLibrary.Entry { tag = Stone, terrainLayers = new[] { rock } } };
            Assert.That(library.Below(new Vector3(503f, 0f, 505f), out _, out var left), Is.True);
            Assert.That(library.Below(new Vector3(513f, 0f, 505f), out _, out var right), Is.True);
            Assert.That((left, right), Is.EqualTo((Earth, Stone)));
            Assert.That(library.Below(new Vector3(513f, 5f, 505f), out _, out var air), Is.False);
            Assert.That(air.IsValid, Is.False);
        }

        // S3
        [Test] public void CuesPreferTheSurface()
        {
            var library = Make<GameplayCueLibrary>();
            GameplayCueLibrary.Entry Entry(GameplayTag tag, GameplayTag surface) => new GameplayCueLibrary.Entry { tag = tag, surface = surface };
            library.entries = new[] { Entry(Step, default), Entry(Step, Wood), Entry(new GameplayTag("Cue.Footstep.Hard"), Stone) };
            int At(string cue, GameplayTag surface) => System.Array.IndexOf(library.entries, library.Find(new GameplayTag(cue), surface));
            Assert.That(new[] { At("Cue.Footstep", default), At("Cue.Footstep", Stone), At("Cue.Footstep", Oak), At("Cue.Footstep.Hard", Stone), At("Cue.Footstep.Hard", Oak), At("Cue.Footstep.Hard", Earth) },
                Is.EqualTo(new[] { 0, 0, 1, 2, 1, 0 }));
            var problems = new List<string>();
            library.Validate(problems);
            Assert.That(problems.Count(p => p.Contains("surface library")), Is.EqualTo(2));
        }
        #endregion
    }
}

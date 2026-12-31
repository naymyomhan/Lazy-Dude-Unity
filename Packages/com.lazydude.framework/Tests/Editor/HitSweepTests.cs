using System;
using System.Collections.Generic;
using LazyDude.Animation;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LazyDude.Tests
{
    /// <summary>What a blade touches on its way, and that windows which overlap are one blow.</summary>
    public class HitSweepTests
    {
        class Handler : ISweepHandler
        {
            public readonly List<string> hits = new List<string>();
            public Action onHit;
            public bool dodges;

            public SweepAnswer Touch(in SweepTouch touch)
            {
                if (touch.Blow.Has(touch.Collider)) return SweepAnswer.GoesOn;
                if (dodges) return SweepAnswer.PassesThrough;
                touch.Blow.Add(touch.Collider);
                Vector3 way = touch.WayAt(touch.Point);
                hits.Add($"{touch.Collider.name} {(way.x > 0.01f ? "to the right" : way.x < -0.01f ? "to the left" : "standing")}");
                onHit?.Invoke();
                return SweepAnswer.Hits;
            }
        }

        static readonly Vector3 Origin = new Vector3(7000f, 0f, 7000f);

        readonly List<Object> made = new List<Object>();
        HitSweeps sweeps;
        Transform blade;
        AnimatorGraph graph;

        T Keep<T>(T item) where T : Object { made.Add(item); return item; }

        [SetUp] public void Make()
        {
            var controller = Keep(new AnimatorController());
            controller.AddLayer("Base");
            controller.layers[0].stateMachine.AddState("Idle").motion = Keep(new AnimationClip());
            var body = Keep(new GameObject("Swordsman"));
            body.transform.position = Origin;
            body.AddComponent<Animator>().runtimeAnimatorController = controller;
            graph = body.AddComponent<AnimatorGraph>();
            var player = body.AddComponent<MontagePlayer>();
            var serialized = new SerializedObject(player);
            serialized.FindProperty("graph").objectReferenceValue = graph;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            blade = new GameObject("Blade").transform;
            blade.SetParent(body.transform, false);
            sweeps = new HitSweeps(player, 1);
            Dummy("Dummy", 0f);
        }

        [TearDown] public void Clean()
        {
            if (graph.Graph.IsValid()) graph.Graph.Destroy();
            foreach (var item in made) if (item) Object.DestroyImmediate(item);
            made.Clear();
        }

        void Dummy(string name, float x)
        {
            var dummy = Keep(new GameObject(name));
            dummy.transform.position = Origin + new Vector3(x, 0f, 1f);
            dummy.AddComponent<SphereCollider>().radius = 0.1f;
        }

        HitArea Edge(float radius = 0.1f, float size = 1f) => new HitArea(HumanBodyBones.RightHand, blade, blade.position, blade.position + Vector3.forward * 1.5f, radius, size);

        // The blade is so far to the side at the end of a frame.
        void Frame(float x, float dt = 0.02f) { blade.position = Origin + Vector3.right * x; sweeps.Tick(dt); }

        [Test] public void NothingBetweenTwoFramesIsJumpedOver()
        {
            var handler = new Handler();
            Frame(-3f);
            sweeps.Begin(Edge(), handler, 0f);
            Frame(-2.9f);
            Assert.That(handler.hits, Is.Empty);
            Frame(3f);
            Assert.That(handler.hits, Is.EqualTo(new[] { "Dummy to the right" }));
        }

        [Test] public void OneBlowHitsOnceAndWindowsThatOverlapAreOne()
        {
            var handler = new Handler();
            Frame(0f);
            var first = sweeps.Begin(Edge(), handler, 0f);
            Assert.That(sweeps.CurrentBlow(), Is.SameAs(sweeps.CurrentBlow()));
            sweeps.Begin(Edge(0.2f), handler, 0f);
            Frame(0.01f); Frame(0f);
            Assert.That(handler.hits, Has.Count.EqualTo(1));
            sweeps.End(first, 1f);
            sweeps.Stop();
            Assert.That(sweeps.IsOpen, Is.False);
            sweeps.Begin(Edge(), handler, 0f);
            Frame(0f);
            Assert.That(handler.hits, Has.Count.EqualTo(2), "a new window is a new blow");
        }

        [Test] public void AWindowThatClosesIsSweptToItsEnd()
        {
            var handler = new Handler();
            Frame(-3f);
            var window = sweeps.Begin(Edge(), handler, 0f);
            Frame(-3f);
            sweeps.End(window, 0.25f);
            Frame(3f);
            Assert.That(handler.hits, Is.Empty, "it closed on the way");
            Assert.That(sweeps.IsOpen, Is.False);
        }

        [Test] public void AHitThatEndsTheAttackEndsItsWindows()
        {
            Dummy("Second", 1f);
            var handler = new Handler { onHit = () => sweeps.Stop() };
            Frame(-3f);
            sweeps.Begin(Edge(), handler, 0f);
            Frame(-3f); Frame(3f);
            Assert.That(handler.hits, Is.EqualTo(new[] { "Dummy to the right" }));
        }

        [Test] public void WhoeverDodgesIsHitWhenThatEnds()
        {
            var handler = new Handler { dodges = true };
            Frame(0f);
            sweeps.Begin(Edge(), handler, 0f);
            Frame(0f);
            Assert.That(handler.hits, Is.Empty);
            handler.dodges = false;
            Frame(0f);
            Assert.That(handler.hits, Has.Count.EqualTo(1));
        }

        [Test] public void NothingIsHitWhileTimeStandsStill()
        {
            var handler = new Handler();
            Frame(0f);
            sweeps.Begin(Edge(), handler, 0f);
            Frame(0f, 0f);
            Assert.That(handler.hits, Is.Empty);
        }

        [Test] public void TheAreaGrowsWithTheCharacter() => Assert.That(Edge(0.2f, 1.5f).Radius, Is.EqualTo(0.3f).Within(1e-5f));
    }
}

// Makes the data of the Arena sample: effects, abilities, montages, AI, and the two characters.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LazyDude;
using LazyDude.Abilities;
using LazyDude.AI;
using LazyDude.Animation;
using LazyDude.Animation.EditorTools;
using LazyDude.Gameplay;
using LazyDude.Samples;
using LazyDude.Saving;
using LazyDude.Tags;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class ArenaData
{
    const string Data = ArenaModel.Root + "/Data", Art = ArenaModel.Art;
    public const string Prefabs = ArenaModel.Root + "/Prefabs";

    public static T Asset<T>(string name, Action<T> fill, string folder = Data) where T : ScriptableObject
    {
        string path = $"{folder}/{name}.asset"; var a = AssetDatabase.LoadAssetAtPath<T>(path);
        if (!a) AssetDatabase.CreateAsset(a = ScriptableObject.CreateInstance<T>(), path);
        else { var fresh = ScriptableObject.CreateInstance<T>(); fresh.name = a.name; EditorUtility.CopySerialized(fresh, a); UnityEngine.Object.DestroyImmediate(fresh); }
        fill(a); EditorUtility.SetDirty(a); return a;
    }
    public static T Get<T>(string name, string folder = Data) where T : UnityEngine.Object => AssetDatabase.LoadAssetAtPath<T>($"{folder}/{name}.asset") ?? throw new Exception("missing " + name);
    static AnimationClip Clip(string n) => AssetDatabase.LoadAssetAtPath<AnimationClip>($"{Art}/Clips/{n}.anim") ?? throw new Exception("no clip " + n);
    static AudioClip[] Sounds(params string[] n) => n.Select(x => AssetDatabase.LoadAssetAtPath<AudioClip>($"{Art}/{x}.wav") ?? throw new Exception("no sound " + x)).ToArray();
    static GameplayTagContainer T(params GameplayTag[] t) => new GameplayTagContainer(t);
    static GameplayTagQuery None(params GameplayTag[] t) => new GameplayTagQuery { none = T(t) };
    static GameplayTagQuery All(params GameplayTag[] t) => new GameplayTagQuery { all = T(t) };
    static GameplayAttribute A(string field) => GameplayAttribute.Of<FighterStats>(field);
    static EffectModifier Add(string field, EffectMagnitude by) => new EffectModifier { attribute = A(field), operation = ModifierOperation.Add, magnitude = by };

    public static void Set(UnityEngine.Object o, params (string field, object value)[] values)
    {
        var s = new SerializedObject(o);
        foreach (var (field, value) in values)
        {
            var p = s.FindProperty(field) ?? throw new Exception($"{o.GetType().Name} has no {field}");
            switch (value)
            {
                case UnityEngine.Object r: p.objectReferenceValue = r; break;
                case UnityEngine.Object[] l: p.arraySize = l.Length; for (int i = 0; i < l.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = l[i]; break;
                case float f: p.floatValue = f; break;
                case int i: p.intValue = i; break;
                case bool b: p.boolValue = b; break;
                case string t: p.stringValue = t; break;
                case string[] l: p.arraySize = l.Length; for (int i = 0; i < l.Length; i++) p.GetArrayElementAtIndex(i).stringValue = l[i]; break;
                case Vector2 v: p.vector2Value = v; break;
                case Vector3 v: p.vector3Value = v; break;
                default: p.boxedValue = value; break;
            }
        }
        s.ApplyModifiedPropertiesWithoutUndo();
    }

    static MontageSection Section(string name, string clip, float rate, params AnimNotify[] notifies)
    { var c = Clip(clip); return new MontageSection { name = name, clip = c, length = c.length, rate = rate, notifies = notifies.OrderBy(n => n.time).ToArray() }; }
    static AnimNotify Event(float t, GameplayTag tag) => new EventNotify { time = t, tag = tag };
    static AnimNotify Cue(float t, GameplayTag tag) => new CueNotify { time = t, cue = tag };
    static AnimNotify Warp(float from, float to, float max) => new MotionWarpWindow { time = from, duration = to - from, target = "Enemy", rotation = WarpRotation.MatchTarget, maxTurnRate = 500, maxDistance = max };

    public static ParticleSystem Particles(string name, Color color, Action<ParticleSystem> fill, bool additive = true)
    {
        var go = new GameObject(name); var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main; main.startColor = color; main.playOnAwake = true; fill(ps);
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = Spark(additive);
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{Prefabs}/{name}.prefab"); UnityEngine.Object.DestroyImmediate(go); return prefab.GetComponent<ParticleSystem>();
    }
    static Material Spark(bool additive)
    {
        var m = ArenaModel.Mat(additive ? "Glow" : "Smoke", Color.white, map: "Dot", shader: "Universal Render Pipeline/Particles/Unlit");
        m.SetFloat("_Surface", 1); m.SetFloat("_Blend", additive ? 2 : 0); m.SetFloat("_ZWrite", 0);
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
        m.SetFloat("_SrcBlendAlpha", 1); m.SetFloat("_DstBlendAlpha", additive ? 1 : 10); m.SetOverrideTag("RenderType", "Transparent"); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 3000; return m;
    }

    public static string Make()
    {
        foreach (var f in new[] { Data, Prefabs }) Directory.CreateDirectory(f); AssetDatabase.Refresh();
        var db = Get<AnimationDatabase>("ArenaClips", Art);

        #region What things look and sound like
        var sparks = Particles("Sparks", new Color(1f, .62f, .25f), ps =>
        {
            var m = ps.main; m.duration = .3f; m.loop = false; m.startLifetime = new ParticleSystem.MinMaxCurve(.15f, .45f); m.startSpeed = new ParticleSystem.MinMaxCurve(2f, 7f); m.startSize = new ParticleSystem.MinMaxCurve(.02f, .05f); m.gravityModifier = 1.4f; m.simulationSpace = ParticleSystemSimulationSpace.World;
            var e = ps.emission; e.rateOverTime = 0; e.SetBursts(new[] { new ParticleSystem.Burst(0, 26) }); var s = ps.shape; s.shapeType = ParticleSystemShapeType.Sphere; s.radius = .03f;
            var r = ps.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = .05f; r.lengthScale = 1.5f;
        });
        var glow = Particles("HealGlow", new Color(1f, .72f, .3f, .7f), ps =>
        {
            var m = ps.main; m.duration = .8f; m.loop = false; m.startLifetime = new ParticleSystem.MinMaxCurve(.6f, 1.2f); m.startSpeed = 0; m.startSize = new ParticleSystem.MinMaxCurve(.03f, .08f); m.gravityModifier = -.12f; m.simulationSpace = ParticleSystemSimulationSpace.World;
            var e = ps.emission; e.rateOverTime = 45; var s = ps.shape; s.shapeType = ParticleSystemShapeType.Circle; s.radius = .4f;
            var c = ps.colorOverLifetime; c.enabled = true; c.color = Fade();
        });
        var cues = Asset<GameplayCueLibrary>("Cues", l => l.entries = new[]
        {
            new GameplayCueLibrary.Entry { tag = ArenaTags.CueHit, actions = new CueAction[] { new ParticleCue { effect = sparks }, new SoundCue { sound = new OneShotSound { clips = Sounds("Hit_1", "Hit_2", "Hit_3"), volume = .8f, pitchVariation = .06f } } } },
            new GameplayCueLibrary.Entry { tag = ArenaTags.CueSwing, actions = new CueAction[] { new SoundCue { sound = new OneShotSound { clips = Sounds("Swing_1", "Swing_2"), volume = .7f, pitchVariation = .08f, maxDistance = 25 } } } },
            new GameplayCueLibrary.Entry { tag = ArenaTags.CueHeal, actions = new CueAction[] { new ParticleCue { effect = glow }, new SoundCue { sound = new OneShotSound { clips = Sounds("Heal"), volume = .5f } } } },
            new GameplayCueLibrary.Entry { tag = ArenaTags.CueStep, actions = new CueAction[] { new SoundCue { sound = new OneShotSound { clips = Sounds("Step_1", "Step_2", "Step_3"), volume = .22f, pitchVariation = .1f, maxDistance = 18 } } } },
        });
        #endregion

        #region Effects
        var hit = Asset<GameplayEffect>("Effect_Hit", e => { e.modifiers = new[] { Add("health", new EffectMagnitude(ArenaTags.Damage)) }; e.applicationTags = None(ArenaTags.Invulnerable); e.cues = T(ArenaTags.CueHit); });
        var stab = Asset<GameplayEffect>("Effect_Stab", e => { e.modifiers = new[] { Add("health", new EffectMagnitude(ArenaTags.Damage)) }; e.cues = T(ArenaTags.CueHit); });
        var heal = Asset<GameplayEffect>("Effect_Heal", e => { e.modifiers = new[] { Add("health", 50f) }; e.cues = T(ArenaTags.CueHeal); });
        var breath = Asset<GameplayEffect>("Effect_Breath", e => { e.duration = EffectDuration.Infinite; e.period = .1f; e.modifiers = new[] { Add("stamina", 3.5f) }; e.ongoingTags = None(ArenaTags.Attack, ArenaTags.Dodge, ArenaTags.Dead); });
        GameplayEffect Cost(string n, string field, float amount) => Asset<GameplayEffect>("Cost_" + n, e => e.modifiers = new[] { Add(field, -amount) });
        var costAttack = Cost("Attack", "stamina", 20); var costDodge = Cost("Dodge", "stamina", 24); var costHeal = Cost("Heal", "sips", 1);
        var pause = Asset<GameplayEffect>("Cooldown_Attack", e => { e.duration = EffectDuration.HasDuration; e.seconds = 2.2f; e.grantedTags = T(ArenaTags.AttackPause); });
        #endregion

        #region Montages
        SwordSwing Swing(float from, float to, float damage, bool down = false) => new SwordSwing { time = from, duration = to - from, effect = hit, damage = damage, knocksDown = down, impulse = down ? 90 : 45 };
        MontageAsset Blows(string name, float r1, float r2, float r3, float reach, float damage) => Asset<MontageAsset>(name, m =>
        {
            m.blendIn = .12f; m.blendOut = .3f;
            m.sections = new[]
            {
                Section("Right", "Slash_1", r1, Warp(.12f, .33f, reach), Cue(.25f, ArenaTags.CueSwing), Swing(.29f, .47f, damage), Event(.56f, ArenaTags.Recover)),
                Section("Left", "Slash_2", r2, Warp(.1f, .3f, reach), Cue(.22f, ArenaTags.CueSwing), Swing(.26f, .44f, damage), Event(.54f, ArenaTags.Recover)),
                Section("Above", "Slash_3", r3, Warp(.24f, .48f, reach), Cue(.38f, ArenaTags.CueSwing), Swing(.42f, .56f, damage * 1.6f, true), Event(.82f, ArenaTags.Recover)),
            };
        });
        var blows = Blows("Montage_Attack", 1f, 1f, 1f, 1.9f, 18f); var enemyBlows = Blows("Montage_GuardAttack", .72f, .8f, .72f, 1.7f, 16f);
        var dodge = Asset<MontageAsset>("Montage_Dodge", m => { m.blendIn = .08f; m.blendOut = .25f; m.sections = new[] { Section("Dodge", "Dodge", 1f, new TagWindowNotify { time = .03f, duration = .36f, tags = T(ArenaTags.Invulnerable) }, new CueNotify { time = .38f, cue = ArenaTags.CueStep, onGround = true }, Event(.5f, ArenaTags.Recover)) }; });
        var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(Data + "/UpperBody.mask"); if (!mask) AssetDatabase.CreateAsset(mask = new AvatarMask(), Data + "/UpperBody.mask");
        foreach (AvatarMaskBodyPart part in Enumerable.Range(0, (int)AvatarMaskBodyPart.LastBodyPart)) mask.SetHumanoidBodyPartActive(part, part is AvatarMaskBodyPart.Body or AvatarMaskBodyPart.Head or AvatarMaskBodyPart.LeftArm or AvatarMaskBodyPart.RightArm); EditorUtility.SetDirty(mask);
        var drink = Asset<MontageAsset>("Montage_Drink", m => { m.mask = mask; m.blendIn = .15f; m.blendOut = .25f; m.sections = new[] { Section("Drink", "Drink", 1f, Event(.62f, ArenaTags.Act)) }; });
        var getUp = Asset<MontageAsset>("Montage_GetUp", m => { m.blendIn = 0; m.sections = new[] { Section("Back", "GetUp_Back", 1f), Section("Front", "GetUp_Front", 1f) }; });
        var backstab = Asset<MontageAsset>("Montage_Backstab", m => { m.blendIn = .1f; m.sections = new[] { Section("Attacker", "Stab", 1f, Cue(.34f, ArenaTags.CueSwing), Event(.45f, ArenaTags.Act)), Section("Victim", "Stabbed", 1f) }; });
        var sit = Asset<MontageAsset>("Montage_Sit", m => { m.blendIn = .2f; m.blendOut = .5f; m.sections = new[] { Section("Sit Down", "SitDown", 1f), Section("Sit", "Sit", 1f) }; m.sections[0].next = m.sections[1].next = "Sit"; });
        #endregion

        foreach (var m in new[] { blows, enemyBlows, dodge, drink, getUp, backstab, sit }) { m.previewCharacter = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "/Dummy.prefab"); EditorUtility.SetDirty(m); }

        #region Abilities
        MontageAbility Move(string name, GameplayTag tag, MontageAsset montage, GameplayEffect cost, bool overdraw, params (string, object)[] more)
        {
            var a = Asset<MontageAbility>(name, x => { x.assetTags = T(tag); x.ownedTags = T(tag); x.activationTags = None(ArenaTags.Ability); x.cost = cost; x.costMayOverdraw = overdraw; });
            Set(a, more.Prepend(("montage", montage)).ToArray()); return a;
        }
        var combo = new[] { "Right", "Left", "Above" };
        var attack = Move("Ability_Attack", ArenaTags.Attack, blows, costAttack, true, ("combo", combo), ("reach", 3.4f));
        var enemyAttack = Move("Ability_GuardAttack", ArenaTags.Attack, enemyBlows, null, false, ("combo", combo), ("reach", 3.4f), ("comboTime", 6f), ("followsStick", false)); enemyAttack.cooldown = pause; EditorUtility.SetDirty(enemyAttack);
        var dodgeA = Move("Ability_Dodge", ArenaTags.Dodge, dodge, costDodge, true);
        var healA = Move("Ability_Heal", ArenaTags.Heal, drink, costHeal, false, ("effect", heal), ("followsStick", false));
        var pair = Asset<PairedAnimation>("Backstab", p => { p.roles = new List<PairedRole> { new PairedRole { name = "Attacker", montage = backstab, section = "Attacker", position = Vector3.back }, new PairedRole { name = "Victim", montage = backstab, section = "Victim" } }; p.maxDistance = 1.7f; p.maxAngle = 55; });
        var stabA = Asset<BackstabAbility>("Ability_Backstab", x => { x.assetTags = T(ArenaTags.Backstab); x.ownedTags = T(ArenaTags.Backstab); x.activationTags = None(ArenaTags.Ability); }); Set(stabA, ("scene", pair), ("hit", stab));
        var chooser = Asset<ChooserTable>("Chooser_GetUp", c =>
        {
            c.rows = new List<ChooserTable.Row> { new ChooserTable.Row { result = getUp, name = "Front" }, new ChooserTable.Row { result = getUp, name = "Back" } };
            var column = new YesNoColumn { input = "FaceDown" }; c.columns = new List<ChooserColumn> { column }; c.Fit(); column.cells[0].answer = YesNoColumn.Answer.Yes; column.cells[1].answer = YesNoColumn.Answer.No;
        });
        #endregion

        #region What the guards think
        var circle = Asset<EnvironmentQuery>("Query_Circle", q => { q.points = new RingGenerator { around = QuerySubject.Target, innerRadius = 2.7f, outerRadius = 3.6f, rings = 2, pointsPerRing = 14 }; q.tests = new List<QueryTest> { new DistanceTest { from = QuerySubject.Self, min = .8f, max = 5, best = 1.8f }, new SpacingTest { others = All(ArenaTags.TeamGuards), min = 1.4f, enough = 3 }, new SightTest(), new PathTest { maxLength = 8 } }; q.choice = .4f; });
        var stroll = Asset<EnvironmentQuery>("Query_Stroll", q => { q.points = new RingGenerator { around = QuerySubject.Self, innerRadius = 2.5f, outerRadius = 5, rings = 2, pointsPerRing = 10, towardsOther = false }; q.tests = new List<QueryTest> { new PathTest { maxLength = 8 } }; q.choice = 0; });
        var tree = Asset<StateTree>("Tree_Guard", t =>
        {
            StateTransition Over(TransitionTrigger when = TransitionTrigger.Completed, params StateCondition[] c) => new StateTransition { trigger = when, target = TransitionTarget.StartOver, conditions = c.ToList() };
            TagsCondition Pause(bool not) => new TagsCondition { tags = All(ArenaTags.AttackPause), not = not };
            TagsCondition Lying(bool not) => new TagsCondition { of = QuerySubject.Target, tags = All(ArenaTags.Down), not = not };
            var fight = t.Add("Fight"); fight.conditions.Add(new HasTargetCondition()); fight.transitions.Add(Over(TransitionTrigger.WhileActive, new HasTargetCondition { not = true }));
            var strike = t.Add("Strike", fight); strike.conditions.AddRange(new StateCondition[] { new TargetDistanceCondition { max = 2.7f }, Pause(true), Lying(true) }); strike.tasks.Add(new ActivateAbilityTask { ability = ArenaTags.Attack }); strike.transitions.Add(Over());
            var around = t.Add("Circle", fight); around.conditions.AddRange(new StateCondition[] { new TargetDistanceCondition { max = 4.6f }, new AnyOfCondition { conditions = { Pause(false), Lying(false) } } }); around.tasks.AddRange(new StateTask[] { new MoveTask { place = new QueryPlace { query = circle }, acceptance = .1f, follow = 0 }, new FaceTargetTask { keepLooking = true } }); around.transitions.AddRange(new[] { Over(), Over(TransitionTrigger.WhileActive, Pause(true), Lying(true)) });
            var chase = t.Add("Chase", fight); chase.tasks.AddRange(new StateTask[] { new MoveTask { acceptance = 1.3f }, new FaceTargetTask { keepLooking = true } }); chase.transitions.AddRange(new[] { Over(), Over(TransitionTrigger.WhileActive, new TargetDistanceCondition { max = 2.6f }, Pause(true)) });
            var rest = t.Add("Rest"); rest.transitions.AddRange(new[] { Over(), Over(TransitionTrigger.WhileActive, new HasTargetCondition()) });
            var place = t.Add("Take A Place", rest); place.conditions.Add(new CooldownCondition { seconds = 3 }); place.tasks.Add(new UseSmartObjectTask { radius = 18 });
            var walk = t.Add("Stroll", rest); walk.conditions.Add(new ChanceCondition { chance = .6f }); walk.tasks.Add(new MoveTask { place = new QueryPlace { query = stroll }, acceptance = .1f, follow = 0 });
            var wait = t.Add("Look Around", rest); wait.tasks.Add(new WaitTask { seconds = 2, deviation = 1 });
        });
        #endregion

        #region Characters
        var controllerPath = Data + "/Fighter.controller"; AssetDatabase.DeleteAsset(controllerPath); var controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
        controller.AddParameter("Forward", AnimatorControllerParameterType.Float); controller.AddParameter("Right", AnimatorControllerParameterType.Float);
        controller.CreateBlendTreeInController("Locomotion", out var blend); blend.blendType = BlendTreeType.FreeformDirectional2D; blend.blendParameter = "Right"; blend.blendParameterY = "Forward";
        foreach (var (n, x, y) in new (string, float, float)[] { ("Idle", 0, 0), ("Walk_F", 0, 1.5f), ("Walk_B", 0, -1.5f), ("Walk_L", -1.5f, 0), ("Walk_R", 1.5f, 0), ("Run_F", 0, 4.2f) }) blend.AddChild(Clip(n), new Vector2(x, y));

        GameObject Character(string name, bool enemy, GameplayTag team, Action<GameObject> more, params StartupAbility[] abilities)
        {
            var go = new GameObject(name) { layer = 2 }; var body = ArenaModel.Build(enemy); body.transform.SetParent(go.transform, false); var an = body.GetComponent<Animator>(); an.runtimeAnimatorController = controller;
            var cc = go.AddComponent<CharacterController>(); cc.height = 1.8f; cc.radius = .32f; cc.center = Vector3.up * .92f; cc.stepOffset = .3f; cc.skinWidth = .02f; cc.excludeLayers = 1 << 1;
            var asc = go.AddComponent<AbilitySystemComponent>(); var montages = go.AddComponent<MontagePlayer>(); go.AddComponent<ActorClock>();
            var graph = body.AddComponent<AnimatorGraph>(); var inert = body.AddComponent<PoseInertializer>(); var warp = body.AddComponent<MotionWarping>(); var events = body.AddComponent<ClipEvents>();
            var reaction = body.AddComponent<HitReaction>(); var look = body.AddComponent<LookAt>(); var ragdoll = body.AddComponent<Ragdoll>(); RagdollBuilder.Build(ragdoll, 85);
            foreach (var rb in body.GetComponentsInChildren<Rigidbody>()) rb.gameObject.layer = 1;   // bodies that lie around block nobody; a sample cannot add a layer of its own
            Set(montages, ("graph", graph), ("database", db), ("inertializer", inert)); Set(warp, ("montages", montages));
            asc.AddSet(new FighterStats()); Set(asc, ("startupEffects", new UnityEngine.Object[] { breath }), ("cueLibrary", cues));
            var s = new SerializedObject(asc); var list = s.FindProperty("startupAbilities"); list.arraySize = abilities.Length; for (int i = 0; i < abilities.Length; i++) list.GetArrayElementAtIndex(i).boxedValue = abilities[i]; s.ApplyModifiedPropertiesWithoutUndo();
            var fighter = go.AddComponent<Fighter>(); var all = body.GetComponentsInChildren<Transform>();
            Set(fighter, ("graph", graph), ("warping", warp), ("hitReaction", reaction), ("ragdoll", ragdoll), ("look", look), ("clipEvents", events), ("bladeStart", all.First(x => x.name == "BladeStart")), ("bladeEnd", all.First(x => x.name == "BladeEnd")), ("getUp", chooser), ("tags", T(team)), ("walkSpeed", 1.5f), ("runSpeed", 4.2f));
            Set(go.AddComponent<PerceptionTarget>()); more(go);
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{Prefabs}/{name}.prefab"); UnityEngine.Object.DestroyImmediate(go); return prefab;
        }
        StartupAbility Start(GameplayAbility a, GameplayTag input = default) => new StartupAbility { ability = a, input = input };
        Character("Player", false, ArenaTags.TeamPlayer, go => { go.AddComponent<ArenaPlayer>(); go.AddComponent<SavedObject>(); go.AddComponent<SavedTransform>(); go.AddComponent<SavedAttributes>(); },
            Start(stabA, ArenaTags.InputAttack), Start(attack, ArenaTags.InputAttack), Start(dodgeA, ArenaTags.InputDodge), Start(healA, ArenaTags.InputHeal));
        Character("Guard", true, ArenaTags.TeamGuards, go =>
        {
            var p = go.AddComponent<Perception>(); var s = new SerializedObject(p); s.FindProperty("whom").boxedValue = new GameplayTagQuery { all = T(ArenaTags.TeamPlayer), none = T(ArenaTags.Dead) }; var senses = s.FindProperty("senses"); var wanted = new PerceptionSense[] { new SightSense { radius = 13, loseRadius = 18, halfAngle = 65 }, new HearingSense(), new DamageSense() };
            senses.arraySize = wanted.Length; for (int i = 0; i < wanted.Length; i++) senses.GetArrayElementAtIndex(i).managedReferenceValue = wanted[i]; s.ApplyModifiedPropertiesWithoutUndo();
            Set(go.AddComponent<StateTreeRunner>(), ("tree", tree)); go.AddComponent<ArenaEnemy>();
        }, Start(enemyAttack));
        #endregion
        AssetDatabase.SaveAssets();
        return "data and characters made";
    }

    public static ParticleSystem.MinMaxGradient Fade()
    {
        var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .2f), new GradientAlphaKey(0, 1) }); return g;
    }
}

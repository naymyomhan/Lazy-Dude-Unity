// Makes the animation clips of the Arena sample: poses are worked out with two-bone IK and written as Humanoid muscles.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LazyDude.Animation;
using LazyDude.Animation.EditorTools;
using UnityEditor;
using UnityEngine;

public static class ArenaClips
{
    const string Dir = ArenaModel.Art + "/Clips"; const float Fps = 30;

    /// A pose in metres from where the character stood when the clip began; `root` is how far it has gone since.
    class P
    {
        public float t, root;
        public Vector3 hips = new Vector3(0, .86f, 0), hipsE = new Vector3(4, 18, 0), chestE = new Vector3(8, 26, 0), headE = new Vector3(4, 4, 0);
        public Vector3 rh = new Vector3(.27f, 1.0f, .24f), blade = new Vector3(-.18f, .62f, .76f), lh = new Vector3(-.23f, 1.08f, .27f);
        public Vector3 lf = new Vector3(-.13f, .08f, .2f), rf = new Vector3(.14f, .08f, -.18f), lfE = new Vector3(0, -4, 0), rfE = new Vector3(0, 38, 0);
        public P At(float time, Action<P> change = null) { var c = (P)MemberwiseClone(); c.t = time; change?.Invoke(c); return c; }
        public float[] Flat() => new[] { hips, hipsE, chestE, headE, rh, blade, lh, lf, rf, lfE, rfE }.SelectMany(v => new[] { v.x, v.y, v.z }).Append(root).ToArray();
        public static P From(float[] f) { Vector3 v(int i) => new Vector3(f[i * 3], f[i * 3 + 1], f[i * 3 + 2]); return new P { hips = v(0), hipsE = v(1), chestE = v(2), headE = v(3), rh = v(4), blade = v(5), lh = v(6), lf = v(7), rf = v(8), lfE = v(9), rfE = v(10), root = f[33] }; }
    }

    static Func<float, P> Through(params P[] keys)
    {
        var curves = Enumerable.Range(0, 34).Select(c =>
        {
            var curve = new AnimationCurve(keys.Select(k => new Keyframe(k.t, k.Flat()[c])).ToArray());
            for (int i = 0; i < curve.length; i++) { AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto); AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto); }
            return curve;
        }).ToArray();
        return t => P.From(curves.Select(c => c.Evaluate(t)).ToArray());
    }

    #region Posing
    static Transform B(Animator a, HumanBodyBones b) => a.GetBoneTransform(b);
    static Quaternion Axes(Vector3 x, Vector3 y) { x.Normalize(); y = (y - x * Vector3.Dot(x, y)).normalized; return Quaternion.LookRotation(Vector3.Cross(x, y), y); }

    static Vector3 Joint(Vector3 from, ref Vector3 to, float a, float b, Vector3 pole)
    {
        Vector3 way = to - from; float d = Mathf.Clamp(way.magnitude, Mathf.Abs(a - b) + .01f, (a + b) * .998f); way.Normalize(); to = from + way * d;
        float along = (a * a - b * b + d * d) / (2 * d); pole = (pole - way * Vector3.Dot(pole, way)).normalized;
        return from + way * along + pole * Mathf.Sqrt(Mathf.Max(0, a * a - along * along));
    }

    static void Apply(Animator an, P p)
    {
        Vector3 travel = Vector3.forward * p.root;
        Transform hips = B(an, HumanBodyBones.Hips), spine = B(an, HumanBodyBones.Spine), chest = B(an, HumanBodyBones.Chest), neck = B(an, HumanBodyBones.Neck), head = B(an, HumanBodyBones.Head);
        Quaternion h = Quaternion.Euler(p.hipsE), c = Quaternion.Euler(p.chestE), k = Quaternion.Euler(p.headE);
        hips.position = p.hips - travel; hips.rotation = h; spine.rotation = Quaternion.Slerp(h, c, .5f); chest.rotation = c; neck.rotation = Quaternion.Slerp(c, k, .45f); head.rotation = k;
        foreach (int s in new[] { -1, 1 })
        {
            bool right = s > 0;
            Transform ua = B(an, right ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm), la = B(an, right ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm), ha = B(an, right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
            Vector3 S = ua.position, H = (right ? p.rh : p.lh) - travel, pole = Quaternion.Euler(0, p.chestE.y, 0) * new Vector3(s * .75f, -1, -.45f);
            Vector3 E = Joint(S, ref H, .28f, .26f, pole), n = Vector3.Cross(H - S, pole) * s;
            ua.rotation = Axes((E - S) * s, n); la.rotation = Axes((H - E) * s, n);
            if (!right) { ha.rotation = la.rotation; continue; }
            Vector3 z = p.blade.normalized, x = H - E; x -= z * Vector3.Dot(x, z);
            if (x.magnitude < .02f) x = la.rotation * Vector3.up;
            ha.rotation = Quaternion.LookRotation(z, Vector3.Cross(z, x.normalized));
        }
        foreach (int s in new[] { -1, 1 })
        {
            bool right = s > 0;
            Transform ul = B(an, right ? HumanBodyBones.RightUpperLeg : HumanBodyBones.LeftUpperLeg), ll = B(an, right ? HumanBodyBones.RightLowerLeg : HumanBodyBones.LeftLowerLeg), ft = B(an, right ? HumanBodyBones.RightFoot : HumanBodyBones.LeftFoot);
            Vector3 e = right ? p.rfE : p.lfE, S = ul.position, F = (right ? p.rf : p.lf) - travel, pole = Quaternion.Euler(0, Mathf.LerpAngle(p.hipsE.y, e.y, .6f), 0) * new Vector3(s * .12f, .1f, 1);
            Vector3 K = Joint(S, ref F, .41f, .41f, pole), x = Vector3.Cross(F - S, -pole);
            ul.rotation = Axes(x, S - K); ll.rotation = Axes(x, K - F); ft.rotation = Quaternion.Euler(e.x, e.y, e.z);
        }
    }
    #endregion

    static readonly string[] BodyMuscles = Enumerable.Range(0, HumanTrait.MuscleCount).Where(i => i < 55).Select(i => HumanTrait.MuscleName[i]).ToArray();

    static AnimationClip Write(string name, float length, bool loop, Func<float, P> pose, params (float t, string tag)[] events)
    {
        string path = $"{Dir}/{name}.anim"; var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path); bool isNew = !clip;
        if (isNew) clip = new AnimationClip(); clip.ClearCurves(); clip.frameRate = Fps;
        var body = ArenaModel.Build(false); var an = body.GetComponent<Animator>(); var handler = new HumanPoseHandler(an.avatar, body.transform); var hp = new HumanPose();
        int last = Mathf.RoundToInt(length * Fps); var rows = new List<float[]>(); Quaternion before = Quaternion.identity;
        for (int i = 0; i <= last; i++)
        {
            Apply(an, pose(loop && i == last ? 0 : i / Fps)); handler.GetHumanPose(ref hp);
            var q = hp.bodyRotation; if (Quaternion.Dot(q, before) < 0) q = new Quaternion(-q.x, -q.y, -q.z, -q.w); before = q;
            rows.Add(new[] { hp.bodyPosition.x, hp.bodyPosition.y, hp.bodyPosition.z, q.x, q.y, q.z, q.w }.Concat(hp.muscles.Take(BodyMuscles.Length)).ToArray());
        }
        UnityEngine.Object.DestroyImmediate(body); handler.Dispose();
        var names = new[] { "RootT.x", "RootT.y", "RootT.z", "RootQ.x", "RootQ.y", "RootQ.z", "RootQ.w" }.Concat(BodyMuscles).ToArray();
        var bindings = new List<EditorCurveBinding>(); var curves = new List<AnimationCurve>();
        for (int c = 0; c < names.Length; c++)
        {
            bool still = rows.All(r => Mathf.Abs(r[c] - rows[0][c]) < 1e-4f);
            var curve = new AnimationCurve(still ? new[] { new Keyframe(0, rows[0][c]), new Keyframe(last / Fps, rows[0][c]) } : rows.Select((r, i) => new Keyframe(i / Fps, r[c])).ToArray());
            for (int i = 0; i < curve.length; i++) curve.SmoothTangents(i, 0);
            Thin(curve, names[c].StartsWith("Root") ? .0004f : .002f);
            bindings.Add(EditorCurveBinding.FloatCurve("", typeof(Animator), names[c])); curves.Add(curve);
        }
        AnimationUtility.SetEditorCurves(clip, bindings.ToArray(), curves.ToArray());
        AnimationUtility.SetAnimationClipSettings(clip, new AnimationClipSettings { stopTime = last / Fps, loopTime = loop, loopBlendOrientation = true, loopBlendPositionY = true, loopBlendPositionXZ = true, keepOriginalOrientation = true, keepOriginalPositionY = true, keepOriginalPositionXZ = true });
        AnimationUtility.SetAnimationEvents(clip, events.Select(e => new AnimationEvent { time = e.t, functionName = ClipEvents.Function, stringParameter = e.tag, messageOptions = SendMessageOptions.DontRequireReceiver }).ToArray());
        if (isNew) AssetDatabase.CreateAsset(clip, path); else EditorUtility.SetDirty(clip);
        return clip;
    }

    /// Takes out the keys that the curve does not need.
    static void Thin(AnimationCurve curve, float error)
    {
        var full = new AnimationCurve(curve.keys);
        for (int i = 1; i < curve.length - 1; )
        {
            var key = curve[i]; float from = curve[i - 1].time, to = curve[i + 1].time; curve.RemoveKey(i); bool good = true;
            for (float t = from; t < to && good; t += .5f / Fps) good = Mathf.Abs(curve.Evaluate(t) - full.Evaluate(t)) < error;
            if (good) continue; curve.AddKey(key); i++;
        }
    }

    #region Moves
    static float Wave(float phase) => Mathf.Sin(phase * Mathf.PI * 2);

    /// One foot of a gait: on the ground it goes back as fast as the body goes forward, then it swings to the front.
    static (Vector3 at, float pitch) Foot(float phase, float duty, float half, float lift, float roll, Vector3 way)
    {
        phase = Mathf.Repeat(phase, 1);
        bool back = way.z < -.5f, side = Mathf.Abs(way.x) > .5f;
        if (phase < duty)
        {
            float u = phase / duty, up = Mathf.Clamp01((u - .6f) / .4f);   // the heel comes off
            float pitch = side ? up * roll * .4f : back ? -(1 - Mathf.Clamp01(u / .35f)) * -roll * .5f : up * roll - (1 - Mathf.Clamp01(u / .18f)) * 14;
            return (way * Mathf.Lerp(half, -half, u) + Vector3.up * (.08f + Mathf.Max(0, pitch) / 90 * .16f), pitch);
        }
        float s = (phase - duty) / (1 - duty), e = Mathf.SmoothStep(0, 1, s);
        float p2 = side ? Mathf.Lerp(roll * .4f, 0, s) : back ? Mathf.Lerp(0, roll * .5f, s) : Mathf.Lerp(roll, -14, e);
        return (way * Mathf.Lerp(-half, half, e) + Vector3.up * (.08f + Mathf.Max(0, p2) / 90 * .16f + Mathf.Sin(s * Mathf.PI) * lift), p2);
    }

    static AnimationClip Gait(string name, float period, float duty, float speed, Vector3 way, float lift, float roll, float hipY, float bounce, float lean, float swing, bool run)
    {
        float half = speed * period * duty / 2;
        return Write(name, period, true, t =>
        {
            float ph = t / period; var g = new P(); bool side = Mathf.Abs(way.x) > .5f;
            var (l, lp) = Foot(ph, duty, half, lift, roll, way); var (r, rp) = Foot(ph + .5f, duty, half, lift, roll, way);
            float sway = Wave(ph + duty / 4 + .02f), stride = Mathf.Cos(ph * Mathf.PI * 2) * (way.z < -.5f ? -1 : 1);   // +1 when the left foot is in front
            g.lf = l + new Vector3(run ? -.075f : side ? -.14f : -.1f, 0, side ? .06f : 0); g.rf = r + new Vector3(run ? .075f : side ? .14f : .1f, 0, side ? -.06f : 0);
            g.lfE = new Vector3(lp, side ? 0 : -3, 0); g.rfE = new Vector3(rp, side ? 14 : 6, 0);
            g.hips = new Vector3(-sway * (run ? .012f : .022f), hipY + bounce * Mathf.Cos((ph * 2 - duty) * Mathf.PI * 2 + (run ? Mathf.PI : 0) + Mathf.PI), lean * .002f);
            float twist = side ? 0 : stride * (run ? 9 : 6);
            g.hipsE = new Vector3(lean * .5f, twist + (run ? 0 : side ? 8 : 6), sway * 2.5f); g.chestE = new Vector3(lean, -twist * 1.3f + (run ? 4 : 18), -sway * 2); g.headE = new Vector3(lean * .3f, run ? 0 : 3, 0);
            if (run)
            {
                g.rh = new Vector3(.33f - stride * .02f, .98f + Mathf.Abs(stride) * .03f, .05f + stride * .2f); g.blade = new Vector3(.12f, -.12f - stride * .12f, .3f + 1f).normalized; g.blade = new Vector3(.25f, .38f + stride * .16f, .9f);
                g.lh = new Vector3(-.3f + Mathf.Max(0, -stride) * .1f, 1.02f + Mathf.Max(0, -stride) * .12f, .06f - stride * .27f);
            }
            else { g.rh += new Vector3(0, .012f * Wave(ph * 2), stride * .035f); g.lh += new Vector3(0, .012f * Wave(ph * 2 + .2f), -stride * .06f); }
            return g;
        }, (0.02f, "Event.Footstep"), (period * .5f + .02f, "Event.Footstep"));
    }
    #endregion

    /// How far the clips carry the character, for the animation database.
    static readonly Dictionary<string, (Func<float, P> pose, float length)> Actions = new Dictionary<string, (Func<float, P>, float)>();
    static void Act(string name, float length, params P[] keys) { var f = Through(keys); Actions[name] = (f, length); Write(name, length, false, f); }

    static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

    public static string Make()
    {
        Directory.CreateDirectory(Dir); AssetDatabase.Refresh(); Actions.Clear();
        var g = new P();
        Write("Idle", 2.4f, true, t => { float w = Wave(t / 2.4f), w2 = Wave(t / 2.4f + .15f); return g.At(0, p => { p.hips += V(.006f * w2, .008f * w, 0); p.chestE += V(-1.6f * w, 0, 0); p.rh += V(0, .012f * w2, .004f * w); p.lh += V(0, .014f * w2, 0); p.headE += V(.8f * w, 1.5f * w2, 0); }); });
        Gait("Walk_F", .84f, .58f, 1.5f, Vector3.forward, .07f, 34, .855f, .012f, 5, 1, false);
        Gait("Walk_B", .84f, .58f, 1.5f, Vector3.back, .06f, 30, .845f, .01f, 1, 1, false);
        Gait("Walk_L", .84f, .56f, 1.5f, Vector3.left, .06f, 24, .835f, .012f, 5, 1, false);
        Gait("Walk_R", .84f, .56f, 1.5f, Vector3.right, .06f, 24, .835f, .012f, 5, 1, false);
        Gait("Run_F", .6f, .33f, 4.2f, Vector3.forward, .2f, 52, .86f, .03f, 15, 1, true);

        // A slash from the right, one back from the left, and one from above that ends the combo.
        Act("Slash_1", 1.0f, g.At(0),
            g.At(.2f, p => { p.hipsE = V(4, 38, 0); p.chestE = V(4, 74, 0); p.headE = V(4, 8, 0); p.rh = V(.42f, 1.42f, -.2f); p.blade = V(.35f, .75f, -.6f); p.lh = V(-.02f, 1.28f, .36f); p.root = .06f; p.hips.z = .03f; }),
            g.At(.27f, p => { p.hipsE = V(6, 34, 0); p.chestE = V(8, 60, 0); p.headE = V(4, 4, 0); p.rh = V(.52f, 1.38f, .06f); p.blade = V(.8f, .45f, .05f); p.lh = V(-.14f, 1.22f, .3f); p.root = .2f; p.hips.z = .2f; p.rf = V(.16f, .16f, .15f); p.rfE = V(10, 18, 0); }),
            g.At(.34f, p => { p.hipsE = V(8, 8, 0); p.chestE = V(12, 12, 0); p.headE = V(6, 0, 0); p.rh = V(.36f, 1.22f, .94f); p.blade = V(.45f, .02f, .9f); p.lh = V(-.36f, 1.1f, .4f); p.root = .42f; p.hips.z = .42f; p.hips.y = .82f; p.rf = V(.14f, .1f, .62f); p.rfE = V(-6, 4, 0); }),
            g.At(.41f, p => { p.hipsE = V(8, -16, 0); p.chestE = V(14, -34, 0); p.headE = V(6, -4, 0); p.rh = V(-.12f, 1.05f, 1.02f); p.blade = V(-.75f, -.18f, .6f); p.lh = V(-.42f, 1.02f, .3f); p.root = .5f; p.hips.z = .5f; p.hips.y = .8f; p.rf = V(.13f, .08f, .74f); p.rfE = V(0, 6, 0); p.lfE = V(18, -10, 0); p.lf.y = .11f; }),
            g.At(.52f, p => { p.hipsE = V(8, -26, 0); p.chestE = V(14, -56, 0); p.headE = V(6, -6, 0); p.rh = V(-.36f, .98f, .74f); p.blade = V(-.85f, -.12f, -.45f); p.lh = V(-.46f, 1.02f, .22f); p.root = .55f; p.hips.z = .53f; p.hips.y = .8f; p.rf = V(.13f, .08f, .74f); p.rfE = V(0, 6, 0); p.lfE = V(26, -12, 0); p.lf.y = .13f; }),
            g.At(.68f, p => { p.hipsE = V(7, -18, 0); p.chestE = V(12, -42, 0); p.headE = V(5, -4, 0); p.rh = V(-.32f, 1.0f, .78f); p.blade = V(-.8f, .1f, -.3f); p.lh = V(-.42f, 1.05f, .4f); p.root = .56f; p.hips.z = .55f; p.hips.y = .82f; p.rf = V(.13f, .08f, .74f); p.rfE = V(0, 8, 0); p.lf = V(-.14f, .14f, .3f); p.lfE = V(16, -10, 0); }),
            g.At(1f, p => { p.root = .56f; p.hips.z += .56f; p.rh.z += .56f; p.lh.z += .56f; p.lf.z += .56f; p.rf = V(.14f, .08f, .4f); }));
        Act("Slash_2", 1.0f, 
            g.At(0, p => { p.hipsE = V(7, -14, 0); p.chestE = V(12, -36, 0); p.headE = V(5, -4, 0); p.rh = V(-.3f, 1.05f, .24f); p.blade = V(-.8f, .2f, -.35f); p.lh = V(-.36f, 1.08f, .1f); p.rf = V(.13f, .08f, .18f); p.rfE = V(0, 8, 0); p.lf = V(-.14f, .08f, -.2f); p.lfE = V(4, -24, 0); }),
            g.At(.16f, p => { p.hipsE = V(5, -30, 0); p.chestE = V(8, -70, 0); p.headE = V(4, -10, 0); p.rh = V(-.36f, 1.28f, .06f); p.blade = V(-.55f, .5f, -.7f); p.lh = V(-.3f, 1.1f, .0f); p.root = .05f; p.hips.z = .04f; p.rf = V(.13f, .08f, .18f); p.rfE = V(0, 8, 0); p.lf = V(-.14f, .08f, -.2f); p.lfE = V(6, -24, 0); }),
            g.At(.25f, p => { p.hipsE = V(7, -20, 0); p.chestE = V(12, -44, 0); p.headE = V(5, -4, 0); p.rh = V(-.28f, 1.26f, .5f); p.blade = V(-.9f, .25f, .3f); p.lh = V(-.36f, 1.06f, .16f); p.root = .24f; p.hips.z = .22f; p.lf = V(-.13f, .17f, .2f); p.lfE = V(8, -10, 0); p.rf = V(.13f, .08f, .18f); p.rfE = V(4, 10, 0); }),
            g.At(.32f, p => { p.hipsE = V(8, 4, 0); p.chestE = V(13, 0, 0); p.headE = V(6, 0, 0); p.rh = V(.12f, 1.24f, .98f); p.blade = V(-.25f, .05f, 1f); p.lh = V(-.36f, 1.0f, .32f); p.root = .42f; p.hips.z = .4f; p.hips.y = .82f; p.lf = V(-.13f, .1f, .62f); p.lfE = V(-6, -4, 0); p.rf = V(.13f, .1f, .18f); p.rfE = V(14, 14, 0); }),
            g.At(.39f, p => { p.hipsE = V(8, 26, 0); p.chestE = V(12, 44, 0); p.headE = V(6, 4, 0); p.rh = V(.55f, 1.28f, .82f); p.blade = V(.75f, .1f, .55f); p.lh = V(-.28f, 1.0f, .42f); p.root = .5f; p.hips.z = .5f; p.hips.y = .8f; p.lf = V(-.13f, .08f, .72f); p.lfE = V(0, -4, 0); p.rf = V(.14f, .12f, .18f); p.rfE = V(24, 24, 0); }),
            g.At(.5f, p => { p.hipsE = V(7, 36, 0); p.chestE = V(8, 70, 0); p.headE = V(5, 8, 0); p.rh = V(.62f, 1.34f, .42f); p.blade = V(.6f, .3f, -.65f); p.lh = V(-.2f, 1.04f, .6f); p.root = .54f; p.hips.z = .53f; p.hips.y = .81f; p.lf = V(-.13f, .08f, .72f); p.lfE = V(0, -4, 0); p.rf = V(.14f, .13f, .2f); p.rfE = V(26, 28, 0); }),
            g.At(.7f, p => { p.hipsE = V(6, 28, 0); p.chestE = V(8, 50, 0); p.headE = V(5, 6, 0); p.rh = V(.5f, 1.16f, .6f); p.blade = V(.4f, .7f, -.1f); p.lh = V(-.2f, 1.06f, .72f); p.root = .54f; p.hips.z = .53f; p.hips.y = .83f; p.lf = V(-.13f, .08f, .74f); p.rf = V(.14f, .1f, .3f); p.rfE = V(8, 34, 0); }),
            g.At(1f, p => { p.root = .54f; p.hips.z += .54f; p.rh.z += .54f; p.lh.z += .54f; p.lf.z += .54f; p.rf.z += .54f; }));
        Act("Slash_3", 1.35f, g.At(0),
            g.At(.26f, p => { p.hipsE = V(-2, 24, 0); p.chestE = V(-14, 34, 0); p.headE = V(0, 4, 0); p.hips = V(0, .89f, -.03f); p.rh = V(.2f, 1.8f, -.08f); p.blade = V(.02f, .35f, -.95f); p.lh = V(.02f, 1.76f, -.02f); p.root = .02f; }),
            g.At(.38f, p => { p.hipsE = V(0, 20, 0); p.chestE = V(-12, 26, 0); p.headE = V(2, 2, 0); p.hips = V(0, .91f, .2f); p.rh = V(.17f, 1.86f, .14f); p.blade = V(.02f, .55f, -.85f); p.lh = V(.0f, 1.82f, .2f); p.root = .24f; p.rf = V(.15f, .2f, .2f); p.rfE = V(16, 18, 0); }),
            g.At(.46f, p => { p.hipsE = V(12, 6, 0); p.chestE = V(22, 4, 0); p.headE = V(8, 0, 0); p.hips = V(0, .82f, .54f); p.rh = V(.12f, 1.5f, 1.02f); p.blade = V(-.02f, .45f, .9f); p.lh = V(-.02f, 1.42f, .94f); p.root = .58f; p.rf = V(.14f, .12f, .78f); p.rfE = V(-8, 4, 0); p.lfE = V(20, -8, 0); p.lf.y = .12f; }),
            g.At(.53f, p => { p.hipsE = V(20, -2, 0); p.chestE = V(42, -6, 0); p.headE = V(16, 0, 0); p.hips = V(0, .72f, .7f); p.rh = V(.08f, .84f, 1.26f); p.blade = V(-.05f, -.42f, .9f); p.lh = V(-.06f, .82f, 1.14f); p.root = .76f; p.rf = V(.14f, .08f, 1.02f); p.rfE = V(0, 4, 0); p.lfE = V(36, -10, 0); p.lf = V(-.13f, .15f, .26f); }),
            g.At(.8f, p => { p.hipsE = V(20, -2, 0); p.chestE = V(44, -8, 0); p.headE = V(12, 0, 0); p.hips = V(0, .71f, .72f); p.rh = V(.08f, .78f, 1.24f); p.blade = V(-.05f, -.45f, .88f); p.lh = V(-.06f, .78f, 1.12f); p.root = .78f; p.rf = V(.14f, .08f, 1.02f); p.rfE = V(0, 4, 0); p.lfE = V(36, -10, 0); p.lf = V(-.13f, .15f, .28f); }),
            g.At(1.05f, p => { p.hipsE = V(10, 10, 0); p.chestE = V(22, 12, 0); p.headE = V(6, 2, 0); p.hips = V(0, .81f, .74f); p.rh = V(.2f, .92f, 1.12f); p.blade = V(-.1f, .1f, .95f); p.lh = V(-.2f, .96f, 1.1f); p.root = .8f; p.rf = V(.14f, .08f, .92f); p.rfE = V(4, 18, 0); p.lf = V(-.13f, .16f, .6f); p.lfE = V(12, -6, 0); }),
            g.At(1.35f, p => { p.root = .8f; p.hips.z += .8f; p.rh.z += .8f; p.lh.z += .8f; p.lf.z += .8f; p.rf.z += .8f; }));

        // One long low leap.
        Act("Dodge", .75f, g.At(0),
            g.At(.1f, p => { p.hips = V(0, .68f, .2f); p.hipsE = V(24, 12, 0); p.chestE = V(44, 14, 0); p.headE = V(8, 2, 0); p.rh = V(.36f, .82f, .3f); p.blade = V(.5f, .2f, -.8f); p.lh = V(-.34f, .8f, .5f); p.root = .3f; p.lf = V(-.12f, .08f, .2f); p.lfE = V(24, -4, 0); p.rf = V(.13f, .2f, .1f); p.rfE = V(40, 10, 0); }),
            g.At(.26f, p => { p.hips = V(0, .72f, 1.2f); p.hipsE = V(30, 6, 0); p.chestE = V(52, 8, 0); p.headE = V(10, 0, 0); p.rh = V(.42f, .9f, 1.14f); p.blade = V(.4f, .25f, -.85f); p.lh = V(-.36f, .84f, 1.62f); p.root = 1.24f; p.lf = V(-.12f, .3f, .6f); p.lfE = V(56, 0, 0); p.rf = V(.13f, .32f, 1.36f); p.rfE = V(-6, 6, 0); }),
            g.At(.4f, p => { p.hips = V(0, .58f, 2.0f); p.hipsE = V(24, 10, 0); p.chestE = V(44, 12, 0); p.headE = V(8, 2, 0); p.rh = V(.4f, .74f, 2.06f); p.blade = V(.45f, .25f, -.8f); p.lh = V(-.34f, .66f, 2.4f); p.root = 2.05f; p.rf = V(.14f, .08f, 2.28f); p.rfE = V(0, 8, 0); p.lf = V(-.12f, .24f, 1.6f); p.lfE = V(48, 0, 0); }),
            g.At(.55f, p => { p.hips = V(0, .7f, 2.36f); p.hipsE = V(12, 14, 0); p.chestE = V(24, 18, 0); p.headE = V(6, 2, 0); p.rh = V(.34f, .88f, 2.5f); p.blade = V(.15f, .5f, .4f); p.lh = V(-.28f, .92f, 2.66f); p.root = 2.4f; p.rf = V(.14f, .08f, 2.28f); p.rfE = V(8, 24, 0); p.lf = V(-.13f, .14f, 2.5f); p.lfE = V(8, -4, 0); }),
            g.At(.75f, p => { p.root = 2.46f; p.hips.z += 2.46f; p.rh.z += 2.46f; p.lh.z += 2.46f; p.lf.z += 2.46f; p.rf.z += 2.46f; }));

        // A sip from the flask, for the upper body only.
        Act("Drink", 1.3f, g.At(0),
            g.At(.2f, p => { p.lh = V(-.24f, .9f, .16f); p.chestE = V(10, 20, 0); p.headE = V(14, -6, 0); }),
            g.At(.5f, p => { p.lh = V(-.07f, 1.56f, .24f); p.chestE = V(-4, 14, 0); p.headE = V(-20, 2, 0); p.rh = V(.32f, .92f, .16f); p.blade = V(.1f, .3f, .9f); }),
            g.At(.85f, p => { p.lh = V(-.06f, 1.6f, .22f); p.chestE = V(-8, 14, 0); p.headE = V(-28, 2, 0); p.rh = V(.32f, .9f, .14f); p.blade = V(.1f, .3f, .9f); }), g.At(1.3f));

        // Rises from the back, and from the stomach.
        Act("GetUp_Back", 1.25f,
            g.At(0, p => { p.hips = V(0, .3f, -.3f); p.hipsE = V(-42, 14, 0); p.chestE = V(-26, 18, 0); p.headE = V(6, 4, 0); p.rh = V(.42f, .3f, -.46f); p.blade = V(.4f, .05f, .9f); p.lh = V(-.36f, .08f, -.58f); p.lf = V(-.16f, .08f, .22f); p.rf = V(.16f, .08f, .3f); p.rfE = V(0, 14, 0); }),
            g.At(.4f, p => { p.hips = V(-.02f, .36f, -.1f); p.hipsE = V(-6, 20, 0); p.chestE = V(18, 24, 0); p.headE = V(6, 4, 0); p.rh = V(.4f, .56f, .12f); p.blade = V(.2f, .1f, .95f); p.lh = V(-.36f, .1f, -.3f); p.lf = V(-.16f, .08f, .2f); p.rf = V(.16f, .1f, -.1f); p.rfE = V(24, 24, 0); }),
            g.At(.8f, p => { p.hips = V(0, .62f, .02f); p.hipsE = V(16, 20, 0); p.chestE = V(34, 24, 0); p.headE = V(8, 4, 0); p.rh = V(.34f, .74f, .3f); p.blade = V(0, .3f, .9f); p.lh = V(-.2f, .66f, .34f); p.rfE = V(14, 32, 0); p.rf.y = .1f; }), g.At(1.25f));
        Act("GetUp_Front", 1.25f,
            g.At(0, p => { p.hips = V(0, .34f, -.36f); p.hipsE = V(74, 6, 0); p.chestE = V(64, 8, 0); p.headE = V(20, 0, 0); p.rh = V(.3f, .1f, .26f); p.blade = V(-.2f, .02f, .95f); p.lh = V(-.28f, .08f, .3f); p.lf = V(-.13f, .12f, -.74f); p.lfE = V(62, 0, 0); p.rf = V(.13f, .12f, -.78f); p.rfE = V(62, 4, 0); }),
            g.At(.4f, p => { p.hips = V(0, .56f, -.22f); p.hipsE = V(60, 10, 0); p.chestE = V(56, 14, 0); p.headE = V(12, 0, 0); p.rh = V(.32f, .22f, .26f); p.blade = V(-.1f, .06f, .95f); p.lh = V(-.26f, .08f, .3f); p.lf = V(-.13f, .12f, .02f); p.lfE = V(6, 0, 0); p.rf = V(.13f, .13f, -.56f); p.rfE = V(52, 6, 0); }),
            g.At(.8f, p => { p.hips = V(0, .68f, -.04f); p.hipsE = V(24, 16, 0); p.chestE = V(38, 20, 0); p.headE = V(8, 2, 0); p.rh = V(.32f, .74f, .32f); p.blade = V(0, .3f, .9f); p.lh = V(-.24f, .66f, .32f); p.rf = V(.14f, .1f, -.24f); p.rfE = V(20, 26, 0); }), g.At(1.25f));

        // A stab from behind. Both clips share one clock; the victim stands 1 m in front of the attacker.
        Act("Stab", 1.7f, g.At(0),
            g.At(.3f, p => { p.hipsE = V(2, 40, 0); p.chestE = V(4, 66, 0); p.headE = V(4, 4, 0); p.hips = V(0, .83f, -.06f); p.rh = V(.34f, 1.16f, -.22f); p.blade = V(-.1f, .02f, 1); p.lh = V(-.18f, 1.24f, .48f); }),
            g.At(.44f, p => { p.hipsE = V(10, 0, 0); p.chestE = V(16, -8, 0); p.headE = V(4, 0, 0); p.hips = V(0, .8f, .24f); p.rh = V(.07f, 1.16f, .62f); p.blade = V(0, .03f, 1); p.lh = V(-.2f, 1.4f, .78f); p.rf = V(.14f, .08f, .42f); p.rfE = V(0, 4, 0); p.lfE = V(20, -8, 0); p.lf = V(-.13f, .12f, -.06f); }),
            g.At(.95f, p => { p.hipsE = V(12, -2, 0); p.chestE = V(18, -10, 0); p.headE = V(4, 0, 0); p.hips = V(0, .79f, .26f); p.rh = V(.07f, 1.13f, .63f); p.blade = V(0, .06f, 1); p.lh = V(-.2f, 1.38f, .8f); p.rf = V(.14f, .08f, .42f); p.rfE = V(0, 4, 0); p.lfE = V(20, -8, 0); p.lf = V(-.13f, .12f, -.06f); }),
            g.At(1.15f, p => { p.hipsE = V(4, 30, 0); p.chestE = V(4, 52, 0); p.headE = V(8, 0, 0); p.hips = V(0, .84f, .04f); p.rh = V(.34f, 1.12f, -.16f); p.blade = V(.05f, -.04f, 1); p.lh = V(-.14f, 1.2f, .72f); p.rf = V(.14f, .08f, .42f); p.rfE = V(0, 8, 0); p.lf = V(-.13f, .1f, -.06f); p.lfE = V(4, -14, 0); }),
            g.At(1.7f, p => { p.rf = V(.14f, .08f, -.18f); }));
        Act("Stabbed", 1.7f, g.At(0), g.At(.4f),
            g.At(.5f, p => { p.hips = V(0, .87f, .07f); p.hipsE = V(-8, 6, 0); p.chestE = V(-24, 4, 0); p.headE = V(-34, 0, 0); p.rh = V(.52f, 1.06f, .12f); p.blade = V(.4f, -.3f, .8f); p.lh = V(-.5f, 1.16f, .14f); }),
            g.At(.95f, p => { p.hips = V(0, .82f, .08f); p.hipsE = V(-6, 6, 0); p.chestE = V(-16, 4, 0); p.headE = V(-16, 0, 4); p.rh = V(.46f, .88f, .14f); p.blade = V(.3f, -.6f, .7f); p.lh = V(-.4f, 1.0f, .24f); }),
            g.At(1.15f, p => { p.hips = V(0, .76f, .16f); p.hipsE = V(14, 6, 0); p.chestE = V(30, 4, 0); p.headE = V(26, 0, 6); p.rh = V(.38f, .74f, .4f); p.blade = V(.2f, -.7f, .6f); p.lh = V(-.16f, .98f, .42f); }),
            g.At(1.7f, p => { p.hips = V(0, .58f, .14f); p.hipsE = V(20, 6, 0); p.chestE = V(44, 4, 0); p.headE = V(38, 0, 8); p.rh = V(.36f, .5f, .46f); p.blade = V(.2f, -.35f, .9f); p.lh = V(-.12f, .84f, .42f); p.lfE = V(0, -14, 0); }));

        // Sits on a bench that stands behind it.
        P seat = g.At(0, p => { p.hips = V(0, .56f, -.36f); p.hipsE = V(-4, 0, 0); p.chestE = V(20, 0, 0); p.headE = V(22, 0, 0); p.rh = V(.16f, .74f, .1f); p.blade = V(-.1f, -.72f, .62f); p.lh = V(-.1f, .74f, .06f); p.lf = V(-.18f, .08f, .16f); p.rf = V(.18f, .08f, .1f); p.lfE = V(0, -10, 0); p.rfE = V(0, 14, 0); });
        Act("SitDown", .9f, g.At(0), g.At(.45f, p => { p.hips = V(0, .72f, -.16f); p.hipsE = V(16, 6, 0); p.chestE = V(38, 8, 0); p.headE = V(16, 0, 0); p.rh = V(.24f, .84f, .24f); p.blade = V(-.1f, -.2f, .95f); p.lh = V(-.2f, .8f, .2f); p.lf = V(-.18f, .08f, .16f); p.rf = V(.18f, .12f, .02f); p.rfE = V(8, 16, 0); }), seat.At(.9f));
        Write("Sit", 3.2f, true, t => { float w = Wave(t / 3.2f); return seat.At(0, p => { p.chestE += V(1.8f * w, 0, 0); p.headE += V(2.5f * Wave(t / 3.2f + .1f), 0, 0); p.rh.y += .006f * w; p.lh.y += .006f * w; }); });
        Actions["Sit"] = (_ => seat, 3.2f);
        AssetDatabase.SaveAssets();
        return Database();
    }

    /// What gameplay asks of the clips: how far they go, and where the sword hand is.
    static string Database()
    {
        string path = ArenaModel.Art + "/ArenaClips.asset", model = ArenaModel.Art + "/Dummy.prefab";
        var body = ArenaModel.Build(false); var prefab = PrefabUtility.SaveAsPrefabAsset(body, model); UnityEngine.Object.DestroyImmediate(body);
        var db = AssetDatabase.LoadAssetAtPath<AnimationDatabase>(path); if (!db) AssetDatabase.CreateAsset(db = ScriptableObject.CreateInstance<AnimationDatabase>(), path);
        db.import = new ClipImportSettings { character = prefab, clipFolder = Dir };
        db.clips = Actions.Select(a =>
        {
            int count = Mathf.RoundToInt(a.Value.length * Fps) + 1;
            var info = new ClipInfo { name = a.Key, clip = AssetDatabase.LoadAssetAtPath<AnimationClip>($"{Dir}/{a.Key}.anim"), length = (count - 1) / Fps, loop = a.Key == "Sit", kind = a.Key == "Sit" ? ClipKind.Pose : ClipKind.Action, rootSampleRate = Fps };
            if (info.kind == ClipKind.Pose) return info;
            info.rootPositions = Enumerable.Range(0, count).Select(i => Vector3.forward * a.Value.pose(i / Fps).root).ToArray(); info.rootYaw = new float[count];
            if (a.Key.StartsWith("Slash")) info.bonePaths = BonePathBaker.Bake(db.import, info);
            return info;
        }).ToArray();
        db.import.clipFolder = "";   // a path would be wrong in the project that imports the sample
        EditorUtility.SetDirty(db); AssetDatabase.SaveAssets();
        return string.Join("  ", db.clips.Select(c => $"{c.name} {c.length:0.00}s {(c.rootPositions.Length > 0 ? c.rootPositions[^1].z : 0):0.00}m human={c.clip.isHumanMotion}"));
    }
}

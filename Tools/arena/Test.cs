// Plays the Arena sample by itself with a gamepad and writes what happens. usage: arena_test.sh <Fight|Guard|Stab|Rest|Load|Pots|All>
using System.Collections; using System.Collections.Generic; using System.IO; using System.Linq; using System.Text;
using LazyDude; using LazyDude.AI; using LazyDude.Animation; using LazyDude.Samples; using LazyDude.Saving;
using UnityEngine; using UnityEditor; using UnityEngine.InputSystem; using UnityEngine.InputSystem.LowLevel;
public static class ArenaTest
{
    static Gamepad pad; static GamepadState st; static Fighter P, Bench, Gate; static ArenaCamera Cam; static readonly StringBuilder log = new StringBuilder(); static readonly Stack<IEnumerator> run = new Stack<IEnumerator>(); static int lastFrame;
    const string Out = "_Output/arena/test.txt";
    static void L(string s) { log.AppendLine($"[{Time.time,6:F2}] {s}"); File.WriteAllText(Out, log.ToString()); }
    static void Send() => InputSystem.QueueStateEvent(pad, st);
    static void Stick(float x, float y) { st.leftStick = new Vector2(x, y); Send(); }
    static IEnumerator Tap(GamepadButton b) { st = st.WithButton(b, true); Send(); yield return null; yield return null; st = st.WithButton(b, false); Send(); yield return null; }
    static IEnumerator Wait(float t) { float e = Time.time + t; while (Time.time < e) yield return null; }
    const GamepadButton Hit = GamepadButton.RightShoulder, Dodge = GamepadButton.East, Heal = GamepadButton.West, Use = GamepadButton.South;

    static string Begin(IEnumerator what)
    {
        Directory.CreateDirectory("_Output/arena"); InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView; InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus; Application.runInBackground = true;
        pad = InputSystem.AddDevice<Gamepad>("TestPad"); Time.captureDeltaTime = 1f / 60; AudioListener.volume = 0; st = default; log.Clear();
        P = Object.FindFirstObjectByType<ArenaPlayer>().GetComponent<Fighter>(); Cam = Object.FindFirstObjectByType<ArenaCamera>(); Bench = Fighter.All.First(f => f.name.Contains("Bench")); Gate = Fighter.All.First(f => f.name.Contains("Gate"));
        run.Clear(); run.Push(what); EditorApplication.update += Step; return "started";
    }
    static void Step()
    {
        if (!EditorApplication.isPlaying) { EditorApplication.update -= Step; return; }
        if (Time.frameCount == lastFrame) return; lastFrame = Time.frameCount;
        try { while (run.Count > 0) { var c = run.Peek(); if (!c.MoveNext()) { run.Pop(); continue; } if (c.Current is IEnumerator n) { run.Push(n); continue; } return; } L("DONE"); }
        catch (System.Exception e) { L("EXCEPTION " + e); run.Clear(); }
        EditorApplication.update -= Step; InputSystem.RemoveDevice(pad); Time.captureDeltaTime = 0;
    }
    static int pics;
    static void Photo(string name, Vector3? from = null, Vector3? to = null)
    {
        var cam = Camera.main; Vector3 p = cam.transform.position; var q = cam.transform.rotation; if (from is { } f) { cam.transform.position = f; cam.transform.LookAt(to.Value); }
        var rt = RenderTexture.GetTemporary(960, 540, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt; var t = new Texture2D(960, 540, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 960, 540), 0, 0); File.WriteAllBytes($"_Output/arena/t_{++pics:00}_{name}.png", t.EncodeToPNG());
        RenderTexture.active = null; cam.targetTexture = null; RenderTexture.ReleaseTemporary(rt); Object.Destroy(t); cam.transform.SetPositionAndRotation(p, q);
    }
    static void Side(string name, Fighter a, Fighter b) { Vector3 mid = (a.transform.position + b.transform.position) / 2 + Vector3.up, side = Vector3.Cross(LazyMath.Flat(b.transform.position - a.transform.position).normalized, Vector3.up); if (Physics.Raycast(mid, side, 4.5f, 1)) side = -side; Photo(name, mid + side * 3.6f + Vector3.up * .5f, mid); }
    static void Mind(Fighter f, bool on) { f.GetComponent<ArenaEnemy>().enabled = on; f.GetComponent<StateTreeRunner>().enabled = on; f.GetComponent<Perception>().enabled = on; f.Facing = null; }
    static string Now(Fighter f) => $"hp={f.Stats.health.Current:0} st={f.Stats.stamina.Current:0} at=({f.transform.position.x:0.00},{f.transform.position.y:0.00},{f.transform.position.z:0.00}) yaw={f.transform.eulerAngles.y:0} montage={f.Montages.Current?.Section.name} tags=[{string.Join(" ", f.Abilities.Tags.Tags)}]";
    static float Gap(Fighter a, Fighter b) => LazyMath.Flat(a.transform.position - b.transform.position).magnitude;

    // Three blows in a row; the last one knocks down.
    static IEnumerator Fight()
    {
        Mind(Gate, false); Mind(Bench, false); Gate.Montages.Stop(); yield return Wait(.5f); Gate.Teleport(new Vector3(0, 0, 0), 180); P.Teleport(new Vector3(0, 0, -2.9f), 0); Cam.Snap(); yield return Wait(.6f);
        L("start P " + Now(P)); L("start G " + Now(Gate) + $" gap={Gap(P, Gate):0.00}");
        float hp = Gate.Stats.health; bool shot = false;
        for (int i = 0; i < 3; i++) { yield return Tap(Hit); float t0 = Time.time; bool was = false; while (Time.time - t0 < (i == 2 ? .9f : .62f)) { if (Gate.Stats.health < hp) { L($"  blow {i + 1} lands after {Time.time - t0:0.00}s: {hp:0} -> {Gate.Stats.health.Current:0} gap={Gap(P, Gate):0.00} section={P.Montages.Current?.Section.name}"); hp = Gate.Stats.health; Side("blow" + (i + 1), P, Gate); was = true; } yield return null; } if (!was) L($"  blow {i + 1}: MISSED gap={Gap(P, Gate):0.00} P {Now(P)}"); }
        L("after P " + Now(P)); L("after G " + Now(Gate)); float t1 = Time.time; var rag = Gate.GetComponentInChildren<Ragdoll>();
        while (Time.time - t1 < 12 && !Gate.IsUp) { if (rag.State == RagdollState.Falling && rag.IsAtRest && !shot) { shot = true; L($"  lies still after {Time.time - t1:0.0}s faceDown={rag.IsFaceDown}"); Side("lies", P, Gate); } if (shot && rag.State != RagdollState.Falling && pics % 2 == 1) Side("getsup", P, Gate); yield return null; }
        L($"stands after {Time.time - t1:0.0}s " + Now(Gate)); Side("stands", P, Gate); yield return Wait(.6f);
        // Kill it.
        while (!Gate.IsDead && Time.time - t1 < 30) { Stick(0, 0); if (Gap(P, Gate) > 2.5f) { P.Teleport(Gate.transform.position - Gate.transform.forward * -2f, Gate.transform.eulerAngles.y + 180); } yield return Tap(Hit); yield return Wait(.7f); }
        L("dead=" + Gate.IsDead + " " + Now(Gate)); yield return Wait(2.5f); Side("dead", P, Gate); L("bars " + Gate.Center);
    }

    // A guard sees the player, comes, circles and attacks. Then the player dodges.
    static IEnumerator Guard()
    {
        Bench.gameObject.SetActive(false); P.Teleport(new Vector3(-1.4f, 0, 0), 0); Cam.Snap(); yield return Wait(.4f); L("before " + Tree(Gate)); Gate.Teleport(Gate.transform.position, 180); float t0 = Time.time, hp = P.Stats.health; string last = ""; int hits = 0, swings = 0;
        while (Time.time - t0 < 14) { var s = Tree(Gate); if (s != last) { L($"  {Time.time - t0,5:0.0}s {last} > {s} gap={Gap(P, Gate):0.0}"); last = s; if (s == "Strike") { swings++; } if (s == "Circle") Side("circle", P, Gate); } if (P.Stats.health < hp) { hits++; L($"  hit: {hp:0} -> {P.Stats.health.Current:0} by {Gate.Montages.Current?.Section.name}"); hp = P.Stats.health; Side("guardhit", P, Gate); } yield return null; }
        L($"standing still: swings={swings} hits={hits}"); P.Revive(P.transform.position, P.transform.eulerAngles.y); hp = P.Stats.health; swings = hits = 0; t0 = Time.time; bool done = false;
        while (Time.time - t0 < 16) { if (Gate.Abilities.Tags.HasTag(ArenaTags.Attack)) { if (!done && Gate.Montages.Current is { } m && m.Time > (m.Section.name == "Above" ? .34f : .2f)) { done = true; swings++; var away = LazyMath.Flat(P.transform.position - Gate.transform.position).normalized; var dir = Quaternion.Euler(0, 80, 0) * away; if (P.transform.position.magnitude > 6) dir = -P.transform.position.normalized; dir = Quaternion.Euler(0, -Cam.Yaw, 0) * dir; Stick(dir.x, dir.z); yield return null; yield return Tap(Dodge); Stick(0, 0); } } else done = false; if (P.Stats.health < hp) { hits++; L($"  hit in spite of dodge: P {Now(P)}"); hp = P.Stats.health; } yield return null; }
        L($"dodging: swings={swings} hits={hits} P {Now(P)}");
    }
    static string Tree(Fighter f) => f.GetComponent<StateTreeRunner>().StateName;

    // Walks up from behind and stabs.
    static IEnumerator Stab()
    {
        P.Teleport(new Vector3(-1.4f, 0, 1.5f), 0); Cam.Snap(); yield return Wait(1.5f); L("gate " + Tree(Gate) + " bench " + Tree(Bench) + " " + Now(Bench)); Photo("bench", new Vector3(3.6f, 1.7f, 6.6f), Bench.transform.position + Vector3.up * .8f);
        Stick(0, .5f); float t0 = Time.time; while (Gap(P, Gate) > 1.5f && Time.time - t0 < 14) yield return null; Stick(0, 0); L($"behind it after {Time.time - t0:0.0}s noticed={Gate.GetComponent<ArenaEnemy>().Target} gap={Gap(P, Gate):0.00}"); yield return null;
        yield return Tap(Hit); L("P " + Now(P)); t0 = Time.time; float hp = Gate.Stats.health; int k = 0; while (Time.time - t0 < 2.2f) { if (Gate.Stats.health < hp) { hp = Gate.Stats.health; var local = Gate.transform.InverseTransformPoint(P.transform.position); L($"  stab after {Time.time - t0:0.00}s hp={hp:0} attacker at {local} turned {Mathf.DeltaAngle(P.transform.eulerAngles.y, Gate.transform.eulerAngles.y):0.0}"); Side("stab", P, Gate); } if (Time.time - t0 > .25f + k * .4f && k < 5) { k++; Side("stab_t" + k, P, Gate); } yield return null; }
        L("G " + Now(Gate) + " dead=" + Gate.IsDead); yield return Wait(2); Side("stabdead", P, Gate); L("bench now " + Tree(Bench));
    }

    // Stamina, flask, death and the fire.
    static IEnumerator Rest()
    {
        Mind(Gate, false); Mind(Bench, false); P.Teleport(new Vector3(-6, 0, -4), 0); Cam.Snap(); yield return Wait(.3f); int swings = 0; string last = null; float t0 = Time.time; float low = 100; while (Time.time - t0 < 7) { yield return Tap(Hit); var s = P.Montages.Current; low = Mathf.Min(low, P.Stats.stamina); if (low <= 0 && last == null) { last = "x"; swings = 0; bool tired = !P.Abilities.PressInput(ArenaTags.InputAttack); L($"stamina at {low:0.0} after {Time.time - t0:0.0}s, new attack refused={tired}"); } }
        L($"lowest stamina {low:0.0}"); yield return Wait(3.5f); L("rested " + Now(P));
        P.Abilities.SetBase(P.Stats.health, 30); yield return Tap(Heal); yield return Wait(.55f); Photo("drink", P.transform.position + P.transform.forward * 2.4f + Vector3.up * 1.6f, P.transform.position + Vector3.up * 1.2f); yield return Wait(1); L($"after the flask {Now(P)} sips={P.Stats.sips.Current}"); for (int i = 0; i < 3; i++) { yield return Tap(Heal); yield return Wait(1.6f); } L($"after three more {Now(P)} sips={P.Stats.sips.Current}");
        var pot = Object.FindObjectsByType<ArenaPot>().OrderBy(p => Vector3.Distance(p.transform.position, new Vector3(-9.8f, 0, 4.6f))).First(); int pots = Object.FindObjectsByType<ArenaPot>().Length; P.Teleport(pot.transform.position + new Vector3(1.1f, 0, 0), 270); Cam.Snap(); yield return Wait(.2f); yield return Tap(Hit); yield return Wait(.45f); Photo("pot"); yield return Wait(1); L($"pots {pots} -> {Object.FindObjectsByType<ArenaPot>().Length}");
        P.Abilities.SetBase(P.Stats.health, 0); yield return Wait(1.5f); L("dead=" + P.IsDead); Photo("youdied"); yield return Wait(2.2f); L("woke up " + Now(P) + " dead=" + P.IsDead);
        P.Teleport(new Vector3(1.4f, 0, -7.4f), 330); Cam.Snap(); P.Abilities.SetBase(P.Stats.health, 41); yield return Wait(.3f); yield return Tap(Use); yield return Wait(1); L($"at the fire {Now(P)} saved={SaveFiles.Exists("LazyDude Arena")}"); Photo("fire");
    }
    static IEnumerator Load() { yield return Wait(1); L($"opened {Now(P)} pots={Object.FindObjectsByType<ArenaPot>().Length} score kills={Object.FindFirstObjectByType<ArenaGame>().Current.kills} deaths={Object.FindFirstObjectByType<ArenaGame>().Current.deaths}"); Photo("loaded"); }

    static string With(IEnumerator w) { pics = 0; foreach (var f in Directory.GetFiles("_Output/arena", "t_*.png")) File.Delete(f); return Begin(w); }
    public static string TestFight() => With(Fight()); public static string TestGuard() => With(Guard()); public static string TestStab() => With(Stab()); public static string TestRest() => With(Rest()); public static string TestLoad() => With(Load());
    public static string Forget() { SaveFiles.Delete("LazyDude Arena"); return "save game deleted"; }
    public static string Mute() { EditorUtility.audioMasterMute = true; return "muted"; }
    public static string Unmute() { EditorUtility.audioMasterMute = false; return "sound on"; }
}
/// For looking at the game view, HUD included.
public static class ArenaHudLook
{
    static Fighter P => UnityEngine.Object.FindFirstObjectByType<ArenaPlayer>().GetComponent<Fighter>();
    public static string Calm() { AudioListener.volume = 0; Application.runInBackground = true; return "ok"; }
    public static string Hurt() { var p = P; p.Teleport(new Vector3(-1.4f, 0, 5.2f), 0); foreach (var f in Fighter.All) { if (f != p) f.Abilities.SetBase(f.Stats.health, 55); } p.Abilities.SetBase(p.Stats.health, 48); p.Abilities.SetBase(p.Stats.stamina, 40); UnityEngine.Object.FindFirstObjectByType<ArenaCamera>().Snap(); return "ok"; }
    public static string Die() { P.Abilities.SetBase(P.Stats.health, 0); return "ok"; }
    public static string Shot() { ScreenCapture.CaptureScreenshot("_Output/arena/hud" + (++n) + ".png"); return "" + n; } static int n;
}
/// <summary>The tools of the package over the sample: debugger, cheats and a recording.</summary>
public static class ArenaTools
{
    public static string Debugger() { var d = LazyDude.Debugging.GameplayDebugger.Instance; d.Show(true); d.Select(Fighter.All.First(f => f.name.Contains("Bench")).gameObject); return d.Target?.Object.name; }
    public static string Cheats() { LazyDude.Debugging.GameplayDebugger.Instance.Show(false); LazyDude.Debugging.CheatMenu.Instance.Open(); return string.Join(", ", LazyDude.Cheats.All.Select(c => c.Name)); }
    public static string Record() { LazyDude.Debugging.Recorder.Begin(20); return "ok"; }
    public static string Rewind() { EditorApplication.isPaused = true; var r = LazyDude.Debugging.Recorder.Instance; var m = r.Moments; r.GetType().GetMethod("Show").Invoke(r, new object[] { m[m.Count * 2 / 5] }); return $"{m.Count} frames of {r.Characters.Count} characters, shown {r.Shown?.Time:0.00} of {m[m.Count - 1].Time:0.00}, player at {Fighter.All.First(f => f.name.Contains("Player")).transform.position}"; }
    public static string Back() { EditorApplication.isPaused = false; return "ok"; }
}

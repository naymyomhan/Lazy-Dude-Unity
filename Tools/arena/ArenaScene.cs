// Builds the scene of the Arena sample: a ruined court at dusk. Run after ArenaData.Make.
using System;
using System.Collections.Generic;
using System.Linq;
using LazyDude.AI;
using LazyDude.Animation;
using LazyDude.Samples;
using LazyDude.Saving;
using LazyDude.Tags;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

public static class ArenaScene
{
    const string Art = ArenaModel.Art; public const string ScenePath = ArenaModel.Root + "/Arena.unity";
    static System.Random dice; static float R(float a, float b) => Mathf.Lerp(a, b, (float)dice.NextDouble());

    /// Collects stones of one material into one mesh.
    class Pile
    {
        readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); readonly List<Vector2> uv = new List<Vector2>(); readonly List<int> tri = new List<int>();
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 off, float scale)
        {
            var normal = Vector3.Cross(b - a, d - a).normalized; int i = v.Count; v.AddRange(new[] { a, b, c, d }); n.AddRange(new[] { normal, normal, normal, normal });
            float w = (b - a).magnitude * scale, h = (d - a).magnitude * scale; uv.AddRange(new[] { off, off + new Vector2(w, 0), off + new Vector2(w, h), off + new Vector2(0, h) }); tri.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }
        /// A stone with cut edges.
        public void Block(Vector3 at, Vector3 size, Quaternion turn, float jitter = .015f, float cut = .03f, float scale = .45f)
        {
            Vector3 h = size / 2; var off = new Vector2(R(0, 1), R(0, 1)); var c = new Vector3[8]; for (int i = 0; i < 8; i++) c[i] = new Vector3(R(-jitter, jitter), R(-jitter, jitter), R(-jitter, jitter));
            Vector3 P(int x, int y, int z, int axis) { var s = new Vector3(x * (h.x - (axis == 0 ? 0 : cut)), y * (h.y - (axis == 1 ? 0 : cut)), z * (h.z - (axis == 2 ? 0 : cut))); return at + turn * (s + c[(x > 0 ? 1 : 0) + (y > 0 ? 2 : 0) + (z > 0 ? 4 : 0)]); }
            foreach (int s in new[] { -1, 1 })
            {
                Quad(P(s, -1, -s, 0), P(s, 1, -s, 0), P(s, 1, s, 0), P(s, -1, s, 0), off, scale); Quad(P(-s, s, -1, 1), P(-s, s, 1, 1), P(s, s, 1, 1), P(s, s, -1, 1), off, scale); Quad(P(-1, -s, s, 2), P(1, -s, s, 2), P(1, s, s, 2), P(-1, s, s, 2), off, scale);
                foreach (int t in new[] { -1, 1 })
                {
                    Edge(P(s, t, -1, 0), P(s, t, 1, 0), P(s, t, 1, 1), P(s, t, -1, 1)); Edge(P(s, -1, t, 0), P(s, 1, t, 0), P(s, 1, t, 2), P(s, -1, t, 2)); Edge(P(-1, s, t, 1), P(1, s, t, 1), P(1, s, t, 2), P(-1, s, t, 2));
                }
            }
            void Edge(Vector3 a, Vector3 b, Vector3 d, Vector3 e) { if (Vector3.Dot(Vector3.Cross(b - a, e - a), (a + d) / 2 - at) < 0) Quad(a, e, d, b, off, scale); else Quad(a, b, d, e, off, scale); }
        }
        /// A round part: rings of (height, radius) along `turn`'s up.
        public void Round(Vector3 at, Quaternion turn, int sides, float wobble, params float[] rings)
        {
            var off = R(0, 1); int start = v.Count, count = rings.Length / 2;
            for (int r = 0; r < count; r++) for (int s = 0; s <= sides; s++)
            {
                float w = s % sides * Mathf.PI * 2 / sides, radius = rings[r * 2 + 1] * (1 + wobble * Mathf.Sin(w * 3 + r * 1.7f + off * 9)); var d = new Vector3(Mathf.Sin(w), 0, Mathf.Cos(w));
                v.Add(at + turn * (d * radius + Vector3.up * rings[r * 2])); n.Add(turn * d); uv.Add(new Vector2((float)s / sides * Mathf.Max(1, Mathf.Round(rings[1] * 4)), rings[r * 2] * .5f + off));
            }
            for (int r = 0; r < count - 1; r++) for (int s = 0; s < sides; s++) { int i = start + r * (sides + 1) + s, j = i + sides + 1; tri.AddRange(new[] { i, i + 1, j, i + 1, j + 1, j }); }
        }
        public void Ground(float half, int cells)
        {
            int start = v.Count; float H(float x, float z) { float d = Mathf.Max(0, new Vector2(x, z).magnitude - 17); return d * d * .006f * (.35f + 1.5f * Mathf.PerlinNoise(x * .05f + 9, z * .05f + 4)) + d * .12f * (Mathf.PerlinNoise(x * .16f + 3, z * .16f) - .4f) - .035f + .03f * Mathf.PerlinNoise(x * .8f + 50, z * .8f + 50); }
            for (int z = 0; z <= cells; z++) for (int x = 0; x <= cells; x++)
            {
                float X = ((float)x / cells * 2 - 1) * half, Z = ((float)z / cells * 2 - 1) * half; v.Add(new Vector3(X, H(X, Z), Z)); uv.Add(new Vector2(X, Z) * .16f);
                n.Add(new Vector3(H(X - .5f, Z) - H(X + .5f, Z), 1, H(X, Z - .5f) - H(X, Z + .5f)).normalized);
            }
            for (int z = 0; z < cells; z++) for (int x = 0; x < cells; x++) { int i = start + z * (cells + 1) + x, j = i + cells + 1; tri.AddRange(new[] { i, j, i + 1, i + 1, j, j + 1 }); }
        }
        public Mesh Bake(string name)
        {
            var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateBounds(); MeshUtility.SetMeshCompression(m, ModelImporterMeshCompression.Medium); m.UploadMeshData(false);
            string path = Art + "/ArenaMeshes.asset"; if (!AssetDatabase.LoadMainAssetAtPath(path)) AssetDatabase.CreateAsset(m, path); else AssetDatabase.AddObjectToAsset(m, path); return m;
        }
    }

    static GameObject Child(Transform parent, string name, Vector3 at = default, Quaternion? turn = null) { var g = new GameObject(name); g.transform.SetParent(parent, false); g.transform.SetLocalPositionAndRotation(at, turn ?? Quaternion.identity); return g; }
    static GameObject Show(Transform parent, string name, Mesh mesh, Material mat, bool shadows = true) { var g = Child(parent, name); g.AddComponent<MeshFilter>().sharedMesh = mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off; g.isStatic = true; return g; }
    static void Solid(Transform parent, Vector3 at, Vector3 size, Quaternion turn) { var g = Child(parent, "Solid", at, turn); g.AddComponent<BoxCollider>().size = size; }

    public static string Make()
    {
        dice = new System.Random(11); AssetDatabase.Refresh(); AssetDatabase.DeleteAsset(Art + "/ArenaMeshes.asset");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Material stone = ArenaModel.Mat("Stone", new Color(.62f, .6f, .57f), .22f, map: "Stone"), earth = ArenaModel.Mat("Ground", new Color(.5f, .47f, .42f), .06f, map: "Ground"), wood = ArenaModel.Mat("Wood", new Color(.52f, .46f, .4f), .12f, map: "Wood"),
            rock = ArenaModel.Mat("Rock", new Color(.72f, .7f, .67f), .12f, map: "Ground"), clay = ArenaModel.Mat("Clay", new Color(.36f, .2f, .13f), .3f), embers = ArenaModel.Mat("Embers", new Color(.05f, .03f, .02f), .1f, 0, new Color(5.5f, 1.3f, .2f), "Ground"), cloth = ArenaModel.Mat("Banner", new Color(.24f, .045f, .04f), .05f); cloth.SetFloat("_Cull", 0);

        #region The court
        var level = new GameObject("Level").transform; Pile stones = new Pile(), slabs = new Pile(), soil = new Pile(), beams = new Pile(), cloths = new Pile();
        soil.Ground(60, 120); Solid(level, new Vector3(0, -.5f, 0), new Vector3(70, 1, 70), Quaternion.identity);
        for (float z = -10.4f; z < 10.5f; z += .82f) for (float x = -10.6f + (Mathf.RoundToInt(z / .82f) % 2 == 0 ? 0 : .55f); x < 10.6f; x += 1.1f)
        {
            float d = new Vector2(x, z).magnitude, keep = Mathf.PerlinNoise(x * .45f + 20, z * .45f + 7); if (d > 10.4f || d > 6.5f && keep < (d - 6.5f) * .2f || keep < .16f) continue;
            slabs.Block(new Vector3(x + R(-.015f, .015f), -.055f + R(-.014f, .008f), z), new Vector3(1.07f, .12f, .79f), Quaternion.Euler(R(-.35f, .35f), R(-.8f, .8f), R(-.35f, .35f)), .008f, .02f, .5f);
        }
        // Walls of single stones; `high` says how much of them still stands along the way from 0 to 1.
        void Wall(Vector3 from, Vector3 to, Func<float, float> high)
        {
            Vector3 way = to - from; float length = way.magnitude; var turn = Quaternion.LookRotation(Vector3.Cross(way, Vector3.up), Vector3.up); way /= length; const float row = .46f;
            for (int y = 0; y < 14; y++) for (float at = y % 2 * -.5f; at < length + .4f; ) { float w = R(.75f, 1.25f), mid = Mathf.Clamp01((at + w / 2) / length); if ((y + .6f) * row < high(mid) + R(-.22f, .22f)) stones.Block(from + way * (at + w / 2) + Vector3.up * (y + .5f) * row, new Vector3(w - .015f, row - .012f, R(.66f, .74f)), turn * Quaternion.Euler(0, R(-1.2f, 1.2f), 0)); at += w; }
            for (int i = 0; i < Mathf.CeilToInt(length / 1.5f); i++) { float a = i * 1.5f + .75f, h = high(Mathf.Clamp01(a / length)); if (h > .5f && a < length + .5f) Solid(level, from + way * a + Vector3.up * h / 2, new Vector3(1.5f, h, .74f), turn); }
        }
        float Worn(float t, float seed, float low, float top) => Mathf.Lerp(low, top, Mathf.Clamp01(Mathf.PerlinNoise(t * 3.2f + seed, seed) * 1.5f - .25f));
        const float S = 13;
        Wall(new Vector3(-S, 0, -S), new Vector3(S, 0, -S), t => Worn(t, 3, 3, 5)); Wall(new Vector3(S, 0, -S), new Vector3(S, 0, S), t => Worn(t, 8, 1.6f, 4.6f));
        Wall(new Vector3(-S, 0, S * .15f), new Vector3(-S, 0, -S), t => Worn(t, 5.4f, .9f, 4.2f)); Wall(new Vector3(-S, 0, S), new Vector3(-S, 0, S * .15f), t => Worn(t, 2.2f, .4f, 1.6f));
        Wall(new Vector3(S, 0, S), new Vector3(2.6f, 0, S), t => Worn(t, 1.1f, 2.4f, 4.4f)); Wall(new Vector3(-2.6f, 0, S), new Vector3(-S, 0, S), t => Mathf.Lerp(4.2f, .7f, t * 1.5f) + Worn(t, 6, -.2f, .4f));
        // The gate, with iron bars.
        for (int y = 0; y < 9; y++) foreach (int s in new[] { -1, 1 }) stones.Block(new Vector3(s * 2.45f, .3f + y * .56f, S), new Vector3(1.15f, .55f, 1.15f), Quaternion.Euler(0, R(-1.5f, 1.5f), 0), .02f, .05f);
        for (int i = -4; i <= 4; i++) { float a = i * 20 * Mathf.Deg2Rad; stones.Block(new Vector3(Mathf.Sin(a) * 2.45f, 4.9f + Mathf.Cos(a) * 1.5f - .3f, S), new Vector3(.92f, .8f, 1.05f), Quaternion.Euler(0, 0, -i * 15), .02f, .05f); }
        for (int i = -4; i <= 4; i++) beams.Round(new Vector3(i * .42f, 0, S + .1f), Quaternion.identity, 6, 0, 0, .035f, 5.2f, .035f); for (int y = 1; y < 6; y++) beams.Round(new Vector3(-2, y * .9f, S + .1f), Quaternion.Euler(0, 0, -90), 6, 0, 0, .03f, 4, .03f);
        Solid(level, new Vector3(0, 2.6f, S), new Vector3(6.2f, 5.2f, .9f), Quaternion.identity);
        // Pillars, some of them broken.
        foreach (var (x, z, h) in new[] { (-7.2f, 6.8f, 5.2f), (7.4f, 7.6f, 5.2f), (-8.2f, -.6f, 2.3f), (8.4f, -1.4f, 5.2f), (-6.8f, -7.6f, 4.1f), (7.4f, -8f, 1.5f) })
        {
            var at = new Vector3(x, 0, z); stones.Block(at + Vector3.up * .16f, new Vector3(1.35f, .34f, 1.35f), Quaternion.Euler(0, R(-3, 3), 0), .02f, .05f);
            for (float y = .32f; y < h; y += .8f) { float t = Mathf.Min(.79f, h - y); stones.Round(at + Vector3.up * y + new Vector3(R(-.015f, .015f), 0, R(-.015f, .015f)), Quaternion.Euler(0, R(0, 90), 0), 14, .012f, 0, 0, 0, .4f, .03f, .43f, t - .03f, .43f, t, .4f, t + (y + .8f >= h && h < 5 ? R(.05f, .2f) : 0), 0); }
            if (h > 5) stones.Block(at + Vector3.up * (h + .22f), new Vector3(1.3f, .4f, 1.3f), Quaternion.Euler(0, R(-3, 3), 0), .02f, .08f);
            var g = Child(level, "Pillar", at + Vector3.up * h / 2); var c = g.AddComponent<CapsuleCollider>(); c.radius = .5f; c.height = h + .8f;
        }
        stones.Round(new Vector3(-9.7f, .42f, -1.6f), Quaternion.Euler(90, 28, 0), 14, .015f, 0, 0, 0, .4f, .03f, .43f, 1.5f, .43f, 1.53f, .4f, 1.6f, 0); Solid(level, new Vector3(-9.35f, .4f, -.95f), new Vector3(.8f, .8f, 1.6f), Quaternion.Euler(0, 28, 0));
        // Rubble along the walls, rocks and dead trees outside.
        for (int i = 0; i < 80; i++) { int side = i % 4; float a = R(-12, 12), b = 12.3f - Mathf.Abs(R(-1, 1) * R(0, 1.6f)); var p = side switch { 0 => new Vector3(a, 0, b), 1 => new Vector3(b, 0, a), 2 => new Vector3(-b, 0, a), _ => new Vector3(a, 0, -b) }; if (p.z > 11 && Mathf.Abs(p.x) < 3) continue; float s = R(.12f, .42f); stones.Block(p + Vector3.up * s * .3f, new Vector3(s * R(1, 1.7f), s, s * R(.8f, 1.3f)), Quaternion.Euler(R(-25, 25), R(0, 360), R(-25, 25)), s * .12f, s * .12f); }
        var rocks = new Pile(); for (int i = 0; i < 26; i++) { float a = R(0, 360) * Mathf.Deg2Rad, d = R(17, 40), s = R(.6f, 2.6f); rocks.Block(new Vector3(Mathf.Sin(a) * d, d * .03f, Mathf.Cos(a) * d), new Vector3(s * 1.4f, s, s), Quaternion.Euler(R(-20, 20), R(0, 360), R(-20, 20)), s * .16f, s * .2f, .2f); }
        void Branch(Vector3 at, Quaternion turn, float length, float thick, int depth)
        {
            beams.Round(at, turn, depth > 2 ? 8 : 5, .06f, 0, thick, length * .5f, thick * .82f, length, thick * .66f); if (depth == 0) return; var end = at + turn * Vector3.up * length;
            for (int i = 0, n = depth > 3 ? 3 : 2; i < n; i++) Branch(end, turn * Quaternion.Euler(0, i * 360f / n + R(-50, 50), 0) * Quaternion.Euler(R(18, 46), 0, 0), length * R(.62f, .86f), thick * .62f, depth - 1);
        }
        foreach (var (x, z, s) in new[] { (-17.5f, 9f, 1.15f), (-15.6f, 16.5f, .9f), (9f, 17.5f, 1.2f), (17.4f, 1f, 1f), (-18.5f, -5f, 1f) }) Branch(new Vector3(x, -.1f, z), Quaternion.Euler(R(-6, 6), R(0, 360), R(-6, 6)), 2.1f * s, .3f * s, 5);
        #endregion

        #region Places: the fire, a bench with a brazier, a post at the gate
        var fire = Child(null, "Campfire", new Vector3(0, 0, -6.6f)).transform; Pile logs = beams, ring = stones;
        for (int i = 0; i < 9; i++) { float a = i * 40 * Mathf.Deg2Rad; ring.Block(fire.position + new Vector3(Mathf.Sin(a) * .62f, .09f, Mathf.Cos(a) * .62f), new Vector3(.36f, .22f, .22f), Quaternion.Euler(0, i * 40 + R(-9, 9), R(-6, 6)), .03f, .05f); }
        for (int i = 0; i < 6; i++) logs.Round(fire.position + Quaternion.Euler(0, i * 60 + 13, 0) * new Vector3(0, .03f, -.5f), Quaternion.Euler(0, i * 60 + 13, 0) * Quaternion.Euler(R(54, 64), 0, 0), 7, .08f, 0, .02f, .02f, .055f, .72f, .04f, .74f, 0);
        var coal = new Pile(); coal.Round(fire.position + Vector3.up * -.02f, Quaternion.identity, 12, .12f, 0, .42f, .07f, .3f, .11f, .12f, .13f, 0);
        Solid(level, fire.position + Vector3.up * .25f, new Vector3(1.1f, .5f, 1.1f), Quaternion.identity);

        var bench = new Vector3(6.2f, 0, 3.4f); var benchTurn = Quaternion.Euler(0, 20, 0);   // whoever sits looks along benchTurn's forward
        beams.Block(bench + Vector3.up * .43f, new Vector3(1.7f, .08f, .44f), benchTurn, .01f, .015f, .8f); foreach (int s in new[] { -1, 1 }) ring.Block(bench + benchTurn * new Vector3(s * .62f, .19f, 0), new Vector3(.24f, .4f, .4f), benchTurn, .02f, .04f);
        Solid(level, bench + Vector3.up * .24f, new Vector3(1.7f, .46f, .4f), benchTurn);
        var brazier = bench + benchTurn * new Vector3(0, 0, 1.9f); beams.Round(brazier, Quaternion.identity, 10, 0, 0, .2f, .05f, .2f, .07f, .05f, .7f, .05f, .74f, .14f, .95f, .32f, .97f, .3f, .85f, .2f); coal.Round(brazier + Vector3.up * .87f, Quaternion.identity, 10, .1f, 0, .27f, .06f, .18f, .09f, 0);
        Solid(level, brazier + Vector3.up * .5f, new Vector3(.5f, 1, .5f), Quaternion.identity);
        // Banners beside the gate.
        foreach (int s in new[] { -1, 1 }) { var at = new Vector3(s * 4.6f, 3.5f, S - .42f); beams.Round(at + new Vector3(-.6f, .05f, 0), Quaternion.Euler(0, 0, -90), 6, 0, 0, .03f, 1.2f, .03f); for (int i = 0; i < 10; i++) { float l = 1.9f + R(-.45f, .35f), x = -.5f + i * .1f; cloths.Block(at + new Vector3(x + .05f, -l / 2, Mathf.Sin(i * 1.1f) * .03f), new Vector3(.104f, l, .012f), Quaternion.Euler(0, Mathf.Cos(i * 1.1f) * 16, 0), 0, .002f); } }
        #endregion

        Show(level, "Ground", soil.Bake("Ground"), earth, false); Show(level, "Slabs", slabs.Bake("Slabs"), stone, false); Show(level, "Stones", stones.Bake("Stones"), stone); Show(level, "Wood", beams.Bake("Wood"), wood); Show(level, "Rocks", rocks.Bake("Rocks"), rock); Show(level, "Embers", coal.Bake("Embers"), embers, false); Show(level, "Banners", cloths.Bake("Banners"), cloth);

        #region Light and air
        var sky = ArenaModel.Mat("Sky", Color.white, shader: "Skybox/Cubemap"); var importer = (TextureImporter)AssetImporter.GetAtPath(Art + "/Sky.png");
        importer.textureShape = TextureImporterShape.TextureCube; importer.maxTextureSize = 1024; var set = new TextureImporterSettings(); importer.ReadTextureSettings(set); set.cubemapConvolution = TextureImporterCubemapConvolution.Specular; set.mipmapEnabled = true; set.generateCubemap = TextureImporterGenerateCubemap.Cylindrical; importer.SetTextureSettings(set); importer.textureCompression = TextureImporterCompression.CompressedHQ; importer.SaveAndReimport();
        var cube = AssetDatabase.LoadAssetAtPath<Cubemap>(Art + "/Sky.png"); sky.SetTexture("_Tex", cube); sky.SetColor("_Tint", new Color(.5f, .5f, .5f)); sky.SetFloat("_Exposure", 1.35f);
        RenderSettings.skybox = sky; RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.ambientSkyColor = new Color(.46f, .52f, .62f); RenderSettings.ambientEquatorColor = new Color(.4f, .4f, .43f); RenderSettings.ambientGroundColor = new Color(.2f, .18f, .165f);
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom; RenderSettings.customReflectionTexture = cube; RenderSettings.reflectionIntensity = 1.3f; RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogDensity = .021f; RenderSettings.fogColor = new Color(.25f, .245f, .255f);
        var lights = new GameObject("Light").transform; var sun = Child(lights, "Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.transform.forward = -new Vector3(-.62f, .4f, .77f).normalized; sun.color = new Color(1f, .74f, .52f); sun.intensity = 2.6f; sun.shadows = LightShadows.Soft; sun.shadowStrength = .92f; RenderSettings.sun = sun;
        Light Flame(Vector3 at, float power, float range, bool shadow) { var l = Child(lights, "Fire", at).AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, .52f, .2f); l.intensity = power; l.range = range; l.shadows = shadow ? LightShadows.Soft : LightShadows.None; l.gameObject.AddComponent<ArenaFlicker>(); return l; }
        Flame(fire.position + Vector3.up * .95f, 9, 9, true); Flame(brazier + Vector3.up * 1.5f, 6, 7, false);
        var smoke = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, .35f), new Keyframe(.3f, 1), new Keyframe(1, .05f)));
        void Burn(Transform parent, Vector3 at, float size)
        {
            var flame = ArenaData.Particles("Flame", new Color(1f, .4f, .1f, .8f), ps =>
            {
                var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(.45f, .95f); m.startSpeed = new ParticleSystem.MinMaxCurve(.7f, 1.5f); m.startSize = new ParticleSystem.MinMaxCurve(.25f, .5f); m.startRotation = new ParticleSystem.MinMaxCurve(0, 6); m.prewarm = true; var e = ps.emission; e.rateOverTime = 60;
                var s = ps.shape; s.shapeType = ParticleSystemShapeType.Cone; s.angle = 5; s.radius = .2f; s.rotation = new Vector3(-90, 0, 0); var o = ps.sizeOverLifetime; o.enabled = true; o.size = smoke; var c = ps.colorOverLifetime; c.enabled = true; c.color = ArenaData.Fade(); var w = ps.noise; w.enabled = true; w.strength = .25f; w.frequency = 1.4f;
            });
            var embersUp = ArenaData.Particles("Embers", new Color(1f, .5f, .15f), ps =>
            {
                var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(1, 2.6f); m.startSpeed = new ParticleSystem.MinMaxCurve(.5f, 1.4f); m.startSize = new ParticleSystem.MinMaxCurve(.012f, .03f); m.simulationSpace = ParticleSystemSimulationSpace.World; var e = ps.emission; e.rateOverTime = 9;
                var s = ps.shape; s.shapeType = ParticleSystemShapeType.Cone; s.angle = 12; s.radius = .2f; s.rotation = new Vector3(-90, 0, 0); var c = ps.colorOverLifetime; c.enabled = true; c.color = ArenaData.Fade(); var w = ps.noise; w.enabled = true; w.strength = .7f; w.frequency = .7f;
            });
            foreach (var p in new[] { flame, embersUp }) { var g = (GameObject)PrefabUtility.InstantiatePrefab(p.gameObject); g.transform.SetParent(parent, false); g.transform.localPosition = at; g.transform.localScale = Vector3.one * size; var m = g.GetComponent<ParticleSystem>().main; m.scalingMode = ParticleSystemScalingMode.Hierarchy; }
        }
        Burn(lights, fire.position + Vector3.up * .15f, 1); Burn(lights, brazier + Vector3.up * .92f, .7f);
        var dust = ArenaData.Particles("Dust", new Color(1f, .82f, .6f, .35f), ps => { var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(6, 12); m.startSpeed = 0; m.startSize = new ParticleSystem.MinMaxCurve(.01f, .028f); m.maxParticles = 400; m.prewarm = true; m.simulationSpace = ParticleSystemSimulationSpace.World; var e = ps.emission; e.rateOverTime = 32; var s = ps.shape; s.shapeType = ParticleSystemShapeType.Box; s.scale = new Vector3(22, 4, 22); var c = ps.colorOverLifetime; c.enabled = true; c.color = ArenaData.Fade(); var w = ps.noise; w.enabled = true; w.strength = .18f; w.frequency = .2f; });
        var d2 = (GameObject)PrefabUtility.InstantiatePrefab(dust.gameObject); d2.transform.SetParent(lights, false); d2.transform.localPosition = Vector3.up * 2;
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(Art + "/Look.asset"); if (!profile) { AssetDatabase.CreateAsset(profile = ScriptableObject.CreateInstance<VolumeProfile>(), Art + "/Look.asset"); }
        T Fx<T>() where T : VolumeComponent { if (!profile.TryGet(out T c)) { c = profile.Add<T>(true); AssetDatabase.AddObjectToAsset(c, profile); } return c; }
        Fx<Tonemapping>().mode.Override(TonemappingMode.Neutral); var bloom = Fx<Bloom>(); bloom.threshold.Override(1.1f); bloom.intensity.Override(.55f); bloom.scatter.Override(.65f); Fx<Vignette>().intensity.Override(.27f); var grade = Fx<ColorAdjustments>(); grade.postExposure.Override(.6f); grade.contrast.Override(12); grade.saturation.Override(-8); EditorUtility.SetDirty(profile); foreach (var c in profile.components) EditorUtility.SetDirty(c);
        var volume = Child(lights, "Look").AddComponent<Volume>(); volume.sharedProfile = profile;
        #endregion

        #region Who and what is in it
        GameObject Put(string prefab, Vector3 at, float yaw) { var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{ArenaData.Prefabs}/{prefab}.prefab")); g.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0)); return g; }
        var player = Put("Player", new Vector3(0, 0, -8.2f), 0).GetComponent<Fighter>();
        var cam = new GameObject("Camera") { tag = "MainCamera" }.AddComponent<Camera>(); cam.fieldOfView = 52; cam.nearClipPlane = .08f; cam.farClipPlane = 300; cam.gameObject.AddComponent<AudioListener>(); var data = cam.GetUniversalAdditionalCameraData(); data.renderPostProcessing = true; data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        var view = cam.gameObject.AddComponent<ArenaCamera>(); ArenaData.Set(view, ("fighter", player)); cam.transform.SetPositionAndRotation(new Vector3(0, 2.6f, -12.4f), Quaternion.Euler(12, 0, 0));
        var seat = Child(level, "Bench", bench, benchTurn).AddComponent<SmartObject>(); var so = new SerializedObject(seat); so.FindProperty("activities").boxedValue = new GameplayTagContainer(ArenaTags.Sit); var slot = so.FindProperty("slots").GetArrayElementAtIndex(0); slot.FindPropertyRelative("position").vector3Value = new Vector3(0, 0, .42f); slot.FindPropertyRelative("yaw").floatValue = 0; so.ApplyModifiedPropertiesWithoutUndo(); ArenaData.Set(seat, ("montage", ArenaData.Get<MontageAsset>("Montage_Sit")), ("seconds", new Vector2(25, 45)), ("cooldown", 8f));
        var post = Child(level, "Post", new Vector3(-1.4f, 0, 8.2f)).AddComponent<SmartObject>(); so = new SerializedObject(post); so.FindProperty("activities").boxedValue = new GameplayTagContainer(ArenaTags.Watch); slot = so.FindProperty("slots").GetArrayElementAtIndex(0); slot.FindPropertyRelative("position").vector3Value = Vector3.zero; slot.FindPropertyRelative("yaw").floatValue = 0; so.ApplyModifiedPropertiesWithoutUndo(); ArenaData.Set(post, ("seconds", new Vector2(25, 45)), ("cooldown", 8f));
        Put("Guard", bench + benchTurn * new Vector3(0, 0, .42f), 20).name = "Guard On The Bench"; Put("Guard", new Vector3(-1.4f, 0, 8.2f), 0).name = "Guard At The Gate";

        var shards = ArenaData.Particles("Shards", new Color(.55f, .33f, .22f), ps =>
        {
            var m = ps.main; m.duration = .3f; m.loop = false; m.startLifetime = new ParticleSystem.MinMaxCurve(.8f, 1.5f); m.startSpeed = new ParticleSystem.MinMaxCurve(1, 3.4f); m.startSize = new ParticleSystem.MinMaxCurve(.05f, .14f); m.startRotation3D = true; m.startRotationX = m.startRotationY = m.startRotationZ = new ParticleSystem.MinMaxCurve(0, 6); m.gravityModifier = 1.5f; m.simulationSpace = ParticleSystemSimulationSpace.World;
            var e = ps.emission; e.rateOverTime = 0; e.SetBursts(new[] { new ParticleSystem.Burst(0, 18) }); var s = ps.shape; s.shapeType = ParticleSystemShapeType.Sphere; s.radius = .2f; var c = ps.collision; c.enabled = true; c.type = ParticleSystemCollisionType.World; c.bounce = .25f; c.dampen = .4f; c.collidesWith = 1; var o = ps.sizeOverLifetime; o.enabled = true; o.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, 1), new Keyframe(.75f, 1), new Keyframe(1, 0)));
        });
        var shardMesh = new Pile(); shardMesh.Block(Vector3.zero, new Vector3(1, .18f, .8f), Quaternion.identity, .12f, .05f); var one = shards.gameObject; { var root = PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(one)); var r = root.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Mesh; r.mesh = shardMesh.Bake("Shard"); r.sharedMaterial = clay; r.shadowCastingMode = ShadowCastingMode.On; PrefabUtility.SaveAsPrefabAsset(root, AssetDatabase.GetAssetPath(one)); PrefabUtility.UnloadPrefabContents(root); }
        var potMesh = new Pile(); potMesh.Round(Vector3.zero, Quaternion.identity, 18, .012f, 0, 0, 0, .13f, .04f, .16f, .2f, .235f, .34f, .25f, .46f, .2f, .54f, .115f, .6f, .11f, .63f, .15f, .655f, .15f, .65f, .11f, .5f, .09f); var pm = potMesh.Bake("Pot"); pm.RecalculateNormals();
        var pot = new GameObject("Pot"); pot.AddComponent<MeshFilter>().sharedMesh = pm; pot.AddComponent<MeshRenderer>().sharedMaterial = clay; var pc = pot.AddComponent<CapsuleCollider>(); pc.radius = .23f; pc.height = .66f; pc.center = Vector3.up * .32f; pot.AddComponent<SavedObject>(); ArenaData.Set(pot.AddComponent<ArenaPot>(), ("shards", AssetDatabase.LoadAssetAtPath<GameObject>(ArenaData.Prefabs + "/Shards.prefab").GetComponent<ParticleSystem>()), ("sound", new OneShotSound { clips = new[] { AssetDatabase.LoadAssetAtPath<AudioClip>(Art + "/Break.wav") }, volume = .8f, pitchVariation = .1f }));
        PrefabUtility.SaveAsPrefabAsset(pot, ArenaData.Prefabs + "/Pot.prefab"); UnityEngine.Object.DestroyImmediate(pot); var pots = new GameObject("Pots").transform;
        foreach (var (x, z) in new[] { (-3.6f, -9.4f), (-4.5f, -9.9f), (-3.6f, -10.4f), (4.4f, -9.6f), (5.2f, -10.2f), (9.6f, 6.2f), (10.3f, 5.3f), (-9.8f, 4.9f), (-10.6f, 4.1f), (-9.7f, 3.6f) }) { var g = Put("Pot", new Vector3(x, 0, z), R(0, 360)); g.transform.SetParent(pots); g.transform.localScale = Vector3.one * R(1.4f, 1.9f); }

        var game = new GameObject("Game").AddComponent<ArenaGame>(); ArenaData.Set(game, ("player", player), ("view", view), ("fire", fire), ("level", level));
        var panel = ArenaData.Asset<PanelSettings>("ArenaPanel", p => { p.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ArenaModel.Root + "/UI/ArenaTheme.tss"); p.scaleMode = PanelScaleMode.ScaleWithScreenSize; p.referenceResolution = new Vector2Int(1920, 1080); p.match = .5f; }, ArenaModel.Root + "/UI");
        var doc = new GameObject("Hud").AddComponent<UIDocument>(); doc.panelSettings = panel; doc.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(ArenaModel.Root + "/UI/ArenaHud.uxml"); ArenaData.Set(doc.gameObject.AddComponent<ArenaHud>(), ("player", player), ("game", game));
        #endregion
        AssetDatabase.SaveAssets(); EditorSceneManager.SaveScene(scene, ScenePath);
        return "scene made: " + scene.GetRootGameObjects().Length + " roots";
    }
}

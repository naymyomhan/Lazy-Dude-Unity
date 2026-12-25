// Makes the body of the Arena sample: materials, meshes, avatar and a posable model. Everything is computed here, so
// the package needs no bought or borrowed art. Run with the editor open: ArenaModel.Make
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class ArenaModel
{
    public const string Root = "Assets/Arena", Art = Root + "/Art", ModelPath = Art + "/DummyModel.asset";
    static readonly Dictionary<string, Vector3> Bones = new Dictionary<string, Vector3>
    {
        ["Hips"] = new Vector3(0, .95f, 0), ["Spine"] = new Vector3(0, 1.05f, 0), ["Chest"] = new Vector3(0, 1.2f, 0), ["Neck"] = new Vector3(0, 1.47f, 0), ["Head"] = new Vector3(0, 1.55f, 0),
        ["LeftUpperLeg"] = new Vector3(-.1f, .9f, 0), ["LeftLowerLeg"] = new Vector3(-.1f, .49f, 0), ["LeftFoot"] = new Vector3(-.1f, .08f, 0),
        ["RightUpperLeg"] = new Vector3(.1f, .9f, 0), ["RightLowerLeg"] = new Vector3(.1f, .49f, 0), ["RightFoot"] = new Vector3(.1f, .08f, 0),
        ["LeftUpperArm"] = new Vector3(-.2f, 1.4f, 0), ["LeftLowerArm"] = new Vector3(-.48f, 1.4f, 0), ["LeftHand"] = new Vector3(-.74f, 1.4f, 0),
        ["RightUpperArm"] = new Vector3(.2f, 1.4f, 0), ["RightLowerArm"] = new Vector3(.48f, 1.4f, 0), ["RightHand"] = new Vector3(.74f, 1.4f, 0),
    };
    static string ParentOf(string b) => b switch
    {
        "Hips" => null, "Spine" => "Hips", "Chest" => "Spine", "Neck" => "Chest", "Head" => "Neck",
        _ when b.EndsWith("UpperLeg") => "Hips", _ when b.EndsWith("LowerLeg") => b.Replace("Lower", "Upper"), _ when b.EndsWith("Foot") => b.Replace("Foot", "LowerLeg"),
        _ when b.EndsWith("UpperArm") => "Chest", _ when b.EndsWith("LowerArm") => b.Replace("Lower", "Upper"), _ => b.Replace("Hand", "LowerArm"),
    };

    public static Material Mat(string name, Color color, float smooth = .2f, float metal = 0, Color? glow = null, string map = null, float tiling = 1, string shader = "Universal Render Pipeline/Lit")
    {
        string path = $"{Art}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) AssetDatabase.CreateAsset(m = new Material(Shader.Find(shader)), path);
        m.shader = Shader.Find(shader);
        m.SetColor("_BaseColor", color);
        if (m.HasProperty("_Smoothness")) { m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal); }
        if (map != null) { m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Art}/{map}.png")); m.SetTextureScale("_BaseMap", Vector2.one * tiling); }
        if (glow is { } g) { m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission;   // without it URP switches the glow off when it saves the material
            m.SetColor("_EmissionColor", g); m.SetTexture("_EmissionMap", m.GetTexture("_BaseMap")); }   // coals glow unevenly
        EditorUtility.SetDirty(m);
        return m;
    }

    // A round body from a profile of (height, radius), squeezed in x and z.
    static Mesh Lathe(float sx, float sz, params float[] profile)
    {
        const int around = 18; int rows = profile.Length / 2;
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
        for (int r = 0; r < rows; r++) for (int a = 0; a <= around; a++)
        {
            float w = a * Mathf.PI * 2 / around;
            v.Add(new Vector3(Mathf.Sin(w) * profile[r * 2 + 1] * sx, profile[r * 2], Mathf.Cos(w) * profile[r * 2 + 1] * sz)); uv.Add(new Vector2((float)a / around, (float)r / rows));
        }
        for (int r = 0; r < rows - 1; r++) for (int a = 0; a < around; a++)
        {
            int i = r * (around + 1) + a, j = i + around + 1;
            tris.AddRange(new[] { i, i + 1, j, i + 1, j + 1, j });
        }
        var mesh = new Mesh(); mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals();
        var n = mesh.normals; for (int r = 0; r < rows; r++) { int a = r * (around + 1), b = a + around; n[a] = n[b] = (n[a] + n[b]).normalized; if (profile[r * 2 + 1] < 1e-4f) for (int i = a; i <= b; i++) n[i] = r == 0 ? Vector3.down : Vector3.up; }
        mesh.normals = n; return mesh;
    }
    static Mesh Ball(float x, float y, float z) { var p = new List<float>(); for (int i = 0; i <= 8; i++) { float w = Mathf.PI * i / 8; p.Add(-Mathf.Cos(w) * y); p.Add(i == 0 || i == 8 ? 0 : Mathf.Sin(w)); } return Lathe(x, z, p.ToArray()); }
    static Mesh Limb(float length, float from, float to) => Lathe(1, 1, -from * .7f, 0, -from * .4f, from * .75f, 0, from, length * .35f, Mathf.Lerp(from, to, .2f) * 1.05f, length, to, length + to * .4f, to * .75f, length + to * .7f, 0);
    static Mesh Box(float x, float y, float z)
    {
        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube); var mesh = UnityEngine.Object.Instantiate(cube.GetComponent<MeshFilter>().sharedMesh); UnityEngine.Object.DestroyImmediate(cube);
        mesh.vertices = mesh.vertices.Select(p => Vector3.Scale(p, new Vector3(x, y, z))).ToArray(); mesh.RecalculateBounds(); return mesh;
    }
    static Mesh Blade(float from, float length, float width, float thick)
    {
        var v = new List<Vector3>(); var tris = new List<int>();
        Vector3[] ring(float z, float w, float t) => new[] { new Vector3(0, w, z), new Vector3(t, 0, z), new Vector3(0, -w, z), new Vector3(-t, 0, z) };
        var a = ring(from, width, thick); var b = ring(from + length * .86f, width * .72f, thick * .8f); var tip = new Vector3(0, 0, from + length);
        void tri(Vector3 p, Vector3 q, Vector3 r) { int i = v.Count; if (Vector3.Dot(Vector3.Cross(q - p, r - p), (p + q + r) / 3 - new Vector3(0, 0, (p.z + q.z + r.z) / 3)) < 0) (q, r) = (r, q); v.AddRange(new[] { p, q, r }); tris.AddRange(new[] { i, i + 1, i + 2 }); }
        for (int i = 0; i < 4; i++) { int j = (i + 1) % 4; tri(a[i], a[j], b[i]); tri(a[j], b[j], b[i]); tri(b[i], b[j], tip); }
        var mesh = new Mesh(); mesh.SetVertices(v); mesh.SetTriangles(tris, 0); mesh.SetUVs(0, v.Select(p => new Vector2(p.z, p.y)).ToList()); mesh.RecalculateNormals(); return mesh;
    }

    // bone, material slot, mesh, place and turn from the bone
    static IEnumerable<(string bone, string mat, Mesh mesh, Matrix4x4 at)> Parts()
    {
        Matrix4x4 At(float x, float y, float z, float rx = 0, float ry = 0, float rz = 0) => Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(rx, ry, rz), Vector3.one);
        yield return ("Hips", "Cloth", Lathe(1.05f, .75f, -.13f, 0, -.12f, .08f, -.07f, .145f, .02f, .15f, .13f, .125f, .16f, 0), At(0, 0, 0));
        yield return ("Hips", "Cloth", Lathe(1.05f, .85f, -.3f, .215f, -.22f, .2f, -.08f, .172f, .03f, .15f), At(0, 0, 0));
        yield return ("Hips", "Cloth", Lathe(1.05f, .85f, .03f, .148f, -.08f, .168f, -.22f, .196f, -.3f, .213f), At(0, 0, 0));   // its inside
        yield return ("Hips", "Leather", Lathe(1.06f, .82f, .02f, .15f, .025f, .163f, .075f, .16f, .08f, .14f), At(0, 0, 0));
        yield return ("Spine", "Cloth", Lathe(1.02f, .76f, -.03f, .1f, 0, .13f, .1f, .138f, .19f, .14f, .22f, 0), At(0, 0, 0));
        yield return ("Chest", "Armour", Lathe(1.08f, .78f, -.06f, 0, -.05f, .135f, .03f, .158f, .12f, .178f, .19f, .176f, .24f, .14f, .275f, .08f, .285f, 0), At(0, 0, 0));
        yield return ("Chest", "Armour", Box(.018f, .24f, .02f), At(0, .085f, .132f, -6));
        yield return ("Neck", "Leather", Lathe(1, 1, -.03f, .075f, .02f, .06f, .1f, .055f), At(0, 0, 0));
        yield return ("Head", "Armour", Lathe(.94f, 1.08f, -.03f, .075f, -.025f, .092f, .04f, .104f, .12f, .11f, .18f, .098f, .225f, .065f, .25f, .025f, .255f, 0), At(0, 0, 0));
        yield return ("Head", "Armour", Box(.016f, .2f, .03f), At(0, .1f, .108f, -4));
        yield return ("Head", "Dark", Box(.15f, .024f, .05f), At(0, .115f, .092f));
        yield return ("Head", "Eyes", Box(.034f, .011f, .052f), At(-.034f, .115f, .0935f));
        yield return ("Head", "Eyes", Box(.034f, .011f, .052f), At(.034f, .115f, .0935f));
        yield return ("Head", "Cloth", Lathe(.35f, 1.35f, .2f, .06f, .25f, .085f, .3f, .08f, .33f, .04f, .335f, 0), At(0, -.01f, -.02f, -8));
        foreach (int side in new[] { -1, 1 })
        {
            string s = side < 0 ? "Left" : "Right"; float along = side < 0 ? 90 : -90;
            yield return (s + "UpperArm", "Armour", Ball(.088f, .08f, .09f), At(side * .01f, .012f, 0, 0, 0, side * -18));
            yield return (s + "UpperArm", "Cloth", Limb(.28f, .055f, .045f), At(0, 0, 0, 0, 0, along));
            yield return (s + "LowerArm", "Leather", Limb(.23f, .046f, .036f), At(0, 0, 0, 0, 0, along));
            yield return (s + "LowerArm", "Armour", Lathe(1, 1, .05f, .044f, .055f, .054f, .13f, .051f, .21f, .046f, .215f, .036f), At(0, 0, 0, 0, 0, along));
            yield return (s + "Hand", "Leather", Ball(.062f, .036f, .046f), At(side * .055f, 0, 0));
            yield return (s + "UpperLeg", "Cloth", Limb(.41f, .088f, .06f), At(0, 0, 0, 180));
            yield return (s + "LowerLeg", "Armour", Ball(.062f, .068f, .066f), At(0, 0, .014f));
            yield return (s + "LowerLeg", "Leather", Limb(.4f, .056f, .044f), At(0, 0, 0, 180));
            yield return (s + "LowerLeg", "Armour", Lathe(1, 1.08f, -.36f, .044f, -.355f, .054f, -.2f, .064f, -.07f, .06f, -.065f, .05f), At(0, 0, .004f));
            yield return (s + "Foot", "Leather", Ball(.054f, .05f, .135f), At(0, -.03f, .055f));
            yield return (s + "Foot", "Dark", Box(.09f, .02f, .22f), At(0, -.07f, .05f));
        }
        yield return ("Sword", "Leather", Lathe(1, 1, -.09f, .016f, 0, .019f, .1f, .015f), At(0, 0, 0, 90));
        yield return ("Sword", "Trim", Ball(.027f, .027f, .027f), At(0, 0, -.105f));
        yield return ("Sword", "Trim", Box(.028f, .2f, .03f), At(0, 0, .11f));
        yield return ("Sword", "Blade", Blade(.12f, .88f, .032f, .009f), At(0, 0, 0));
    }

    static readonly (string slot, Color player, Color enemy, float smooth, float metal)[] Looks =
    {
        ("Armour", new Color(.42f, .44f, .47f), new Color(.2f, .17f, .16f), .5f, .75f), ("Cloth", new Color(.07f, .12f, .2f), new Color(.26f, .05f, .045f), .08f, 0),
        ("Leather", new Color(.17f, .115f, .075f), new Color(.1f, .08f, .07f), .25f, 0), ("Trim", new Color(.55f, .41f, .2f), new Color(.24f, .2f, .17f), .55f, .8f),
        ("Blade", new Color(.6f, .62f, .65f), new Color(.38f, .36f, .35f), .68f, .9f), ("Dark", new Color(.02f, .02f, .022f), new Color(.02f, .02f, .02f), .1f, 0), ("Eyes", new Color(.1f, .2f, .3f), new Color(.3f, .06f, .02f), .1f, 0),
    };
    public static Material Look(string slot, bool enemy)
    {
        var l = Looks.First(x => x.slot == slot);
        return Mat((enemy ? "Enemy_" : "Player_") + slot, enemy ? l.enemy : l.player, l.smooth, l.metal, slot != "Eyes" ? null : enemy ? new Color(4.2f, .7f, .15f) : new Color(.5f, 1.6f, 3f));
    }

    /// The model: bones, avatar, Animator and meshes; stands in the scene until the caller has saved it.
    public static GameObject Build(bool enemy)
    {
        var body = new GameObject("Body"); var all = new Dictionary<string, Transform>();
        foreach (var (bone, place) in Bones) { var b = new GameObject(bone).transform; b.SetParent(ParentOf(bone) is { } p ? all[p] : body.transform, false); b.position = place; all[bone] = b; }
        var animator = body.AddComponent<Animator>(); animator.avatar = AssetDatabase.LoadAssetAtPath<Avatar>(ModelPath); animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        var sword = new GameObject("Sword").transform; sword.SetParent(all["RightHand"], false); sword.localPosition = new Vector3(.065f, 0, 0); all["Sword"] = sword;
        foreach (var (n, z) in new[] { ("BladeStart", .16f), ("BladeEnd", 1f) }) { var e = new GameObject(n).transform; e.SetParent(sword, false); e.localPosition = new Vector3(0, 0, z); }
        foreach (var mesh in AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Mesh>().OrderBy(m => m.name))
        {
            var (bone, slot) = (mesh.name.Split('_')[0], mesh.name.Split('_')[1]);
            var part = new GameObject(slot); part.transform.SetParent(all[bone], false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh; part.AddComponent<MeshRenderer>().sharedMaterial = Look(slot, enemy);
        }
        return body;
    }

    public static string Make()
    {
        AssetDatabase.Refresh();
        // The avatar: how these bones make a Humanoid.
        var body = new GameObject("Body"); var all = new Dictionary<string, Transform> { ["Body"] = body.transform };
        foreach (var (bone, place) in Bones) { var b = new GameObject(bone).transform; b.SetParent(all[ParentOf(bone) ?? "Body"], false); b.position = place; all[bone] = b; }
        var avatar = AvatarBuilder.BuildHumanAvatar(body, new HumanDescription
        {
            human = Bones.Keys.Select(b => new HumanBone { boneName = b, humanName = b, limit = new HumanLimit { useDefaultValues = true } }).ToArray(),
            skeleton = all.Values.Select(t => new SkeletonBone { name = t.name, position = t.localPosition, rotation = t.localRotation, scale = Vector3.one }).ToArray(),
            upperArmTwist = .5f, lowerArmTwist = .5f, upperLegTwist = .5f, lowerLegTwist = .5f, armStretch = .05f, legStretch = .05f,
        });
        UnityEngine.Object.DestroyImmediate(body); AssetDatabase.DeleteAsset(ModelPath); AssetDatabase.CreateAsset(avatar, ModelPath);
        // The avatar is the main asset of the file, the meshes lie in it.
        int count = 0, verts = 0;
        foreach (var group in Parts().GroupBy(p => p.bone + "_" + p.mat))
        {
            var mesh = new Mesh { name = group.Key };
            mesh.CombineMeshes(group.Select(p => new CombineInstance { mesh = p.mesh, transform = p.at }).ToArray()); mesh.RecalculateBounds(); MeshUtility.SetMeshCompression(mesh, ModelImporterMeshCompression.Low); mesh.UploadMeshData(false);
            AssetDatabase.AddObjectToAsset(mesh, ModelPath); count++; verts += mesh.vertexCount;
        }
        AssetDatabase.SaveAssets();
        return $"{count} meshes, {verts} vertices, avatar human {avatar.isHuman} valid {avatar.isValid}";
    }
}

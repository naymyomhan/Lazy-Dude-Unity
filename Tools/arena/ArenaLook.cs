// Contact sheets of the clips, to judge the poses: ArenaLook.Sheet1 .. Sheet4 write PNGs to _Output/arena.
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ArenaLook
{
    public static string Sheet1() => Sheet("1", 1.2f, "Idle", "Walk_F", "Walk_B", "Walk_L", "Run_F");
    public static string Sheet2() => Sheet("2", 1.5f, "Slash_1", "Slash_2", "Slash_3", "Dodge");
    public static string Sheet3() => Sheet("3", 1.3f, "Drink", "GetUp_Back", "GetUp_Front", "SitDown");
    public static string Sheet4() => Sheet("4", 1.3f, "Stab", "Stabbed", "Walk_R", "Sit");

    static string Sheet(string name, float zoom, params string[] clips)
    {
        const int cols = 9, w = 210, h = 230;
        var scene = EditorSceneManager.NewPreviewScene(); var tex = new Texture2D(w * cols, h * clips.Length, TextureFormat.RGB24, false);
        try
        {
            var body = ArenaModel.Build(false); SceneManager.MoveGameObjectToScene(body, scene);
            var cam = new GameObject("cam").AddComponent<Camera>(); SceneManager.MoveGameObjectToScene(cam.gameObject, scene); cam.scene = scene; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.35f, .37f, .4f); cam.fieldOfView = 20;
            foreach (var (e, i) in new[] { (new Vector3(45, -40, 0), 1.6f), (new Vector3(20, 150, 0), .7f) }) { var l = new GameObject("l").AddComponent<Light>(); SceneManager.MoveGameObjectToScene(l.gameObject, scene); l.type = LightType.Directional; l.intensity = i; l.transform.eulerAngles = e; }
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane); SceneManager.MoveGameObjectToScene(floor, scene); floor.GetComponent<MeshRenderer>().sharedMaterial = ArenaModel.Look("Leather", false);
            var rt = new RenderTexture(w, h, 24); cam.targetTexture = rt;
            for (int r = 0; r < clips.Length; r++)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>($"{ArenaModel.Art}/Clips/{clips[r]}.anim");
                for (int c = 0; c < cols; c++)
                {
                    clip.SampleAnimation(body, clip.length * c / (cols - 1));
                    cam.transform.position = new Vector3(4.6f, 2.0f, 4.6f) * zoom; cam.transform.LookAt(new Vector3(0, .9f, .1f)); cam.Render();
                    RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, w, h), c * w, (clips.Length - 1 - r) * h); RenderTexture.active = null;
                }
            }
            tex.Apply(); Directory.CreateDirectory("_Output/arena"); File.WriteAllBytes($"_Output/arena/sheet{name}.png", tex.EncodeToPNG()); cam.targetTexture = null; UnityEngine.Object.DestroyImmediate(rt);
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
        return string.Join(", ", clips);
    }
}

/// Photos of the open scene without Play Mode.
public static class ArenaPhoto
{
    public static string Views()
    {
        Directory.CreateDirectory("_Output/arena"); var cam = Camera.main; Vector3 p = cam.transform.position; Quaternion q = cam.transform.rotation; var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        foreach (var ps in UnityEngine.Object.FindObjectsByType<ParticleSystem>()) ps.Simulate(3, true, true);
        int i = 0; foreach (var (at, to) in new[] { (new Vector3(1.2f, 2.4f, -12f), new Vector3(0, 1.4f, 0)), (new Vector3(-9, 2.2f, -5), new Vector3(3, 1.2f, 6)), (new Vector3(9.5f, 1.8f, 6.5f), new Vector3(-4, 1.2f, 0)), (new Vector3(3.2f, 1.7f, -9.6f), new Vector3(0, .8f, -6.6f)) })
        {
            cam.transform.position = at; cam.transform.LookAt(to); cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply(); File.WriteAllBytes($"_Output/arena/view{++i}.png", tex.EncodeToPNG());
        }
        RenderTexture.active = null; cam.targetTexture = null; cam.transform.SetPositionAndRotation(p, q); return "ok";
    }
}

using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace LazyDude.Gameplay
{
    /// <summary>Shows one <see cref="AreaWave"/> with an <see cref="AreaLook"/>. Every size comes from the wave. The objects are kept and used again.</summary>
    [AddComponentMenu(""), DisallowMultipleComponent, NoAutoStaticsCleanup]
    class AreaView : MonoBehaviour
    {
        public const string MarkShader = "LazyDude/Area Mark";
        const int MostSpikes = 200, MostDust = 300, Slices = 48;
        const float MarkComes = 0.1f, MarkGoes = 0.15f;

        static readonly int Place = Shader.PropertyToID("_Place"), Shape = Shader.PropertyToID("_Shape"), Seen = Shader.PropertyToID("_Seen"), Filled = Shader.PropertyToID("_Filled"), Alpha = Shader.PropertyToID("_Alpha");
        static readonly Dictionary<AreaLook, Stack<AreaView>> resting = new Dictionary<AreaLook, Stack<AreaView>>();
        static readonly Matrix4x4[] drawn = new Matrix4x4[MostSpikes];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ForgetAll() => resting.Clear();

        struct Spike { public Vector3 place; public Quaternion turn; public float size, comes; public int mesh; }

        readonly Spike[] spikes = new Spike[MostSpikes];
        readonly Vector3[] corners = new Vector3[(Slices + 1) * 3];
        MaterialPropertyBlock values;
        AreaLook look;
        AreaWave wave;
        MeshRenderer mark, leftover, front;
        Mesh frontMesh;
        ParticleSystem dust;
        Light lamp;
        int spikeCount;
        float shown, reached, dustOwed, sinceEnd, fade;
        bool struck;

        public static AreaView Take(AreaLook look)
        {
            if (resting.TryGetValue(look, out var rest)) while (rest.TryPop(out var used)) if (used) return used;
            var view = new GameObject("Area " + look.name).AddComponent<AreaView>();
            (view.look, view.values) = (look, new MaterialPropertyBlock());
            return view;
        }

        public void Begin(AreaWave of)
        {
            wave = of;
            (shown, reached, dustOwed, sinceEnd, fade, struck, spikeCount) = (0f, of.Asset.Near, 0f, 0f, 1f, false, 0);
            gameObject.SetActive(true);
            if (mark) mark.enabled = false;
            if (leftover) leftover.enabled = false;
            if (front) front.enabled = false;
            if (lamp) lamp.enabled = false;
            transform.SetPositionAndRotation(of.transform.position, of.transform.rotation);
            look.startSound.Play(transform.position);
        }

        public void Rest()
        {
            if (!gameObject.activeSelf) return;
            wave = null;
            if (dust) dust.Clear();
            gameObject.SetActive(false);
            if (!resting.TryGetValue(look, out var rest)) resting.Add(look, rest = new Stack<AreaView>());
            rest.Push(this);
        }

        void OnDestroy() { if (frontMesh) { if (Application.isPlaying) Destroy(frontMesh); else DestroyImmediate(frontMesh); } }

        /// <summary>It does not strike after all.</summary>
        /// <returns>False when nothing is seen any more.</returns>
        public bool FadeAway(float dt)
        {
            fade -= dt / MarkGoes;
            ShowMark(wave.Age);
            return fade > 0f && mark && mark.enabled;
        }

        /// <returns>False when nothing is seen any more and the wave is over.</returns>
        public bool Show(float dt)
        {
            var asset = wave.Asset;
            float age = wave.Age, far = asset.Far(wave.Number), now = wave.Front, ends = asset.GrowsFor(wave.Number) + asset.lasts;
            shown += dt;
            if (age < 0f) transform.SetPositionAndRotation(wave.transform.position, wave.transform.rotation);
            else if (!struck) Struck(far);

            bool seen = ShowMark(age);
            if (age < 0f) return true;
            seen |= ShowWave(age, now, age < asset.GrowsFor(wave.Number));
            seen |= ThrowDust(now, asset);
            seen |= DrawSpikes(age);
            seen |= ShowLeftover(age - ends, now);
            seen |= ShowLight(age);
            return seen || wave.Strikes;
        }

        void Struck(float far)
        {
            struck = true;
            transform.SetPositionAndRotation(wave.transform.position, wave.transform.rotation);
            look.strikeSound.Play(transform.position);
            OneShot.Play(look.burst, transform.position, transform.rotation);
            if (look.shakes > 0f)
                foreach (var shake in CameraShake.All) shake.Shake(look.shakes / (1f + Mathf.Max(0f, Vector3.Distance(shake.transform.position, transform.position) - far) / 10f), look.shakesFor);
            if (look.HasSpikes) Grow(far);
        }

        #region On the ground
        bool ShowMark(float age)
        {
            var asset = wave.Asset;
            float ends = asset.GrowsFor(wave.Number) + asset.lasts;
            // One that lasts is marked as long as it is dangerous; of one that grows the part is marked that is still to be struck.
            float alpha = Mathf.Clamp01(shown / MarkComes) * fade * (age < ends ? 1f : 1f - (age - ends) / MarkGoes);
            bool grows = asset.grows > 0f && asset.lasts <= 0f;
            // Without a warning there is nothing to mark.
            if (!look.mark || asset.warns <= 0f || alpha <= 0f || grows && age >= ends) { if (mark) mark.enabled = false; return false; }
            float filled = !look.markFills ? 0f : age >= 0f ? 1f : 1f + age / asset.warns;
            Lay(ref mark, look.mark, "Mark", grows && age >= 0f ? wave.Front : 0f, asset.Far(wave.Number), filled, alpha);
            return true;
        }

        bool ShowLeftover(float since, float now)
        {
            float alpha = since <= look.leftoverStays ? 1f : 1f - (since - look.leftoverStays) / look.leftoverFades;
            if (!look.leftover || alpha <= 0f) { if (leftover) leftover.enabled = false; return false; }
            Lay(ref leftover, look.leftover, "Left Behind", 0f, now, 1f, alpha);
            return true;
        }

        // A box over the ground: the shader finds out for every point of what is seen inside of it whether it is in the area, so it lies on stairs and slopes.
        void Lay(ref MeshRenderer part, Material material, string partName, float from, float to, float filled, float alpha)
        {
            if (!part) part = Part(partName, Resources.GetBuiltinResource<Mesh>("Cube.fbx"));
            part.sharedMaterial = material;
            part.enabled = true;
            var asset = wave.Asset;
            float far = asset.Far(wave.Number), tall = (asset.followsGround ? GroundLine.Deep : 0.3f) * 2f;
            bool strip = asset.shape == AreaShape.Strip;
            part.transform.localPosition = strip ? new Vector3(0f, 0f, far * 0.5f) : Vector3.zero;
            part.transform.localScale = strip ? new Vector3(asset.width, tall, far) : new Vector3(far * 2f, tall, far * 2f);
            float yaw = transform.eulerAngles.y * Mathf.Deg2Rad;
            Vector3 place = transform.position;
            values.Clear();
            values.SetVector(Place, new Vector4(place.x, place.z, Mathf.Sin(yaw), Mathf.Cos(yaw)));
            values.SetVector(Shape, new Vector4(asset.Near, far, strip ? asset.width * 0.5f : 0f, asset.angle * 0.5f * Mathf.Deg2Rad));
            values.SetVector(Seen, new Vector4(from, to));
            values.SetFloat(Filled, Mathf.Lerp(asset.Near, far, filled));
            values.SetFloat(Alpha, alpha);
            part.SetPropertyBlock(values);
        }

        MeshRenderer Part(string partName, Mesh mesh)
        {
            var part = new GameObject(partName, typeof(MeshFilter), typeof(MeshRenderer)).GetComponent<MeshRenderer>();
            part.transform.SetParent(transform, false);
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            (part.shadowCastingMode, part.receiveShadows) = (UnityEngine.Rendering.ShadowCastingMode.Off, false);
            return part;
        }
        #endregion

        #region Wave
        // Cut across, it is a wedge: its tip runs ahead and is where it strikes first, its back is as high as what strikes.
        bool ShowWave(float age, float now, bool grows)
        {
            if (!look.wave || !grows) { if (front) front.enabled = false; return false; }
            if (!front) front = Part("Wave", frontMesh = Wedge());
            front.sharedMaterial = look.wave;
            front.enabled = true;
            var asset = wave.Asset;
            float back = Mathf.Max(asset.Near, now - asset.thick), middle = (asset.low + asset.high) * 0.5f;
            for (int i = 0; i <= Slices; i++)
            {
                float across = (float)i / Slices;
                Vector2 tip = asset.Inside(1f, across, now, now), rear = asset.Inside(1f, across, back, back);
                float tipGround = wave.Ground.At(tip), rearGround = wave.Ground.At(rear);
                corners[i * 3] = new Vector3(rear.x, rearGround + asset.low, rear.y);
                corners[i * 3 + 1] = new Vector3(tip.x, tipGround + middle, tip.y);
                corners[i * 3 + 2] = new Vector3(rear.x, rearGround + asset.high, rear.y);
            }
            frontMesh.SetVertices(corners);
            frontMesh.RecalculateBounds();
            values.Clear();
            // It comes and goes softly, but the edge is where it is.
            values.SetFloat(Alpha, Mathf.Clamp01(age / 0.05f) * Mathf.Clamp01((asset.GrowsFor(wave.Number) - age) / 0.08f + 0.25f));
            front.SetPropertyBlock(values);
            return true;
        }

        static Mesh Wedge()
        {
            var mesh = new Mesh { name = "Area Wave" };
            mesh.MarkDynamic();
            var places = new Vector2[(Slices + 1) * 3];
            var triangles = new int[Slices * 12];
            for (int i = 0; i <= Slices; i++)
                for (int k = 0; k < 3; k++) places[i * 3 + k] = new Vector2((float)i / Slices, k == 1 ? 1f : 0f);   // 1 is the tip
            for (int i = 0, t = 0; i < Slices; i++)
                for (int k = 0; k < 2; k++)
                {
                    int a = i * 3 + k;
                    foreach (int corner in new[] { a, a + 1, a + 3, a + 3, a + 1, a + 4 }) triangles[t++] = corner;
                }
            mesh.SetVertices(new Vector3[places.Length]);
            mesh.SetUVs(0, places);
            var white = new Color32[places.Length];
            System.Array.Fill(white, new Color32(255, 255, 255, 255));
            mesh.SetColors(white);
            mesh.SetTriangles(triangles, 0);
            return mesh;
        }
        #endregion

        #region Dust, light
        bool ThrowDust(float now, AreaAsset asset)
        {
            if (!look.dust) return false;
            if (!dust)
            {
                dust = Instantiate(look.dust, transform);
                var all = dust.main;
                (all.simulationSpace, all.loop, all.playOnAwake, all.stopAction) = (ParticleSystemSimulationSpace.World, true, false, ParticleSystemStopAction.None);
                var emission = dust.emission;
                emission.enabled = false;
            }
            if (!dust.isPlaying) dust.Play();
            float from = reached;
            if (now > from || from == asset.Near && dustOwed == 0f && wave.Strikes)
            {
                dustOwed += asset.Size(from, now) * look.dustPerSquareMetre;
                reached = now;
                var speed = dust.main.startSpeed;
                float above = asset.followsGround ? 0.05f : (asset.low + asset.high) * 0.5f;
                for (int left = Mathf.Min(MostDust, (int)dustOwed); left > 0; left--)
                {
                    dustOwed -= 1f;
                    Vector2 at = asset.Inside(Random.value, Random.value, from, now);
                    var spray = (Vector3.up + Random.insideUnitSphere * 0.7f).normalized;
                    dust.Emit(new ParticleSystem.EmitParams { position = transform.TransformPoint(new Vector3(at.x, wave.Ground.At(at) + above, at.y)), velocity = spray * speed.Evaluate(0f, Random.value) }, 1);
                }
                dustOwed = Mathf.Min(dustOwed, 1f);
            }
            return dust.particleCount > 0;
        }

        bool ShowLight(float age)
        {
            float bright = look.lightIntensity * (1f - age / look.lightFades);
            if (bright <= 0f) { if (lamp) lamp.enabled = false; return false; }
            if (!lamp)
            {
                lamp = new GameObject("Light").AddComponent<Light>();
                lamp.transform.SetParent(transform, false);
                lamp.transform.localPosition = Vector3.up;
                lamp.type = LightType.Point;
            }
            (lamp.enabled, lamp.color, lamp.intensity, lamp.range) = (true, look.light, bright, wave.Asset.Far(wave.Number) + 3f);
            return true;
        }
        #endregion

        #region Spikes
        void Grow(float far)
        {
            var asset = wave.Asset;
            spikeCount = Mathf.Clamp(Mathf.RoundToInt(asset.Size(asset.Near, far) * look.spikesPerSquareMetre), 1, MostSpikes);
            float first = Random.value, second = Random.value;
            for (int i = 0; i < spikeCount; i++)
            {
                int mesh = Random.Range(0, look.spikes.Length);
                float size = look.spikeHeight.Random();
                // What stands at the edge stays inside of it.
                float foot = look.spikes[mesh] ? look.spikes[mesh].bounds.extents.x * size : 0f, to = Mathf.Max(asset.Near, far - foot);
                // Evenly spread without looking like a grid: each one goes to where the others left the most room.
                float along = (first + i * 0.6180340f) % 1f, across = (second + i * 0.7548777f) % 1f;
                Vector2 at = asset.Inside(along, across, look.spikesAtEdge ? Mathf.Max(asset.Near, to - foot * 2f) : asset.Near, to);
                float height = GroundLine.Height(transform, at, asset.world, out var normal), away = asset.shape == AreaShape.Strip ? at.y : at.magnitude;
                Vector3 outward = transform.rotation * (asset.shape == AreaShape.Strip ? new Vector3(at.x, 0f, asset.width * 0.5f).normalized : new Vector3(at.x, 0f, at.y).normalized);
                var lean = Quaternion.AngleAxis(look.spikesLean * Random.Range(0.3f, 1f), Vector3.Cross(Vector3.up, outward));
                spikes[i] = new Spike
                {
                    place = transform.TransformPoint(new Vector3(at.x, height - size * 0.04f, at.y)),
                    turn = Quaternion.FromToRotation(Vector3.up, normal) * lean * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f),
                    size = size, mesh = mesh, comes = asset.grows > 0f ? (away - asset.Near) / asset.grows : 0f,
                };
            }
        }

        bool DrawSpikes(float age)
        {
            if (spikeCount == 0) return false;
            var asset = wave.Asset;
            float far = asset.Far(wave.Number);
            var ground = new RenderParams(look.spikeMaterial)
            {
                shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On, receiveShadows = true, layer = gameObject.layer,
                worldBounds = new Bounds(transform.position, new Vector3(far, GroundLine.Deep + look.spikeHeight.max, far) * 2f),
            };
            bool any = false;
            for (int mesh = 0; mesh < look.spikes.Length; mesh++)
            {
                int count = 0;
                for (int i = 0; i < spikeCount; i++)
                {
                    ref var spike = ref spikes[i];
                    float since = age - spike.comes, sinks = look.spikesRise + look.spikesStay;
                    any |= since < sinks + look.spikesSink;
                    if (spike.mesh != mesh || since <= 0f || since >= sinks + look.spikesSink) continue;
                    float share = since < sinks ? Mathf.Clamp01(since / look.spikesRise) : 1f - (since - sinks) / look.spikesSink;
                    // Out fast and then slower; back the same way.
                    share = 1f - (1f - share) * (1f - share);
                    drawn[count++] = Matrix4x4.TRS(spike.place, spike.turn, new Vector3(Mathf.Lerp(0.5f, 1f, share), share, Mathf.Lerp(0.5f, 1f, share)) * spike.size);
                }
                if (count > 0 && look.spikes[mesh]) Graphics.RenderMeshInstanced(ground, look.spikes[mesh], 0, drawn, count);
            }
            return any;
        }
        #endregion
    }
}

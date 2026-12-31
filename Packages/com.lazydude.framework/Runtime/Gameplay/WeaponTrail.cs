using UnityEngine;

namespace LazyDude.Gameplay
{
    /// <summary>
    /// Draws the way that a blade really goes, as a band between its guard and its tip. Between two frames the band is bent, so a fast
    /// swing is round at any frame rate. Put it on the weapon, give it the ends of the blade, and tell it when the blade can hit.
    /// </summary>
    [AddComponentMenu("LazyDude/Weapon Trail"), DisallowMultipleComponent, DefaultExecutionOrder(60)]
    public class WeaponTrail : MonoBehaviour
    {
        const int Samples = 256, Between = 4;

        struct Sample { public Vector3 guard, tip; public float time; public bool seen; }

        readonly Sample[] samples = new Sample[Samples];
        Vector3[] corners;
        Vector2[] places;
        Color[] colors;
        Transform guard, tip;
        TrailLook look;
        MeshRenderer band;
        Mesh mesh;
        ParticleSystem particles;
        int newest = -1, count;
        float now, owed;
        bool open;

        /// <summary>The blade draws its way now.</summary>
        public bool IsOpen => open;
        /// <summary>Something of it is seen.</summary>
        public bool IsSeen => band && band.enabled;

        /// <summary>Finds the one of a weapon, or gives it one.</summary>
        /// <param name="guard">The lower end of the blade.</param>
        /// <param name="tip">Its upper end.</param>
        public static WeaponTrail Of(GameObject weapon, Transform guard, Transform tip)
        {
            if (!weapon.TryGetComponent(out WeaponTrail trail)) trail = weapon.AddComponent<WeaponTrail>();
            (trail.guard, trail.tip) = (guard, tip);
            return trail;
        }

        /// <summary>From now on the way is seen, and the last moment before it too.</summary>
        public void Open(TrailLook with)
        {
            if (!with) return;
            if (look != with) { look = with; if (particles) Drop(particles.gameObject); particles = null; }
            open = true;
            for (int i = 0; i < count; i++)
            {
                ref var sample = ref samples[Index(i)];
                if (now - sample.time > look.early) break;
                sample.seen = true;
            }
        }

        /// <summary>What was drawn fades, nothing is added.</summary>
        public void Close() => open = false;

        // The newest one is 0.
        int Index(int age) => (newest - age + Samples) % Samples;

        void OnDisable()
        {
            (open, count) = (false, 0);
            if (band) band.enabled = false;
        }

        void OnDestroy()
        {
            if (mesh) Drop(mesh);
            if (band) Drop(band.gameObject);
        }

        static void Drop(Object thing) { if (Application.isPlaying) Destroy(thing); else DestroyImmediate(thing); }

        // After the pose of the frame is finished.
        void LateUpdate() => Tick(Time.deltaTime);

        internal void Tick(float dt)
        {
            if (!guard || !tip || dt <= 0f) return;
            now += dt;
            float moved = count > 0 ? Vector3.Distance(samples[newest].tip, tip.position) : 0f;
            newest = (newest + 1) % Samples;
            samples[newest] = new Sample { guard = guard.position, tip = tip.position, time = now, seen = open };
            count = Mathf.Min(count + 1, Samples);
            if (open) Shed(moved);
            Draw();
        }

        void Shed(float moved)
        {
            if (!look.particles) return;
            if (!particles)
            {
                particles = Instantiate(look.particles, transform);
                var main = particles.main;
                (main.simulationSpace, main.loop, main.stopAction) = (ParticleSystemSimulationSpace.World, true, ParticleSystemStopAction.None);
                var emission = particles.emission;
                emission.enabled = false;
                particles.Play();
            }
            owed += moved * look.particlesPerMetre;
            Vector3 before = count > 1 ? samples[Index(1)].tip : tip.position;
            for (; owed >= 1f; owed--) particles.Emit(new ParticleSystem.EmitParams { position = Vector3.Lerp(before, tip.position, Random.value) }, 1);
        }

        void Draw()
        {
            int used = 0;
            if (look) while (used < count && now - samples[Index(used)].time <= look.seconds) used++;
            bool any = false;
            for (int i = 0; i < used && !any; i++) any = samples[Index(i)].seen;
            if (!any || used < 2) { if (band) band.enabled = false; return; }

            if (!band) Make();
            band.sharedMaterial = look.material;
            band.enabled = true;
            int last = (used - 1) * Between, most = corners.Length / 2 - 1;
            for (int i = 0; i <= last; i++)
            {
                int step = Mathf.Min(i / Between, used - 2);
                float t = (float)i / Between - step;
                Sample a = samples[Index(Mathf.Max(0, step - 1))], b = samples[Index(step)], c = samples[Index(step + 1)], d = samples[Index(Mathf.Min(used - 1, step + 2))];
                Vector3 low = Bend(a.guard, b.guard, c.guard, d.guard, t), up = Bend(a.tip, b.tip, c.tip, d.tip, t);
                float age = (now - Mathf.Lerp(b.time, c.time, t)) / look.seconds;
                var color = look.color.Evaluate(age);
                color.a *= (1f - age) * Mathf.Lerp(b.seen ? 1f : 0f, c.seen ? 1f : 0f, t);
                Put(i, Vector3.LerpUnclamped(low, up, look.blade.min), Vector3.LerpUnclamped(low, up, look.blade.max), age, color);
            }
            // The rest of the band has no width.
            for (int i = last + 1; i <= most; i++) Put(i, corners[last * 2], corners[last * 2], 1f, Color.clear);
            mesh.SetVertices(corners);
            mesh.SetUVs(0, places);
            mesh.SetColors(colors);
            mesh.RecalculateBounds();
        }

        void Put(int i, Vector3 low, Vector3 up, float age, Color color)
        {
            (corners[i * 2], corners[i * 2 + 1]) = (low, up);
            (places[i * 2], places[i * 2 + 1]) = (new Vector2(age, 0f), new Vector2(age, 1f));
            colors[i * 2] = colors[i * 2 + 1] = color;
        }

        // A curve through b and c that also knows where it came from and where it goes.
        static Vector3 Bend(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
            => 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t));

        void Make()
        {
            int most = (Samples - 1) * Between + 1;
            (corners, places, colors) = (new Vector3[most * 2], new Vector2[most * 2], new Color[most * 2]);
            var triangles = new int[(most - 1) * 6];
            for (int i = 0, t = 0; i < most - 1; i++)
                foreach (int corner in new[] { i * 2, i * 2 + 1, i * 2 + 2, i * 2 + 2, i * 2 + 1, i * 2 + 3 }) triangles[t++] = corner;
            mesh = new Mesh { name = "Weapon Trail" };
            mesh.MarkDynamic();
            mesh.SetVertices(corners);
            mesh.SetTriangles(triangles, 0);
            // It lies in the world, not on the weapon.
            band = new GameObject("Weapon Trail", typeof(MeshFilter), typeof(MeshRenderer)).GetComponent<MeshRenderer>();
            band.GetComponent<MeshFilter>().sharedMesh = mesh;
            (band.shadowCastingMode, band.receiveShadows) = (UnityEngine.Rendering.ShadowCastingMode.Off, false);
        }
    }
}

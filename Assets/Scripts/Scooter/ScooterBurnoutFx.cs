using System.Collections.Generic;
using ElectricRide.Core;
using UnityEngine;

namespace ElectricRide.Scooter
{
    /// <summary>
    /// What a burn leaves behind: a light veil of burnt-rubber smoke at the rear tyre and
    /// black marks on the road, both following ScooterController.BurnoutIntensity.
    /// </summary>
    [RequireComponent(typeof(ScooterController))]
    public sealed class ScooterBurnoutFx : MonoBehaviour
    {
        ScooterController s;
        ParticleSystem smoke;
        ParticleSystem.EmissionModule emission;
        int track;
        static int nextTrack;
        float patchTimer;

        void Start()
        {
            s = GetComponent<ScooterController>();
            track = ++nextTrack;
            smoke = CreateSmoke(transform);
            emission = smoke.emission;
        }

        void LateUpdate()
        {
            if (s == null || smoke == null) return;
            float k = s.BurnoutIntensity;
            var rear = s.Rear;
            bool on = k > 0.05f && rear != null && rear.grounded;
            emission.rateOverTime = on ? 10f + 46f * k : 0f;
            if (rear != null) smoke.transform.position = rear.contactPoint + Vector3.up * 0.06f - transform.forward * 0.08f;

            if (!on)
            {
                SkidMarks.EndTrack(track);
                return;
            }
            Vector3 p = rear.contactPoint + rear.contactNormal * 0.012f;
            float width = Mathf.Max(0.05f, s.spec.tireWidth);
            if (Mathf.Abs(s.ForwardSpeed) > 0.6f) SkidMarks.AddPoint(track, p, transform.right, width, k);
            else
            {
                // spinning on the spot: the patch under the tyre darkens
                SkidMarks.EndTrack(track);
                patchTimer -= Time.deltaTime;
                if (patchTimer <= 0f)
                {
                    patchTimer = 0.18f;
                    Vector3 jitter = transform.forward * Random.Range(-0.05f, 0.05f);
                    SkidMarks.AddPatch(p + jitter, transform.forward, width * 1.1f, 0.34f, 0.35f + 0.3f * k);
                }
            }
        }

        void OnDisable() => SkidMarks.EndTrack(track);

        /// <summary>
        /// For the screenshots (no physics running): the scooter caught in the middle of a burn,
        /// smoke at the rear tyre and a black mark from 'from' to the tyre.
        /// </summary>
        public static void Stage(ScooterController s, Vector3 from)
        {
            Vector3 rear = s.transform.position - s.transform.forward * s.spec.wheelbase * 0.5f;
            var ps = CreateSmoke(s.transform);
            ps.transform.position = rear + Vector3.up * 0.06f;
            var em = ps.emission;
            em.rateOverTime = 52f;
            ps.Simulate(1.5f, true, true);
            float width = Mathf.Max(0.05f, s.spec.tireWidth);
            for (int i = 0; i <= 40; i++)
                SkidMarks.AddPoint(-1, Vector3.Lerp(from, rear, i / 40f) + Vector3.up * 0.012f, s.transform.right, width, 1f);
            for (int i = 0; i < 6; i++) SkidMarks.AddPatch(rear + Vector3.up * 0.012f + s.transform.forward * (i * 0.02f), s.transform.forward, width * 1.1f, 0.34f, 0.9f);
            SkidMarks.EndTrack(-1);
            SkidMarks.Flush();
        }

        static ParticleSystem CreateSmoke(Transform parent)
        {
            var go = new GameObject("BurnSmoke");
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 1.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.5f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.86f, 0.86f, 0.86f, 0.38f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -0.05f;   // warm smoke drifts up a little
            main.maxParticles = 140;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.07f;
            var color = ps.colorOverLifetime;
            color.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.8f, 0.8f, 0.8f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.55f, 0.5f), new GradientAlphaKey(0f, 1f) });
            color.color = g;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.7f, 1f, 3.2f));
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = MaterialLibrary.Particle("burn_smoke", SmokeTexture());
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            ps.Play();
            return ps;
        }

        static Texture2D smokeTex;

        /// <summary>Soft round puff with a little irregularity.</summary>
        static Texture2D SmokeTexture()
        {
            if (smokeTex != null) return smokeTex;
            const int n = 64;
            smokeTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "SmokePuff", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float wobble = 0.12f * Mathf.Sin(Mathf.Atan2(dy, dx) * 5f + 1.3f) * r;
                    float a = Mathf.Clamp01(1f - (r + wobble));
                    a = a * a * (3f - 2f * a);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            smokeTex.SetPixels32(px);
            smokeTex.Apply();
            return smokeTex;
        }
    }

    /// <summary>
    /// Black rubber marks on the ground: one shared mesh of quads in a ring buffer (the oldest
    /// marks disappear first), strips that follow each tyre and patches for burns on the spot.
    /// </summary>
    public static class SkidMarks
    {
        const int MaxQuads = 600;
        static MeshFilter filter;
        static Mesh mesh;
        static Vector3[] verts;
        static Color32[] colors;
        static Vector3[] normals;
        static Vector2[] uvs;
        static int[] tris;
        static int next;
        static bool dirty;
        static readonly Dictionary<int, (Vector3 p, Vector3 l, Vector3 r)> last = new Dictionary<int, (Vector3, Vector3, Vector3)>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            filter = null;
            mesh = null;
            next = 0;
            dirty = false;
            QuadCount = 0;
            last.Clear();
        }

        public static int QuadCount { get; private set; }

        static void Ensure()
        {
            if (filter != null) return;
            var go = new GameObject("SkidMarks");
            filter = go.AddComponent<MeshFilter>();
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = MaterialLibrary.Glass("skid_marks", new Color(0.035f, 0.035f, 0.035f, 0.62f), 0.15f);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mesh = new Mesh { name = "SkidMarks" };
            mesh.MarkDynamic();
            verts = new Vector3[MaxQuads * 4];
            normals = new Vector3[MaxQuads * 4];
            colors = new Color32[MaxQuads * 4];
            uvs = new Vector2[MaxQuads * 4];
            tris = new int[MaxQuads * 6];
            for (int q = 0; q < MaxQuads; q++)
            {
                int v = q * 4;
                tris[q * 6] = v; tris[q * 6 + 1] = v + 1; tris[q * 6 + 2] = v + 2;
                tris[q * 6 + 3] = v; tris[q * 6 + 4] = v + 2; tris[q * 6 + 5] = v + 3;
                for (int k = 0; k < 4; k++) normals[v + k] = Vector3.up;
            }
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.colors32 = colors;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 4000f);
            filter.sharedMesh = mesh;
            go.AddComponent<SkidMarksUpdater>();
        }

        /// <summary>Continues the tyre's mark to p (side = the scooter's right).</summary>
        public static void AddPoint(int track, Vector3 p, Vector3 side, float width, float strength)
        {
            Ensure();
            Vector3 half = Vector3.ProjectOnPlane(side, Vector3.up).normalized * width * 0.5f;
            Vector3 l = p - half, r = p + half;
            if (last.TryGetValue(track, out var prev))
            {
                float d = (p - prev.p).magnitude;
                if (d < 0.06f) return;
                if (d < 1.5f) Quad(prev.l, prev.r, r, l, strength);
            }
            last[track] = (p, l, r);
        }

        public static void EndTrack(int track) => last.Remove(track);

        /// <summary>A dark rectangle under a tyre spinning on the spot.</summary>
        public static void AddPatch(Vector3 p, Vector3 forward, float width, float length, float strength)
        {
            Ensure();
            Vector3 f = Vector3.ProjectOnPlane(forward, Vector3.up).normalized * length * 0.5f;
            Vector3 s = Vector3.Cross(Vector3.up, f).normalized * width * 0.5f;
            Quad(p - f - s, p - f + s, p + f + s, p + f - s, strength);
        }

        static void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float strength)
        {
            int v = next * 4;
            verts[v] = a; verts[v + 1] = b; verts[v + 2] = c; verts[v + 3] = d;
            byte alpha = (byte)(Mathf.Clamp01(strength) * 255f);
            for (int k = 0; k < 4; k++) colors[v + k] = new Color32(255, 255, 255, alpha);
            uvs[v] = new Vector2(0f, 0f); uvs[v + 1] = new Vector2(1f, 0f); uvs[v + 2] = new Vector2(1f, 1f); uvs[v + 3] = new Vector2(0f, 1f);
            next = (next + 1) % MaxQuads;
            QuadCount = Mathf.Min(MaxQuads, QuadCount + 1);
            dirty = true;
        }

        /// <summary>Uploads the marks now (edit-mode tools).</summary>
        public static void Flush()
        {
            if (!dirty || mesh == null) return;
            dirty = false;
            mesh.vertices = verts;
            mesh.colors32 = colors;
            mesh.uv = uvs;
        }

        /// <summary>Uploads the changed mesh once per frame.</summary>
        sealed class SkidMarksUpdater : MonoBehaviour
        {
            void LateUpdate()
            {
                if (!dirty || mesh == null) return;
                dirty = false;
                mesh.vertices = verts;
                mesh.colors32 = colors;
                mesh.uv = uvs;
            }
        }
    }
}

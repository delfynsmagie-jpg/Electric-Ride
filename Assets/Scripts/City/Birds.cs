using System.Collections.Generic;
using ElectricRide.Core;
using UnityEngine;

namespace ElectricRide.City
{
    /// <summary>
    /// Small flocks of birds circling over the park and the woods, flapping and gliding,
    /// for a city that feels alive without any pedestrians (the people will be the players).
    /// </summary>
    public sealed class Birds : MonoBehaviour
    {
        sealed class Bird
        {
            public Transform root, wingL, wingR;
            public float phase, radius, height, speed, flap, offset;
        }

        readonly List<Bird> birds = new List<Bird>();
        Vector3 center;
        float time;

        public static Birds Create(Vector3 center, int count, int seed)
        {
            var go = new GameObject("Birds");
            var b = go.AddComponent<Birds>();
            b.center = center;
            var rng = new System.Random(seed);
            var mat = MaterialLibrary.Lit("bird", new Color(0.12f, 0.12f, 0.14f), 0.2f);
            var body = new MeshData();
            body.AddSphere(Vector3.zero, 0.07f, 6, 4, 0.8f, 0.7f, 2f);
            var wing = new MeshData();
            wing.AddBox(new Vector3(0.16f, 0f, 0f), new Vector3(0.32f, 0.01f, 0.1f), 1f);
            var bodyMesh = body.ToMesh("BirdBody");
            var wingMesh = wing.ToMesh("BirdWing");
            for (int i = 0; i < count; i++)
            {
                var bird = new Bird
                {
                    root = new GameObject("Bird").transform,
                    phase = (float)rng.NextDouble() * Mathf.PI * 2f,
                    radius = 18f + (float)rng.NextDouble() * 22f,
                    height = 14f + (float)rng.NextDouble() * 12f,
                    speed = 0.12f + (float)rng.NextDouble() * 0.08f,
                    flap = 7f + (float)rng.NextDouble() * 4f,
                    offset = (float)rng.NextDouble() * 10f
                };
                bird.root.SetParent(go.transform, false);
                AddMesh(bird.root, bodyMesh, mat);
                bird.wingL = new GameObject("WingL").transform;
                bird.wingL.SetParent(bird.root, false);
                AddMesh(bird.wingL, wingMesh, mat);
                bird.wingR = new GameObject("WingR").transform;
                bird.wingR.SetParent(bird.root, false);
                bird.wingR.localScale = new Vector3(-1f, 1f, 1f);
                AddMesh(bird.wingR, wingMesh, mat);
                b.birds.Add(bird);
            }
            return b;
        }

        static void AddMesh(Transform t, Mesh mesh, Material mat)
        {
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void Update()
        {
            time += Time.deltaTime;
            foreach (var b in birds)
            {
                float a = b.phase + time * b.speed;
                float wander = Mathf.Sin(time * 0.13f + b.offset) * 6f;
                var p = center + new Vector3(Mathf.Cos(a) * (b.radius + wander), b.height + Mathf.Sin(time * 0.4f + b.offset) * 2f,
                    Mathf.Sin(a) * (b.radius + wander) * 0.8f);
                var dir = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a) * 0.8f);
                b.root.position = p;
                b.root.rotation = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(0f, 0f, -12f);
                // flap in bursts, glide in between
                float burst = Mathf.Sin(time * 0.6f + b.offset) > -0.2f ? 1f : 0.15f;
                float w = Mathf.Sin(time * b.flap + b.offset) * 38f * burst + 8f;
                b.wingL.localRotation = Quaternion.Euler(0f, 0f, w);
                b.wingR.localRotation = Quaternion.Euler(0f, 0f, -w);
            }
        }
    }
}

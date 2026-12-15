using System.Collections.Generic;
using ElectricRide.Scooter;
using NUnit.Framework;
using UnityEngine;

namespace ElectricRide.Tests
{
    /// <summary>The detailed Blender models: present for every scooter, readable and matching the physics.</summary>
    public class ScooterModelTests
    {
        static IEnumerable<ScooterSpec> Specs() => ScooterCatalog.CreateDefaults();

        [Test]
        public void EveryCatalogScooter_HasADetailedModel_WithAllMovingParts()
        {
            foreach (var s in Specs())
            {
                var a = ScooterMeshAsset.Load(s.id);
                Assert.IsNotNull(a, "model file for " + s.id);
                foreach (var part in new[] { "body", "steer", "fork_lower", "front_static", "front_wheel", "rear_static", "rear_wheel", "kickstand" })
                {
                    int lods = 0;
                    foreach (var p in a.PartsNamed(part)) lods |= 1 << p.lod;
                    Assert.AreEqual(3, lods, s.id + ": " + part + " needs LOD0 and LOD1");
                }
                Assert.AreEqual(s.HasRearSuspension, a.Has("rear_arm"), s.id + " swing arm");
                Assert.AreEqual(s.HasRearSuspension, a.Has("rear_shock"), s.id + " rear shock");
                Assert.IsTrue(a.TryGetVector("kickstand", out _), s.id + " kickstand pivot");
                Assert.IsTrue(a.TryGetVector("headlight", out _), s.id + " headlight position");
            }
        }

        [Test]
        public void Wheels_MatchThePhysicsRadius()
        {
            foreach (var s in Specs())
            {
                var a = ScooterMeshAsset.Load(s.id);
                foreach (var name in new[] { "front_wheel", "rear_wheel" })
                    foreach (var p in a.PartsNamed(name))
                    {
                        if (p.lod != 0) continue;
                        var b = p.mesh.bounds;
                        // the tyre is centred on the axle (part origin) with the radius of the spec
                        Assert.AreEqual(s.wheelRadius, b.extents.y, 0.004f, s.id + " " + name + " radius");
                        Assert.AreEqual(s.wheelRadius, b.extents.z, 0.004f, s.id + " " + name + " radius");
                        Assert.AreEqual(0f, b.center.y, 0.004f, s.id + " " + name + " centred");
                    }
            }
        }

        [Test]
        public void Handlebar_AndDeck_MatchThePhysics()
        {
            float cos = Mathf.Cos(ScooterFactory.RakeDegrees * Mathf.Deg2Rad);
            foreach (var s in Specs())
            {
                var a = ScooterMeshAsset.Load(s.id);
                foreach (var p in a.PartsNamed("steer"))
                {
                    if (p.lod != 0) continue;
                    // the steering part is in the raked frame: Y runs up the steering axis
                    float barAlongAxis = (s.handlebarHeight - s.wheelRadius) / cos;
                    Assert.That(p.mesh.bounds.max.y, Is.InRange(barAlongAxis - 0.02f, barAlongAxis + 0.12f), s.id + " handlebar height");
                    Assert.AreEqual(s.handlebarWidth * 0.5f, p.mesh.bounds.max.x, 0.035f, s.id + " handlebar width");
                }
                foreach (var p in a.PartsNamed("body"))
                {
                    if (p.lod != 0) continue;
                    Assert.Greater(p.mesh.bounds.min.y, 0.005f, s.id + " nothing under the deck touches the ground");
                    Assert.GreaterOrEqual(p.mesh.bounds.max.y, s.deckHeight, s.id + " deck height");
                }
            }
        }

        [Test]
        public void Triangles_FaceOutwards_AndBudgetsFitMobile()
        {
            foreach (var s in Specs())
            {
                var a = ScooterMeshAsset.Load(s.id);
                int tris0 = 0, tris1 = 0;
                // what is on screen at once: the fixed parts plus, for each Custom Lab slot,
                // its heaviest option (only one option of a slot is shown)
                var heaviest = new System.Collections.Generic.Dictionary<string, int>();
                foreach (var p in a.parts)
                {
                    if (!ScooterParts.ParseVariant(p.name, out var slot, out _)) continue;
                    int t = 0;
                    for (int sub = 0; sub < p.mesh.subMeshCount; sub++) t += p.mesh.GetTriangles(sub).Length / 3;
                    string key = slot + "_" + p.lod + (p.name.StartsWith("rear_") ? "_rear" : "");
                    heaviest.TryGetValue(key, out int prevMax);
                    heaviest[key] = Mathf.Max(prevMax, t);
                }
                foreach (var kv in heaviest)
                {
                    if (kv.Key.Contains("_0")) tris0 += kv.Value; else tris1 += kv.Value;
                }
                foreach (var p in a.parts)
                {
                    var v = p.mesh.vertices;
                    var n = p.mesh.normals;
                    int agree = 0, total = 0;
                    for (int sub = 0; sub < p.mesh.subMeshCount; sub++)
                    {
                        var t = p.mesh.GetTriangles(sub);
                        for (int i = 0; i < t.Length; i += 3)
                        {
                            Vector3 face = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                            if (face.sqrMagnitude < 1e-14f) continue;
                            total++;
                            if (Vector3.Dot(face, n[t[i]] + n[t[i + 1]] + n[t[i + 2]]) > 0f) agree++;
                        }
                        if (ScooterParts.ParseVariant(p.name, out _, out _)) continue;
                        if (p.lod == 0) tris0 += t.Length / 3; else tris1 += t.Length / 3;
                    }
                    Assert.Greater(agree, total * 0.97f, s.id + " " + p.name + " winding matches the normals");
                }
                Debug.Log($"[Test] {s.id}: at most {tris0} triangles close up, {tris1} far away");
                Assert.Less(tris0, 70000, s.id + " close-up triangle budget");
                Assert.Less(tris1, 22000, s.id + " distant triangle budget");
            }
        }
    }
}

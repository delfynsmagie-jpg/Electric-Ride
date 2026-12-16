using System.Linq;
using ElectricRide.Dynamics;
using ElectricRide.Scooter;
using NUnit.Framework;
using UnityEngine;

namespace ElectricRide.Tests
{
    /// <summary>The LED strips on the stem: only on the big models, switched on and off, kept in the save.</summary>
    public class StemLedTests
    {
        [Test]
        public void OnlyTheBigModels_HaveStemLedStrips_InTheirModel()
        {
            foreach (var s in ScooterCatalog.CreateDefaults())
            {
                var a = ScooterMeshAsset.Load(s.id);
                Assert.IsNotNull(a, s.id);
                bool strips = a.parts.Any(p => p.name == "steer" && p.lod == 0 && p.materials.Contains("stem_led"));
                Assert.AreEqual(s.category >= 4, s.HasStemLeds, s.id + " flag");
                Assert.AreEqual(s.HasStemLeds, strips, s.id + " LED strips in the model");
            }
        }

        [Test]
        public void Switch_WorksOnlyOnBigModels_AndRoundTripsThroughTheTuning()
        {
            var all = ScooterCatalog.CreateDefaults();
            var big = all.First(s => s.category == 5 && !s.adminOnly);
            var small = all.First(s => s.category == 1);
            var a = ScooterFactory.Create(big, new Vector3(0f, 0.02f, 0f), Quaternion.identity, true, false);
            var b = ScooterFactory.Create(small, new Vector3(4f, 0.02f, 0f), Quaternion.identity, true, false);
            try
            {
                Assert.IsTrue(a.HasStemLeds);
                Assert.IsTrue(a.stemLedsOn, "on by default");
                Assert.IsFalse(a.ToggleStemLeds(), "switched off");
                var t = a.GetTuning();
                Assert.IsTrue(t.stemLedsOff);
                a.stemLedsOn = true;
                a.ApplyTuning(t);
                Assert.IsFalse(a.stemLedsOn, "restored from the save");
                Assert.IsFalse(ScooterTuning.Default(big.id).stemLedsOff, "a new save starts with them on");

                var vis = a.GetComponent<ScooterVisuals>();
                Assert.IsNotNull(vis.stemLedMat, "per-scooter LED material");
                a.SetPower(true);
                vis.RefreshLights();
                Assert.IsFalse(vis.StemLedsLit, "off while switched off");
                a.ToggleStemLeds();
                vis.RefreshLights();
                Assert.IsTrue(vis.StemLedsLit, "lit when on and powered");
                Assert.Greater(vis.stemLedMat.GetColor("_EmissionColor").maxColorComponent, 0.5f, "glowing");
                a.SetPower(false);
                vis.RefreshLights();
                Assert.IsFalse(vis.StemLedsLit, "dark when the scooter is off");
                Assert.Less(vis.stemLedMat.GetColor("_EmissionColor").maxColorComponent, 0.01f);

                Assert.IsFalse(b.HasStemLeds);
                Assert.IsFalse(b.ToggleStemLeds(), "no effect on a small model");
                Assert.IsTrue(b.stemLedsOn, "state untouched");
            }
            finally
            {
                Object.DestroyImmediate(a.gameObject);
                Object.DestroyImmediate(b.gameObject);
            }
        }
    }
}

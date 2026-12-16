using ElectricRide.Audio;
using ElectricRide.Scooter;
using NUnit.Framework;
using UnityEngine;

namespace ElectricRide.Tests
{
    /// <summary>The radio tracks are in the game, and the motor sound follows the wheel like a real hub motor.</summary>
    public class AudioTests
    {
        [Test]
        public void EveryRadioTrack_IsInTheGame_AndLongEnough()
        {
            Assert.AreEqual(RadioPlayer.StationNames.Length, RadioPlayer.Stations.Length);
            for (int s = 1; s < RadioPlayer.Stations.Length; s++)
            {
                Assert.GreaterOrEqual(RadioPlayer.Stations[s].Length, 2, RadioPlayer.StationNames[s]);
                foreach (var t in RadioPlayer.Stations[s])
                {
                    var clip = Resources.Load<AudioClip>("ElectricRide/Music/" + t.file);
                    Assert.IsNotNull(clip, t.file);
                    Assert.Greater(clip.length, 60f, t.file + " length");
                    Assert.AreEqual(2, clip.channels, t.file + " stereo");
                    Debug.Log($"[Test] radio {RadioPlayer.StationNames[s]}: {t.title} ({clip.length:0} s)");
                }
            }
        }

        [Test]
        public void MotorPitch_FollowsTheWheel_AndStaysInRange()
        {
            foreach (var s in ScooterCatalog.CreateDefaults())
            {
                int size = ScooterAudio.SizeClass(s);
                Assert.AreEqual(s.category <= 2 ? 0 : s.category == 3 ? 1 : 2, size, s.id);
                float poles = 14f + size;
                float cruise = ScooterAudio.ElectricalHz(s, 25f, poles);
                float top = ScooterAudio.ElectricalHz(s, s.topSpeedKmh, poles);
                Assert.Greater(cruise, 60f, s.id + " audible at 25 km/h");
                Assert.Less(cruise, 260f, s.id + " not a whistle at 25 km/h");
                Assert.Less(top / ProceduralAudio.MotorBaseHzFor(size), 3.0f, s.id + " pitch keeps rising up to top speed");
                Assert.AreEqual(2f * ScooterAudio.ElectricalHz(s, 20f, poles), ScooterAudio.ElectricalHz(s, 40f, poles), 0.01f, "proportional to speed");
            }
            Assert.AreEqual(0f, ScooterAudio.ElectricalHz(ScooterCatalog.Starter, 0f, 14f));
        }

        [Test]
        public void MotorClips_AreSeamlessOneSecondLoops()
        {
            for (int size = 0; size < 3; size++)
            {
                foreach (var clip in new[] { ProceduralAudio.MotorWhine(size), ProceduralAudio.MotorGrowl(size) })
                {
                    Assert.AreEqual(44100, clip.samples, clip.name);
                    var data = new float[clip.samples];
                    clip.GetData(data, 0);
                    float peak = 0f;
                    foreach (var v in data) peak = Mathf.Max(peak, Mathf.Abs(v));
                    Assert.Greater(peak, 0.5f, clip.name + " level");
                    Assert.LessOrEqual(peak, 0.81f, clip.name + " no clipping");
                    // the end joins the start smoothly (whole cycles)
                    Assert.Less(Mathf.Abs(data[data.Length - 1] - data[0]), 0.25f, clip.name + " loop join");
                }
            }
        }
    }
}

using UnityEngine;

namespace ElectricRide.Audio
{
    /// <summary>
    /// Synthesises the prototype's sounds (electric motor whine, tyre roll, brake squeal,
    /// power-on chime, city ambience). Loops are built from whole cycles so they repeat
    /// without clicks. Real recorded sounds can replace them later without code changes.
    /// </summary>
    public static class ProceduralAudio
    {
        const int Rate = 44100;
        static AudioClip motor, roll, squeal, chime, ambience, birds, wind, thump, crash, screech, hiss, rain, thunder;
        static readonly AudioClip[] whine = new AudioClip[3], growl = new AudioClip[3];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            motor = roll = squeal = chime = ambience = birds = wind = thump = crash = screech = hiss = rain = thunder = null;
            for (int i = 0; i < 3; i++) whine[i] = growl[i] = null;
        }

        /// <summary>Reference electrical frequency of the small and medium motor loops (Hz): pitch = real frequency / this.</summary>
        public const float MotorBaseHz = 160f;

        /// <summary>
        /// Reference frequency of the motor loops of a size: the big scooters reach 180 km/h,
        /// so their loop is recorded higher to keep rising all the way (pitch stays under 3).
        /// </summary>
        public static float MotorBaseHzFor(int size) => size >= 2 ? 280f : MotorBaseHz;

        /// <summary>
        /// Hub motor whine at an electrical frequency of 160 Hz, played faster or slower to follow
        /// the wheel exactly like a real brushless motor. Size 0 = small scooter (thin whistle on
        /// the commutation harmonics), 1 = medium, 2 = big dual-motor (deep, with the second
        /// motor slightly detuned so the two beat together, loop at 280 Hz). 1 s seamless loop.
        /// </summary>
        public static AudioClip MotorWhine(int size)
        {
            size = Mathf.Clamp(size, 0, 2);
            if (whine[size] != null) return whine[size];
            // (harmonic order, amplitude): 1-3 = the winding, 6/12/18 = six-step commutation
            float[][] table =
            {
                new[] { 1f, 0.22f, 2f, 0.1f, 3f, 0.05f, 6f, 0.42f, 12f, 0.3f, 18f, 0.14f, 24f, 0.07f, 36f, 0.03f },
                new[] { 1f, 0.4f, 2f, 0.2f, 3f, 0.1f, 6f, 0.38f, 12f, 0.2f, 18f, 0.09f, 24f, 0.04f },
                new[] { 1f, 0.62f, 2f, 0.38f, 3f, 0.24f, 4f, 0.12f, 6f, 0.32f, 12f, 0.13f, 18f, 0.05f },
            };
            var h = table[size];
            float baseHz = MotorBaseHzFor(size);
            int n = Rate;
            var data = new float[n];
            float peak = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float v = 0f;
                for (int k = 0; k < h.Length; k += 2)
                    v += h[k + 1] * Mathf.Sin(2f * Mathf.PI * baseHz * h[k] * t + k * 0.7f);
                if (size == 2)
                {
                    // second motor (front wheel) 1 Hz apart: a slow beat like a real dual-motor scooter
                    v += 0.34f * Mathf.Sin(2f * Mathf.PI * (baseHz + 1f) * t + 0.3f);
                    v += 0.16f * Mathf.Sin(2f * Mathf.PI * (baseHz + 1f) * 6f * t + 1.9f);
                }
                // one soft swell per wheel turn (pole pairs ~ 16)
                v *= 1f + 0.08f * Mathf.Sin(2f * Mathf.PI * 10f * t);
                data[i] = v;
                peak = Mathf.Max(peak, Mathf.Abs(v));
            }
            Normalise(data, peak, 0.8f);
            whine[size] = AudioClip.Create("MotorWhine" + size, n, 1, Rate, false);
            whine[size].SetData(data, 0);
            return whine[size];
        }

        /// <summary>
        /// The rough buzz of a motor pulling hard (strong current): saturated commutation harmonics
        /// with a grainy texture, louder and deeper on big scooters. Same 160 Hz base as the whine.
        /// </summary>
        public static AudioClip MotorGrowl(int size)
        {
            size = Mathf.Clamp(size, 0, 2);
            if (growl[size] != null) return growl[size];
            int n = Rate;
            var data = new float[n];
            float lp = 0f, peak = 0f;
            float drive = 1.6f + size * 0.9f;
            float baseHz = MotorBaseHzFor(size);
            for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < n; i++)
            {
                lp += (Hash(i * 7 + 101 + size) - lp) * 0.02f;
                if (pass == 0) continue;
                float t = i / (float)Rate;
                float w = 2f * Mathf.PI * baseHz * t;
                float v = 0.5f * Mathf.Sin(w) + 0.3f * Mathf.Sin(3f * w + 0.4f) + 0.35f * Mathf.Sin(6f * w + 1.2f) + 0.12f * Mathf.Sin(12f * w);
                if (size >= 1) v += 0.25f * Mathf.Sin(0.5f * w + 0.8f);             // sub-harmonic body
                if (size == 2) v += 0.3f * Mathf.Sin(2f * Mathf.PI * (baseHz + 2f) * 0.5f * t);
                v = (float)System.Math.Tanh(v * drive);                                  // the current saturates
                v *= 0.75f + 2.2f * lp;                                                 // grainy
                data[i] = v;
                peak = Mathf.Max(peak, Mathf.Abs(v));
            }
            Normalise(data, peak, 0.75f);
            growl[size] = AudioClip.Create("MotorGrowl" + size, n, 1, Rate, false);
            growl[size].SetData(data, 0);
            return growl[size];
        }

        /// <summary>Controller and coil whine: faint high hiss with a thin PWM tone, heard while the scooter is on.</summary>
        public static AudioClip ControllerHiss()
        {
            if (hiss != null) return hiss;
            int n = Rate;
            var data = new float[n];
            float lp = 0f, peak = 0f;
            for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < n; i++)
            {
                float white = Hash(i * 5 + 333);
                lp += (white - lp) * 0.35f;
                if (pass == 0) continue;
                float t = i / (float)Rate;
                float v = (white - lp) * 0.5f + 0.18f * Mathf.Sin(2f * Mathf.PI * 7900f * t) + 0.06f * Mathf.Sin(2f * Mathf.PI * 3950f * t);
                data[i] = v;
                peak = Mathf.Max(peak, Mathf.Abs(v));
            }
            Normalise(data, peak, 0.5f);
            hiss = AudioClip.Create("ControllerHiss", n, 1, Rate, false);
            hiss.SetData(data, 0);
            return hiss;
        }

        /// <summary>Rain on the city: dense patter (filtered noise with drop clicks), 3 s seamless loop, stereo-free.</summary>
        public static AudioClip Rain()
        {
            if (rain != null) return rain;
            int n = Rate * 3;
            var data = new float[n];
            float lp = 0f, hp = 0f, peak = 0f;
            for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < n; i++)
            {
                float w = Hash(i * 13 + 71);
                lp += (w - lp) * 0.45f;
                hp += (lp - hp) * 0.04f;
                if (pass == 0) continue;
                float v = (lp - hp) * 0.9f;
                // drops: short bright clicks at random
                float d = Hash(i * 7 + 5);
                if (d > 0.9985f) v += 0.6f * Hash(i * 3 + 9);
                data[i] = v;
                peak = Mathf.Max(peak, Mathf.Abs(v));
            }
            Normalise(data, peak, 0.7f);
            rain = AudioClip.Create("Rain", n, 1, Rate, false);
            rain.SetData(data, 0);
            return rain;
        }

        /// <summary>A thunder clap rolling away: a sharp crack then a long low rumble (5 s).</summary>
        public static AudioClip Thunder()
        {
            if (thunder != null) return thunder;
            int n = Rate * 5;
            var data = new float[n];
            float lp = 0f, lp2 = 0f, peak = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float w = Hash(i * 3 + 999);
                lp += (w - lp) * 0.02f;
                lp2 += (lp - lp2) * 0.05f;
                float crack = w * Mathf.Exp(-t * 18f) * 0.5f;
                // rumbles in a few rolls
                float roll = 1f + 0.6f * Mathf.Sin(t * 5.3f) * Mathf.Sin(t * 1.7f + 1f);
                float env = Mathf.Min(1f, t * 8f) * Mathf.Exp(-t * 0.75f);
                float v = crack + lp2 * 9f * env * roll;
                data[i] = v;
                peak = Mathf.Max(peak, Mathf.Abs(v));
            }
            Normalise(data, peak, 0.9f);
            thunder = AudioClip.Create("Thunder", n, 1, Rate, false);
            thunder.SetData(data, 0);
            return thunder;
        }

        static void Normalise(float[] data, float peak, float target)
        {
            if (peak <= 1e-5f) return;
            float k = target / peak;
            for (int i = 0; i < data.Length; i++) data[i] *= k;
        }

        /// <summary>Birdsong loop for the park and the woods: chirps and short trills at random.</summary>
        public static AudioClip Birdsong()
        {
            if (birds != null) return birds;
            int n = Rate * 8;
            var data = new float[n];
            var rng = new System.Random(77);
            for (int call = 0; call < 34; call++)
            {
                int start = rng.Next(0, n - Rate / 2);
                float f0 = 2600f + (float)rng.NextDouble() * 2400f;
                int notes = rng.Next(1, 6);
                float noteLen = 0.05f + (float)rng.NextDouble() * 0.09f;
                float amp = 0.12f + (float)rng.NextDouble() * 0.2f;
                bool down = rng.NextDouble() < 0.5;
                for (int k = 0; k < notes; k++)
                {
                    int s0 = start + (int)(k * noteLen * 1.35f * Rate);
                    int len = (int)(noteLen * Rate);
                    float phase = 0f;
                    for (int i = 0; i < len && s0 + i < n; i++)
                    {
                        float u = i / (float)len;
                        float f = f0 * (down ? 1.25f - 0.45f * u : 0.8f + 0.5f * u) * (1f + 0.04f * k);
                        phase += 2f * Mathf.PI * f / Rate;
                        float env = Mathf.Sin(Mathf.PI * u);
                        data[s0 + i] += amp * env * env * Mathf.Sin(phase + 0.6f * Mathf.Sin(phase * 0.5f));
                    }
                }
            }
            // gentle fade at both ends so the loop never clicks
            int fade = Rate / 20;
            for (int i = 0; i < fade; i++)
            {
                data[i] *= i / (float)fade;
                data[n - 1 - i] *= i / (float)fade;
            }
            birds = AudioClip.Create("Birdsong", n, 1, Rate, false);
            birds.SetData(data, 0);
            return birds;
        }

        static float Hash(int i)
        {
            unchecked
            {
                int h = i * 374761393;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0xFFFF) / 32767.5f - 1f;
            }
        }

        public static AudioClip Motor()
        {
            if (motor != null) return motor;
            int n = Rate; // 1 second, all partials are whole numbers of Hz
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float s = 0.55f * Mathf.Sin(2f * Mathf.PI * 220f * t)
                          + 0.25f * Mathf.Sin(2f * Mathf.PI * 440f * t + 0.6f)
                          + 0.12f * Mathf.Sin(2f * Mathf.PI * 660f * t + 1.1f)
                          + 0.08f * Mathf.Sin(2f * Mathf.PI * 1320f * t)
                          + 0.05f * Mathf.Sin(2f * Mathf.PI * 3080f * t);
                // PWM-like buzz
                s += 0.04f * Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 110f * t));
                data[i] = s * 0.6f;
            }
            motor = AudioClip.Create("Motor", n, 1, Rate, false);
            motor.SetData(data, 0);
            return motor;
        }

        public static AudioClip Roll()
        {
            if (roll != null) return roll;
            int n = Rate;
            var data = new float[n];
            float lp = 0f, lp2 = 0f;
            for (int pass = 0; pass < 2; pass++) // second pass makes the loop seamless
            for (int i = 0; i < n; i++)
            {
                float white = Hash(i + 17);
                lp += (white - lp) * 0.06f;
                lp2 += (lp - lp2) * 0.1f;
                float rumble = 0.3f * Mathf.Sin(2f * Mathf.PI * 31f * i / Rate);
                if (pass == 1) data[i] = (lp2 * 3.2f + rumble * 0.25f) * 0.7f;
            }
            roll = AudioClip.Create("Roll", n, 1, Rate, false);
            roll.SetData(data, 0);
            return roll;
        }

        /// <summary>Air rushing past the rider's ears: two-pole filtered noise with slow gusts, 2 s seamless loop.</summary>
        public static AudioClip Wind()
        {
            if (wind != null) return wind;
            int n = Rate * 2;
            var data = new float[n];
            float a = 0f, b = 0f, hp = 0f, prev = 0f;
            for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < n; i++)
            {
                float white = Hash(i * 3 + 101);
                a += (white - a) * 0.11f;
                b += (a - b) * 0.18f;
                // remove the rumble so it hisses like air, not like a road
                hp = 0.995f * (hp + b - prev);
                prev = b;
                // gusts: whole cycles over the 2 s loop
                float gust = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * i / n) * Mathf.Sin(2f * Mathf.PI * 3f * i / n + 0.7f);
                if (pass == 1) data[i] = hp * 5.5f * gust;
            }
            wind = AudioClip.Create("Wind", n, 1, Rate, false);
            wind.SetData(data, 0);
            return wind;
        }

        /// <summary>Short low thud: a wheel hitting a kerb edge or landing.</summary>
        public static AudioClip Thump()
        {
            if (thump != null) return thump;
            int n = (int)(Rate * 0.28f);
            var data = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Exp(-t * 22f);
                float f = 70f + 60f * Mathf.Exp(-t * 40f);
                lp += (Hash(i + 900) - lp) * 0.25f;
                data[i] = env * (0.75f * Mathf.Sin(2f * Mathf.PI * f * t) + 0.35f * lp) + 0.25f * Mathf.Exp(-t * 90f) * Hash(i + 4000);
            }
            thump = AudioClip.Create("Thump", n, 1, Rate, false);
            thump.SetData(data, 0);
            return thump;
        }

        /// <summary>Fall: body thud, scraping plastic and a metal clang from the stem.</summary>
        public static AudioClip Crash()
        {
            if (crash != null) return crash;
            int n = (int)(Rate * 1.1f);
            var data = new float[n];
            float lp = 0f, scrape = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                lp += (Hash(i + 7000) - lp) * 0.2f;
                scrape += (Hash(i * 7 + 13) - scrape) * 0.55f;
                float thud = Mathf.Exp(-t * 14f) * (0.8f * Mathf.Sin(2f * Mathf.PI * (55f + 40f * Mathf.Exp(-t * 30f)) * t) + 0.5f * lp);
                float clang = Mathf.Exp(-t * 7f) * (0.22f * Mathf.Sin(2f * Mathf.PI * 1180f * t) + 0.14f * Mathf.Sin(2f * Mathf.PI * 1730f * t + 0.4f)
                                                   + 0.08f * Mathf.Sin(2f * Mathf.PI * 2950f * t));
                float sc = t > 0.06f ? Mathf.Exp(-(t - 0.06f) * 4.5f) * 0.3f * scrape * (0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 9f * t)) : 0f;
                data[i] = Mathf.Clamp(thud + clang + sc, -1f, 1f) * 0.9f;
            }
            crash = AudioClip.Create("Crash", n, 1, Rate, false);
            crash.SetData(data, 0);
            return crash;
        }

        public static AudioClip Squeal()
        {
            if (squeal != null) return squeal;
            int n = Rate / 2;
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                data[i] = 0.35f * Mathf.Sin(2f * Mathf.PI * 2400f * t) * (0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * 14f * t))
                          + 0.05f * Hash(i);
            }
            squeal = AudioClip.Create("Squeal", n, 1, Rate, false);
            squeal.SetData(data, 0);
            return squeal;
        }

        /// <summary>Rubber screeching on asphalt (burn): noisy squeal whose pitch wobbles, 1 s loop.</summary>
        public static AudioClip TyreScreech()
        {
            if (screech != null) return screech;
            int n = Rate;
            var data = new float[n];
            float bp1 = 0f, bp2 = 0f, phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                // pitch wanders between 1.4 and 2.1 kHz (whole cycles over the loop)
                float f = 1750f + 260f * Mathf.Sin(2f * Mathf.PI * 3f * t) + 90f * Mathf.Sin(2f * Mathf.PI * 11f * t + 1.3f);
                phase += 2f * Mathf.PI * f / Rate;
                float tone = Mathf.Sin(phase) + 0.35f * Mathf.Sin(phase * 2.01f);
                // rough rubber: band-passed noise riding on the tone
                float white = Hash(i * 7 + 33);
                bp1 += (white - bp1) * 0.45f;
                bp2 += (bp1 - bp2) * 0.45f;
                float noise = bp1 - bp2;
                float flutter = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 23f * t);
                data[i] = (0.22f * tone * flutter + 0.55f * noise) * 0.8f;
            }
            screech = AudioClip.Create("TyreScreech", n, 1, Rate, false);
            screech.SetData(data, 0);
            return screech;
        }

        public static AudioClip Chime()
        {
            if (chime != null) return chime;
            int n = (int)(Rate * 0.45f);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float f = t < 0.15f ? 1318.5f : 1760f;
                float env = Mathf.Exp(-((t < 0.15f ? t : t - 0.15f) * 14f));
                data[i] = 0.35f * Mathf.Sin(2f * Mathf.PI * f * t) * env;
            }
            chime = AudioClip.Create("Chime", n, 1, Rate, false);
            chime.SetData(data, 0);
            return chime;
        }

        /// <summary>Soft city bed: distant traffic rumble and a few birds.</summary>
        public static AudioClip CityAmbience()
        {
            if (ambience != null) return ambience;
            int n = Rate * 6;
            var data = new float[n];
            float lp = 0f, lp2 = 0f;
            for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < n; i++)
            {
                float white = Hash(i * 3 + 5);
                lp += (white - lp) * 0.02f;
                lp2 += (lp - lp2) * 0.05f;
                if (pass == 0) continue;
                float t = i / (float)Rate;
                float swell = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * t / 6f);
                float v = lp2 * 5f * swell;
                // bird chirps
                float bt = Mathf.Repeat(t, 2f);
                if (bt > 0.6f && bt < 0.75f)
                {
                    float ft = bt - 0.6f;
                    v += 0.08f * Mathf.Sin(2f * Mathf.PI * (3200f + 1800f * ft * 6f) * t) * Mathf.Sin(Mathf.PI * ft / 0.15f);
                }
                data[i] = v * 0.5f;
            }
            ambience = AudioClip.Create("CityAmbience", n, 1, Rate, false);
            ambience.SetData(data, 0);
            return ambience;
        }
    }
}

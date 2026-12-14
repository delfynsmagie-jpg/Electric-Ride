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
        static AudioClip motor, roll, squeal, chime, ambience;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => motor = roll = squeal = chime = ambience = null;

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

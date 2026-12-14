using System;
using UnityEngine;

namespace ProjectEcho
{
    /// <summary>Nhạc sảnh và âm báo của Office. Chỉ giữ mẫu PCM dùng chung, từng scene sở hữu AudioClip riêng.</summary>
    internal static class OfficeAudio
    {
        private const int Rate = 22050;
        private static readonly System.Collections.Generic.Dictionary<string, float[]> samples = new();

        public static AudioClip Render(string name, float seconds, Func<float, float> wave, bool loop = false)
        {
            if (!samples.TryGetValue(name, out var pcm))
            {
                int count = Mathf.RoundToInt(seconds * Rate);
                int overlap = loop ? Rate / 8 : 0;
                pcm = new float[count];
                for (int i = 0; i < count; i++)
                {
                    float sample = wave((float)i / Rate);
                    if (!loop) sample *= Mathf.Clamp01(Math.Min(i, count - 1 - i) / (Rate * 0.003f));
                    pcm[i] = Mathf.Clamp(sample, -0.95f, 0.95f);
                }
                // Dùng phần đuôi tiếp theo để nối vòng, kể cả với nhiễu đã qua bộ lọc.
                for (int i = 0; i < overlap; i++)
                    pcm[i] = Mathf.Lerp(wave((float)(count + i) / Rate), pcm[i], (float)i / overlap);
                samples.Add(name, pcm);
            }
            var clip = AudioClip.Create(name, pcm.Length, 1, Rate, false);
            clip.SetData(pcm, 0);
            return clip;
        }

        public static float Sin(float hz, float t) => Mathf.Sin(2 * Mathf.PI * hz * t);

        private static float Envelope(float t, float attack, float length)
        {
            if (t < 0 || t >= length) return 0;
            if (t < attack) return t / attack;
            float tail = (length - t) / (length - attack);
            return tail * tail;
        }

        public static float Bell(float t, float hz, float length = 0.45f)
        {
            if (t < 0 || t >= length) return 0;
            return Envelope(t, 0.008f, length) * (0.45f * Sin(hz, t) + 0.1f * Sin(hz * 2.002f, t) +
                0.06f * Sin(hz * 3, t) * Envelope(t, 0.002f, length * 0.4f));
        }

        public static float Sweep(float t, float start, float end, float length)
        {
            if (t < 0 || t >= length) return 0;
            // Pha là tích phân của tần số tức thời, tránh nhảy pha khi đổi cao độ.
            float phase = (start + (end - start) * 0.5f * t / length) * t;
            return Envelope(t, 0.011f, length) * (0.6f * Sin(1, phase) + 0.18f * Sin(2, phase));
        }

        public static Func<float, float> Noise(int seed, float cutoff)
        {
            var random = new System.Random(seed);
            float smooth = 0, dc = 0;
            return _ =>
            {
                smooth += ((float)random.NextDouble() * 2 - 1 - smooth) * cutoff;
                dc += (smooth - dc) * 0.006f;
                return smooth - dc;
            };
        }

        public static float Impact(float t, float noise) =>
            Sweep(t, 140, 42, 0.21f) + noise * Envelope(t, 0.002f, 0.085f) * 0.45f +
            Bell(t - 0.035f, 780, 0.075f) * 0.28f + Bell(t - 0.06f, 1270, 0.11f) * 0.12f;

        public static float City(float t, float noise) =>
            noise * (0.8f + 0.28f * Sin(0.25f, t)) + Sin(49, t) * 0.055f +
            Sweep(t - 1.6f, 125, 70, 3.6f) * 0.13f + Bell(t - 6.2f, 330, 0.9f) * 0.09f +
            Bell(t - 6.4f, 392, 0.8f) * 0.06f + Sweep(t - 8, 90, 66, 3.5f) * 0.15f;

        // Bốn hợp âm ở giọng Rê thứ, mỗi hợp âm hai ô nhịp. Dùng tiếng chuông của Relay cho giai điệu.
        private static readonly float[] Bass = { 73.42f, 58.27f, 87.31f, 65.41f };
        private static readonly float[] Melody = { 440, 659.26f, 587.33f, 349.23f, 440, 293.66f,
            523.25f, 659.26f, 440, 392, 293.66f, 329.63f };

        public static float Theme(float time)
        {
            int bar = (int)(time / 6) % 4;
            float t = time % 6;
            float Pad(float age, float root)
            {
                float gain = Mathf.SmoothStep(0, 1, Mathf.Min(age, 7 - age));
                return gain * (0.19f * Sin(root, age) + 0.11f * Sin(2 * root, age) +
                    0.08f * Sin(3 * root, age) + 0.05f * Sin(3 * root + 0.36f, age));
            }
            float bed = Pad(t, Bass[bar]);
            if (t < 1) bed += Pad(t + 6, Bass[(bar + 3) % 4]);
            int note = bar * 3;
            return bed + 0.30f * Bell(t - 0.75f, Melody[note], 2.6f) +
                0.14f * Bell(t - 1.125f, Melody[note], 2.2f) +
                0.23f * Bell(t - 2.625f, Melody[note + 1], 2) +
                0.22f * Bell(t - 3.75f, Melody[note + 2], 2.25f);
        }
    }
}

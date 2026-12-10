using UnityEngine;

namespace DrawArrow
{
    internal static class CircuitAudio
    {
        const int SampleRate = 22050;

        internal static AudioClip Create(string cue)
        {
            if (cue == "arrow_out_soft")
            {
                var release = Resources.Load<AudioClip>("Audio/arrow_release");
                if (release != null) return release;
            }
            else
            {
                var designed = Resources.Load<AudioClip>("Audio/Designed/" + cue);
                if (designed != null) return designed;
            }
            if (cue == "result_pass") return CreateClip(cue, VictoryFanfare());
            if (cue == "result_fireworks") return CreateClip(cue, Fireworks());

            float frequency, end, duration;
            switch (cue)
            {
                case "result_fail": frequency = 270; end = 100; duration = .26f; break;
                case "arrow_back": frequency = 170; end = 100; duration = .15f; break;
                case "arrow_out_soft": frequency = 390; end = 760; duration = .17f; break;
                case "arrow_collect": frequency = 520; end = 1040; duration = .18f; break;
                default: frequency = 540; end = 410; duration = .07f; break;
            }

            var samples = new float[Mathf.CeilToInt(duration * SampleRate)];
            float phase = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)(samples.Length - 1);
                phase += 2 * Mathf.PI * Mathf.Lerp(frequency, end, t) / SampleRate;
                float envelope = Mathf.Min(1f, t * 24f) * (1 - t) * (1 - t);
                samples[i] = .38f * envelope * (Mathf.Sin(phase) + .16f * Mathf.Sin(2 * phase));
            }
            return CreateClip(cue, samples);
        }

        static float[] VictoryFanfare()
        {
            var samples = new float[SampleRate];
            AddChime(samples, 523.25f, .10f, .24f, .29f);
            AddChime(samples, 659.25f, .21f, .25f, .30f);
            AddChime(samples, 783.99f, .32f, .30f, .31f);
            AddChime(samples, 1046.50f, .45f, .54f, .33f);
            AddChime(samples, 523.25f, .45f, .43f, .12f);
            AddChime(samples, 659.25f, .45f, .43f, .10f);
            return samples;
        }

        static void AddChime(float[] samples, float frequency, float start, float duration, float volume)
        {
            int first = Mathf.RoundToInt(start * SampleRate);
            int length = Mathf.Min(Mathf.RoundToInt(duration * SampleRate), samples.Length - first);
            for (int i = 0; i < length; i++)
            {
                float t = i / (float)SampleRate;
                float phase = 2 * Mathf.PI * frequency * t;
                float tail = 1 - t / duration;
                float envelope = Mathf.Min(1, t / .008f) * tail * tail;
                samples[first + i] += volume * envelope *
                    (Mathf.Sin(phase) + .22f * Mathf.Sin(phase * 2) + .10f * Mathf.Sin(phase * 3));
            }
        }

        static float[] Fireworks()
        {
            var samples = new float[Mathf.RoundToInt(.64f * SampleRate)];
            AddBurst(samples, 0, .34f, .46f, 0x49BEu);
            AddBurst(samples, .13f, .40f, .32f, 0xA73Du);
            return samples;
        }

        static void AddBurst(float[] samples, float start, float duration, float volume, uint noiseState)
        {
            int first = Mathf.RoundToInt(start * SampleRate);
            int length = Mathf.RoundToInt(duration * SampleRate);
            float lowNoise = 0;
            for (int i = 0; i < length; i++)
            {
                float t = i / (float)SampleRate;
                noiseState ^= noiseState << 13;
                noiseState ^= noiseState >> 17;
                noiseState ^= noiseState << 5;
                float noise = (noiseState & 0xFFFF) / 32767.5f - 1;
                lowNoise += .09f * (noise - lowNoise);
                float pop = (Mathf.Sin(2 * Mathf.PI * (178 * t - 112 * t * t)) * .65f + lowNoise)
                    * Mathf.Exp(-32 * t);
                float crackle = noise * noise * noise * Mathf.Exp(-13 * t) * .62f;
                float envelope = Mathf.Min(1, t / .003f) * Mathf.Clamp01((duration - t) / .04f);
                samples[first + i] += volume * envelope * (pop + crackle);
            }
        }

        static AudioClip CreateClip(string cue, float[] samples)
        {
            var clip = AudioClip.Create(cue, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}

using System;
using UnityEngine;

namespace ArrowQuest.Audio
{
    /// <summary>
    /// Synthesizes every sound effect and the wintry background music loop at startup.
    /// All audio is generated from simple waveforms in code, so it is 100% original and
    /// needs no licensing. 22.05 kHz mono keeps memory small on mobile.
    /// </summary>
    public static class ProceduralAudio
    {
        public const int SampleRate = 22050;

        private static float Note(int semitonesFromA4) => 440f * Mathf.Pow(2f, semitonesFromA4 / 12f);

        private static AudioClip Make(string name, float seconds, Func<float, float> synth)
        {
            int length = Mathf.Max(1, Mathf.CeilToInt(seconds * SampleRate));
            var data = new float[length];
            float peak = 0.0001f;
            for (int i = 0; i < length; i++)
            {
                data[i] = synth(i / (float)SampleRate);
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }
            // Normalize to a consistent loudness and fade the last few ms to avoid clicks.
            float gain = 0.8f / peak;
            int fade = Mathf.Min(length, SampleRate / 200);
            for (int i = 0; i < length; i++)
            {
                float f = i >= length - fade ? (length - i) / (float)fade : 1f;
                data[i] *= gain * f;
            }
            AudioClip clip = AudioClip.Create(name, length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static float Sine(float f, float t) => Mathf.Sin(2f * Mathf.PI * f * t);
        private static float Env(float t, float attack, float decay) =>
            t < attack ? t / attack : Mathf.Exp(-(t - attack) / decay);

        // Deterministic noise so clips sound the same every launch.
        private static float Noise(float t)
        {
            uint x = (uint)(t * SampleRate) * 747796405u + 2891336453u;
            x = ((x >> (int)((x >> 28) + 4u)) ^ x) * 277803737u;
            x = (x >> 22) ^ x;
            return (x / (float)uint.MaxValue) * 2f - 1f;
        }

        public static AudioClip Click() => Make("sfx_click", 0.06f, t => Sine(1250f, t) * Env(t, 0.002f, 0.015f));

        public static AudioClip Select() => Make("sfx_select", 0.14f, t =>
            (Sine(Note(7), t) + 0.4f * Sine(Note(19), t)) * Env(t, 0.003f, 0.045f));

        /// <summary>Short airy swish as an arrow starts sliding.</summary>
        public static AudioClip Slide() => Make("sfx_slide", 0.18f, t =>
        {
            float sweep = Mathf.Lerp(500f, 1500f, t / 0.18f);
            return (0.7f * Noise(t) * Sine(sweep * 0.3f, t) + 0.25f * Sine(sweep, t)) * Env(t, 0.02f, 0.05f);
        });

        /// <summary>Bright rising chime when an arrow leaves the board.</summary>
        public static AudioClip Exit() => Make("sfx_exit", 0.32f, t =>
        {
            float f = Mathf.Lerp(Note(7), Note(19), Mathf.Clamp01(t / 0.12f));
            return (Sine(f, t) + 0.35f * Sine(f * 2f, t) + 0.15f * Sine(f * 3f, t)) * Env(t, 0.003f, 0.09f);
        });

        /// <summary>Dull wooden knock for a blocked move.</summary>
        public static AudioClip Blocked() => Make("sfx_blocked", 0.24f, t =>
        {
            float knock = (Sine(180f * (1f - t * 0.8f), t) + 0.5f * Sine(95f, t)) * Env(t, 0.002f, 0.05f);
            float buzz = Mathf.Sign(Sine(110f, t)) * 0.25f * Env(t, 0.005f, 0.08f);
            return knock + buzz + Noise(t) * 0.2f * Mathf.Exp(-t / 0.008f);
        });

        public static AudioClip Unlock() => Make("sfx_unlock", 0.6f, t =>
        {
            float a = Sine(Note(12), t) * Env(t, 0.003f, 0.15f);
            float b = t > 0.1f ? Sine(Note(16), t) * Env(t - 0.1f, 0.003f, 0.15f) : 0f;
            float c = t > 0.2f ? (Sine(Note(19), t) + 0.3f * Sine(Note(31), t)) * Env(t - 0.2f, 0.003f, 0.25f) : 0f;
            return a + b + c;
        });

        public static AudioClip Fail() => Make("sfx_fail", 0.9f, t =>
        {
            int[] notes = { 3, 0, -4 };
            float v = 0f;
            for (int i = 0; i < notes.Length; i++)
            {
                float s = i * 0.2f;
                if (t > s) v += (Sine(Note(notes[i]), t) + 0.3f * Sine(Note(notes[i] - 12), t)) * Env(t - s, 0.01f, 0.25f);
            }
            return v;
        });
        public static AudioClip Coin() => Make("sfx_coin", 0.3f, t =>
        {
            float f = t < 0.07f ? Note(14) : Note(19);
            return (Sine(f, t) + 0.25f * Sine(f * 2f, t)) * Env(t, 0.002f, 0.09f);
        });

        public static AudioClip Star() => Make("sfx_star", 0.45f, t =>
        {
            float f = Mathf.Lerp(Note(12), Note(27), Mathf.Clamp01(t / 0.25f));
            return (Sine(f, t) + 0.3f * Sine(f * 1.5f, t)) * Env(t, 0.005f, 0.14f);
        });

        public static AudioClip Undo() => Make("sfx_undo", 0.2f, t =>
        {
            float f = Mathf.Lerp(Note(10), Note(3), t / 0.2f);
            return Sine(f, t) * Env(t, 0.004f, 0.06f);
        });

        public static AudioClip Victory() => Make("sfx_victory", 1.6f, t =>
        {
            int[] notes = { 3, 7, 10, 15 };
            float v = 0f;
            for (int i = 0; i < notes.Length; i++)
            {
                float start = i * 0.11f;
                if (t > start) v += (Sine(Note(notes[i]), t) + 0.3f * Sine(Note(notes[i] + 12), t)) * Env(t - start, 0.004f, 0.35f);
            }
            if (t > 0.5f)
            {
                float ct = t - 0.5f;
                v += 0.5f * (Sine(Note(3), t) + Sine(Note(7), t) + Sine(Note(10), t)) * Env(ct, 0.02f, 0.5f);
            }
            return v;
        });

        /// <summary>
        /// 16-second relaxing loop: soft pad chords (I - vi - IV - V in C) plus a gentle
        /// plucked arpeggio. Seamless because every voice completes within its bar.
        /// </summary>
        public static AudioClip Music()
        {
            const float bpm = 84f;
            const float beat = 60f / bpm;
            const int bars = 6;
            float seconds = bars * 4 * beat; // 16 s
            // Wintry progression in D: Dadd9 - Bm7 - Gmaj7 - A6 - Em7 - Gmaj7
            int[][] chords =
            {
                new[] { -7, -3, 0, 7 },
                new[] { -10, -7, -3, 0 },
                new[] { -14, -10, -7, -3 },
                new[] { -12, -8, -5, -3 },
                new[] { -17, -14, -10, -7 },
                new[] { -14, -10, -7, -3 },
            };
            int[] arpPattern = { 0, 2, 1, 3, 2, 3, 1, 2 };

            return Make("music_loop", seconds, t =>
            {
                int bar = Mathf.Min(bars - 1, (int)(t / (4f * beat)));
                float barT = t - bar * 4f * beat;
                int[] chord = chords[bar];

                // Pad: detuned sines with slow swell, fades at bar end to loop cleanly.
                float padEnv = Mathf.Clamp01(barT / 0.6f) * Mathf.Clamp01((4f * beat - barT) / 0.4f);
                float pad = 0f;
                foreach (int n in chord)
                {
                    float f = Note(n);
                    pad += Sine(f, t) * 0.5f + Sine(f * 1.003f, t) * 0.5f;
                }
                pad *= 0.12f * padEnv;

                // Arpeggio: eighth notes, an octave up.
                float eighth = beat * 0.5f;
                int step = (int)(barT / eighth);
                float stepT = barT - step * eighth;
                float arpF = Note(chord[arpPattern[step % arpPattern.Length]] + 12);
                float arp = (Sine(arpF, t) + 0.2f * Sine(arpF * 2f, t)) * Env(stepT, 0.004f, 0.16f) * 0.22f;

                // Soft bass on beats 1 and 3.
                float half = beat * 2f;
                float bassT = barT % half;
                float bass = Sine(Note(chord[0] - 12), t) * Env(bassT, 0.01f, 0.35f) * 0.25f;

                return pad + arp + bass;
            });
        }
    }
}

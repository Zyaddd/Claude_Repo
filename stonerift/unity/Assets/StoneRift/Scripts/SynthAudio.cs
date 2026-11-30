using System;
using System.Collections.Generic;
using StoneRift.Core;
using UnityEngine;

namespace StoneRift.App
{
    /// <summary>
    /// Renders the game's sounds in code (oscillators, filtered noise, a creature "throat", bells, reverb)
    /// into AudioClips, the same recipes as the web preview. Clips are made once and cached.
    /// Placeholder until recorded sounds replace them.
    /// </summary>
    public sealed class Synth
    {
        public const int Rate = 22050;
        float[] _buf;
        readonly System.Random _rng;

        public Synth(float seconds, int seed = 1)
        {
            _buf = new float[(int)(seconds * Rate)];
            _rng = new System.Random(seed);
        }

        float Rnd() => (float)_rng.NextDouble();

        static float Env(float t, float attack, float length, float peak)
        {
            if (t < 0 || t > length) return 0;
            if (t < attack) { float k = t / attack; return peak * k * k; }
            return peak * Mathf.Exp(-9.2f * (t - attack) / Mathf.Max(0.02f, length - attack));
        }

        static float Sweep(float f0, float f1, float t, float dur) => f0 * Mathf.Pow(f1 / f0, Mathf.Clamp01(t / dur));

        public enum Wave { Sine, Saw, Square, Triangle }
        public enum Filter { Low, High, Band }

        static float WaveAt(Wave w, float phase)
        {
            phase -= Mathf.Floor(phase);
            switch (w)
            {
                case Wave.Saw: return 2f * phase - 1f;
                case Wave.Square: return phase < 0.5f ? 1f : -1f;
                case Wave.Triangle: return 1f - 4f * Mathf.Abs(phase - 0.5f);
                default: return Mathf.Sin(phase * Mathf.PI * 2f);
            }
        }

        /// <summary>A standard two-pole filter whose cutoff can move while it runs.</summary>
        sealed class Biquad
        {
            float b0, b1, b2, a1, a2, x1, x2, y1, y2;
            public void Set(Filter type, float freq, float q)
            {
                freq = Mathf.Clamp(freq, 20f, Rate * 0.45f);
                float w = 2f * Mathf.PI * freq / Rate, cs = Mathf.Cos(w), alpha = Mathf.Sin(w) / (2f * Mathf.Max(0.1f, q));
                float a0;
                switch (type)
                {
                    case Filter.High: b0 = (1 + cs) / 2; b1 = -(1 + cs); b2 = (1 + cs) / 2; break;
                    case Filter.Band: b0 = alpha; b1 = 0; b2 = -alpha; break;
                    default: b0 = (1 - cs) / 2; b1 = 1 - cs; b2 = (1 - cs) / 2; break;
                }
                a0 = 1 + alpha; a1 = -2 * cs; a2 = 1 - alpha;
                b0 /= a0; b1 /= a0; b2 /= a0; a1 /= a0; a2 /= a0;
            }
            public float Run(float x)
            {
                float y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
                x2 = x1; x1 = x; y2 = y1; y1 = y;
                return y;
            }
        }

        public Synth Osc(float t0, float dur, Wave w, float f0, float f1, float gain, float attack = 0.01f, float vib = 0, float vibRate = 6, float lowpass = 0)
        {
            int start = (int)(t0 * Rate), n = (int)(dur * Rate);
            var lp = lowpass > 0 ? new Biquad() : null;
            lp?.Set(Filter.Low, lowpass, 0.7f);
            float phase = 0;
            for (int i = 0; i < n && start + i < _buf.Length; i++)
            {
                float t = i / (float)Rate;
                float f = Sweep(f0, f1, t, dur) + (vib > 0 ? Mathf.Sin(t * vibRate * Mathf.PI * 2) * vib : 0);
                phase += f / Rate;
                float s = WaveAt(w, phase);
                if (lp != null) s = lp.Run(s);
                if (start + i >= 0) _buf[start + i] += s * Env(t, attack, dur, gain);
            }
            return this;
        }

        public Synth Noise(float t0, float dur, Filter type, float f0, float f1, float q, float gain, float attack = 0.01f)
        {
            int start = (int)(t0 * Rate), n = (int)(dur * Rate);
            var bq = new Biquad();
            for (int i = 0; i < n && start + i < _buf.Length; i++)
            {
                float t = i / (float)Rate;
                if (i % 32 == 0) bq.Set(type, Sweep(f0, f1, t, dur), q);
                float s = bq.Run(Rnd() * 2 - 1);
                if (start + i >= 0) _buf[start + i] += s * Env(t, attack, dur, gain);
            }
            return this;
        }

        /// <summary>A creature's throat: buzzing source, roughened, shaped by two mouth resonances.</summary>
        public Synth Growl(float t0, float f0, float f1, float dur, float gain, float form1 = 500, float form2 = 1100, float rough = 0.4f)
        {
            int start = (int)(t0 * Rate), n = (int)(dur * Rate);
            var fa = new Biquad(); fa.Set(Filter.Band, form1, 4);
            var fb = new Biquad(); fb.Set(Filter.Band, form2, 4);
            var fn = new Biquad(); fn.Set(Filter.Band, form1 * 1.5f, 1);
            float phase = 0, drive = 3 + rough * 6, lfoRate = 24 + rough * 30;
            for (int i = 0; i < n && start + i < _buf.Length; i++)
            {
                float t = i / (float)Rate;
                float baseF = t < dur * 0.25f ? Mathf.Lerp(f0, f0 * 1.15f, t / (dur * 0.25f)) : Sweep(f0 * 1.15f, f1, t - dur * 0.25f, dur * 0.75f);
                float lfo = Mathf.Sin(t * lfoRate * Mathf.PI * 2) > 0 ? 1 : -1;
                phase += (baseF + lfo * f0 * rough * 0.5f) / Rate;
                float src = (float)Math.Tanh(WaveAt(Wave.Saw, phase) * drive);
                float s = fa.Run(src) + fb.Run(src) * 0.6f + fn.Run(Rnd() * 2 - 1) * 0.3f * rough;
                float env = t < 0.08f ? (t / 0.08f) : t < 0.08f + dur * 0.4f ? 1f : Mathf.Exp(-9.2f * (t - 0.08f - dur * 0.4f) / Mathf.Max(0.05f, dur * 0.55f));
                if (start + i >= 0) _buf[start + i] += s * env * gain * 2.2f;
            }
            return this;
        }

        public Synth Bell(float t0, float[] freqs, float dur, float gain)
        {
            for (int i = 0; i < freqs.Length; i++) Osc(t0 + i * 0.012f, dur * (1 - i * 0.12f), Wave.Sine, freqs[i], freqs[i] * 0.998f, gain / (1 + i * 0.6f), 0.003f);
            return this;
        }
        public Synth Thump(float t0, float f, float dur, float gain) { Osc(t0, dur, Wave.Sine, f * 2.2f, f * 0.6f, gain, 0.004f); return Noise(t0, 0.08f, Filter.Low, 900, 200, 0.7f, gain * 0.6f); }
        public Synth Hiss(float t0, float dur, float gain, float f = 4500) => Noise(t0, dur, Filter.High, f, f * 1.3f, 0.7f, gain, 0.06f);
        public Synth Clicks(float t0, int n, float gap, float gain, float f = 3000)
        {
            for (int i = 0; i < n; i++) Noise(t0 + i * gap * (0.7f + Rnd() * 0.6f), 0.025f, Filter.Band, f * (0.8f + Rnd() * 0.4f), f, 6, gain, 0.002f);
            return this;
        }
        public Synth Chirp(float t0, float f0, float f1, float dur, float gain) => Osc(t0, dur, Wave.Triangle, f0, f1, gain, 0.01f, f0 * 0.04f, 30);
        public Synth Screech(float t0, float f0, float f1, float dur, float gain) { Osc(t0, dur, Wave.Saw, f0, f1, gain, 0.02f, f0 * 0.06f, 42, 5200); return Noise(t0, dur, Filter.Band, f0 * 1.5f, f1 * 1.5f, 3, gain * 0.4f); }
        public Synth Whale(float t0, float dur, float gain = 0.35f) { Osc(t0, dur, Wave.Sine, 220, 140, gain, 0.3f, 12, 3); return Osc(t0 + dur * 0.3f, dur * 0.8f, Wave.Sine, 330, 420, gain * 0.5f, 0.25f, 8, 2); }
        public Synth Zap(float t0, float gain)
        {
            for (int i = 0; i < 5; i++) Noise(t0 + i * 0.05f + Rnd() * 0.03f, 0.06f, Filter.High, 3000, 7000, 0.7f, gain, 0.002f);
            return Osc(t0, 0.25f, Wave.Square, 1800, 120, gain * 0.3f);
        }
        public Synth Yip(float t0, float f, float dur, float gain) { Osc(t0, dur, Wave.Saw, f, f * 1.6f, gain, 0.005f, 0, 6, 3500); return Osc(t0 + dur * 0.6f, dur * 0.8f, Wave.Saw, f * 1.6f, f * 1.1f, gain * 0.7f, 0.005f, 0, 6, 3500); }
        public Synth Snort(float t0, float gain = 0.4f) { Noise(t0, 0.35f, Filter.Band, 500, 250, 1.5f, gain, 0.02f); return Noise(t0 + 0.38f, 0.2f, Filter.Band, 350, 200, 1.5f, gain * 0.7f, 0.02f); }
        public Synth Stomp(float t0, int n, float gain = 0.6f) { for (int i = 0; i < n; i++) Thump(t0 + i * 0.16f, 55, 0.35f, gain); return this; }
        public Synth ChestBeat(float t0, int n) { for (int i = 0; i < n; i++) Thump(t0 + i * 0.13f, 90 + (i % 2) * 14, 0.18f, 0.55f); return this; }
        public Synth Bloop(float t0, int n) { for (int i = 0; i < n; i++) Osc(t0 + i * 0.18f, 0.25f, Wave.Sine, 300 + Rnd() * 300, 700 + Rnd() * 400, 0.12f); return this; }
        public Synth Pad(float t0, float f0, float f1, float dur, float gain)
        {
            float[] m = { 1f, 1.5f, 2.01f };
            for (int i = 0; i < 3; i++) Osc(t0, dur, Wave.Triangle, f0 * m[i], f1 * m[i], gain / (1 + i), dur * 0.3f, 4, 5);
            return this;
        }
        public Synth SubDrop(float t0, float gain) => Osc(t0, 1.2f, Wave.Sine, 90, 28, gain, 0.02f);
        public Synth Grind(float t0, float dur, float gain = 0.35f) { Noise(t0, dur, Filter.Band, 180, 120, 2, gain, 0.08f); return Clicks(t0, 10, dur / 10, gain * 0.5f, 1500); }
        public Synth IceCrack(float t0, float gain) { Clicks(t0, 7, 0.04f, gain, 5500); return Bell(t0 + 0.05f, new[] { 2637f, 3520f }, 0.5f, gain * 0.25f); }
        public Synth Clack(float t0, float gain = 0.4f) { Noise(t0, 0.05f, Filter.Band, 2200, 2200, 4, gain, 0.002f); return Thump(t0, 180, 0.15f, gain * 0.6f); }
        public Synth Bubbles(float t0, int n) { for (int i = 0; i < n; i++) Osc(t0 + i * 0.09f + Rnd() * 0.05f, 0.08f, Wave.Sine, 500 + Rnd() * 500, 1200 + Rnd() * 600, 0.08f); return this; }

        /// <summary>Adds a small room reverb (Schroeder combs and all-passes) so sounds feel big.</summary>
        void Reverb(float wet)
        {
            if (wet <= 0) return;
            int[] combs = { 558, 594, 638, 678 };
            int[] passes = { 278, 220 };
            var outBuf = new float[_buf.Length];
            foreach (int d in combs)
            {
                var line = new float[d];
                int idx = 0;
                float lp = 0;
                for (int i = 0; i < _buf.Length; i++)
                {
                    float y = line[idx];
                    lp = y * 0.6f + lp * 0.4f;
                    line[idx] = _buf[i] + lp * 0.8f;
                    idx = (idx + 1) % d;
                    outBuf[i] += y * 0.25f;
                }
            }
            foreach (int d in passes)
            {
                var line = new float[d];
                int idx = 0;
                for (int i = 0; i < outBuf.Length; i++)
                {
                    float b = line[idx];
                    float y = -outBuf[i] + b;
                    line[idx] = outBuf[i] + b * 0.5f;
                    idx = (idx + 1) % d;
                    outBuf[i] = y;
                }
            }
            for (int i = 0; i < _buf.Length; i++) _buf[i] = _buf[i] * (1 - wet * 0.3f) + outBuf[i] * wet;
        }

        public AudioClip ToClip(string name, float reverb = 0.3f, bool loop = false)
        {
            Reverb(reverb);
            int length = _buf.Length;
            if (loop)
            {
                // Blend the end into the start so the loop has no click, then drop the blended end.
                int fade = Mathf.Min(_buf.Length / 4, Rate / 2);
                for (int i = 0; i < fade; i++)
                {
                    float k = i / (float)fade;
                    _buf[i] = _buf[i] * k + _buf[_buf.Length - fade + i] * (1 - k);
                }
                length -= fade;
            }
            float peak = 0;
            for (int i = 0; i < length; i++) peak = Mathf.Max(peak, Mathf.Abs(_buf[i]));
            float norm = peak > 0.9f ? 0.9f / peak : 1f;
            var data = new float[length];
            for (int i = 0; i < length; i++) data[i] = _buf[i] * norm;
            var clip = AudioClip.Create(name, length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }

    /// <summary>
    /// Every sound in the game, made on first use and cached: each creature's call, attack cry and guard sound,
    /// each faction's attack layers and background loop, and the impact.
    /// </summary>
    public static class SynthAudio
    {
        static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>();

        static AudioClip Get(string key, Func<AudioClip> make)
        {
            if (Cache.TryGetValue(key, out var c) && c != null) return c;
            return Cache[key] = make();
        }

        static Synth S(float seconds) => new Synth(seconds + 1.2f, seconds.GetHashCode());

        public static void PlayAt(AudioClip clip, Vector3 position, float volume)
        {
            if (clip != null && !CreatureAudio.Muted) AudioSource.PlayClipAtPoint(clip, position, volume);
        }

        // ------------------------------------------------------------------ creatures

        public static AudioClip Call(string id) => Get("call:" + id, () =>
        {
            var s = S(1.8f);
            switch (id)
            {
                case "magron": s.Growl(0, 95, 70, 1.4f, 0.5f, 420, 900, 0.5f); break;
                case "ember_blade": s.Clicks(0, 7, 0.05f, 0.25f, 3500); break;
                case "wahaj": s.Chirp(0, 1400, 2200, 0.18f, 0.2f); break;
                case "tayyar": s.Hiss(0, 0.9f, 0.18f, 6000).Bubbles(0, 5); break;
                case "ubab": s.Whale(0, 1.6f); break;
                case "voltix": s.Screech(0, 2200, 1600, 0.5f, 0.22f); break;
                case "wameed": s.Yip(0, 900, 0.12f, 0.22f); break;
                case "quarton": s.Bell(0, new[] { 1568f, 2350f, 3100f }, 1f, 0.08f); break;
                case "mirror_warden": s.Snort(0); break;
                case "titanox": s.ChestBeat(0, 4); break;
                case "madar": s.Bloop(0, 3); break;
                case "thiqal": s.Growl(0, 70, 55, 1.6f, 0.45f, 300, 650, 0.6f); break;
                default: s.Growl(0, 120, 90, 1f, 0.35f); break;
            }
            return s.ToClip("call " + id);
        });

        public static AudioClip AttackCry(string id) => Get("attack:" + id, () =>
        {
            var s = S(2f);
            switch (id)
            {
                case "magron": s.Growl(0, 150, 60, 1.8f, 0.75f, 520, 1150, 0.65f); break;
                case "ember_blade": s.Hiss(0, 0.5f, 0.35f).Clicks(0, 12, 0.03f, 0.3f, 4000); break;
                case "wahaj": s.Hiss(0, 0.4f, 0.4f).Chirp(0, 900, 1900, 0.35f, 0.28f); break;
                case "tayyar": s.Hiss(0, 0.8f, 0.45f, 5000).Chirp(0, 300, 900, 0.5f, 0.2f); break;
                case "ubab": s.Whale(0, 1.6f, 0.6f); break;
                case "voltix": s.Screech(0, 2800, 1100, 0.9f, 0.42f); break;
                case "wameed": s.Yip(0, 1100, 0.12f, 0.3f).Yip(0.14f, 1350, 0.1f, 0.3f); break;
                case "quarton": s.Thump(0, 120, 0.3f, 0.45f).Bell(0.08f, new[] { 1046f, 1568f }, 0.8f, 0.14f); break;
                case "mirror_warden": s.Stomp(0, 3).Growl(0, 160, 110, 0.9f, 0.45f, 500, 1000, 0.4f); break;
                case "titanox": s.Growl(0, 110, 70, 1.4f, 0.6f, 450, 950, 0.5f).Thump(0.6f, 55, 0.9f, 0.9f); break;
                case "madar": s.Pad(0, 80, 320, 1.1f, 0.35f); break;
                case "thiqal": s.Growl(0, 90, 45, 1.9f, 0.75f, 350, 800, 0.7f).SubDrop(0.3f, 0.9f); break;
                default: s.Growl(0, 140, 70, 1.2f, 0.5f); break;
            }
            return s.ToClip("attack " + id);
        });

        public static AudioClip Defend(string id) => Get("defend:" + id, () =>
        {
            var s = S(1.8f);
            switch (id)
            {
                case "magron": s.Grind(0, 0.8f).Growl(0, 80, 62, 0.9f, 0.35f, 300, 700, 0.4f); break;
                case "ember_blade": s.Clicks(0, 4, 0.08f, 0.35f, 2500).Bell(0, new[] { 1200f, 1830f }, 0.4f, 0.1f); break;
                case "wahaj": s.Hiss(0, 0.6f, 0.25f, 3000).Chirp(0, 1800, 1200, 0.2f, 0.15f); break;
                case "tayyar": s.IceCrack(0, 0.6f).Hiss(0, 0.5f, 0.15f, 7000); break;
                case "ubab": s.Whale(0, 0.8f, 0.3f).IceCrack(0.3f, 0.5f); break;
                case "voltix": s.Zap(0, 0.35f).Screech(0.1f, 1800, 1500, 0.3f, 0.15f); break;
                case "wameed": s.Zap(0, 0.3f).Growl(0, 230, 190, 0.5f, 0.2f, 900, 2000, 0.3f); break;
                case "quarton": s.Clack(0).Bell(0.05f, new[] { 523f, 784f, 1046f }, 1.4f, 0.16f); break;
                case "mirror_warden": s.Bell(0, new[] { 392f, 587f, 880f, 1175f }, 1.6f, 0.16f).Snort(0.2f, 0.3f); break;
                case "titanox": s.ChestBeat(0, 2).Bell(0.25f, new[] { 261f, 392f, 523f }, 1.5f, 0.15f); break;
                case "madar": s.Pad(0, 320, 120, 1f, 0.25f); break;
                case "thiqal": s.SubDrop(0, 0.6f).Growl(0, 60, 50, 1f, 0.3f, 250, 600, 0.5f); break;
                default: s.Bell(0, new[] { 440f, 660f }, 1f, 0.12f); break;
            }
            return s.ToClip("defend " + id);
        });

        // ------------------------------------------------------------------ factions

        public static AudioClip FxCharge(Faction f) => Get("charge:" + f, () =>
            S(0.8f).Noise(0, 0.7f, Synth.Filter.Band, 200, 2400, 1, 0.22f, 0.3f)
                   .Osc(0, 0.7f, Synth.Wave.Triangle, f == Faction.Gravity ? 60 : 90, f == Faction.Volt ? 900 : 400, 0.07f, 0.3f)
                   .ToClip("charge"));

        public static AudioClip FxStrike(Faction f) => Get("strike:" + f, () =>
        {
            var s = S(1.1f);
            switch (f)
            {
                case Faction.Magma: s.Noise(0, 0.7f, Synth.Filter.Low, 1400, 150, 0.7f, 0.6f, 0.02f).Osc(0, 0.6f, Synth.Wave.Saw, 110, 45, 0.18f, 0.01f, 0, 6, 600); break;
                case Faction.Tide: s.Noise(0, 0.6f, Synth.Filter.Band, 2500, 400, 1, 0.45f).Osc(0, 0.5f, Synth.Wave.Sine, 500, 180, 0.08f); break;
                case Faction.Volt: for (int i = 0; i < 5; i++) s.Noise(i * 0.06f, 0.12f, Synth.Filter.High, 6000, 1500, 0.7f, 0.45f, 0.002f); s.Osc(0, 0.35f, Synth.Wave.Square, 1400, 200, 0.08f); break;
                case Faction.Crystal: { float[] fs = { 880, 1175, 1568, 2093, 2637 }; for (int i = 0; i < fs.Length; i++) s.Osc(i * 0.06f, 0.6f, Synth.Wave.Triangle, fs[i], fs[i] * 0.99f, 0.11f, 0.003f); break; }
                default: s.Osc(0, 1f, Synth.Wave.Sine, 180, 35, 0.35f).Noise(0, 1f, Synth.Filter.Low, 300, 60, 0.7f, 0.35f, 0.2f); break;
            }
            return s.ToClip("strike " + f);
        });

        public static AudioClip FxImpact() => Get("impact", () =>
            S(0.6f).Noise(0, 0.5f, Synth.Filter.Low, 1400, 60, 0.7f, 0.85f, 0.003f).Osc(0, 0.45f, Synth.Wave.Sine, 95, 30, 0.45f, 0.003f).ToClip("impact", 0.35f));

        public static AudioClip FxShield(Faction f) => Get("shield:" + f, () =>
        {
            var s = S(1.3f);
            switch (f)
            {
                case Faction.Magma: s.Grind(0, 0.6f, 0.3f); break;
                case Faction.Tide: s.IceCrack(0, 0.5f); break;
                case Faction.Volt: s.Zap(0, 0.3f); break;
                case Faction.Crystal: s.Bell(0, new[] { 659f, 988f, 1319f }, 1.2f, 0.12f); break;
                default: s.Pad(0, 200, 90, 1f, 0.2f); break;
            }
            return s.Osc(0, 0.5f, Synth.Wave.Triangle, 220, 440, 0.08f, 0.05f).ToClip("shield " + f);
        });

        /// <summary>A seamless background loop for the faction: bubbling lava, water, electric hum, crystal shimmer or a deep drone.</summary>
        public static AudioClip Ambience(Faction f) => Get("amb:" + f, () =>
        {
            var s = new Synth(5f, (int)f + 7);
            switch (f)
            {
                case Faction.Magma:
                    s.Noise(0, 5f, Synth.Filter.Low, 300, 300, 0.7f, 0.09f, 0.5f);
                    for (int i = 0; i < 14; i++) s.Clicks(i * 0.34f, 3, 0.04f, 0.14f, 2500);
                    break;
                case Faction.Tide:
                    s.Noise(0, 5f, Synth.Filter.Band, 700, 500, 0.6f, 0.08f, 1f).Bubbles(1f, 3).Bubbles(3.2f, 2);
                    break;
                case Faction.Volt:
                    s.Osc(0, 5f, Synth.Wave.Saw, 60, 60, 0.03f, 0.5f, 0, 6, 700).Osc(0, 5f, Synth.Wave.Saw, 120.5f, 120.5f, 0.015f, 0.5f, 0, 6, 700);
                    for (int i = 0; i < 6; i++) s.Noise(0.4f + i * 0.7f, 0.05f, Synth.Filter.High, 4000, 8000, 0.7f, 0.08f, 0.002f);
                    break;
                case Faction.Crystal:
                    s.Osc(0, 5f, Synth.Wave.Sine, 1046, 1046, 0.012f, 0.8f, 3, 0.3f).Osc(0, 5f, Synth.Wave.Sine, 1568, 1568, 0.008f, 0.8f, 3, 0.21f);
                    for (int i = 0; i < 5; i++) s.Bell(0.5f + i * 0.9f, new[] { 2093f + i * 230f }, 0.6f, 0.04f);
                    break;
                default:
                    s.Osc(0, 5f, Synth.Wave.Sine, 41, 41, 0.12f, 0.8f, 2, 0.5f).Osc(0, 5f, Synth.Wave.Triangle, 82.4f, 82.4f, 0.03f, 0.8f, 2, 0.25f);
                    break;
            }
            return s.ToClip("ambience " + f, 0.2f, loop: true);
        });
    }
}
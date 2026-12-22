using System;
using UnityEngine;

// Editor tool, used by TrailerRecorder. Writes the music of the cinematic trailer with maths instead of
// recordings: drums, a wooden flute, plucked and bowed strings and wind. Because the cues are placed at
// the start of each shot, the music always hits on the cuts.
public class TrailerScore
{
    const float Beat = 0.6f, Bar = Beat * 4f;      // 100 beats a minute; shots are cut on this grid
    const int D = 62;                              // the note D in the middle of the piano; the piece is in D minor

    readonly int rate, count;
    readonly float[] left, right, room;            // room = what is sent to the echo
    readonly System.Random random = new System.Random(7);

    TrailerScore(int rate, float seconds)
    {
        this.rate = rate;
        count = (int)(rate * seconds);
        left = new float[count]; right = new float[count]; room = new float[count];
    }

    // at("run") gives the time the shot called run starts. Returns left, right, left, right ...
    public static float[] Make(int rate, float seconds, Func<string, float> at)
    {
        var s = new TrailerScore(rate, seconds);
        s.Quiet(at("field"), at("night"), at("volcano"), at("ready"));
        s.Launch(at("ready"), at("run"), at("jump"), at("rise"));
        s.Flight(at("rise"));
        s.Summit(at("summit"), at("end"));
        s.Ending(at("end"), at("stinger"));
        return s.Finish();
    }

    // ---------- the five parts ----------
    void Quiet(float field, float night, float volcano, float ready)
    {
        Wind(field, ready + 2f, 0.05f);
        Strings(field + 0.4f, D - 24, ready - field - 0.8f, 0.05f, 260f, 2.5f);
        Strings(night, D - 17, ready - night - 0.4f, 0.035f, 300f, 2f);
        Drum(night, 0.5f, 48f, 1.8f);
        Drum(volcano, 0.65f, 46f, 2.2f);
        Tune(field + 1.2f, 0.11f, 0.6f, D + 7, 2.5f, D + 10, 1f, D + 12, 2.5f);
        Tune(night + 0.6f, 0.12f, 0.6f, D + 15, 1.5f, D + 12, 1f, D + 10, 1f, D + 7, 2f);
        Tune(volcano + 0.6f, 0.13f, 0.6f, D + 5, 1f, D + 7, 1f, D + 10, 1f, D + 12, 2f);
        foreach (float t in new[] { 0.3f, 2.4f, 4.2f }) Pluck(field + t, D - 5, 0.12f);
        Pluck(night + 0.3f, D + 3, 0.12f); Pluck(night + 2.4f, D - 2, 0.12f);
        Pluck(volcano + 0.3f, D - 12, 0.16f); Pluck(volcano + 1.8f, D - 5, 0.12f); Pluck(volcano + 2.4f, D, 0.12f);
    }

    // Two heartbeats in the silence, drums that get faster in the run-up, one huge hit at take-off, then air.
    void Launch(float ready, float run, float jump, float rise)
    {
        for (float t = ready + 0.3f; t < run - 0.3f; t += 1.2f) { Drum(t, 0.3f, 50f, 0.5f); Drum(t + 0.24f, 0.2f, 46f, 0.5f); }
        float gap = 0.3f;
        for (float t = run; t < jump + 0.5f; t += gap)
        {
            float grow = Mathf.InverseLerp(run, jump + 0.5f, t);
            Drum(t, 0.25f + 0.45f * grow, 78f, 0.45f);
            gap = Mathf.Lerp(0.3f, 0.12f, grow);
        }
        Swell(run + 0.6f, jump + 0.9f - run - 0.6f, 0.16f);
        float off = jump + 0.9f;                   // the shot starts 0.9 s before the feet leave the ground
        Boom(off, 1f);
        Wind(off + 0.4f, rise, 0.05f);
        Tune(off + 0.9f, 0.13f, 0.6f, D + 12, 2.6f);
        Swell(rise - 1.2f, 1.2f, 0.2f);
    }

    void Flight(float t)
    {
        Boom(t, 0.8f);
        int[] roots = { 0, -4, 3, -2, 0, -4, -2, 0 };          // Dm Bb F C Dm Bb C Dm
        for (int bar = 0; bar < roots.Length; bar++)
            Ensemble(t + bar * Bar, roots[bar], roots[bar] == 0 ? 3 : 4, 0.75f + bar * 0.035f);
        Tune(t, 0.13f, Beat, D + 7, 1f, D + 12, 2f, D + 14, 1f, D + 15, 2f, D + 14, 1f, D + 12, 1f, D + 10, 2f, D + 7, 1f, D + 10, 1f, D + 14, 3f, D + 10, 1f,
             D + 12, 1f, D + 15, 1f, D + 19, 2f, D + 17, 1.5f, D + 15, 0.5f, D + 12, 2f, D + 14, 2f, D + 15, 1f, D + 17, 1f, D + 19, 4f);
        for (int bar = 4; bar < 8; bar++) Drum(t + bar * Bar, 0.5f, 44f, 1.8f);
    }

    // One bar of drums, a galloping bass and a held chord. third: 3 = minor, 4 = major.
    void Ensemble(float t, int root, int third, float strength)
    {
        const float Step = Beat / 4f;
        foreach (int i in new[] { 0, 3, 6, 10, 12 }) Drum(t + i * Step, (i == 0 ? 0.62f : 0.4f) * strength, 60f, 0.7f);
        foreach (int i in new[] { 8, 14, 15 }) Drum(t + i * Step, 0.34f * strength, 98f, 0.4f);
        foreach (int i in new[] { 4, 7, 12 }) Click(t + i * Step, 0.12f * strength);
        int[] gallop = { 0, 0, 7, 0, 12, 0, 7, 0 };
        for (int i = 0; i < 8; i++) Strings(t + i * Beat / 2f, D - 24 + root + gallop[i], 0.24f, 0.13f * strength, 900f, 0.012f);
        foreach (int note in new[] { 0, third, 7 }) Strings(t, D + root + note, Bar - 0.1f, 0.026f * strength, 1500f, 0.15f);
    }

    // The film holds its breath for a moment, then the goal is reached in D major.
    void Summit(float t, float end)
    {
        float goal = t + 4.2f, hush = goal - 1.2f;
        for (float x = t; x < hush - 0.01f; x += Beat / 2f)
        {
            float grow = Mathf.InverseLerp(t, hush, x);
            Drum(x, 0.35f + 0.3f * grow, 64f, 0.5f);
            Strings(x, D - 24, 0.24f, 0.09f + 0.05f * grow, 700f + 900f * grow, 0.012f);
            if (grow > 0.5f) Drum(x + Beat / 4f, 0.3f * grow, 98f, 0.3f);
        }
        foreach (int note in new[] { 0, 3, 8 }) Strings(t, D + note, hush - t, 0.03f, 1500f, 1.2f);
        Swell(hush, 1.2f, 0.22f);
        Boom(goal, 1f);
        foreach (int note in new[] { -24, -12, 0, 4, 7, 12 }) Strings(goal, D + note, end - goal + 0.4f, 0.036f, 1700f, 0.05f);
        Tune(goal, 0.15f, Beat, D + 12, 1f, D + 16, 1f, D + 19, 3f);
        for (int i = 0; i < 4; i++) Drum(goal + Beat * (i + 1), 0.45f, 60f, 0.7f);
    }

    void Ending(float t, float stinger)
    {
        Boom(t, 0.8f);
        Wind(t, stinger + 3f, 0.045f);
        foreach (int note in new[] { -24, -17, -8 }) Strings(t, D + note, stinger - t - 1f, 0.035f, 420f, 0.6f);
        Tune(t + 0.9f, 0.13f, 0.6f, D + 7, 1.5f, D + 12, 1f, D + 14, 1f, D + 16, 2f, D + 12, 2f);
        Pluck(t + 0.6f, D - 12, 0.15f); Pluck(t + 1.8f, D - 5, 0.13f); Pluck(t + 3f, D + 4, 0.13f);
        Pluck(stinger + 2f, D - 5, 0.2f); Pluck(stinger + 2.3f, D - 12, 0.24f);       // the punch line
    }

    // ---------- instruments ----------
    static float Pitch(int note) => 440f * Mathf.Pow(2f, (note - 69) / 12f);
    float Noise() => (float)random.NextDouble() * 2f - 1f;

    void Add(int i, float value, float pan, float echo)
    {
        if (i < 0 || i >= count) return;
        left[i] += value * (1f - pan); right[i] += value * (1f + pan); room[i] += value * echo;
    }

    // A skin that is hit: the pitch falls quickly, with a short knock at the start.
    void Drum(float t, float gain, float pitch, float length)
    {
        int start = (int)(t * rate), n = (int)(length * 1.6f * rate);
        float pan = Noise() * 0.18f, phase = 0f, knock = 0f;
        for (int i = 0; i < n; i++)
        {
            float x = i / (float)rate;
            phase += pitch * (1f + 1.4f * Mathf.Exp(-x * 26f)) / rate;
            knock += 0.25f * (Noise() - knock);
            float body = Mathf.Sin(phase * 2f * Mathf.PI) + 0.35f * Mathf.Sin(phase * 3.18f * Mathf.PI) * Mathf.Exp(-x * 12f);
            Add(start + i, gain * (body * Mathf.Exp(-x * 4.6f / length) + knock * 1.1f * Mathf.Exp(-x * 55f)) * Mathf.Min(1f, x * 900f), pan, 0.22f);
        }
    }

    void Boom(float t, float gain) { Drum(t, 0.75f * gain, 38f, 3.2f); Drum(t, 0.5f * gain, 62f, 1.2f); Drum(t + 0.012f, 0.3f * gain, 95f, 0.6f); }

    // Two sticks.
    void Click(float t, float gain)
    {
        int start = (int)(t * rate);
        for (int i = 0; i < rate / 8; i++)
        {
            float x = i / (float)rate;
            Add(start + i, gain * (Mathf.Sin(x * 1150f * 6.283f) * 0.6f + Noise() * 0.4f) * Mathf.Exp(-x * 60f), 0.3f, 0.4f);
        }
    }

    // note, beats, note, beats ...
    void Tune(float t, float gain, float beat, params float[] notes)
    {
        for (int i = 0; i < notes.Length; i += 2)
        {
            Flute(t, (int)notes[i], notes[i + 1] * beat, gain);
            t += notes[i + 1] * beat;
        }
    }

    // A wooden flute: slides up into the note, breathes, and starts to tremble when the note is long.
    void Flute(float t, int note, float length, float gain)
    {
        int start = (int)(t * rate), n = (int)((length + 0.25f) * rate);
        float f = Pitch(note), phase = 0f, a = 0f, b = 0f;
        float q = 0.06f, tune = 2f * Mathf.Sin(Mathf.PI * Mathf.Min(f * 2f, rate / 7f) / rate);
        for (int i = 0; i < n; i++)
        {
            float x = i / (float)rate;
            float tremble = Mathf.Clamp01((x - 0.45f) * 1.5f) * Mathf.Sin(x * 5.1f * 6.283f);
            phase += f * (1f - 0.03f * Mathf.Exp(-x * 16f) + 0.006f * tremble) / rate;
            float loud = Mathf.Min(1f, x / 0.09f) * Mathf.Clamp01((length + 0.25f - x) / 0.3f) * (0.9f + 0.1f * tremble);
            float p = phase * 2f * Mathf.PI;
            float tone = Mathf.Sin(p) + 0.24f * Mathf.Sin(2f * p) + 0.12f * Mathf.Sin(3f * p) + 0.03f * Mathf.Sin(4f * p);
            a += tune * b;                                        // breath: noise through a narrow filter
            b += tune * (Noise() - a - q * b);
            Add(start + i, gain * loud * (tone + b * (0.05f + 0.12f * Mathf.Exp(-x * 14f))), 0.08f, 0.6f);
        }
    }

    // A plucked string: a burst of noise goes round in a loop and gets softer and duller each time.
    void Pluck(float t, int note, float gain)
    {
        int start = (int)(t * rate), n = (int)(2.6f * rate), size = Mathf.RoundToInt(rate / Pitch(note));
        var loop = new float[size];
        for (int i = 0; i < size; i++) loop[i] = Noise();
        for (int i = 0; i < size; i++) loop[i] = (loop[i] + loop[(i + 1) % size] + loop[(i + 2) % size]) / 2f;
        for (int i = 0; i < n; i++)
        {
            float now = loop[i % size];
            loop[i % size] = 0.4985f * (now + loop[(i + 1) % size]);
            Add(start + i, gain * now * Mathf.Clamp01((n - i) / 4000f), -0.25f, 0.5f);
        }
    }

    // Bowed strings: four slightly different saw waves with the sharp edge taken off.
    void Strings(float t, int note, float length, float gain, float bright, float attack)
    {
        int start = (int)(t * rate), n = (int)((length + 0.3f) * rate);
        float f = Pitch(note), cut = 1f - Mathf.Exp(-6.283f * bright / rate);
        var phase = new[] { 0.1f, 0.37f, 0.62f, 0.85f };
        var step = new[] { f * 0.9955f / rate, f * 0.9987f / rate, f * 1.0016f / rate, f * 1.0049f / rate };
        float l1 = 0f, l2 = 0f, r1 = 0f, r2 = 0f;
        for (int i = 0; i < n; i++)
        {
            float x = i / (float)rate;
            for (int k = 0; k < 4; k++) if ((phase[k] += step[k]) > 1f) phase[k] -= 1f;
            l1 += cut * ((phase[0] + phase[2]) * 2f - 2f - l1); l2 += cut * (l1 - l2);
            r1 += cut * ((phase[1] + phase[3]) * 2f - 2f - r1); r2 += cut * (r1 - r2);
            float loud = gain * Mathf.Min(1f, x / attack) * Mathf.Clamp01((length + 0.3f - x) / 0.3f);
            if (start + i < 0 || start + i >= count) continue;
            left[start + i] += l2 * loud; right[start + i] += r2 * loud; room[start + i] += (l2 + r2) * 0.25f * loud;
        }
    }

    void Wind(float from, float to, float gain)
    {
        int start = (int)(from * rate), n = (int)((to - from) * rate);
        float a = 0f, b = 0f, c = 0f, d = 0f;
        for (int i = 0; i < n && start + i < count; i++)
        {
            float x = i / (float)rate, gust = 0.55f + 0.45f * Mathf.Sin(x * 0.9f) * Mathf.Sin(x * 0.37f + 1f);
            float cut = 0.02f + 0.05f * gust;
            a += cut * (Noise() - a); b += cut * (a - b);
            c += cut * (Noise() - c); d += cut * (c - d);
            float loud = gain * 7f * gust * Mathf.Min(1f, x / 1.2f) * Mathf.Clamp01((n - i) / (float)rate);
            left[start + i] += b * loud; right[start + i] += d * loud;
        }
    }

    // Rises towards a hit and stops dead.
    void Swell(float t, float length, float gain)
    {
        int start = (int)(t * rate), n = (int)(length * rate);
        float a = 0f;
        for (int i = 0; i < n; i++)
        {
            float x = i / (float)n;
            a += (0.03f + 0.3f * x * x) * (Noise() - a);
            Add(start + i, a * gain * x * x * x * Mathf.Clamp01((n - i) / 200f), 0f, 0.3f);
        }
    }

    // ---------- echo and loudness ----------
    // The echo of a big hall: eight delay lines feeding themselves, four for each ear.
    float[] Finish()
    {
        float[] seconds = { 0.0397f, 0.0451f, 0.0529f, 0.0613f, 0.0411f, 0.0467f, 0.0547f, 0.0631f };
        for (int k = 0; k < 8; k++)
        {
            var line = new float[(int)(seconds[k] * rate)];
            float back = Mathf.Pow(0.001f, seconds[k] / 2.8f), dull = 0f;      // 2.8 s until silent
            var side = k < 4 ? left : right;
            int early = (int)(0.028f * rate);
            for (int i = 0; i < count; i++)
            {
                float heard = line[i % line.Length];
                dull += 0.35f * (heard - dull);
                line[i % line.Length] = (i >= early ? room[i - early] : 0f) + dull * back;
                side[i] += heard * 0.2f;
            }
        }
        var both = new float[count * 2];
        for (int i = 0; i < count; i++)
        {
            both[i * 2] = (float)Math.Tanh(left[i] * 0.9f) * 0.8f;             // rounds off the loudest peaks
            both[i * 2 + 1] = (float)Math.Tanh(right[i] * 0.9f) * 0.8f;
        }
        return both;
    }
}

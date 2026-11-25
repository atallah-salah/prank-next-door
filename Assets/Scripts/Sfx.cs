using System.Collections.Generic;
using UnityEngine;

// Procedurally synthesised sound effects + a sneaky cartoon music loop per season (no audio assets).
public static class Sfx
{
    const int SR = 22050;
    static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    static AudioSource[] pool; static int next; static AudioSource music;
    static readonly AudioClip[] loops = new AudioClip[3];
    public static bool SoundOn = true, MusicOn = true;
    static System.Random rng = new System.Random(11);

    public static void Init(GameObject host)
    {
        pool = new AudioSource[12];
        for (int i = 0; i < pool.Length; i++) { pool[i] = host.AddComponent<AudioSource>(); pool[i].playOnAwake = false; }
        music = host.AddComponent<AudioSource>(); music.loop = true; music.volume = .28f; music.playOnAwake = false;
        Build();
        SoundOn = PlayerPrefs.GetInt("pnd_snd", 1) == 1; MusicOn = PlayerPrefs.GetInt("pnd_mus", 1) == 1;
        SetSeason(0);
    }
    public static void SetSeason(int s)
    {
        if (music == null) return; s = Mathf.Clamp(s, 0, 2);
        if (loops[s] == null) loops[s] = MakeMusic(s);
        if (music.clip != loops[s]) { music.clip = loops[s]; if (MusicOn) music.Play(); }
        ApplyMusic();
    }
    public static void ApplyMusic() { if (music == null) return; if (MusicOn) { if (!music.isPlaying) music.Play(); } else music.Stop(); }
    public static void MusicDuck(float v) { if (music != null) music.volume = .28f * v; }

    public static void Play(string n, float vol = 1, float pitch = 1)
    {
        if (!SoundOn || pool == null || !clips.TryGetValue(n, out var c)) return;
        var s = pool[next = (next + 1) % pool.Length]; s.pitch = pitch; s.PlayOneShot(c, vol);
    }

    delegate float Gen(float t, float p);
    static void Clip(string n, float dur, Gen g)
    {
        int len = (int)(dur * SR); var d = new float[len];
        for (int i = 0; i < len; i++) { float t = i / (float)SR; d[i] = Mathf.Clamp(g(t, t / dur), -1, 1); }
        var c = AudioClip.Create(n, len, 1, SR, false); c.SetData(d, 0); clips[n] = c;
    }
    static float Sq(float ph) => (ph % 1f) < .5f ? 1 : -1;
    static float Tri(float ph) { float f = ph % 1f; return 4 * Mathf.Abs(f - .5f) - 1; }
    static float Sin(float ph) => Mathf.Sin(ph * 6.2831853f);
    static float Noise() => (float)(rng.NextDouble() * 2 - 1);
    static float Env(float p, float a = .02f) => Mathf.Min(1, p / a) * (1 - p) * (1 - p);

    static void Build()
    {
        float ph = 0, ph2 = 0, lp = 0;
        Clip("step", .06f, (t, p) => { lp += (Noise() - lp) * .3f; return lp * .5f * (1 - p); });
        Clip("click", .07f, (t, p) => { ph += 1100f / SR; return Tri(ph) * .3f * (1 - p); });
        Clip("pickup", .3f, (t, p) => { ph += (p < .4f ? 660 : 990) / SR; return Tri(ph) * .3f * Env(p, .02f); });
        Clip("setup", .5f, (t, p) => { float k = (p * 8) % 1; lp += (Noise() - lp) * .5f; return lp * .35f * (1 - k) * (k < .5f ? 1 : 0); });
        Clip("armed", .35f, (t, p) => { ph += 1320f / SR; ph2 += 1980f / SR; return (Sin(ph) + Sin(ph2) * .6f) * .2f * Env(p, .01f); });
        Clip("boing", .5f, (t, p) => { ph += (180 + 420 * Mathf.Abs(Mathf.Sin(p * 18)) * (1 - p)) / SR; return Tri(ph) * .4f * Env(p, .01f); });
        Clip("splash", .6f, (t, p) => { lp += (Noise() - lp) * (.6f - p * .5f); return lp * .5f * Env(p, .01f); });
        Clip("zap", .5f, (t, p) => { ph += (60 + 40 * Sq(p * 60)) / SR; return (Sq(ph) * .2f + Noise() * .15f) * Env(p, .01f); });
        Clip("boom", .7f, (t, p) => { ph += (90 - 60 * p) / SR; return (Sin(ph) * .5f + Noise() * .35f * (1 - p)) * Env(p, .005f); });
        Clip("fart", .55f, (t, p) => { ph += (70 + 30 * Mathf.Sin(p * 40) + Noise() * 20) / SR; return Sq(ph) * .25f * Env(p, .03f); });
        Clip("sneeze", .6f, (t, p) => { lp += (Noise() - lp) * .4f; float a = p < .6f ? 0 : 1; ph += (400 - 200 * p) / SR; return (p < .5f ? Tri(ph) * .15f * p * 2 : lp * .6f * a * (1 - p) * 2.5f); });
        Clip("scream", .6f, (t, p) => { ph += (700 + 300 * Mathf.Sin(p * 50)) / SR; return (Sq(ph) * .12f + Tri(ph * 1.01f) * .15f) * Env(p, .02f); });
        Clip("crash", .6f, (t, p) => { lp += (Noise() - lp) * .8f; ph += 70f / SR; return (lp * .45f + Sq(ph) * .15f) * Mathf.Pow(1 - p, 2); });
        Clip("grumble", .9f, (t, p) => { ph += (110 + 40 * Mathf.Sin(p * 37) + 25 * Mathf.Sin(p * 91)) / SR; float syl = Mathf.Abs(Mathf.Sin(p * 22)); return (Sq(ph) * .12f + Tri(ph) * .2f) * syl * Env(p, .03f); });
        Clip("laugh", 1.6f, (t, p) =>
        {   // canned studio audience: several voices of "ha" bursts
            float s = 0;
            for (int v = 0; v < 5; v++) { float rate = 6.5f + v * .9f, off = v * .13f; float b = Mathf.Max(0, Mathf.Sin((t + off) * rate * 6.283f)); s += b * b * Mathf.Sin(t * (220 + v * 47) * 6.283f) * .5f; }
            lp += (Noise() - lp) * .2f; return (s * .09f + lp * .25f) * Env(p, .08f);
        });
        Clip("cheer", 1.4f, (t, p) => { lp += (Noise() - lp) * .35f; return lp * .55f * Env(p, .15f); });
        Clip("spot", .3f, (t, p) => { ph += (p < .5f ? 880 : 1320) / SR; return Sq(ph) * .14f * Env(p, .01f); });
        Clip("huh", .35f, (t, p) => { ph += (180 + 120 * p) / SR; return Tri(ph) * .3f * Env(p, .05f); });
        Clip("caught", .9f, (t, p) => { lp += (Noise() - lp) * .7f; float k = (p * 9) % 1; ph += 80f / SR; return (lp * .5f + Sq(ph) * .2f) * (1 - k) * (1 - p); });
        Clip("bark", .35f, (t, p) => { ph += (300 - 150 * p) / SR; lp += (Noise() - lp) * .5f; float k = (p * 2) % 1; return (Sq(ph) * .2f + lp * .2f) * Env(k, .02f); });
        Clip("squawk", .4f, (t, p) => { ph += (1200 + 600 * Mathf.Sin(p * 30)) / SR; return Sq(ph) * .14f * Env(p, .02f); });
        Clip("radio", 1.2f, (t, p) => { float[] n = { 392, 494, 587, 494, 392, 330, 392, 494 }; ph += n[(int)(p * 8) % 8] / SR; return Sq(ph) * .12f * Env((p * 8) % 1, .05f); });
        Clip("win", 1.2f, (t, p) => { float[] n = { 523, 659, 784, 1047, 784, 1047 }; int k = Mathf.Min(5, (int)(p * 6)); ph += n[k] / SR; return (Tri(ph) * .25f + Sq(ph) * .05f) * Env((p * 6) % 1, .03f); });
        Clip("fail", 1.0f, (t, p) => { float[] n = { 392, 370, 349, 262 }; int k = Mathf.Min(3, (int)(p * 4)); ph += n[k] / SR * (k == 3 ? 1 + .02f * Mathf.Sin(t * 40) : 1); return Tri(ph) * .3f * Env((p * 4) % 1, .03f); });
        Clip("star", .35f, (t, p) => { ph += (1046 + p * 600) / SR; return Sin(ph) * .3f * Env(p, .005f); });
        Clip("tick", .05f, (t, p) => { ph += 1800f / SR; return Sq(ph) * .1f * (1 - p); });
        Clip("door", .4f, (t, p) => { ph += (120 + 60 * p) / SR; return (Tri(ph) * .25f + Noise() * .05f) * Env(p, .05f); });
        Clip("hide", .25f, (t, p) => { lp += (Noise() - lp) * .25f; return lp * .4f * Env(p, .05f); });
    }

    static AudioClip MakeMusic(int season)
    {
        // sneaky pizzicato bass + plucky melody; season 0 = suburban swing, 1 = tropical marimba, 2 = spooky waltz-ish minor
        float bpm = season == 1 ? 112 : season == 2 ? 92 : 104, beat = 60f / bpm; int bars = 8; float dur = bars * 4 * beat; int len = (int)(dur * SR);
        var d = new float[len];
        float baseHz = season == 1 ? 98f : season == 2 ? 87.31f : 110f;
        int[] bassSteps = { 0, 7, 3, 7, 0, 7, 5, 6 };   // semitones, minor/chromatic sneak
        int[] mel = { 12, -1, 15, -1, 14, 12, -1, 10, 12, -1, 7, -1, 8, 7, 6, -1 };
        float pb = 0, pm = 0; var r = new System.Random(5 + season);
        for (int i = 0; i < len; i++)
        {
            float t = i / (float)SR; int bar = (int)(t / (4 * beat)) % bars;
            float st = t / (beat / 2); int step = (int)st; float sp = st - step;
            int bs = bassSteps[(step / 2) % 8] + (bar % 4 == 3 ? 5 : 0);
            float bf = baseHz * Mathf.Pow(2, bs / 12f);
            pb += bf / SR; float bass = (step % 2 == 0 ? 1 : 0) * Tri(pb) * Mathf.Exp(-sp * 5) * .22f;
            int m = mel[(step + bar * 3) % 16]; float melo = 0;
            if (m >= 0 && bar % 2 == 1) { float mf = baseHz * 2 * Mathf.Pow(2, m / 12f); pm += mf / SR; melo = (season == 1 ? Sin(pm) : season == 2 ? Tri(pm) : Sq(pm) * .5f + Tri(pm) * .5f) * Mathf.Exp(-sp * (season == 1 ? 7 : 4)) * .09f; }
            float hat = (step % 2 == 1) ? (float)(r.NextDouble() * 2 - 1) * Mathf.Exp(-sp * 35) * .04f : 0;
            float snap = (step % 4 == 2) ? (float)(r.NextDouble() * 2 - 1) * Mathf.Exp(-sp * 18) * .07f : 0;
            float fade = Mathf.Min(1, Mathf.Min(t, dur - t) * 40);
            d[i] = (bass + melo + hat + snap) * fade;
        }
        var c = AudioClip.Create("music" + season, len, 1, SR, false); c.SetData(d, 0); return c;
    }
}

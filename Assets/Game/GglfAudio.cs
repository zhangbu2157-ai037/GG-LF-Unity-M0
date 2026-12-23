using System;
using System.Collections.Generic;
using UnityEngine;

// Native port of the game's procedural WebAudio score. Clips are synthesised
// once at runtime (no external audio assets) and played through one AudioSource.
public static class GglfAudio
{
    private const int SampleRate = 44100;
    private enum Wave { Sine, Triangle, Saw, Square }

    private sealed class Layer
    {
        public bool Noise;
        public Wave Wave;
        public float Freq, To, Dur, Vol, Delay;
        public float HighPass, LowPass;
    }

    private static readonly Dictionary<string, AudioClip> Clips = new Dictionary<string, AudioClip>();
    private static readonly Dictionary<string, double> LastPlayed = new Dictionary<string, double>();
    private static AudioSource sfx;
    private static AudioSource ambient;
    private static bool initialized;
    private static bool muted;

    public static bool Muted { get { return muted; } }

    private static Layer T(float freq, float to, Wave wave, float dur, float vol, float delay = 0)
    {
        return new Layer { Freq = freq, To = to, Wave = wave, Dur = dur, Vol = vol, Delay = delay };
    }

    private static Layer N(float dur, float vol, float hp = 0, float lp = 0, float delay = 0)
    {
        return new Layer { Noise = true, Dur = dur, Vol = vol, HighPass = hp, LowPass = lp, Delay = delay };
    }

    private static List<Layer> Build(string name)
    {
        var l = new List<Layer>();
        switch (name)
        {
            case "select": l.Add(T(520, 690, Wave.Sine, .055f, .06f)); break;
            case "place":
                l.Add(T(150, 90, Wave.Triangle, .13f, .18f));
                l.Add(N(.08f, .05f, 800, 3000));
                break;
            case "deny": l.Add(T(150, 105, Wave.Square, .11f, .08f)); break;
            case "collect":
                l.Add(T(880, 1320, Wave.Sine, .11f, .09f));
                l.Add(T(1760, 0, Wave.Sine, .09f, .035f, .045f));
                break;
            case "shot": l.Add(T(220, 140, Wave.Square, .035f, .035f)); break;
            case "beam": l.Add(T(620, 980, Wave.Sine, .07f, .05f)); break;
            case "spore": l.Add(T(280, 420, Wave.Sine, .08f, .06f)); break;
            case "bite": l.Add(T(96, 70, Wave.Saw, .06f, .045f)); break;
            case "kill":
                l.Add(N(.16f, .08f, 180, 1400));
                l.Add(T(120, 55, Wave.Triangle, .18f, .09f));
                break;
            case "unitDown": l.Add(T(210, 60, Wave.Saw, .25f, .08f)); break;
            case "leak":
                l.Add(T(70, 48, Wave.Square, .32f, .14f));
                l.Add(N(.2f, .08f, 0, 500));
                break;
            case "wave":
                l.Add(T(110, 0, Wave.Saw, .25f, .09f));
                l.Add(T(146.8f, 0, Wave.Saw, .3f, .07f, .18f));
                l.Add(N(.4f, .04f, 0, 800));
                break;
            case "clear":
                l.Add(T(392, 0, Wave.Sine, .35f, .06f));
                l.Add(T(493.88f, 0, Wave.Sine, .35f, .06f, .07f));
                l.Add(T(587.33f, 0, Wave.Sine, .35f, .06f, .14f));
                break;
            case "eat":
                l.Add(T(180, 58, Wave.Saw, .4f, .08f));
                l.Add(N(.28f, .05f, 500));
                break;
            case "eatDone":
                l.Add(T(90, 260, Wave.Square, .18f, .1f));
                l.Add(N(.25f, .1f, 0, 1200));
                break;
            case "inherit":
                l.Add(T(74, 55, Wave.Saw, .65f, .12f));
                l.Add(T(220, 440, Wave.Sine, .55f, .055f, .04f));
                l.Add(T(233, 466, Wave.Sine, .55f, .045f, .04f));
                l.Add(N(.4f, .035f, 1200));
                break;
            case "purge":
                l.Add(T(660, 1320, Wave.Sine, .3f, .07f));
                l.Add(N(.25f, .035f, 1500, 6500));
                break;
            case "emp":
                l.Add(T(1200, 180, Wave.Saw, .28f, .07f));
                l.Add(T(80, 0, Wave.Square, .32f, .07f));
                break;
            case "strike":
                l.Add(N(.6f, .2f, 0, 1800));
                l.Add(T(68, 36, Wave.Sine, .8f, .17f));
                break;
            case "overclock":
                l.Add(T(330, 990, Wave.Sine, .28f, .07f));
                l.Add(T(495, 1480, Wave.Triangle, .28f, .04f, .03f));
                break;
            case "mod":
                l.Add(T(523.25f, 0, Wave.Sine, .4f, .05f));
                l.Add(T(659.25f, 0, Wave.Sine, .4f, .05f, .05f));
                l.Add(T(783.99f, 0, Wave.Sine, .4f, .05f, .1f));
                l.Add(T(1046.5f, 0, Wave.Sine, .4f, .05f, .15f));
                break;
            case "shield":
                l.Add(T(1480, 620, Wave.Sine, .22f, .08f));
                l.Add(N(.12f, .04f, 2500));
                break;
            case "chrono":
                l.Add(T(260, 1040, Wave.Sine, .32f, .07f));
                l.Add(T(390, 1560, Wave.Sine, .28f, .035f, .04f));
                l.Add(T(1570, 520, Wave.Triangle, .22f, .04f, .08f));
                break;
            case "excise":
                l.Add(T(300, 100, Wave.Square, .12f, .06f));
                l.Add(N(.15f, .05f, 700));
                break;
            case "win":
                l.Add(T(261.63f, 0, Wave.Sine, .9f, .06f));
                l.Add(T(329.63f, 0, Wave.Sine, .9f, .06f, .12f));
                l.Add(T(392, 0, Wave.Sine, .9f, .06f, .24f));
                l.Add(T(523.25f, 0, Wave.Sine, .9f, .06f, .36f));
                l.Add(T(659.25f, 0, Wave.Sine, .9f, .06f, .48f));
                break;
            case "lose":
                l.Add(T(196, 0, Wave.Triangle, .8f, .07f));
                l.Add(T(164.81f, 0, Wave.Triangle, .8f, .07f, .18f));
                l.Add(T(130.81f, 0, Wave.Triangle, .8f, .07f, .36f));
                l.Add(T(98, 0, Wave.Triangle, .8f, .07f, .54f));
                break;
            default: return null;
        }
        return l;
    }

    private static float WaveSample(Wave wave, double phase)
    {
        double p = phase / (2 * Math.PI);
        double f = p - Math.Floor(p);
        switch (wave)
        {
            case Wave.Square: return Math.Sin(phase) >= 0 ? 1f : -1f;
            case Wave.Saw: return (float)(2 * f - 1);
            case Wave.Triangle: return (float)(2 * Math.Abs(2 * f - 1) - 1);
            default: return (float)Math.Sin(phase);
        }
    }

    private static AudioClip CreateClip(string name)
    {
        var layers = Build(name);
        if (layers == null || layers.Count == 0) return null;
        double length = 0;
        foreach (var layer in layers) length = Math.Max(length, layer.Delay + layer.Dur);
        int count = Math.Max(1, (int)Math.Ceiling(length * SampleRate) + 1);
        var buffer = new float[count];
        uint rng = 2166136261u;
        foreach (char ch in name) { rng ^= ch; rng *= 16777619u; }
        foreach (var layer in layers)
        {
            int start = Math.Max(0, (int)(layer.Delay * SampleRate));
            int n = Math.Max(1, (int)(layer.Dur * SampleRate));
            if (layer.Noise)
            {
                double lp = 0, hp = 0;
                double aLp = layer.LowPass > 0 ? 1 - Math.Exp(-2 * Math.PI * layer.LowPass / SampleRate) : 1;
                double aHp = layer.HighPass > 0 ? 1 - Math.Exp(-2 * Math.PI * layer.HighPass / SampleRate) : 0;
                for (int i = 0; i < n && start + i < count; i++)
                {
                    rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
                    float x = ((rng & 0xffffffu) / 8388608f) - 1f;
                    if (aHp > 0) { hp += (x - hp) * aHp; x = (float)(x - hp); }
                    lp += (x - lp) * aLp; x = (float)lp;
                    double t = i / (double)n;
                    double env = layer.Vol * Math.Pow(0.0001 / layer.Vol, t);
                    buffer[start + i] += (float)(env * 0.17 * x);
                }
            }
            else
            {
                double phase = 0;
                float attack = Math.Min(0.004f, layer.Dur * 0.5f);
                for (int i = 0; i < n && start + i < count; i++)
                {
                    double u = i / (double)n;
                    double freq = layer.To > 0 && Math.Abs(layer.To - layer.Freq) > 1e-4
                        ? layer.Freq * Math.Pow(layer.To / layer.Freq, u) : layer.Freq;
                    phase += 2 * Math.PI * freq / SampleRate;
                    double t = i / (double)SampleRate;
                    double env = t < attack && attack > 0
                        ? layer.Vol * t / attack
                        : layer.Vol * Math.Pow(0.0001 / layer.Vol, (t - attack) / Math.Max(1e-5, layer.Dur - attack));
                    buffer[start + i] += (float)(env * 0.17 * WaveSample(layer.Wave, phase));
                }
            }
        }
        for (int i = 0; i < count; i++) buffer[i] = Mathf.Clamp(buffer[i], -1f, 1f);
        var clip = AudioClip.Create("gg_" + name, count, 1, SampleRate, false);
        clip.SetData(buffer, 0);
        return clip;
    }

    private static AudioClip CreateAmbient()
    {
        int count = SampleRate * 4;
        var buffer = new float[count];
        for (int i = 0; i < count; i++)
        {
            double t = i / (double)SampleRate;
            double a = Math.Sin(2 * Math.PI * 55 * t) * 0.42;
            double b = WaveSample(Wave.Triangle, 2 * Math.PI * 82.41 * t) * 0.22;
            double c = Math.Sin(2 * Math.PI * 110 * t) * 0.12;
            double lfo = 1 + 0.08 * Math.Sin(2 * Math.PI * 0.09 * t);
            buffer[i] = (float)((a + b + c) * lfo / 3.0);
        }
        var clip = AudioClip.Create("gg_ambient", count, 1, SampleRate, false);
        clip.SetData(buffer, 0);
        return clip;
    }

    private static AudioClip Clip(string name)
    {
        AudioClip clip;
        if (Clips.TryGetValue(name, out clip)) return clip;
        clip = CreateClip(name);
        if (clip != null) Clips[name] = clip;
        return clip;
    }

    public static void Init(GameObject host)
    {
        if (initialized && sfx != null) return;
        initialized = true;
        muted = PlayerPrefs.GetInt("gg_lawn_muted", 0) == 1;
        var go = new GameObject("GG Procedural Audio");
        go.transform.SetParent(host.transform, false);
        sfx = go.AddComponent<AudioSource>();
        sfx.playOnAwake = false;
        sfx.spatialBlend = 0;
        sfx.volume = 1f;
        ambient = go.AddComponent<AudioSource>();
        ambient.playOnAwake = false;
        ambient.spatialBlend = 0;
        ambient.loop = true;
        ambient.clip = CreateAmbient();
        ambient.volume = muted ? 0f : 0.018f;
        ambient.Play();
    }

    public static void SetMuted(bool value)
    {
        muted = value;
        PlayerPrefs.SetInt("gg_lawn_muted", value ? 1 : 0);
        PlayerPrefs.Save();
        if (ambient != null) ambient.volume = value ? 0f : 0.018f;
    }

    public static bool ToggleMute()
    {
        SetMuted(!muted);
        return muted;
    }

    public static void Play(string name)
    {
        if (!initialized || sfx == null || muted || string.IsNullOrEmpty(name)) return;
        double throttle = name == "shot" ? .034 : name == "beam" ? .04 : name == "spore" ? .04
            : name == "bite" ? .06 : name == "prion" ? .12 : 0;
        double now = Time.unscaledTime;
        double last;
        if (throttle > 0 && LastPlayed.TryGetValue(name, out last) && now - last < throttle) return;
        LastPlayed[name] = now;
        var clip = Clip(name);
        if (clip != null) sfx.PlayOneShot(clip, 1f);
    }
}

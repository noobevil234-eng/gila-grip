using UnityEngine;

namespace Lizar
{
    // Sound effects synthesised at start-up, so the project needs no audio files.
    public static class Sfx
    {
        static AudioClip rip, swish, thump, roar, goo, chirp, beat, yowl, saw, splash, shriek, scream;
        const int SR = 22050;

        static AudioClip Make(string name, float len, System.Func<float, float, float> f)
        {
            int n = Mathf.CeilToInt(len * SR);
            var d = new float[n];
            var rnd = new System.Random(name.GetHashCode());
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                d[i] = Mathf.Clamp(f(t, (float)rnd.NextDouble() * 2f - 1f), -1f, 1f);
            }
            var c = AudioClip.Create(name, n, 1, SR, false);
            c.SetData(d, 0);
            return c;
        }

        public static void Init()
        {
            float ph = 0;
            rip = Make("rip", 0.3f, (t, n) => n * Mathf.Pow(1 - t / 0.3f, 3) * 0.7f + Mathf.Sin(2 * Mathf.PI * (420 - 1100 * t) * t) * Mathf.Exp(-t * 14) * 0.5f);
            swish = Make("swish", 0.35f, (t, n) => n * Mathf.Sin(Mathf.PI * t / 0.35f) * 0.45f);
            thump = Make("thump", 0.45f, (t, n) => Mathf.Sin(2 * Mathf.PI * (110 - 150 * t) * t) * Mathf.Exp(-t * 7) * 0.9f + n * Mathf.Exp(-t * 30) * 0.4f);
            roar = Make("roar", 1.1f, (t, n) =>
            {
                ph += 2 * Mathf.PI * (95 + 25 * Mathf.Sin(t * 9)) / SR;
                float saw = (ph / (2 * Mathf.PI)) % 1f * 2f - 1f;
                return (saw * 0.5f + n * 0.25f) * Mathf.Sin(Mathf.PI * t / 1.1f) * 0.7f;
            });
            goo = Make("goo", 0.18f, (t, n) => Mathf.Sin(2 * Mathf.PI * (600 - 2000 * t) * t) * Mathf.Exp(-t * 18) * 0.6f);
            chirp = Make("chirp", 0.3f, (t, n) => Mathf.Sin(2 * Mathf.PI * (300 + 1000 * t) * t) * Mathf.Exp(-t * 8) * 0.5f);
            float yp = 0;
            yowl = Make("yowl", 0.8f, (t, n) =>
            {
                float f = t < 0.25f ? 520 + (1150 - 520) * t / 0.25f : 1150 + (480 - 1150) * (t - 0.25f) / 0.45f;
                yp += 2 * Mathf.PI * (f + 40 * Mathf.Sin(2 * Mathf.PI * 9 * t)) / SR;
                float sw = (yp / (2 * Mathf.PI)) % 1f * 2f - 1f, env = t < 0.05f ? t / 0.05f : Mathf.Max(0, 1 - (t - 0.05f) / 0.7f);
                return sw * env * 0.35f;
            });
            float sp = 0;
            saw = Make("saw", 0.6f, (t, n) =>
            {
                sp += 2 * Mathf.PI * (t < 0.15f ? 70 + 80 * t / 0.15f : 150 - 30 * (t - 0.15f) / 0.45f) / SR;
                float sw = (sp / (2 * Mathf.PI)) % 1f * 2f - 1f, sq = Mathf.Sin(2 * Mathf.PI * 37 * t) > 0 ? 1 : -1;
                return (sw * 0.6f + sq * 0.25f + n * 0.15f) * Mathf.Sin(Mathf.PI * t / 0.6f) * 0.5f;
            });
            splash = Make("splash", 0.7f, (t, n) => n * Mathf.Pow(1 - t / 0.7f, 2) * (0.5f + 0.5f * Mathf.Exp(-t * 9)) * 0.8f);
            float shp = 0;
            shriek = Make("shriek", 2.2f, (t, n) => { shp += 2 * Mathf.PI * (1800 + 1100 * Mathf.Sin(t * 1.4f) + 160 * Mathf.Sin(t * 150)) / SR; float sw = (shp / (2 * Mathf.PI)) % 1f * 2f - 1f; return (sw * 0.5f + n * 0.12f) * Mathf.Min(1, t * 8) * Mathf.Max(0, 1 - t / 2.2f) * 0.6f; });
            scream = Resources.Load<AudioClip>("LizarScreech");   // the deer scream (Assets/Lizar/Resources/LizarScreech.mp3)
            beat = Make("beat", 0.2f, (t, n) => Mathf.Sin(2 * Mathf.PI * (70 - 100 * t) * t) * Mathf.Exp(-t * 18) * 0.9f);
        }

        static void Play(AudioClip c, Vector3 at, float vol = 1f) { if (c) AudioSource.PlayClipAtPoint(c, at, vol); }
        public static void Rip(Vector3 at) => Play(rip, at);
        public static void Swish(Vector3 at) => Play(swish, at, 0.8f);
        public static void Thump(Vector3 at) => Play(thump, at);
        public static void Roar(Vector3 at) => Play(roar, at, 0.7f);
        public static void Goo(Vector3 at) => Play(goo, at, 0.6f);
        public static void Chirp(Vector3 at) => Play(chirp, at, 0.7f);
        public static void Beat(Vector3 at) => Play(beat, at, 0.8f);
        public static void Yowl(Vector3 at) => Play(yowl, at, 0.8f);
        public static void Saw(Vector3 at) => Play(saw, at, 0.9f);
        public static void Splash(Vector3 at, float vol) => Play(splash, at, vol);
        public static void Screech(Vector3 at, float vol) => Play(scream ? scream : shriek, at, vol);
    }
}

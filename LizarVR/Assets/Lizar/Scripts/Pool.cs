using System.Collections.Generic;
using UnityEngine;

namespace Lizar
{
    // DON'T SPLASH: a very long, dim, tiled pool room. Lizards hop from float to float towards the far end.
    // Some floats sink a moment after you land on them. Touch the water and you splash.
    // The octopus is blind: it only knows where you are from the noises you make (running footsteps, jumps,
    // landings, splashes and talking), and its player sees nothing but the echoes those noises send back.
    // One grab from the octopus and you are pulled apart.
    public class PoolRoom : MonoBehaviour
    {
        public static PoolRoom I;
        public const float Wd = 9f, Z0 = 10f, Z1 = -250f, Top = 0.4f, H = 5.4f;
        public const float SwimFeet = -0.75f;          // where a floating lizard's feet hang
        public const float OctoFeet = -1.25f;          // the octopus root (its eyes end up just above the water)
        public const int EchoLayer = 30, UiLayer = 31;
        public const float RoundLength = 210f;

        public Transform root;
        public TextMesh board;

        public class Float { public Transform t; public BoxCollider col; public float x, z, sx, sz, top, ph, off, timer; public bool sinks; public int st; }
        public readonly List<Float> floats = new List<Float>();

        // ---------- placement helpers ----------
        public static bool InPoolXZ(Vector3 p) => Mathf.Abs(p.x) < Wd / 2 && p.z < Z0 && p.z > Z1;
        public static bool IsWet(Vector3 feet) => InPoolXZ(feet) && feet.y < -0.05f;
        public static bool Done(Vector3 feet) => feet.z < Z1 - 0.3f && feet.y > 0.1f;
        public Vector3 StartPoint(System.Random r = null)
        {
            float a = r != null ? (float)r.NextDouble() : Random.value, b = r != null ? (float)r.NextDouble() : Random.value;
            return new Vector3((a - 0.5f) * (Wd - 2), Top + 0.05f, Z0 + 3 + b * 8);
        }
        public Vector3 OctoStart => new Vector3(0, OctoFeet, Z0 - 28);
        public bool SupportAt(float x, float z)
        {
            if (z > Z0 || z < Z1) return true;
            foreach (var f in floats) if (f.st < 2 && Mathf.Abs(x - f.x) < f.sx / 2 && Mathf.Abs(z - f.z) < f.sz / 2) return true;
            return false;
        }

        void Awake() { I = this; }

        // ================= building =================
        System.Random rng;
        float R() => (float)rng.NextDouble();
        float R(float a, float b) => a + (b - a) * R();
        static Texture2D tileTex, noiseTex, splatTex, dripTex, handTex, cloudTex, skinTex;
        readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        Light[] lamps;
        readonly List<(Transform t, float z, bool fl, float ph, Material m)> panels = new List<(Transform, float, bool, float, Material)>();
        Material water;

        // remembered canyon lighting, restored when the pool goes away
        bool saved; Color sFog, sAmbSky, sAmbEq, sAmbGr; float sFogA, sFogB, sSun; UnityEngine.Rendering.AmbientMode sAmbMode;

        static Texture2D Tex(int w, int h, System.Func<int, int, Color> f, bool repeat = true)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[y * w + x] = f(x, y);
            t.SetPixels(px); t.Apply(true);
            t.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp; t.anisoLevel = 4;
            return t;
        }
        // blood: dark red blobs painted with a few random lobes
        static Texture2D Blood(int w, int h, int seed, System.Action<System.Func<float, float, float, float, bool>, System.Random> paint)
        {
            var px = new Color[w * h]; for (int i = 0; i < px.Length; i++) px[i] = new Color(0.35f, 0, 0.02f, 0);
            var rr = new System.Random(seed);
            bool Blob(float cx, float cy, float r, float a)
            {
                for (int y = Mathf.Max(0, (int)(cy - r * 1.3f)); y < Mathf.Min(h, (int)(cy + r * 1.3f)); y++)
                    for (int x = Mathf.Max(0, (int)(cx - r * 1.3f)); x < Mathf.Min(w, (int)(cx + r * 1.3f)); x++)
                    {
                        float ang = Mathf.Atan2(y - cy, x - cx), rad = r * (0.8f + 0.25f * Mathf.Sin(ang * 5 + cx) + 0.1f * Mathf.Sin(ang * 11 + cy));
                        float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                        if (d < rad) { var c = px[y * w + x]; c.a = Mathf.Max(c.a, a * Mathf.Clamp01((rad - d) / 3f)); c.r = 0.3f + 0.15f * (float)rr.NextDouble() * 0.3f; px[y * w + x] = c; }
                    }
                return true;
            }
            paint(Blob, rr);
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true); t.SetPixels(px); t.Apply(true); t.wrapMode = TextureWrapMode.Clamp;
            return t;
        }
        static void MakeTextures()
        {
            if (tileTex) return;
            // grimy square tiles with dark grout
            tileTex = Tex(256, 256, (x, y) =>
            {
                bool grout = x % 32 < 2 || y % 32 < 2;
                float n = WX.Hsh(x / 32, y / 32, 3) * 0.12f + WX.Hsh(x, y, 7) * 0.05f + WX.VNoise(x / 40f, y / 40f, 7) * 0.12f;
                return grout ? new Color(0.25f, 0.3f, 0.28f) : new Color(0.86f - n, 0.9f - n, 0.84f - n * 1.2f);
            });
            noiseTex = Tex(128, 128, (x, y) => { float n = 0.75f + 0.25f * WX.VNoise(x / 16f, y / 16f, 8); return new Color(n, n, n, 1); });
            splatTex = Blood(256, 256, 3, (blob, r) => { blob(128, 128, 46, 0.9f); blob(118, 140, 30, 0.95f); for (int i = 0; i < 40; i++) { float a = (float)r.NextDouble() * 6.283f, d = 50 + (float)r.NextDouble() * 70; blob(128 + Mathf.Cos(a) * d, 128 + Mathf.Sin(a) * d, 2 + (float)r.NextDouble() * 7, 0.85f); } });
            dripTex = Blood(128, 512, 5, (blob, r) => { blob(64, 470, 34, 0.9f); for (int i = 0; i < 7; i++) { float sx = 30 + (float)r.NextDouble() * 68, len = 120 + (float)r.NextDouble() * 330, wd = 3 + (float)r.NextDouble() * 4; for (float y = 0; y < len; y += 2) blob(sx, 470 - y, wd * (1 - y / len * 0.6f), 0.85f * (1 - y / len)); } });
            handTex = Blood(256, 256, 9, (blob, r) => { blob(128, 100, 42, 0.9f); for (int i = 0; i < 4; i++) for (int k = 0; k < 9; k++) blob(92 + i * 22, 140 + k * 8, 8, 0.9f); for (int k = 0; k < 6; k++) blob(175 + k * 5, 110 + k * 6, 8, 0.9f); });
            cloudTex = Blood(256, 256, 11, (blob, r) => { for (int i = 0; i < 12; i++) blob(128 + ((float)r.NextDouble() - 0.5f) * 90, 128 + ((float)r.NextDouble() - 0.5f) * 90, 30 + (float)r.NextDouble() * 40, 0.4f); });
        }

        Material TileMat(Color c, float sx, float sy)
        {
            string key = "tile" + c + sx + "_" + sy;
            if (mats.TryGetValue(key, out var m) && m) return m;
            m = new Material(GG.Lit(c, 0.55f)); m.mainTexture = tileTex; m.mainTextureScale = new Vector2(sx, sy);
            if (m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", tileTex); m.SetTextureScale("_BaseMap", new Vector2(sx, sy)); }
            mats[key] = m; return m;
        }
        static Material Tinted(Texture2D t, Color c)
        {
            var m = GG.Fx(c, false); m.mainTexture = t;
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", t);
            return m;
        }

        Transform Box(Vector3 c, Vector3 size, Material m, bool collide)
        {
            var g = GG.Prim(PrimitiveType.Cube, root, c, size, m, collide);
            return g.transform;
        }
        void Decal(Texture2D t, Vector3 pos, Quaternion rot, Vector2 size, float alpha = 1f)
        {
            var g = GG.Prim(PrimitiveType.Quad, root, pos, new Vector3(size.x, size.y, 1), Tinted(t, new Color(0.5f, 0.5f, 0.5f, alpha)));   // unlit, so keep it dark
            g.transform.rotation = rot; g.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        public void BloodCloud(Vector3 at, float size)
        {
            if (!root) return;
            Decal(cloudTex, new Vector3(at.x, 0.015f, at.z), Quaternion.Euler(90, Random.Range(0, 360f), 0), new Vector2(size, size), 0.95f);
        }

        public void Clear()
        {
            if (root) { root.gameObject.SetActive(false); Destroy(root.gameObject); root = null; }
            floats.Clear(); panels.Clear(); noises.Clear(); ears.Clear(); grabs.Clear();
            if (lamps != null) foreach (var l in lamps) if (l) l.enabled = false;
            if (saved)
            {
                RenderSettings.fogColor = sFog; RenderSettings.fogStartDistance = sFogA; RenderSettings.fogEndDistance = sFogB;
                RenderSettings.ambientMode = sAmbMode; RenderSettings.ambientSkyColor = sAmbSky; RenderSettings.ambientEquatorColor = sAmbEq; RenderSettings.ambientGroundColor = sAmbGr;
                if (RenderSettings.sun) RenderSettings.sun.intensity = sSun;
            }
            SetBlind(false);
        }

        public void Build(int seed)
        {
            Clear();
            MakeTextures();
            rng = new System.Random(seed);
            root = new GameObject("Pool Room").transform; root.SetParent(transform, false);
            float L = Z0 - Z1, cz = (Z0 + Z1) / 2;
            // dim, cold light with a red cast low down
            if (!saved)
            {
                saved = true; sFog = RenderSettings.fogColor; sFogA = RenderSettings.fogStartDistance; sFogB = RenderSettings.fogEndDistance; sAmbMode = RenderSettings.ambientMode;
                sAmbSky = RenderSettings.ambientSkyColor; sAmbEq = RenderSettings.ambientEquatorColor; sAmbGr = RenderSettings.ambientGroundColor; sSun = RenderSettings.sun ? RenderSettings.sun.intensity : 1f;
            }
            RenderSettings.fogColor = GG.Hex(0x0a1210); RenderSettings.fogStartDistance = 5f; RenderSettings.fogEndDistance = 46f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = GG.Hex(0x9fc4b8) * 0.35f; RenderSettings.ambientEquatorColor = GG.Hex(0x50605a) * 0.3f; RenderSettings.ambientGroundColor = GG.Hex(0x2a0808) * 0.4f;
            if (RenderSettings.sun) RenderSettings.sun.intensity = 0.08f;

            // basin: floor, walls, lane lines
            Box(new Vector3(0, -3.05f, cz), new Vector3(Wd, 0.1f, L), TileMat(GG.Hex(0x7f9a92), Wd / 2, L / 2), false);
            for (int s = -1; s <= 1; s += 2) Box(new Vector3(s * (Wd / 2 + 0.05f), -1.3f, cz), new Vector3(0.1f, 3.4f, L), TileMat(GG.Hex(0x8fa69e), L / 2, 1.7f), false);
            for (int i = -1; i <= 1; i++) Box(new Vector3(i * 2.2f, -2.99f, cz), new Vector3(0.25f, 0.02f, L - 4), GG.Lit(0x0f2a30), false);
            // the water: murky, with a slow-moving shimmer
            water = Tinted(noiseTex, new Color(0.07f, 0.2f, 0.19f, 0.84f)); water.mainTextureScale = new Vector2(Wd / 3, L / 3);
            var wq = GG.Prim(PrimitiveType.Quad, root, new Vector3(0, 0, cz), new Vector3(Wd, L, 1), water); wq.transform.rotation = Quaternion.Euler(90, 0, 0);
            wq.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // tiled decks at both ends, coping round the edge
            var deck = TileMat(GG.Hex(0xa9b2a4), Wd / 2, 8);
            Box(new Vector3(0, Top - 2.2f, Z0 + 8), new Vector3(Wd + 0.6f, 4.4f, 16), deck, true);
            Box(new Vector3(0, Top - 2.2f, Z1 - 8), new Vector3(Wd + 0.6f, 4.4f, 16), deck, true);
            var cop = GG.Lit(0xd8d6c8, 0.5f);
            foreach (float z in new[] { Z0 + 0.06f, Z1 - 0.06f }) GG.Prim(PrimitiveType.Cylinder, root, new Vector3(0, Top - 0.02f, z), new Vector3(0.24f, Wd / 2, 0.24f), cop, false, new Vector3(0, 0, 90));
            // walls and ceiling close in on every side; walls stop anyone walking round the pool
            var wallM = TileMat(GG.Hex(0xc3c9b8), (L + 32) / 1.5f, H / 1.5f);
            for (int s = -1; s <= 1; s += 2) Box(new Vector3(s * (Wd / 2 + 0.55f), Top + H / 2 - 2, cz), new Vector3(0.5f, H + 4, L + 32), wallM, true);
            foreach (float z in new[] { Z0 + 16.25f, Z1 - 16.25f }) Box(new Vector3(0, Top + H / 2 - 2, z), new Vector3(Wd + 1.6f, H + 4, 0.5f), TileMat(GG.Hex(0xc3c9b8), Wd / 1.5f, H / 1.5f), true);
            Box(new Vector3(0, Top + H + 0.05f, cz), new Vector3(Wd + 1.6f, 0.1f, L + 34), TileMat(GG.Hex(0x9aa294), Wd / 1.5f, (L + 32) / 1.5f), false);
            // pillars and black doorways into more pool rooms
            var pil = TileMat(GG.Hex(0xc3c9b8), 0.5f, H / 1.5f);
            for (float z = Z1 - 12; z < Z0 + 14; z += 8) for (int s = -1; s <= 1; s += 2) Box(new Vector3(s * (Wd / 2 + 0.05f), Top + H / 2, z), new Vector3(0.5f, H, 0.5f), pil, false);
            var dark = GG.Lit(0x020303, 0f);
            for (float z = Z1 - 8; z < Z0 + 12; z += 16 + rng.Next(3) * 8) for (int s = -1; s <= 1; s += 2) { if (R() < 0.35f) continue; Box(new Vector3(s * (Wd / 2 + 0.29f), Top + 1.3f, z + 4), new Vector3(0.02f, 2.6f, 1.6f), dark, false); }
            // fluorescent panels; some flicker
            for (float z = Z0 + 10; z > Z1 - 12; z -= 10)
            {
                var pm = GG.Fx(GG.Hex(0xe8fff2), false);
                var p = GG.Prim(PrimitiveType.Cube, root, new Vector3(0, Top + H - 0.03f, z), new Vector3(1.2f, 0.05f, 2.4f), pm);
                p.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                panels.Add((p.transform, z, R() < 0.3f, R() * 10, pm));
            }
            if (lamps == null)
            {
                lamps = new Light[4];
                for (int i = 0; i < 4; i++) { var l = new GameObject("Pool lamp").AddComponent<Light>(); l.type = LightType.Point; l.range = 16; l.intensity = 2.2f; l.color = GG.Hex(0xd8ffe8); l.shadows = LightShadows.None; lamps[i] = l; }
            }
            foreach (var l in lamps) l.enabled = true;
            // old blood: drips and handprints on the walls, splatters on the decks and the pool floor, clouds in the water
            for (int i = 0; i < 70; i++)
            {
                float z = Z1 - 14 + R() * (L + 28), s = R() < 0.5f ? -1 : 1, k = R();
                var wallRot = Quaternion.LookRotation(new Vector3(s, 0, 0));
                if (k < 0.35f) Decal(dripTex, new Vector3(s * (Wd / 2 + 0.29f), Top + H - 1.6f - R() * 1.4f, z), wallRot, new Vector2(0.9f + R() * 0.8f, 2.6f + R() * 1.8f));
                else if (k < 0.5f) Decal(handTex, new Vector3(s * (Wd / 2 + 0.29f), Top + 0.6f + R() * 1.4f, z), wallRot * Quaternion.Euler(0, 0, R(-30, 30)), new Vector2(0.5f, 0.5f));
                else if (k < 0.75f) Decal(splatTex, new Vector3(R(-Wd / 2 + 0.5f, Wd / 2 - 0.5f), -2.99f, z), Quaternion.Euler(90, R() * 360, 0), Vector2.one * (1.2f + R() * 2));
                else BloodCloud(new Vector3(R(-Wd / 2 + 1, Wd / 2 - 1), 0, z), 2 + R() * 3);
            }
            for (int i = 0; i < 12; i++) Decal(splatTex, new Vector3(R(-Wd / 2 + 0.5f, Wd / 2 - 0.5f), Top + 0.012f, i < 6 ? Z0 + 1 + R() * 14 : Z1 - 1 - R() * 14), Quaternion.Euler(90, R() * 360, 0), Vector2.one * (1 + R() * 1.6f));
            // bones on the bottom
            var bone = GG.Lit(0xd9d0b4, 0.2f);
            for (int i = 0; i < 26; i++)
            {
                var p = new Vector3(R(-Wd / 2 + 0.5f, Wd / 2 - 0.5f), -2.95f, Z1 + R() * L);
                if (R() < 0.3f) { GG.Prim(PrimitiveType.Sphere, root, p + Vector3.up * 0.1f, new Vector3(0.32f, 0.28f, 0.36f), bone); for (int s = -1; s <= 1; s += 2) GG.Prim(PrimitiveType.Sphere, root, p + new Vector3(s * 0.06f, 0.12f, 0.15f), Vector3.one * 0.09f, GG.Lit(0x1a1208)); }
                else GG.Prim(PrimitiveType.Capsule, root, p + Vector3.up * 0.03f, new Vector3(0.06f, 0.2f + R() * 0.2f, 0.06f), bone, false, new Vector3(90, R() * 360, 0));
            }
            // signs and the chequered exit line
            var start = GG.Text(root, new Vector3(0, 3.4f, Z0 + 15.95f), 0.06f, GG.Hex(0x9a2a2a)); start.text = "DON'T SPLASH";
            board = GG.Text(root, new Vector3(0, 3f, Z1 - 15.95f), 0.04f, GG.Hex(0x2fbf6a)); board.text = "EXIT"; board.transform.rotation = Quaternion.Euler(0, 180, 0);
            for (int i = 0; i < 18; i++) for (int j = 0; j < 2; j++) Box(new Vector3(-Wd / 2 + 0.25f + i * 0.5f, Top + 0.005f, Z1 - 0.35f - j * 0.5f), new Vector3(0.5f, 0.01f, 0.5f), GG.Lit((i + j) % 2 == 0 ? 0x111111 : 0xdddddd), false);

            // floats: rows down the pool; every row has at least one that holds, the rest might sink
            float zz = Z0 - 1.4f, px = 0; int row = 0;
            while (zz > Z1 + 2.2f)
            {
                int n = 1 + rng.Next(3), safe = rng.Next(n); float depth = 0; var xs = new List<float>();
                for (int i = 0; i < n; i++)
                {
                    float x = 0;
                    for (int t = 0; t < 20; t++) { x = i == safe ? Mathf.Clamp(px + (R() - 0.5f) * 5, -Wd / 2 + 1, Wd / 2 - 1) : (R() - 0.5f) * (Wd - 2); bool ok = true; foreach (var o in xs) if (Mathf.Abs(o - x) < 2) ok = false; if (ok) break; }
                    xs.Add(x);
                    var f = MakeFloat(x, zz, i != safe && R() < 0.55f && row > 1);
                    depth = Mathf.Max(depth, f.sz); if (i == safe) px = x;
                }
                zz -= depth / 2 + 1.2f + R() * 1.5f + 0.6f; row++;
            }
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Canyon.WorldLayer;
            Physics.SyncTransforms();
        }

        Float MakeFloat(float x, float z, bool sinks)
        {
            int kind = rng.Next(6);
            var g = new GameObject("Float").transform; g.SetParent(root, false); g.position = new Vector3(x, 0, z); g.rotation = Quaternion.Euler(0, R(-12, 12), 0);
            float sx = 1.3f, sz = 1.2f, top = 0.22f;
            int[] bright = { 0xe84a4a, 0xf2c318, 0x2f8fd8, 0x2fbf6a, 0xff7a2f, 0xd77ae0 };
            var bc = GG.Lit(bright[rng.Next(bright.Length)], 0.4f);
            switch (kind)
            {
                case 0: // raft of planks on two drums
                    sx = 1.5f; sz = 1.3f;
                    for (int i = 0; i < 5; i++) GG.Prim(PrimitiveType.Cube, g, new Vector3(-0.6f + i * 0.3f, top - 0.06f, 0), new Vector3(0.28f, 0.12f, sz), GG.Lit(i % 2 == 0 ? 0x86592f : 0x9a6a3e, 0.1f));
                    for (int s = -1; s <= 1; s += 2) GG.Prim(PrimitiveType.Cylinder, g, new Vector3(s * 0.55f, top - 0.3f, 0), new Vector3(0.32f, (sz - 0.1f) / 2, 0.32f), GG.Lit(0x6a7480, 0.5f), false, new Vector3(90, 0, 0));
                    break;
                case 1: // striped rubber ring
                    sx = sz = 1.3f; top = 0.18f;
                    for (int k = 0; k < 8; k++)
                    {
                        float a = k / 8f * Mathf.PI * 2, a2 = (k + 1) / 8f * Mathf.PI * 2, am = (a + a2) / 2;
                        GG.Prim(PrimitiveType.Capsule, g, new Vector3(Mathf.Cos(am) * 0.45f, top - 0.2f, Mathf.Sin(am) * 0.45f), new Vector3(0.4f, 0.24f, 0.4f), k % 2 == 0 ? bc : GG.Lit(0xffffff, 0.4f), false, new Vector3(90, -am * Mathf.Rad2Deg, 0));
                    }
                    break;
                case 2: // lily pad, sometimes with a flower
                    sx = sz = 1.5f; top = 0.08f;
                    GG.Prim(PrimitiveType.Cylinder, g, new Vector3(0, top - 0.03f, 0), new Vector3(1.5f, 0.03f, 1.5f), GG.Lit(0x4f9a3a, 0.3f));
                    if (R() < 0.5f) for (int k = 0; k < 6; k++) GG.Prim(PrimitiveType.Sphere, g, new Vector3(0.3f + Mathf.Cos(k) * 0.08f, top + 0.05f, -0.2f + Mathf.Sin(k) * 0.08f), new Vector3(0.12f, 0.06f, 0.24f), GG.Lit(0xf59aa6), false, new Vector3(0, k * 60, 0));
                    break;
                case 3: // crate
                    sx = sz = 1f; top = 0.5f;
                    GG.Prim(PrimitiveType.Cube, g, new Vector3(0, top - 0.4f, 0), new Vector3(0.98f, 0.8f, 0.98f), GG.Lit(0xa8743e, 0.1f));
                    foreach (float y in new[] { top - 0.12f, top - 0.68f }) { GG.Prim(PrimitiveType.Cube, g, new Vector3(0, y, 0), new Vector3(1.02f, 0.1f, 1.02f), GG.Lit(0x7a5228, 0.1f)); }
                    break;
                case 4: // foam mat
                    sx = 1.9f; sz = 0.95f; top = 0.12f;
                    GG.Prim(PrimitiveType.Cube, g, new Vector3(0, top - 0.07f, 0), new Vector3(sx, 0.14f, sz), bc);
                    break;
                default: // giant rubber duck
                    sx = 1.1f; sz = 1.5f; top = 0.5f;
                    var y1 = GG.Lit(0xffd21f, 0.5f);
                    GG.Prim(PrimitiveType.Sphere, g, new Vector3(0, 0.05f, -0.1f), new Vector3(1.0f, 0.66f, 1.4f), y1);
                    GG.Prim(PrimitiveType.Sphere, g, new Vector3(0, 0.55f, 0.45f), Vector3.one * 0.66f, y1);
                    GG.Prim(PrimitiveType.Sphere, g, new Vector3(0, 0.5f, 0.78f), new Vector3(0.32f, 0.13f, 0.45f), GG.Lit(0xff7a1a));
                    for (int s = -1; s <= 1; s += 2) GG.Prim(PrimitiveType.Sphere, g, new Vector3(s * 0.17f, 0.66f, 0.7f), Vector3.one * 0.1f, GG.Lit(0x111111));
                    break;
            }
            var col = g.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0, (top - 0.5f) / 2, 0); col.size = new Vector3(sx, top + 0.5f, sz);
            var f = new Float { t = g, col = col, x = x, z = z, sx = sx, sz = sz, top = top, sinks = sinks, ph = R() * 6.28f };
            floats.Add(f);
            return f;
        }

        // ================= every frame =================
        void Update()
        {
            if (!root) return;
            var gm = GameManager.I; if (gm == null || gm.player == null) return;
            float dt = Time.deltaTime, tt = Time.time;
            water.mainTextureOffset = new Vector2(Mathf.Sin(tt * 0.07f) * 0.3f, tt * 0.02f);
            // floats bob; the trick ones wobble, sink, then come back up
            foreach (var f in floats)
            {
                if (f.sinks)
                {
                    if (f.st == 0 && SomeoneOn(f, gm)) { f.st = 1; f.timer = 0.45f; }
                    if (f.st > 0) { f.timer -= dt; if (f.timer <= 0) { f.st = f.st == 4 ? 0 : f.st + 1; f.timer = f.st == 1 ? 0.45f : f.st == 2 ? 1f : f.st == 3 ? 3.5f : f.st == 4 ? 1.4f : 0; if (f.st == 2) SplashFx(new Vector3(f.x, 0, f.z), 0.6f); } }
                    float k = f.st == 2 ? 1 - f.timer / 1f : f.st == 3 ? 1 : f.st == 4 ? f.timer / 1.4f : 0;
                    f.off = -1.3f * k * k;
                }
                float wob = f.st == 1 ? Mathf.Sin(tt * 40) * 3f : 0;
                f.t.position = new Vector3(f.x, 0.03f * Mathf.Sin(tt * 1.6f + f.ph) + f.off, f.z);
                f.t.rotation = Quaternion.Euler(1.5f * Mathf.Sin(tt * 1.4f + f.ph) + wob, f.t.eulerAngles.y, 1.8f * Mathf.Sin(tt * 1.2f + f.ph) + wob);
            }
            // lights hop along to the panels nearest you; flickering panels stutter
            float cz = gm.player.transform.position.z;
            panels.Sort((a, b) => Mathf.Abs(a.z - cz).CompareTo(Mathf.Abs(b.z - cz)));
            for (int i = 0; i < panels.Count; i++)
            {
                var p = panels[i]; bool off = p.fl && Mathf.Sin(tt * 0.9f + p.ph) > 0.7f && Random.value < 0.5f;
                GG.SetColor(p.m, off ? GG.Hex(0x1a2420) : GG.Hex(0xe8fff2));
                if (i < lamps.Length) { lamps[i].enabled = !blind; lamps[i].transform.position = new Vector3(0, Top + H - 0.4f, p.z); lamps[i].intensity = off ? 0.25f : 2.2f; }
            }
            Ears(gm, dt);
            Talk(gm, dt);
            GrabStep(gm, dt);
            FxStep(dt);
            bool meOcto = gm.player.IsMonster && gm.player.Kind == MonsterKind.Octopus && gm.player.Alive;
            SetBlind(meOcto);
            ScreechStep(gm, dt);
            EchoStep(dt);
            HeardT -= dt;
        }

        bool SomeoneOn(Float f, GameManager gm)
        {
            foreach (var v in gm.victims)
            {
                if (v == null || !v.Alive) continue; var feet = v.Position - Vector3.up * 0.5f;
                if (Mathf.Abs(feet.x - f.x) < f.sx / 2 + 0.15f && Mathf.Abs(feet.z - f.z) < f.sz / 2 + 0.15f && feet.y - f.top > -0.2f && feet.y - f.top < 0.35f) return true;
            }
            return false;
        }

        // ================= noise =================
        public struct Noise { public Vector3 p; public float t, hear; public int kind; public IVictim who; }
        public const int NStep = 0, NLand = 1, NJump = 2, NSplash = 3, NTalk = 4, NSwing = 5, NScreech = 6;
        static readonly float[] EchoR = { 3f, 4f, 3.5f, 7.5f, 5.5f, 3.5f, 16f };
        static readonly float[] HearR = { 6f, 5f, 3.5f, 60f, 20f, 0f, 0f };
        public readonly List<Noise> noises = new List<Noise>();
        class Ear { public Vector3 last; public bool init; public float vy, stepT, chatT = -1, talkLeft, echoT; public float wetT = 9, noiseT = 9; public bool talking; }
        readonly Dictionary<IVictim, Ear> ears = new Dictionary<IVictim, Ear>();
        public float HeardT;   // the local octopus just heard something: it swims much faster for a moment
        public float WetT(IVictim v) => ears.TryGetValue(v, out var e) ? e.wetT : 9;
        public float NoiseT(IVictim v) => ears.TryGetValue(v, out var e) ? e.noiseT : 9;

        void MakeNoise(IVictim v, int kind)
        {
            var feet = v.Position - Vector3.up * 0.5f;
            if (ears.TryGetValue(v, out var e)) e.noiseT = 0;
            noises.Add(new Noise { p = feet, t = Time.time, hear = HearR[kind], kind = kind, who = v });
            if (noises.Count > 30) noises.RemoveAt(0);
            var gm = GameManager.I;
            if (blind && GG.Flat(feet, gm.player.transform.position) < HearR[kind] * 1.6f) { HeardT = 1.6f; Echo(feet, EchoR[kind], kind); }
        }

        // footsteps, jumps, landings and splashes, worked out from how each lizard moves
        void Ears(GameManager gm, float dt)
        {
            foreach (var v in gm.victims)
            {
                if (v == null) continue;
                if (!ears.TryGetValue(v, out var e)) { e = new Ear(); ears[v] = e; }
                var feet = v.Position - Vector3.up * 0.5f;
                bool wet = IsWet(feet) && v.Alive && !Held(v);
                if (wet && e.wetT >= 0.25f) { SplashFx(feet, 1f); Sfx.Splash(feet, ReferenceEquals(v, gm.player) ? 1f : 0.6f); MakeNoise(v, NSplash); }
                e.wetT = wet ? 0 : e.wetT + dt; e.noiseT += dt;
                if (wet && Random.value < dt * 2) Ring(feet, 0.2f, 0.8f, 0.7f, new Color(1, 1, 1, 0.5f), false);
                if (!e.init) { e.last = feet; e.init = true; continue; }
                if (v.Alive && !wet && !Held(v) && dt > 0)
                {
                    float hv = GG.Flat(feet, e.last) / dt, vy = (feet.y - e.last.y) / dt;
                    if (e.vy < -2.2f && vy > -0.6f) MakeNoise(v, NLand);
                    else if (e.vy < 1f && vy > 2.6f) MakeNoise(v, NJump);
                    else if (hv > 4.8f && Mathf.Abs(vy) < 0.8f && (e.stepT -= dt) <= 0) { e.stepT = 0.38f; MakeNoise(v, NStep); }
                    e.vy = e.vy * 0.5f + vy * 0.5f;
                }
                e.last = feet;
            }
        }
        // voices: players by their microphones (voice chat), bots mutter now and then
        void Talk(GameManager gm, float dt)
        {
            foreach (var v in gm.victims)
            {
                if (v == null || !v.Alive || !ears.TryGetValue(v, out var e)) continue;
                if (Done(v.Position - Vector3.up * 0.5f)) continue;
                bool t;
                if (ReferenceEquals(v, gm.player)) t = Voice.MyTalking && !Voice.Muted;
                else if (v is RemoteAvatar ra) t = ra.st != null && ra.st.talking;
                else
                {
                    // bots: quiet for a while, then a mutter or a whimper for most of a second
                    if (e.chatT < 0 && e.talkLeft <= 0) e.chatT = 4 + Random.value * 12;
                    if (e.talkLeft > 0) e.talkLeft -= dt; else if ((e.chatT -= dt) <= 0) { e.talkLeft = 0.8f; e.chatT = 8 + Random.value * 16; }
                    t = e.talkLeft > 0;
                }
                e.talking = t;
                if (t && (e.echoT -= dt) <= 0) { e.echoT = 0.6f; MakeNoise(v, NTalk); }
            }
        }
        public bool Talking(IVictim v) => ears.TryGetValue(v, out var e) && e.talking;

        // ================= swimming =================
        // keeps a lizard afloat with its head out; returns true while it is in the water
        public static bool Swim(Transform body, CharacterController cc, ref Vector3 vel, float dt)
        {
            var p = body.position;
            if (!InPoolXZ(p) || p.y > -0.05f) return false;
            if (p.y < SwimFeet)
            {
                float up = (SwimFeet - p.y) * Mathf.Min(1, dt * 7);
                if (cc && cc.enabled) cc.Move(Vector3.up * up); else body.position += Vector3.up * up;
                if (vel.y < 0) vel.y *= Mathf.Exp(-10 * dt);
            }
            Vector2 hv = new Vector2(vel.x, vel.z);
            if (hv.magnitude > 1.7f) { hv = hv.normalized * 1.7f; vel.x = hv.x; vel.z = hv.y; }
            return true;
        }

        // ================= splashes =================
        class Drop { public Transform t; public Vector3 v; public float life; }
        class RingFx { public Transform t; public Material m; public float life, L, r0, r1; public Color c; }
        readonly List<Drop> drops = new List<Drop>();
        readonly List<RingFx> rings = new List<RingFx>();
        static Mesh ringMesh;
        static Mesh RingMesh()
        {
            if (ringMesh) return ringMesh;
            var m = new Mesh(); var v = new List<Vector3>(); var t = new List<int>(); int n = 48;
            for (int i = 0; i <= n; i++) { float a = i / (float)n * Mathf.PI * 2; v.Add(new Vector3(Mathf.Cos(a) * 0.92f, 0, Mathf.Sin(a) * 0.92f)); v.Add(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a))); }
            for (int i = 0; i < n; i++) { int a = i * 2; t.Add(a); t.Add(a + 2); t.Add(a + 1); t.Add(a + 1); t.Add(a + 2); t.Add(a + 3); }
            m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); return ringMesh = m;
        }
        public void SplashFx(Vector3 at, float big)
        {
            int n = Mathf.RoundToInt(14 * big);
            for (int i = 0; i < n; i++)
            {
                var d = drops.Find(x => x.life <= 0);
                if (d == null) { if (drops.Count > 160) break; d = new Drop { t = GG.Prim(PrimitiveType.Sphere, transform, Vector3.zero, Vector3.one * 0.1f, GG.Fx(new Color(0.85f, 0.95f, 1f, 0.85f))).transform }; d.t.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; drops.Add(d); }
                float a = Random.value * Mathf.PI * 2, s = (0.6f + Random.value * 1.6f) * big;
                d.t.position = new Vector3(at.x + Mathf.Cos(a) * 0.2f, 0.05f, at.z + Mathf.Sin(a) * 0.2f); d.v = new Vector3(Mathf.Cos(a) * s, 2 + Random.value * 3 * big, Mathf.Sin(a) * s);
                d.life = 1; d.t.gameObject.SetActive(true); d.t.localScale = Vector3.one * 0.1f * (0.7f + Random.value * big);
            }
            Ring(at, 0.3f, 2.2f * big, 1.1f, new Color(1, 1, 1, 0.6f), false); Ring(at, 0.1f, 1.2f * big, 0.8f, new Color(1, 1, 1, 0.6f), false);
        }
        void Ring(Vector3 at, float r0, float r1, float life, Color c, bool echo)
        {
            var r = rings.Find(x => x.life <= 0 && (x.t.gameObject.layer == EchoLayer) == echo);
            if (r == null)
            {
                if (rings.Count > 60) return;
                var g = new GameObject(echo ? "EchoRing" : "Ring"); g.transform.SetParent(transform, false);
                g.AddComponent<MeshFilter>().sharedMesh = RingMesh();
                var mr = g.AddComponent<MeshRenderer>(); var m = echo ? EchoMat() : GG.Fx(c, false); mr.sharedMaterial = m; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                g.layer = echo ? EchoLayer : 0;
                r = new RingFx { t = g.transform, m = m }; rings.Add(r);
            }
            r.t.position = new Vector3(at.x, 0.03f, at.z); r.r0 = r0; r.r1 = r1; r.L = r.life = life; r.c = c; r.t.gameObject.SetActive(true);
        }
        void FxStep(float dt)
        {
            foreach (var d in drops)
            {
                if (d.life <= 0) continue; d.life -= dt; d.v.y -= 9.8f * dt; d.t.position += d.v * dt;
                if (d.t.position.y < 0 || d.life <= 0) { d.life = 0; d.t.gameObject.SetActive(false); }
            }
            foreach (var r in rings)
            {
                if (r.life <= 0) continue; r.life -= dt; float k = 1 - r.life / r.L;
                r.t.localScale = Vector3.one * (r.r0 + (r.r1 - r.r0) * Mathf.Sqrt(k));
                bool echo = r.t.gameObject.layer == EchoLayer;
                GG.SetColor(r.m, echo ? r.c * (1 - k) : new Color(r.c.r, r.c.g, r.c.b, r.c.a * (1 - k)));
                if (r.life <= 0) r.t.gameObject.SetActive(false);
            }
        }

        // ================= blindness and echoes (for whoever plays the octopus) =================
        bool blind; int savedMask; Color savedBg; CameraClearFlags savedClear;
        public bool Blind => blind;
        void SetBlind(bool on)
        {
            var gm = GameManager.I; var cam = gm && gm.player ? gm.player.Cam : null;
            if (on == blind || cam == null) { if (!on && blind && cam == null) blind = false; return; }
            blind = on;
            if (on) { savedMask = cam.cullingMask; savedBg = cam.backgroundColor; savedClear = cam.clearFlags; cam.cullingMask = (1 << EchoLayer) | (1 << UiLayer); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; }
            else { cam.cullingMask = savedMask; cam.backgroundColor = savedBg; cam.clearFlags = savedClear; foreach (var g in ghosts) Kill(g); ghosts.Clear(); }
        }

        static Shader unlit;
        static Material EchoMat()
        {
            if (GG.echoMat) return new Material(GG.echoMat);
            if (!unlit) unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            return unlit ? new Material(unlit) : GG.Fx(Color.cyan, false);
        }
        static Material fillMat;
        static Material FillMat()
        {
            if (fillMat) return fillMat;
            fillMat = EchoMat(); GG.SetColor(fillMat, Color.black); fillMat.renderQueue = 1990;
            return fillMat;
        }
        // an outline: the back faces of a slightly bigger copy, glowing, around a black copy of the shape
        static Material HullMat(Color c)
        {
            var m = EchoMat(); GG.SetColor(m, c);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 1f);    // draw back faces only
            m.renderQueue = 2010;
            return m;
        }

        class Ghost { public Transform root; public Material m; public Color c; public float life, L; public object key; public List<Mesh> owned = new List<Mesh>(); }
        void Kill(Ghost g) { if (g.root) Destroy(g.root.gameObject); foreach (var m in g.owned) if (m) Destroy(m); if (g.m) Destroy(g.m); }
        readonly List<Ghost> ghosts = new List<Ghost>();

        // a snapshot of something (a lizard or a float) as a glowing outline that fades
        void Snapshot(object key, Transform src, Color c, float life)
        {
            if (src == null) return;
            var old = ghosts.Find(g => ReferenceEquals(g.key, key));
            if (old != null) { Kill(old); ghosts.Remove(old); }
            var root = new GameObject("Echo").transform; root.gameObject.layer = EchoLayer;
            var hull = HullMat(c); var owned = new List<Mesh>();
            foreach (var mf in src.GetComponentsInChildren<MeshFilter>())
            {
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr == null || !mr.enabled || !mf.gameObject.activeInHierarchy || mf.sharedMesh == null || mf.GetComponent<TextMesh>()) continue;
                // the lizard's skin is reshaped every frame: copy it so the snapshot keeps this pose
                var mesh = mf.sharedMesh;
                if (mesh.vertexCount > 600 && mesh.isReadable) { mesh = Instantiate(mesh); owned.Add(mesh); }
                for (int k = 0; k < 2; k++)
                {
                    var g = new GameObject(k == 0 ? "Fill" : "Edge"); g.layer = EchoLayer; g.transform.SetParent(root, false);
                    g.transform.SetPositionAndRotation(mf.transform.position, mf.transform.rotation);
                    g.transform.localScale = mf.transform.lossyScale * (k == 0 ? 1f : 1.07f);
                    g.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = k == 0 ? FillMat() : hull; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                }
            }
            ghosts.Add(new Ghost { root = root, m = hull, c = c, life = life, L = life, key = key, owned = owned });
        }

        public void Echo(Vector3 at, float radius, int kind)
        {
            if (!blind) return;
            var gm = GameManager.I;
            Color rc = kind == NScreech ? GG.Hex(0xff5ad2) : kind == NTalk ? GG.Hex(0xffd27a) : kind == NStep || kind == NSwing ? GG.Hex(0x5f9fb0) : GG.Hex(0x8ff4ff);
            Ring(at, 0.3f, radius, 1.1f, rc, true);
            foreach (var f in floats) { float d = GG.Flat(f.t.position, at); if (d < radius) Snapshot(f, f.t, GG.Hex(0x4f8f9a), 1.6f + 1.2f * (1 - d / radius)); }
            foreach (var v in gm.victims)
            {
                if (v == null || !v.Alive || ReferenceEquals(v, gm.player)) continue;
                var feet = v.Position - Vector3.up * 0.5f; if (GG.Flat(feet, at) > radius + 1) continue;
                var c = v as Component; if (c == null) continue;
                Snapshot(v, c.transform, WetT(v) < 0.8f ? GG.Hex(0xff5a5a) : GG.Hex(0x8ff4ff), 2.4f);
            }
        }
        void EchoStep(float dt)
        {
            for (int i = ghosts.Count - 1; i >= 0; i--)
            {
                var g = ghosts[i]; g.life -= dt; float k = Mathf.Clamp01(g.life / g.L);
                GG.SetColor(g.m, g.c * (k * k));
                if (g.life <= 0) { Kill(g); ghosts.RemoveAt(i); }
            }
        }

        // ================= screech: shows everything nearby for 5 seconds, 45 second cooldown =================
        public float screechT, screechCD; float screechP;
        public bool Screech()
        {
            var gm = GameManager.I;
            if (screechCD > 0 || gm.roundOver) return false;
            screechCD = 45; screechT = 5; screechP = 0;
            Sfx.Screech(gm.player.transform.position, 1f);
            gm.EmitEvent(NetEvent.Screech, gm.player.transform.position, Vector3.up);
            return true;
        }
        void ScreechStep(GameManager gm, float dt)
        {
            screechCD -= dt;
            if (screechT > 0) { screechT -= dt; if ((screechP -= dt) <= 0) { screechP = 0.45f; Echo(gm.player.transform.position, EchoR[NScreech], NScreech); } }
        }

        // ================= grabs =================
        // the octopus wraps a lizard, lifts it out of the water and pulls it apart, one part at a time.
        // Whoever made the grab (the octopus player, or the host for the AI octopus) does the ripping;
        // whoever owns the victim's body lifts it.
        class Grab { public IVictim v; public float t; public int n; public bool authority; }
        readonly List<Grab> grabs = new List<Grab>();
        static readonly (float, Part)[] Rips = { (0.5f, Part.ArmL), (0.68f, Part.ArmR), (0.86f, Part.LegL), (1.04f, Part.LegR), (1.2f, Part.Tail), (1.4f, Part.Head) };
        public bool Held(IVictim v) { foreach (var g in grabs) if (ReferenceEquals(g.v, v)) return true; return false; }
        public bool Busy => grabs.Count > 0;
        public IVictim Victim => grabs.Count > 0 ? grabs[0].v : null;
        public float GrabTime => grabs.Count > 0 ? grabs[0].t : 0;

        public void StartGrab(IVictim v, bool authority)
        {
            if (v == null || !v.Alive || Held(v)) return;
            grabs.Add(new Grab { v = v, authority = authority });
            SplashFx(v.Position, 1.6f); Sfx.Roar(v.Position);
        }
        void GrabStep(GameManager gm, float dt)
        {
            var mt = gm.MonsterTransform;
            for (int i = grabs.Count - 1; i >= 0; i--)
            {
                var g = grabs[i]; g.t += dt;
                Vector3 o = mt ? mt.position : g.v.Position, fwd = mt ? mt.forward : Vector3.forward; fwd.y = 0; fwd = fwd.sqrMagnitude > 1e-3f ? fwd.normalized : Vector3.forward;
                float lift = Mathf.Min(1, g.t / 0.45f);
                Vector3 hold = new Vector3(o.x, 0.3f + 1.5f * lift + 0.05f * Mathf.Sin(g.t * 30), o.z) + fwd * 1.3f;
                if (ReferenceEquals(g.v, gm.player)) { if (gm.player.Alive) gm.player.HeldAt = hold; }
                else if (g.v is LizardBot b && NetHub.IsHost) b.HeldAt = hold;
                while (g.n < Rips.Length && g.t >= Rips[g.n].Item1)
                {
                    var part = Rips[g.n].Item2; g.n++;
                    Sfx.Rip(hold); Gore.Spray(hold, Random.onUnitSphere, 16);
                    if (g.n % 2 == 1) BloodCloud(hold, 2.5f + Random.value * 2);
                    if (g.authority) g.v.Rip(part, part == Part.Head ? "was pulled apart by the octopus!" : null);
                }
                if (g.t > 1.8f)
                {
                    if (ReferenceEquals(g.v, gm.player)) gm.player.HeldAt = null;
                    else if (g.v is LizardBot bb) bb.HeldAt = null;
                    SplashFx(hold, 0.8f); grabs.RemoveAt(i);
                }
            }
        }

        void OnDestroy() { if (lamps != null) foreach (var l in lamps) if (l) Destroy(l.gameObject); }
    }
}

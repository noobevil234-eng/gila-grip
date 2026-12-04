using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Lizar
{
    // High-quality rendering: sharper eyes, 4x MSAA, soft sun shadows, HDR with bloom and filmic tone mapping,
    // a painted sky dome with sun and clouds, distant buttes on the horizon, and the web game's
    // generated rock and sand textures with normal maps.
    public static class Quality
    {
        public static bool Ultra = true;

        public static void Setup(Light sun)
        {
            GG.Shadows = Ultra ? ShadowCastingMode.On : ShadowCastingMode.Off;
            sun.shadows = Ultra ? LightShadows.Soft : LightShadows.None;
            sun.shadowStrength = 0.75f; sun.shadowBias = 0.03f; sun.shadowNormalBias = 0.3f;
            if (!Ultra) return;
            // tune a copy of the project's URP asset, so the asset on disk is never changed
            if (GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                var a = Object.Instantiate(urp);
                a.msaaSampleCount = 4;
                a.supportsHDR = true;
                a.shadowDistance = 70f;
                a.shadowCascadeCount = 2;
                a.renderScale = 1f;
                QualitySettings.renderPipeline = a;
            }
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            UnityEngine.XR.XRSettings.eyeTextureResolutionScale = 1.3f;   // sharper image in the headset
        }

        public static void PostFX(Camera cam)
        {
            if (!Ultra) return;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.renderShadows = true;
            var go = new GameObject("PostFX");
            var vol = go.AddComponent<Volume>(); vol.isGlobal = true; vol.priority = 10;
            var prof = ScriptableObject.CreateInstance<VolumeProfile>(); vol.sharedProfile = prof;
            var tm = prof.Add<Tonemapping>(true); tm.mode.Override(TonemappingMode.ACES);
            var bl = prof.Add<Bloom>(true); bl.intensity.Override(0.45f); bl.threshold.Override(1.05f); bl.scatter.Override(0.6f); bl.tint.Override(new Color(1f, 0.9f, 0.78f));
            var ca = prof.Add<ColorAdjustments>(true); ca.postExposure.Override(0.35f); ca.contrast.Override(10f); ca.saturation.Override(12f);
            var wb = prof.Add<WhiteBalance>(true); wb.temperature.Override(8f);
            var vg = prof.Add<Vignette>(true); vg.intensity.Override(0.16f); vg.smoothness.Override(0.5f);
        }

        // ---------- textures from the web game ----------
        static Texture2D rockA, rockN, sandA, sandN;
        static float RockH(float u, float v)
        {
            float n = WX.Fbm(u * 8, v * 8, 8, 5), st = 0.5f + 0.5f * Mathf.Sin((v * 7 + n * 0.9f) * Mathf.PI * 2);
            float cr = Mathf.Abs(WX.Fbm(u * 4 + 3, v * 4, 4, 3) - 0.5f) < 0.025f ? -0.35f : 0;
            return n * 0.65f + st * 0.3f + cr;
        }
        static float SandH(float u, float v)
        {
            float n = WX.Fbm(u * 16, v * 16, 16, 4), rip = 0.5f + 0.5f * Mathf.Sin((u * 9 + WX.Fbm(u * 3, v * 3, 3, 2) * 1.4f) * Mathf.PI * 2);
            return n * 0.55f + rip * 0.45f;
        }
        static void Make()
        {
            if (rockA) return;
            int N = Ultra ? 512 : 256;
            rockA = WX.DetailMap(N, N, (u, v) => 0.7f + 0.32f * Mathf.Clamp01(RockH(u, v)));
            rockN = WX.NormalMap(N, N, RockH, Ultra ? 9f : 6f);
            sandA = WX.DetailMap(N, N, (u, v) => 0.86f + 0.16f * SandH(u, v));
            sandN = WX.NormalMap(N, N, SandH, Ultra ? 5f : 3f);
        }

        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        public static Material Rock(Color c, float tile = 1.5f) => Tex("rock", c, tile);
        public static Material Sand(Color c, float tile = 28f) => Tex("sand", c, tile);
        static Material Tex(string kind, Color c, float tile)
        {
            string key = kind + c + tile;
            if (mats.TryGetValue(key, out var m) && m) return m;
            Make();
            m = new Material(GG.Lit(c, kind == "rock" ? 0.07f : 0.03f));
            m.mainTexture = kind == "rock" ? rockA : sandA;
            m.mainTextureScale = Vector2.one * tile;
            WX.Bump(m, kind == "rock" ? rockN : sandN, kind == "rock" ? 1.3f : 0.8f);
            m.enableInstancing = true;
            mats[key] = m;
            return m;
        }

        // ---------- sky dome, sun, clouds and distant scenery ----------
        public static void Sky(Transform parent, Vector3 sunDir, int seed)
        {
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            // gradient dome with a warm glow round the sun
            var mesh = new Mesh { name = "SkyDome" };
            int ws = 64, hs = 32; var v = new List<Vector3>(); var col = new List<Color>(); var tri = new List<int>();
            Color top = GG.Hex(0x4f86d0), hor = GG.Hex(0xffcf9e), glow = GG.Hex(0xfff0d0);
            for (int y = 0; y <= hs; y++)
                for (int x = 0; x <= ws; x++)
                {
                    float th = y / (float)hs * Mathf.PI, ph = x / (float)ws * Mathf.PI * 2;
                    var d = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                    float k = Mathf.Clamp01(d.y);
                    var c = Color.Lerp(hor, top, Mathf.Pow(k, 0.45f));
                    c = Color.Lerp(c, glow, Mathf.Pow(Mathf.Max(0, Vector3.Dot(d, sunDir)), 8) * 0.6f);
                    if (d.y < 0) c = hor * 0.95f;
                    v.Add(d * 280f); col.Add(new Color(c.r, c.g, c.b, 1));
                }
            for (int y = 0; y < hs; y++) for (int x = 0; x < ws; x++) { int a = y * (ws + 1) + x, b = a + ws + 1; tri.Add(a); tri.Add(b); tri.Add(a + 1); tri.Add(b); tri.Add(b + 1); tri.Add(a + 1); }
            mesh.SetVertices(v); mesh.SetColors(col); mesh.SetTriangles(tri, 0); mesh.RecalculateBounds();
            var dome = new GameObject("Sky"); dome.transform.SetParent(parent, false);
            dome.AddComponent<MeshFilter>().sharedMesh = mesh;
            var dr = dome.AddComponent<MeshRenderer>(); dr.sharedMaterial = GG.Fx(Color.white); dr.shadowCastingMode = ShadowCastingMode.Off; dr.receiveShadows = false;
            // sun disc (bright enough to bloom)
            var sun = WX.Part(WX.SGe, GG.Fx(new Color(1f, 0.97f, 0.88f)), parent, WX.U(sunDir * 260f), Vector3.one * 9f);
            sun.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            // puffy clouds
            var cm = GG.Fx(new Color(1f, 0.97f, 0.93f, 0.92f));
            for (int i = 0; i < 14; i++)
            {
                float a = R() * Mathf.PI * 2, rr = 150 + R() * 90, y = 70 + R() * 40;
                var c = new GameObject("Cloud").transform; c.SetParent(parent, false); c.localPosition = new Vector3(Mathf.Cos(a) * rr, y, Mathf.Sin(a) * rr);
                for (int k = 0; k < 5; k++)
                {
                    var p = WX.Part(WX.SG, cm, c, Vector3.zero, new Vector3(14 + R() * 12, 4 + R() * 3, 9 + R() * 8));
                    p.localPosition = new Vector3((k - 2) * 8 + R() * 3, R() * 3, R() * 6);
                    p.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                }
            }
            // distant buttes and mesas all round the horizon
            int[] strata = { 0xc4623a, 0xd98a55, 0xa9482c, 0xe3a872, 0xb85a36 };
            for (int i = 0; i < 26; i++)
            {
                float a = i / 26f * Mathf.PI * 2 + R() * 0.2f, rr = 90 + R() * 70, h = 14 + R() * 26, w = 10 + R() * 18;
                var b = new GameObject("Butte").transform; b.SetParent(parent, false); b.localPosition = new Vector3(Mathf.Cos(a) * rr, -1, Mathf.Sin(a) * rr);
                int bands = 4; float yy = 0;
                for (int k = 0; k < bands; k++)
                {
                    float bh = h / bands;
                    var p = GG.Prim(R() < 0.5f ? PrimitiveType.Cube : PrimitiveType.Cylinder, b, new Vector3(0, yy + bh / 2, 0), new Vector3(w * (1 - k * 0.06f), bh, w * 0.8f * (1 - k * 0.06f)), Rock(GG.Hex(strata[rng.Next(strata.Length)]), 3f));
                    p.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                    yy += bh;
                }
            }
        }
    }
}

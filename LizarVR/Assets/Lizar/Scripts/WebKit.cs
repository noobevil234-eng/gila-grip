using System;
using System.Collections.Generic;
using UnityEngine;

namespace Lizar
{
    // Tools for rebuilding the web game's models in Unity.
    // Shapes are described in the web game's coordinates (right-handed, models face -Z) and
    // mirrored into Unity's (left-handed, models face +Z) when they become meshes and transforms,
    // so the numbers copied from the web game stay exactly the same.
    public static class WX
    {
        public static Vector3 U(Vector3 p) => new Vector3(p.x, p.y, -p.z);
        public static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        // a web Euler rotation (XYZ) as a Unity transform rotation
        public static Quaternion Q(float x, float y, float z) =>
            Quaternion.AngleAxis(-x * Mathf.Rad2Deg, Vector3.right) * Quaternion.AngleAxis(-y * Mathf.Rad2Deg, Vector3.up) * Quaternion.AngleAxis(z * Mathf.Rad2Deg, Vector3.forward);
        public static Quaternion Q(Vector3 e) => Q(e.x, e.y, e.z);
        // the same with order ZXY
        public static Quaternion Qzxy(float x, float y, float z) =>
            Quaternion.AngleAxis(z * Mathf.Rad2Deg, Vector3.forward) * Quaternion.AngleAxis(-x * Mathf.Rad2Deg, Vector3.right) * Quaternion.AngleAxis(-y * Mathf.Rad2Deg, Vector3.up);
        // a web rotation used on web-space numbers (no mirroring), for building geometry
        public static Quaternion QW(float x, float y, float z) =>
            Quaternion.AngleAxis(x * Mathf.Rad2Deg, Vector3.right) * Quaternion.AngleAxis(y * Mathf.Rad2Deg, Vector3.up) * Quaternion.AngleAxis(z * Mathf.Rad2Deg, Vector3.forward);

        // two-bone IK in Unity space: turn 'upper' and then 'lower' so the tip reaches the target, elbow toward 'pole'
        public static void TwoBone(Transform upper, Transform lower, Func<Vector3> tip, Vector3 target, Vector3 pole)
        {
            Vector3 S = upper.position, E0 = lower.position, H0 = tip();
            float L1 = Vector3.Distance(S, E0), L2 = Vector3.Distance(E0, H0);
            if (L1 < 1e-4f || L2 < 1e-4f) return;
            Vector3 d = target - S; float D = Mathf.Clamp(d.magnitude, Mathf.Abs(L1 - L2) + 0.001f, (L1 + L2) * 0.999f); d = d.normalized;
            Vector3 bend = pole - d * Vector3.Dot(pole, d); if (bend.sqrMagnitude < 1e-6f) bend = Vector3.down; bend.Normalize();
            float a = Mathf.Clamp((L1 * L1 + D * D - L2 * L2) / (2 * L1 * D), -1, 1);
            Vector3 E = S + d * (L1 * a) + bend * (L1 * Mathf.Sqrt(1 - a * a));
            upper.rotation = Quaternion.FromToRotation(E0 - S, E - S) * upper.rotation;
            Vector3 Ep = lower.position, Hp = tip();
            lower.rotation = Quaternion.FromToRotation(Hp - Ep, S + d * D - Ep) * lower.rotation;
        }

        // a quaternion worked out with web-space numbers, mirrored into Unity
        public static Quaternion MirrorQ(Quaternion q) => new Quaternion(-q.x, -q.y, q.z, q.w);
        public static Quaternion FromTo(Vector3 webA, Vector3 webB) => MirrorQ(Quaternion.FromToRotation(webA, webB));

        public static Transform Group(string name, Transform parent, Vector3 webPos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = U(webPos);
            return t;
        }

        static readonly Dictionary<string, Mesh> cache = new Dictionary<string, Mesh>();
        public static Mesh Cached(string key, Action<MB> build)
        {
            if (cache.TryGetValue(key, out var m) && m) return m;
            var mb = new MB(); build(mb); m = mb.MakeMesh(key); cache[key] = m; return m;
        }
        public static Mesh SGe => Cached("SGe", b => b.Ellipsoid(Vector3.zero, Vector3.one, 40, 28));
        public static Mesh SG => Cached("SG", b => b.Ellipsoid(Vector3.zero, Vector3.one, 32, 22));
        public static Mesh SGs => Cached("SGs", b => b.Ellipsoid(Vector3.zero, Vector3.one, 16, 12));
        public static Mesh Cone(float r, float h, int seg) => Cached($"cone{r}_{h}_{seg}", b => b.Cyl(0.0002f, r, h, seg));
        public static Mesh Cyl(float rt, float rb, float h, int seg) => Cached($"cyl{rt}_{rb}_{h}_{seg}", b => b.Cyl(rt, rb, h, seg));
        public static Mesh Box(float x, float y, float z) => Cached($"box{x}_{y}_{z}", b => b.Box(x, y, z));
        public static Mesh Torus(float R, float t, int rs, int ts, float arc) => Cached($"tor{R}_{t}_{rs}_{ts}_{arc}", b => b.Torus(R, t, rs, ts, arc));

        // the web game's part(): a mesh placed, scaled and rotated in its parent
        public static Transform Part(Mesh mesh, Material m, Transform parent, Vector3 p, Vector3? sc = null, Vector3? rot = null)
        {
            var g = new GameObject(mesh.name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = U(p);
            if (sc.HasValue) g.transform.localScale = sc.Value;
            if (rot.HasValue) g.transform.localRotation = Q(rot.Value);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = GG.Shadows;
            return g.transform;
        }
        public static Transform Part(Mesh mesh, Material m, Transform parent, float x, float y, float z, float sx, float sy, float sz) =>
            Part(mesh, m, parent, new Vector3(x, y, z), new Vector3(sx, sy, sz));

        public static Material Mat(int hex, float roughness = 0.96f, float metal = 0f)
        {
            var m = GG.Lit(GG.Hex(hex), 1 - roughness);
            if (metal > 0) { m = new Material(m); if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal); }
            return m;
        }
        public static Material Emissive(int hex, int emit, float roughness = 0.9f)
        {
            var m = new Material(GG.Lit(GG.Hex(hex), 1 - roughness));
            m.EnableKeyword("_EMISSION");
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", GG.Hex(emit));
            return m;
        }
        public static Material Textured(Texture2D t, float roughness = 0.85f, bool doubleSided = false)
        {
            var m = new Material(GG.baseMat ? GG.baseMat : new Material(Shader.Find("Standard")));
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", t);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", t);
            GG.SetColor(m, Color.white);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 1 - roughness);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 1 - roughness);
            if (doubleSided && m.HasProperty("_Cull")) m.SetFloat("_Cull", 0);
            return m;
        }

        public static float Fbm(float x, float y, int per, int oct)
        {
            float a = 0, amp = 0.5f, n = 0; int f = 1;
            for (int o = 0; o < oct; o++) { a += VNoise(x * f, y * f, per * f) * amp; n += amp; amp *= 0.5f; f *= 2; }
            return a / n;
        }

        // a tangent-space normal map from a height function (u, v in 0..1), the way the web game made its textures
        public static Texture2D NormalMap(int W, int H, Func<float, float, float> height, float strength)
        {
            var h = new float[W * H];
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) h[y * W + x] = height(x / (float)W, y / (float)H);
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float dx = (h[y * W + (x + 1) % W] - h[y * W + (x - 1 + W) % W]) * strength, dy = (h[((y + 1) % H) * W + x] - h[((y - 1 + H) % H) * W + x]) * strength;
                    var n = new Vector3(-dx, -dy, 1).normalized;
                    px[y * W + x] = new Color32((byte)((n.x * 0.5f + 0.5f) * 255), (byte)((n.y * 0.5f + 0.5f) * 255), (byte)((n.z * 0.5f + 0.5f) * 255), 255);
                }
            var t = new Texture2D(W, H, TextureFormat.RGBA32, true, true);
            t.SetPixels32(px); t.wrapMode = TextureWrapMode.Repeat; t.filterMode = FilterMode.Trilinear; t.anisoLevel = 8; t.Apply(true, true);
            return t;
        }
        // a greyscale detail texture from the same kind of function
        public static Texture2D DetailMap(int W, int H, Func<float, float, float> shade)
        {
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { byte v = (byte)(Mathf.Clamp01(shade(x / (float)W, y / (float)H)) * 255); px[y * W + x] = new Color32(v, v, v, 255); }
            var t = new Texture2D(W, H, TextureFormat.RGBA32, true);
            t.SetPixels32(px); t.wrapMode = TextureWrapMode.Repeat; t.filterMode = FilterMode.Trilinear; t.anisoLevel = 8; t.Apply(true, true);
            return t;
        }
        public static void Bump(Material m, Texture2D n, float scale)
        {
            if (m.HasProperty("_BumpMap")) { m.SetTexture("_BumpMap", n); m.EnableKeyword("_NORMALMAP"); }
            if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", scale);
        }

        // beaded scales in offset rows (lizard skin), with a little lumpiness left in
        static Texture2D skinN, limbN;
        public static Texture2D SkinScales => skinN ? skinN : (skinN = NormalMap(512, 1024, (u, v) => ScaleH(u, v, 64, 128, 0.35f), 4f));
        public static Texture2D LimbScales => limbN ? limbN : (limbN = NormalMap(256, 256, (u, v) => ScaleH(u, v, 14, 14, 0.45f), 4f));
        static float ScaleH(float u, float v, int nu, int nv, float lump)
        {
            float ry = v * nv; int row = Mathf.FloorToInt(ry); float cx = u * nu + (row % 2 == 1 ? 0.5f : 0), fx = cx - Mathf.Floor(cx) - 0.5f, fy = ry - row - 0.5f;
            float d = Mathf.Min(1, Mathf.Sqrt(fx * fx + fy * fy * 1.21f) / 0.5f);
            return Mathf.Sqrt(Mathf.Max(0, 1 - d * d)) * 0.6f + VNoise(u * 8, v * 8, 8) * lump;
        }

        public static float Hsh(double x, double y, double z) { double s = Math.Sin(x * 127.1 + y * 311.7 + z * 74.7) * 43758.5453; return (float)(s - Math.Floor(s)); }
        public static float VNoise(float x, float y, int per)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y); float xf = x - xi, yf = y - yi, u = xf * xf * (3 - 2 * xf), v = yf * yf * (3 - 2 * yf);
            Func<int, int, float> h = (i, j) => Hsh(((i % per) + per) % per, ((j % per) + per) % per, 3.1);
            return (h(xi, yi) * (1 - u) + h(xi + 1, yi) * u) * (1 - v) + (h(xi, yi + 1) * (1 - u) + h(xi + 1, yi + 1) * u) * v;
        }
    }

    // Mesh builder: add shapes in web coordinates, then Make() a mirrored Unity mesh.
    public class MB
    {
        public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        public readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int> t = new List<int>();

        public int Count => v.Count;
        void Add(Vector3 p, Vector3 nn, Vector2 u) { v.Add(p); n.Add(nn); uv.Add(u); }

        // transform everything added since 'from' (web space)
        public void Xf(int from, Vector3 pos, Quaternion rot, Vector3 scale)
        {
            for (int i = from; i < v.Count; i++)
            {
                v[i] = rot * Vector3.Scale(v[i], scale) + pos;
                var sn = new Vector3(n[i].x / Mathf.Max(1e-6f, Mathf.Abs(scale.x)) * Mathf.Sign(scale.x), n[i].y / Mathf.Max(1e-6f, Mathf.Abs(scale.y)) * Mathf.Sign(scale.y), n[i].z / Mathf.Max(1e-6f, Mathf.Abs(scale.z)) * Mathf.Sign(scale.z));
                n[i] = (rot * sn).normalized;
            }
        }

        public void Ellipsoid(Vector3 c, Vector3 r, int ws, int hs) => SphereSeg(c, r, ws, hs, 0, Mathf.PI * 2, 0, Mathf.PI);

        // three.js SphereGeometry, with optional partial ranges
        public void SphereSeg(Vector3 c, Vector3 r, int ws, int hs, float phiStart, float phiLen, float thStart, float thLen)
        {
            int o = v.Count;
            for (int y = 0; y <= hs; y++)
            {
                float th = thStart + y / (float)hs * thLen;
                for (int x = 0; x <= ws; x++)
                {
                    float ph = phiStart + x / (float)ws * phiLen;
                    var d = new Vector3(-Mathf.Cos(ph) * Mathf.Sin(th), Mathf.Cos(th), Mathf.Sin(ph) * Mathf.Sin(th));
                    Add(c + Vector3.Scale(d, r), new Vector3(d.x / Mathf.Max(r.x, 1e-5f), d.y / Mathf.Max(r.y, 1e-5f), d.z / Mathf.Max(r.z, 1e-5f)).normalized, new Vector2(x / (float)ws, 1 - y / (float)hs));
                }
            }
            for (int y = 0; y < hs; y++)
                for (int x = 0; x < ws; x++)
                {
                    int a = o + y * (ws + 1) + x, b = a + ws + 1;
                    Tri(a, a + 1, b); Tri(b, a + 1, b + 1);
                }
        }

        public void Tube(Vector3 a, Vector3 b, float r1, float r2, int rs)
        {
            Vector3 d = b - a; float L = d.magnitude; if (L < 1e-6f) return; d /= L;
            Vector3 u = Vector3.Cross(d, Mathf.Abs(d.y) < 0.99f ? Vector3.up : Vector3.right).normalized, w = Vector3.Cross(d, u);
            int o = v.Count;
            for (int k = 0; k <= rs; k++)
            {
                float th = k / (float)rs * Mathf.PI * 2; var rad = u * Mathf.Cos(th) + w * Mathf.Sin(th);
                var nn = (rad + d * (r1 - r2) / L).normalized;
                Add(a + rad * r1, nn, new Vector2(k / (float)rs, 0)); Add(b + rad * r2, nn, new Vector2(k / (float)rs, 1));
            }
            for (int k = 0; k < rs; k++) { int i = o + k * 2; Tri(i, i + 2, i + 1); Tri(i + 2, i + 3, i + 1); }
        }

        void Disc(Vector3 c, Vector3 nrm, Vector3 u, Vector3 w, float r, int seg)
        {
            if (r < 1e-4f) return;
            int o = v.Count; Add(c, nrm, new Vector2(0.5f, 0.5f));
            for (int k = 0; k <= seg; k++) { float th = k / (float)seg * Mathf.PI * 2; Add(c + (u * Mathf.Cos(th) + w * Mathf.Sin(th)) * r, nrm, new Vector2(0.5f + Mathf.Cos(th) * 0.5f, 0.5f + Mathf.Sin(th) * 0.5f)); }
            for (int k = 0; k < seg; k++) Tri(o, o + 1 + k, o + 2 + k);
        }

        // three.js CylinderGeometry / ConeGeometry: along Y, centred, top radius first
        public void Cyl(float rt, float rb, float h, int seg, bool capped = true)
        {
            Tube(new Vector3(0, -h / 2, 0), new Vector3(0, h / 2, 0), rb, rt, seg);
            if (capped) { Disc(new Vector3(0, h / 2, 0), Vector3.up, Vector3.right, Vector3.forward, rt, seg); Disc(new Vector3(0, -h / 2, 0), Vector3.down, Vector3.right, Vector3.forward, rb, seg); }
        }

        public void Box(float sx, float sy, float sz)
        {
            Vector3 h = new Vector3(sx, sy, sz) * 0.5f;
            Vector3[] N = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (var nn in N)
            {
                Vector3 a = Mathf.Abs(nn.y) > 0.5f ? Vector3.right : Vector3.up, b = Vector3.Cross(nn, a);
                Vector3 c = Vector3.Scale(nn, h), A = Vector3.Scale(a, h), B = Vector3.Scale(b, h);
                int o = v.Count;
                Add(c - A - B, nn, new Vector2(0, 0)); Add(c + A - B, nn, new Vector2(1, 0)); Add(c + A + B, nn, new Vector2(1, 1)); Add(c - A + B, nn, new Vector2(0, 1));
                Tri(o, o + 1, o + 2); Tri(o, o + 2, o + 3);
            }
        }

        // three.js TorusGeometry: ring in the XY plane round the Z axis
        public void Torus(float R, float tube, int rs, int ts, float arc)
        {
            int o = v.Count;
            for (int j = 0; j <= rs; j++)
                for (int i = 0; i <= ts; i++)
                {
                    float u = i / (float)ts * arc, vv = j / (float)rs * Mathf.PI * 2;
                    var p = new Vector3((R + tube * Mathf.Cos(vv)) * Mathf.Cos(u), (R + tube * Mathf.Cos(vv)) * Mathf.Sin(u), tube * Mathf.Sin(vv));
                    var cc = new Vector3(R * Mathf.Cos(u), R * Mathf.Sin(u), 0);
                    Add(p, (p - cc).normalized, new Vector2(i / (float)ts, j / (float)rs));
                }
            for (int j = 1; j <= rs; j++)
                for (int i = 1; i <= ts; i++)
                {
                    int a = o + (ts + 1) * j + i - 1, b = o + (ts + 1) * (j - 1) + i - 1, c = o + (ts + 1) * (j - 1) + i, d = o + (ts + 1) * j + i;
                    Tri(a, b, d); Tri(b, c, d);
                }
        }

        public void Limb(Vector3 a, Vector3 b, float r1, float r2)
        {
            float big = Mathf.Max(r1, r2); int rs = big < 0.02f ? 10 : big < 0.05f ? 16 : big < 0.1f ? 22 : 30, hs = Mathf.Max(5, rs * 7 / 10);
            Tube(a, b, r1, r2, rs); Ellipsoid(a, Vector3.one * r1, rs, hs); Ellipsoid(b, Vector3.one * r2, rs, hs);
        }

        // eagle-style talon: tapering segments that hook downward
        public void Claw(Vector3 p, Vector3 dir, float len, float r, float curl)
        {
            const int segs = 5; float step = curl * 3 / segs;
            var d = dir.normalized; var side = Vector3.Cross(d, Vector3.up); if (side.sqrMagnitude < 1e-4f) side = Vector3.right; side.Normalize();
            float rr = r * 1.15f;
            for (int i = 0; i < segs; i++)
            {
                float L = len / segs, f = 1 - (i + 1) / (float)segs, r2 = i == segs - 1 ? 0.0004f : r * 1.15f * Mathf.Pow(f, 0.75f);
                Tube(p, p + d * L * 1.06f, rr, r2, 9);
                p += d * L; rr = r2;
                d = Rot(d, side, -step * (0.7f + 0.6f * i / segs));
            }
        }

        // a tube along a smooth curve through the points (three.js TubeGeometry on a Catmull-Rom curve)
        public void Curve(IList<Vector3> pts, int segs, float r, int rs)
        {
            Vector3 P(float t)
            {
                float f = t * (pts.Count - 1); int i = Mathf.Clamp(Mathf.FloorToInt(f), 0, pts.Count - 2); float u = f - i;
                Vector3 p0 = pts[Mathf.Max(0, i - 1)], p1 = pts[i], p2 = pts[i + 1], p3 = pts[Mathf.Min(pts.Count - 1, i + 2)];
                return 0.5f * ((2 * p1) + (-p0 + p2) * u + (2 * p0 - 5 * p1 + 4 * p2 - p3) * u * u + (-p0 + 3 * p1 - 3 * p2 + p3) * u * u * u);
            }
            for (int k = 0; k < segs; k++) Tube(P(k / (float)segs), P((k + 1) / (float)segs), r, r, rs);
        }

        // a flat shape (roughly convex, listed in order) extruded along Z by 'depth'
        public void Extrude(IList<Vector2> shape, float depth)
        {
            Vector2 c = Vector2.zero; foreach (var p in shape) c += p; c /= shape.Count;
            for (int side = -1; side <= 1; side += 2)
            {
                float z = side * depth / 2; var nn = new Vector3(0, 0, side); int o = v.Count;
                Add(new Vector3(c.x, c.y, z), nn, c);
                foreach (var p in shape) Add(new Vector3(p.x, p.y, z), nn, p);
                for (int k = 0; k < shape.Count; k++) Tri(o, o + 1 + k, o + 1 + (k + 1) % shape.Count);
            }
            for (int k = 0; k < shape.Count; k++)
            {
                var a = shape[k]; var b = shape[(k + 1) % shape.Count]; var e = b - a;
                var nn = new Vector3(e.y, -e.x, 0).normalized; var mid = (a + b) / 2;
                if (Vector2.Dot(new Vector2(nn.x, nn.y), mid - c) < 0) nn = -nn;
                int o = v.Count;
                Add(new Vector3(a.x, a.y, -depth / 2), nn, a); Add(new Vector3(b.x, b.y, -depth / 2), nn, b);
                Add(new Vector3(b.x, b.y, depth / 2), nn, b); Add(new Vector3(a.x, a.y, depth / 2), nn, a);
                Tri(o, o + 1, o + 2); Tri(o, o + 2, o + 3);
            }
        }

        // a raw triangle soup (double-sided membranes etc.)
        public void Tris(IList<Vector3> pts, bool doubleSided)
        {
            for (int i = 0; i + 2 < pts.Count; i += 3)
            {
                var nn = Vector3.Cross(pts[i + 1] - pts[i], pts[i + 2] - pts[i]).normalized;
                int o = v.Count;
                Add(pts[i], nn, new Vector2(pts[i].x, pts[i].y)); Add(pts[i + 1], nn, new Vector2(pts[i + 1].x, pts[i + 1].y)); Add(pts[i + 2], nn, new Vector2(pts[i + 2].x, pts[i + 2].y));
                t.Add(o); t.Add(o + 1); t.Add(o + 2);
                if (doubleSided)
                {
                    int q = v.Count;
                    Add(pts[i], -nn, Vector2.zero); Add(pts[i + 1], -nn, Vector2.zero); Add(pts[i + 2], -nn, Vector2.zero);
                    t.Add(q); t.Add(q + 2); t.Add(q + 1);
                }
            }
        }

        public static Vector3 Rot(Vector3 v, Vector3 k, float a) => v * Mathf.Cos(a) + Vector3.Cross(k, v) * Mathf.Sin(a) + k * Vector3.Dot(k, v) * (1 - Mathf.Cos(a));

        // keep every triangle facing outward, whatever order it was listed in
        void Tri(int a, int b, int c)
        {
            var fn = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
            if (Vector3.Dot(fn, n[a] + n[b] + n[c]) < 0) { t.Add(a); t.Add(c); t.Add(b); } else { t.Add(a); t.Add(b); t.Add(c); }
        }

        public Mesh MakeMesh(string name)
        {
            var mesh = new Mesh { name = name };
            if (v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            var pv = new Vector3[v.Count]; var pn = new Vector3[n.Count];
            for (int i = 0; i < v.Count; i++) { pv[i] = WX.U(v[i]); pn[i] = WX.U(n[i]); }
            var tris = new int[t.Count];
            for (int i = 0; i < t.Count; i += 3) { tris[i] = t[i]; tris[i + 1] = t[i + 2]; tris[i + 2] = t[i + 1]; } // mirroring flips the winding
            mesh.vertices = pv; mesh.normals = pn; mesh.uv = uv.ToArray(); mesh.triangles = tris; mesh.RecalculateBounds();
            return mesh;
        }

        public Transform Make(string name, Transform parent, Material m)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = MakeMesh(name);
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = GG.Shadows;
            return g.transform;
        }
    }

    // A small software canvas for painting the web game's textures (row 0 is the top, like an HTML canvas).
    public class Paint
    {
        public readonly int W, H;
        public readonly Color[] px;
        public Paint(int w, int h, Color fill) { W = w; H = h; px = new Color[w * h]; for (int i = 0; i < px.Length; i++) px[i] = fill; }

        public void Blend(int x, int y, Color c, float a)
        {
            if (x < 0 || y < 0 || x >= W || y >= H || a <= 0) return;
            int i = y * W + x; px[i] = Color.Lerp(px[i], new Color(c.r, c.g, c.b, 1), Mathf.Clamp01(a));
        }

        public void Ellipse(float cx, float cy, float rx, float ry, Color c, float a = 1, float rot = 0)
        {
            float R = Mathf.Max(rx, ry) + 2, cs = Mathf.Cos(rot), sn = Mathf.Sin(rot);
            for (int y = (int)(cy - R); y <= (int)(cy + R); y++)
                for (int x = (int)(cx - R); x <= (int)(cx + R); x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy, lx = dx * cs + dy * sn, ly = -dx * sn + dy * cs;
                    float d = Mathf.Sqrt((lx / rx) * (lx / rx) + (ly / ry) * (ly / ry));
                    float cov = Mathf.Clamp01((1 - d) * Mathf.Min(rx, ry) + 0.5f);
                    if (cov > 0) Blend(x, y, c, a * cov);
                }
        }

        public void Rect(float x0, float y0, float w, float h, Color c, float a = 1)
        {
            for (int y = Mathf.Max(0, (int)y0); y < Mathf.Min(H, (int)(y0 + h)); y++)
                for (int x = Mathf.Max(0, (int)x0); x < Mathf.Min(W, (int)(x0 + w)); x++) Blend(x, y, c, a);
        }

        // filled polygon (even-odd)
        public void Poly(IList<Vector2> p, Color c, float a = 1)
        {
            float minY = float.MaxValue, maxY = float.MinValue; foreach (var q in p) { minY = Mathf.Min(minY, q.y); maxY = Mathf.Max(maxY, q.y); }
            var xs = new List<float>();
            for (int y = Mathf.Max(0, (int)minY); y <= Mathf.Min(H - 1, (int)maxY); y++)
            {
                float sy = y + 0.5f; xs.Clear();
                for (int i = 0; i < p.Count; i++)
                {
                    var A = p[i]; var B = p[(i + 1) % p.Count];
                    if ((A.y <= sy && B.y > sy) || (B.y <= sy && A.y > sy)) xs.Add(A.x + (sy - A.y) / (B.y - A.y) * (B.x - A.x));
                }
                xs.Sort();
                for (int k = 0; k + 1 < xs.Count; k += 2)
                    for (int x = Mathf.Max(0, Mathf.CeilToInt(xs[k] - 0.5f)); x <= Mathf.Min(W - 1, Mathf.FloorToInt(xs[k + 1] - 0.5f)); x++) Blend(x, y, c, a);
            }
        }

        // a stroked line through points, round caps
        public void Stroke(IList<Vector2> p, float width, Color c, float a = 1)
        {
            var mask = new Dictionary<int, float>(); float r = width / 2;
            for (int i = 0; i + 1 < p.Count; i++)
            {
                float L = Vector2.Distance(p[i], p[i + 1]); int n = Mathf.Max(1, Mathf.CeilToInt(L / 0.5f));
                for (int k = 0; k <= n; k++)
                {
                    var q = Vector2.Lerp(p[i], p[i + 1], k / (float)n);
                    for (int y = (int)(q.y - r - 1); y <= (int)(q.y + r + 1); y++)
                        for (int x = (int)(q.x - r - 1); x <= (int)(q.x + r + 1); x++)
                        {
                            if (x < 0 || y < 0 || x >= W || y >= H) continue;
                            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), q), cov = Mathf.Clamp01(r + 0.5f - d);
                            int key = y * W + x; if (cov > 0 && (!mask.TryGetValue(key, out var old) || old < cov)) mask[key] = cov;
                        }
                }
            }
            foreach (var kv in mask) { int x = kv.Key % W, y = kv.Key / W; Blend(x, y, c, a * kv.Value); }
        }

        public static List<Vector2> Quad(Vector2 p0, Vector2 p1, Vector2 p2, int n = 24)
        {
            var l = new List<Vector2>();
            for (int k = 0; k <= n; k++) { float t = k / (float)n; l.Add((1 - t) * (1 - t) * p0 + 2 * (1 - t) * t * p1 + t * t * p2); }
            return l;
        }

        public Texture2D Tex(bool repeatU = false)
        {
            var flip = new Color[px.Length];
            for (int y = 0; y < H; y++) Array.Copy(px, y * W, flip, (H - 1 - y) * W, W);
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true);
            tex.SetPixels(flip);
            tex.wrapModeU = repeatU ? TextureWrapMode.Repeat : TextureWrapMode.Clamp; tex.wrapModeV = TextureWrapMode.Clamp;
            tex.anisoLevel = 4; tex.filterMode = FilterMode.Trilinear; tex.Apply(true, true);
            return tex;
        }
    }
}

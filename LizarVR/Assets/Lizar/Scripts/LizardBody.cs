using System.Collections.Generic;
using UnityEngine;

namespace Lizar
{
    // The original Lizar lizard, ported from the web game: one smooth clay body built from
    // a profile of rings, bent so it stands upright with the head tipped forward and the tail
    // curling back, a painted skin (face mask, eye patches, smile, chest patch, spots), glossy eyes,
    // little teeth, jointed arms with five clawed fingers and back legs with long clawed toes.
    //
    // All shapes are built in the web game's own coordinates (right-handed, lizard facing -Z) and
    // mirrored into Unity's (left-handed, facing +Z) as they are made, so the numbers below match
    // the web game's code one for one.
    public class LizardBody : MonoBehaviour
    {
        // ---- the web game's constants ----
        const float UPX = 1.52f, USC = 0.7f, LEGUP = 0.40f, UOY = -0.026f + LEGUP, HIPK = 1.05f, HIPX = 0.155f, HIPZ = 0.035f,
            HIPY = 0.12f + LEGUP, ARM_DROP = 1.35f, LHX = 0.15f, LHY = 0.19f, LHZ = -0.03f;
        const float NZ = -0.4f, NA = 1.2f, NR = 0.12f, NY = 0.05f, TZ = 0.32f, TA = 0.95f, TR = 0.5f, TY = 0.0f;
        const float ROOT_Y = 0.32f; // the web lizard's origin sits 0.32 m above its feet
        static readonly float[,] PROF = {
            {-0.80f,0.0f,0.0f,0.02f},{-0.77f,0.045f,0.03f,0.02f},{-0.68f,0.10f,0.065f,0.035f},{-0.56f,0.16f,0.105f,0.06f},
            {-0.44f,0.13f,0.095f,0.05f},{-0.30f,0.20f,0.13f,0.03f},{-0.05f,0.27f,0.165f,0.0f},{0.22f,0.24f,0.15f,0.0f},
            {0.40f,0.155f,0.11f,-0.01f},{0.75f,0.09f,0.07f,-0.025f},{1.15f,0.045f,0.036f,-0.03f},{1.50f,0.008f,0.008f,-0.03f},{1.52f,0.0f,0.0f,-0.03f}};
        const int RINGS = 128, SEG = 40;

        public Transform visual;
        public Part Lost;
        // for the monster kits that dress a lizard up (Rustgrip, Hollow Idol)
        public Transform Body => body;
        public Transform ArmHip(int i) => armHip[i];
        public Transform ArmElbow(int i) => armKnee[i];
        public Transform LegKnee(int i) => legKnee[i];
        public bool Bent => bent;
        public Material SkinM => skinM; public Material LimbM => limbM; public Material ToothM => toothM; public Material DarkM => darkM;
        public bool IsEyeMaterial(Material m) => m == eyeWM || m == eyeMM || m == eyeHiM;
        public void AddHeadPart(Transform t) { headParts.Add(t); BendObj(t, bent); }
        public void AddHeadPart(Transform t, Vector3 webEuler) { rot0[t] = webEuler; AddHeadPart(t); }
        readonly Dictionary<Transform, Vector3> rot0 = new Dictionary<Transform, Vector3>();
        public void AddEyePart(Transform t) { AddHeadPart(t); eyes.Add(t); }
        readonly List<Transform> eyes = new List<Transform>();
        // eyes squint shut while blinking (the Hollow Idol rules)
        public void SetBlink(bool shut) { foreach (var e in eyes) if (e) e.localScale = new Vector3(1, shut ? 0.15f : 1f, 1); }
        public float Speed01 => mv;

        Transform body;                       // scaled and tipped upright, holds the skin and the head parts
        Mesh skin;
        Vector3[] baseP, cutP, curP, outP;    // web-space positions: unbent, after cuts, bent; Unity-space buffer
        bool bent;
        readonly List<Transform> headParts = new List<Transform>();
        readonly Dictionary<Transform, Vector3> b0 = new Dictionary<Transform, Vector3>(); // y, z, rotX before bending
        Transform[] armHip = new Transform[2], armKnee = new Transform[2];
        Transform[] legHip = new Transform[2], legKnee = new Transform[2], legAnk = new Transform[2];
        readonly Dictionary<Part, GameObject> stumps = new Dictionary<Part, GameObject>();
        Material skinM, limbM, clawM, eyeWM, eyeMM, eyeHiM, darkM, toothM, redM, boneM;
        Color col;
        float walk, mv, air, fallT = -1, fallS = 1;
        Vector3 fall0;

        public static LizardBody Build(Transform parent, Color skin, float scale = 1f)
        {
            var g = new GameObject("LizardBody");
            g.transform.SetParent(parent, false);
            var b = g.AddComponent<LizardBody>();
            b.Make(skin, scale);
            return b;
        }

        // ---------- web <-> Unity ----------
        static Vector3 U(Vector3 p) => new Vector3(p.x, p.y, -p.z);
        static Vector3 W3(float x, float y, float z) => new Vector3(x, y, z);
        // a web-game Euler rotation (order XYZ), mirrored into Unity
        static Quaternion Q(float x, float y, float z) =>
            Quaternion.AngleAxis(-x * Mathf.Rad2Deg, Vector3.right) * Quaternion.AngleAxis(-y * Mathf.Rad2Deg, Vector3.up) * Quaternion.AngleAxis(z * Mathf.Rad2Deg, Vector3.forward);
        // the same with order ZXY (the web game's elbows)
        static Quaternion Qzxy(float x, float y, float z) =>
            Quaternion.AngleAxis(z * Mathf.Rad2Deg, Vector3.forward) * Quaternion.AngleAxis(-x * Mathf.Rad2Deg, Vector3.right) * Quaternion.AngleAxis(-y * Mathf.Rad2Deg, Vector3.up);
        static Transform Group(string name, Transform parent, Vector3 webPos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = U(webPos);
            return t;
        }

        // ---------- the web game's noise ----------
        static float Hsh(double x, double y, double z) { double s = System.Math.Sin(x * 127.1 + y * 311.7 + z * 74.7) * 43758.5453; return (float)(s - System.Math.Floor(s)); }
        static float VNoise(float x, float y, int per)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y); float xf = x - xi, yf = y - yi, u = xf * xf * (3 - 2 * xf), v = yf * yf * (3 - 2 * yf);
            System.Func<int, int, float> h = (i, j) => Hsh(((i % per) + per) % per, ((j % per) + per) % per, 3.1);
            return (h(xi, yi) * (1 - u) + h(xi + 1, yi) * u) * (1 - v) + (h(xi, yi + 1) * (1 - u) + h(xi + 1, yi + 1) * u) * v;
        }

        public static Vector3 Prof(float z)
        {
            int n = PROF.GetLength(0);
            for (int i = 0; i < n - 1; i++)
                if (z <= PROF[i + 1, 0])
                {
                    float t = (z - PROF[i, 0]) / (PROF[i + 1, 0] - PROF[i, 0]), s = t * t * (3 - 2 * t);
                    return new Vector3(PROF[i, 1] + (PROF[i + 1, 1] - PROF[i, 1]) * s, PROF[i, 2] + (PROF[i + 1, 2] - PROF[i, 2]) * s, PROF[i, 3] + (PROF[i + 1, 3] - PROF[i, 3]) * s);
                }
            return new Vector3(0, 0, PROF[n - 1, 3]);
        }

        // neck bends the head forward, the tail curls back
        static Vector3 BendYZ(float y, float z)
        {
            float py, pz, ph;
            if (z < NZ) { ph = -NA * Mathf.Min(1, (NZ - z) / NR); py = NY; pz = NZ; }
            else if (z > TZ) { ph = -TA * Mathf.Min(1, (z - TZ) / TR); py = TY; pz = TZ; }
            else return new Vector3(y, z, 0);
            float c = Mathf.Cos(ph), sn = Mathf.Sin(ph), ry = y - py, rz = z - pz;
            return new Vector3(py + ry * c - rz * sn, pz + ry * sn + rz * c, ph);
        }

        // ---------- build ----------
        void Make(Color c, float scale)
        {
            col = c;
            visual = new GameObject("Visual").transform;
            visual.SetParent(transform, false);
            visual.localScale = Vector3.one * scale;
            var root = new GameObject("Root").transform;   // the web lizard's origin
            root.SetParent(visual, false);
            root.localPosition = new Vector3(0, ROOT_Y, 0);

            skinM = new Material(GG.baseMat ? GG.baseMat : new Material(Shader.Find("Standard")));
            var tex = SkinTex(c, Mathf.Abs(c.GetHashCode()) % 97 + 11);
            if (skinM.HasProperty("_BaseMap")) skinM.SetTexture("_BaseMap", tex);
            if (skinM.HasProperty("_MainTex")) skinM.SetTexture("_MainTex", tex);
            GG.SetColor(skinM, Color.white);
            if (skinM.HasProperty("_Smoothness")) skinM.SetFloat("_Smoothness", 0.2f);
            if (skinM.HasProperty("_Glossiness")) skinM.SetFloat("_Glossiness", 0.2f);
            limbM = new Material(GG.Lit(new Color(c.r * 0.88f, c.g * 0.88f, c.b * 0.88f), 0.18f));
            WX.Bump(skinM, WX.SkinScales, 0.55f); WX.Bump(limbM, WX.LimbScales, 0.6f);
            clawM = GG.Lit(0x2a1c14, 0.65f); eyeWM = GG.Lit(0xfbf8f2, 0.82f); eyeMM = GG.Lit(0x0d0d0d, 0.92f);
            eyeHiM = GG.Fx(Color.white); darkM = GG.Lit(0x24140f, 0.05f); toothM = GG.Lit(0xf6f0e2, 0.5f);
            redM = GG.Lit(0x8e0a14, 0.75f); boneM = GG.Lit(0xf3ead2, 0.2f);

            // body: tipped upright and shrunk, like the web game
            body = new GameObject("Body").transform;
            body.SetParent(root, false);
            body.localScale = Vector3.one * USC;
            body.localRotation = Q(UPX, 0, 0);
            body.localPosition = new Vector3(0, UOY, 0);
            BuildSkin();

            // eyes, brows, nostrils
            for (int s = -1; s <= 1; s += 2)
            {
                var ew = Ell(body, W3(s * 0.1f, 0.13f, -0.6f), W3(0.062f, 0.066f, 0.055f), eyeWM, 36); HeadPart(ew); eyes.Add(ew);
                foreach (var e in new[] { Ell(body, W3(s * 0.112f, 0.135f, -0.645f), W3(0.034f, 0.038f, 0.022f), eyeMM, 28),
                    Ell(body, W3(s * 0.104f, 0.152f, -0.664f), W3(0.009f, 0.009f, 0.006f), eyeHiM, 8),
                    Ell(body, W3(s * 0.124f, 0.118f, -0.655f), W3(0.005f, 0.005f, 0.004f), eyeHiM, 8) }) { HeadPart(e); eyes.Add(e); }
                HeadPart(Ell(body, W3(s * 0.1f, 0.196f, -0.59f), W3(0.055f, 0.016f, 0.04f), limbM, 14));
                HeadPart(Ell(body, W3(s * 0.025f, 0.045f, -0.79f), W3(0.011f, 0.009f, 0.01f), darkM, 8));
                // little teeth along the mouth
                for (int k = 0; k < 5; k++)
                {
                    float z = -0.775f + k * 0.032f; var pr = Prof(z); float a = -0.42f;
                    var mb = new MB();
                    mb.Tube(W3(0, 0.011f, 0), W3(0, -0.011f, 0), 0.0075f, 0.0003f, 6);
                    var t = mb.Make("Tooth", body, toothM);
                    t.localPosition = U(W3(s * Mathf.Cos(a) * pr.x * 0.97f, pr.z + Mathf.Sin(a) * pr.y * 0.72f - 0.008f, z));
                    HeadPart(t);
                }
            }
            for (int i = 0; i < 2; i++) BuildArm(root, i == 0 ? -1 : 1, i);
            for (int i = 0; i < 2; i++) BuildLeg(root, i == 0 ? -1 : 1, i);

            // bloody stumps (shown after a rip)
            stumps[Part.ArmL] = Stump(root, W3(-HIPX, HIPY, HIPZ), 0.075f);
            stumps[Part.ArmR] = Stump(root, W3(HIPX, HIPY, HIPZ), 0.075f);
            stumps[Part.LegL] = Stump(root, W3(-LHX, LHY, LHZ), 0.07f);
            stumps[Part.LegR] = Stump(root, W3(LHX, LHY, LHZ), 0.07f);
            stumps[Part.Head] = BodyStump(-0.42f, 0.15f);
            stumps[Part.Tail] = BodyStump(0.42f, 0.13f);

            SetBent(true);
            foreach (var r in GetComponentsInChildren<Renderer>()) r.shadowCastingMode = GG.Shadows;
        }

        void HeadPart(Transform t) { headParts.Add(t); }

        Transform Ell(Transform parent, Vector3 webPos, Vector3 radii, Material m, int seg)
        {
            var mb = new MB();
            mb.Ellipsoid(Vector3.zero, radii, seg, Mathf.Max(6, seg * 2 / 3));
            var t = mb.Make("Part", parent, m);
            t.localPosition = U(webPos);
            return t;
        }

        GameObject Stump(Transform parent, Vector3 webPos, float r)
        {
            var mb = new MB(); mb.Ellipsoid(Vector3.zero, Vector3.one * r, 14, 10);
            var t = mb.Make("Stump", parent, redM); t.localPosition = U(webPos);
            var bm = new MB(); bm.Ellipsoid(Vector3.zero, Vector3.one * r * 0.4f, 10, 8); bm.Make("Bone", t, boneM);
            t.gameObject.SetActive(false);
            return t.gameObject;
        }

        GameObject BodyStump(float z, float r)
        {
            var pr = Prof(z);
            var mb = new MB(); mb.Ellipsoid(Vector3.zero, W3(pr.x * 0.95f, pr.y * 0.9f, r * 0.5f), 16, 10);
            var t = mb.Make("Stump", body, redM);
            var bm = new MB(); bm.Ellipsoid(Vector3.zero, Vector3.one * pr.y * 0.35f, 10, 8); bm.Make("Bone", t, boneM);
            t.localPosition = U(W3(0, pr.z, z));
            b0[t] = new Vector3(pr.z, z, 0);
            if (z < 0) HeadPartStump = t; else TailStump = t;
            t.gameObject.SetActive(false);
            return t.gameObject;
        }
        Transform HeadPartStump, TailStump;

        void BuildSkin()
        {
            float z0 = PROF[0, 0], z1 = PROF[PROF.GetLength(0) - 1, 0];
            int n = (RINGS + 1) * (SEG + 1);
            baseP = new Vector3[n]; var uv = new Vector2[n];
            for (int i = 0; i <= RINGS; i++)
            {
                float t = i / (float)RINGS, zz = z0 + (z1 - z0) * Mathf.Pow(t, 1.08f);
                var pr = Prof(zz); float w = pr.x, h = pr.y, yc = pr.z;
                for (int j = 0; j <= SEG; j++)
                {
                    float a = j / (float)SEG * Mathf.PI * 2 - Mathf.PI / 2, s = Mathf.Sin(a), c = Mathf.Cos(a), hh = s < 0 ? h * 0.72f : h;
                    float lump = 1 + 0.05f * (VNoise(j / (float)SEG * 6, zz * 7, 6) - 0.5f) + 0.03f * (VNoise(j / (float)SEG * 13, zz * 15, 13) - 0.5f);
                    float da = a - Mathf.PI / 2;
                    float rg = zz > -0.5f && zz < 1.3f ? Mathf.Exp(-da * da / 0.05f) * (0.6f + 0.4f * Mathf.Cos(zz * 70)) * 0.07f * Mathf.Min(1, (zz + 0.5f) * 5) : 0;
                    baseP[i * (SEG + 1) + j] = new Vector3(c * w * lump, yc + s * hh * lump + rg * h, zz);
                    uv[i * (SEG + 1) + j] = new Vector2(j / (float)SEG, 1 - t);
                }
            }
            var tris = new List<int>();
            for (int i = 0; i < RINGS; i++)
                for (int j = 0; j < SEG; j++)
                {
                    int a = i * (SEG + 1) + j, b = a + SEG + 1;
                    // web order (a, a+1, b), (b, a+1, b+1), mirrored so the winding flips
                    tris.Add(a); tris.Add(b); tris.Add(a + 1);
                    tris.Add(b); tris.Add(b + 1); tris.Add(a + 1);
                }
            outP = new Vector3[n]; curP = (Vector3[])baseP.Clone();
            for (int i = 0; i < n; i++) outP[i] = U(curP[i]);
            skin = new Mesh { name = "LizardSkin" };
            skin.MarkDynamic();
            skin.vertices = outP; skin.uv = uv; skin.SetTriangles(tris, 0);
            skin.RecalculateNormals(); skin.RecalculateBounds();
            var g = new GameObject("Skin");
            g.transform.SetParent(body, false);
            g.AddComponent<MeshFilter>().sharedMesh = skin;
            var skr = g.AddComponent<MeshRenderer>(); skr.sharedMaterial = skinM; skr.shadowCastingMode = GG.Shadows;
        }

        void BuildArm(Transform root, int sx, int i)
        {
            var hip = Group(sx < 0 ? "ArmL" : "ArmR", root, W3(sx * HIPX, HIPY, HIPZ));
            hip.localScale = Vector3.one * HIPK;
            var up = new MB(); up.Limb(Vector3.zero, W3(sx * 0.2f, -0.02f, 0), 0.066f, 0.048f); up.Make("Upper", hip, limbM);
            var knee = Group("Elbow", hip, W3(sx * 0.2f, -0.02f, 0));
            var low = new MB(); var cl = new MB();
            low.Limb(Vector3.zero, W3(0, -0.235f, -0.01f), 0.045f, 0.032f);
            low.Ellipsoid(W3(0, -0.245f, -0.01f), W3(0.055f, 0.022f, 0.06f), 14, 10);
            for (int t = -2; t <= 2; t++)
            {
                float a = t * 0.38f + (sx < 0 ? 0.15f : -0.15f), sa = Mathf.Sin(a), ca = Mathf.Cos(a);
                low.Limb(W3(0, -0.245f, -0.01f), W3(sa * 0.085f, -0.262f, -0.01f - ca * 0.085f), 0.014f, 0.008f);
                low.Ellipsoid(W3(sa * 0.045f, -0.252f, -0.01f - ca * 0.045f), Vector3.one * 0.014f, 8, 6);
                cl.Claw(W3(sa * 0.085f, -0.262f, -0.01f - ca * 0.085f), W3(sa, -0.35f, -ca), 0.042f, 0.0095f, 0.5f);
            }
            low.Ellipsoid(Vector3.zero, Vector3.one * 0.05f, 18, 12);                     // elbow ball, so the joint stays round when it bends
            low.Make("Hand", knee, limbM); cl.Make("Claws", knee, clawM);
            var sj = new MB(); sj.Ellipsoid(W3(sx * HIPX * 0.8f, HIPY + 0.01f, HIPZ), W3(0.085f, 0.09f, 0.08f), 18, 12); sj.Make("Shoulder", root, limbM); // shoulder blends into the body
            armHip[i] = hip; armKnee[i] = knee;
        }

        void BuildLeg(Transform root, int sx, int i)
        {
            var hip = Group(sx < 0 ? "LegL" : "LegR", root, W3(sx * LHX, LHY, LHZ));
            var th = new MB();
            th.Limb(Vector3.zero, W3(sx * 0.015f, -0.25f, -0.04f), 0.085f, 0.058f);
            th.Ellipsoid(W3(0, -0.06f, 0), W3(0.095f, 0.12f, 0.1f), 16, 12);
            th.Make("Thigh", hip, limbM);
            var knee = Group("Knee", hip, W3(sx * 0.015f, -0.25f, -0.04f));
            var sh = new MB(); sh.Limb(Vector3.zero, W3(0, -0.22f, 0.06f), 0.056f, 0.036f); sh.Ellipsoid(Vector3.zero, Vector3.one * 0.058f, 12, 8);
            sh.Make("Shin", knee, limbM);
            var ank = Group("Ankle", knee, W3(0, -0.22f, 0.06f));
            var ft = new MB(); var cl = new MB();
            ft.Limb(Vector3.zero, W3(0, -0.02f, -0.03f), 0.034f, 0.03f);
            ft.Ellipsoid(W3(0, -0.02f, -0.045f), W3(0.06f, 0.025f, 0.09f), 14, 10);
            for (float t = -1.5f; t <= 1.5f; t += 1)
            {
                float a = t * 0.32f, sa = Mathf.Sin(a), ca = Mathf.Cos(a), L = 0.075f - Mathf.Abs(t) * 0.012f;
                ft.Limb(W3(sa * 0.02f, -0.025f, -0.09f), W3(sa * (0.02f + L), -0.03f, -0.09f - ca * L), 0.013f, 0.009f);
                ft.Ellipsoid(W3(sa * (0.02f + L * 0.5f), -0.026f, -0.09f - ca * L * 0.5f), Vector3.one * 0.0125f, 8, 6);
                cl.Claw(W3(sa * (0.02f + L), -0.03f, -0.09f - ca * L), W3(sa, -0.4f, -ca), 0.035f, 0.008f, 0.5f);
            }
            ft.Limb(W3(sx * 0.03f, -0.02f, -0.02f), W3(sx * 0.06f, -0.03f, 0.02f), 0.011f, 0.007f);
            ft.Make("Foot", ank, limbM); cl.Make("Claws", ank, clawM);
            legHip[i] = hip; legKnee[i] = knee; legAnk[i] = ank;
        }

        // ---------- the painted skin (u around the body, v snout -> tail) ----------
        static Texture2D SkinTex(Color col, int sd)
        {
            const int Wt = 256, Ht = 512;
            var px = new Color[Wt * Ht];   // canvas order: row 0 is the snout
            long q = sd * 9301L + 49297L;
            System.Func<float> r = () => { q = (q * 16807L) % 2147483647L; return q / 2147483647f; };
            for (int i = 0; i < px.Length; i++) px[i] = col;
            var dk = new Color(col.r * 0.72f, col.g * 0.72f, col.b * 0.72f);
            for (int i = 0; i < 160; i++) { float a = 0.25f + r() * 0.25f, cx = r() * 256, cy = 40 + r() * 470, rad = 1.5f + r() * 3.5f; Disc(px, Wt, Ht, cx, cy, rad, rad, dk, a); }
            var pale = GG.Hex(0xe2dcd2);
            Disc(px, Wt, Ht, 128, 8, 150, 52, pale, 1);
            Disc(px, Wt, Ht, 70, 62, 50, 34, pale, 1); Disc(px, Wt, Ht, 186, 62, 50, 34, pale, 1);
            Disc(px, Wt, Ht, 0, 190, 48, 85, pale, 1); Disc(px, Wt, Ht, 256, 190, 48, 85, pale, 1);
            Blur(px, Wt, Ht, 3f);
            // darker back fading to lighter sides
            float[] st = { 0, 0.3f, 0.5f, 0.7f, 1 }; float[] sa = { 0.10f, 0, 0.16f, 0, 0.10f }; bool[] white = { true, false, false, false, true };
            for (int x = 0; x < Wt; x++)
            {
                float u = x / (float)Wt; int k = 0; while (k < 3 && u > st[k + 1]) k++;
                float f = (u - st[k]) / (st[k + 1] - st[k]);
                Color c0 = white[k] ? new Color(1, 1, 1, sa[k]) : new Color(0, 0, 0, sa[k]), c1 = white[k + 1] ? new Color(1, 1, 1, sa[k + 1]) : new Color(0, 0, 0, sa[k + 1]);
                if (sa[k] == 0) c0 = new Color(c1.r, c1.g, c1.b, 0); if (sa[k + 1] == 0) c1 = new Color(c0.r, c0.g, c0.b, 0);
                var g = Color.Lerp(c0, c1, f);
                for (int y = 40; y < Ht; y++) { int i = y * Wt + x; px[i] = Color.Lerp(px[i], new Color(g.r, g.g, g.b, 1), g.a); }
            }
            // the smile along each side of the snout
            var mask = new float[Wt * Ht];
            foreach (var (u0, s) in new[] { (52f, 1f), (204f, -1f) })
            {
                Vector2 p0 = new Vector2(128 - s * 8, 0), p1 = new Vector2(u0, 6), p2 = new Vector2(u0 + s * 14, 44);
                for (int k = 0; k <= 80; k++) { float t = k / 80f; var p = (1 - t) * (1 - t) * p0 + 2 * (1 - t) * t * p1 + t * t * p2; Stamp(mask, Wt, Ht, p.x, p.y, 1.1f); }
            }
            var mouth = new Color(40 / 255f, 20 / 255f, 14 / 255f);
            for (int i = 0; i < px.Length; i++) if (mask[i] > 0) px[i] = Color.Lerp(px[i], mouth, 0.85f * mask[i]);
            // fine pale belly bands
            for (int v = 120; v < 330; v += 7)
                for (int x = 0; x < Wt; x++) if (x <= 30 || x >= 226) { int i = v * Wt + x; px[i] = Color.Lerp(px[i], Color.white, 0.18f); }
            var flip = new Color[px.Length];
            for (int y = 0; y < Ht; y++) System.Array.Copy(px, y * Wt, flip, (Ht - 1 - y) * Wt, Wt);
            var tex = new Texture2D(Wt, Ht, TextureFormat.RGBA32, true);
            tex.SetPixels(flip); tex.wrapModeU = TextureWrapMode.Repeat; tex.wrapModeV = TextureWrapMode.Clamp;
            tex.anisoLevel = 4; tex.filterMode = FilterMode.Trilinear; tex.Apply(true, true);
            return tex;
        }

        static void Disc(Color[] px, int W, int H, float cx, float cy, float rx, float ry, Color c, float a)
        {
            int x0 = Mathf.Max(0, (int)(cx - rx - 1)), x1 = Mathf.Min(W - 1, (int)(cx + rx + 1)), y0 = Mathf.Max(0, (int)(cy - ry - 1)), y1 = Mathf.Min(H - 1, (int)(cy + ry + 1));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float dx = (x + 0.5f - cx) / rx, dy = (y + 0.5f - cy) / ry, d = dx * dx + dy * dy;
                    if (d <= 1) { float edge = Mathf.Clamp01((1 - d) * Mathf.Min(rx, ry) * 0.5f); px[y * W + x] = Color.Lerp(px[y * W + x], c, a * edge); }
                }
        }

        static void Stamp(float[] m, int W, int H, float cx, float cy, float r)
        {
            for (int y = Mathf.Max(0, (int)(cy - r - 1)); y <= Mathf.Min(H - 1, (int)(cy + r + 1)); y++)
                for (int x = Mathf.Max(0, (int)(cx - r - 1)); x <= Mathf.Min(W - 1, (int)(cx + r + 1)); x++)
                {
                    float d = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                    m[y * W + x] = Mathf.Max(m[y * W + x], Mathf.Clamp01(r + 0.5f - d));
                }
        }

        static void Blur(Color[] px, int W, int H, float sigma)
        {
            int R = Mathf.CeilToInt(sigma * 3); var k = new float[R * 2 + 1]; float sum = 0;
            for (int i = -R; i <= R; i++) { k[i + R] = Mathf.Exp(-i * i / (2 * sigma * sigma)); sum += k[i + R]; }
            for (int i = 0; i < k.Length; i++) k[i] /= sum;
            var tmp = new Color[px.Length];
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { Color c = Color.clear; for (int i = -R; i <= R; i++) c += px[y * W + Mathf.Clamp(x + i, 0, W - 1)] * k[i + R]; tmp[y * W + x] = c; }
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { Color c = Color.clear; for (int i = -R; i <= R; i++) c += tmp[Mathf.Clamp(y + i, 0, H - 1) * W + x] * k[i + R]; px[y * W + x] = c; }
        }

        // ---------- bending, cutting, wiggling ----------
        void SetBent(bool on)
        {
            if (bent == on && curP != null && skinReady) return;
            bent = on; skinReady = true;
            var src = cutP ?? baseP;
            for (int i = 0; i < src.Length; i++)
            {
                if (on) { var b = BendYZ(src[i].y, src[i].z); curP[i] = new Vector3(src[i].x, b.x, b.y); }
                else curP[i] = src[i];
                outP[i] = U(curP[i]);
            }
            skin.vertices = outP; skin.RecalculateNormals(); skin.RecalculateBounds();
            foreach (var t in headParts) BendObj(t, on);
            if (HeadPartStump) BendObj(HeadPartStump, on);
            if (TailStump) BendObj(TailStump, on);
        }
        bool skinReady;

        public void BendObj(Transform t, bool on)
        {
            if (!b0.TryGetValue(t, out var o)) { var w = U(t.localPosition); o = new Vector3(w.y, w.z, 0); b0[t] = o; }
            var lp = t.localPosition;
            rot0.TryGetValue(t, out var e);
            if (on) { var b = BendYZ(o.x, o.y); t.localPosition = new Vector3(lp.x, b.x, -b.y); t.localRotation = Q(e.x + o.z + b.z, e.y, e.z); }
            else { t.localPosition = new Vector3(lp.x, o.x, -o.y); t.localRotation = Q(e.x + o.z, e.y, e.z); }
            if (hb != null) hb[t] = (t.localPosition, t.localRotation);
        }

        // fold the rings past a cut into a rounded nub
        void ApplyCut()
        {
            float? bz = (Lost & Part.Tail) != 0 ? 0.42f : (float?)null, fz = (Lost & Part.Head) != 0 ? -0.42f : (float?)null;
            if (bz == null && fz == null) { cutP = null; }
            else
            {
                var C = (Vector3[])baseP.Clone();
                if (bz != null) { int rc = RingAt(bz.Value); for (int i = rc + 1; i <= RINGS; i++) Fold(C, rc, i, 1 - (i - rc) / (float)(RINGS - rc), 0.05f); }
                if (fz != null) { int rc = RingAt(fz.Value); for (int i = 0; i < rc; i++) Fold(C, rc, i, i / (float)rc, -0.05f); }
                cutP = C;
            }
            bool on = bent; bent = !on; SetBent(on);
        }
        int RingAt(float z) { int best = 0; float bd = 9; for (int i = 0; i <= RINGS; i++) { float d = Mathf.Abs(baseP[i * (SEG + 1)].z - z); if (d < bd) { bd = d; best = i; } } return best; }
        void Fold(Vector3[] C, int ring, int i, float f, float dz)
        {
            float cy = 0; for (int j = 0; j <= SEG; j++) cy += C[ring * (SEG + 1) + j].y; cy /= SEG + 1;
            float z = C[ring * (SEG + 1)].z;
            for (int j = 0; j <= SEG; j++) { var r = C[ring * (SEG + 1) + j]; C[i * (SEG + 1) + j] = new Vector3(r.x * f, cy + (r.y - cy) * f, z + dz * (1 - f * f)); }
        }

        void Wiggle(float spd)
        {
            float amp = 0.02f + Mathf.Min(spd, 5) * 0.01f, ph = walk * 0.5f;
            for (int i = 0; i < curP.Length; i++)
            {
                float z = baseP[i].z, wgt = z < -0.3f ? 0.5f : z > 0.35f ? 1 + (z - 0.35f) * 1.4f : 0.25f;
                outP[i].x = curP[i].x + Mathf.Sin(ph - z * 3.2f) * amp * wgt;
            }
            skin.vertices = outP;
        }

        // ---------- ripping ----------
        public void ApplyLost(Part lost)
        {
            bool cutChanged = ((Lost ^ lost) & (Part.Head | Part.Tail)) != 0;
            Lost = lost;
            if (armHip[0]) armHip[0].gameObject.SetActive((lost & Part.ArmL) == 0);
            if (armHip[1]) armHip[1].gameObject.SetActive((lost & Part.ArmR) == 0);
            if (legHip[0]) legHip[0].gameObject.SetActive((lost & Part.LegL) == 0);
            if (legHip[1]) legHip[1].gameObject.SetActive((lost & Part.LegR) == 0);
            foreach (var t in headParts) t.gameObject.SetActive((lost & Part.Head) == 0);
            foreach (var kv in stumps) kv.Value.SetActive(Gore.On && (lost & kv.Key) != 0);
            if (cutChanged) ApplyCut();
        }

        // tear a part off: a copy flies away, the part vanishes from the body and the stump bleeds
        public void RipOff(Part p)
        {
            Transform src = p == Part.ArmL ? armHip[0] : p == Part.ArmR ? armHip[1] : p == Part.LegL ? legHip[0] : p == Part.LegR ? legHip[1] : null;
            Vector3 at; Transform piece;
            if (src != null)
            {
                at = src.position;
                piece = Instantiate(src.gameObject, src.position, src.rotation).transform;
                piece.localScale = src.lossyScale;
            }
            else if (p == Part.Head)
            {
                at = headParts.Count > 0 ? headParts[0].position : transform.position + Vector3.up;
                piece = new GameObject("Head").transform;
                var mb = new MB(); mb.Ellipsoid(Vector3.zero, W3(0.15f, 0.12f, 0.22f), 18, 12); mb.Make("Skull", piece, skinM);
                for (int s = -1; s <= 1; s += 2)
                {
                    var e = new MB(); e.Ellipsoid(W3(s * 0.11f, 0.06f, -0.08f), W3(0.054f, 0.058f, 0.05f), 16, 10); e.Make("Eye", piece, eyeWM);
                    var m = new MB(); m.Ellipsoid(W3(s * 0.11f, 0.065f, -0.125f), W3(0.031f, 0.034f, 0.02f), 12, 8); m.Make("Pupil", piece, eyeMM);
                }
                piece.position = at; piece.rotation = body.rotation; piece.localScale = Vector3.one * USC * visual.lossyScale.x;
            }
            else
            {
                var pr = Prof(0.62f); var w = BendYZ(pr.z, 0.62f);
                at = body.TransformPoint(U(W3(0, w.x, w.y)));
                piece = new GameObject("Tail").transform;
                var mb = new MB(); mb.Limb(Vector3.zero, W3(0, 0.02f, 0.75f), 0.13f, 0.02f); mb.Make("Tail", piece, skinM);
                piece.position = at; piece.rotation = body.rotation; piece.localScale = Vector3.one * USC * visual.lossyScale.x;
            }
            Vector3 outward = at - transform.position; outward.y = 0;
            if (outward.sqrMagnitude < 0.01f) outward = Random.insideUnitSphere;
            outward.y = 0; outward.Normalize();
            Gore.Fling(piece, outward);
            Gore.Spray(at, outward, p == Part.Head ? 60 : 35);
        }

        // the Hollow Idol's grieving statue poses: arm lift L/R, leg L/R
        public void StatuePose(float aL, float aR, float lL, float lR, float lean, float ax, float az, float kx, float kz)
        {
            if (!bent) SetBent(true);
            body.localRotation = Q(UPX - lean, 0, 0);
            body.localPosition = new Vector3(0, UOY, 0);
            float[] a = { aL, aR }, l = { lL, lR };
            for (int i = 0; i < 2; i++)
            {
                float sx = i == 0 ? -1 : 1;
                armHip[i].localRotation = Q(-a[i] * ax, 0, sx * az);
                armKnee[i].localRotation = Qzxy(-kx, 0, sx * kz);
                legHip[i].localPosition = U(W3(sx * LHX, LHY, LHZ));
                legHip[i].localRotation = Q(l[i], 0, sx * 0.08f);
                legKnee[i].localRotation = Q(Mathf.Max(0, -l[i]) * 1.2f + 0.1f, 0, 0);
                legAnk[i].localRotation = Q(-l[i] * 0.5f, 0, 0);
            }
        }

        // ---------- animation: the web game's upright walk and death fall ----------
        public void Animate(float speed, bool inAir, bool alive, float dt)
        {
            int legs = GG.LegsLeft(Lost);
            if (!alive)
            {
                if (fallT < 0) { fallT = 0; fallS = Random.value < 0.5f ? -1 : 1; fall0 = new Vector3(body.localPosition.y, UPX, 0); }
                fallT += dt;
                float T = 0.55f, u = Mathf.Min(1, fallT / T), k = u * u;
                float bo = fallT > T ? Mathf.Max(0, Mathf.Sin((fallT - T) * 14) * Mathf.Exp(-(fallT - T) * 7)) * 0.06f : 0;
                if (fallT > 0.25f) SetBent(false);
                body.localPosition = new Vector3(0, fall0.x + (-0.16f - fall0.x) * k + bo, 0);
                body.localRotation = Q(fall0.y + (0.05f - fall0.y) * k, 0, 1.45f * fallS * k);
                for (int i = 0; i < 2; i++)
                {
                    float sx = i == 0 ? -1 : 1;
                    armHip[i].localRotation = Q(0, sx * 0.6f * k, -sx * (ARM_DROP + (0.9f - ARM_DROP) * k) + Mathf.Sin(fallT * 9) * 0.15f * (1 - u));
                    armKnee[i].localRotation = Qzxy(0.4f * (1 - k), 0, 0);
                    legHip[i].localPosition = U(W3(sx * (LHX + (0.25f - LHX) * k), LHY + (-0.22f - LHY) * k, LHZ + (0.25f - LHZ) * k));
                    legHip[i].localRotation = Q(1.3f * k, 0, sx * 0.5f * k);
                    legKnee[i].localRotation = Q(0.3f * k + 0.6f * (1 - k), 0, 0);
                    legAnk[i].localRotation = Quaternion.identity;
                }
                return;
            }
            fallT = -1;
            if (!bent) SetBent(true);
            float e = 1 - Mathf.Exp(-8 * dt);
            mv += (Mathf.Min(1, speed / 4.5f) - mv) * e;
            air += ((inAir ? 1 : 0) - air) * (1 - Mathf.Exp(-10 * dt));
            float gnd = 1 - air, run = Mathf.Clamp01((speed - 4) / 2.5f), tt = Time.time + walk * 0.01f;
            walk += dt * (gnd * (1.5f + speed * 2.3f));
            float c = walk;
            for (int i = 0; i < 2; i++)
            {
                float sx = i == 0 ? -1 : 1;
                // legs: hip swings, knee folds while the foot is lifted, ankle keeps the sole flat
                float ph = c + (sx < 0 ? 0 : Mathf.PI), sn = Mathf.Sin(ph), lift = Mathf.Max(0, Mathf.Cos(ph));
                float sw = (0.55f + 0.25f * run) * mv, hx = -sn * sw, kx = lift * (0.9f + 0.5f * run) * mv + 0.12f, ax = -(hx + kx) * 0.85f + 0.05f;
                hx = hx * gnd - 0.9f * air; kx = kx * gnd + 1.3f * air; ax = ax * gnd - 0.4f * air;
                if (legs < 2) { hx *= 0.6f; kx *= 0.6f; }
                legHip[i].localPosition = U(W3(sx * LHX, LHY, LHZ));
                legHip[i].localRotation = Q(hx, 0, sx * (0.06f + 0.04f * mv));
                legKnee[i].localRotation = Q(kx, 0, 0);
                legAnk[i].localRotation = Q(ax, 0, 0);
                // arms hang at the sides and swing against the legs
                float aph = c + (sx < 0 ? Mathf.PI : 0), asw = Mathf.Sin(aph) * (0.5f + 0.4f * run) * mv, idle = 0.04f * Mathf.Sin(tt * 1.7f + sx);
                float dz = ARM_DROP - 0.25f * air - 0.1f * run, fx = -asw * gnd - 1.0f * air + idle;
                armHip[i].localRotation = Q(fx, 0, -sx * dz);
                // elbows bend forward, like a real arm
                armKnee[i].localRotation = Qzxy((0.35f + 0.6f * run) * gnd + 0.5f * air + 0.25f * mv * Mathf.Max(0, -Mathf.Sin(aph)), 0, sx * (dz - 0.15f));
            }
            float bob = Mathf.Abs(Mathf.Sin(c)) * 0.035f * mv * gnd, breathe = 0.006f * Mathf.Sin(tt * 2.2f) * (1 - mv);
            body.localRotation = Q(UPX + (0.1f * mv + 0.12f * run) * gnd + 0.03f * Mathf.Cos(c * 2) * mv * gnd - 0.12f * air, 0, 0.06f * Mathf.Sin(c) * mv * gnd);
            body.localPosition = new Vector3(0, UOY + bob + breathe + 0.02f * air - (legs == 0 ? LEGUP * 0.8f : legs == 1 ? 0.04f : 0), 0);
            Wiggle(speed);
            Drive();
        }

        // ---------- VR driving: head look, talking and arms reaching for tracked hands ----------
        public float headYaw, headPitch, mouthOpen;   // degrees, degrees, 0..1
        public Vector3? handTargetL, handTargetR;      // world positions for the hands to reach
        readonly Dictionary<Transform, (Vector3 p, Quaternion r)> hb = new Dictionary<Transform, (Vector3, Quaternion)>();

        public void Drive()
        {
            bool head = Mathf.Abs(headYaw) > 0.5f || Mathf.Abs(headPitch) > 0.5f || mouthOpen > 0.02f || headWasMoved;
            if (head && (Lost & Part.Head) == 0)
            {
                headWasMoved = Mathf.Abs(headYaw) > 0.5f || Mathf.Abs(headPitch) > 0.5f || mouthOpen > 0.02f;
                var pivot = U(W3(0, NY, NZ));
                var up = body.InverseTransformDirection(Vector3.up); var right = body.InverseTransformDirection(transform.right);
                var q = Quaternion.AngleAxis(Mathf.Clamp(headYaw, -75, 75), up) * Quaternion.AngleAxis(Mathf.Clamp(headPitch, -50, 50), right);
                var mp = U(W3(0, 0.0f, -0.62f)); var mq = Quaternion.AngleAxis(mouthOpen * 28f, right);
                for (int i = 0; i < curP.Length; i++)
                {
                    float z = baseP[i].z;
                    if (z > NZ + 0.06f) continue;
                    float w = Mathf.Clamp01((NZ + 0.06f - z) / 0.1f);
                    var cu = U(curP[i]); var p = new Vector3(outP[i].x, cu.y, cu.z);
                    if (z < -0.62f && baseP[i].y < Prof(z).z) p = mp + mq * (p - mp);   // lower jaw drops while talking
                    outP[i] = pivot + Quaternion.Slerp(Quaternion.identity, q, w) * (p - pivot);
                }
                skin.vertices = outP;
                foreach (var t in headParts)
                {
                    if (!hb.TryGetValue(t, out var b)) continue;
                    t.localPosition = pivot + q * (b.p - pivot); t.localRotation = q * b.r;
                }
            }
            Reach(0, handTargetL); Reach(1, handTargetR);
        }
        bool headWasMoved;

        // two-bone IK: shoulder -> elbow -> hand, elbow pointing down and back
        void Reach(int i, Vector3? target)
        {
            if (!target.HasValue || armHip[i] == null || !armHip[i].gameObject.activeSelf) return;
            float sx = i == 0 ? -1 : 1;
            Vector3 S = armHip[i].position, E0 = armKnee[i].position, H0 = armKnee[i].TransformPoint(U(W3(0, -0.245f, -0.01f)));
            float L1 = Vector3.Distance(S, E0), L2 = Vector3.Distance(E0, H0);
            Vector3 T = target.Value, d = T - S; float D = Mathf.Clamp(d.magnitude, 0.01f, (L1 + L2) * 0.999f); d = d.normalized;
            Vector3 pole = (-transform.up * 0.7f - transform.forward * 0.35f + transform.right * sx * 0.4f).normalized;
            Vector3 bend = (pole - d * Vector3.Dot(pole, d)).normalized;
            float a = (L1 * L1 + D * D - L2 * L2) / (2 * L1 * D), along = L1 * a, h = L1 * Mathf.Sqrt(Mathf.Max(0, 1 - a * a));
            Vector3 E = S + d * along + bend * h;
            armHip[i].rotation = Quaternion.FromToRotation(E0 - S, E - S) * armHip[i].rotation;
            H0 = armKnee[i].TransformPoint(U(W3(0, -0.245f, -0.01f)));
            Vector3 Ep = armKnee[i].position;
            armKnee[i].rotation = Quaternion.FromToRotation(H0 - Ep, S + d * D - Ep) * armKnee[i].rotation;
        }
    }
}

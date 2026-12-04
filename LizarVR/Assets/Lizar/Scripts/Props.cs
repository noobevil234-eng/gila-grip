using System.Collections.Generic;
using UnityEngine;
using static Lizar.WX;

namespace Lizar
{
    // Small models from the web game: talon hands, the goo blaster, the clay cat grenade, the sun spirit,
    // the Fish Golem's cleaver, the Rustgrip's grabber claw, the Merrymaker's chainsaw and human hands.
    public static class Props
    {
        // ---------- talon hand: jointed scaly toes with hooked claws ----------
        public class Finger { public Transform c0, j1, j2; public float spread, cur = 0.3f; public bool thumb; }
        public class Talon { public Transform root; public readonly List<Finger> fingers = new List<Finger>(); }
        public struct Toe { public Vector3 at, dir; public float len, r, tl, tr, spread, curl; public bool thumb; }

        public static Talon TalonHand(Transform parent, Material mat, Material cmat, Toe[] toes)
        {
            var H = new Talon { root = new GameObject("Talons").transform };
            H.root.SetParent(parent, false);
            foreach (var f in toes)
            {
                var bse = new GameObject("Toe").transform; bse.SetParent(H.root, false);
                bse.localPosition = U(f.at); bse.localRotation = FromTo(new Vector3(0, 0, -1), f.dir.normalized);
                var c0 = new GameObject("c0").transform; c0.SetParent(bse, false);
                float L1 = f.len * 0.5f, L2 = f.len * 0.5f, r = f.r;
                var m0 = new MB(); m0.Limb(Vector3.zero, V(0, 0, -L1), r, r * 0.88f); Pad(m0, -L1 * 0.45f, r * 1.08f); m0.Make("Knuckle", c0, mat);
                var j1 = Group("j1", c0, V(0, 0, -L1));
                var m1 = new MB(); m1.Limb(Vector3.zero, V(0, 0, -L2), r * 0.88f, r * 0.75f); Pad(m1, -L2 * 0.5f, r * 0.98f); m1.Make("Joint", j1, mat);
                var j2 = Group("j2", j1, V(0, 0, -L2));
                var m2 = new MB(); m2.Claw(V(0, r * 0.2f, 0), V(0, -0.15f, -1), f.tl, f.tr, f.curl > 0 ? f.curl : 0.5f); m2.Make("Claw", j2, cmat);
                H.fingers.Add(new Finger { c0 = c0, j1 = j1, j2 = j2, spread = f.spread, thumb = f.thumb });
            }
            return H;
        }
        static void Pad(MB b, float z, float rr) => b.Ellipsoid(V(0, -rr * 0.25f, z), new Vector3(rr, rr * 0.8f, rr * 1.1f), 9, 7);

        // curl 0 open .. 1 clenched; spread pushes the toes apart
        public static void Pose(Talon H, float[] curls, float spread = 0)
        {
            for (int i = 0; i < H.fingers.Count; i++)
            {
                var f = H.fingers[i]; float c = curls[Mathf.Min(i, curls.Length - 1)], k = f.thumb ? 1.2f : 1f; f.cur = c;
                f.c0.localRotation = Q(-(0.1f + 0.75f * c) * k, f.spread * spread, 0);
                f.j1.localRotation = Q(-(0.05f + 0.95f * c) * k, 0, 0);
                f.j2.localRotation = Q(-(0.8f * c) * k, 0, 0);
            }
        }

        // the player's first-person lizard hand: a palm with three toes and a thumb
        public static Talon PlayerHand(Transform parent, int side, Material skin, Material claw)
        {
            Part(SG, skin, parent, V(0, 0, 0), new Vector3(0.8f * 0.075f, 0.62f * 0.075f, 0.85f * 0.075f));
            var H = TalonHand(parent, skin, claw, new[] {
                new Toe{at=V(-0.03f,0,-0.05f),dir=V(-0.3f,-0.05f,-1),len=0.09f,r=0.017f,tl=0.095f,tr=0.014f,spread=-0.35f,curl=0.6f},
                new Toe{at=V(0,0.004f,-0.058f),dir=V(0,0,-1),len=0.1f,r=0.018f,tl=0.105f,tr=0.015f,curl=0.6f},
                new Toe{at=V(0.03f,0,-0.05f),dir=V(0.3f,-0.05f,-1),len=0.09f,r=0.017f,tl=0.095f,tr=0.014f,spread=0.35f,curl=0.6f},
                new Toe{at=V(-side*0.045f,-0.01f,-0.015f),dir=V(-side*0.85f,-0.1f,-0.45f),len=0.055f,r=0.016f,tl=0.09f,tr=0.015f,curl=0.6f,thumb=true}});
            Pose(H, new[] { 0.3f });
            return H;
        }

        // ---------- goo blaster ----------
        public static Transform Blaster(Transform parent, out Transform tank)
        {
            var g = new GameObject("GooBlaster").transform; g.SetParent(parent, false);
            var body = Mat(0xff7a2f, 0.7f); var tankM = Emissive(0xf59aa6, 0x5a1020, 0.6f); var dk = Mat(0x2b120b, 0.8f);
            Part(Box(0.07f, 0.08f, 0.2f), body, g, V(0, 0.02f, -0.04f));
            tank = Part(SG, tankM, g, V(0, 0.09f, 0), new Vector3(0.05f, 0.05f, 0.07f)); tank.name = "Tank";
            Part(Cyl(0.022f, 0.03f, 0.16f, 10), dk, g, V(0, 0.02f, -0.2f), null, V(Mathf.PI / 2, 0, 0));
            Part(Torus(0.032f, 0.012f, 6, 12, Mathf.PI * 2), body, g, V(0, 0.02f, -0.28f));
            Part(Box(0.04f, 0.09f, 0.05f), dk, g, V(0, -0.05f, 0.02f), null, V(0.3f, 0, 0));
            return g;
        }

        // ---------- clay cat grenade ----------
        public static Transform Cat(Transform parent)
        {
            var g = new GameObject("ClayCat").transform; g.SetParent(parent, false);
            var fur = Mat(0xf0a35c); var stripe = Mat(0xa85a2a); var pale = Mat(0xfde8cc);
            var eyeW = Mat(0xfbf8f2, 0.18f); var eyeM = Mat(0x0d0d0d, 0.08f); var dark = Mat(0x24140f);
            Part(SGe, fur, g, V(0, 0, 0.02f), new Vector3(0.11f, 0.09f, 0.13f));
            for (int k = 0; k < 3; k++) Part(SGe, stripe, g, V(0, 0.06f, -0.02f + k * 0.05f), new Vector3(0.1f, 0.03f, 0.014f));
            Part(SGe, fur, g, V(0, 0.07f, -0.12f), new Vector3(0.085f, 0.075f, 0.075f));
            Part(SGe, pale, g, V(0, 0.045f, -0.185f), new Vector3(0.04f, 0.03f, 0.025f));
            for (int s = -1; s <= 1; s += 2)
            {
                Part(Cone(0.03f, 0.06f, 4), fur, g, V(s * 0.045f, 0.145f, -0.12f), null, V(0, 0, -s * 0.25f));
                Part(SGe, eyeW, g, V(s * 0.033f, 0.09f, -0.185f), new Vector3(0.016f, 0.018f, 0.01f));
                Part(SGe, eyeM, g, V(s * 0.033f, 0.09f, -0.193f), new Vector3(0.005f, 0.014f, 0.004f));
                Part(SGe, fur, g, V(s * 0.06f, -0.07f, -0.06f), new Vector3(0.025f, 0.03f, 0.025f));
                Part(SGe, fur, g, V(s * 0.06f, -0.07f, 0.08f), new Vector3(0.025f, 0.03f, 0.025f));
            }
            Part(SGs, dark, g, V(0, 0.06f, -0.205f), new Vector3(0.01f, 0.008f, 0.006f));
            var tl = new MB(); tl.Limb(V(0, 0.02f, 0.14f), V(0, 0.16f, 0.26f), 0.022f, 0.014f); tl.Make("Tail", g, fur);
            return g;
        }

        // ---------- sun spirit guardian (sandstone body, sun-disc mask, sand fists) ----------
        public class Spirit { public Transform root; public Transform[] fists; }
        public static Spirit Guardian(Transform parent, Color accentCol)
        {
            var g = new GameObject("SunSpirit").transform; g.SetParent(parent, false);
            var stone = Emissive(0xe7b98c, 0x6a3a10, 0.9f); var glow = GG.Fx(GG.Hex(0xffd04a)); var accent = GG.Fx(accentCol);
            Part(Cyl(0.16f, 0.05f, 0.5f, 8), stone, g, V(0, -0.05f, 0));
            Part(Cyl(0.2f, 0.16f, 0.14f, 8), stone, g, V(0, 0.25f, 0));
            for (int k = 0; k < 3; k++) Part(Torus(0.11f - k * 0.025f, 0.015f, 5, 14, Mathf.PI * 2), accent, g, V(0, -0.08f - k * 0.12f, 0), null, V(Mathf.PI / 2, 0, 0));
            var head = Group("Head", g, V(0, 0.48f, 0));
            Part(Cyl(0.15f, 0.15f, 0.004f, 16), glow, head, V(0, 0, 0.01f), null, V(Mathf.PI / 2, 0, 0));
            Part(SG, stone, head, V(0, 0, -0.02f), new Vector3(0.12f, 0.13f, 0.08f));
            for (int k = 0; k < 10; k++) { float a = k / 10f * Mathf.PI * 2; Part(Cone(0.025f, 0.09f, 4), glow, head, V(Mathf.Cos(a) * 0.19f, Mathf.Sin(a) * 0.19f, 0.01f), null, V(0, 0, a - Mathf.PI / 2)); }
            var eyeD = Mat(0x2b120b);
            for (int s = -1; s <= 1; s += 2) Part(SGs, eyeD, head, V(s * 0.045f, 0.02f, -0.095f), new Vector3(0.025f, 0.015f, 0.01f));
            var fists = new Transform[2];
            for (int i = 0; i < 2; i++) fists[i] = Part(SG, stone, g, V((i == 0 ? -1 : 1) * 0.24f, 0.12f, -0.05f), new Vector3(0.07f, 0.07f, 0.08f));
            return new Spirit { root = g, fists = fists };
        }

        // ---------- the Fish Golem's cleaver ----------
        public static Transform Cleaver(Transform parent)
        {
            var g = new GameObject("Cleaver").transform; g.SetParent(parent, false);
            var steel = Emissive(0xb9c2cc, 0x1a1e24, 0.32f); var hone = Emissive(0xffffff, 0x3a4048, 0.15f);
            var wood = Mat(0x5a3520, 0.75f); var brass = Emissive(0xd4ae58, 0x2a1e08, 0.35f); var dark = Mat(0x1a1410, 0.9f);
            var shape = new List<Vector2> { new Vector2(-0.075f, 0.055f), new Vector2(0.06f, 0.055f) };
            shape.AddRange(Paint.Quad(new Vector2(0.06f, 0.055f), new Vector2(0.092f, 0.12f), new Vector2(0.088f, 0.2f), 8).GetRange(1, 8));
            shape.AddRange(Paint.Quad(new Vector2(0.088f, 0.2f), new Vector2(0.086f, 0.262f), new Vector2(0.06f, 0.272f), 6).GetRange(1, 6));
            shape.Add(new Vector2(-0.062f, 0.272f)); shape.Add(new Vector2(-0.075f, 0.264f));
            var blade = new MB(); blade.Extrude(shape, 0.012f); blade.Make("Blade", g, steel);
            var edge = new List<Vector3>();
            foreach (var p in Paint.Quad(new Vector2(0.062f, 0.06f), new Vector2(0.094f, 0.12f), new Vector2(0.091f, 0.2f), 6)) edge.Add(new Vector3(p.x, p.y, 0));
            foreach (var p in Paint.Quad(new Vector2(0.091f, 0.2f), new Vector2(0.089f, 0.262f), new Vector2(0.062f, 0.27f), 6)) edge.Add(new Vector3(p.x, p.y, 0));
            var em = new MB(); em.Curve(edge, 16, 0.004f, 5); em.Make("Edge", g, hone);
            Part(Cyl(0.013f, 0.013f, 0.016f, 12), dark, g, V(-0.045f, 0.235f, 0), null, V(Mathf.PI / 2, 0, 0));
            Part(Cyl(0.019f, 0.022f, 0.14f, 14), wood, g, V(-0.05f, -0.02f, 0), new Vector3(1, 1, 0.72f));
            Part(SG, wood, g, V(-0.05f, -0.09f, 0), new Vector3(0.023f, 0.016f, 0.017f));
            Part(Cyl(0.024f, 0.022f, 0.022f, 14), brass, g, V(-0.05f, 0.052f, 0), new Vector3(1, 1, 0.75f));
            foreach (var y in new[] { -0.06f, -0.015f, 0.03f }) Part(Cyl(0.0055f, 0.0055f, 0.036f, 8), brass, g, V(-0.05f, y, 0), null, V(Mathf.PI / 2, 0, 0));
            return g;
        }

        // ---------- the Rustgrip's grabber: lattice shaft, hex hub, three jointed prongs ----------
        public class Crane { public Transform root; public readonly List<(Transform j1, Transform j2)> prongs = new List<(Transform, Transform)>(); }
        static Mesh craneShaft, craneHub, craneP1, craneP2;
        public static Crane CraneHook(Transform parent, Material steel, Material rust)
        {
            if (craneShaft == null)
            {
                var sh = new MB(); int[,] L = { { -1, -1 }, { 1, -1 }, { 1, 1 }, { -1, 1 } };
                for (int i = 0; i < 4; i++) { int m = sh.Count; sh.Box(0.01f, 0.01f, 0.16f); sh.Xf(m, V(L[i, 0] * 0.022f, L[i, 1] * 0.022f, 0.1f), Quaternion.identity, Vector3.one); }
                for (int k = 0; k < 6; k++)
                {
                    float z = 0.03f + k * 0.026f;
                    for (int s = -1; s <= 1; s += 2)
                    {
                        int m = sh.Count; sh.Box(0.05f, 0.008f, 0.006f); sh.Xf(m, V(0, s * 0.022f, z), Quaternion.identity, Vector3.one);
                        m = sh.Count; sh.Box(0.008f, 0.05f, 0.006f); sh.Xf(m, V(s * 0.022f, 0, z), Quaternion.identity, Vector3.one);
                    }
                    int d = sh.Count; sh.Box(0.006f, 0.06f, 0.006f); sh.Xf(d, V(0.022f, 0, z + 0.013f), QW(0, 0, k % 2 == 1 ? 0.78f : -0.78f), Vector3.one);
                }
                craneShaft = sh.MakeMesh("CraneShaft");
                var hb = new MB(); int h0 = hb.Count; hb.Cyl(0.052f, 0.052f, 0.05f, 6); hb.Xf(h0, Vector3.zero, QW(Mathf.PI / 2, 0, 0), Vector3.one);
                int h1 = hb.Count; hb.Cyl(0.03f, 0.045f, 0.025f, 6); hb.Xf(h1, V(0, 0, 0.035f), QW(Mathf.PI / 2, 0, 0), Vector3.one);
                craneHub = hb.MakeMesh("CraneHub");
                var p1 = new MB(); int a0 = p1.Count; p1.Box(0.034f, 0.012f, 0.1f); p1.Xf(a0, V(0, 0, -0.05f), Quaternion.identity, Vector3.one);
                int a1 = p1.Count; p1.Cyl(0.009f, 0.009f, 0.044f, 8); p1.Xf(a1, Vector3.zero, QW(0, 0, Mathf.PI / 2), Vector3.one);
                craneP1 = p1.MakeMesh("ProngA");
                var p2 = new MB(); int b0 = p2.Count; p2.Box(0.03f, 0.011f, 0.07f); p2.Xf(b0, V(0, 0, -0.035f), Quaternion.identity, Vector3.one);
                int b1 = p2.Count; p2.Cyl(0.0002f, 0.017f, 0.04f, 4); p2.Xf(b1, V(0, 0, -0.088f), QW(-Mathf.PI / 2, 0, 0), new Vector3(1, 0.4f, 1));
                craneP2 = p2.MakeMesh("ProngB");
            }
            var C = new Crane { root = new GameObject("Grabber").transform }; C.root.SetParent(parent, false);
            Part(craneShaft, steel, C.root, Vector3.zero); Part(craneHub, rust, C.root, Vector3.zero);
            for (int k = 0; k < 3; k++)
            {
                float a = k / 3f * Mathf.PI * 2 + Mathf.PI / 2;
                var bse = Group("Prong", C.root, V(Mathf.Cos(a) * 0.038f, Mathf.Sin(a) * 0.038f, -0.022f)); bse.localRotation = Q(0, 0, a);
                var j1 = new GameObject("j1").transform; j1.SetParent(bse, false); Part(craneP1, steel, j1, Vector3.zero);
                var j2 = Group("j2", j1, V(0, 0, -0.1f)); Part(craneP2, rust, j2, Vector3.zero);
                C.prongs.Add((j1, j2));
            }
            CraneOpen(C, 0.4f);
            return C;
        }
        // open 0 = clamped shut, 1 = spread wide
        public static void CraneOpen(Crane C, float o)
        {
            foreach (var p in C.prongs) { p.j1.localRotation = Q(0, -(0.05f + 0.75f * o), 0); p.j2.localRotation = Q(0, 0.5f + 0.55f * (1 - o) - 0.2f * o, 0); }
        }

        // ---------- the Merrymaker's chainsaw, with a chain that runs round the bar ----------
        public class Saw { public Transform root; public readonly List<Transform> teeth = new List<Transform>(); public float ph; }
        public static Saw Chainsaw(Transform parent)
        {
            var S = new Saw { root = new GameObject("Chainsaw").transform }; S.root.SetParent(parent, false);
            var body = Mat(0xc2461d, 0.55f); var metal = Mat(0x9aa0a6, 0.35f, 0.7f); var dark = Mat(0x26262a, 0.6f, 0.4f);
            var g = S.root;
            Part(Box(0.15f, 0.17f, 0.3f), body, g, V(0, 0, 0)); Part(Box(0.155f, 0.06f, 0.12f), dark, g, V(0, -0.08f, 0.04f));
            Part(Cyl(0.035f, 0.035f, 0.06f, 10), dark, g, V(0.09f, 0.02f, 0.05f), null, V(0, 0, Mathf.PI / 2));
            Part(Torus(0.075f, 0.014f, 6, 14, Mathf.PI), dark, g, V(0, 0.085f, -0.02f), null, V(0, Mathf.PI / 2, 0));
            Part(Box(0.04f, 0.05f, 0.16f), dark, g, V(0, 0, 0.22f));
            Part(Cyl(0.02f, 0.02f, 0.05f, 8), metal, g, V(-0.05f, 0.1f, 0.08f));
            var bar = Group("Bar", g, V(0, -0.01f, -0.15f));
            Part(Box(0.022f, 0.075f, 0.72f), metal, bar, V(0, 0, -0.36f));
            Part(Cyl(0.0375f, 0.0375f, 0.022f, 14), metal, bar, V(0, 0, -0.72f), null, V(0, 0, Mathf.PI / 2));
            var tg = Box(0.03f, 0.014f, 0.03f);
            for (int i = 0; i < 28; i++) S.teeth.Add(Part(tg, dark, bar, Vector3.zero));
            SawChain(S, 0, 0);
            return S;
        }
        public static void SawChain(Saw S, float dt, float speed)
        {
            S.ph = (S.ph + dt * speed) % 1f;
            const float L = 0.72f, R = 0.044f; float per = 2 * L + Mathf.PI * 2 * R; int n = S.teeth.Count;
            for (int i = 0; i < n; i++)
            {
                float d = ((i / (float)n + S.ph) % 1f) * per; Vector3 p; float rx;
                if (d < L) { p = V(0, R, -d); rx = 0; }
                else if ((d -= L) < Mathf.PI * R) { float a = d / R; p = V(0, Mathf.Cos(a) * R, -L - Mathf.Sin(a) * R); rx = -a; }
                else if ((d -= Mathf.PI * R) < L) { p = V(0, -R, -L + d); rx = Mathf.PI; }
                else { d -= L; float a = d / R; p = V(0, -Mathf.Cos(a) * R, Mathf.Sin(a) * R); rx = Mathf.PI - a; }
                S.teeth[i].localPosition = U(p); S.teeth[i].localRotation = Q(rx, 0, 0);
            }
        }

        // ---------- a human hand: palm, four two-jointed fingers that curl by 'grip', and a thumb ----------
        public static void HumanHand(Transform par, int sx, float grip, Material M)
        {
            Part(Box(0.075f, 0.085f, 0.03f), M, par, V(0, -0.035f, 0));
            Part(SGe, M, par, V(0, -0.035f, 0.004f), new Vector3(0.04f, 0.045f, 0.02f));
            var fg1 = Cached("fg1", b => { int m = b.Count; b.Cyl(0.009f, 0.0085f, 0.035f, 6); b.Xf(m, V(0, -0.0175f, 0), Quaternion.identity, Vector3.one); });
            var fg2 = Cached("fg2", b => { int m = b.Count; b.Cyl(0.0085f, 0.007f, 0.03f, 6); b.Xf(m, V(0, -0.015f, 0), Quaternion.identity, Vector3.one); });
            var thg = Cached("thumb", b => { int m = b.Count; b.Cyl(0.01f, 0.008f, 0.045f, 6); b.Xf(m, V(0, -0.022f, 0), Quaternion.identity, Vector3.one); });
            float[] lens = { 0.9f, 1, 0.95f, 0.78f };
            for (int f = 0; f < 4; f++)
            {
                var k = Group("Finger", par, V((f - 1.5f) * 0.018f, -0.078f, 0)); k.localRotation = Q(grip * 0.9f, 0, 0); k.localScale = new Vector3(1, lens[f], 1);
                Part(fg1, M, k, Vector3.zero); Part(SGs, M, k, Vector3.zero, Vector3.one * 0.0095f);
                var k2 = Group("Tip", k, V(0, -0.035f, 0)); k2.localRotation = Q(grip * 1.1f, 0, 0);
                Part(fg2, M, k2, Vector3.zero); Part(SGs, M, k2, V(0, -0.03f, 0), Vector3.one * 0.007f);
            }
            var th = Group("Thumb", par, V(-sx * 0.035f, -0.025f, -0.01f)); th.localRotation = Q(grip * 0.6f, 0, sx * 0.7f);
            Part(thg, M, th, Vector3.zero);
        }

        // ---------- ragged cloth edge: a ring of downward-pointing tatters ----------
        public static void Jag(Transform par, float y, float r, int n, Material M, float minH, float maxH, float ry = 1)
        {
            for (int i = 0; i < n; i++)
            {
                if (Random.value < 0.18f) continue;
                float a = i / (float)n * Mathf.PI * 2, h = minH + Random.value * (maxH - minH);
                Part(Cone(0.035f * (6.28f * r / n / 0.07f), h, 3), M, par, V(Mathf.Cos(a) * r, y - h / 2, Mathf.Sin(a) * r * ry), null, V(Mathf.PI, -a, 0));
            }
        }
    }
}

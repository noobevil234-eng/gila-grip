using System.Collections.Generic;
using UnityEngine;
using static Lizar.WX;

namespace Lizar
{
    // The five monsters from the web game, rebuilt part for part with their animations.
    // The Raptor component drives them: it sets these fields every frame and calls Tick.
    public abstract class MonsterLook : MonoBehaviour
    {
        public Vector3 vel;
        public bool air, stunned, frozen;
        public float jawT, armT, slamT, actT;   // bite, claw reach, tail swing (0.8 s countdowns), special swing
        // VR driving: where the player's head looks, where their hands are, how loud they are talking
        public Vector3? handL, handR;
        public float headYaw, headPitch, talk;
        public virtual float TagHeight => 3.4f;
        public virtual float DizzyHeight => 2.7f;
        public abstract void Build();
        public abstract void Tick(float dt);
        protected float hs => new Vector3(vel.x, 0, vel.z).magnitude;
        protected static float Smooth(float cur, float target, float rate, float dt) => cur + (target - cur) * (1 - Mathf.Exp(-rate * dt));
        protected void Look(Transform head)
        {
            if (head == null || (Mathf.Abs(headYaw) < 0.5f && Mathf.Abs(headPitch) < 0.5f)) return;
            head.rotation = Quaternion.AngleAxis(Mathf.Clamp(headYaw, -80, 80), transform.up) * Quaternion.AngleAxis(Mathf.Clamp(headPitch, -50, 50), transform.right) * head.rotation;
        }
        protected void Reach(Transform upper, Transform lower, System.Func<Vector3> tip, Vector3? target, float side)
        {
            if (!target.HasValue || upper == null) return;
            WX.TwoBone(upper, lower, tip, target.Value, -transform.up * 0.7f - transform.forward * 0.3f + transform.right * side * 0.5f);
        }
    }

    // ============ Canyon Raptor: a towering blue-teal clay raptor ============
    public class RaptorLook : MonsterLook
    {
        const float MON_K = 1.4f;
        Transform g, hd, jaw;
        readonly List<(Transform sh, Transform el, int s, Props.Talon H)> arms = new List<(Transform, Transform, int, Props.Talon)>();
        readonly List<(Transform hip, Transform kn, Transform an)> legs = new List<(Transform, Transform, Transform)>();
        Mesh torso; Vector3[] basePos, outPos;
        float walk, mv, airS;
        static readonly float[,] T = { { -0.56f, 0.02f, 0.02f, 1.36f }, { -0.5f, 0.2f, 0.22f, 1.34f }, { -0.36f, 0.27f, 0.31f, 1.28f }, { -0.1f, 0.3f, 0.34f, 1.22f }, { 0.2f, 0.27f, 0.3f, 1.16f },
            { 0.5f, 0.18f, 0.2f, 1.16f }, { 0.9f, 0.11f, 0.12f, 1.2f }, { 1.4f, 0.06f, 0.065f, 1.16f }, { 1.9f, 0.025f, 0.03f, 1.06f }, { 2.12f, 0.004f, 0.004f, 1.0f } };
        static Vector3 Mp(float z)
        {
            for (int i = 1; i < T.GetLength(0); i++)
                if (z <= T[i, 0])
                {
                    float t = (z - T[i - 1, 0]) / (T[i, 0] - T[i - 1, 0]), s = 0.5f * t + 0.5f * t * t * (3 - 2 * t);
                    return new Vector3(T[i - 1, 1] + (T[i, 1] - T[i - 1, 1]) * s, T[i - 1, 2] + (T[i, 2] - T[i - 1, 2]) * s, T[i - 1, 3] + (T[i, 3] - T[i - 1, 3]) * s);
                }
            int n = T.GetLength(0) - 1; return new Vector3(T[n, 1], T[n, 2], T[n, 3]);
        }
        public override float TagHeight => 3.5f;
        public override float DizzyHeight => 2.75f;

        static Texture2D MonTex()
        {
            var p = new Paint(256, 512, Color.white);
            Color[] st = { GG.Hex(0xc6f1ea), GG.Hex(0x93dcd8), GG.Hex(0x2fa7b8), GG.Hex(0x1f8798), GG.Hex(0x2fa7b8), GG.Hex(0x93dcd8), GG.Hex(0xc6f1ea) };
            float[] at = { 0, 0.15f, 0.3f, 0.5f, 0.7f, 0.85f, 1 };
            for (int x = 0; x < 256; x++)
            {
                float u = x / 255f; int k = 0; while (k < 5 && u > at[k + 1]) k++;
                var c = Color.Lerp(st[k], st[k + 1], (u - at[k]) / (at[k + 1] - at[k]));
                for (int y = 0; y < 512; y++) p.px[y * 256 + x] = c;
            }
            var stripe = GG.Hex(0x0f5a68);
            for (int v = 46; v < 500; v += 32)
            {
                float w = 9 + 5 * Mathf.Sin(v * 0.05f);
                p.Poly(new[] { new Vector2(80, v), new Vector2(128, v + 16), new Vector2(176, v), new Vector2(176, v + w), new Vector2(128, v + 16 + w), new Vector2(80, v + w) }, stripe);
            }
            for (int i = 0; i < 170; i++) { float u = (i % 2 == 1 ? 0.2f : 0.64f) + Hsh(i, 3, 7) * 0.16f, v = Hsh(i, 9, 2) * 512, r = 1.5f + Hsh(i, 4, 4) * 2.5f; p.Ellipse(u * 256, v, r, r, GG.Hex(0xe1fffa), 0.5f); }
            for (int v = 30; v < 420; v += 9) { p.Stroke(new[] { new Vector2(0, v), new Vector2(34, v + 2) }, 1.4f, GG.Hex(0x3c7878), 0.35f); p.Stroke(new[] { new Vector2(222, v + 2), new Vector2(256, v) }, 1.4f, GG.Hex(0x3c7878), 0.35f); }
            for (int i = 0; i < 120; i++) { float u = 0.36f + Hsh(i, 5, 1) * 0.28f, v = Hsh(i, 2, 8) * 512, r = 1 + Hsh(i, 6, 3) * 1.6f; p.Ellipse(u * 256, v, r, r, GG.Hex(0x08323c), 0.45f); }
            return p.Tex(true);
        }

        public override void Build()
        {
            g = new GameObject("Model").transform; g.SetParent(transform, false); g.localScale = Vector3.one * MON_K;
            var mc = Mat(0x2fa7b8, 0.85f); var md = Mat(0x0f5a68, 0.85f); var mb = Mat(0xc6f1ea, 0.85f); var bone = Mat(0xf3ead2);
            var eyeA = Emissive(0xffb22e, 0x5a2a00, 0.3f); var eyeM = Mat(0x0d0d0d, 0.08f); var eyeHi = GG.Fx(Color.white); var dark = Mat(0x24140f);
            var mouth = Mat(0x4a1c2c); var spk = Emissive(0xffc928, 0x2a1a00, 0.9f);
            // torso: a ring mesh that runs from the chest to the tail tip
            const int RG = 60, SG2 = 22;
            var pos = new List<Vector3>(); var uv = new List<Vector2>(); var idx = new List<int>();
            for (int i = 0; i <= RG; i++)
            {
                float t = i / (float)RG, z = -0.56f + 2.68f * t; var m = Mp(z);
                for (int j = 0; j <= SG2; j++)
                {
                    float a = j / (float)SG2 * Mathf.PI * 2 - Mathf.PI / 2, s = Mathf.Sin(a), c = Mathf.Cos(a), hh = s < 0 ? m.y * 0.85f : m.y, l = 1 + 0.04f * (VNoise(j / (float)SG2 * 6, z * 6, 6) - 0.5f), da = a - Mathf.PI / 2;
                    float rg = z > -0.45f && z < 2f ? Mathf.Exp(-da * da / 0.04f) * (0.55f + 0.45f * Mathf.Cos(z * 38)) * 0.09f * Mathf.Min(1, (z + 0.45f) * 4) : 0;
                    pos.Add(new Vector3(c * m.x * l, m.z + s * hh * l + rg * m.y, z)); uv.Add(new Vector2(j / (float)SG2, 1 - t));
                }
            }
            for (int i = 0; i < RG; i++) for (int j = 0; j < SG2; j++) { int a = i * (SG2 + 1) + j, b = a + SG2 + 1; idx.Add(a); idx.Add(b); idx.Add(a + 1); idx.Add(b); idx.Add(b + 1); idx.Add(a + 1); }
            basePos = pos.ToArray(); outPos = new Vector3[basePos.Length];
            for (int i = 0; i < basePos.Length; i++) outPos[i] = U(basePos[i]);
            torso = new Mesh { name = "RaptorTorso" }; torso.MarkDynamic(); torso.vertices = outPos; torso.uv = uv.ToArray(); torso.SetTriangles(idx, 0); torso.RecalculateNormals(); torso.RecalculateBounds();
            var tg = new GameObject("Torso"); tg.transform.SetParent(g, false); tg.AddComponent<MeshFilter>().sharedMesh = torso; tg.AddComponent<MeshRenderer>().sharedMaterial = Textured(MonTex(), 0.82f);

            var neck = new MB(); neck.Limb(V(0, 1.3f, -0.4f), V(0, 1.6f, -0.6f), 0.19f, 0.14f); neck.Limb(V(0, 1.6f, -0.6f), V(0, 1.84f, -0.56f), 0.14f, 0.115f); neck.Make("Neck", g, mc);
            var throat = new MB(); throat.Limb(V(0, 1.3f, -0.47f), V(0, 1.62f, -0.67f), 0.14f, 0.1f); throat.Make("Throat", g, mb);
            hd = Group("Head", g, V(0, 1.9f, -0.6f));
            Part(SGe, mc, hd, V(0, 0.02f, 0.02f), new Vector3(0.15f, 0.135f, 0.17f));
            Part(SGe, mc, hd, V(0, 0, -0.2f), new Vector3(0.11f, 0.085f, 0.24f));
            Part(SGe, md, hd, V(0, 0.07f, -0.14f), new Vector3(0.06f, 0.03f, 0.2f));
            var cone = Cone(0.012f, 0.045f, 5);
            for (int s = -1; s <= 1; s += 2)
            {
                Part(SGe, eyeA, hd, V(s * 0.105f, 0.06f, -0.05f), Vector3.one * 0.04f);
                Part(SGe, eyeM, hd, V(s * 0.14f, 0.06f, -0.06f), new Vector3(0.008f, 0.03f, 0.014f));
                Part(SGe, md, hd, V(s * 0.095f, 0.105f, -0.04f), new Vector3(0.06f, 0.022f, 0.07f));
                Part(SGe, mb, hd, V(s * 0.13f, -0.03f, 0.06f), new Vector3(0.03f, 0.07f, 0.08f));
                Part(SGs, dark, hd, V(s * 0.035f, 0.035f, -0.42f), new Vector3(0.012f, 0.01f, 0.012f));
                for (int k = 0; k < 6; k++) Part(cone, bone, hd, V(s * (0.085f - k * 0.004f), -0.075f, -0.06f - k * 0.06f), null, V(Mathf.PI, 0, 0));
                Part(SGs, eyeHi, hd, V(s * 0.135f, 0.08f, -0.075f), Vector3.one * 0.009f);
            }
            Part(SGe, mouth, hd, V(0, -0.065f, -0.2f), new Vector3(0.085f, 0.025f, 0.22f));
            foreach (var (z, y, k) in new[] { (-0.1f, 0.13f, 0.6f), (-0.03f, 0.15f, 0.85f), (0.04f, 0.155f, 1f), (0.11f, 0.14f, 0.85f), (0.17f, 0.11f, 0.6f) })
                Part(Cone(0.03f * k + 0.01f, 0.14f * k, 6), spk, hd, V(0, y + 0.05f * k, z), null, V(0.45f, 0, 0));
            for (int sd = -1; sd <= 1; sd += 2) foreach (var (z, y) in new[] { (-0.02f, 0.13f), (0.07f, 0.13f) })
                    Part(Cone(0.018f, 0.08f, 5), spk, hd, V(sd * 0.07f, y + 0.02f, z), null, V(0.4f, 0, -sd * 0.45f));
            var sg = new MB();
            foreach (var (x0, y0, z0, k) in new[] { (0f, 1.86f, -0.47f, 0.6f), (0f, 1.72f, -0.47f, 0.75f), (0f, 1.58f, -0.5f, 0.85f), (0f, 1.44f, -0.43f, 0.9f) })
            { int m = sg.Count; sg.Cyl(0.0002f, 0.03f * k, 0.12f * k, 6); sg.Xf(m, V(x0, y0, z0), QW(0.7f, 0, 0), Vector3.one); }
            for (float z = -0.3f; z <= 0.3001f; z += 0.12f)
            { var m3 = Mp(z); float k = 0.9f - Mathf.Abs(z) * 0.6f; int m = sg.Count; sg.Cyl(0.0002f, 0.032f * k, 0.13f * k, 6); sg.Xf(m, V(0, m3.z + m3.y * 1.05f, z), QW(0.5f, 0, 0), Vector3.one); }
            sg.Make("Spikes", g, spk);
            jaw = Group("Jaw", hd, V(0, -0.05f, 0.04f));
            Part(SGe, mb, jaw, V(0, -0.035f, -0.22f), new Vector3(0.095f, 0.04f, 0.25f));
            for (int s = -1; s <= 1; s += 2) for (int k = 0; k < 5; k++) Part(cone, bone, jaw, V(s * (0.075f - k * 0.005f), 0.005f, -0.1f - k * 0.06f));
            for (int s = -1; s <= 1; s += 2)
            {
                var sh = Group("Arm", g, V(s * 0.22f, 1.3f, -0.4f));
                var a1 = new MB(); a1.Limb(Vector3.zero, V(s * 0.04f, -0.2f, -0.06f), 0.065f, 0.045f); a1.Make("Upper", sh, mc);
                var el = Group("Elbow", sh, V(s * 0.04f, -0.2f, -0.06f));
                var a2 = new MB(); a2.Limb(Vector3.zero, V(0, -0.06f, -0.2f), 0.045f, 0.035f); a2.Make("Fore", el, mc);
                var toes = new List<Props.Toe>();
                for (int k = -1; k <= 1; k++) toes.Add(new Props.Toe { at = V(k * 0.022f, -0.065f, -0.2f), dir = V(k * 0.3f, -0.45f, -1), len = 0.06f, r = 0.015f, tl = 0.1f, tr = 0.014f, spread = k * 0.4f, curl = 0.6f });
                toes.Add(new Props.Toe { at = V(-s * 0.03f, -0.06f, -0.18f), dir = V(-s * 0.7f, -0.3f, -0.4f), len = 0.04f, r = 0.014f, tl = 0.08f, tr = 0.013f, curl = 0.6f, thumb = true });
                var H = Props.TalonHand(el, mc, bone, toes.ToArray()); Props.Pose(H, new[] { 0.35f });
                arms.Add((sh, el, s, H));
            }
            for (int s = -1; s <= 1; s += 2)
            {
                var hip = Group("Leg", g, V(s * 0.24f, 1.12f, 0.16f));
                var l1 = new MB(); l1.Limb(V(0, 0.05f, 0), V(0, -0.5f, -0.16f), 0.17f, 0.09f); l1.Make("Thigh", hip, mc);
                var kn = Group("Knee", hip, V(0, -0.5f, -0.16f));
                var l2 = new MB(); l2.Limb(Vector3.zero, V(0, -0.4f, 0.2f), 0.085f, 0.05f); l2.Make("Shin", kn, mc);
                var an = Group("Ankle", kn, V(0, -0.4f, 0.2f));
                var f = new MB(); f.Limb(Vector3.zero, V(0, -0.2f, -0.04f), 0.05f, 0.04f);
                for (int k = -1; k <= 1; k++) f.Limb(V(0, -0.2f, -0.04f), V(k * 0.07f, -0.21f, -0.22f), 0.032f, 0.015f);
                f.Limb(V(0, -0.18f, -0.03f), V(-s * 0.05f, -0.1f, -0.1f), 0.026f, 0.018f); f.Make("Foot", an, mc);
                var cg = new MB(); for (int k = -1; k <= 1; k++) cg.Claw(V(k * 0.07f, -0.21f, -0.22f), V(k * 0.25f, -0.25f, -1), 0.07f, 0.016f, 0.55f);
                cg.Claw(V(-s * 0.05f, -0.1f, -0.1f), V(0, 0.55f, -0.85f), 0.15f, 0.024f, 0.75f); cg.Make("Claws", an, bone);
                legs.Add((hip, kn, an));
            }
        }

        static float SlamPhi(float e) => e < 0.4f ? 3.7f * Mathf.Pow(e / 0.4f, 1.4f) : e < 0.55f ? 3.7f : 3.7f * Mathf.Max(0, 1 - (e - 0.55f) / 0.3f);

        public override void Tick(float dt)
        {
            float h = frozen ? 0 : hs; mv = Smooth(mv, Mathf.Min(1, h / 5), 7, dt); airS = Smooth(airS, air ? 1 : 0, 9, dt);
            float gnd = 1 - airS, run = Mathf.Clamp01((h - 5) / 2.5f);
            walk += dt * (1 + h * 1.7f) * gnd; float c = walk, tb = Time.time;
            g.localPosition = new Vector3(0, Mathf.Abs(Mathf.Sin(c)) * 0.06f * mv * gnd + 0.012f * Mathf.Sin(tb * 1.8f) * (1 - mv), 0);
            for (int i = 0; i < 2; i++)
            {
                float ph = c + (i == 1 ? Mathf.PI : 0);
                legs[i].hip.localRotation = Q(Mathf.Sin(ph) * (0.75f + 0.2f * run) * mv * gnd - 0.7f * airS, 0, 0);
                legs[i].kn.localRotation = Q(-Mathf.Max(0, Mathf.Cos(ph)) * (0.9f + 0.3f * run) * mv * gnd - 1.0f * airS, 0, 0);
                legs[i].an.localRotation = Q(Mathf.Max(0, -Mathf.Sin(ph)) * 0.5f * mv * gnd + 0.5f * airS, 0, 0);
            }
            float reach = armT > 0 ? Mathf.Sin((1 - armT / 0.4f) * Mathf.PI) : 0;
            foreach (var A in arms)
            {
                A.sh.localRotation = Q(0.25f + 1.2f * reach + 0.12f * Mathf.Sin(c + (A.s < 0 ? 0 : Mathf.PI)) * mv, 0, 0);
                A.el.localRotation = Q(0.3f - 0.3f * reach, 0, 0);
                float e = armT > 0 ? 1 - armT / 0.4f : 1, op = e < 0.45f ? Mathf.Sin(e / 0.45f * Mathf.PI / 2) : Mathf.Max(0, 1 - (e - 0.45f) / 0.12f), cl = e < 0.45f ? 0 : e < 0.6f ? (e - 0.45f) / 0.15f : Mathf.Max(0, 1 - (e - 0.6f) / 0.4f);
                Props.Pose(A.H, new[] { 0.35f + 0.05f * Mathf.Sin(tb * 2 + A.s) - 0.5f * op + 0.75f * cl }, op * 1.2f);
            }
            jaw.localRotation = Q(-(jawT > 0 ? Mathf.Sin((1 - jawT / 0.45f) * Mathf.PI) * 0.7f : 0.05f + 0.04f * Mathf.Sin(tb * 1.7f)), 0, 0);
            hd.localRotation = Q(0.08f * Mathf.Sin(c * 2) * mv + 0.25f * reach, 0, 0);
            float phi = 0, turn = 0;
            if (slamT > 0) { float e = 0.8f - slamT; phi = SlamPhi(e); turn = -0.45f * Mathf.Sin(Mathf.Min(1, e / 0.4f) * Mathf.PI); }
            transform.localRotation = Q(0, turn, 0);
            if (stunned) transform.localRotation *= Quaternion.Euler(0, Mathf.Sin(tb * 12) * 8, Mathf.Sin(tb * 7) * 6);
            // tail sways, or whips round in front during a swing
            float cp = Mathf.Cos(phi), sp = Mathf.Sin(phi);
            for (int i = 0; i < basePos.Length; i++)
            {
                var B = basePos[i]; float z = B.z;
                if (z <= 0.3f) continue;
                float k = z - 0.3f, x = B.x + Mathf.Sin(tb * 2.2f - z * 1.6f + c * 0.3f) * 0.09f * k * k * (phi > 0 ? 0.2f : 1), y = B.y, zz = z;
                if (phi > 0 && z > 0.4f) { float k2 = Mathf.Min(1, phi / 1.2f), dz = (z - 0.4f) * (1 + 1.4f * k2); y -= 0.62f * k2 * Mathf.Min(1, dz / 0.6f); float lx = x, lz = dz; x = lx * cp + lz * sp; zz = 0.4f - lx * sp + lz * cp; }
                outPos[i] = new Vector3(x, y, -zz);
            }
            torso.vertices = outPos;
            if (phi > 0) torso.RecalculateBounds();
            Look(hd);
            if (talk > 0.02f) jaw.localRotation *= Q(-talk * 0.55f, 0, 0);
            foreach (var A in arms) { var el = A.el; Reach(A.sh, el, () => el.TransformPoint(U(V(0, -0.06f, -0.2f))), A.s < 0 ? handL : handR, A.s); }
        }
    }

    // ============ Rustgrip: a giant rusted robot lizard with a grabber arm ============
    public class RustLook : MonsterLook
    {
        const int RUST_SKIN = 0x56604c;
        LizardBody L;
        Props.Crane crane;
        readonly List<Transform> gears = new List<Transform>();
        public override float TagHeight => 2.9f;
        public override float DizzyHeight => 2.4f;

        public override void Build()
        {
            L = LizardBody.Build(transform, GG.Hex(RUST_SKIN), 2.1f);
            var rustM = Mat(0x8a5a3a, 0.6f, 0.4f); var steelM = Mat(0x9aa0a6, 0.35f, 0.7f); var glowM = GG.Fx(GG.Hex(0xff3a2a));
            var cav = Emissive(0x2a120c, 0x0c0402, 0.9f); var rim = Mat(0x3a1810, 0.85f); var chrome = Emissive(0xd8dee4, 0x202428, 0.15f);
            var brass = Mat(0xc89a40, 0.35f, 0.5f); var wR = Mat(0xc0201a, 0.5f); var wY = Mat(0xe0b020, 0.5f); var wB = Mat(0x2050c0, 0.5f);
            var B = L.Body;
            // rusted steel forearm with the grabber claw
            var arm = new GameObject("RustArm").transform; arm.SetParent(L.ArmElbow(0), false);
            Part(Cyl(0.068f, 0.075f, 0.2f, 10), rustM, arm, V(0, -0.14f, -0.01f));
            for (int k = 0; k < 2; k++) Part(Torus(0.066f, 0.012f, 5, 12, Mathf.PI * 2), steelM, arm, V(0, -0.07f - k * 0.11f, -0.01f), null, V(Mathf.PI / 2, 0, 0));
            var cw = Group("Claw", arm, V(0, -0.27f, -0.02f)); cw.localRotation = Q(-Mathf.PI / 2, 0, 0); cw.localScale = Vector3.one * 1.7f;
            crane = Props.CraneHook(cw, steelM, rustM); Props.CraneOpen(crane, 0.5f);
            // riveted back plates
            var back = new GameObject("BackPlates").transform; back.SetParent(B, false);
            var plates = new[] { (-0.2f, 0.17f), (0.0f, 0.2f), (0.2f, 0.18f) };
            for (int i = 0; i < 3; i++)
            {
                var (z, y) = plates[i];
                Part(Box(0.2f - i * 0.02f, 0.03f, 0.13f), rustM, back, V(0, y, z), null, V(0, 0, (i - 1) * 0.12f));
                for (int sd = -1; sd <= 1; sd += 2) Part(SGs, steelM, back, V(sd * 0.07f, y + 0.018f, z), new Vector3(0.012f, 0.008f, 0.012f));
            }
            for (int sd = -1; sd <= 1; sd += 2) L.AddEyePart(Part(SGs, glowM, B, V(sd * 0.113f, 0.137f, -0.668f), new Vector3(0.022f, 0.024f, 0.01f)));

            // the robot under the skin: torn holes showing steel ribs, gears, pistons and wiring
            System.Func<float, float, float, (Vector3 p, Vector3 n)> surf = (z, a, lift) =>
            {
                var pr = LizardBody.Prof(z); float s2 = Mathf.Sin(a), c2 = Mathf.Cos(a), hh = s2 < 0 ? pr.y * 0.72f : pr.y;
                var n = new Vector3(c2 / Mathf.Max(pr.x, 0.01f), s2 / Mathf.Max(hh, 0.01f), 0).normalized;
                return (new Vector3(c2 * pr.x, pr.z + s2 * hh, z) + n * lift, n);
            };
            System.Func<float, float, float, float, System.Action<Transform, float, float>, bool, Transform> chunk = (z, a, rx, ry, fill, head) =>
            {
                var (p, n) = surf(z, a, -0.005f);
                var outer = new GameObject("Chunk").transform; outer.SetParent(B, false); outer.localPosition = U(p);
                var gg = new GameObject("In").transform; gg.SetParent(outer, false); gg.localRotation = FromTo(new Vector3(0, 0, 1), n);
                Part(SGe, cav, gg, V(0, 0, 0.004f), new Vector3(rx, ry, 0.03f));
                Part(Torus(1, 0.18f, 5, 12, Mathf.PI * 2), rim, gg, V(0, 0, 0.006f), new Vector3(rx, ry, 0.1f));
                fill(gg, rx, ry);
                if (head) L.AddHeadPart(outer);
                return outer;
            };
            System.Func<Transform, float, float, float, float, Transform> gear = (par, x, y, r, z) =>
            {
                var m = Group("Gear", par, V(x, y, z));
                Part(Cyl(r, r, 0.012f, 12), chrome, m, Vector3.zero, null, V(Mathf.PI / 2, 0, 0));
                for (int k = 0; k < 8; k++) { float t = k / 8f * Mathf.PI * 2; Part(Box(0.008f, 0.01f, 0.012f), chrome, m, V(Mathf.Cos(t) * r, Mathf.Sin(t) * r, 0), null, V(0, 0, t)); }
                Part(Cyl(r * 0.3f, r * 0.3f, 0.02f, 8), brass, m, V(0, 0, 0.004f), null, V(Mathf.PI / 2, 0, 0));
                gears.Add(m); return m;
            };
            System.Action<Transform, Vector3[], Material> wire = (par, pts, mat) => { var w = new MB(); w.Curve(pts, 10, 0.006f, 5); w.Make("Wire", par, mat); };

            chunk(-0.02f, -1.3f, 0.13f, 0.11f, (gg, rx, ry) =>
            {
                for (int k = -1; k <= 1; k++) Part(Cyl(0.009f, 0.009f, rx * 1.7f, 6), chrome, gg, V(0, k * ry * 0.55f, 0.012f), null, V(0, 0, Mathf.PI / 2));
                gear(gg, 0.025f, 0, 0.038f, 0.02f);
                wire(gg, new[] { V(-0.06f, -0.04f, 0.01f), V(-0.02f, -0.02f, 0.02f), V(0.03f, 0.04f, 0.012f) }, wR);
            }, false);
            chunk(-0.27f, -1.0f, 0.09f, 0.06f, (gg, rx, ry) =>
            {
                for (int k = -1; k <= 1; k++) Part(Torus(0.05f, 0.006f, 5, 12, Mathf.PI), chrome, gg, V(0, k * 0.022f, 0.01f), new Vector3(1.3f, 0.5f, 1));
                wire(gg, new[] { V(-0.07f, 0.02f, 0.006f), V(0, 0.035f, 0.02f), V(0.07f, 0, 0.006f) }, wY);
            }, false);
            chunk(0.22f, Mathf.PI + 0.6f, 0.08f, 0.09f, (gg, rx, ry) =>
            {
                Part(SGe, chrome, gg, V(0, 0, 0.014f), new Vector3(0.035f, 0.035f, 0.03f));
                Part(Cyl(0.012f, 0.012f, ry * 1.5f, 8), steelM, gg, V(0.01f, -0.03f, 0.012f), null, V(0, 0, 0.3f));
                gear(gg, -0.04f, 0.04f, 0.022f, 0.02f);
            }, false);
            chunk(0.12f, Mathf.PI + 0.15f, 0.06f, 0.1f, (gg, rx, ry) =>
            {
                Part(Cyl(0.014f, 0.014f, ry * 1.5f, 8), steelM, gg, V(0, 0, 0.012f));
                Part(Cyl(0.009f, 0.009f, ry, 8), chrome, gg, V(0, ry * 0.7f, 0.012f));
                wire(gg, new[] { V(-0.04f, -0.08f, 0.008f), V(-0.02f, 0, 0.02f), V(-0.035f, 0.08f, 0.008f) }, wY);
                wire(gg, new[] { V(0.035f, -0.08f, 0.008f), V(0.02f, 0, 0.018f), V(0.04f, 0.08f, 0.008f) }, wB);
            }, false);
            chunk(-0.25f, 1.75f, 0.07f, 0.06f, (gg, rx, ry) =>
            {
                for (int k = -1; k <= 1; k++) Part(Box(0.05f, 0.012f, 0.012f), steelM, gg, V(0, k * 0.025f, 0.014f));
                gear(gg, -0.035f, 0.02f, 0.018f, 0.02f);
            }, false);
            chunk(-0.6f, 0.15f, 0.055f, 0.045f, (gg, rx, ry) =>
            {
                Part(SGe, chrome, gg, V(0, 0, 0.008f), new Vector3(rx * 0.8f, ry * 0.8f, 0.025f));
                Part(Cyl(0.006f, 0.006f, 0.01f, 8), brass, gg, V(0.025f, 0.015f, 0.03f), null, V(Mathf.PI / 2, 0, 0));
                Part(Cyl(0.006f, 0.006f, 0.01f, 8), brass, gg, V(-0.02f, -0.015f, 0.03f), null, V(Mathf.PI / 2, 0, 0));
            }, true);
            chunk(0.75f, 0.4f, 0.05f, 0.045f, (gg, rx, ry) =>
            {
                for (int k = -1; k <= 1; k++) Part(Cyl(0.018f, 0.018f, 0.012f, 8), steelM, gg, V(k * 0.025f, 0, 0.01f), null, V(0, 0, Mathf.PI / 2));
                wire(gg, new[] { V(-0.04f, 0.01f, 0.01f), V(0, 0.02f, 0.016f), V(0.04f, 0.01f, 0.01f) }, wR);
            }, false);
            // steel rings round the glowing eyes, a riveted jaw plate, steel tail tip
            for (int sd = -1; sd <= 1; sd += 2)
            {
                var o = Group("EyeRing", B, V(sd * 0.113f, 0.137f, -0.664f));
                Part(Torus(0.03f, 0.008f, 6, 14, Mathf.PI * 2), chrome, o, Vector3.zero, null, V(0, sd * 0.5f, 0));
                L.AddHeadPart(o);
            }
            {
                var j = Group("JawPlate", B, V(0, 0.02f, -0.71f));
                Part(Box(0.17f, 0.022f, 0.11f), chrome, j, V(0, -0.03f, 0));
                foreach (var x in new[] { -0.06f, 0f, 0.06f }) Part(Cyl(0.007f, 0.007f, 0.03f, 6), brass, j, V(x, -0.03f, 0.04f));
                L.AddHeadPart(j);
            }
            for (int k = 0; k < 4; k++)
            {
                float z = 1.05f + k * 0.1f; var pr = LizardBody.Prof(z);
                var t = Group("TailSteel", B, V(0, pr.z, z));
                Part(Cyl(pr.x * 1.25f + 0.012f, pr.x * 1.25f + 0.012f, 0.05f, 10), k % 2 == 1 ? steelM : chrome, t, Vector3.zero, null, V(Mathf.PI / 2, 0, 0));
                L.AddHeadPart(t); // bends with the tail like the head parts do
            }
            {
                var fa = new GameObject("Forearm").transform; fa.SetParent(L.ArmElbow(1), false);
                foreach (var x in new[] { -0.018f, 0.018f }) Part(Cyl(0.009f, 0.009f, 0.2f, 6), chrome, fa, V(x, -0.12f, 0.04f));
                Part(Cyl(0.016f, 0.016f, 0.12f, 8), steelM, fa, V(0, -0.08f, 0.05f));
                var sv = new GameObject("Servo").transform; sv.SetParent(L.ArmElbow(1), false);
                Part(Cyl(0.045f, 0.045f, 0.05f, 12), steelM, sv, Vector3.zero, null, V(0, 0, Mathf.PI / 2));
                gear(sv, 0.03f, 0, 0.03f, 0).localRotation = Q(0, Mathf.PI / 2, 0);
                var st = new GameObject("Strut").transform; st.SetParent(L.LegKnee(1), false);
                Part(Cyl(0.03f, 0.026f, 0.16f, 10), steelM, st, V(0, -0.11f, -0.05f), null, V(-0.27f, 0, 0));
                Part(Cyl(0.018f, 0.018f, 0.09f, 8), chrome, st, V(0, -0.02f, -0.06f));
                Part(SGe, brass, st, V(0, 0, -0.045f), Vector3.one * 0.022f);
            }
        }

        public override void Tick(float dt)
        {
            L.headYaw = headYaw; L.headPitch = headPitch; L.mouthOpen = talk; L.handTargetL = handL; L.handTargetR = handR;
            L.Animate(frozen ? 0 : hs, air, true, dt);
            foreach (var m in gears) m.localRotation *= Quaternion.AngleAxis(dt * 2.5f * Mathf.Rad2Deg, Vector3.forward);
            Props.CraneOpen(crane, armT > 0 ? 0.1f : 0.45f + 0.1f * Mathf.Sin(Time.time * 2.5f));
            if (stunned) L.visual.localRotation = Quaternion.Euler(0, Mathf.Sin(Time.time * 12) * 8, Mathf.Sin(Time.time * 7) * 6); else L.visual.localRotation = Quaternion.identity;
        }
    }

    // ============ Fish Golem: a hunched fish-headed brute that knuckle-walks and carries a cleaver ============
    public class FishLook : MonsterLook
    {
        const int FISH_SKIN = 0x6f8a96; const float FISH_K = 1.35f;
        Transform g, torso, hd, jaw, cleaver;
        readonly List<(Transform sh, Transform el, int sd)> arms = new List<(Transform, Transform, int)>();
        readonly List<Transform> tsegs = new List<Transform>();
        float walk, mv;
        public override float TagHeight => 3.3f;
        public override float DizzyHeight => 2.6f;

        public override void Build()
        {
            g = new GameObject("Model").transform; g.SetParent(transform, false); g.localScale = Vector3.one * FISH_K;
            var sk = Mat(FISH_SKIN, 0.85f); var belly = Mat(0xd8dde0); var dk = Mat(0x2f3a46); var fin = Mat(0x5a6a7a); if (fin.HasProperty("_Cull")) { fin = new Material(fin); fin.SetFloat("_Cull", 0); }
            var apron = Mat(0xc9b48a); var rope = Mat(0x8a7350); var gum = Mat(0xb0505a); var tooth = Mat(0xf2ead8);
            var eyeW = Mat(0xfbf8f2, 0.18f); var eyeM = Mat(0x0d0d0d, 0.08f); var eyeHi = GG.Fx(Color.white);
            torso = Group("Torso", g, V(0, 1.05f, 0)); torso.localRotation = Q(0.9f, 0, 0);
            Part(SG, sk, torso, Vector3.zero, new Vector3(0.48f, 0.62f, 0.42f));
            Part(SG, belly, torso, V(0, -0.05f, -0.2f), new Vector3(0.36f, 0.48f, 0.26f));
            Part(SG, apron, torso, V(0, -0.12f, -0.26f), new Vector3(0.34f, 0.46f, 0.18f));
            for (int sd = -1; sd <= 1; sd += 2) Part(Torus(0.5f, 0.014f, 5, 24, 2.2f), rope, torso, Vector3.zero, null, V(0.2f, sd * 1.2f, sd * 0.5f));
            hd = Group("Head", g, V(0, 1.3f, -0.62f)); hd.localScale = Vector3.one * 1.4f;
            Part(SG, sk, hd, V(0, 0, -0.1f), new Vector3(0.26f, 0.24f, 0.42f));
            Part(SG, belly, hd, V(0, -0.1f, -0.12f), new Vector3(0.22f, 0.12f, 0.36f));
            Part(Cone(0.1f, 0.26f, 6), fin, hd, V(0, 0.26f, 0.05f), new Vector3(0.4f, 1, 1.6f), V(-0.4f, 0, 0));
            for (int sd = -1; sd <= 1; sd += 2)
            {
                Part(SGe, eyeW, hd, V(sd * 0.2f, 0.06f, -0.26f), Vector3.one * 0.06f);
                Part(SGe, eyeM, hd, V(sd * 0.24f, 0.06f, -0.27f), new Vector3(0.03f, 0.04f, 0.035f));
                Part(SGs, dk, hd, V(sd * 0.22f, -0.04f, -0.02f), new Vector3(0.02f, 0.08f, 0.06f));
            }
            jaw = Group("Jaw", hd, V(0, -0.08f, 0.05f));
            Part(SG, belly, jaw, V(0, -0.06f, -0.28f), new Vector3(0.2f, 0.08f, 0.3f));
            Part(SG, gum, jaw, V(0, 0, -0.28f), new Vector3(0.17f, 0.04f, 0.26f));
            { var tt = new MB(); for (int k = 0; k < 9; k++) { float a = -1.1f + k * 2.2f / 8; int m = tt.Count; tt.Cyl(0.0002f, 0.014f, 0.05f, 4); tt.Xf(m, V(Mathf.Sin(a) * 0.15f, 0.03f, -0.28f - Mathf.Cos(a) * 0.22f), Quaternion.identity, Vector3.one); } tt.Make("Teeth", jaw, tooth); }
            for (int sd = -1; sd <= 1; sd += 2)
            {
                var sh = Group("Arm", g, V(sd * 0.48f, 1.25f, -0.25f));
                var a1 = new MB(); a1.Limb(Vector3.zero, V(sd * 0.08f, -0.5f, -0.05f), 0.17f, 0.13f); a1.Make("Upper", sh, sk);
                var el = Group("Elbow", sh, V(sd * 0.08f, -0.5f, -0.05f));
                var a2 = new MB(); a2.Limb(Vector3.zero, V(0, -0.55f, -0.08f), 0.13f, 0.11f); a2.Ellipsoid(V(0, -0.62f, -0.1f), new Vector3(0.14f, 0.11f, 0.15f), 16, 10);
                for (int k = -1; k <= 1; k++) a2.Ellipsoid(V(k * 0.06f, -0.66f, -0.2f), Vector3.one * 0.045f, 8, 6);
                a2.Make("Fore", el, sk);
                Part(Cyl(0.13f, 0.15f, 0.18f, 16), apron, el, V(0, -0.42f, -0.07f));
                arms.Add((sh, el, sd));
            }
            var tail = Group("Tail", g, V(0, 0.75f, 0.35f)); Transform par = tail;
            for (int k = 0; k < 4; k++)
            {
                var t = Group("Seg", par, V(0, 0, k > 0 ? 0.32f : 0)); float r = 0.24f - k * 0.05f;
                var tm = new MB(); tm.Limb(Vector3.zero, V(0, -0.12f, 0.34f), r, r - 0.05f); tm.Make("Seg", t, sk);
                tsegs.Add(t); par = t;
            }
            { var f = Group("Fin", par, V(0, -0.12f, 0.34f)); for (int sd = -1; sd <= 1; sd += 2) Part(Cone(0.08f, 0.5f, 4), fin, f, V(sd * 0.22f, 0, 0.12f), new Vector3(1, 1, 0.25f), V(Mathf.PI / 2, 0, sd * 1.1f)); }
            cleaver = Group("CleaverHold", arms[1].el, V(0.05f, -0.65f, -0.18f)); cleaver.localRotation = Q(-1.2f, 0, 0); cleaver.localScale = Vector3.one * 1.8f;
            Props.Cleaver(cleaver);
            Detail(sk, belly, dk, fin, tooth, eyeHi);
        }

        // scales, dorsal spines with webbing, gills, barbels, lips, wraps, a hook belt and stubby hind legs
        void Detail(Material sk, Material belly, Material dk, Material fin, Material tooth, Material eyeHi)
        {
            var scl = Mat(0x5d7684, 0.85f); var bone = Mat(0xe6dcc4); var web = Mat(0x8a5a6a); if (web.HasProperty("_Cull")) { web = new Material(web); web.SetFloat("_Cull", 0); }
            var gill = Mat(0x7a2a34); var wrap = Mat(0x6b5a44); var iron = Mat(0x55585e, 0.4f, 0.6f);
            System.Func<float, float, float, (Vector3 p, Vector3 n)> onBack = (ax, phi, lift) =>
            {
                var d = new Vector3(Mathf.Sin(ax), Mathf.Cos(ax) * Mathf.Cos(phi), Mathf.Cos(ax) * Mathf.Sin(phi));
                var n = new Vector3(d.x / 0.48f, d.y / 0.62f, d.z / 0.42f).normalized;
                return (new Vector3(d.x * 0.48f, d.y * 0.62f, d.z * 0.42f) + n * lift, n);
            };
            var sc = new MB();
            for (int r = 0; r < 7; r++) for (int c = 0; c < 6; c++)
                {
                    float phi = -1.5f + r * 1.9f / 6, ax = -0.95f + c * 1.9f / 5 + (r % 2) * 0.12f; var (p, n) = onBack(ax, phi, -0.004f);
                    int m = sc.Count; sc.SphereSeg(Vector3.zero, Vector3.one, 6, 4, 0, Mathf.PI * 2, 0, Mathf.PI / 2);
                    sc.Xf(m, Vector3.zero, QW(Mathf.PI / 2, 0, 0), new Vector3(0.05f, 0.014f, 0.045f));
                    sc.Xf(m, p, Quaternion.FromToRotation(new Vector3(0, 0, 1), n), Vector3.one);
                }
            sc.Make("Scales", torso, scl);
            var sp = new MB(); var webTris = new List<Vector3>(); Vector3 pb = Vector3.zero, pt = Vector3.zero;
            for (int k = 0; k < 6; k++)
            {
                float phi = -1.55f + k * 1.9f / 5; var (p, n) = onBack(0, phi, 0); float h = 0.1f + 0.1f * Mathf.Sin(Mathf.PI * k / 5);
                int m = sp.Count; sp.Cyl(0.0002f, 0.018f, h, 5); sp.Xf(m, V(0, h / 2, 0), QW(Mathf.PI / 2, 0, 0), Vector3.one); sp.Xf(m, p, Quaternion.FromToRotation(new Vector3(0, 0, 1), n), Vector3.one);
                var top = p + n * h * 0.85f;
                if (k > 0) { webTris.Add(pb); webTris.Add(pt); webTris.Add(p); webTris.Add(pt); webTris.Add(top); webTris.Add(p); }
                pb = p; pt = top;
            }
            sp.Make("Spines", torso, bone);
            var wm = new MB(); wm.Tris(webTris, true); wm.Make("Webbing", torso, web);
            for (int sd = -1; sd <= 1; sd += 2)
            {
                for (int k = 0; k < 4; k++) Part(Torus(0.06f, 0.008f, 4, 8, Mathf.PI), gill, hd, V(sd * 0.235f, -0.05f, 0.02f + k * 0.055f), null, V(0, sd * Mathf.PI / 2, Mathf.PI / 2));
                Part(Cone(0.07f, 0.2f, 4), fin, hd, V(sd * 0.27f, 0, 0.12f), new Vector3(1, 1, 0.25f), V(Mathf.PI / 2 + 0.4f, 0, sd * 1.3f));
                Part(SGs, dk, hd, V(sd * 0.06f, 0.1f, -0.48f), new Vector3(0.015f, 0.012f, 0.012f));
                var bb = Group("Barbel", hd, V(sd * 0.15f, -0.1f, -0.42f)); var bm = new MB(); bm.Limb(Vector3.zero, V(sd * 0.06f, -0.12f, -0.02f), 0.012f, 0.004f); bm.Make("Barbel", bb, sk);
                Part(SGe, eyeHi, hd, V(sd * 0.225f, 0.085f, -0.3f), new Vector3(0.012f, 0.012f, 0.008f));
            }
            Part(Torus(0.19f, 0.03f, 6, 18, Mathf.PI), belly, hd, V(0, -0.06f, -0.4f), new Vector3(1, 0.5f, 1), V(Mathf.PI / 2, 0, 0));
            { var tt = new MB(); for (int k = 0; k < 11; k++) { float a = -1.15f + k * 2.3f / 10; int m = tt.Count; tt.Cyl(0.0002f, 0.012f, 0.045f, 4); tt.Xf(m, V(Mathf.Sin(a) * 0.16f, -0.08f, -0.4f + (1 - Mathf.Cos(a)) * 0.2f - 0.02f), QW(Mathf.PI, 0, 0), Vector3.one); } tt.Make("UpperTeeth", hd, tooth); }
            foreach (var A in arms)
            {
                for (int k = 0; k < 3; k++) Part(Torus(0.135f, 0.018f, 5, 14, Mathf.PI * 2), wrap, A.el, V(0, -0.3f - k * 0.05f, -0.06f), null, V(Mathf.PI / 2, 0, 0.2f * k));
                Part(SG, sk, A.sh, V(0, 0.02f, 0), new Vector3(0.2f, 0.16f, 0.2f));
            }
            Part(Torus(0.38f, 0.03f, 5, 22, Mathf.PI * 2), wrap, g, V(0, 0.62f, 0.02f), new Vector3(1, 0.9f, 1), V(Mathf.PI / 2, 0, 0));
            foreach (var x in new[] { -0.25f, 0.05f, 0.3f })
            {
                var hk = Group("Hook", g, V(x, 0.58f, -0.2f + Mathf.Abs(x) * 0.3f));
                Part(Cyl(0.006f, 0.006f, 0.12f, 4), iron, hk, V(0, -0.06f, 0));
                Part(Torus(0.03f, 0.008f, 4, 8, Mathf.PI * 1.4f), iron, hk, V(0, -0.14f, 0), null, V(0, Mathf.PI / 2, 0));
            }
            for (int sd = -1; sd <= 1; sd += 2)
            {
                var lg = new MB(); lg.Limb(V(sd * 0.22f, 0.7f, 0.1f), V(sd * 0.26f, 0.3f, 0), 0.13f, 0.1f); lg.Limb(V(sd * 0.26f, 0.3f, 0), V(sd * 0.25f, 0.05f, -0.08f), 0.1f, 0.08f);
                lg.Ellipsoid(V(sd * 0.25f, 0.03f, -0.14f), new Vector3(0.1f, 0.05f, 0.15f), 10, 8); lg.Make("HindLeg", g, sk);
            }
        }

        public override void Tick(float dt)
        {
            float h = frozen ? 0 : hs; mv = Smooth(mv, Mathf.Min(1, h / 5), 7, dt);
            walk += dt * (1 + h * 1.4f); float c = walk, tt = Time.time;
            g.localPosition = new Vector3(0, Mathf.Abs(Mathf.Sin(c)) * 0.08f * mv + 0.015f * Mathf.Sin(tt * 1.6f) * (1 - mv), 0);
            // knuckle-walk: arms swing forward and plant, the body rolls
            var shx = new float[2]; var elx = new float[2];
            for (int i = 0; i < 2; i++) { float ph = c + (arms[i].sd < 0 ? 0 : Mathf.PI); shx[i] = Mathf.Sin(ph) * 0.6f * mv - 0.1f; elx[i] = -Mathf.Max(0, Mathf.Cos(ph)) * 0.5f * mv; }
            float ty = 0;
            if (armT > 0)
            {   // cleaver arm winds up and chops when it rips
                float e = 1 - armT / 0.4f;
                shx[1] = -1.6f * Mathf.Max(0, 1 - e * 1.6f) + (e > 0.2f ? 2.2f * Mathf.Sin(Mathf.Min(1, (e - 0.2f) / 0.5f) * Mathf.PI * 0.5f) * (1 - Mathf.Max(0, (e - 0.7f) / 0.3f)) : 0);
                elx[1] = -0.6f * (1 - e); ty = -0.35f * Mathf.Sin(e * Mathf.PI);
            }
            for (int i = 0; i < 2; i++) { arms[i].sh.localRotation = Q(shx[i], 0, 0); arms[i].el.localRotation = Q(elx[i], 0, 0); }
            torso.localRotation = Q(0.9f + 0.03f * Mathf.Sin(tt * 1.6f) * (1 - mv) + 0.1f * mv, ty, Mathf.Sin(c) * 0.08f * mv);
            hd.localRotation = Q(0.05f * Mathf.Sin(tt * 1.3f), Mathf.Sin(c) * 0.06f * mv, 0);
            jaw.localRotation = Q(0.12f + 0.08f * Mathf.Sin(tt * 2.1f) + (jawT > 0 ? 0.5f : 0), 0, 0);
            float sw = slamT > 0 ? Mathf.Sin((0.8f - slamT) / 0.8f * Mathf.PI) : 0;
            for (int i = 0; i < tsegs.Count; i++) tsegs[i].localRotation = Q(0.05f * Mathf.Sin(tt * 1.7f - i), Mathf.Sin(tt * 2.4f - i * 0.8f) * 0.18f * (1 + mv) + sw * 0.55f, 0);
            transform.localRotation = stunned ? Quaternion.Euler(0, Mathf.Sin(tt * 12) * 8, Mathf.Sin(tt * 7) * 6) : Quaternion.identity;
            Look(hd);
            if (talk > 0.02f) jaw.localRotation *= Q(talk * 0.5f, 0, 0);
            foreach (var A in arms) { var el = A.el; Reach(A.sh, el, () => el.TransformPoint(U(V(0, -0.62f, -0.1f))), A.sd < 0 ? handL : handR, A.sd); }
        }
    }

    // ============ Hollow Idol: a weathered sandstone lizard statue with stone wings ============
    public class IdolLook : MonsterLook
    {
        const float IDOL_K = 1.75f, LEAN = 0.12f, AX = 0.3f, AZ = -0.4f, KX = -2.0f, KZ = 1.9f;
        static readonly float[][] POSES = { new[] { 1.0f, 1.1f, 0.25f, -0.3f }, new[] { 1.25f, 0.9f, -0.3f, 0.25f }, new[] { 0.85f, 1.3f, 0.15f, -0.15f }, new[] { 1.15f, 1.15f, 0.35f, 0.35f } };
        LizardBody L;
        readonly List<(Transform root, int sx)> wings = new List<(Transform, int)>();
        int pose; bool was; float wf = -1;
        public override float TagHeight => 2.6f;
        public override float DizzyHeight => 2.2f;

        public override void Build()
        {
            L = LizardBody.Build(transform, GG.Hex(0xb8ab96), IDOL_K);
            var stone = Mat(0xb8ab96, 0.95f); var stoneDk = Mat(0x6e6455, 1f); var moss = Mat(0x5f7a3a, 1f); var hollow = Mat(0x0a0604, 1f);
            // everything turns to stone, the eyes go hollow
            foreach (var r in L.GetComponentsInChildren<Renderer>(true))
            {
                var m = r.sharedMaterial;
                r.sharedMaterial = L.IsEyeMaterial(m) ? hollow : (m == L.ToothM || m == L.DarkM) ? stoneDk : stone;
            }
            var B = L.Body;
            foreach (var (p, r, len) in new[] { (V(0.12f, 0.05f, -0.1f), V(0, 0.3f, 0.5f), 0.22f), (V(-0.15f, -0.02f, 0.12f), V(0, -0.2f, -0.6f), 0.18f), (V(0.05f, 0.15f, -0.55f), V(0.3f, 0, 0.9f), 0.1f) })
                Part(Box(0.008f, len, 0.012f), stoneDk, B, p, null, r);
            foreach (var (x, y, z, s) in new[] { (0.1f, 0.16f, -0.2f, 0.06f), (-0.14f, 0.1f, 0.25f, 0.05f), (0f, 0.17f, 0.05f, 0.07f) }) Part(SGe, moss, B, V(x, y, z), new Vector3(s, 0.012f, s * 0.8f));
            foreach (var p in new[] { V(0.2f, -0.02f, 0), V(-0.21f, 0.03f, -0.15f) }) Part(SGe, stoneDk, B, p, new Vector3(0.03f, 0.025f, 0.03f));
            // dark sap tears running from the hollow eyes
            var tearM = Mat(0x24160e, 0.18f, 0.15f); const float TRX = -0.4f;
            for (int s = -1; s <= 1; s += 2)
                foreach (var (dx, len, tw) in new[] { (0f, 0.16f, 0.016f), (0.022f, 0.11f, 0.011f), (-0.02f, 0.08f, 0.01f) })
                {
                    float x0 = s * (0.152f + Mathf.Abs(dx) * 0.3f), z0 = -0.625f + dx;
                    var tm = Cached($"tear{len}_{tw}", b => { int m = b.Count; b.Cyl(tw * 0.45f, tw, len, 6); b.Xf(m, V(0, -len / 2, 0), Quaternion.identity, Vector3.one); });
                    var t = Part(tm, tearM, B, V(x0, 0.11f, z0)); L.AddHeadPart(t, V(TRX, 0, s * 0.12f));
                    var d = Part(SGs, tearM, B, V(x0 + s * Mathf.Sin(0.12f) * len, 0.11f - len * Mathf.Cos(TRX), z0 - len * Mathf.Sin(TRX)), new Vector3(tw * 1.2f, tw * 1.6f, tw * 1.2f)); L.AddHeadPart(d);
                }
            Part(Torus(0.045f, 0.006f, 5, 20, Mathf.PI * 3.2f), stoneDk, B, V(0, -0.115f, -0.05f), null, V(Mathf.PI / 2, 0, 0));
            // leathery stone wings: carved finger bones with a cracked membrane between them
            var wingMem = Mat(0xa09480, 1f); if (wingMem.HasProperty("_Cull")) { wingMem = new Material(wingMem); wingMem.SetFloat("_Cull", 0); }
            for (int sx = -1; sx <= 1; sx += 2)
            {
                var root = Group("Wing", B, V(sx * 0.13f, 0.12f, -0.28f));
                var arm = new GameObject("WingArm").transform; arm.SetParent(root, false);
                var bones = new MB(); int m0 = bones.Count; bones.Cyl(0.022f, 0.03f, 0.36f, 7); bones.Xf(m0, V(0.18f, 0, 0), QW(0, 0, Mathf.PI / 2), Vector3.one);
                var knuckle = V(0.36f, 0.04f, 0); bones.Ellipsoid(knuckle, Vector3.one * 0.035f, 10, 8);
                var fingers = new[] { (0.62f, 0.52f), (0.7f, 0.18f), (0.6f, -0.14f), (0.42f, -0.4f) }; var tips = new List<Vector3>();
                var clawB = new MB();
                foreach (var (l, a) in fingers)
                {
                    var tip = knuckle + V(Mathf.Cos(a) * l, Mathf.Sin(a) * l, 0); tips.Add(tip);
                    float len = Vector3.Distance(tip, knuckle); int m = bones.Count; bones.Cyl(0.008f, 0.018f, len, 6); bones.Xf(m, V(0, len / 2, 0), Quaternion.identity, Vector3.one); bones.Xf(m, knuckle, QW(0, 0, a - Mathf.PI / 2), Vector3.one);
                    int c = clawB.Count; clawB.Cyl(0.0002f, 0.012f, 0.06f, 5); clawB.Xf(c, tip, QW(0, 0, a - Mathf.PI / 2), Vector3.one);
                }
                bones.Make("Bones", arm, stone); clawB.Make("Claws", arm, stoneDk);
                var tri = new List<Vector3>(); Vector3 bse = V(0.02f, -0.02f, 0), low = V(0.06f, -0.42f, 0);
                void T3(Vector3 a, Vector3 b, Vector3 c) { tri.Add(a); tri.Add(b); tri.Add(c); }
                T3(bse, knuckle, tips[0]);
                for (int i = 0; i < 3; i++) { var mid = Vector3.Lerp(Vector3.Lerp(tips[i], tips[i + 1], 0.5f), knuckle, 0.28f); T3(knuckle, tips[i], mid); T3(knuckle, mid, tips[i + 1]); }
                { var mid = Vector3.Lerp(Vector3.Lerp(tips[3], low, 0.5f), knuckle, 0.2f); T3(knuckle, tips[3], mid); T3(knuckle, mid, low); T3(bse, knuckle, low); }
                var mem = new MB(); mem.Tris(tri, true); mem.Make("Membrane", arm, wingMem);
                Part(Box(0.008f, 0.18f, 0.012f), stoneDk, arm, V(0.5f, 0.2f, 0.004f), null, V(0, 0, 0.7f));
                Part(Box(0.008f, 0.14f, 0.012f), stoneDk, arm, V(0.3f, -0.15f, 0.004f), null, V(0, 0, -0.4f));
                Part(SGe, hollow, arm, V(0.62f, -0.05f, 0), new Vector3(0.04f, 0.03f, 0.006f));
                Part(SGe, moss, arm, V(0.2f, -0.05f, 0.006f), new Vector3(0.06f, 0.04f, 0.008f));
                root.localScale = new Vector3(sx, 1, 1);
                wings.Add((root, sx));
            }
        }

        public override void Tick(float dt)
        {
            bool moving = !frozen && hs > 0.6f;
            if (moving && !was) pose = (pose + 1 + Random.Range(0, 2)) % POSES.Length;
            was = moving;
            var q = POSES[pose];
            L.StatuePose(q[0], q[1], q[2], q[3], LEAN, AX, AZ, KX, KZ);
            float spread = new[] { 0.9f, 0.25f, 1.2f, 0.5f }[pose], flap = moving ? Mathf.Sin(Time.time * 12f) * 0.35f : 0;
            if (wf < 0) wf = spread;
            wf += ((moving ? 0.6f : spread) - wf) * Mathf.Min(1, dt * (moving ? 10 : 30));
            foreach (var W in wings) W.root.localRotation = Q(-0.35f, W.sx * (1.25f - wf * 0.9f), W.sx * (0.3f + flap + wf * 0.25f));
            // shudders while it rages through a stare, otherwise perfectly still
            L.visual.localPosition = stunned ? new Vector3(Mathf.Sin(Time.time * 40) * 0.02f, 0, 0) : Vector3.zero;
            if (!frozen) { L.headYaw = headYaw; L.headPitch = headPitch; L.mouthOpen = talk; L.handTargetL = handL; L.handTargetR = handR; L.Drive(); }
        }
    }

    // ============ Merrymaker: a ragged figure in three grinning masks with a chainsaw ============
    public class MerryLook : MonsterLook
    {
        Transform g, hips, torso, hd;
        readonly List<(Transform hip, Transform kn, Transform an, int sx)> legs = new List<(Transform, Transform, Transform, int)>();
        readonly List<(Transform sh, Transform el, Transform hand)> arms = new List<(Transform, Transform, Transform)>();
        readonly List<Transform> masks = new List<Transform>();
        Props.Saw saw;
        float walk, mv;
        public override float TagHeight => 2.6f;
        public override float DizzyHeight => 2.2f;

        static Mesh CylT(float rt, float rb, float h, int seg, float ty) => Cached($"cylT{rt}_{rb}_{h}_{seg}_{ty}", b => { int m = b.Count; b.Cyl(rt, rb, h, seg); b.Xf(m, V(0, ty, 0), Quaternion.identity, Vector3.one); });

        // hand-painted grin mask: chalky face, hollow eyes in smeared rings with drips, a dark nose, a lopsided toothy grin
        static Texture2D maskTex;
        static Texture2D MaskTex()
        {
            if (maskTex) return maskTex;
            var p = new Paint(256, 256, GG.Hex(0xecebe6)); var rng = new System.Random(7);
            System.Func<float> r = () => (float)rng.NextDouble();
            for (int i = 0; i < 250; i++) p.Rect(r() * 256, r() * 256, 1 + r() * 10, 1 + r() * 1.5f, new Color(0.6f + r() * 0.2f, 0.6f + r() * 0.2f, 0.6f + r() * 0.2f), 0.06f);
            var ink = GG.Hex(0x1a1a1c);
            foreach (var (cx, cy, sx) in new[] { (85f, 75f, 1f), (171f, 75f, -1f) })
            {
                for (int k = 0; k < 3; k++)
                {
                    var ring = new List<Vector2>(); for (float a = 0; a <= 6.6f; a += 0.25f) ring.Add(new Vector2(cx + Mathf.Cos(a) * (24 + k * 2) * sx, cy + Mathf.Sin(a) * (29 + k * 1.5f) + Mathf.Max(0, Mathf.Sin(a)) * 5));
                    p.Stroke(ring, 3 + r() * 2, ink, 0.6f);
                }
                for (int i = 0; i < 9; i++) { float a = 0.4f + r() * 2.3f, x = cx + Mathf.Cos(a) * 25 * sx, y = cy + Mathf.Sin(a) * 31 + 4, len = 9 + r() * 27, w = 1 + r() * 2; p.Rect(x - w, y, w * 2, len, ink, 0.85f); p.Ellipse(x, y + len, w * 1.1f, w * 1.1f, ink, 0.85f); }
                p.Ellipse(cx + 3 * sx, cy - 3, 18, 22, GG.Hex(0x070607), 1, 0.3f * sx);
                p.Ellipse(cx + 6 * sx, cy - 7, 3, 2, GG.Hex(0x3c3c40), 0.5f);
            }
            p.Poly(Paint.Quad(new Vector2(128, 102), new Vector2(103, 131), new Vector2(111, 143)).Concat2(Paint.Quad(new Vector2(111, 143), new Vector2(128, 150), new Vector2(145, 143))).Concat2(Paint.Quad(new Vector2(145, 143), new Vector2(153, 131), new Vector2(128, 102))), ink, 0.92f);
            var grin = new List<Vector2>();
            for (int i = 0; i <= 40; i++) { float t = i / 40f; grin.Add(new Vector2(30 + t * 190, 165 - Mathf.Sin(t * Mathf.PI) * 4 - Mathf.Pow(t, 6) * 60)); }
            grin.Add(new Vector2(235, 90));
            for (int i = 40; i >= 0; i--) { float t = i / 40f; grin.Add(new Vector2(35 + t * 175, 165 + Mathf.Sin(t * Mathf.PI) * 60 - Mathf.Pow(t, 5) * 30)); }
            p.Poly(grin, ink, 0.95f);
            p.Ellipse(125, 190, 70, 22, GG.Hex(0x46464a), 0.55f, -0.08f);
            System.Action<float, float, float, float, bool> tooth = (tx, ty, w, h, down) =>
            {
                var pts = down ? new List<Vector2> { new Vector2(tx, ty), new Vector2(tx + w, ty), new Vector2(tx + w * 0.95f, ty + h * 0.8f), new Vector2(tx + w * 0.5f, ty + h), new Vector2(tx + w * 0.05f, ty + h * 0.8f) }
                                : new List<Vector2> { new Vector2(tx, ty), new Vector2(tx + w, ty), new Vector2(tx + w * 0.95f, ty - h * 0.8f), new Vector2(tx + w * 0.5f, ty - h), new Vector2(tx + w * 0.05f, ty - h * 0.8f) };
                p.Poly(pts, GG.Hex(0xf2f1ec)); pts.Add(pts[0]); p.Stroke(pts, 1.5f, ink, 0.9f);
            };
            foreach (var (a, b, w, h) in new[] { (45f, 168f, 13f, 15f), (64f, 169f, 20f, 21f), (98f, 170f, 17f, 23f), (125f, 168f, 22f, 19f), (161f, 159f, 13f, 25f) }) tooth(a, b, w, h, true);
            foreach (var (a, b, w, h) in new[] { (62f, 218f, 15f, 12f), (85f, 223f, 12f, 16f), (107f, 224f, 17f, 13f), (131f, 221f, 9f, 11f) }) tooth(a, b, w, h, false);
            for (int i = 0; i < 9; i++) { float t = 0.1f + r() * 0.75f, x = 35 + t * 175, y = 165 + Mathf.Sin(t * Mathf.PI) * 60 - Mathf.Pow(t, 5) * 30, len = 7 + r() * 20, w = 1 + r() * 1.5f; p.Rect(x - w, y, w * 2, len, ink, 0.85f); p.Ellipse(x, y + len, w, w, ink, 0.85f); }
            for (int i = 0; i < 14; i++) p.Ellipse(r() * 256, r() * 256, 0.5f + r() * 1.5f, 0.5f + r() * 1.5f, ink, 0.25f + r() * 0.4f);
            maskTex = p.Tex(false);
            return maskTex;
        }

        Transform ComedyMask(Transform par, float ang, float tilt, Material m)
        {
            var g2 = new GameObject("Mask").transform; g2.SetParent(par, false); g2.localRotation = Q(0, ang, tilt);
            var mesh = Cached("mask", b => b.SphereSeg(Vector3.zero, Vector3.one * 0.162f, 24, 18, Mathf.PI * 1.5f - 0.82f, 1.64f, 0.5f, 1.75f));
            Part(mesh, m, g2, V(0, -0.01f, 0), new Vector3(1, 1.12f, 1));
            return g2;
        }

        public override void Build()
        {
            g = new GameObject("Model").transform; g.SetParent(transform, false);
            var shirt = Mat(0x6b4a2e, 0.96f); var shirtDk = Mat(0x3e2a19, 1f); var pants = Mat(0x18171b, 0.9f); var skin = Mat(0xcfc0ad, 0.8f); var shoe = Mat(0x2a1d14, 0.7f);
            var ink = Mat(0x0b0806, 1f); var maskM = Textured(MaskTex(), 0.55f, true);
            hips = Group("Hips", g, V(0, 0.98f, 0));
            Part(Cyl(0.17f, 0.16f, 0.18f, 14), pants, hips, Vector3.zero);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                var hip = Group("Leg", hips, V(sx * 0.1f, -0.04f, 0));
                Part(CylT(0.075f, 0.062f, 0.46f, 10, -0.23f), pants, hip, Vector3.zero);
                var kn = Group("Knee", hip, V(0, -0.46f, 0)); Part(SGe, pants, kn, Vector3.zero, Vector3.one * 0.065f);
                Part(CylT(0.06f, 0.05f, 0.44f, 10, -0.22f), pants, kn, Vector3.zero);
                Props.Jag(kn, -0.4f, 0.058f, 8, pants, 0.03f, 0.07f);
                var an = Group("Ankle", kn, V(0, -0.46f, 0)); Part(Box(0.1f, 0.07f, 0.22f), shoe, an, V(0, -0.01f, -0.04f));
                Part(SGe, skin, kn, V(0, -0.43f, 0.01f), new Vector3(0.04f, 0.03f, 0.04f));
                legs.Add((hip, kn, an, sx));
            }
            torso = Group("Torso", hips, V(0, 0.06f, 0));
            Part(CylT(0.21f, 0.165f, 0.58f, 16, 0.29f), shirt, torso, Vector3.zero);
            Part(SGe, shirt, torso, V(0, 0.56f, 0), new Vector3(0.23f, 0.1f, 0.15f));
            Props.Jag(torso, 0.02f, 0.168f, 16, shirt, 0.04f, 0.12f);
            foreach (var (a, y, w, h) in new[] { (-1.7f, 0.38f, 0.06f, 0.04f), (-1.2f, 0.18f, 0.045f, 0.06f), (0.4f, 0.3f, 0.05f, 0.035f), (2.6f, 0.22f, 0.06f, 0.05f), (-2.2f, 0.45f, 0.035f, 0.03f) })
            {
                float r = 0.185f + y * 0.04f;
                Part(SGe, shirtDk, torso, V(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r), new Vector3(w * 1.25f, h * 1.25f, 0.02f), V(0, -a + Mathf.PI / 2, 0));
                Part(SGe, skin, torso, V(Mathf.Cos(a) * (r + 0.004f), y, Mathf.Sin(a) * (r + 0.004f)), new Vector3(w, h, 0.016f), V(0, -a + Mathf.PI / 2, 0));
            }
            Part(Box(0.004f, 0.16f, 0.004f), shirtDk, torso, V(0.08f, 0.3f, -0.205f), null, V(0, 0, 0.3f));
            for (int sx = -1; sx <= 1; sx += 2)
            {
                var sh = Group("Arm", torso, V(sx * 0.25f, 0.52f, 0));
                Part(SGe, shirt, sh, Vector3.zero, Vector3.one * 0.075f); Part(CylT(0.068f, 0.058f, 0.32f, 10, -0.16f), shirt, sh, Vector3.zero);
                var el = Group("Elbow", sh, V(0, -0.32f, 0)); Part(SGe, shirt, el, Vector3.zero, Vector3.one * 0.06f);
                Part(CylT(0.058f, 0.05f, 0.2f, 10, -0.1f), shirt, el, Vector3.zero); Props.Jag(el, -0.19f, 0.052f, 9, shirt, 0.03f, 0.09f);
                Part(CylT(0.036f, 0.032f, 0.12f, 8, -0.26f), skin, el, Vector3.zero);
                var hand = Group("Hand", el, V(0, -0.33f, 0)); Props.HumanHand(hand, sx, 0.8f, skin);
                arms.Add((sh, el, hand));
            }
            var neck = Group("Neck", torso, V(0, 0.62f, 0)); Part(CylT(0.05f, 0.06f, 0.1f, 10, 0.05f), skin, neck, Vector3.zero);
            hd = Group("Head", neck, V(0, 0.2f, 0)); Part(SGe, skin, hd, Vector3.zero, new Vector3(0.13f, 0.15f, 0.13f));
            for (int i = 0; i < 9; i++) Part(Cyl(0.008f, 0.002f, 0.12f, 4), ink, hd, V((Random.value - 0.5f) * 0.14f, 0.13f, (Random.value - 0.5f) * 0.14f), null, V((Random.value - 0.5f) * 1.2f, 0, (Random.value - 0.5f) * 1.2f));
            masks.Add(ComedyMask(hd, 0, 0.05f, maskM)); masks.Add(ComedyMask(hd, 1.95f, -0.22f, maskM)); masks.Add(ComedyMask(hd, -1.95f, 0.25f, maskM));
            var sawHold = Group("SawHold", arms[1].hand, V(0, -0.06f, -0.02f)); sawHold.localRotation = Q(-1.75f, 0.15f, 0);
            saw = Props.Chainsaw(sawHold);
        }

        static float Ease(float t) => t < 0.5f ? 2 * t * t : 1 - Mathf.Pow(-2 * t + 2, 2) / 2;

        public override void Tick(float dt)
        {
            float h = frozen ? 0 : hs; mv = Smooth(mv, Mathf.Min(1, h / 5), 8, dt); float tt = Time.time;
            walk += dt * (2 + h * 1.5f); float c = walk;
            foreach (var Lg in legs)
            {
                float ph = c + (Lg.sx < 0 ? 0 : Mathf.PI), s = Mathf.Sin(ph);
                float hx = s * 0.62f * mv, kx = -(0.08f + Mathf.Max(0, -Mathf.Cos(ph)) * 1.1f * mv);
                Lg.hip.localRotation = Q(hx, 0, Lg.sx * 0.03f); Lg.kn.localRotation = Q(kx, 0, 0); Lg.an.localRotation = Q(-hx - kx * 0.6f, 0, 0);
            }
            g.localPosition = new Vector3(0, Mathf.Abs(Mathf.Cos(c)) * 0.06f * mv - 0.04f * mv, 0);
            float hipY = Mathf.Sin(c) * 0.12f * mv; hips.localRotation = Q(0, hipY, Mathf.Cos(c) * 0.04f * mv);
            float br = Mathf.Sin(tt * 1.8f) * (1 - mv);
            float tw = Mathf.Sin(tt * 0.7f) + 0.35f * Mathf.Sin(tt * 5.3f) * Mathf.Max(0, Mathf.Sin(tt * 0.45f));
            hd.localRotation = Q(0.05f * Mathf.Sin(tt * 1.1f) - 0.1f * mv, 0.25f * Mathf.Sin(tt * 0.38f), 0.28f * tw * (1 - 0.6f * mv));
            for (int i = 0; i < masks.Count; i++) masks[i].localPosition = new Vector3(0, 0.004f * Mathf.Sin(tt * 9 + i * 2) * (0.3f + mv), 0);
            // two-handed carry; a swing hoists the saw over the shoulder and chops down and across
            float j = 0.012f * Mathf.Sin(tt * 70), aP = 0.3f + Mathf.Sin(c) * 0.08f * mv, aE = 0.95f, bP = 0.25f, bE = 0.6f, tw2 = 0, ln = 0;
            if (actT > 0)
            {
                float e = 1 - actT / 0.55f;
                if (e < 0.32f) { float k = Ease(e / 0.32f); aP = Mathf.Lerp(aP, 2.3f, k); aE = Mathf.Lerp(0.95f, 1.5f, k); bP = Mathf.Lerp(0.25f, 1.7f, k); bE = Mathf.Lerp(0.6f, 1.2f, k); tw2 = 0.55f * k; ln = -0.15f * k; }
                else if (e < 0.5f) { float k = Mathf.Pow((e - 0.32f) / 0.18f, 1.6f); aP = Mathf.Lerp(2.3f, 0.15f, k); aE = Mathf.Lerp(1.5f, 0.25f, k); bP = Mathf.Lerp(1.7f, 0.3f, k); bE = Mathf.Lerp(1.2f, 0.4f, k); tw2 = Mathf.Lerp(0.55f, -0.7f, k); ln = Mathf.Lerp(-0.15f, 0.4f, k); }
                else { float k = Ease((e - 0.5f) / 0.5f), o = Mathf.Sin(k * Mathf.PI) * 0.12f; aP = Mathf.Lerp(0.15f, 0.3f, k) - o; aE = Mathf.Lerp(0.25f, 0.95f, k); bP = Mathf.Lerp(0.3f, 0.25f, k); bE = Mathf.Lerp(0.4f, 0.6f, k); tw2 = Mathf.Lerp(-0.7f, 0, k); ln = Mathf.Lerp(0.4f, 0, k); }
            }
            torso.localRotation = Q(0.12f * mv + 0.03f * br + ln, -hipY * 1.4f + tw2, 0);
            torso.localScale = new Vector3(1 + 0.015f * br, 1, 1 + 0.015f * br);
            arms[1].sh.localRotation = Q(aP + j, -0.15f, -0.12f - 0.25f * Mathf.Max(0, tw2)); arms[1].el.localRotation = Q(aE, 0, 0);
            arms[0].sh.localRotation = Q(bP + j, 0.3f, 0.95f); arms[0].el.localRotation = Q(bE, 0, 0);
            Props.SawChain(saw, dt, actT > 0 ? 3.2f : 0.9f);
            saw.root.localPosition = new Vector3(j * 0.5f, 0, 0);
            Look(hd);
            for (int i = 0; i < 2; i++) { var hand = arms[i].hand; Reach(arms[i].sh, arms[i].el, () => hand.position, i == 0 ? handL : handR, i == 0 ? -1 : 1); }
            transform.localRotation = stunned ? Quaternion.Euler(0, Mathf.Sin(tt * 12) * 8, Mathf.Sin(tt * 7) * 6) : Quaternion.identity;
        }
    }

    static class ListExt
    {
        public static List<Vector2> Concat2(this List<Vector2> a, List<Vector2> b) { var l = new List<Vector2>(a); l.AddRange(b.GetRange(1, b.Count - 1)); return l; }
    }
}

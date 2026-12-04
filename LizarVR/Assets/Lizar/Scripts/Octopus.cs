using System.Collections.Generic;
using UnityEngine;

namespace Lizar
{
    // The octopus from DON'T SPLASH: a lumpy red mantle half out of the water, goat-eyes on the surface and eight
    // long arms rebuilt as smooth tubes every frame. Idle, its arms take turns rising out of the water and slapping down.
    // When it grabs someone, the four arms nearest them leave the water and coil round them.
    // The root of the look sits at the octopus's "feet" (PoolRoom.OctoFeet), so the body ends up at the surface.
    public class OctoLook : MonsterLook
    {
        public static float ScreechUntil;          // any octopus screech plays the shudder on whichever octopus is out
        public override float TagHeight => 3.3f;
        public override float DizzyHeight => 2.9f;
        const float BodyY = 1.43f;                 // local height of the body centre (world ~0.18, at the waterline)
        const int NS = 16, RS = 10;
        const float Len = 3.1f;

        Transform body; Material skin;
        readonly Transform[] lids = new Transform[2], pupils = new Transform[2];
        class Arm { public float ang, ph, sl = 0; public bool hit; public Vector3[] pts = new Vector3[NS + 1]; public Mesh mesh; public Vector3[] verts = new Vector3[(NS + 1) * RS]; }
        readonly Arm[] arms = new Arm[8];
        float mv, yawSm, blinkT = 2, slapNext;

        static Texture2D spots;
        static Texture2D Spots()
        {
            if (spots) return spots;
            int N = Quality.Ultra ? 512 : 256; var px = new Color[N * N]; var r = new System.Random(4);
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { float k = y / (float)N; px[y * N + x] = Color.Lerp(GG.Hex(0x8a2232), GG.Hex(0x5a1424), k); }
            for (int i = 0; i < N * 1.2f; i++)
            {
                int cx = r.Next(N), cy = r.Next(N); float rad = 1 + (float)r.NextDouble() * N * 0.02f; bool dark = r.NextDouble() < 0.6;
                for (int y = (int)(cy - rad); y <= cy + rad; y++) for (int x = (int)(cx - rad); x <= cx + rad; x++)
                    {
                        if ((x - cx) * (x - cx) + (y - cy) * (y - cy) > rad * rad) continue; int ix = ((x % N) + N) % N, iy = ((y % N) + N) % N;
                        px[iy * N + ix] = Color.Lerp(px[iy * N + ix], dark ? GG.Hex(0x28050f) : GG.Hex(0xff9682), dark ? 0.35f : 0.25f);
                    }
            }
            spots = new Texture2D(N, N, TextureFormat.RGBA32, true); spots.SetPixels(px); spots.Apply(true); spots.wrapMode = TextureWrapMode.Repeat;
            return spots;
        }

        public override void Build()
        {
            skin = new Material(GG.Lit(Color.white, 0.68f)); skin.mainTexture = Spots(); if (skin.HasProperty("_BaseMap")) skin.SetTexture("_BaseMap", Spots());
            body = new GameObject("Body").transform; body.SetParent(transform, false); body.localPosition = new Vector3(0, BodyY, 0);
            // lumpy mantle leaning back, a softer head below it, a siphon on one side
            var mant = GG.Prim(PrimitiveType.Sphere, body, new Vector3(0, 0.52f, -0.16f), new Vector3(1.24f, 1.56f, 1.44f), skin, false, new Vector3(-22, 0, 0));
            var mf = mant.GetComponent<MeshFilter>(); var mm = Instantiate(mf.sharedMesh); var v = mm.vertices;
            for (int i = 0; i < v.Length; i++) { var p = v[i]; float k = 1 + 0.06f * Mathf.Sin(p.x * 14 + p.y * 6) * Mathf.Sin(p.z * 12) + 0.04f * Mathf.Sin(p.y * 22 + p.z * 8); v[i] = p * k; }
            mm.vertices = v; mm.RecalculateNormals(); mm.RecalculateBounds(); mf.sharedMesh = mm;
            GG.Prim(PrimitiveType.Sphere, body, new Vector3(0, 0.02f, 0.05f), new Vector3(1.24f, 0.84f, 1.2f), skin);
            GG.Prim(PrimitiveType.Cylinder, body, new Vector3(0.48f, 0f, -0.15f), new Vector3(0.16f, 0.14f, 0.16f), skin, false, new Vector3(0, 0, 63));
            // eyes with bar pupils and heavy lids
            for (int s = 0; s < 2; s++)
            {
                float sx = s == 0 ? -1 : 1;
                var e = new GameObject("Eye").transform; e.SetParent(body, false); e.localPosition = new Vector3(sx * 0.4f, 0.28f, 0.3f);
                GG.Prim(PrimitiveType.Sphere, e, Vector3.zero, Vector3.one * 0.26f, GG.Lit(0xfbf8f2, 0.8f));
                GG.Prim(PrimitiveType.Sphere, e, new Vector3(sx * 0.03f, 0, 0.09f), new Vector3(0.18f, 0.18f, 0.12f), GG.Lit(0xe0a020, 0.8f));
                pupils[s] = GG.Prim(PrimitiveType.Cube, e, new Vector3(sx * 0.035f, 0, 0.15f), new Vector3(0.11f, 0.028f, 0.02f), GG.Lit(0x0d0d0d, 0.9f)).transform;
                lids[s] = GG.Prim(PrimitiveType.Sphere, e, new Vector3(0, 0.03f, 0), new Vector3(0.29f, 0.2f, 0.29f), skin).transform;
            }
            // the web between the arms
            GG.Prim(PrimitiveType.Cylinder, body, new Vector3(0, -0.3f, 0), new Vector3(1.9f, 0.08f, 1.9f), skin);
            for (int i = 0; i < 8; i++)
            {
                var a = new Arm { ang = i / 8f * Mathf.PI * 2 + Mathf.PI / 8, ph = i * 1.7f };
                a.mesh = new Mesh { name = "Arm" }; a.mesh.MarkDynamic();
                var uv = new Vector2[(NS + 1) * RS]; var tri = new List<int>();
                for (int k = 0; k <= NS; k++) for (int j = 0; j < RS; j++) uv[k * RS + j] = new Vector2(j / (float)RS, k / (float)NS * 4);
                for (int k = 0; k < NS; k++) for (int j = 0; j < RS; j++) { int p0 = k * RS + j, p1 = k * RS + (j + 1) % RS, p2 = (k + 1) * RS + j, p3 = (k + 1) * RS + (j + 1) % RS; tri.Add(p0); tri.Add(p1); tri.Add(p2); tri.Add(p1); tri.Add(p3); tri.Add(p2); }
                a.mesh.vertices = a.verts; a.mesh.uv = uv; a.mesh.SetTriangles(tri, 0);
                var g = new GameObject("Arm"); g.transform.SetParent(transform, false);
                g.AddComponent<MeshFilter>().sharedMesh = a.mesh;
                var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = skin; r.shadowCastingMode = GG.Shadows;
                arms[i] = a;
            }
        }

        public override void Tick(float dt)
        {
            float tt = Time.time;
            mv = Smooth(mv, Mathf.Min(1, hs / 7f), 5, dt);
            var pool = PoolRoom.I;
            bool scr = Time.time < ScreechUntil;
            // jet pulse when it surges, slow breathing when still, a shudder while screeching
            float pulse = Mathf.Sin(tt * (1.4f + mv * 4));
            body.localScale = new Vector3(1 + 0.05f * pulse * (0.3f + mv), 1 - 0.04f * pulse * (0.3f + mv), 1 + 0.05f * pulse * (0.3f + mv)) * (scr ? 1 + 0.04f * Mathf.Sin(tt * 60) : 1);
            body.localPosition = new Vector3(0, BodyY + 0.05f * Mathf.Sin(tt * 1.3f), 0);
            body.localRotation = Quaternion.Euler(-14 * mv + 2 * Mathf.Sin(tt * 0.9f), 0, 0);
            if ((blinkT -= dt) <= 0) blinkT = 2 + Random.value * 4;
            IVictim v = pool && pool.Busy ? pool.Victim : null;
            for (int s = 0; s < 2; s++) { lids[s].localRotation = Quaternion.Euler(blinkT < 0.15f ? 0 : (v != null || scr ? -55 : -35), 0, 0); pupils[s].localScale = new Vector3(0.11f, v != null || scr ? 0.05f : 0.028f, 0.02f); }

            // idle: arms take turns lifting out of the water and slapping down
            if (mv < 0.35f && v == null && (slapNext -= dt) <= 0) { slapNext = 0.35f + Random.value * 0.6f; var free = System.Array.FindAll(arms, x => x.sl <= 0); if (free.Length > 0) { var a = free[Random.Range(0, free.Length)]; a.sl = 0.95f; a.hit = false; } }
            // a telegraphed swing (actT) raises two arms
            if (actT > 0.9f) { int c = 0; foreach (var a in arms) if (a.sl <= 0 && c < 2) { a.sl = 0.95f; a.hit = false; c++; } }

            Vector3 tgtL = v != null ? transform.InverseTransformPoint(v.Position) : Vector3.zero;
            // the four arms nearest the victim do the grabbing
            var order = new List<int> { 0, 1, 2, 3, 4, 5, 6, 7 };
            if (v != null) order.Sort((a, b) => (Mathf.Cos(arms[b].ang) * tgtL.x + Mathf.Sin(arms[b].ang) * tgtL.z).CompareTo(Mathf.Cos(arms[a].ang) * tgtL.x + Mathf.Sin(arms[a].ang) * tgtL.z));
            float gk = v != null ? Mathf.Min(1, pool.GrabTime / 0.3f) : 0;
            float surface = 1.25f - 0.3f;   // local height just under the water
            for (int i = 0; i < 8; i++)
            {
                var A = arms[i]; float ca = Mathf.Cos(A.ang), sa = Mathf.Sin(A.ang);
                float bx = ca * 0.42f, bz = sa * 0.42f, by = BodyY - 0.3f, trail = 0.75f * mv;
                float dx = ca * (1 - trail), dz = sa * (1 - trail) - trail * 1.3f, dl = Mathf.Sqrt(dx * dx + dz * dz); if (dl < 1e-3f) dl = 1;
                int who = v != null ? order.IndexOf(i) : 9; bool grabbing = who < 4;
                for (int k = 0; k <= NS; k++)
                {
                    float s = k / (float)NS;
                    float wav = Mathf.Sin(tt * (2 + mv * 3) - s * 6 + A.ph) * 0.45f * s, wav2 = Mathf.Sin(tt * 1.6f - s * 5 + A.ph * 1.3f) * 0.3f * s;
                    var p = new Vector3(bx + dx / dl * s * Len + (-dz / dl) * wav, by - 0.55f * s + wav2 - 0.3f * s * s, bz + dz / dl * s * Len + (dx / dl) * wav);
                    if (A.sl > 0)
                    {
                        float e = 1 - A.sl / 0.95f, lift = e < 0.62f ? Mathf.Sin(e / 0.62f * Mathf.PI / 2) : Mathf.Max(-0.15f, 1 - (e - 0.62f) / 0.3f * 1.15f);
                        p.y += lift * 2.1f * Mathf.Pow(s, 1.4f); p.x += ca * lift * 0.4f * s; p.z += sa * lift * 0.4f * s;
                        if (lift <= 0 && p.y > surface) p.y = surface;
                    }
                    else if (p.y > surface) p.y = surface;
                    if (grabbing && gk > 0)
                    {
                        float pull = pool.GrabTime > 0.5f ? (pool.GrabTime - 0.5f) * 0.25f : 0, ox = Mathf.Cos(who * 1.6f) * pull, oz = Mathf.Sin(who * 1.6f) * pull;
                        Vector3 q;
                        if (s < 0.72f) { float u = s / 0.72f; var c1 = new Vector3(bx + (tgtL.x - bx) * 0.3f, 2.55f, bz + (tgtL.z - bz) * 0.3f); var b0 = new Vector3(bx, by, bz); var t1 = new Vector3(tgtL.x + ox, tgtL.y - 0.1f, tgtL.z + oz); q = (1 - u) * (1 - u) * b0 + 2 * u * (1 - u) * c1 + u * u * t1; }
                        else { float u = (s - 0.72f) / 0.28f, a2 = u * Mathf.PI * 2.4f + who * 1.5f + tt * 2; q = new Vector3(tgtL.x + ox + Mathf.Cos(a2) * 0.24f, tgtL.y - 0.25f + u * 0.55f, tgtL.z + oz + Mathf.Sin(a2) * 0.24f); }
                        p = Vector3.Lerp(p, q, gk);
                    }
                    A.pts[k] = p;
                }
                if (A.sl > 0)
                {
                    A.sl -= dt;
                    if (!A.hit && A.sl < 0.95f * 0.3f) { A.hit = true; var w = transform.TransformPoint(A.pts[NS]); if (PoolRoom.InPoolXZ(w) && pool) { pool.SplashFx(w, 0.55f); Sfx.Splash(w, 0.35f); } }
                }
                Tube(A);
            }
        }

        void Tube(Arm A)
        {
            Vector3 up = Vector3.up;
            for (int k = 0; k <= NS; k++)
            {
                Vector3 t = (A.pts[Mathf.Min(NS, k + 1)] - A.pts[Mathf.Max(0, k - 1)]).normalized;
                Vector3 n = Vector3.Cross(t, Mathf.Abs(t.y) > 0.95f ? Vector3.right : up).normalized, b = Vector3.Cross(t, n);
                float s = k / (float)NS, r = 0.17f * Mathf.Pow(1 - s, 0.85f) + 0.018f;
                for (int j = 0; j < RS; j++) { float a = j / (float)RS * Mathf.PI * 2; A.verts[k * RS + j] = A.pts[k] + (n * Mathf.Cos(a) + b * Mathf.Sin(a)) * r; }
            }
            A.mesh.vertices = A.verts; A.mesh.RecalculateNormals(); A.mesh.RecalculateBounds();
        }
    }

    // The octopus when no player is it (the host runs it; everyone else copies). It is blind and hunts by sound:
    // every new noise it hears sends it lunging there at full speed. Anyone still wet gets grabbed at once; a dry
    // lizard it only heard gets a telegraphed swing (two arms rise first) that it can still dodge.
    public class OctoBot : MonoBehaviour
    {
        public bool puppet;
        OctoLook look; TextMesh nameTag;
        Vector3 vel, netPos, patrol; float netYaw, netSpeed, dashT, patrolT, grabCD = 2f, swingT; IVictim swingV; PoolRoom.Noise? heard;
        public float SwingT => swingT;
        public IVictim SwingV => swingV;

        public static OctoBot Spawn(Vector3 at, bool puppet)
        {
            var g = new GameObject("The Octopus"); g.transform.position = at;
            var o = g.AddComponent<OctoBot>(); o.puppet = puppet; o.netPos = at; return o;
        }
        void Start()
        {
            var lg = new GameObject("Look"); lg.transform.SetParent(transform, false);
            look = lg.AddComponent<OctoLook>(); look.Build();
            nameTag = GG.Text(transform, new Vector3(0, look.TagHeight, 0), 0.016f, GG.Hex(0xff9a9a)); nameTag.text = "The Octopus";
        }
        public void Snapshot(GameState g) { g.ai = new BotState { active = true, pos = transform.position, yaw = transform.eulerAngles.y, speed = new Vector3(vel.x, 0, vel.z).magnitude }; g.aiSwing = swingT; }
        public void FromNet(GameState g) { netPos = g.ai.pos; netYaw = g.ai.yaw; netSpeed = g.ai.speed; swingT = g.aiSwing; }

        void Update()
        {
            float dt = Time.deltaTime; var gm = GameManager.I; var pool = PoolRoom.I;
            if (gm == null || pool == null) return;
            if (puppet)
            {
                float k = 1 - Mathf.Exp(-10 * dt);
                transform.position = Vector3.Lerp(transform.position, netPos, k);
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0, netYaw, 0), k);
                look.vel = transform.forward * netSpeed; look.actT = swingT; look.Tick(dt); Tag(); return;
            }
            Think(gm, pool, dt);
            look.vel = vel; look.actT = swingT; look.Tick(dt); Tag();
        }
        void Tag() { if (nameTag && Camera.main) nameTag.transform.rotation = Quaternion.LookRotation(nameTag.transform.position - Camera.main.transform.position); }

        void Think(GameManager gm, PoolRoom pool, float dt)
        {
            grabCD -= dt; float tt = Time.time; var me = transform.position;
            bool busy = pool.Busy;
            // what can it hear?
            IVictim tgt = null; float bd = 1e9f; Vector3 heardAt = me;
            foreach (var v in gm.victims)
            {
                if (v == null || !v.Alive || pool.Held(v)) continue; var feet = v.Position - Vector3.up * 0.5f; if (PoolRoom.Done(feet)) continue;
                float d = GG.Flat(feet, me); bool wet = pool.WetT(v) < 0.8f; bool heardIt = false; Vector3 at = feet;
                if (!wet) for (int i = pool.noises.Count - 1; i >= 0; i--) { var n = pool.noises[i]; if (ReferenceEquals(n.who, v) && tt - n.t < 1.2f && GG.Flat(n.p, me) < n.hear) { heardIt = true; at = n.p; break; } }
                if ((wet || heardIt) && d < bd) { bd = d; tgt = v; heardAt = at; }
            }
            PoolRoom.Noise? last = null;
            for (int i = pool.noises.Count - 1; i >= 0; i--) { var n = pool.noises[i]; if (tt - n.t > 3) break; if (GG.Flat(n.p, me) < n.hear) { last = n; break; } }
            dashT -= dt; if (last.HasValue && (!heard.HasValue || heard.Value.t != last.Value.t)) { heard = last; dashT = 0.9f; }
            if (swingT > 0) { swingT -= dt; tgt = swingV; }
            Vector3 goal; float sp;
            if (tgt != null) { goal = heardAt; sp = swingV != null ? 0 : (dashT > 0 ? 13 : 3.5f); }
            else if (last.HasValue) { goal = last.Value.p; sp = dashT > 0 ? 13 : 3.5f; }
            else
            {
                // heard nothing lately: drift around where it last heard something
                if ((patrolT -= dt) <= 0 || GG.Flat(patrol, me) < 1) { float cz = pool.noises.Count > 0 ? pool.noises[pool.noises.Count - 1].p.z : me.z; patrol = new Vector3(Random.Range(-PoolRoom.Wd / 2 + 1, PoolRoom.Wd / 2 - 1), 0, Mathf.Clamp(cz + Random.Range(-12f, 12f), PoolRoom.Z1 + 2, PoolRoom.Z0 - 3)); patrolT = 5 + Random.value * 4; }
                goal = patrol; sp = 2.6f;
            }
            if (busy || gm.roundOver) sp = 0; if (gm.GraceLeft > 0) sp = 2f;
            Vector3 to = goal - me; to.y = 0; float L = Mathf.Max(to.magnitude, 1e-3f), kk = 1 - Mathf.Exp(-(sp > 9 ? 6 : 3) * dt);
            Vector3 want = to / L * sp * Mathf.Min(1, L / 1.5f);
            vel.x += (want.x - vel.x) * kk; vel.z += (want.z - vel.z) * kk; vel.y = 0;
            me += vel * dt; me.x = Mathf.Clamp(me.x, -PoolRoom.Wd / 2 + 0.7f, PoolRoom.Wd / 2 - 0.7f); me.z = Mathf.Clamp(me.z, PoolRoom.Z1 + 0.8f, PoolRoom.Z0 - 0.8f); me.y = PoolRoom.OctoFeet;
            transform.position = me;
            if (new Vector2(vel.x, vel.z).sqrMagnitude > 0.2f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(new Vector3(vel.x, 0, vel.z)), Mathf.Min(1, dt * 4));

            // wet lizards get grabbed at once; a dry one it only heard gets a telegraphed swing
            if (swingV != null && swingT <= 0)
            {
                var v = swingV; swingV = null; float d = GG.Flat(v.Position, me);
                if (v.Alive && !pool.Held(v) && d < 2.3f && !busy && !gm.roundOver) { grabCD = 6; gm.OctoGrab(transform, v); }
                else { grabCD = 1.5f; pool.SplashFx(me + transform.forward * 1.6f, 0.7f); }
            }
            else if (tgt != null && swingV == null && grabCD <= 0 && !busy && gm.GraceLeft <= 0 && !gm.roundOver)
            {
                float d = GG.Flat(tgt.Position, me), dh = GG.Flat(heardAt, me);
                if (pool.WetT(tgt) < 0.8f && d < 2.8f) { grabCD = 6; gm.OctoGrab(transform, tgt); }
                else if (dh < 1.2f && d < 3.5f) { swingV = tgt; swingT = 1.0f; }
            }
        }
    }
}

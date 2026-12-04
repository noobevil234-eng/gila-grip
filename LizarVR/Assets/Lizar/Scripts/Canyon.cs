using UnityEngine;

namespace Lizar
{
    // Builds a red-rock canyon arena: cliff walls with coloured strata, mesas, pillars,
    // boulders, cacti and a little garden with a pond. A new layout every round.
    public class Canyon : MonoBehaviour
    {
        public float W = 34f;                 // half-size of the arena (inner face of the walls)
        public Vector3 garden;
        public float gardenR = 3f;
        public Vector3 playerSpawn = new Vector3(0, 0, 26f);
        public Vector3 monsterSpawn = new Vector3(0, 0, -26f);
        public TextMesh board;

        Transform root;
        System.Random rng;

        static readonly int[] Strata = { 0xc4623a, 0xd98a55, 0xa9482c, 0xe3a872, 0xb85a36, 0xcf7a4a, 0x9a3f26 };
        float R() => (float)rng.NextDouble();
        float R(float a, float b) => a + (b - a) * R();

        public void Build(int seed)
        {
            if (root) { root.gameObject.SetActive(false); Destroy(root.gameObject); }
            rng = new System.Random(seed);
            root = new GameObject("Canyon").transform;
            root.SetParent(transform, false);

            // ground
            var ground = GG.Prim(PrimitiveType.Plane, root, Vector3.zero, new Vector3(W * 0.2f + 3, 1, W * 0.2f + 3), Quality.Sand(GG.Hex(0xe2a873)), true);
            ground.name = "Ground";
            ground.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ground.GetComponent<Renderer>().receiveShadows = true;
            // darker sand patches
            for (int i = 0; i < 25; i++)
                GG.Prim(PrimitiveType.Cylinder, root, new Vector3(R(-W, W), 0.005f, R(-W, W)), new Vector3(R(3, 9), 0.005f, R(3, 9)), Quality.Sand(GG.Hex(0xc58350), 6f));

            // cliff walls: stacked strata blocks all round
            for (float i = -W; i < W; i += 4f)
            {
                Wall(new Vector3(i + 2, 0, -W - 2));
                Wall(new Vector3(i + 2, 0, W + 2));
                Wall(new Vector3(-W - 2, 0, i + 2));
                Wall(new Vector3(W + 2, 0, i + 2));
            }

            // garden spot, kept clear
            float ga = R() * Mathf.PI * 2f, gr = R(10, 22);
            garden = new Vector3(Mathf.Clamp(Mathf.Cos(ga) * gr, -24, 24), 0, Mathf.Clamp(Mathf.Sin(ga) * gr, -24, 14));
            GG.Prim(PrimitiveType.Cylinder, root, garden + Vector3.up * 0.01f, new Vector3(gardenR * 2 + 1.4f, 0.01f, gardenR * 2 + 1.4f), GG.Lit(0x7aa848, 0.05f));
            GG.Prim(PrimitiveType.Cylinder, root, garden + Vector3.up * 0.02f, new Vector3(gardenR * 0.85f, 0.01f, gardenR * 0.85f), GG.Lit(0x3f9fbd, 0.8f));
            int[] flowers = { 0xf59aa6, 0xffd04a, 0xff7a2f, 0xfff3d6, 0xd7a6ff };
            for (int k = 0; k < 60; k++)
            {
                float a = R() * Mathf.PI * 2f, r = R(gardenR * 0.5f, gardenR);
                var p = garden + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                GG.Prim(PrimitiveType.Cylinder, root, p + Vector3.up * 0.12f, new Vector3(0.015f, 0.12f, 0.015f), GG.Lit(0x4f7f32));
                GG.Prim(PrimitiveType.Sphere, root, p + Vector3.up * 0.25f, new Vector3(0.08f, 0.04f, 0.08f), GG.Lit(flowers[k % flowers.Length]));
            }

            // mesas with a climbing step
            for (int i = 0; i < 9; i++)
            {
                float sx = R(4, 9), sz = R(4, 9), h = R(1.6f, 5.5f);
                if (!Free(out var p, Mathf.Max(sx, sz) * 0.6f + 1)) continue;
                Block(p, new Vector3(sx, h, sz), true);
                if (R() < 0.7f)
                {
                    float dx = R() < 0.5f ? 1 : -1;
                    Block(p + new Vector3(dx * (sx / 2 + 1), 0, R(-1, 1)), new Vector3(2, h * 0.5f, 2), true);
                }
            }
            // rock pillars and a natural arch
            for (int i = 0; i < 8; i++)
                if (Free(out var p, 1.4f)) Pillar(p, R(0.6f, 1.2f), R(3, 8));
            if (Free(out var ap, 4f))
            {
                float h = R(4, 6);
                Pillar(ap + Vector3.left * 2, 0.6f, h); Pillar(ap + Vector3.right * 2, 0.6f, h);
                Block(ap + Vector3.up * h, new Vector3(5.4f, 0.7f, 1.6f), true);
            }
            // boulders
            for (int i = 0; i < 18; i++)
            {
                float r = R(0.45f, 1.2f);
                if (!Free(out var p, r)) continue;
                var b = GG.Prim(PrimitiveType.Sphere, root, p + Vector3.up * r * 0.35f, new Vector3(r * 2.2f, r * 1.5f, r * 2.4f), Quality.Rock(GG.Hex(Strata[rng.Next(Strata.Length)])), true);
                b.transform.localRotation = Quaternion.Euler(0, R(0, 360), 0);
            }
            // cacti
            for (int i = 0; i < 14; i++)
                if (Free(out var p, 0.6f)) Cactus(p, R(1.8f, 3f));

            // scoreboard on the north wall
            var sign = GG.Prim(PrimitiveType.Cube, root, new Vector3(0, 6, -W + 0.1f), new Vector3(7, 4, 0.2f), GG.Lit(0x3d1a10));
            board = GG.Text(root, new Vector3(0, 6, -W + 0.25f), 0.05f, GG.Hex(0xf2c891));
            board.transform.localRotation = Quaternion.Euler(0, 180, 0);
            board.text = "LIZAR";

            Scatter();
            Quality.Sky(root, RenderSettings.sun ? -RenderSettings.sun.transform.forward : new Vector3(-0.5f, 0.6f, 0.4f).normalized, seed);
            // everything solid in the canyon is on the World layer: lizard hands grip it for climbing
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = WorldLayer;
            Physics.SyncTransforms();
        }

        public void Clear() { if (root) { root.gameObject.SetActive(false); Destroy(root.gameObject); root = null; } board = null; }

        public const int WorldLayer = 8;

        // grass tufts, pebbles and desert shrubs, each merged into one mesh
        void Scatter()
        {
            var grass = new MB(); var peb = new MB(); var shrub = new MB();
            int nG = Quality.Ultra ? 900 : 300, nP = Quality.Ultra ? 500 : 200, nS = Quality.Ultra ? 160 : 60;
            float cx = 0, cz = 0;
            for (int i = 0; i < nG; i++)
            {
                if (R() < 0.12f) { cx = R(-W + 2, W - 2); cz = R(-W + 2, W - 2); }
                float x = cx + R(-0.9f, 0.9f), z = cz + R(-0.9f, 0.9f);
                if (!OnGround(x, z)) continue;
                float s = R(0.7f, 1.4f);
                for (int k = 0; k < 5; k++)
                {
                    int m = grass.Count; grass.Cyl(0.0002f, 0.018f * s, (0.32f + k * 0.03f) * s, 4);
                    grass.Xf(m, WX.V(0, 0.17f * s, 0), WX.QW(0, k * 1.3f + R() * 3, (k - 2) * 0.22f), Vector3.one);
                    grass.Xf(m, WX.V(x, 0, -z), Quaternion.identity, Vector3.one);
                }
            }
            for (int i = 0; i < nP; i++)
            {
                float x = R(-W, W), z = R(-W, W); if (!OnGround(x, z)) continue;
                float s = R(0.04f, 0.13f); peb.Ellipsoid(WX.V(x, s * 0.25f, -z), new Vector3(s, s * 0.6f, s * 0.9f), 7, 5);
            }
            for (int i = 0; i < nS; i++)
            {
                float x = R(-W, W), z = R(-W, W); if (!OnGround(x, z)) continue;
                float s = R(0.5f, 1.2f);
                for (int k = 0; k < 4; k++) shrub.Ellipsoid(WX.V(x + R(-0.25f, 0.25f) * s, 0.22f * s + R(0, 0.1f), -z + R(-0.25f, 0.25f) * s), new Vector3(0.3f, 0.22f, 0.3f) * s, 10, 7);
            }
            grass.Make("Grass", root, GG.Lit(0xc2ad62, 0.1f)).GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            peb.Make("Pebbles", root, Quality.Rock(GG.Hex(0xa65a36), 0.3f));
            shrub.Make("Shrubs", root, GG.Lit(0x7e7a3a, 0.05f));
        }

        bool OnGround(float x, float z)
        {
            if (GG.Flat(new Vector3(x, 0, z), garden) < gardenR + 0.5f) return false;
            return !Physics.Raycast(new Vector3(x, 25, z), Vector3.down, out var hit, 30f) || hit.point.y < 0.05f;
        }

        void Wall(Vector3 at)
        {
            float h = R(9, 18), y = -1.5f;
            int bands = 4;
            for (int k = 0; k < bands; k++)
            {
                float bh = h / bands;
                var g = GG.Prim(PrimitiveType.Cube, root, new Vector3(at.x, y + bh / 2, at.z), new Vector3(4.3f, bh, 4.3f) + Vector3.one * R(-0.2f, 0.2f),
                    Quality.Rock(GG.Hex(Strata[rng.Next(Strata.Length)])), true);
                g.transform.localRotation = Quaternion.Euler(0, R(-4, 4), 0);
                y += bh;
            }
        }

        void Block(Vector3 at, Vector3 size, bool strata)
        {
            int bands = Mathf.Max(1, Mathf.RoundToInt(size.y / 1.2f));
            float y = -0.3f, bh = (size.y + 0.3f) / bands;
            for (int k = 0; k < bands; k++)
            {
                GG.Prim(PrimitiveType.Cube, root, new Vector3(at.x, at.y + y + bh / 2, at.z), new Vector3(size.x, bh, size.z),
                    Quality.Rock(GG.Hex(strata ? Strata[rng.Next(Strata.Length)] : 0xc4623a)), true);
                y += bh;
            }
            GG.Prim(PrimitiveType.Cube, root, new Vector3(at.x, at.y + size.y + 0.02f, at.z), new Vector3(size.x + 0.1f, 0.1f, size.z + 0.1f), Quality.Rock(GG.Hex(0xe7b98c), 0.8f), true);
        }

        void Pillar(Vector3 at, float r, float h)
        {
            GG.Prim(PrimitiveType.Cylinder, root, at + Vector3.up * h / 2, new Vector3(r * 2, h / 2, r * 2), Quality.Rock(GG.Hex(Strata[rng.Next(Strata.Length)])), true);
            GG.Prim(PrimitiveType.Cylinder, root, at + Vector3.up * (h + 0.15f), new Vector3(r * 2.3f, 0.15f, r * 2.3f), Quality.Rock(GG.Hex(0xe7b98c), 0.8f), true);
        }

        void Cactus(Vector3 at, float h)
        {
            var green = Quality.Rock(GG.Hex(0x5f8a3e), 0.6f);
            GG.Prim(PrimitiveType.Capsule, root, at + Vector3.up * h / 2, new Vector3(0.45f, h / 2, 0.45f), green, true);
            for (int s = -1; s <= 1; s += 2)
            {
                float y = h * (s < 0 ? 0.45f : 0.6f);
                GG.Prim(PrimitiveType.Capsule, root, at + new Vector3(s * 0.4f, y, 0), new Vector3(0.24f, 0.25f, 0.24f), green, false, new Vector3(0, 0, 90));
                GG.Prim(PrimitiveType.Capsule, root, at + new Vector3(s * 0.62f, y + 0.35f, 0), new Vector3(0.24f, 0.4f, 0.24f), green);
            }
            GG.Prim(PrimitiveType.Sphere, root, at + Vector3.up * (h + 0.05f), Vector3.one * 0.12f, GG.Lit(0xf59aa6));
        }

        // a random spot clear of the garden, the spawns and everything already placed
        bool Free(out Vector3 p, float r)
        {
            for (int i = 0; i < 60; i++)
            {
                p = new Vector3(R(-W + 3, W - 3), 0, R(-W + 3, W - 3));
                if (GG.Flat(p, garden) < gardenR + 2 + r) continue;
                if (GG.Flat(p, playerSpawn) < 6 + r || GG.Flat(p, monsterSpawn) < 6 + r) continue;
                Physics.SyncTransforms();
                if (Physics.CheckBox(p + Vector3.up * 2, new Vector3(r + 0.8f, 1.9f, r + 0.8f))) continue;
                return true;
            }
            p = Vector3.zero;
            return false;
        }

        public Vector3 RandomOpen()
        {
            for (int i = 0; i < 40; i++)
            {
                var p = new Vector3(Random.Range(-W + 6, W - 6), 0, Random.Range(-W + 6, W - 6));
                if (!Physics.CheckCapsule(p + Vector3.up * 0.55f, p + Vector3.up * 1.3f, 0.4f)) return p + Vector3.up * 0.05f;
            }
            return new Vector3(0, 0.05f, 0);
        }

        // the same spots on every player's machine, for a shared seed
        public Vector3 RandomOpen(System.Random r)
        {
            for (int i = 0; i < 40; i++)
            {
                var p = new Vector3((float)(r.NextDouble() * 2 - 1) * (W - 6), 0, (float)(r.NextDouble() * 2 - 1) * (W - 6));
                if (!Physics.CheckCapsule(p + Vector3.up * 0.55f, p + Vector3.up * 1.3f, 0.4f)) return p + Vector3.up * 0.05f;
            }
            return new Vector3(0, 0.05f, 0);
        }

        public Vector3 GardenPoint()
        {
            float a = Random.value * Mathf.PI * 2f, r = Random.Range(0.6f, gardenR - 0.3f);
            return garden + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
        }

        public bool InGarden(Vector3 p) => GG.Flat(p, garden) < gardenR + 0.5f;
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace Lizar
{
    // Body parts that can be ripped off. A lizard with Head lost is dead.
    [System.Flags]
    public enum Part { None = 0, ArmL = 1, ArmR = 2, Tail = 4, Head = 8, LegL = 16, LegR = 32 }

    // Anything the monster can hunt: the VR player and the lizard bots.
    public interface IVictim
    {
        string Name { get; }
        Vector3 Position { get; }
        bool Alive { get; }
        Part Lost { get; }
        void Rip(Part p, string how);
        void Knock(Vector3 dir, float power);
    }

    // Shared helpers: materials, primitives and colours.
    public static class GG
    {
        public static Material baseMat;   // lit material (URP Lit or Standard), set up by the editor tool
        public static Material fxMat;     // unlit transparent (Sprites/Default) for blood, flashes and goo
        public static Material echoMat;   // unlit opaque (URP Unlit), for the octopus's echo outlines
        public static Font font;
        // cast shadows on everything in high quality
        public static UnityEngine.Rendering.ShadowCastingMode Shadows = UnityEngine.Rendering.ShadowCastingMode.Off;

        static readonly Dictionary<int, Material> litCache = new Dictionary<int, Material>();
        static readonly Dictionary<int, Material> fxCache = new Dictionary<int, Material>();

        public static Color Hex(int h) => new Color(((h >> 16) & 255) / 255f, ((h >> 8) & 255) / 255f, (h & 255) / 255f);

        static void SetCol(Material m, Color c)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }

        public static Material Lit(Color c, float smooth = 0.15f)
        {
            int key = c.GetHashCode() ^ (int)(smooth * 1000);
            if (litCache.TryGetValue(key, out var m) && m) return m;
            m = baseMat ? new Material(baseMat) : new Material(Shader.Find("Standard"));
            SetCol(m, c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            m.enableInstancing = true;
            litCache[key] = m;
            return m;
        }

        public static Material Lit(int hex, float smooth = 0.15f) => Lit(Hex(hex), smooth);

        // A fresh (not shared) unlit transparent material, for things that fade.
        public static Material Fx(Color c, bool shared = true)
        {
            int key = c.GetHashCode();
            if (shared && fxCache.TryGetValue(key, out var m) && m) return m;
            m = fxMat ? new Material(fxMat) : new Material(Shader.Find("Sprites/Default"));
            SetCol(m, c);
            if (shared) fxCache[key] = m;
            return m;
        }

        public static void SetColor(Material m, Color c) => SetCol(m, c);

        // Make a primitive, parented and coloured. Colliders are removed unless asked for.
        public static GameObject Prim(PrimitiveType t, Transform parent, Vector3 localPos, Vector3 localScale, Material mat,
            bool collider = false, Vector3? euler = null)
        {
            var g = GameObject.CreatePrimitive(t);
            if (!collider) Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            g.transform.localScale = localScale;
            if (euler.HasValue) g.transform.localEulerAngles = euler.Value;
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = Shadows;
            return g;
        }

        public static GameObject Prim(PrimitiveType t, Transform parent, Vector3 localPos, Vector3 localScale, int hex,
            bool collider = false, Vector3? euler = null) => Prim(t, parent, localPos, localScale, Lit(hex), collider, euler);

        // A capsule stretched between two local points (a limb segment).
        public static GameObject Bone(Transform parent, Vector3 a, Vector3 b, float radius, Material mat)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            Vector3 d = b - a;
            float len = d.magnitude;
            g.transform.localPosition = (a + b) * 0.5f;
            g.transform.localRotation = Quaternion.FromToRotation(Vector3.up, d.sqrMagnitude > 1e-6f ? d / len : Vector3.up);
            g.transform.localScale = new Vector3(radius * 2f, (len + radius * 2f) * 0.5f, radius * 2f);
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = Shadows;
            return g;
        }

        public static TextMesh Text(Transform parent, Vector3 localPos, float size, Color c, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            var g = new GameObject("Text");
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            var t = g.AddComponent<TextMesh>();
            t.font = font;
            t.fontSize = 64;
            t.characterSize = size;
            t.anchor = anchor;
            t.alignment = anchor == TextAnchor.MiddleLeft || anchor == TextAnchor.UpperLeft ? TextAlignment.Left : TextAlignment.Center;
            t.color = c;
            if (font) g.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            return t;
        }

        public static float Flat(Vector3 a, Vector3 b) { a.y = 0; b.y = 0; return Vector3.Distance(a, b); }

        public static string PartName(Part p)
        {
            switch (p)
            {
                case Part.ArmL: return "left arm";
                case Part.ArmR: return "right arm";
                case Part.Tail: return "tail";
                case Part.Head: return "head";
                case Part.LegL: return "left leg";
                case Part.LegR: return "right leg";
            }
            return "part";
        }

        public static readonly Part[] AllParts = { Part.ArmL, Part.ArmR, Part.Tail, Part.LegL, Part.LegR, Part.Head };

        public static int LegsLeft(Part lost) => 2 - ((lost & Part.LegL) != 0 ? 1 : 0) - ((lost & Part.LegR) != 0 ? 1 : 0);
        public static float LegSpeed(Part lost) { int n = LegsLeft(lost); return n == 2 ? 1f : n == 1 ? 0.55f : 0.3f; }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace Lizar
{
    // Blood spray (one shared particle system), ground splats and flying body parts.
    public class Gore : MonoBehaviour
    {
        public static Gore I;
        public static bool On = true;

        ParticleSystem blood;
        readonly Queue<GameObject> splats = new Queue<GameObject>();
        readonly List<GameObject> debris = new List<GameObject>();
        const int MaxSplats = 90, MaxDebris = 40;

        void Awake()
        {
            I = this;
            var g = new GameObject("BloodParticles");
            g.transform.SetParent(transform, false);
            blood = g.AddComponent<ParticleSystem>();
            blood.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = blood.main;
            main.loop = false;
            main.playOnAwake = false;
            main.maxParticles = 1500;
            main.startLifetime = 1.4f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.06f);
            main.startColor = new ParticleSystem.MinMaxGradient(GG.Hex(0x8e0a14), GG.Hex(0x5e0710));
            main.gravityModifier = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = blood.emission; em.enabled = false;
            var sh = blood.shape; sh.enabled = false;
            var col = blood.collision;
            col.enabled = true;
            col.type = ParticleSystemCollisionType.World;
            col.mode = ParticleSystemCollisionMode.Collision3D;
            col.bounce = 0f;
            col.lifetimeLoss = 1f;
            col.quality = ParticleSystemCollisionQuality.Low;
            var r = g.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = GG.Fx(Color.white);
            r.renderMode = ParticleSystemRenderMode.Billboard;
            blood.Play();
        }

        public static void Spray(Vector3 pos, Vector3 dir, int count)
        {
            if (!On || I == null) return;
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                Vector3 v = Random.insideUnitSphere * 2.5f + Vector3.up * Random.Range(1f, 3f) + dir * Random.Range(1.5f, 5f);
                ep.position = pos;
                ep.velocity = v;
                I.blood.Emit(ep, 1);
            }
            int n = count >= 12 ? Mathf.Min(5, count / 12) : 0;
            for (int i = 0; i < n; i++)
            {
                Vector3 p = pos + new Vector3(Random.Range(-0.8f, 0.8f), 0, Random.Range(-0.8f, 0.8f)) + dir * Random.Range(0f, 1.2f);
                Splat(p, Random.Range(0.15f, 0.45f), GG.Hex(0x7a0812));
            }
        }

        public static void Splat(Vector3 near, float size, Color c)
        {
            if (I == null) return;
            if (!Physics.Raycast(near + Vector3.up * 1.5f, Vector3.down, out var hit, 4f, ~0, QueryTriggerInteraction.Ignore)) return;
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            q.transform.position = hit.point + hit.normal * 0.012f;
            q.transform.rotation = Quaternion.LookRotation(-hit.normal) * Quaternion.Euler(0, 0, Random.Range(0, 360f));
            q.transform.localScale = new Vector3(size, size * Random.Range(0.6f, 1f), 1);
            q.GetComponent<Renderer>().sharedMaterial = GG.Fx(c);
            q.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            I.splats.Enqueue(q);
            while (I.splats.Count > MaxSplats) { var o = I.splats.Dequeue(); if (o) Destroy(o); }
        }

        // Detach a body part so it flies off with physics.
        public static void Fling(Transform part, Vector3 outward, float life = 25f)
        {
            if (part == null) return;
            part.SetParent(null, true);
            var rb = part.gameObject.AddComponent<Rigidbody>();
            rb.mass = 0.5f;
            var bc = part.gameObject.AddComponent<SphereCollider>();
            bc.radius = 0.12f / Mathf.Max(0.05f, part.lossyScale.x);
            Vector3 v0 = outward * Random.Range(2.5f, 4f) + Vector3.up * Random.Range(4f, 5.5f);
#if UNITY_6000_0_OR_NEWER
            rb.linearVelocity = v0;
#else
            rb.velocity = v0;
#endif
            rb.angularVelocity = Random.insideUnitSphere * 12f;
            if (I != null)
            {
                I.debris.Add(part.gameObject);
                while (I.debris.Count > MaxDebris) { var o = I.debris[0]; I.debris.RemoveAt(0); if (o) Destroy(o); }
                if (On) part.gameObject.AddComponent<Drip>();
            }
            Destroy(part.gameObject, life);
        }

        public static void ClearAll()
        {
            if (I == null) return;
            while (I.splats.Count > 0) { var o = I.splats.Dequeue(); if (o) Destroy(o); }
            foreach (var o in I.debris) if (o) Destroy(o);
            I.debris.Clear();
            I.blood.Clear();
        }
    }

    // A flying part drips blood for a few seconds.
    public class Drip : MonoBehaviour
    {
        float t;
        void Update()
        {
            t += Time.deltaTime;
            if (t > 4f) { Destroy(this); return; }
            if (Random.value < 0.25f) Gore.Spray(transform.position, Vector3.down * 0.2f, 1);
        }
    }
}

using UnityEngine;

namespace Lizar
{
    // Floating pickups: goo blasters (8 knockback shots) and clay cat grenades. Grab one by touching it.
    public class GooPickup : MonoBehaviour
    {
        public bool cat;
        Transform model, ring;
        float respawn, baseY;
        public bool Ready => respawn <= 0;

        public static GooPickup Spawn(Transform parent, Vector3 at, bool cat = false)
        {
            var g = new GameObject(cat ? "CatPickup" : "GooPickup");
            g.transform.SetParent(parent, false);
            g.transform.position = at;
            var p = g.AddComponent<GooPickup>();
            p.cat = cat;
            p.model = cat ? Props.Cat(g.transform) : Props.Blaster(g.transform, out _);
            p.model.localScale = Vector3.one * (cat ? 2.2f : 2.4f);
            p.ring = WX.Part(WX.Torus(0.45f, 0.03f, 6, 24, Mathf.PI * 2), GG.Fx(GG.Hex(cat ? 0xf59aa6 : 0xffd04a)), g.transform, new Vector3(0, -0.85f, 0), null, new Vector3(Mathf.PI / 2, 0, 0));
            p.baseY = at.y;
            return p;
        }

        public bool TryTake(Vector3 handOrBody, float reach)
        {
            if (!Ready || Vector3.Distance(handOrBody, model.position) > reach) return false;
            respawn = cat ? 16f : 12f;
            Sfx.Chirp(model.position);
            return true;
        }

        void Update()
        {
            respawn -= Time.deltaTime;
            model.gameObject.SetActive(Ready);
            ring.gameObject.SetActive(Ready);
            model.Rotate(0, Time.deltaTime * 90f, 0, Space.World);
            model.localPosition = new Vector3(0, Mathf.Sin(Time.time * 2f + baseY) * 0.12f, 0);
        }
    }

    // A goo shot. Every player simulates every shot; each player only applies hits to themselves,
    // and the host applies hits to the bots and the AI monster.
    public class GooShot : MonoBehaviour
    {
        Vector3 vel; ulong owner;
        float life = 1.6f;

        public static void Fire(Vector3 from, Vector3 dir, ulong owner)
        {
            var g = GG.Prim(PrimitiveType.Sphere, null, from, Vector3.one * 0.16f, GG.Lit(0xff8a3d, 0.9f));
            var s = g.AddComponent<GooShot>();
            s.vel = dir.normalized * 22f; s.owner = owner;
            Sfx.Goo(from);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            life -= dt;
            if (life <= 0) { Destroy(gameObject); return; }
            vel.y -= 3f * dt;
            Vector3 step = vel * dt;
            var gm = GameManager.I;
            // did it hit me?
            if (gm && owner != NetHub.MyId && gm.player.Alive)
            {
                var me = gm.player; float r = me.IsMonster ? 1.0f : 0.5f; var c = me.transform.position;
                var near = new Vector3(c.x, Mathf.Clamp(transform.position.y, c.y, c.y + (me.IsMonster ? me.EyeHeight : 1.1f)), c.z);
                if (Vector3.Distance(transform.position, near) < r) { me.Knock(vel, 7f); Destroy(gameObject); return; }
            }
            // puppets on other players' machines have no colliders: check them by distance
            if (gm && !NetHub.IsHost)
            {
                if (gm.raptor) { var c = gm.raptor.transform.position; if (Vector3.Distance(transform.position, new Vector3(c.x, Mathf.Clamp(transform.position.y, c.y, c.y + 2.4f), c.z)) < 0.8f) { Destroy(gameObject); return; } }
                foreach (var bt in gm.bots) if (bt && bt.Alive && Vector3.Distance(transform.position, bt.Position) < 0.5f) { Destroy(gameObject); return; }
            }
            if (Physics.SphereCast(transform.position, 0.08f, step.normalized, out var hit, step.magnitude, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.GetComponentInParent<VRPlayer>()) { transform.position += step; return; }
                var r = hit.collider.GetComponentInParent<Raptor>();
                var b = hit.collider.GetComponentInParent<LizardBot>();
                if (r) { if (NetHub.IsHost) r.Stun(0.9f, vel.normalized * 4f); }
                else if (b) { if (NetHub.IsHost) b.Knock(vel, 7f); }
                else Gore.Splat(hit.point, 0.5f, GG.Hex(0xff7a2f));
                Destroy(gameObject); return;
            }
            transform.position += step;
        }
    }

    // A thrown clay cat: it yowls through the air, bursts in a puff and stuns the monster for 5 seconds.
    public class CatShot : MonoBehaviour
    {
        const float STUN = 5f, RADIUS = 3.6f;
        Vector3 vel; ulong owner;
        float life = 1.5f;

        public static void Throw(Vector3 from, Vector3 dir, ulong owner)
        {
            var c = Props.Cat(null);
            c.position = from;
            var s = c.gameObject.AddComponent<CatShot>();
            s.vel = dir.normalized * 13f + Vector3.up * 3f; s.owner = owner;
            Sfx.Yowl(from);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            life -= dt;
            vel.y -= 9.8f * dt;
            Vector3 step = vel * dt;
            bool boom = life <= 0;
            var gm = GameManager.I;
            if (!boom && gm && gm.MonsterPresent && !(gm.MonsterIsMe && owner == NetHub.MyId) && Vector3.Distance(transform.position, gm.MonsterPos + Vector3.up * 1.2f) < 1.3f) boom = true;
            if (!boom && Physics.SphereCast(transform.position, 0.12f, step.normalized, out var hit, step.magnitude, ~0, QueryTriggerInteraction.Ignore)
                && !hit.collider.GetComponentInParent<VRPlayer>()) boom = true;
            if (boom) { Burst(); return; }
            transform.position += step;
            transform.Rotate(dt * 500f, dt * 290f, 0, Space.Self);
        }

        void Burst()
        {
            Vector3 p = transform.position;
            Sfx.Yowl(p);
            new GameObject("Puff").AddComponent<Puff>().transform.position = p;
            var gm = GameManager.I;
            if (gm && gm.MonsterPresent)
            {
                var m = gm.MonsterPos;
                float my = Mathf.Clamp(p.y, m.y, m.y + 2.3f);
                if (Vector3.Distance(p, new Vector3(m.x, my, m.z)) < RADIUS)
                {
                    if (gm.raptor && NetHub.IsHost) gm.raptor.Stun(STUN, Vector3.zero);
                    if (gm.MonsterIsMe && owner != NetHub.MyId) gm.player.Stun(STUN);
                }
            }
            Destroy(gameObject);
        }
    }

    public class Puff : MonoBehaviour
    {
        Material m; float t;
        void Start()
        {
            var s = WX.Part(WX.SGe, m = GG.Fx(new Color(1f, 0.96f, 0.88f, 0.7f), false), transform, Vector3.zero, Vector3.one * 0.3f);
            s.name = "PuffBall";
        }
        void Update()
        {
            t += Time.deltaTime;
            transform.localScale = Vector3.one * (1 + t * 23f);
            GG.SetColor(m, new Color(1f, 0.96f, 0.88f, Mathf.Max(0, 0.7f - t * 1.6f)));
            if (t > 0.45f) { Destroy(m); Destroy(gameObject); }
        }
    }
}

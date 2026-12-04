using UnityEngine;

namespace Lizar
{
    public enum MonsterKind { CanyonRaptor, Rustgrip, FishGolem, HollowIdol, Merrymaker, Octopus }

    // The monster bot. It hunts the nearest living lizard and tears parts off when it gets close.
    // It can wear any of the five web-game monsters:
    //  - Canyon Raptor: sweeps its tail to slice lizards in half
    //  - Rustgrip: a giant robot lizard with a grabber claw
    //  - Fish Golem: knuckle-walks, chops with its cleaver and slams its tail
    //  - Hollow Idol: a stone statue that only moves while nobody looks at it, and takes heads
    //  - Merrymaker: swings a chainsaw that can cut lizards in half
    [RequireComponent(typeof(CharacterController))]
    public class Raptor : MonoBehaviour
    {
        public MonsterKind kind;
        public bool puppet;           // on clients the AI monster copies the host
        Vector3 netPos; float netYaw, netSpeed; bool netAir;
        CharacterController cc;
        MonsterLook look;
        Vector3 vel;
        float ripCD = 1f, tailCD = 4f, stun, jawT, armT, actT, swingT = -1f, stuck, roarCD = 3f, watchT;
        bool watched;
        Vector3 swingDir;
        TextMesh nameTag;
        Transform dizzy;
        public bool Stunned => stun > 0;
        public bool Watched => watched;

        public static string NameOf(MonsterKind k) =>
            k == MonsterKind.CanyonRaptor ? "Canyon Raptor" : k == MonsterKind.Rustgrip ? "The Rustgrip" : k == MonsterKind.FishGolem ? "The Fish Golem" : k == MonsterKind.HollowIdol ? "The Hollow Idol" : k == MonsterKind.Octopus ? "The Octopus" : "The Merrymaker";
        public string DisplayName => NameOf(kind);

        public static Raptor Spawn(Vector3 at, MonsterKind kind, bool puppet = false)
        {
            var g = new GameObject(NameOf(kind));
            g.transform.position = at;
            var cc = g.AddComponent<CharacterController>();
            float h = kind == MonsterKind.CanyonRaptor ? 2.6f : kind == MonsterKind.HollowIdol ? 2.1f : kind == MonsterKind.Merrymaker ? 2.0f : 2.4f;
            float r = kind == MonsterKind.FishGolem ? 0.55f : kind == MonsterKind.Merrymaker ? 0.4f : 0.5f;
            cc.radius = r; cc.height = h; cc.center = new Vector3(0, h / 2, 0); cc.stepOffset = 0.5f; cc.slopeLimit = 50;
            var m = g.AddComponent<Raptor>(); m.kind = kind; m.puppet = puppet; m.netPos = at; if (puppet) cc.enabled = false;
            return m;
        }

        void Start()
        {
            cc = GetComponent<CharacterController>();
            var lg = new GameObject("Look");
            lg.transform.SetParent(transform, false);
            switch (kind)
            {
                case MonsterKind.Rustgrip: look = lg.AddComponent<RustLook>(); break;
                case MonsterKind.FishGolem: look = lg.AddComponent<FishLook>(); break;
                case MonsterKind.HollowIdol: look = lg.AddComponent<IdolLook>(); break;
                case MonsterKind.Merrymaker: look = lg.AddComponent<MerryLook>(); break;
                default: look = lg.AddComponent<RaptorLook>(); break;
            }
            look.Build();
            nameTag = GG.Text(transform, new Vector3(0, look.TagHeight, 0), 0.016f, NameColor());
            nameTag.text = DisplayName;
            // ring of little clay cats over a stunned monster
            dizzy = new GameObject("Dizzy").transform; dizzy.SetParent(transform, false); dizzy.localPosition = new Vector3(0, look.DizzyHeight, 0);
            for (int k = 0; k < 4; k++)
            {
                float a = k / 4f * Mathf.PI * 2;
                var c = Props.Cat(dizzy); c.localScale = Vector3.one * 0.7f;
                c.localPosition = WX.U(new Vector3(Mathf.Cos(a) * 0.35f, 0, Mathf.Sin(a) * 0.35f)); c.localRotation = WX.Q(0, -a, 0);
            }
            dizzy.gameObject.SetActive(false);
        }

        Color NameColor() => GG.Hex(kind == MonsterKind.CanyonRaptor ? 0x7fe3ef : kind == MonsterKind.Rustgrip ? 0xff8a6a : kind == MonsterKind.FishGolem ? 0x9fb4c8 : kind == MonsterKind.HollowIdol ? 0xd8ccb4 : 0xe8d6b8);

        public void Stun(float t, Vector3 push)
        {
            stun = Mathf.Max(stun, t);
            push.y = 0;
            vel += push;
        }

        // ---- network ----
        public void Snapshot(GameState g)
        {
            g.ai = new BotState { active = true, pos = transform.position, yaw = transform.eulerAngles.y, speed = new Vector3(vel.x, 0, vel.z).magnitude, air = cc && !cc.isGrounded };
            g.aiJaw = jawT; g.aiArm = armT; g.aiSwing = swingT; g.aiStun = stun > 0; g.aiWatched = watched;
        }
        public void FromNet(GameState g)
        {
            netPos = g.ai.pos; netYaw = g.ai.yaw; netSpeed = g.ai.speed; netAir = g.ai.air;
            if (g.aiJaw > jawT + 0.1f) jawT = g.aiJaw; if (g.aiArm > armT + 0.1f) { armT = g.aiArm; actT = 0.55f; }
            if (g.aiSwing >= 0 && swingT < 0) swingT = g.aiSwing;
            stun = g.aiStun ? Mathf.Max(stun, 0.6f) : 0; watched = g.aiWatched;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            var gm = GameManager.I;
            if (gm == null || look == null) return;
            stun -= dt; ripCD -= dt; tailCD -= dt; jawT -= dt; armT -= dt; actT -= dt; roarCD -= dt;

            if (puppet) { PuppetUpdate(dt); return; }
            if (kind == MonsterKind.HollowIdol && (watchT -= dt) <= 0) { watchT = 0.1f; watched = gm.IsWatched(transform.position + Vector3.up * 1.2f, null); }

            IVictim best = null; float bd = 1e9f;
            foreach (var v in gm.victims)
            {
                if (v == null || !v.Alive) continue;
                float d = GG.Flat(v.Position, transform.position);
                if (d < bd) { bd = d; best = v; }
            }

            Vector3 want = Vector3.zero;
            if (best != null) { want = best.Position - transform.position; want.y = 0; if (want.sqrMagnitude > 1e-4f) want.Normalize(); }
            bool stone = kind == MonsterKind.HollowIdol && watched;
            bool frozen = stun > 0 || swingT >= 0 || gm.roundOver || stone;
            float speed = frozen ? 0f : Speed(bd);

            if (cc.isGrounded || stone)
            {
                float k = stone ? 1f : Mathf.Min(1f, dt * 8f);
                vel.x += (want.x * speed - vel.x) * k;
                vel.z += (want.z * speed - vel.z) * k;
                if (stuck > 0.35f && !frozen) { vel.y = kind == MonsterKind.HollowIdol ? 8.5f : 6.5f; stuck = 0; }
            }
            vel.y -= 9.8f * dt;
            Vector3 before = transform.position;
            var flags = cc.Move(vel * dt);
            if ((flags & CollisionFlags.Below) != 0 && vel.y < 0) vel.y = -1f;
            Vector3 moved = transform.position - before; moved.y = 0;
            if ((flags & CollisionFlags.Sides) != 0 && moved.magnitude < speed * dt * 0.3f) stuck += dt; else stuck = Mathf.Max(0, stuck - dt);

            Vector3 face = swingT >= 0 ? swingDir : (want.sqrMagnitude > 0 ? want : new Vector3(vel.x, 0, vel.z));
            if (face.sqrMagnitude > 0.01f && stun <= 0 && !stone)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(face), Mathf.Min(1f, dt * (kind == MonsterKind.HollowIdol ? 30f : 8f)));

            // attack whoever is in reach
            float reach = kind == MonsterKind.Merrymaker ? 2.0f : kind == MonsterKind.Rustgrip ? 1.9f : 1.7f;
            if (best != null && bd < reach && ripCD <= 0 && !frozen)
            {
                ripCD = kind == MonsterKind.Merrymaker ? 1.0f : 0.9f; jawT = 0.45f; armT = 0.4f; actT = 0.55f;
                Attack(best);
            }
            // tail swing: the raptor sweeps, the Fish Golem slams
            bool tails = kind == MonsterKind.CanyonRaptor || kind == MonsterKind.FishGolem;
            if (tails && best != null && bd < 3.8f && tailCD <= 0 && !frozen && Random.value < 0.5f)
            {
                tailCD = 8f; swingT = 0f; swingDir = want; vel.x = vel.z = 0;
                gm.EmitEvent(NetEvent.Tail, transform.position, swingDir, -1, 0, 1);
                Sfx.Swish(transform.position);
            }
            else if (tailCD <= 0 && bd < 3.8f) tailCD = 1.2f;

            if (swingT >= 0)
            {
                float prev = swingT;
                swingT += dt;
                if (prev < 0.32f && swingT >= 0.32f) TailHit(gm);
                if (swingT > 0.8f) swingT = -1f;
            }
            if (roarCD <= 0 && best != null && bd < 10f && !stone) { roarCD = Random.Range(6f, 12f); Sfx.Roar(transform.position); }

            look.vel = stone ? Vector3.zero : vel;
            look.air = !cc.isGrounded && Mathf.Abs(vel.y) > 1.5f;
            look.jawT = jawT; look.armT = armT; look.actT = actT; look.slamT = swingT >= 0 ? 0.8f - swingT : 0;
            look.stunned = stun > 0; look.frozen = stone;
            look.Tick(dt);

            dizzy.gameObject.SetActive(stun > 0.5f);
            if (dizzy.gameObject.activeSelf) dizzy.Rotate(0, dt * 170f, 0, Space.Self);
            if (nameTag && Camera.main) nameTag.transform.rotation = Quaternion.LookRotation(nameTag.transform.position - Camera.main.transform.position);
            if (transform.position.y < -10f) { cc.enabled = false; transform.position = gm.canyon.monsterSpawn + Vector3.up; cc.enabled = true; vel = Vector3.zero; }
        }

        void PuppetUpdate(float dt)
        {
            float k = 1 - Mathf.Exp(-12 * dt);
            transform.position = Vector3.Lerp(transform.position, netPos, k);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0, netYaw, 0), k);
            if (swingT >= 0) { swingT += dt; if (swingT > 0.8f) swingT = -1; }
            look.vel = transform.forward * netSpeed; look.air = netAir;
            look.jawT = jawT; look.armT = armT; look.actT = actT; look.slamT = swingT >= 0 ? 0.8f - swingT : 0;
            look.stunned = stun > 0; look.frozen = kind == MonsterKind.HollowIdol && watched;
            look.Tick(dt);
            dizzy.gameObject.SetActive(stun > 0.3f);
            if (dizzy.gameObject.activeSelf) dizzy.Rotate(0, dt * 170f, 0, Space.Self);
            if (nameTag && Camera.main) nameTag.transform.rotation = Quaternion.LookRotation(nameTag.transform.position - Camera.main.transform.position);
        }

        float Speed(float bd)
        {
            switch (kind)
            {
                case MonsterKind.HollowIdol: return 10f;                 // the fastest thing in the game, when unseen
                case MonsterKind.FishGolem: return bd < 6f ? 6.1f : 4.1f;
                case MonsterKind.Merrymaker: return bd < 6f ? 7.0f : 5.0f;
                case MonsterKind.Rustgrip: return bd < 6f ? 6.0f : 4.8f;
                default: return bd < 6f ? 5.6f : 4.8f;
            }
        }

        void Attack(IVictim v) { Strike(kind, v, transform.position); GameManager.I.EmitEvent(NetEvent.Attack, transform.position, transform.forward); }

        // what each monster does to a lizard it catches (used by the AI and by player monsters)
        public static void Strike(MonsterKind kind, IVictim v, Vector3 at)
        {
            var transform = new { position = at };
            if (kind == MonsterKind.HollowIdol) { v.Rip(Part.Head, "lost their head to the Idol!"); Sfx.Rip(transform.position); return; }
            if (kind == MonsterKind.Merrymaker)
            {
                Sfx.Saw(transform.position);
                int lost = 0; foreach (var p in GG.AllParts) if ((v.Lost & p) != 0) lost++;
                if (lost >= 2 || Random.value < 0.35f) { Halve(v, "got cut in half by the chainsaw!"); return; }
            }
            else Sfx.Rip(transform.position);
            Part pick = PickPart(v.Lost);
            v.Rip(pick, pick == Part.Head ? "lost their head!" : null);
        }

        public static void Halve(IVictim v, string how)
        {
            v.Rip(Part.LegL, how); v.Rip(Part.LegR, null); v.Rip(Part.Tail, null); v.Rip(Part.Head, how);
        }

        static Part PickPart(Part lost)
        {
            if (Random.value < 0.22f) return Part.Head;
            var left = new System.Collections.Generic.List<Part>();
            foreach (var p in GG.AllParts) if (p != Part.Head && (lost & p) == 0) left.Add(p);
            return left.Count == 0 ? Part.Head : left[Random.Range(0, left.Count)];
        }

        void TailHit(GameManager gm)
        {
            Sfx.Thump(transform.position);
            if (gm.player) gm.player.Shake(0.4f, transform.position);
            foreach (var v in gm.victims)
            {
                if (v == null || !v.Alive || v is RemoteAvatar) continue;   // remote players check the swing themselves
                Vector3 d = v.Position - transform.position; d.y = 0;
                float L = d.magnitude;
                if (L < 0.3f || L > 4.3f) continue;
                if (Vector3.Dot(d / L, swingDir) < -0.35f) continue;
                Halve(v, kind == MonsterKind.FishGolem ? "got flattened by the tail slam!" : "got sliced in half by the tail!");
            }
            Gore.Splat(transform.position + swingDir * 2.5f, 1.2f, GG.Hex(0x3a1f12));
        }
    }
}

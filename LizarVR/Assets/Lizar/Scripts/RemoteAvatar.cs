using UnityEngine;

namespace Lizar
{
    // Another player in your room. Their lizard or monster body stands where they stand, its head turns
    // the way their headset looks, its arms reach for their real hands, and its mouth moves when they talk.
    public class RemoteAvatar : MonoBehaviour, IVictim
    {
        public ulong id;
        public PlayerState st;
        public int lastEvent = -1;
        LizardBody liz; MonsterLook mon; bool isMon; byte kind; int color = -1;
        TextMesh nameTag; Transform gun, cat;
        Vector3 vel, lastPos; float yaw; bool fresh = true; Part shown;
        public float jawT, armT, actT, slamT, stun;

        public string Name => st != null ? st.name : "Lizard";
        public Vector3 Position => transform.position + Vector3.up * 0.5f;
        public bool Alive => st != null && (st.lost & (int)Part.Head) == 0;
        public Part Lost => st != null ? (Part)st.lost : 0;
        public bool IsMonster => isMon;
        public MonsterKind Kind => (MonsterKind)kind;
        public Transform HeadT { get; private set; }

        // the owner applies rips to themselves: send them the rip
        public void Rip(Part p, string how) { if (GameManager.I) GameManager.I.SendRip((long)id, p, how); }
        public void Knock(Vector3 dir, float power) { }

        public static RemoteAvatar Make(ulong id)
        {
            var g = new GameObject("Player " + id);
            var r = g.AddComponent<RemoteAvatar>(); r.id = id;
            r.HeadT = new GameObject("HeadPoint").transform; r.HeadT.SetParent(g.transform, false);
            return r;
        }

        void Rebuild()
        {
            if (liz) Destroy(liz.gameObject); if (mon) Destroy(mon.gameObject);
            liz = null; mon = null; shown = 0;
            if (isMon)
            {
                var lg = new GameObject("Look"); lg.transform.SetParent(transform, false);
                switch ((MonsterKind)kind)
                {
                    case MonsterKind.Rustgrip: mon = lg.AddComponent<RustLook>(); break;
                    case MonsterKind.FishGolem: mon = lg.AddComponent<FishLook>(); break;
                    case MonsterKind.HollowIdol: mon = lg.AddComponent<IdolLook>(); break;
                    case MonsterKind.Merrymaker: mon = lg.AddComponent<MerryLook>(); break;
                    case MonsterKind.Octopus: mon = lg.AddComponent<OctoLook>(); break;
                    default: mon = lg.AddComponent<RaptorLook>(); break;
                }
                mon.Build();
            }
            else liz = LizardBody.Build(transform, GG.Hex(color));
            if (nameTag) Destroy(nameTag.gameObject);
            nameTag = GG.Text(transform, new Vector3(0, isMon ? mon.TagHeight : 1.45f, 0), 0.018f, isMon ? GG.Hex(0xff8a6a) : GG.Hex(color));
            nameTag.text = Name;
        }

        public void Apply(PlayerState s)
        {
            bool rebuild = st == null || s.monster != isMon || (s.monster && s.kind != kind) || (!s.monster && s.color != color);
            st = s; isMon = s.monster; kind = s.kind; color = s.color;
            if (rebuild) Rebuild();
            if (nameTag && nameTag.text != s.name) nameTag.text = s.name;
            if (fresh) { transform.position = s.feet; yaw = s.yaw; fresh = false; lastPos = s.feet; }
        }

        void Update()
        {
            if (st == null) return;
            float dt = Time.deltaTime, k = 1 - Mathf.Exp(-12 * dt);
            transform.position = Vector3.Lerp(transform.position, st.feet, k);
            yaw = Mathf.LerpAngle(yaw, st.yaw, k);
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            vel = Vector3.Lerp(vel, (transform.position - lastPos) / Mathf.Max(dt, 1e-3f), 0.3f); lastPos = transform.position;
            HeadT.position = st.head; HeadT.rotation = st.headRot;

            // head turn relative to the body
            var local = Quaternion.Inverse(transform.rotation) * st.headRot; var e = local.eulerAngles;
            float hy = Mathf.DeltaAngle(0, e.y), hp = Mathf.DeltaAngle(0, e.x);
            float talk = Mathf.Clamp01(Mathf.Max(Voice.Energy(st.authId), st.talking ? 0.6f : 0) * (0.8f + 0.4f * Mathf.Sin(Time.time * 18)));
            Part lost = (Part)st.lost;
            Vector3? hl = (lost & Part.ArmL) == 0 ? st.handL : (Vector3?)null, hr = (lost & Part.ArmR) == 0 ? st.handR : (Vector3?)null;
            jawT -= dt; armT -= dt; actT -= dt; slamT -= dt; stun -= dt;

            if (liz)
            {
                if (lost != shown) { foreach (var p in GG.AllParts) if ((lost & p) != 0 && (shown & p) == 0) liz.RipOff(p); liz.ApplyLost(lost); shown = lost; }
                liz.headYaw = hy; liz.headPitch = hp; liz.mouthOpen = talk; liz.handTargetL = hl; liz.handTargetR = hr;
                liz.SetBlink(st.blink);
                liz.Animate(st.speed, st.air, Alive, dt);
            }
            else if (mon)
            {
                mon.vel = transform.forward * st.speed; mon.air = st.air; mon.headYaw = hy; mon.headPitch = hp; mon.talk = talk;
                mon.handL = hl; mon.handR = hr; mon.jawT = jawT; mon.armT = armT; mon.actT = actT; mon.slamT = Mathf.Max(0, slamT); mon.stunned = stun > 0;
                mon.frozen = false;
                mon.Tick(dt);
            }
            // goo blaster and cat in their hands
            if (st.gun && !gun) gun = Props.Blaster(null, out _); if (!st.gun && gun) { Destroy(gun.gameObject); gun = null; }
            if (st.cat && !cat) { cat = Props.Cat(null); cat.localScale = Vector3.one * 0.8f; }
            if (!st.cat && cat) { Destroy(cat.gameObject); cat = null; }
            if (gun) { gun.position = st.handR; gun.rotation = st.rotR; }
            if (cat) { cat.position = st.handL + st.rotL * new Vector3(0, 0.06f, 0); cat.rotation = st.rotL; }
            if (nameTag && Camera.main) nameTag.transform.rotation = Quaternion.LookRotation(nameTag.transform.position - Camera.main.transform.position);
        }

        void OnDestroy() { if (gun) Destroy(gun.gameObject); if (cat) Destroy(cat.gameObject); }
    }
}

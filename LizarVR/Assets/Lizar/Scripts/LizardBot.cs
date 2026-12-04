using UnityEngine;

namespace Lizar
{
    // A lizard bot: wanders the canyon, hangs out in the garden, runs from the monster and keeps an eye on it.
    // On the host it thinks for itself; on everyone else it is a puppet that copies the host.
    [RequireComponent(typeof(CharacterController))]
    public class LizardBot : MonoBehaviour, IVictim
    {
        public string botName = "Lizard";
        public Color color = Color.green;
        public int index;
        public bool puppet;

        CharacterController cc;
        LizardBody body;
        TextMesh nameTag;
        Vector3 vel, goal, netPos; float netYaw, netSpeed; bool netAir;
        float goalT, stun, stuck, glance, glanceT;
        Part lost;

        public string Name => botName;
        public Vector3 Position => transform.position + Vector3.up * 0.5f;
        public bool Alive => (lost & Part.Head) == 0;
        public Part Lost => lost;
        // the Hollow Idol rules: eyes dry out and blink; now and then a bot stops to stare at the Idol
        public bool Blinking => blinkT > 0;
        public bool Staring { get; private set; }
        float dry, dryMax, blinkT, stareT; bool shut;
        public Vector3? HeldAt;     // set while the octopus has hold of this bot (host)
        // Don't Splash: which float it is hopping to
        PoolRoom.Float hop; Vector3 hopAt; Vector2 hopSize; bool hopFinish; float hopT, aim, frozeT, dodgeRoll; bool dodged;

        public static LizardBot Spawn(string name, Color col, Vector3 at, int index, bool puppet)
        {
            var g = new GameObject("Bot " + name);
            g.transform.position = at;
            var cc = g.AddComponent<CharacterController>();
            cc.radius = 0.3f; cc.height = 1.1f; cc.center = new Vector3(0, 0.56f, 0); cc.stepOffset = 0.35f; cc.slopeLimit = 50;
            var b = g.AddComponent<LizardBot>();
            b.botName = name; b.color = col; b.index = index; b.puppet = puppet; b.netPos = at;
            return b;
        }

        void Start()
        {
            cc = GetComponent<CharacterController>();
            if (puppet) cc.enabled = false;
            body = LizardBody.Build(transform, color);
            nameTag = GG.Text(transform, new Vector3(0, 1.45f, 0), 0.018f, color);
            nameTag.text = botName;
            goal = transform.position;
        }

        public void Rip(Part p, string how)
        {
            if (!Alive || (lost & p) != 0) return;
            if (puppet) { GameManager.I.SendRip(1000 + index, p, how); return; }   // the host owns the bots
            LoseVisual(p, how);
        }

        void LoseVisual(Part p, string how)
        {
            lost |= p;
            if (body) { body.RipOff(p); body.ApplyLost(lost); }
            if (p == Part.Head && GameManager.I) GameManager.I.Note(botName + " " + (how ?? "lost their head!"));
        }

        public void Knock(Vector3 dir, float power)
        {
            if (!Alive || puppet) return;
            dir.y = 0;
            vel += dir.normalized * power + Vector3.up * power * 0.45f;
            stun = 1.3f;
        }

        // ---- network ----
        public BotState Snapshot() => new BotState { active = true, pos = transform.position, yaw = transform.eulerAngles.y, speed = new Vector3(vel.x, 0, vel.z).magnitude, air = cc && !cc.isGrounded, blink = Blinking, stare = Staring, lost = (int)lost };
        public void FromNet(BotState b)
        {
            netPos = b.pos; netYaw = b.yaw; netSpeed = b.speed; netAir = b.air; blinkT = b.blink ? 1 : 0; Staring = b.stare;
            var nl = (Part)b.lost;
            foreach (var p in GG.AllParts) if ((nl & p) != 0 && (lost & p) == 0) LoseVisual(p, null);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            var gm = GameManager.I;
            if (body == null || gm == null) return;
            bool hasMon = gm.MonsterPresent; Vector3 monPos = gm.MonsterPos;

            if (puppet)
            {
                float k = 1 - Mathf.Exp(-12 * dt);
                transform.position = Vector3.Lerp(transform.position, netPos, k);
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0, netYaw, 0), k);
                Finish(netSpeed, netAir, hasMon, monPos, dt);
                return;
            }

            if (HeldAt.HasValue) { cc.enabled = false; transform.position = HeldAt.Value - Vector3.up * 0.5f; cc.enabled = true; vel = Vector3.zero; Finish(0, true, hasMon, monPos, dt); return; }
            if (gm.PoolMode && gm.pool) { PoolThink(gm, gm.pool, hasMon, monPos, dt); return; }
            stun -= dt; goalT -= dt;
            Vector3 want = Vector3.zero;
            if (Alive && stun <= 0)
            {
                Vector3 pos = transform.position;
                if (goalT <= 0 || GG.Flat(pos, goal) < 1.2f)
                {
                    goal = Random.value < 0.45f ? gm.canyon.GardenPoint() : gm.canyon.RandomOpen();
                    goalT = 4f + Random.value * 5f;
                }
                want = goal - pos; want.y = 0;
                if (want.sqrMagnitude > 1e-4f) want.Normalize();
                float speed = 3.6f;
                if (hasMon)
                {
                    Vector3 away = pos - monPos; away.y = 0;
                    float d = away.magnitude;
                    if (d < 12f && d > 0.01f) { want += away / d * 3f * (12f - d) / 12f; speed = 5.6f; }
                }
                float W = gm.canyon.W - 5f;
                if (Mathf.Abs(pos.x) > W) want.x -= Mathf.Sign(pos.x) * (Mathf.Abs(pos.x) - W);
                if (Mathf.Abs(pos.z) > W) want.z -= Mathf.Sign(pos.z) * (Mathf.Abs(pos.z) - W);
                want.y = 0;
                if (want.sqrMagnitude > 1e-4f) want.Normalize();
                if (speed < 5f && gm.canyon.InGarden(pos) && gm.canyon.InGarden(goal)) speed = 1.4f;
                speed *= GG.LegSpeed(lost);
                if (cc.isGrounded)
                {
                    float k = Mathf.Min(1f, dt * 7f);
                    vel.x += (want.x * speed - vel.x) * k;
                    vel.z += (want.z * speed - vel.z) * k;
                    if (stuck > 0.35f) { vel.y = GG.LegsLeft(lost) > 0 ? 5.6f : 3f; stuck = 0; }
                }
            }
            else if (cc.isGrounded) { float f = Mathf.Exp(-(Alive ? 5f : 9f) * dt); vel.x *= f; vel.z *= f; }

            vel.y -= 9.8f * dt;
            Vector3 before = transform.position;
            var flags = cc.Move(vel * dt);
            if ((flags & CollisionFlags.Below) != 0 && vel.y < 0) vel.y = -1f;
            Vector3 moved = transform.position - before; moved.y = 0;
            if (Alive && (flags & CollisionFlags.Sides) != 0 && moved.magnitude < new Vector2(vel.x, vel.z).magnitude * dt * 0.3f) stuck += dt; else stuck = Mathf.Max(0, stuck - dt);

            bool idol = hasMon && gm.MonsterKindNow == MonsterKind.HollowIdol && Alive;
            if (idol)
            {
                if (blinkT > 0) { blinkT -= dt; if (blinkT <= 0) dry = 0; }
                else { dry += dt; if (dryMax <= 0) dryMax = 5.5f + Random.value * 4f; if (dry >= dryMax) { blinkT = 2f; dryMax = 0; } }
                if (GG.Flat(monPos, transform.position) < 16f)
                {
                    stareT -= dt;
                    if (stareT > 0) Staring = true;
                    else if (stareT < -2.5f) { stareT = 2f + Random.value * 4f; Staring = true; }
                    else Staring = false;
                }
                else Staring = false;
            }
            else { Staring = false; blinkT = 0; }

            Vector3 hv = new Vector3(vel.x, 0, vel.z);
            if (Alive && Staring)
            {
                Vector3 to = monPos - transform.position; to.y = 0;
                if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), Mathf.Min(1f, dt * 8f));
            }
            else if (Alive && hv.sqrMagnitude > 0.2f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(hv), Mathf.Min(1f, dt * 10f));
            if (transform.position.y < -10f) { cc.enabled = false; transform.position = gm.canyon.RandomOpen(); cc.enabled = true; vel = Vector3.zero; }
            Finish(hv.magnitude, !cc.isGrounded, hasMon, monPos, dt);
        }

        // Don't Splash: hop float to float towards the far end. Freeze when the octopus is close (it hunts by sound),
        // bolt if it's right on top of you, and leap away when its arms rise for a swing.
        void PoolThink(GameManager gm, PoolRoom pool, bool hasMon, Vector3 monPos, float dt)
        {
            stun -= dt;
            Vector3 p = transform.position; bool wet = PoolRoom.IsWet(p), done = PoolRoom.Done(p), grounded = cc.isGrounded;
            float dm = hasMon ? GG.Flat(monPos, p) : 99;
            if (!wet && grounded && dm < 7.5f && dm > 3.6f && frozeT > -6) { frozeT = Mathf.Max(frozeT, 0) + dt; if (frozeT > 10) frozeT = -1; }
            else if (frozeT > 0 || dm > 10) frozeT = dm > 10 ? 0 : dm <= 3.6f ? -7 : Mathf.Min(frozeT, 0) - dt;
            bool targeted = gm.octo && ReferenceEquals(gm.octo.SwingV, this);
            if (targeted && grounded && !wet && !dodged && dodgeRoll < 0.7f)
            {
                dodged = true; frozeT = -7;
                Vector3 d = hop != null || hopFinish ? new Vector3(hopAt.x - p.x, 0, hopAt.z - p.z).normalized : Vector3.back;
                vel = d * 4.2f + Vector3.up * 5.6f;
            }
            if (!targeted) { dodged = false; dodgeRoll = Random.value; }
            bool frozen = frozeT > 0;
            if (frozen) { float f = Mathf.Exp(-12 * dt); vel.x *= f; vel.z *= f; }
            if (Alive && !done && !frozen && stun <= 0)
            {
                if ((hop == null && !hopFinish) || (hopT -= dt) <= 0 || (hop != null && hop.st >= 2) || (hopAt.z > p.z + 0.3f && !wet))
                {
                    PoolRoom.Float best = null; float bs = 1e9f;
                    foreach (var f in pool.floats)
                    {
                        float dz = p.z - f.z; if (dz < 0.6f || f.st >= 2) continue;
                        float sc = dz * 0.4f + Mathf.Abs(f.x - p.x) * 0.9f + Random.value * 1.2f + (dz > 5.2f ? (dz - 5.2f) * 20 : 0);
                        if (sc < bs) { bs = sc; best = f; }
                    }
                    hop = best; hopFinish = best == null && p.z < PoolRoom.Z1 + 6;
                    if (best != null) { hopAt = new Vector3(best.x, best.top, best.z); hopSize = new Vector2(best.sx, best.sz); }
                    else if (hopFinish) { hopAt = new Vector3(Mathf.Clamp(p.x, -3, 3), PoolRoom.Top, PoolRoom.Z1 - 3); hopSize = new Vector2(4, 4); }
                    hopT = 2.5f; aim = (Random.value - 0.5f) * 0.7f;
                }
                if (hop != null || hopFinish)
                {
                    if (hop != null) hopAt = new Vector3(hop.x, hop.top, hop.z);
                    Vector3 to = new Vector3(hopAt.x + aim - p.x, 0, hopAt.z - p.z); float L = Mathf.Max(to.magnitude, 1e-3f); Vector3 dir = to / L;
                    bool on = Mathf.Abs(p.x - hopAt.x) < hopSize.x / 2 && Mathf.Abs(p.z - hopAt.z) < hopSize.y / 2;
                    float sp = (wet ? 1.6f : on ? 2.2f : 3.9f) * GG.LegSpeed(lost);
                    if (grounded || wet) { float k = Mathf.Min(1f, dt * 7f); vel.x += (dir.x * sp - vel.x) * k; vel.z += (dir.z * sp - vel.z) * k; }
                    bool edge = grounded && !wet && !pool.SupportAt(p.x + dir.x * 0.45f, p.z + dir.z * 0.45f);
                    if ((grounded || wet) && !on && (wet ? L < 1.6f : (edge || L < 2f)))
                    {
                        vel.y = wet ? 4.6f : 5.6f; hopT = Mathf.Max(hopT, 1.5f);
                        if (!wet) { float hv = Mathf.Min(4.6f, L / 1.1f * (0.9f + Random.value * 0.22f)); vel.x = dir.x * hv; vel.z = dir.z * hv; }
                    }
                    if (on && !hopFinish) hop = null;
                }
            }
            else if (grounded) { float f = Mathf.Exp(-6 * dt); vel.x *= f; vel.z *= f; }
            vel.y -= 9.8f * dt;
            var flags = cc.Move(vel * dt);
            if ((flags & CollisionFlags.Below) != 0 && vel.y < 0) vel.y = -1f;
            PoolRoom.Swim(transform, cc, ref vel, dt);
            Vector3 hvv = new Vector3(vel.x, 0, vel.z);
            if (Alive && hvv.sqrMagnitude > 0.2f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(hvv), Mathf.Min(1f, dt * 10f));
            if (transform.position.y < -6f) { cc.enabled = false; transform.position = pool.StartPoint(); cc.enabled = true; vel = Vector3.zero; }
            Finish(hvv.magnitude, !cc.isGrounded && !PoolRoom.IsWet(transform.position), hasMon, monPos, dt);
        }

        // blinking, looking around (and at the monster), animation and the name tag
        void Finish(float speed, bool air, bool hasMon, Vector3 monPos, float dt)
        {
            if (shut != Blinking) { shut = Blinking; body.SetBlink(shut); }
            float wantYaw = 0, wantPitch = 0;
            if (hasMon && Alive && GG.Flat(monPos, transform.position) < 15f)
            {
                var to = transform.InverseTransformDirection(monPos + Vector3.up * 1.8f - (transform.position + Vector3.up));
                wantYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg; wantPitch = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg * 0.7f;
            }
            else if ((glanceT -= dt) <= 0) { glanceT = 1.5f + Random.value * 3f; glance = Random.Range(-45f, 45f); wantYaw = glance; }
            else wantYaw = glance;
            body.headYaw = Mathf.LerpAngle(body.headYaw, wantYaw, 1 - Mathf.Exp(-5 * dt));
            body.headPitch = Mathf.Lerp(body.headPitch, wantPitch, 1 - Mathf.Exp(-5 * dt));
            body.Animate(speed, air, Alive, dt);
            if (!Alive && nameTag) nameTag.gameObject.SetActive(false);
            if (nameTag && nameTag.gameObject.activeSelf && Camera.main)
                nameTag.transform.rotation = Quaternion.LookRotation(nameTag.transform.position - Camera.main.transform.position);
        }
    }
}

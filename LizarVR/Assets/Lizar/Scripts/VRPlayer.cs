using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Lizar
{
    // You, in VR.
    // As a LIZARD you move like Gorilla Tag: no stick, push off the ground, rocks and walls with your hands and fling yourself.
    //   Right trigger shoots goo, left trigger dashes, X throws a cat, Y blinks (Hollow Idol rounds), grip curls your claws.
    // As the MONSTER you are big: left stick walks (click to sprint), A jumps, grab lizards with either trigger or just
    //   swipe a hand at them, B swings your tail (Canyon Raptor and Fish Golem). The Hollow Idol can't move while watched.
    // Right stick snap-turns. The left menu button opens the menu (host, join, mute).
    // Without a headset (editor Play mode): WASD, hold right mouse to look, Space, left click, Q, G, B, Tab for the menu.
    [RequireComponent(typeof(CharacterController))]
    public class VRPlayer : MonoBehaviour, IVictim
    {
        public const float LizardEye = 1.05f;
        public static bool StickForLizards = false;
        // in VR the Rustgrip, the Merrymaker and the Hollow Idol climb and fling themselves with their arms like lizards do;
        // the Canyon Raptor and the Fish Golem walk with the thumbstick
        public bool GorillaKiller => IsMonster && (Kind == MonsterKind.Rustgrip || Kind == MonsterKind.Merrymaker || Kind == MonsterKind.HollowIdol);
        bool UseGorilla => XRIn.Active && (IsMonster ? GorillaKiller : !StickForLizards);
        public float snapAngle = 30f;

        CharacterController cc;
        Transform offset, head, handL, handR, visL, visR;
        Camera cam;
        TextMesh wrist, banner;
        Renderer flash;
        Color flashCol; float flashA, flashFade;
        Vector3 vel, lastFeet;
        float bannerT, headH = 1.6f, dashCD, dashT, turnLatch, deskYaw, deskPitch, statusT, stun, ripCD, tailCD, speedNow;
        bool prevJump, prevFire, prevDash, prevCat, prevBlink, prevAtkL, prevAtkR, prevTail, prevMenu, grounded;
        Part lost;
        readonly GorillaMove gorilla = new GorillaMove();
        Vector3 lastLocalL, lastLocalR; float swipeCDL, swipeCDR;

        public bool IsMonster { get; private set; }
        public MonsterKind Kind { get; private set; }
        public int ammo, cats;
        GameObject gun, heldCat; Transform gunTank; Props.Talon talonL, talonR; Props.Saw fpSaw; Props.Crane fpCrane;
        Props.Spirit spirit; float spiritT; Vector3 spiritDir;
        float dry, blinkT; const float BLINK_DRY = 6.5f, BLINK_LEN = 2f;
        public bool Blinking => blinkT > 0;
        public bool Stunned => stun > 0;

        public string Name => GameManager.I ? GameManager.I.PlayerName : "You";
        public Vector3 Position => transform.position + Vector3.up * 0.5f;
        public bool Alive => (lost & Part.Head) == 0;
        public Part Lost => lost;
        public Transform Head => head;
        public Transform Rig => offset;
        public Camera Cam => cam;
        public Vector3? HeldAt;     // set while the octopus has hold of you
        bool Octo => IsMonster && Kind == MonsterKind.Octopus;
        float octoBurstT, octoBurstCD; bool octoJumpLatch; Vector3 padL, padR;
        // fingertips, for poking menu buttons
        public Vector3 TipL => visL.position + visL.forward * 0.09f * offset.localScale.x / (LizardEye / 1.6f);
        public Vector3 TipR => visR.position + visR.forward * 0.09f * offset.localScale.x / (LizardEye / 1.6f);
        public float EyeHeight => !IsMonster ? LizardEye : Kind == MonsterKind.CanyonRaptor ? 2.4f : Kind == MonsterKind.FishGolem ? 2.4f : Kind == MonsterKind.Rustgrip ? 2.1f : Kind == MonsterKind.HollowIdol ? 1.9f : Kind == MonsterKind.Octopus ? 1.7f : 1.85f;

        public static VRPlayer Spawn(Vector3 at)
        {
            var g = new GameObject("Player");
            g.transform.position = at;
            var cc = g.AddComponent<CharacterController>();
            cc.radius = 0.28f; cc.height = 1.1f; cc.center = new Vector3(0, 0.56f, 0); cc.stepOffset = 0.35f; cc.slopeLimit = 50; cc.skinWidth = 0.03f;
            return g.AddComponent<VRPlayer>();
        }

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            offset = new GameObject("TrackingSpace").transform; offset.SetParent(transform, false);
            head = new GameObject("Head").transform; head.SetParent(offset, false); head.localPosition = new Vector3(0, 1.6f, 0);
            cam = head.gameObject.AddComponent<Camera>();
            cam.tag = "MainCamera"; cam.nearClipPlane = 0.02f; cam.farClipPlane = 320f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = GG.Hex(0xffcf9e);
            head.gameObject.AddComponent<AudioListener>();
            Quality.PostFX(cam);
            handL = new GameObject("HandL").transform; handL.SetParent(offset, false);
            handR = new GameObject("HandR").transform; handR.SetParent(offset, false);
            visL = new GameObject("VisL").transform; visL.SetParent(offset, false);
            visR = new GameObject("VisR").transform; visR.SetParent(offset, false);
            wrist = GG.Text(visL, new Vector3(0, 0.09f, -0.03f), 0.0025f, GG.Hex(0xfff3d6)); wrist.gameObject.layer = PoolRoom.UiLayer;   // still readable for a blind octopus
            banner = GG.Text(null, Vector3.zero, 0.012f, GG.Hex(0xf2c891)); banner.gameObject.name = "Banner";
            var fq = GG.Prim(PrimitiveType.Quad, head, new Vector3(0, 0, 0.06f), new Vector3(0.4f, 0.4f, 1), GG.Fx(Color.clear, false));
            flash = fq.GetComponent<Renderer>(); flash.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            spirit = Props.Guardian(null, GG.Hex(0xff7a2f)); spirit.root.gameObject.SetActive(false);
            BuildHands();
            Application.onBeforeRender += OnBeforeRender;
        }

        void OnDestroy()
        {
            Application.onBeforeRender -= OnBeforeRender;
            if (banner) Destroy(banner.gameObject);
            if (spirit != null && spirit.root) Destroy(spirit.root.gameObject);
            foreach (var t in armUp) if (t) Destroy(t.gameObject); foreach (var t in armLo) if (t) Destroy(t.gameObject);
            foreach (var t in armEl) if (t) Destroy(t.gameObject); foreach (var t in armWr) if (t) Destroy(t.gameObject);
        }

        // ---------- hands for the current role ----------
        void Clear(Transform t) { for (int i = t.childCount - 1; i >= 0; i--) { var c = t.GetChild(i); if (wrist && c == wrist.transform) continue; Destroy(c.gameObject); } }
        void BuildHands()
        {
            Clear(visL); Clear(visR); gun = heldCat = null; talonL = talonR = null; fpSaw = null; fpCrane = null;
            if (!IsMonster)
            {
                var skin = ArmMat(); var claw = GG.Lit(0x2a1c14, 0.65f);
                var gl = new GameObject("Claws").transform; gl.SetParent(visL, false); talonL = Props.PlayerHand(gl, -1, skin, claw);
                var gr = new GameObject("Claws").transform; gr.SetParent(visR, false); talonR = Props.PlayerHand(gr, 1, skin, claw);
                gun = Props.Blaster(visR, out gunTank).gameObject; gun.transform.localPosition = new Vector3(0, 0.03f, 0.02f); gun.SetActive(false);
                GG.Prim(PrimitiveType.Cylinder, gun.transform, new Vector3(0, 0.02f, 2.25f), new Vector3(0.006f, 2f, 0.006f), GG.Fx(new Color(1f, 0.55f, 0.2f, 0.35f)), false, new Vector3(90, 0, 0));
                heldCat = Props.Cat(visL).gameObject; heldCat.transform.localPosition = new Vector3(0, 0.06f, 0); heldCat.transform.localScale = Vector3.one * 0.8f; heldCat.SetActive(false);
                return;
            }
            if (Kind == MonsterKind.Octopus) return;   // the octopus is all arms under the water and can't see them anyway
            int col = Kind == MonsterKind.Rustgrip ? 0x56604c : Kind == MonsterKind.FishGolem ? 0x6f8a96 : Kind == MonsterKind.HollowIdol ? 0xb8ab96 : Kind == MonsterKind.Merrymaker ? 0xcfc0ad : 0x2fa7b8;
            int clawCol = Kind == MonsterKind.Rustgrip ? 0x9a8f84 : Kind == MonsterKind.FishGolem ? 0x3a3a40 : Kind == MonsterKind.HollowIdol ? 0x6e6455 : 0xf3ead2;
            var m = ArmMat(); var cm = GG.Lit(clawCol, 0.5f);
            if (Kind == MonsterKind.Merrymaker)
            {
                var hl = new GameObject("Hand").transform; hl.SetParent(visL, false); hl.localRotation = WX.Q(-1.4f, 0, 0); Props.HumanHand(hl, -1, 0.6f, m);
                var hr = new GameObject("Hand").transform; hr.SetParent(visR, false); hr.localRotation = WX.Q(-1.4f, 0, 0); Props.HumanHand(hr, 1, 1.05f, m);
                var sh = new GameObject("SawHold").transform; sh.SetParent(visR, false); sh.localPosition = new Vector3(0, 0.03f, -0.26f) * 1.2f; sh.localScale = Vector3.one * 1.2f;
                fpSaw = Props.Chainsaw(sh);
                return;
            }
            var a = new GameObject("Claws").transform; a.SetParent(visL, false); a.localScale = Vector3.one * 1.7f; talonL = Props.PlayerHand(a, -1, m, cm);
            var b = new GameObject("Claws").transform; b.SetParent(visR, false); b.localScale = Vector3.one * 1.7f; talonR = Props.PlayerHand(b, 1, m, cm);
            if (Kind == MonsterKind.Rustgrip) { var c = new GameObject("Grabber").transform; c.SetParent(visL, false); c.localScale = Vector3.one * 1.5f; c.localPosition = new Vector3(0, -0.01f, 0.06f); fpCrane = Props.CraneHook(c, GG.Lit(0x9aa0a6, 0.6f), GG.Lit(0x8a5a3a, 0.4f)); talonL.root.gameObject.SetActive(false); }
            if (Kind == MonsterKind.FishGolem) { var c = new GameObject("Cleaver").transform; c.SetParent(visR, false); c.localPosition = new Vector3(0.02f, 0, 0.02f); c.localRotation = WX.Q(-1.4f, 0, 0.2f); c.localScale = Vector3.one * 1.3f; Props.Cleaver(c); }
        }

        // hands and arms share one material in your lizard's colour (or the monster's)
        Material armM;
        Material ArmMat()
        {
            int col = !IsMonster ? (GameManager.I ? GameManager.I.PlayerColor : 0x7fd3ff) : Kind == MonsterKind.Rustgrip ? 0x56604c : Kind == MonsterKind.FishGolem ? 0x6f8a96 : Kind == MonsterKind.HollowIdol ? 0xb8ab96 : Kind == MonsterKind.Merrymaker ? 0xcfc0ad : 0x2fa7b8;
            var c = GG.Hex(col); if (!IsMonster) c = new Color(c.r * 0.88f, c.g * 0.88f, c.b * 0.88f);
            if (armM == null) { armM = new Material(GG.Lit(c, 0.18f)); WX.Bump(armM, WX.LimbScales, 0.6f); }
            GG.SetColor(armM, c);
            return armM;
        }

        // first-person arms: upper arm and forearm from your shoulder to the back of each hand
        readonly Transform[] armUp = new Transform[2], armLo = new Transform[2], armEl = new Transform[2], armWr = new Transform[2];
        void BuildArms()
        {
            var cyl = WX.Cyl(1, 1, 1, 16); var ball = WX.SG;
            for (int i = 0; i < 2; i++)
            {
                armUp[i] = WX.Part(cyl, ArmMat(), null, Vector3.zero); armLo[i] = WX.Part(cyl, ArmMat(), null, Vector3.zero);
                armEl[i] = WX.Part(ball, ArmMat(), null, Vector3.zero); armWr[i] = WX.Part(ball, ArmMat(), null, Vector3.zero);
            }
        }
        static void Seg(Transform m, Vector3 a, Vector3 b, float r)
        {
            m.position = (a + b) / 2; m.rotation = Quaternion.FromToRotation(Vector3.up, (b - a).normalized); m.localScale = new Vector3(r, Mathf.Max(0.001f, Vector3.Distance(a, b)), r);
        }
        void PlaceArms()
        {
            if (armUp[0] == null) BuildArms();
            float sc = offset.localScale.x / (LizardEye / 1.6f);
            Vector3 fwd = head.forward; fwd.y = 0; fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : transform.forward; Vector3 right = Vector3.Cross(Vector3.up, fwd);
            for (int i = 0; i < 2; i++)
            {
                var vis = i == 0 ? visL : visR; float side = i == 0 ? -1 : 1;
                bool on = vis.gameObject.activeSelf && Alive && fpSaw == null && !Octo;
                armUp[i].gameObject.SetActive(on); armLo[i].gameObject.SetActive(on); armEl[i].gameObject.SetActive(on); armWr[i].gameObject.SetActive(on);
                if (!on) continue;
                Vector3 S = head.position + right * side * 0.19f * sc - Vector3.up * 0.3f * sc - fwd * 0.06f * sc;
                Vector3 W = vis.position - vis.forward * 0.05f * sc;
                float D = Vector3.Distance(S, W), L = Mathf.Max(D * 0.56f, 0.2f * sc); Vector3 d = (W - S).normalized;
                Vector3 pole = Vector3.down + right * side * 0.6f; Vector3 bend = (pole - d * Vector3.Dot(pole, d)).normalized;
                Vector3 E = S + d * (D / 2) + bend * L * Mathf.Sqrt(Mathf.Max(0, 1 - (D / (2 * L)) * (D / (2 * L))));
                float r = 0.05f * sc;
                Seg(armUp[i], S, E, r); Seg(armLo[i], E, W, r * 0.85f);
                armEl[i].position = E; armEl[i].localScale = Vector3.one * r; armWr[i].position = W; armWr[i].localScale = Vector3.one * r * 0.85f;
            }
        }

        public void SetRole(bool monster, MonsterKind kind)
        {
            if (monster == IsMonster && kind == Kind && (talonL != null || fpSaw != null)) return;
            IsMonster = monster; Kind = kind; if (handL && handR) gorilla.Reset(handL.position, handR.position);
            cc.radius = monster ? 0.45f : 0.28f; cc.height = monster ? EyeHeight + 0.25f : 1.1f; cc.center = new Vector3(0, cc.height / 2, 0);
            ammo = 0; cats = 0;
            BuildHands();
        }

        // ---------- damage ----------
        public void Rip(Part p, string how)
        {
            if (IsMonster || !Alive || (lost & p) != 0) return;
            lost |= p;
            Gore.Spray(transform.position + Vector3.up * 0.7f, Random.onUnitSphere, 30);
            Flash(GG.Hex(0x96000a), 0.85f, 1.2f);
            XRIn.Haptic(true, 1f, 0.2f); XRIn.Haptic(false, 1f, 0.2f);
            if (p == Part.Head) Banner(how != null && how.Contains("half") ? "Cut in half! Spectating until the next round" : "Your head came off! Spectating until the next round", 4f);
            else Banner("The monster ripped off your " + GG.PartName(p) + "!", 2.5f);
            visL.gameObject.SetActive((lost & Part.ArmL) == 0);
            visR.gameObject.SetActive((lost & Part.ArmR) == 0);
        }

        public void Knock(Vector3 dir, float power)
        {
            if (!Alive) return;
            dir.y = 0;
            if (IsMonster) { vel += dir.normalized * power * 0.6f + Vector3.up * power * 0.3f; stun = Mathf.Max(stun, 0.9f); Flash(GG.Hex(0xff7a2f), 0.5f, 0.45f); return; }
            vel += dir.normalized * power + Vector3.up * power * 0.4f; dashT = 0.45f;
            Flash(GG.Hex(0xff7a2f), 0.5f, 0.45f);
        }
        public void Stun(float t) { if (IsMonster) { stun = Mathf.Max(stun, t); Banner("Stunned by a cat! " + Mathf.RoundToInt(t) + " seconds", 2f); } }

        public void Shake(float t, Vector3 from)
        {
            if (Vector3.Distance(from, transform.position) > 9f) return;
            XRIn.Haptic(true, 0.8f, t); XRIn.Haptic(false, 0.8f, t);
        }

        public void Revive(Vector3 at)
        {
            lost = 0; ammo = 0; cats = 0; dry = 0; blinkT = 0; stun = 0; vel = Vector3.zero; HeldAt = null;
            visL.gameObject.SetActive(true); visR.gameObject.SetActive(true);
            cc.enabled = false; transform.position = at; cc.enabled = true;
            Vector3 toMid = -at; toMid.y = 0;
            if (toMid.sqrMagnitude > 0.1f)
            {
                float target = Quaternion.LookRotation(toMid).eulerAngles.y;
                float yaw = XRIn.Active ? target - head.localEulerAngles.y : target;
                deskYaw = 0;
                cc.enabled = false; transform.rotation = Quaternion.Euler(0, yaw, 0); cc.enabled = true;
            }
            Vector3 off = head.position - transform.position; off.y = 0; offset.position -= off;
            flashA = 0; lastFeet = transform.position;
            gorilla.Reset(handL.position, handR.position);
        }

        // pop-up messages are switched off; the watch on your left wrist still shows the timer and status
        public void Banner(string s, float t = 2.5f) { }
        void Flash(Color c, float a, float fade) { flashCol = c; flashA = a; flashFade = fade; }

        // ---------- input ----------
        struct In { public Vector2 move; public bool run, jump, fire, dash, cat, blink, atkL, atkR, tail, menu; public float turn, gripL, gripR; }

        In ReadInput()
        {
            var i = new In();
            if (XRIn.Active)
            {
                i.move = XRIn.Stick(true);
                i.run = XRIn.Button(true, UnityEngine.XR.CommonUsages.primary2DAxisClick) || i.move.magnitude > 0.95f;
                i.turn = XRIn.Stick(false).x;
                i.jump = XRIn.Button(false, UnityEngine.XR.CommonUsages.primaryButton);
                i.tail = XRIn.Button(false, UnityEngine.XR.CommonUsages.secondaryButton);
                i.atkR = i.fire = XRIn.Trigger(false) > 0.6f;
                i.atkL = i.dash = XRIn.Trigger(true) > 0.6f;
                i.cat = XRIn.Button(true, UnityEngine.XR.CommonUsages.primaryButton);
                i.blink = XRIn.Button(true, UnityEngine.XR.CommonUsages.secondaryButton);
                i.menu = XRIn.Button(true, UnityEngine.XR.CommonUsages.menuButton);
                i.gripL = Mathf.Max(XRIn.Grip(true), XRIn.Trigger(true) * 0.6f); i.gripR = Mathf.Max(XRIn.Grip(false), XRIn.Trigger(false) * 0.6f);
                return i;
            }
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current; var m = Mouse.current;
            if (k != null)
            {
                i.move = new Vector2((k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0), (k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0));
                i.run = k.leftShiftKey.isPressed; i.jump = k.spaceKey.isPressed; i.atkL = i.dash = k.qKey.isPressed; i.cat = k.gKey.isPressed; i.blink = k.bKey.isPressed;
                i.tail = k.eKey.isPressed; i.menu = k.tabKey.isPressed;
            }
            if (m != null)
            {
                i.atkR = i.fire = m.leftButton.isPressed;
                if (m.rightButton.isPressed) { var d = m.delta.ReadValue(); deskYaw += d.x * 0.15f; deskPitch = Mathf.Clamp(deskPitch - d.y * 0.15f, -70, 70); }
            }
#else
            i.move = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            i.run = Input.GetKey(KeyCode.LeftShift); i.jump = Input.GetKey(KeyCode.Space); i.atkL = i.dash = Input.GetKey(KeyCode.Q); i.cat = Input.GetKey(KeyCode.G); i.blink = Input.GetKey(KeyCode.B);
            i.tail = Input.GetKey(KeyCode.E); i.menu = Input.GetKey(KeyCode.Tab);
            i.atkR = i.fire = Input.GetMouseButton(0);
            if (Input.GetMouseButton(1)) { deskYaw += Input.GetAxis("Mouse X") * 3f; deskPitch = Mathf.Clamp(deskPitch - Input.GetAxis("Mouse Y") * 3f, -70, 70); }
#endif
            return i;
        }

        // ---------- tracking ----------
        void UpdatePoses()
        {
            if (XRIn.Active)
            {
                if (XRIn.HeadPose(out var hp, out var hr)) { head.localPosition = hp; head.localRotation = hr; }
                if (XRIn.HandPose(true, out var lp, out var lr)) { handL.localPosition = lp; handL.localRotation = lr; }
                if (XRIn.HandPose(false, out var rp, out var rr)) { handR.localPosition = rp; handR.localRotation = rr; }
            }
            else
            {
                head.localPosition = new Vector3(0, 1.6f, 0);
                head.localRotation = Quaternion.Euler(deskPitch, deskYaw, 0);
                handL.localPosition = head.localPosition + head.localRotation * new Vector3(-0.22f, -0.3f, 0.4f);
                handR.localPosition = head.localPosition + head.localRotation * new Vector3(0.22f, -0.3f, 0.4f);
                handL.localRotation = handR.localRotation = head.localRotation;
            }
            PlaceVisualHands();
        }
        void PlaceVisualHands()
        {
            bool stuck = UseGorilla;
            visL.position = stuck ? gorilla.HandL : handL.position; visL.rotation = handL.rotation;
            visR.position = stuck ? gorilla.HandR : handR.position; visR.rotation = handR.rotation;
        }
        void OnBeforeRender() { if (XRIn.Active) UpdatePoses(); }

        // ---------- per frame ----------
        void Update()
        {
            float dt = Time.deltaTime;
            XRIn.Refresh();
            var gm = GameManager.I;
            var inp = ReadInput();
            UpdatePoses();
            if (inp.menu && !prevMenu && Menu.I) Menu.I.Toggle();
            prevMenu = inp.menu;
            bool menuOpen = Menu.I && Menu.I.Open;

            // scale the tracking space so your real head height becomes lizard (or monster) eye height
            if (XRIn.Active) headH = Mathf.Lerp(headH, Mathf.Clamp(head.localPosition.y, 0.9f, 2.1f), dt * 0.5f);
            offset.localScale = Vector3.one * (EyeHeight / headH);

            // walking around your room moves your body too
            Vector3 delta = head.position - transform.position; delta.y = 0;
            if (delta.sqrMagnitude > 1e-6f) { Vector3 before = transform.position; if (cc.enabled) cc.Move(delta); else transform.position += delta; Vector3 moved = transform.position - before; moved.y = 0; offset.position -= moved; }

            stun -= dt; dashCD -= dt; dashT -= dt; ripCD -= dt; tailCD -= dt; swipeCDL -= dt; swipeCDR -= dt;
            bool frozen = !Alive || stun > 0 || (IsMonster && Kind == MonsterKind.HollowIdol && gm != null && gm.IsWatched(head.position, this));
            Vector3 fwd = head.forward; fwd.y = 0; fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : transform.forward;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);

            bool gorillaMode = UseGorilla && !Octo;
            bool held = HeldAt.HasValue;
            if (held)
            {
                // wrapped in the octopus's arms: you go where it lifts you
                cc.enabled = false; transform.position = HeldAt.Value - Vector3.up * 0.5f; cc.enabled = true; vel = Vector3.zero; grounded = false;
            }
            else if (Octo)
            {
                // the octopus swims with the stick, at the surface, inside the pool. Hearing anything makes it very fast.
                if (cc.enabled) cc.enabled = false;
                var pool = PoolRoom.I; bool busy = pool && pool.Busy;
                octoBurstT -= dt; octoBurstCD -= dt;
                Vector3 want = fwd * inp.move.y + right * inp.move.x; if (want.sqrMagnitude > 1) want.Normalize();
                bool heard = pool && pool.HeardT > 0;
                float speed = busy || frozen || menuOpen ? 0 : octoBurstT > 0 ? 16f : heard ? 14f : inp.run ? 9f : 6f, k = 1 - Mathf.Exp(-(heard ? 6f : 3.5f) * dt);
                vel.x += (want.x * speed - vel.x) * k; vel.z += (want.z * speed - vel.z) * k; vel.y = 0;
                var p = transform.position + vel * dt;
                p.x = Mathf.Clamp(p.x, -PoolRoom.Wd / 2 + 0.7f, PoolRoom.Wd / 2 - 0.7f); p.z = Mathf.Clamp(p.z, PoolRoom.Z1 + 0.8f, PoolRoom.Z0 - 0.8f); p.y = PoolRoom.OctoFeet;
                transform.position = p; grounded = true;
            }
            else if (gorillaMode)
            {
                // Gorilla Tag movement: hands push the body. Monsters have longer arms and fling harder.
                gorilla.maxArmLength = IsMonster ? (Kind == MonsterKind.HollowIdol ? 1.5f : 1.7f) : 1.1f;
                gorilla.maxJumpSpeed = IsMonster ? (Kind == MonsterKind.HollowIdol ? 10f : 8.5f) : 7.5f;
                gorilla.unstickDistance = IsMonster ? 1.3f : 0.9f;
                // a stunned monster, or the Idol while someone watches it, can't haul itself anywhere
                bool stuckStill = IsMonster && frozen;
                if (stuckStill) { gorilla.Reset(handL.position, handR.position); vel.x = 0; vel.z = 0; }
                if (Alive && !stuckStill && !menuOpen) gorilla.Step(cc, transform, head.position, handL.position, handR.position, (lost & Part.ArmL) == 0, (lost & Part.ArmR) == 0, ref vel, dt);
                if (!gorilla.Touching) vel.y -= 9.8f * dt;
                var flags = cc.Move(vel * dt);
                grounded = (flags & CollisionFlags.Below) != 0;
                if (grounded && vel.y < 0) vel.y = -0.5f;
                if (grounded && !gorilla.Touching) { float f = Mathf.Exp(-4f * dt); vel.x *= f; vel.z *= f; }
                if ((flags & CollisionFlags.Above) != 0 && vel.y > 0) vel.y = 0;
                PlaceVisualHands();
                if (gorilla.TouchL && !wasTouchL) XRIn.Haptic(true, 0.25f, 0.04f);
                if (gorilla.TouchR && !wasTouchR) XRIn.Haptic(false, 0.25f, 0.04f);
                wasTouchL = gorilla.TouchL; wasTouchR = gorilla.TouchR;
            }
            else
            {
                Vector3 want = fwd * inp.move.y + right * inp.move.x;
                if (want.sqrMagnitude > 1) want.Normalize();
                float speed = IsMonster ? MonsterSpeed(inp.run) : (inp.run ? 6.6f : 4.4f) * GG.LegSpeed(lost);
                if (frozen || menuOpen) want = Vector3.zero;
                float k = (frozen && IsMonster) ? 1 : 1 - Mathf.Exp(-(dashT > 0 ? 0.6f : grounded ? 12f : 2f) * dt);
                vel.x += (want.x * speed - vel.x) * k; vel.z += (want.z * speed - vel.z) * k;
                if (inp.jump && !prevJump && grounded && !frozen && !menuOpen)
                    vel.y = IsMonster ? (Kind == MonsterKind.HollowIdol ? 8.5f : 6.2f) : (GG.LegsLeft(lost) == 2 ? 5.4f : 3.5f);
                vel.y -= 9.8f * dt;
                var flags = cc.Move(vel * dt);
                grounded = (flags & CollisionFlags.Below) != 0;
                if (grounded && vel.y < 0) vel.y = -1f;
                if ((flags & CollisionFlags.Above) != 0 && vel.y > 0) vel.y = 0;
            }
            // Don't Splash: lizards float with their heads out, swim slowly and can climb or jump back out.
            // With Gorilla movement, paddling with your hands under the water pushes you along.
            if (!IsMonster && !held && Alive && gm != null && gm.PoolMode)
            {
                if (PoolRoom.Swim(transform, cc, ref vel, dt))
                {
                    grounded = true;
                    if (gorillaMode && dt > 0)
                    {
                        Vector3 push = Vector3.zero;
                        if (handL.position.y < 0 && (lost & Part.ArmL) == 0) push -= (handL.position - padL) / dt;
                        if (handR.position.y < 0 && (lost & Part.ArmR) == 0) push -= (handR.position - padR) / dt;
                        push.y = 0; push = Vector3.ClampMagnitude(push * 0.35f, 3f);
                        vel.x += push.x * dt * 6; vel.z += push.z * dt * 6;
                    }
                }
            }
            padL = handL.position; padR = handR.position;
            prevJump = inp.jump;
            Vector3 fv = (transform.position - lastFeet) / Mathf.Max(dt, 1e-4f); fv.y = 0; speedNow = Mathf.Lerp(speedNow, fv.magnitude, 0.3f); lastFeet = transform.position;

            // snap turn round your head
            if (XRIn.Active)
            {
                if (Mathf.Abs(inp.turn) > 0.7f && turnLatch <= 0)
                {
                    cc.enabled = false; transform.RotateAround(head.position, Vector3.up, Mathf.Sign(inp.turn) * snapAngle); cc.enabled = true;
                    turnLatch = 1; gorilla.Reset(handL.position, handR.position);
                }
                else if (Mathf.Abs(inp.turn) < 0.3f) turnLatch = 0;
            }

            if (!menuOpen && gm != null) { if (IsMonster) MonsterActions(inp, gm, frozen, dt); else LizardActions(inp, gm, fwd, dt); }
            prevFire = inp.fire; prevDash = inp.dash; prevCat = inp.cat; prevBlink = inp.blink; prevAtkL = inp.atkL; prevAtkR = inp.atkR; prevTail = inp.tail;

            if (talonL != null) Props.Pose(talonL, new[] { 0.3f + 0.75f * inp.gripL + 0.04f * Mathf.Sin(Time.time * 1.7f) });
            if (talonR != null) Props.Pose(talonR, new[] { 0.3f + 0.75f * inp.gripR + 0.04f * Mathf.Sin(Time.time * 1.7f + 1) });
            if (fpSaw != null) Props.SawChain(fpSaw, dt, ripCD > 0.3f ? 3.2f : 1f);
            if (fpCrane != null) Props.CraneOpen(fpCrane, 0.15f + 0.8f * (1 - inp.gripL));

            if (transform.position.y < -10f && gm) Revive(gm.PoolMode && gm.pool ? gm.pool.StartPoint() : gm.canyon.RandomOpen());
            Voice.Update3D(head);
            PlaceArms();
            UpdateUI(dt);
        }
        bool wasTouchL, wasTouchR;

        float MonsterSpeed(bool run) =>
            Kind == MonsterKind.HollowIdol ? (run ? 13f : 10f) : Kind == MonsterKind.FishGolem ? (run ? 6.1f : 4.1f) : Kind == MonsterKind.Merrymaker ? (run ? 7.6f : 5f) : Kind == MonsterKind.Rustgrip ? (run ? 6.6f : 4.4f) : (run ? 7.2f : 4.8f);

        void LizardActions(In inp, GameManager gm, Vector3 fwd, float dt)
        {
            if (!Alive) return;
            bool armR = (lost & Part.ArmR) == 0, armL = (lost & Part.ArmL) == 0;
            gun.SetActive(ammo > 0 && armR);
            if (gun.activeSelf && gunTank) gunTank.localScale = new Vector3(0.05f, 0.05f * Mathf.Max(0.15f, ammo / 8f), 0.07f);
            if (inp.fire && !prevFire && ammo > 0 && armR)
            {
                ammo--;
                Vector3 dir = XRIn.Active ? visR.forward : head.forward, at = visR.position + dir * 0.3f;
                GooShot.Fire(at, dir, NetHub.MyId); gm.EmitEvent(NetEvent.Shot, at, dir);
                XRIn.Haptic(false, 0.5f, 0.06f);
                if (ammo == 0) Banner("Out of goo", 1.5f);
            }
            heldCat.SetActive(cats > 0 && armL);
            if (inp.cat && !prevCat && cats > 0 && armL)
            {
                cats--;
                Vector3 cd = XRIn.Active ? visL.forward : head.forward; cd.y += 0.15f; cd.Normalize();
                CatShot.Throw(visL.position + cd * 0.3f, cd, NetHub.MyId); gm.EmitEvent(NetEvent.Cat, visL.position + cd * 0.3f, cd);
                XRIn.Haptic(true, 0.5f, 0.08f);
            }
            if (inp.dash && !prevDash && dashCD <= 0)
            {
                dashCD = 4f; dashT = 0.45f;
                float sp = (lost & Part.Tail) != 0 ? 7f : 8.5f;
                vel.x = fwd.x * sp; vel.z = fwd.z * sp; vel.y = Mathf.Max(vel.y, 3.2f);
                XRIn.Haptic(true, 0.7f, 0.15f); XRIn.Haptic(false, 0.7f, 0.15f);
                Sfx.Swish(transform.position);
                spiritT = 0.7f; spiritDir = fwd; spirit.root.gameObject.SetActive(true);
                gm.EmitEvent(NetEvent.Dash, Position, fwd);
                gm.DashHits(this, Position, fwd);
            }
            if (spiritT > 0)
            {
                spiritT -= dt;
                float kk = Mathf.Min(1, (0.7f - spiritT) / 0.12f);
                spirit.root.position = transform.position + Vector3.up * 0.65f + spiritDir * (0.9f * kk + 0.4f);
                spirit.root.rotation = Quaternion.LookRotation(spiritDir);
                for (int i = 0; i < 2; i++)
                {
                    float jab = Mathf.Sin(spiritT * 55 + i * Mathf.PI);
                    spirit.fists[i].localPosition = WX.U(new Vector3((i == 1 ? 1 : -1) * (0.12f + 0.08f * Random.value), 0.12f + 0.12f * Mathf.Sin(spiritT * 37 + i), -0.1f - 0.3f * Mathf.Max(0, jab)));
                }
                if (spiritT <= 0) spirit.root.gameObject.SetActive(false);
            }
            // blinking while the Hollow Idol is out
            bool idol = gm.MonsterPresent && gm.MonsterKindNow == MonsterKind.HollowIdol;
            if (!idol) { dry = 0; blinkT = 0; }
            else if (blinkT > 0) { blinkT -= dt; if (blinkT <= 0) dry = 0; }
            else { dry += dt; if (dry >= BLINK_DRY || (inp.blink && !prevBlink)) blinkT = BLINK_LEN; }
            // pick things up by touching them
            foreach (var p in gm.pickups)
                if (p && (p.TryTake(visR.position, 0.5f) || p.TryTake(visL.position, 0.5f) || p.TryTake(Position + Vector3.up * 0.1f, 0.9f)))
                {
                    if (p.cat) { cats = Mathf.Min(3, cats + 1); Banner("Cat grenade! X throws it", 2.5f); }
                    else { ammo = 8; Banner("Goo blaster! 8 shots. Right trigger fires", 2.5f); }
                    XRIn.Haptic(false, 0.6f, 0.1f);
                }
        }

        void MonsterActions(In inp, GameManager gm, bool frozen, float dt)
        {
            if (gun) gun.SetActive(false);
            if (frozen || gm.roundOver) { lastLocalL = handL.localPosition; lastLocalR = handR.localPosition; return; }
            if (Octo) { OctoActions(inp, gm, dt); return; }
            // grab with a trigger, or just swipe a hand fast at a lizard
            float sL = (handL.localPosition - lastLocalL).magnitude / Mathf.Max(dt, 1e-4f), sR = (handR.localPosition - lastLocalR).magnitude / Mathf.Max(dt, 1e-4f);
            lastLocalL = handL.localPosition; lastLocalR = handR.localPosition;
            bool swipeL = XRIn.Active && sL > 2.2f && swipeCDL <= 0, swipeR = XRIn.Active && sR > 2.2f && swipeCDR <= 0;
            if (ripCD <= 0 && ((inp.atkR && !prevAtkR) || swipeR)) { if (gm.MonsterStrike(this, visR.position, visR.forward)) { ripCD = Kind == MonsterKind.Merrymaker ? 0.7f : 0.55f; XRIn.Haptic(false, 0.9f, 0.12f); } swipeCDR = 0.3f; }
            if (ripCD <= 0 && ((inp.atkL && !prevAtkL) || swipeL)) { if (gm.MonsterStrike(this, visL.position, visL.forward)) { ripCD = 0.55f; XRIn.Haptic(true, 0.9f, 0.12f); } swipeCDL = 0.3f; }
            if (inp.tail && !prevTail && tailCD <= 0 && (Kind == MonsterKind.CanyonRaptor || Kind == MonsterKind.FishGolem))
            {
                tailCD = 6f; Vector3 d = head.forward; d.y = 0; d.Normalize();
                gm.MonsterTail(transform.position, d);
                XRIn.Haptic(true, 1f, 0.3f); XRIn.Haptic(false, 1f, 0.3f);
            }
        }

        // the octopus: swing an arm (trigger, or swipe a hand) to grab any lizard you reach, wet or dry;
        // B screeches (everything nearby echoes back for 5 seconds, 45 second cooldown); A is a jet burst
        void OctoActions(In inp, GameManager gm, float dt)
        {
            var pool = PoolRoom.I; if (pool == null) return;
            float sL = (handL.localPosition - lastLocalL).magnitude / Mathf.Max(dt, 1e-4f), sR = (handR.localPosition - lastLocalR).magnitude / Mathf.Max(dt, 1e-4f);
            lastLocalL = handL.localPosition; lastLocalR = handR.localPosition;
            bool swing = (inp.atkR && !prevAtkR) || (inp.atkL && !prevAtkL) || (XRIn.Active && (sL > 2.2f || sR > 2.2f));
            Vector3 f = head.forward; f.y = 0; f = f.sqrMagnitude > 1e-4f ? f.normalized : transform.forward;
            if (swing && ripCD <= 0 && !pool.Busy)
            {
                IVictim best = null; float bd = 3.2f; Vector3 me = transform.position;
                foreach (var v in gm.victims) { if (v == null || !v.Alive || pool.Held(v) || PoolRoom.Done(v.Position - Vector3.up * 0.5f)) continue; float d = GG.Flat(v.Position, me); if (d < bd) { bd = d; best = v; } }
                if (best != null) { ripCD = 1.8f; gm.OctoGrab(transform, best); XRIn.Haptic(true, 1f, 0.3f); XRIn.Haptic(false, 1f, 0.3f); }
                else { ripCD = 0.5f; pool.SplashFx(me + f * 1.6f, 0.7f); pool.Echo(me + f * 1.6f, 3.5f, PoolRoom.NSwing); XRIn.Haptic(false, 0.4f, 0.08f); }
            }
            if (inp.tail && !prevTail && pool.Screech()) { XRIn.Haptic(true, 0.8f, 0.5f); XRIn.Haptic(false, 0.8f, 0.5f); }
            if (inp.jump && !octoJumpLatch && octoBurstCD <= 0) { octoBurstCD = 5; octoBurstT = 0.6f; Sfx.Splash(transform.position, 0.5f); }
            octoJumpLatch = inp.jump;
        }

        // ---------- network snapshot ----------
        public void Fill(PlayerState s)
        {
            s.monster = IsMonster; s.kind = (byte)Kind; s.lost = (int)lost;
            s.feet = transform.position; s.yaw = head.eulerAngles.y; s.speed = speedNow; s.air = !grounded; s.blink = Blinking; s.talking = Voice.MyTalking;
            s.head = head.position; s.headRot = head.rotation;
            s.handL = visL.position; s.rotL = visL.rotation; s.handR = visR.position; s.rotR = visR.rotation;
            s.gun = gun && gun.activeSelf; s.cat = heldCat && heldCat.activeSelf;
        }

        void UpdateUI(float dt)
        {
            flashA = Mathf.Max(Alive ? 0f : 0.35f, flashA - dt / Mathf.Max(0.05f, flashFade));
            if (blinkT > 0) { float lid = Mathf.Min(1, Mathf.Min((BLINK_LEN - blinkT) / 0.15f, blinkT / 0.2f)); GG.SetColor(flash.sharedMaterial, new Color(0.02f, 0.01f, 0.01f, lid)); flash.enabled = true; }
            else
            {
                GG.SetColor(flash.sharedMaterial, new Color(Alive ? flashCol.r : 0.25f, Alive ? flashCol.g : 0f, Alive ? flashCol.b : 0.02f, flashA));
                flash.enabled = flashA > 0.01f;
            }
            bannerT -= dt;
            banner.gameObject.SetActive(bannerT > 0);
            if (bannerT > 0)
            {
                Vector3 f = head.forward; f.y = 0; f = f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward;
                Vector3 target = head.position + f * 1.6f * offset.localScale.x / 0.66f + Vector3.up * 0.15f;
                banner.transform.position = Vector3.Lerp(banner.transform.position, target, Vector3.Distance(banner.transform.position, target) > 3f ? 1f : 1 - Mathf.Exp(-4f * dt));
                banner.transform.rotation = Quaternion.LookRotation(banner.transform.position - head.position);
            }
            wrist.gameObject.SetActive((lost & Part.ArmL) == 0 || !Alive);
            wrist.transform.rotation = Quaternion.LookRotation(wrist.transform.position - head.position);
            if ((statusT -= dt) <= 0 && GameManager.I)
            {
                statusT = 0.25f;
                var gm = GameManager.I;
                string s = gm.TimeText() + "\n" + gm.StatusText();
                if (Alive && !IsMonster) s += "\n" + (ammo > 0 ? "Goo: " + ammo + "  " : "") + (cats > 0 ? "Cats: " + cats + "  " : "") + (dashCD > 0 ? "Dash in " + Mathf.CeilToInt(dashCD) + "s" : "Dash ready");
                if (Octo && PoolRoom.I) { var pool = PoolRoom.I; s += "\n" + (pool.screechT > 0 ? "SCREECHING! " : "") + "Screech " + (pool.screechCD > 0 ? "in " + Mathf.CeilToInt(pool.screechCD) + "s" : "ready (B)") + " · " + (octoBurstCD > 0 ? "Jet in " + Mathf.CeilToInt(octoBurstCD) + "s" : "Jet ready (A)"); }
                else if (IsMonster) s += "\n" + (stun > 0 ? "STUNNED " : "") + (Kind == MonsterKind.HollowIdol ? (gm.IsWatched(head.position, this) ? "SEEN: you are stone" : "Unseen: move!") : (tailCD > 0 && (Kind == MonsterKind.CanyonRaptor || Kind == MonsterKind.FishGolem) ? "Tail in " + Mathf.CeilToInt(tailCD) + "s" : "Swipe or grab them!"));
                if (Alive && !IsMonster && gm.MonsterPresent && gm.MonsterKindNow == MonsterKind.HollowIdol)
                    s += "\n" + (Blinking ? "Blinking!" : "Eyes " + Mathf.RoundToInt(Mathf.Clamp01(dry / BLINK_DRY) * 100) + "% dry (Y blinks)");
                if (NetHub.Online) s += "\nRoom " + NetHub.I.JoinCode + (Voice.Muted ? "  (muted)" : "");
                wrist.text = s;
            }
        }

        static string Wrap(string s, int width)
        {
            var words = s.Split(' ');
            var sb = new System.Text.StringBuilder();
            int line = 0;
            foreach (var w in words)
            {
                if (line + w.Length > width && line > 0) { sb.Append('\n'); line = 0; }
                else if (line > 0) { sb.Append(' '); line++; }
                sb.Append(w); line += w.Length;
            }
            return sb.ToString();
        }
    }
}

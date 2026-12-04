using System.Collections.Generic;
using UnityEngine;

namespace Lizar
{
    // A floating menu you poke with your claws: play solo, host a room, join with a code (on-screen keypad),
    // mute your mic. Opens at the start and with the left controller's menu button (Tab in the editor).
    public class Menu : MonoBehaviour
    {
        public static Menu I;
        public bool Open { get; private set; }

        class Btn { public Transform t; public TextMesh label; public Vector2 size; public System.Action act; public bool pad; public Material mat; public Color col; }
        readonly List<Btn> btns = new List<Btn>();
        Transform panel; TextMesh status, codeText;
        string code = "";
        bool keypad; float pressCD; bool wasInL, wasInR;
        string guiCode = "";

        void Awake() { I = this; }

        void Start() { Build(); SetOpen(true); }

        public void Toggle() => SetOpen(!Open);

        void SetOpen(bool o)
        {
            Open = o; keypad = false;
            if (panel) panel.gameObject.SetActive(o);
            if (o) Place();
            Refresh();
        }

        void Place()
        {
            var p = GameManager.I ? GameManager.I.player : null;
            if (p == null || panel == null) return;
            panel.SetParent(p.Rig, false);
            Vector3 f = p.Head.localRotation * Vector3.forward; f.y = 0; f = f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward;
            panel.localPosition = p.Head.localPosition + f * 0.5f - Vector3.up * 0.12f;
            panel.localRotation = Quaternion.LookRotation(f);
        }

        Btn Button(string text, float x, float y, float w, float h, int col, System.Action act, bool pad = false)
        {
            var b = new Btn { size = new Vector2(w, h), act = act, pad = pad, col = GG.Hex(col) };
            b.mat = GG.Fx(b.col, false);
            b.t = GG.Prim(PrimitiveType.Quad, panel, new Vector3(x, y, -0.005f), new Vector3(w, h, 1), b.mat).transform;
            b.label = GG.Text(panel, new Vector3(x, y, -0.008f), 0.0022f, GG.Hex(0x2b120b)); b.label.text = text;
            btns.Add(b);
            return b;
        }

        void Build()
        {
            panel = new GameObject("MenuPanel").transform;
            GG.Prim(PrimitiveType.Quad, panel, Vector3.zero, new Vector3(0.62f, 0.46f, 1), GG.Fx(new Color(0.17f, 0.07f, 0.04f, 0.9f)));
            var title = GG.Text(panel, new Vector3(0, 0.19f, -0.006f), 0.006f, GG.Hex(0xf2c891)); title.text = "LIZAR";
            status = GG.Text(panel, new Vector3(0, 0.1f, -0.006f), 0.0018f, GG.Hex(0xfff3d6));
            // main buttons
            Button("Play solo", -0.19f, -0.01f, 0.17f, 0.07f, 0xf2c891, () => { if (NetHub.Online) NetHub.I.Leave(); SetOpen(false); });
            Button("Host online", 0f, -0.01f, 0.17f, 0.07f, 0xff7a2f, () => NetHub.I.Host());
            Button("Join online", 0.19f, -0.01f, 0.17f, 0.07f, 0x7fd3ff, () => { keypad = true; code = ""; Refresh(); });
            Button("Mute mic", -0.1f, -0.11f, 0.17f, 0.07f, 0xb8f27a, () => { Voice.SetMuted(!Voice.Muted); Refresh(); });
            Button("Back to game", 0.1f, -0.11f, 0.17f, 0.07f, 0xf2c891, () => SetOpen(false));
            Button(ModeLabel(), 0f, -0.19f, 0.36f, 0.06f, 0x8fd8ff, () => { if (GameManager.I) GameManager.I.SetMode(GameManager.modeChoice == 1 ? 0 : 1); Refresh(); });
            // keypad for join codes
            codeText = GG.Text(panel, new Vector3(0, 0.12f, -0.006f), 0.0045f, GG.Hex(0xffd04a));
            const string keys = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
            for (int i = 0; i < keys.Length; i++)
            {
                char ch = keys[i]; int row = i / 9, colN = i % 9;
                Button(ch.ToString(), -0.256f + colN * 0.064f, 0.05f - row * 0.06f, 0.056f, 0.052f, 0xfff3d6, () => { if (code.Length < 8) code += ch; Refresh(); }, true);
            }
            Button("Delete", -0.19f, -0.2f, 0.15f, 0.055f, 0xf59aa6, () => { if (code.Length > 0) code = code.Substring(0, code.Length - 1); Refresh(); }, true);
            Button("Join", 0f, -0.2f, 0.15f, 0.055f, 0x7fd3ff, () => { NetHub.I.Join(code); keypad = false; Refresh(); }, true);
            Button("Back", 0.19f, -0.2f, 0.15f, 0.055f, 0xf2c891, () => { keypad = false; Refresh(); }, true);
            foreach (var r in panel.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            foreach (var t in panel.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = PoolRoom.UiLayer;
        }
        static string ModeLabel() => GameManager.modeChoice == 1 ? "Mode: Don't Splash" : "Mode: Monster hunt";

        void Refresh()
        {
            if (panel == null) return;
            foreach (var b in btns) { bool show = b.pad == keypad; b.t.gameObject.SetActive(show); b.label.gameObject.SetActive(show); }
            foreach (var b in btns) if (b.label.text.StartsWith("Mute") || b.label.text.StartsWith("Unmute")) b.label.text = Voice.Muted ? "Unmute mic" : "Mute mic";
            foreach (var b in btns) if (b.label.text == "Play solo" || b.label.text == "Leave room") b.label.text = NetHub.Online ? "Leave room" : "Play solo";
            foreach (var b in btns) if (b.label.text.StartsWith("Mode:")) b.label.text = ModeLabel();
            status.gameObject.SetActive(!keypad); codeText.gameObject.SetActive(keypad);
            codeText.text = "Code: " + (code.Length > 0 ? code : "_");
        }

        void Update()
        {
            if (!Open || panel == null) return;
            var p = GameManager.I ? GameManager.I.player : null;
            if (p == null) return;
            if (panel.parent != p.Rig || Time.timeSinceLevelLoad < 2f) Place();
            if (!keypad && Time.frameCount % 10 == 0)
                status.text = (NetHub.I ? NetHub.I.Status : "") + "\n" + Voice.Status + (NetHub.Online ? "\nRoom code: " + NetHub.I.JoinCode : "") + "\nLeft menu button opens this menu";
            pressCD -= Time.deltaTime;
            wasInL = Poke(p.TipL, wasInL, true); wasInR = Poke(p.TipR, wasInR, false);
        }

        // press a button when a fingertip pushes into it
        bool Poke(Vector3 tip, bool wasIn, bool left)
        {
            var lp = panel.InverseTransformPoint(tip);
            Btn hit = null;
            foreach (var b in btns)
            {
                if (!b.t.gameObject.activeSelf) continue;
                var c = b.t.localPosition;
                bool inside = Mathf.Abs(lp.x - c.x) < b.size.x / 2 && Mathf.Abs(lp.y - c.y) < b.size.y / 2 && lp.z > -0.04f && lp.z < 0.03f;
                GG.SetColor(b.mat, inside ? Color.Lerp(b.col, Color.white, 0.5f) : b.col);
                if (inside) hit = b;
            }
            bool isIn = hit != null;
            if (isIn && !wasIn && pressCD <= 0) { pressCD = 0.3f; Sfx.Chirp(tip); XRIn.Haptic(left, 0.4f, 0.05f); hit.act(); }
            return isIn;
        }

        // without a headset: a plain on-screen menu for testing in the editor
        void OnGUI()
        {
            if (!Open || XRIn.Active) return;
            GUILayout.BeginArea(new Rect(20, 20, 360, 380), GUI.skin.box);
            GUILayout.Label("LIZAR");
            GUILayout.Label(NetHub.I ? NetHub.I.Status : ""); GUILayout.Label(Voice.Status);
            if (GUILayout.Button(NetHub.Online ? "Leave room" : "Play solo")) { if (NetHub.Online) NetHub.I.Leave(); SetOpen(false); }
            if (GUILayout.Button("Host online")) NetHub.I.Host();
            GUILayout.BeginHorizontal(); guiCode = GUILayout.TextField(guiCode, 8, GUILayout.Width(150)); if (GUILayout.Button("Join")) NetHub.I.Join(guiCode); GUILayout.EndHorizontal();
            if (GUILayout.Button(Voice.Muted ? "Unmute mic" : "Mute mic")) Voice.SetMuted(!Voice.Muted);
            if (GUILayout.Button(ModeLabel()) && GameManager.I) GameManager.I.SetMode(GameManager.modeChoice == 1 ? 0 : 1);
            if (GUILayout.Button("Back to game (Tab)")) SetOpen(false);
            GUILayout.EndArea();
        }
    }
}

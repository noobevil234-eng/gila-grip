using UnityEngine;

namespace Lizar
{
    public enum MonsterChoice { RotateEachRound, CanyonRaptor, Rustgrip, FishGolem, HollowIdol, Merrymaker }

    // The only thing in the scene. It sets up lighting and quality and starts the game; everything else is built in code.
    public class Bootstrap : MonoBehaviour
    {
        [Tooltip("Lit material used as the base for every coloured surface (made by Lizar > Set Up Scene).")]
        public Material baseMaterial;
        [Tooltip("Unlit transparent material for blood, goo, sky and screen effects.")]
        public Material fxMaterial;
        [Tooltip("Unlit opaque material for the octopus's echo outlines in Don't Splash.")]
        public Material echoMaterial;
        [Tooltip("Start in the monster hunt or in Don't Splash (the octopus pool). Also switchable in the menu.")]
        public bool startInDontSplash = false;
        [Tooltip("Soft shadows, 4x MSAA, HDR bloom and tone mapping, sharper headset image, textured canyon, grass. Turn off if the Quest drops frames.")]
        public bool ultraQuality = true;
        [Tooltip("Blood, guts and flying parts.")]
        public bool gore = true;
        [Tooltip("Which monster hunts. Rotate goes through all five, one per round.")]
        public MonsterChoice monster = MonsterChoice.RotateEachRound;
        [Tooltip("Players take turns being the monster. Off: the AI monster always hunts.")]
        public bool playersCanBeMonster = true;
        [Tooltip("Lizards normally move Gorilla Tag style with their hands. Tick to also allow walking with the left stick.")]
        public bool stickWalkingForLizards = false;
        [Tooltip("Your name in online rooms (blank picks one).")]
        public string playerName = "";

        void Awake()
        {
            GG.baseMat = baseMaterial;
            GG.fxMat = fxMaterial;
            GG.echoMat = echoMaterial;
            GameManager.modeChoice = startInDontSplash ? 1 : 0;
            Gore.On = gore;
            Quality.Ultra = ultraQuality;
            GameManager.monsterChoice = monster == MonsterChoice.RotateEachRound ? -1 : (int)monster - 1;
            GameManager.playerCanBeMonster = playersCanBeMonster;
            GameManager.nameSetting = playerName;
            VRPlayer.StickForLizards = stickWalkingForLizards;
            try { GG.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { }
            if (GG.font == null) { try { GG.font = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { } }
            Application.targetFrameRate = 90;

            // warm canyon light, sky-coloured haze
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = GG.Hex(0xffe9cf) * 0.85f;
            RenderSettings.ambientEquatorColor = GG.Hex(0xe0a07a) * 0.7f;
            RenderSettings.ambientGroundColor = GG.Hex(0x8a4024) * 0.6f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = GG.Hex(0xf0c49c);
            RenderSettings.fogStartDistance = ultraQuality ? 60f : 45f;
            RenderSettings.fogEndDistance = ultraQuality ? 240f : 160f;
            RenderSettings.skybox = null;

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = GG.Hex(0xffdcb8);
            sun.intensity = ultraQuality ? 1.35f : 1.15f;
            sun.transform.rotation = Quaternion.Euler(42f, -60f, 0f);
            RenderSettings.sun = sun;
            Quality.Setup(sun);

            Sfx.Init();
            new GameObject("Gore").AddComponent<Gore>();
            new GameObject("GameManager").AddComponent<GameManager>();
        }
    }
}

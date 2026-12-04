using System.Collections.Generic;
using UnityEngine;
#if LIZAR_VOICE
using Unity.Services.Vivox;
#endif

namespace Lizar
{
    // Proximity voice chat (Unity Vivox): everyone in the same online room can hear each other, louder up close
    // and panned to where they stand. Mouths move while people talk. Mute from the menu panel.
    // Needs the Vivox package (Lizar > Install Multiplayer and Voice).
    public static class Voice
    {
        public static bool Muted;
        public static string Status = "Voice chat is off";
        static string channel;
        static readonly Dictionary<string, float> energy = new Dictionary<string, float>();   // Vivox player id -> loudness 0..1

        public static float Energy(string authId) => authId != null && energy.TryGetValue(authId, out var e) ? e : 0f;

#if !LIZAR_VOICE
        public static void JoinRoom(string code) { Status = NetHub.Available ? "Voice chat isn't installed (Lizar > Install Multiplayer and Voice)" : "Voice chat is off"; }
        public static void LeaveRoom() { }
        public static void SetMuted(bool m) { Muted = m; }
        public static void Update3D(Transform head) { }
        public static bool MyTalking => false;
#else
        static bool ready, joining;
        public static bool MyTalking { get; private set; }

        static async void Init()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone))
                UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Microphone);
#endif
            var mics = Microphone.devices;   // lets Unity add the microphone permission to the Quest build
            await VivoxService.Instance.InitializeAsync();
            if (!VivoxService.Instance.IsLoggedIn)
                await VivoxService.Instance.LoginAsync(new LoginOptions { DisplayName = GameManager.I ? GameManager.I.PlayerName : "Lizard" });
            VivoxService.Instance.ParticipantAddedToChannel += p =>
            {
                string id = p.PlayerId;
                p.ParticipantAudioEnergyChanged += () =>
                {
                    energy[id] = (float)p.AudioEnergy;
                    if (p.IsSelf) MyTalking = p.AudioEnergy > 0.25;
                };
            };
            VivoxService.Instance.ParticipantRemovedFromChannel += p => energy.Remove(p.PlayerId);
            ready = true;
        }

        public static async void JoinRoom(string code)
        {
            if (joining) return; joining = true;
            try
            {
#if LIZAR_NET
                if (!await NetHub.SignIn()) return;
#endif
                if (!ready) { Init(); float t = 0; while (!ready && t < 15) { await System.Threading.Tasks.Task.Delay(100); t += 0.1f; } }
                channel = "lizar-" + code;
                await VivoxService.Instance.JoinPositionalChannelAsync(channel, ChatCapability.AudioOnly, new Channel3DProperties(32, 2, 1.0f, AudioFadeModel.InverseByDistance));
                SetMuted(Muted);
                Status = Muted ? "Voice chat: muted" : "Voice chat: on";
            }
            catch (System.Exception e) { Status = "Voice chat failed: " + e.Message; channel = null; }
            finally { joining = false; }
        }

        public static async void LeaveRoom()
        {
            if (channel == null) return;
            var c = channel; channel = null; energy.Clear();
            try { await VivoxService.Instance.LeaveChannelAsync(c); } catch { }
            Status = "Voice chat is off";
        }

        public static void SetMuted(bool m)
        {
            Muted = m;
            if (!ready) return;
            if (m) VivoxService.Instance.MuteInputDevice(); else VivoxService.Instance.UnmuteInputDevice();
            if (channel != null) Status = m ? "Voice chat: muted" : "Voice chat: on";
        }

        static float posT;
        // tell Vivox where you are and which way you face, so voices come from the right place
        public static void Update3D(Transform head)
        {
            if (channel == null || !ready || head == null) return;
            if ((posT -= Time.deltaTime) > 0) return; posT = 0.1f;
            try { VivoxService.Instance.Set3DPosition(head.position, head.position, head.forward, head.up, channel); } catch { }
        }
#endif
    }
}

using System.Collections.Generic;
using System.IO;
using UnityEngine;
#if LIZAR_NET
using System.Linq;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
#endif

namespace Lizar
{
    // Online play: one player hosts and gets a 6-letter join code (Unity Relay, so it works across the internet
    // with no port forwarding), friends type the code to join. Up to 6 players.
    // Each player sends their own body, head, hands and events to the host; the host runs the round, the bots
    // and the AI monster and sends everyone's state back out.
    // Needs the Netcode for GameObjects and Multiplayer Services packages (Lizar > Install Multiplayer and Voice).
    public class NetHub : MonoBehaviour
    {
        public static NetHub I;
        public const int MaxPlayers = 6;
        public static bool Online => I != null && I.online;
        public static bool IsHost => !Online || I.isHost;
        public static ulong MyId => Online ? I.myId : 0;

        public string JoinCode = "", Status = "Playing offline";
        public string AuthId = "";
        public readonly Dictionary<ulong, PlayerState> players = new Dictionary<ulong, PlayerState>();  // everyone but me
        public GameState game; public int gameStamp;
        public bool busy;
        bool online, isHost; ulong myId;

        void Awake() { I = this; }

        public static bool Available =>
#if LIZAR_NET
            true;
#else
            false;
#endif

#if !LIZAR_NET
        public void Host() { Status = "Multiplayer isn't installed yet: in Unity, click Lizar > Install Multiplayer and Voice"; }
        public void Join(string code) { Host(); }
        public void Leave() { }
        public void Send(PlayerState me, GameState g) { }
#else
        NetworkManager nm; UnityTransport ut;

        public static async Task<bool> SignIn()
        {
            try
            {
                if (UnityServices.State != ServicesInitializationState.Initialized) await UnityServices.InitializeAsync();
                if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
                if (I) I.AuthId = AuthenticationService.Instance.PlayerId;
                return true;
            }
            catch (System.Exception e) { if (I) I.Status = "Couldn't reach Unity services: " + e.Message; return false; }
        }

        void MakeManager()
        {
            if (nm) return;
            var go = new GameObject("NetworkManager");
            DontDestroyOnLoad(go);
            ut = go.AddComponent<UnityTransport>();
            nm = go.AddComponent<NetworkManager>();
            nm.NetworkConfig = new NetworkConfig { NetworkTransport = ut, ConnectionApproval = false, EnableSceneManagement = false };
        }

        void Hook()
        {
            nm.CustomMessagingManager.RegisterNamedMessageHandler("lz-st", OnClientState);
            nm.CustomMessagingManager.RegisterNamedMessageHandler("lz-all", OnAll);
            nm.OnClientDisconnectCallback += id =>
            {
                if (isHost) players.Remove(id);
                else if (id == myId || id == NetworkManager.ServerClientId) { Status = "Disconnected from the host"; Stop(); }
            };
        }

        public async void Host()
        {
            if (busy) return; busy = true; Status = "Opening a room...";
            try
            {
                if (!await SignIn()) return;
                MakeManager();
                var alloc = await RelayService.Instance.CreateAllocationAsync(MaxPlayers - 1);
                JoinCode = await RelayService.Instance.GetJoinCodeAsync(alloc.AllocationId);
                var ep = alloc.ServerEndpoints.First(e => e.ConnectionType == "dtls");
                ut.SetHostRelayData(ep.Host, (ushort)ep.Port, alloc.AllocationIdBytes, alloc.Key, alloc.ConnectionData, true);
                if (!nm.StartHost()) { Status = "Couldn't start hosting"; return; }
                Hook();
                online = true; isHost = true; myId = nm.LocalClientId;
                Status = "Hosting. Friends join with code " + JoinCode;
                Voice.JoinRoom(JoinCode);
            }
            catch (System.Exception e) { Status = "Hosting failed: " + e.Message; }
            finally { busy = false; }
        }

        public async void Join(string code)
        {
            if (busy) return; busy = true; code = (code ?? "").Trim().ToUpperInvariant(); Status = "Joining " + code + "...";
            try
            {
                if (!await SignIn()) return;
                MakeManager();
                var j = await RelayService.Instance.JoinAllocationAsync(code);
                var ep = j.ServerEndpoints.First(e => e.ConnectionType == "dtls");
                ut.SetClientRelayData(ep.Host, (ushort)ep.Port, j.AllocationIdBytes, j.Key, j.ConnectionData, j.HostConnectionData, true);
                if (!nm.StartClient()) { Status = "Couldn't connect"; return; }
                Hook();
                float t = 0; while (!nm.IsConnectedClient && t < 12f) { await Task.Delay(100); t += 0.1f; }
                if (!nm.IsConnectedClient) { Status = "No room found with code " + code; Stop(); return; }
                online = true; isHost = false; myId = nm.LocalClientId; JoinCode = code;
                Status = "Joined room " + code;
                Voice.JoinRoom(code);
            }
            catch (System.Exception e) { Status = "Joining failed: " + e.Message; }
            finally { busy = false; }
        }

        public void Leave() { Status = "Playing offline"; Stop(); }

        void Stop()
        {
            online = false; isHost = false; players.Clear(); game = null; JoinCode = "";
            if (nm && nm.IsListening) nm.Shutdown();
            Voice.LeaveRoom();
        }

        // called by the game ~15 times a second
        public void Send(PlayerState me, GameState g)
        {
            if (!Online || nm == null || !nm.IsListening) return;
            me.id = myId; me.authId = AuthId;
            if (!isHost)
            {
                var data = Wire.Pack(w => Wire.Write(w, me));
                using var fw = new FastBufferWriter(data.Length + 8, Allocator.Temp);
                fw.WriteValueSafe(data);
                nm.CustomMessagingManager.SendNamedMessage("lz-st", NetworkManager.ServerClientId, fw, NetworkDelivery.UnreliableSequenced);
                return;
            }
            var all = Wire.Pack(w =>
            {
                w.Write((byte)(players.Count + 1));
                Wire.Write(w, me);
                foreach (var p in players.Values) Wire.Write(w, p);
                Wire.Write(w, g);
            });
            var ids = nm.ConnectedClientsIds.Where(c => c != NetworkManager.ServerClientId).ToList();
            if (ids.Count == 0) return;
            using var bw = new FastBufferWriter(all.Length + 8, Allocator.Temp, all.Length + 64);
            bw.WriteValueSafe(all);
            nm.CustomMessagingManager.SendNamedMessage("lz-all", ids, bw, NetworkDelivery.ReliableFragmentedSequenced);
        }

        void OnClientState(ulong sender, FastBufferReader r)
        {
            if (!isHost) return;
            r.ReadValueSafe(out byte[] data);
            try { using var br = new BinaryReader(new MemoryStream(data)); var p = Wire.ReadPlayer(br); p.id = sender; players[sender] = p; } catch { }
        }

        void OnAll(ulong sender, FastBufferReader r)
        {
            if (isHost) return;
            r.ReadValueSafe(out byte[] data);
            try
            {
                using var br = new BinaryReader(new MemoryStream(data));
                int n = br.ReadByte(); var seen = new HashSet<ulong>();
                for (int i = 0; i < n; i++) { var p = Wire.ReadPlayer(br); if (p.id == myId) continue; players[p.id] = p; seen.Add(p.id); }
                foreach (var k in players.Keys.Where(k => !seen.Contains(k)).ToList()) players.Remove(k);
                game = Wire.ReadGame(br); gameStamp++;
            }
            catch { }
        }

        void OnApplicationQuit() { Stop(); }
#endif
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace Lizar
{
    // Runs the monster hunt: 2-minute rounds in a fresh canyon. Survive until the timer runs out and the
    // survivors win; if the monster rips everyone, the monster wins.
    // Each round one player becomes the monster (or the AI monster hunts, when you're alone every other round).
    // Online, the host runs the rounds, the bots and the AI monster; everyone runs their own body.
    public class GameManager : MonoBehaviour
    {
        public static GameManager I;
        public const float RoundLength = 120f;
        public static int monsterChoice = -1;            // -1 rotates through all five monsters
        public static bool playerCanBeMonster = true;
        public static string nameSetting = "";
        public static int modeChoice = 0;                  // 0 = monster hunt, 1 = Don't Splash (the host's choice is used)

        public Canyon canyon;
        public VRPlayer player;
        public Raptor raptor;                              // the AI monster, when no player is the monster
        public OctoBot octo;                               // the AI octopus in Don't Splash
        public PoolRoom pool;
        byte mode;
        public bool PoolMode => mode == 1;
        public float GraceLeft => graceT;
        public readonly List<IVictim> victims = new List<IVictim>();
        public readonly List<LizardBot> bots = new List<LizardBot>();
        public readonly List<GooPickup> pickups = new List<GooPickup>();
        public readonly Dictionary<ulong, RemoteAvatar> remotes = new Dictionary<ulong, RemoteAvatar>();
        public bool roundOver;
        public float timeLeft;
        public string PlayerName = "Lizard";
        public int PlayerColor = 0x7fd3ff;

        int round, seed, soloRound, winner = -1, evSeq, lastStamp = -1;
        long monsterId = -1, lastMon = long.MinValue; MonsterKind kind;
        float overT, boardT, graceT, netT, victimT;
        bool wasOnline;
        Transform roundRoot;
        readonly List<NetEvent> myEvents = new List<NetEvent>();
        readonly Dictionary<ulong, int> seen = new Dictionary<ulong, int>();

        static readonly (string, int)[] BotDefs = { ("Ember", 0xff7a2f), ("Sable", 0xf59aa6), ("Cinder", 0xffb347), ("Mesa", 0xff5e5b), ("Dusk", 0xf7d488) };
        static readonly int[] Swatch = { 0x7fd3ff, 0xb8f27a, 0xd7a6ff, 0xfff07a, 0x7affd9, 0xffa6d9, 0x4d7dff, 0x3cc76a };

        public bool MonsterPresent => monsterId != -1 || raptor != null || octo != null;
        public MonsterKind MonsterKindNow => kind;
        public bool MonsterIsMe => monsterId != -1 && (ulong)monsterId == NetHub.MyId;
        public string MonsterName => MonsterIsMe ? "You" : monsterId == -1 ? Raptor.NameOf(kind) : (remotes.TryGetValue((ulong)monsterId, out var r) ? r.Name : "Someone");
        public Vector3 MonsterPos
        {
            get
            {
                if (monsterId == -1) return raptor ? raptor.transform.position : octo ? octo.transform.position : new Vector3(0, -100, 0);
                if (MonsterIsMe) return player.transform.position;
                return remotes.TryGetValue((ulong)monsterId, out var r) ? r.transform.position : new Vector3(0, -100, 0);
            }
        }

        public Transform MonsterTransform
        {
            get
            {
                if (monsterId == -1) return raptor ? raptor.transform : octo ? octo.transform : null;
                if (MonsterIsMe) return player.transform;
                return remotes.TryGetValue((ulong)monsterId, out var r) && r ? r.transform : null;
            }
        }

        void Awake() { I = this; }

        // switch between the monster hunt and Don't Splash (the host starts a fresh round straight away)
        public void SetMode(int m) { modeChoice = m; if (NetHub.IsHost) NewRound(); }

        void Start()
        {
            PlayerName = string.IsNullOrWhiteSpace(nameSetting) ? "Lizard" + Random.Range(10, 99) : nameSetting.Trim();
            PlayerColor = Swatch[Mathf.Abs(PlayerName.GetHashCode()) % Swatch.Length];
            gameObject.AddComponent<NetHub>();
            canyon = new GameObject("CanyonBuilder").AddComponent<Canyon>();
            player = VRPlayer.Spawn(canyon.playerSpawn);
            new GameObject("Menu").AddComponent<Menu>();
            NewRound();
        }

        // ================= rounds =================
        void NewRound()
        {
            round++;
            seed = Random.Range(1, int.MaxValue);
            // who is the monster?
            var humans = new List<long> { (long)NetHub.MyId }; foreach (var id in NetHub.I.players.Keys) humans.Add((long)id);
            long pick = -1;
            if (playerCanBeMonster)
            {
                if (humans.Count >= 2) { var pool = humans.FindAll(h => h != lastMon); if (pool.Count == 0) pool = humans; pick = pool[Random.Range(0, pool.Count)]; }
                else { soloRound++; pick = soloRound % 2 == 0 ? humans[0] : -1; }
            }
            lastMon = pick;
            byte m = (byte)Mathf.Clamp(modeChoice, 0, 1);
            var k = m == 1 ? MonsterKind.Octopus : monsterChoice < 0 ? (MonsterKind)((round - 1) % 5) : (MonsterKind)Mathf.Min(monsterChoice, 4);
            ApplyRound(round, seed, pick, k, m);
            timeLeft = m == 1 ? PoolRoom.RoundLength : RoundLength; roundOver = false; graceT = 3f; winner = -1;
        }

        void ApplyRound(int r, int s, long mon, MonsterKind k, byte m)
        {
            round = r; seed = s; monsterId = mon; kind = k; mode = m;
            Gore.ClearAll();
            if (roundRoot) { roundRoot.gameObject.SetActive(false); Destroy(roundRoot.gameObject); }
            foreach (var b in bots) if (b) { b.gameObject.SetActive(false); Destroy(b.gameObject); }
            bots.Clear(); pickups.Clear();
            if (raptor) { raptor.gameObject.SetActive(false); Destroy(raptor.gameObject); raptor = null; }
            if (octo) { octo.gameObject.SetActive(false); Destroy(octo.gameObject); octo = null; }

            if (PoolMode)
            {
                canyon.Clear();
                if (!pool) pool = gameObject.AddComponent<PoolRoom>();
                pool.Build(s); canyon.board = pool.board;
            }
            else { if (pool) pool.Clear(); canyon.Build(s); }
            roundRoot = new GameObject("Round " + r).transform;
            var rng = new System.Random(s);
            bool puppet = !NetHub.IsHost;
            int nb = Mathf.Max(0, Mathf.Min(BotDefs.Length, NetHub.MaxPlayers - 1 - NetHub.I.players.Count));
            for (int i = 0; i < nb; i++) bots.Add(LizardBot.Spawn(BotDefs[i].Item1, GG.Hex(BotDefs[i].Item2), PoolMode ? pool.StartPoint(rng) : canyon.RandomOpen(rng), i, puppet));
            if (mon == -1) { if (PoolMode) octo = OctoBot.Spawn(pool.OctoStart, puppet); else raptor = Raptor.Spawn(canyon.monsterSpawn + Vector3.up * 0.05f, k, puppet); }
            if (!PoolMode) for (int i = 0; i < 8; i++) pickups.Add(GooPickup.Spawn(roundRoot, canyon.RandomOpen(rng) + Vector3.up * 0.9f, i % 4 == 3));

            bool meMon = MonsterIsMe;
            player.SetRole(meMon, k);
            var spawn = PoolMode ? (meMon ? pool.OctoStart : pool.StartPoint()) : meMon ? canyon.monsterSpawn : canyon.playerSpawn + new Vector3(Random.Range(-3f, 3f), 0, Random.Range(-1.5f, 1.5f));
            player.Revive(spawn + Vector3.up * 0.05f);
            RebuildVictims();
            if (meMon) player.Banner("You're " + Raptor.NameOf(k) + "! Swipe or grab the lizards to rip them apart." + (k == MonsterKind.HollowIdol ? " You can only move while nobody watches." : ""), 5f);
            else if (k == MonsterKind.HollowIdol) player.Banner(MonsterName + " is the Hollow Idol. It only moves when nobody looks. Keep watching! Y blinks.", 5f);
            else player.Banner((monsterId == -1 ? Raptor.NameOf(k) + " is hunting." : MonsterName + " is the monster (" + Raptor.NameOf(k) + ").") + " Climb with your hands and run!", 5f);
            Sfx.Roar(PoolMode ? pool.OctoStart : canyon.monsterSpawn);
        }

        void RebuildVictims()
        {
            victims.Clear();
            if (!player.IsMonster) victims.Add(player);
            foreach (var b in bots) if (b) victims.Add(b);
            foreach (var r in remotes.Values) if (r && r.st != null && !r.IsMonster) victims.Add(r);
        }

        public void Note(string msg)
        {
            if (!string.IsNullOrEmpty(msg) && player && !roundOver) player.Banner(msg, 2.2f);
        }

        // ================= frame =================
        void Update()
        {
            float dt = Time.deltaTime;
            var net = NetHub.I;
            if (wasOnline && !NetHub.Online) { foreach (var r in remotes.Values) if (r) Destroy(r.gameObject); remotes.Clear(); seen.Clear(); NewRound(); }
            wasOnline = NetHub.Online;

            SyncRemotes();
            if ((victimT -= dt) <= 0) { victimT = 0.25f; RebuildVictims(); }

            if (NetHub.IsHost)
            {
                graceT -= dt;
                if (roundOver) { if ((overT -= dt) <= 0) NewRound(); }
                else
                {
                    timeLeft -= dt;
                    int alive = 0, escaped = 0; foreach (var v in victims) if (v.Alive) { if (PoolMode && PoolRoom.Done(v.Position - Vector3.up * 0.5f)) escaped++; else alive++; }
                    // Don't Splash: the round ends when everyone has crossed or been pulled apart; lizards win if anyone made it
                    if (graceT <= 0 && alive == 0) EndRound(PoolMode ? escaped == 0 : true);
                    else if (timeLeft <= 0) EndRound(PoolMode ? escaped == 0 : false);
                    // the player monster left the room: hand the round to the AI
                    if (monsterId != -1 && !MonsterIsMe && !remotes.ContainsKey((ulong)monsterId)) EndRound(false);
                }
            }
            else
            {
                if (!roundOver) timeLeft -= dt;
                if (net.game != null && net.gameStamp != lastStamp) { lastStamp = net.gameStamp; ApplyGame(net.game); }
            }

            if (NetHub.Online && (netT -= dt) <= 0)
            {
                netT = 1f / 15f;
                var me = new PlayerState { name = PlayerName, color = PlayerColor, round = round };
                player.Fill(me);
                me.events.AddRange(myEvents);
                net.Send(me, NetHub.IsHost ? HostState() : null);
            }
            if ((boardT -= dt) <= 0) { boardT = 0.25f; DrawBoard(); }
        }

        void EndRound(bool monsterWon)
        {
            roundOver = true; overT = 7f; winner = monsterWon ? 1 : 0;
            Announce();
        }

        void Announce()
        {
            if (winner == 1) player.Banner(MonsterIsMe ? "You ripped everyone! Monster wins" : "The monster got everyone! New canyon soon", 6f);
            else
            {
                int n = 0; foreach (var v in victims) if (v.Alive) n++;
                player.Banner(MonsterIsMe ? n + " got away. Survivors win" : player.Alive ? "You survived! Survivors win" : n + " got away. Survivors win", 6f);
            }
            Sfx.Chirp(player.transform.position);
        }

        // ================= network =================
        GameState HostState()
        {
            var g = new GameState { round = round, seed = seed, timeLeft = timeLeft, roundOver = roundOver, winner = winner, monsterId = monsterId, monsterKind = (byte)kind, mode = mode };
            g.bots = new BotState[bots.Count];
            for (int i = 0; i < bots.Count; i++) g.bots[i] = bots[i] ? bots[i].Snapshot() : new BotState();
            if (raptor) raptor.Snapshot(g);
            if (octo) octo.Snapshot(g);
            return g;
        }

        void ApplyGame(GameState g)
        {
            if (g.round != round || g.seed != seed) { ApplyRound(g.round, g.seed, g.monsterId, (MonsterKind)g.monsterKind, g.mode); roundOver = false; }
            timeLeft = g.timeLeft;
            if (g.roundOver && !roundOver) { roundOver = true; winner = g.winner; Announce(); }
            roundOver = g.roundOver;
            for (int i = 0; i < bots.Count && i < g.bots.Length; i++) if (bots[i] && g.bots[i].active) bots[i].FromNet(g.bots[i]);
            if (raptor) raptor.FromNet(g);
            if (octo) octo.FromNet(g);
        }

        void SyncRemotes()
        {
            var net = NetHub.I;
            foreach (var kv in net.players)
            {
                if (!remotes.TryGetValue(kv.Key, out var av) || !av) { av = RemoteAvatar.Make(kv.Key); remotes[kv.Key] = av; }
                av.Apply(kv.Value);
                // events from that player
                int last = seen.TryGetValue(kv.Key, out var l) ? l : -1, mx = last;
                foreach (var e in kv.Value.events)
                {
                    if (last < 0) { mx = Mathf.Max(mx, e.seq); continue; }   // just met them: skip their old events
                    if (e.seq > last) { Handle(kv.Key, av, e); mx = Mathf.Max(mx, e.seq); }
                }
                seen[kv.Key] = Mathf.Max(mx, 0);
            }
            var gone = new List<ulong>();
            foreach (var id in remotes.Keys) if (!net.players.ContainsKey(id)) gone.Add(id);
            foreach (var id in gone) { if (remotes[id]) Destroy(remotes[id].gameObject); remotes.Remove(id); seen.Remove(id); }
        }

        public void EmitEvent(byte type, Vector3 a, Vector3 b, long target = -1, int part = 0, byte how = 0)
        {
            if (!NetHub.Online) return;
            myEvents.Add(new NetEvent { seq = ++evSeq, type = type, a = a, b = b, target = target, part = part, how = how });
            while (myEvents.Count > 8) myEvents.RemoveAt(0);
        }

        static byte HowCode(string how) => how == null ? (byte)0 : how.Contains("half") ? (byte)1 : how.Contains("Idol") ? (byte)2 : (byte)3;
        static string HowText(byte c) => c == 1 ? "got cut in half!" : c == 2 ? "lost their head to the Idol!" : c == 3 ? "lost their head!" : null;

        public void SendRip(long target, Part p, string how) => EmitEvent(NetEvent.Rip, Vector3.zero, Vector3.zero, target, (int)p, HowCode(how));

        void Handle(ulong from, RemoteAvatar av, NetEvent e)
        {
            switch (e.type)
            {
                case NetEvent.Shot: GooShot.Fire(e.a, e.b, from); break;
                case NetEvent.Cat: CatShot.Throw(e.a, e.b, from); break;
                case NetEvent.Dash: DashHits(av, e.a, e.b); break;
                case NetEvent.Rip:
                    if (e.target >= 0 && (ulong)e.target == NetHub.MyId) player.Rip((Part)e.part, HowText(e.how));
                    else if (e.target >= 1000 && NetHub.IsHost && e.target - 1000 < bots.Count && bots[(int)(e.target - 1000)]) bots[(int)(e.target - 1000)].Rip((Part)e.part, HowText(e.how));
                    break;
                case NetEvent.Tail:
                    if (e.how == 0 && av) av.slamT = 0.8f;
                    Sfx.Swish(e.a);
                    TailEffects(e.a, e.b, false);
                    break;
                case NetEvent.Attack: if (av) { av.jawT = 0.45f; av.armT = 0.4f; av.actT = 0.55f; } break;
                case NetEvent.Grab: { var v = VictimById(e.target); if (v != null && pool) pool.StartGrab(v, false); } break;
                case NetEvent.Screech: Sfx.Screech(e.a, Mathf.Max(0.25f, 1 - Vector3.Distance(e.a, player.transform.position) / 60f)); OctoLook.ScreechUntil = Time.time + 2.2f; break;
            }
        }

        // ================= Don't Splash =================
        public long TargetId(IVictim v) => ReferenceEquals(v, player) ? (long)NetHub.MyId : v is LizardBot b ? 1000 + b.index : v is RemoteAvatar r ? (long)r.id : -1;
        public IVictim VictimById(long id)
        {
            if (id < 0) return null;
            if ((ulong)id == NetHub.MyId) return player;
            if (id >= 1000 && id - 1000 < bots.Count) return bots[(int)(id - 1000)];
            return remotes.TryGetValue((ulong)id, out var r) ? r : null;
        }
        // the octopus (the AI on the host, or a player) grabs someone: it does the ripping, their owner lifts them
        public void OctoGrab(Transform by, IVictim v)
        {
            if (pool == null || v == null) return;
            pool.StartGrab(v, true);
            EmitEvent(NetEvent.Grab, v.Position, by.position, TargetId(v));
        }

        // ================= things players do =================
        public void DashHits(object owner, Vector3 o, Vector3 d)
        {
            var targets = new List<IVictim>();
            if (!ReferenceEquals(owner, player) && !player.IsMonster) targets.Add(player);
            if (NetHub.IsHost) foreach (var b in bots) if (b) targets.Add(b);
            foreach (var t in targets)
            {
                Vector3 v = t.Position - o; float L = v.magnitude;
                if (L < 3.4f && L > 0.01f && Vector3.Dot(v / L, d) > 0.55f) t.Knock(d, 9f);
            }
            if (raptor && NetHub.IsHost && Vector3.Distance(raptor.transform.position, o) < 2.6f) raptor.Stun(0.6f, d * 3f);
        }

        // a player monster grabs or swipes: rip the nearest lizard part in reach of that hand
        public bool MonsterStrike(VRPlayer me, Vector3 hand, Vector3 dir)
        {
            Vector3 pt = hand + dir * 0.25f; IVictim best = null; float bd = me.Kind == MonsterKind.Merrymaker ? 1.6f : 1.25f;
            foreach (var v in victims)
            {
                if (v == null || !v.Alive || ReferenceEquals(v, me)) continue;
                var c = v.Position; float d = Vector3.Distance(pt, new Vector3(c.x, Mathf.Clamp(pt.y, c.y - 0.5f, c.y + 0.6f), c.z));
                if (d < bd) { bd = d; best = v; }
            }
            if (best == null) return false;
            Raptor.Strike(me.Kind, best, pt);
            EmitEvent(NetEvent.Attack, pt, dir);
            return true;
        }

        public void MonsterTail(Vector3 o, Vector3 d)
        {
            Sfx.Swish(o);
            EmitEvent(NetEvent.Tail, o, d);
            TailEffects(o, d, true);
        }

        // the tail lands 0.32 s after the swing starts
        void TailEffects(Vector3 o, Vector3 d, bool mine) => StartCoroutine(TailLand(o, d, mine));
        System.Collections.IEnumerator TailLand(Vector3 o, Vector3 d, bool mine)
        {
            yield return new WaitForSeconds(0.32f);
            Sfx.Thump(o); player.Shake(0.4f, o);
            Gore.Splat(o + d * 2.5f, 1.2f, GG.Hex(0x3a1f12));
            if (!player.IsMonster && player.Alive && InSlam(o, d, player.Position)) Raptor.Halve(player, "got sliced in half by the tail!");
            if (NetHub.IsHost) foreach (var b in bots) if (b && b.Alive && InSlam(o, d, b.Position)) Raptor.Halve(b, "got sliced in half by the tail!");
        }
        public static bool InSlam(Vector3 o, Vector3 d, Vector3 p)
        {
            Vector3 v = p - o; v.y = 0; float L = v.magnitude;
            if (L < 0.3f || L > 4.3f || Mathf.Abs(p.y - o.y) > 2.5f) return false;
            return Vector3.Dot(v / L, d) > -0.35f;
        }

        // is any lizard looking at this spot? (for the Hollow Idol; blinking lizards don't count)
        public bool IsWatched(Vector3 target, object exclude)
        {
            bool Sees(Vector3 eye, Vector3 fwd)
            {
                Vector3 d = target - eye; float L = d.magnitude;
                if (L > 45f || L < 0.01f || Vector3.Dot(fwd, d / L) < 0.77f) return false;
                return !Physics.Raycast(eye, d / L, L - 0.8f, 1 << Canyon.WorldLayer, QueryTriggerInteraction.Ignore);
            }
            if (!ReferenceEquals(exclude, player) && !player.IsMonster && player.Alive && !player.Blinking && Sees(player.Head.position, player.Head.forward)) return true;
            foreach (var b in bots) if (b && b.Alive && !b.Blinking && b.Staring && Sees(b.transform.position + Vector3.up * 0.95f, b.transform.forward)) return true;
            foreach (var r in remotes.Values)
                if (r && r.st != null && !r.IsMonster && r.Alive && !r.st.blink && Sees(r.st.head, r.st.headRot * Vector3.forward)) return true;
            return false;
        }

        // ================= text =================
        public string TimeText()
        {
            if (roundOver) return "Round over";
            int s = Mathf.Max(0, Mathf.CeilToInt(timeLeft));
            return (s / 60) + ":" + (s % 60).ToString("00");
        }

        public string StatusText()
        {
            int alive = 0; foreach (var v in victims) if (v.Alive) alive++;
            if (PoolMode)
            {
                int crossing = 0, made = 0; foreach (var v in victims) if (v.Alive) { if (PoolRoom.Done(v.Position - Vector3.up * 0.5f)) made++; else crossing++; }
                string tail = made > 0 ? " · " + made + " made it" : "";
                if (roundOver) return "Next round soon";
                if (player.IsMonster) return "You're the octopus! You're blind:\nnoises echo back · " + crossing + " crossing" + tail;
                if (!player.Alive) return "Pulled apart! Spectating · " + crossing + " crossing" + tail;
                if (PoolRoom.Done(player.transform.position)) return "You made it across!" + tail;
                return "Don't splash! " + Mathf.Max(0, Mathf.RoundToInt(player.transform.position.z - PoolRoom.Z1)) + " m to go" + tail;
            }
            if (roundOver) return "Next round soon";
            if (player.IsMonster) return "You're the monster! " + alive + " left";
            if (!player.Alive) return "Ripped! Spectating · " + alive + " left";
            int lost = 0; foreach (var p in GG.AllParts) if ((player.Lost & p) != 0) lost++;
            return "Survive " + MonsterName + " · " + alive + " left" + (lost > 0 ? "\nLost " + lost + " part" + (lost > 1 ? "s" : "") : "");
        }

        void DrawBoard()
        {
            if (!canyon || !canyon.board) return;
            var sb = new System.Text.StringBuilder();
            sb.Append("LIZAR   ").Append(TimeText()).Append('\n');
            sb.Append((MonsterIsMe ? PlayerName : MonsterName).ToUpper()).Append(": MONSTER\n");
            foreach (var v in victims)
            {
                string st = !v.Alive ? "RIPPED" : v.Lost != 0 ? "HURT" : "ALIVE";
                sb.Append(ReferenceEquals(v, player) ? PlayerName + " (you)" : v.Name).Append("  ").Append(st).Append('\n');
            }
            canyon.board.text = sb.ToString();
        }
    }
}

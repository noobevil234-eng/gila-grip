using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Lizar
{
    // What every player shares about themselves, ~15 times a second.
    public class PlayerState
    {
        public ulong id;
        public string name = "Lizard", authId = "";
        public int color;
        public bool monster; public byte kind;
        public int lost;
        public Vector3 feet; public float yaw, speed; public bool air, blink, talking;
        public Vector3 head, handL, handR; public Quaternion headRot = Quaternion.identity, rotL = Quaternion.identity, rotR = Quaternion.identity;
        public bool gun, cat;
        public int round;
        public readonly List<NetEvent> events = new List<NetEvent>();
    }

    // One-off things that happen: shots, dashes, cats, rips, tail swings, attacks.
    public struct NetEvent
    {
        public int seq; public byte type; public Vector3 a, b; public long target; public int part; public byte how;
        public const byte Shot = 0, Dash = 1, Cat = 2, Rip = 3, Tail = 4, Attack = 5, Grab = 6, Screech = 7;
    }

    // What the host shares about the round, the bots and the AI monster.
    public class GameState
    {
        public int round, seed; public float timeLeft; public bool roundOver; public int winner;
        public long monsterId = -1; public byte monsterKind;   // -1 = the AI monster
        public int pickups;
        public BotState[] bots = new BotState[0];
        public BotState ai = new BotState();
        public float aiJaw, aiArm, aiSwing; public bool aiStun, aiWatched;
        public byte mode;                                     // 0 = monster hunt, 1 = Don't Splash
    }
    public class BotState { public bool active; public Vector3 pos; public float yaw, speed; public bool air, blink, stare; public int lost; }

    public static class Wire
    {
        static void W(BinaryWriter w, Vector3 v) { w.Write(v.x); w.Write(v.y); w.Write(v.z); }
        static Vector3 V(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        static void W(BinaryWriter w, Quaternion q) { w.Write(q.x); w.Write(q.y); w.Write(q.z); w.Write(q.w); }
        static Quaternion Q(BinaryReader r) => new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        static string Clean(string s) { s ??= ""; s = s.Length > 24 ? s.Substring(0, 24) : s; return s; }

        public static void Write(BinaryWriter w, PlayerState p)
        {
            w.Write(p.id); w.Write(Clean(p.name)); w.Write(p.authId ?? ""); w.Write(p.color);
            w.Write(p.monster); w.Write(p.kind); w.Write(p.lost);
            W(w, p.feet); w.Write(p.yaw); w.Write(p.speed); w.Write(p.air); w.Write(p.blink); w.Write(p.talking);
            W(w, p.head); W(w, p.headRot); W(w, p.handL); W(w, p.rotL); W(w, p.handR); W(w, p.rotR);
            w.Write(p.gun); w.Write(p.cat); w.Write(p.round);
            w.Write((byte)Mathf.Min(p.events.Count, 8));
            for (int i = Mathf.Max(0, p.events.Count - 8); i < p.events.Count; i++)
            { var e = p.events[i]; w.Write(e.seq); w.Write(e.type); W(w, e.a); W(w, e.b); w.Write(e.target); w.Write(e.part); w.Write(e.how); }
        }
        public static PlayerState ReadPlayer(BinaryReader r)
        {
            var p = new PlayerState { id = r.ReadUInt64(), name = Clean(r.ReadString()), authId = r.ReadString(), color = r.ReadInt32(),
                monster = r.ReadBoolean(), kind = r.ReadByte(), lost = r.ReadInt32() };
            p.feet = V(r); p.yaw = r.ReadSingle(); p.speed = r.ReadSingle(); p.air = r.ReadBoolean(); p.blink = r.ReadBoolean(); p.talking = r.ReadBoolean();
            p.head = V(r); p.headRot = Q(r); p.handL = V(r); p.rotL = Q(r); p.handR = V(r); p.rotR = Q(r);
            p.gun = r.ReadBoolean(); p.cat = r.ReadBoolean(); p.round = r.ReadInt32();
            int n = r.ReadByte();
            for (int i = 0; i < n; i++)
                p.events.Add(new NetEvent { seq = r.ReadInt32(), type = r.ReadByte(), a = V(r), b = V(r), target = r.ReadInt64(), part = r.ReadInt32(), how = r.ReadByte() });
            return p;
        }

        static void W(BinaryWriter w, BotState b) { w.Write(b.active); W(w, b.pos); w.Write(b.yaw); w.Write(b.speed); w.Write(b.air); w.Write(b.blink); w.Write(b.stare); w.Write(b.lost); }
        static BotState RB(BinaryReader r) => new BotState { active = r.ReadBoolean(), pos = V(r), yaw = r.ReadSingle(), speed = r.ReadSingle(), air = r.ReadBoolean(), blink = r.ReadBoolean(), stare = r.ReadBoolean(), lost = r.ReadInt32() };

        public static void Write(BinaryWriter w, GameState g)
        {
            w.Write(g.round); w.Write(g.seed); w.Write(g.timeLeft); w.Write(g.roundOver); w.Write(g.winner);
            w.Write(g.monsterId); w.Write(g.monsterKind); w.Write(g.pickups);
            w.Write((byte)g.bots.Length); foreach (var b in g.bots) W(w, b);
            W(w, g.ai); w.Write(g.aiJaw); w.Write(g.aiArm); w.Write(g.aiSwing); w.Write(g.aiStun); w.Write(g.aiWatched);
            w.Write(g.mode);
        }
        public static GameState ReadGame(BinaryReader r)
        {
            var g = new GameState { round = r.ReadInt32(), seed = r.ReadInt32(), timeLeft = r.ReadSingle(), roundOver = r.ReadBoolean(), winner = r.ReadInt32(),
                monsterId = r.ReadInt64(), monsterKind = r.ReadByte(), pickups = r.ReadInt32() };
            int n = r.ReadByte(); g.bots = new BotState[n]; for (int i = 0; i < n; i++) g.bots[i] = RB(r);
            g.ai = RB(r); g.aiJaw = r.ReadSingle(); g.aiArm = r.ReadSingle(); g.aiSwing = r.ReadSingle(); g.aiStun = r.ReadBoolean(); g.aiWatched = r.ReadBoolean();
            g.mode = r.ReadByte();
            return g;
        }

        public static byte[] Pack(System.Action<BinaryWriter> f) { using var ms = new MemoryStream(); using (var w = new BinaryWriter(ms)) f(w); return ms.ToArray(); }
    }
}

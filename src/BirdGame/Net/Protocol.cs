using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;
using BirdGame.Gameplay;

namespace BirdGame.Net
{
    /// <summary>
    /// Wire protocol of BIRD GAME multiplayer (see docs/MULTIPLAYER.md).
    /// TCP: every message is a frame = int32 little-endian length (of type + payload) + 1 byte <see cref="MsgType"/> + payload.
    /// The first client message must be Hello with <see cref="Magic"/> + <see cref="Version"/>; the server answers Welcome or Reject.
    /// UDP discovery: clients broadcast "BGDISCOVER" + version to port 47778, hosts answer with a ServerInfo datagram.
    /// </summary>
    public static class NetProtocol
    {
        /// <summary>3 = 0.2 with server IDs; 4 = 0.2.1 with game modes (5x5 Ranked / Duel), teams, rounds and Elo in the player info; 5 = 0.4 species; 6 = new regions and maps, per-map bird lists, larger arenas; 7 = Welcome carries the host's item list, lava.</summary>
        public const int Version = 7;
        public const uint Magic = 0x504D4742; // "BGMP"
        public const int DefaultPort = 47777;
        public const int DiscoveryPort = 47778;
        public const int MaxFrame = 512 * 1024;
        public const int MaxNameLength = 16;
        public const int MaxServerNameLength = 32;
        public const int MaxChatLength = 120;
        public static readonly byte[] DiscoveryRequest = Encoding.ASCII.GetBytes("BGDISCOVER");
        public const string DiscoveryReplyTag = "BGSERVER";
        /// <summary>Snapshot rates (Hz).</summary>
        public const float ClientStateRate = 20f, PlayerSnapshotRate = 20f, NpcSnapshotRate = 10f, ItemSyncInterval = 1f;
        /// <summary>NPCs farther than this from a client are not sent to it.</summary>
        public const float NpcSyncRadius = 240f;

        /// <summary>Letters of a server ID: no 0/O, 1/I/L, so an ID read aloud or typed by hand is unambiguous.</summary>
        public const string ServerIdAlphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
        public const int ServerIdLength = 8;

        /// <summary>A new random server ID like "K7QF-M2XA" (8 characters from <see cref="ServerIdAlphabet"/>, about 39 bits).</summary>
        public static string NewServerId()
        {
            var bytes = new byte[ServerIdLength];
            using (var rng = System.Security.Cryptography.RandomNumberGenerator.Create()) rng.GetBytes(bytes);
            var sb = new StringBuilder(ServerIdLength + 1);
            for (int i = 0; i < ServerIdLength; i++)
            {
                if (i == ServerIdLength / 2) sb.Append('-');
                sb.Append(ServerIdAlphabet[bytes[i] % ServerIdAlphabet.Length]);
            }
            return sb.ToString();
        }

        /// <summary>Normalizes a typed server ID ("k7qf m2xa", "K7QFM2XA", " k7qf-m2xa ") to "K7QF-M2XA"; null if it is not an ID.</summary>
        public static string NormalizeServerId(string s)
        {
            if (string.IsNullOrEmpty(s)) return null;
            var sb = new StringBuilder();
            foreach (char ch in s.Trim())
            {
                if (ch == '-' || ch == ' ' || ch == '#') continue;
                char u = char.ToUpperInvariant(ch);
                if (ServerIdAlphabet.IndexOf(u) < 0) return null;
                sb.Append(u);
            }
            if (sb.Length != ServerIdLength) return null;
            sb.Insert(ServerIdLength / 2, '-');
            return sb.ToString();
        }

        public static string CleanName(string s, int max, string fallback)
        {
            if (s == null) return fallback;
            var sb = new StringBuilder();
            foreach (char c in s) if (!char.IsControl(c)) sb.Append(c);
            string r = sb.ToString().Trim();
            if (r.Length > max) r = r.Substring(0, max);
            return r.Length == 0 ? fallback : r;
        }
    }

    public enum MsgType : byte
    {
        Hello = 1, Welcome = 2, Reject = 3, PlayerJoined = 4, PlayerLeft = 5, PlayerState = 6, PlayerSnapshot = 7,
        NpcSnapshot = 8, Chat = 9, Attack = 10, Hit = 11, PickupRequest = 12, PickupGranted = 13, ItemState = 14,
        Shutdown = 15, Ping = 16, Pong = 17, Goodbye = 18, Respawn = 19,
        /// <summary>Server → clients: mode, phase, round, score, arena and the team roster with spawn points (5x5 Ranked / Duel).</summary>
        MatchState = 20,
    }

    /// <summary>Static info about a player (sent on join).</summary>
    public sealed class NetPlayerInfo
    {
        public int Id;
        public string Name;
        public string Bird;
        public bool IsHost;
        /// <summary>Equipped shop item ids (feather color + accessories) — rebuilt with ShopService.Apply.</summary>
        public List<string> Cosmetics = new List<string>();
        /// <summary>The player's Elo (shown in the player list and the match scoreboard).</summary>
        public int Elo;

        public void Write(BinaryWriter w)
        {
            w.Write(Id); w.Write(Name ?? ""); w.Write(Bird ?? "parrot"); w.Write(IsHost);
            w.Write((byte)Math.Min(Cosmetics.Count, 16));
            for (int i = 0; i < Cosmetics.Count && i < 16; i++) w.Write(Cosmetics[i] ?? "");
            w.Write(Elo);
        }

        public static NetPlayerInfo Read(BinaryReader r)
        {
            var p = new NetPlayerInfo { Id = r.ReadInt32(), Name = r.ReadString(), Bird = r.ReadString(), IsHost = r.ReadBoolean() };
            int n = r.ReadByte();
            for (int i = 0; i < n; i++) p.Cosmetics.Add(r.ReadString());
            p.Elo = Math.Max(0, r.ReadInt32());
            if (!BirdSpecies.Exists(p.Bird)) p.Bird = "parrot";
            p.Name = NetProtocol.CleanName(p.Name, NetProtocol.MaxNameLength, "Bird");
            return p;
        }
    }

    [Flags]
    public enum NetPlayerFlags : ushort
    {
        None = 0, Airborne = 1, Flapping = 2, Swimming = 4, Stunned = 8, KnockedOut = 16, Dodging = 32, Charging = 64,
        Sliding = 128, Ghost = 256, Hovering = 512, Diving = 1024, Gliding = 2048,
    }

    /// <summary>Dynamic state of a player (client → server 20 Hz, server → clients in PlayerSnapshot).</summary>
    public struct NetPlayerState
    {
        public int Id;
        public Vector3 Position;
        public Vector3 Velocity;
        public float Yaw, Pitch, Bank;
        public NetPlayerFlags Flags;
        public float Hp, MaxHp;
        /// <summary>Incremented on every attack so remote players can play the attack animation.</summary>
        public byte AttackSeq;
        public AttackKind LastAttack;
        public float Charge;

        public bool Has(NetPlayerFlags f) { return (Flags & f) != 0; }

        public void Write(BinaryWriter w)
        {
            w.Write(Id); Wire.Write(w, Position); Wire.Write(w, Velocity);
            w.Write(Yaw); w.Write(Pitch); w.Write(Bank); w.Write((ushort)Flags);
            w.Write(Hp); w.Write(MaxHp); w.Write(AttackSeq); w.Write((byte)LastAttack); w.Write((byte)(MathX01(Charge) * 255));
        }

        public static NetPlayerState Read(BinaryReader r)
        {
            var s = new NetPlayerState();
            s.Id = r.ReadInt32(); s.Position = Wire.ReadVector3(r); s.Velocity = Wire.ReadVector3(r);
            s.Yaw = r.ReadSingle(); s.Pitch = r.ReadSingle(); s.Bank = r.ReadSingle(); s.Flags = (NetPlayerFlags)r.ReadUInt16();
            s.Hp = r.ReadSingle(); s.MaxHp = r.ReadSingle(); s.AttackSeq = r.ReadByte(); s.LastAttack = (AttackKind)r.ReadByte(); s.Charge = r.ReadByte() / 255f;
            return s;
        }

        static float MathX01(float v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
    }

    /// <summary>Compact NPC state sent by the host (clients do no NPC simulation, they only draw these).</summary>
    public struct NetNpcState
    {
        public ushort Index;
        public Vector3 Position;
        public float Yaw;
        public NpcState State;
        /// <summary>bit0 flapping, bit1 pecking, bit2 hopping, bit3 stunned, bit4 hit flash, bit5 striking.</summary>
        public byte Flags;
        public byte HpByte;
        public sbyte BankByte, PitchByte;

        public float Hp01 { get { return HpByte / 255f; } }
        public float Bank { get { return BankByte / 100f; } }
        public float Pitch { get { return PitchByte / 100f; } }

        public void Write(BinaryWriter w)
        {
            w.Write(Index); Wire.Write(w, Position); w.Write((short)(Yaw * 10000f / (float)Math.PI));
            w.Write((byte)State); w.Write(Flags); w.Write(HpByte); w.Write(BankByte); w.Write(PitchByte);
        }

        public static NetNpcState Read(BinaryReader r)
        {
            var s = new NetNpcState();
            s.Index = r.ReadUInt16(); s.Position = Wire.ReadVector3(r); s.Yaw = r.ReadInt16() * (float)Math.PI / 10000f;
            s.State = (NpcState)r.ReadByte(); s.Flags = r.ReadByte(); s.HpByte = r.ReadByte(); s.BankByte = r.ReadSByte(); s.PitchByte = r.ReadSByte();
            return s;
        }

        public static NetNpcState From(NpcBird b)
        {
            byte f = 0;
            if (b.Flapping) f |= 1; if (b.Pecking) f |= 2; if (b.Hopping) f |= 4; if (b.StunTime > 0) f |= 8; if (b.HitFlash > 0) f |= 16; if (b.SinceStrike < 0.3f) f |= 32;
            return new NetNpcState
            {
                Index = (ushort)b.Index, Position = b.Position, Yaw = b.Yaw, State = b.State, Flags = f,
                HpByte = (byte)Math.Max(0, Math.Min(255, (int)(b.Hp / Math.Max(1f, b.MaxHp) * 255f))),
                BankByte = (sbyte)Math.Max(-127, Math.Min(127, (int)(b.Bank * 100f))),
                PitchByte = (sbyte)Math.Max(-127, Math.Min(127, (int)(b.Pitch * 100f))),
            };
        }

        /// <summary>Applies a received state to a local NPC copy (client side).</summary>
        public void ApplyTo(NpcBird b)
        {
            b.Position = Position; b.Yaw = Yaw; b.State = State;
            b.Flapping = (Flags & 1) != 0; b.Pecking = (Flags & 2) != 0; b.Hopping = (Flags & 4) != 0;
            b.StunTime = (Flags & 8) != 0 ? 0.2f : 0f; b.HitFlash = (Flags & 16) != 0 ? 0.15f : 0f;
            if ((Flags & 32) != 0) b.SinceStrike = 0;
            b.Hp = Hp01 * b.MaxHp; b.Bank = Bank; b.Pitch = Pitch;
        }
    }

    /// <summary>One player in the match roster: team, whether they fight in the current round, and their spawn point.</summary>
    public struct NetRosterEntry
    {
        public int Id;
        public byte Team;
        public bool InRound;
        public Vector3 Spawn;
        public float Yaw;
    }

    /// <summary>The host's match state (5x5 Ranked / Duel), broadcast 4 times a second and on every phase change.</summary>
    public sealed class NetMatchInfo
    {
        public MatchMode Mode;
        public MatchPhase Phase;
        public int Round, Score0, Score1, RoundWinner = -1, MatchWinner = -1, Serial;
        public float PhaseTime;
        public string Reason = "";
        public Vector3 ArenaCenter;
        public float ArenaRadius, ArenaCeiling;
        public readonly List<NetRosterEntry> Roster = new List<NetRosterEntry>();

        public void Write(BinaryWriter w)
        {
            w.Write((byte)Mode); w.Write((byte)Phase); w.Write(Round); w.Write(Score0); w.Write(Score1);
            w.Write((sbyte)RoundWinner); w.Write((sbyte)MatchWinner); w.Write(Serial); w.Write(PhaseTime); w.Write(Reason ?? "");
            Wire.Write(w, ArenaCenter); w.Write(ArenaRadius); w.Write(ArenaCeiling);
            w.Write(Roster.Count);
            foreach (var e in Roster) { w.Write(e.Id); w.Write(e.Team); w.Write(e.InRound); Wire.Write(w, e.Spawn); w.Write(e.Yaw); }
        }

        public static NetMatchInfo Read(BinaryReader r)
        {
            var m = new NetMatchInfo();
            m.Mode = (MatchMode)r.ReadByte(); m.Phase = (MatchPhase)r.ReadByte(); m.Round = r.ReadInt32(); m.Score0 = r.ReadInt32(); m.Score1 = r.ReadInt32();
            m.RoundWinner = r.ReadSByte(); m.MatchWinner = r.ReadSByte(); m.Serial = r.ReadInt32(); m.PhaseTime = r.ReadSingle(); m.Reason = r.ReadString();
            m.ArenaCenter = Wire.ReadVector3(r); m.ArenaRadius = r.ReadSingle(); m.ArenaCeiling = r.ReadSingle();
            int n = Math.Min(64, r.ReadInt32());
            for (int i = 0; i < n; i++)
                m.Roster.Add(new NetRosterEntry { Id = r.ReadInt32(), Team = r.ReadByte(), InRound = r.ReadBoolean(), Spawn = Wire.ReadVector3(r), Yaw = r.ReadSingle() });
            return m;
        }

        public bool TryGet(int id, out NetRosterEntry e)
        {
            foreach (var x in Roster) if (x.Id == id) { e = x; return true; }
            e = default(NetRosterEntry);
            return false;
        }
    }

    /// <summary>An attack request from a player (server resolves it).</summary>
    public struct NetAttack
    {
        public int PlayerId;
        public AttackInfo Info;
        public Vector3 Position, Forward;
        public float Radius;

        public void Write(BinaryWriter w)
        {
            w.Write(PlayerId); w.Write((byte)Info.Kind); w.Write(Info.Damage); w.Write(Info.Range); w.Write(Info.ArcCos);
            w.Write(Info.Knockback); w.Write(Info.Stun); w.Write(Info.Airborne); w.Write(Info.Charge); w.Write((byte)Info.Combo);
            w.Write(Info.CritChance); w.Write(Info.CritMultiplier);
            Wire.Write(w, Position); Wire.Write(w, Forward); w.Write(Radius);
        }

        public static NetAttack Read(BinaryReader r)
        {
            var a = new NetAttack();
            a.PlayerId = r.ReadInt32();
            a.Info = new AttackInfo
            {
                Kind = (AttackKind)r.ReadByte(), Damage = r.ReadSingle(), Range = r.ReadSingle(), ArcCos = r.ReadSingle(),
                Knockback = r.ReadSingle(), Stun = r.ReadSingle(), Airborne = r.ReadBoolean(), Charge = r.ReadSingle(), Combo = r.ReadByte(),
                CritChance = r.ReadSingle(), CritMultiplier = r.ReadSingle(),
            };
            a.Position = Wire.ReadVector3(r); a.Forward = Wire.ReadVector3(r); a.Radius = r.ReadSingle();
            return a;
        }

        /// <summary>Server-side sanity limits so a modified client cannot one-shot everybody.</summary>
        public void Sanitize()
        {
            Info.Damage = Clamp(Info.Damage, 0f, 120f);
            Info.Range = Clamp(Info.Range, 0f, 4f);
            Info.ArcCos = Clamp(Info.ArcCos, -0.2f, 1f);
            Info.Knockback = Clamp(Info.Knockback, 0f, 30f);
            Info.Stun = Clamp(Info.Stun, 0f, 2f);
            Info.CritChance = Clamp(Info.CritChance, 0f, 1f);
            Info.CritMultiplier = Clamp(Info.CritMultiplier, 1f, 3f);
            Radius = Clamp(Radius, 0.05f, 1f);
        }

        static float Clamp(float v, float a, float b) { return float.IsNaN(v) ? a : v < a ? a : v > b ? b : v; }
    }

    public static class Wire
    {
        public static void Write(BinaryWriter w, Vector3 v) { w.Write(v.X); w.Write(v.Y); w.Write(v.Z); }
        public static Vector3 ReadVector3(BinaryReader r) { return new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); }

        public static void WriteHit(BinaryWriter w, HitResult h)
        {
            w.Write(h.TargetId); w.Write(h.TargetIsPlayer); w.Write(h.AttackerId); w.Write((byte)h.Kind); w.Write(h.Damage); w.Write(h.Crit);
            Write(w, h.Knockback); w.Write(h.Stun); Write(w, h.Position); w.Write(h.KnockedOut);
        }

        public static HitResult ReadHit(BinaryReader r)
        {
            return new HitResult
            {
                TargetId = r.ReadInt32(), TargetIsPlayer = r.ReadBoolean(), AttackerId = r.ReadInt32(), Kind = (AttackKind)r.ReadByte(),
                Damage = r.ReadSingle(), Crit = r.ReadBoolean(), Knockback = ReadVector3(r), Stun = r.ReadSingle(), Position = ReadVector3(r),
                KnockedOut = r.ReadBoolean(),
            };
        }

        /// <summary>Builds a frame: length + type + payload.</summary>
        public static byte[] Frame(MsgType type, Action<BinaryWriter> payload)
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms, Encoding.UTF8))
            {
                w.Write(0); w.Write((byte)type);
                if (payload != null) payload(w);
                w.Flush();
                byte[] b = ms.ToArray();
                int len = b.Length - 4;
                b[0] = (byte)len; b[1] = (byte)(len >> 8); b[2] = (byte)(len >> 16); b[3] = (byte)(len >> 24);
                return b;
            }
        }

        /// <summary>Blocking read of one frame (type + payload). Returns null when the stream closed.</summary>
        public static byte[] ReadFrame(Stream s)
        {
            var hdr = new byte[4];
            if (!ReadExact(s, hdr, 4)) return null;
            int len = hdr[0] | (hdr[1] << 8) | (hdr[2] << 16) | (hdr[3] << 24);
            if (len <= 0 || len > NetProtocol.MaxFrame) throw new InvalidDataException("bad frame length " + len);
            var data = new byte[len];
            if (!ReadExact(s, data, len)) return null;
            return data;
        }

        static bool ReadExact(Stream s, byte[] buf, int count)
        {
            int off = 0;
            while (off < count)
            {
                int n = s.Read(buf, off, count - off);
                if (n <= 0) return false;
                off += n;
            }
            return true;
        }

        public static BinaryReader Reader(byte[] frame)
        {
            var r = new BinaryReader(new MemoryStream(frame, 1, frame.Length - 1, false), Encoding.UTF8);
            return r;
        }
    }
}

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Numerics;
using System.Text;
using System.Threading;
using BirdGame.Common;
using BirdGame.Gameplay;
using BirdGame.World;

namespace BirdGame.Net
{
    /// <summary>A remote player as seen by a client (or the host), with a small interpolation buffer.</summary>
    public sealed class RemotePlayer
    {
        public NetPlayerInfo Info;
        public NetPlayerState Latest;
        public bool HasState;
        /// <summary>Last AttackSeq for which the attack animation/sound was played.</summary>
        public byte SeenAttackSeq;
        readonly List<KeyValuePair<double, NetPlayerState>> _buf = new List<KeyValuePair<double, NetPlayerState>>();

        public const double InterpDelay = 0.1;

        public void Push(double time, NetPlayerState s)
        {
            if (!HasState) SeenAttackSeq = s.AttackSeq;
            Latest = s; HasState = true;
            _buf.Add(new KeyValuePair<double, NetPlayerState>(time, s));
            while (_buf.Count > 12) _buf.RemoveAt(0);
        }

        /// <summary>Interpolated state for rendering at "now" (100 ms in the past).</summary>
        public NetPlayerState Sample(double now)
        {
            double t = now - InterpDelay;
            if (_buf.Count == 0) return Latest;
            if (t <= _buf[0].Key) return _buf[0].Value;
            for (int i = _buf.Count - 1; i > 0; i--)
            {
                if (_buf[i - 1].Key <= t)
                {
                    var a = _buf[i - 1]; var b = _buf[i];
                    if (t >= b.Key) return b.Value;
                    float f = (float)((t - a.Key) / Math.Max(1e-4, b.Key - a.Key));
                    var s = b.Value;
                    s.Position = Vector3.Lerp(a.Value.Position, b.Value.Position, f);
                    s.Yaw = a.Value.Yaw + WrapAngle(b.Value.Yaw - a.Value.Yaw) * f;
                    s.Pitch = a.Value.Pitch + (b.Value.Pitch - a.Value.Pitch) * f;
                    s.Bank = a.Value.Bank + (b.Value.Bank - a.Value.Bank) * f;
                    return s;
                }
            }
            // newer than everything: short extrapolation (max 0.25 s)
            var last = _buf[_buf.Count - 1];
            var e = last.Value;
            e.Position += e.Velocity * (float)Math.Min(0.25, t - last.Key);
            return e;
        }

        static float WrapAngle(float a)
        {
            while (a > Math.PI) a -= (float)(2 * Math.PI);
            while (a < -Math.PI) a += (float)(2 * Math.PI);
            return a;
        }
    }

    public enum ClientStatus { Connecting, Connected, Rejected, Disconnected, Failed }

    /// <summary>
    /// Client side of a multiplayer game. Clients do no server simulation: they send their own bird's state, attacks,
    /// pickups and chat, and draw what the host sends (players, NPCs, items, hits).
    /// Socket reads run on a background thread; call <see cref="Poll"/> once per frame on the main thread.
    /// </summary>
    public sealed class GameClient : IDisposable
    {
        public ClientStatus Status { get; private set; }
        /// <summary>Reject / disconnect reason: version, full, protocol, host_left, empty, timeout, refused, lost...</summary>
        public string Reason { get; private set; }
        public int LocalId { get; private set; }
        public string ServerName { get; private set; }
        /// <summary>The server's random ID ("K7QF-M2XA"), from Welcome.</summary>
        public string ServerId { get; private set; } = "";
        /// <summary>The host's items in index order (from Welcome).</summary>
        public readonly List<ResourceSpawn> ItemSpawns = new List<ResourceSpawn>();
        /// <summary>Game mode of the server (from Welcome).</summary>
        public MatchMode Mode { get; private set; }
        /// <summary>Latest match state from the host (5x5 Ranked / Duel), null before the first one.</summary>
        public NetMatchInfo Match { get; private set; }
        /// <summary>A MatchState message arrived since the last Poll.</summary>
        public bool MatchUpdated { get; private set; }
        public string MapId { get; private set; }
        public int Seed { get; private set; }
        public bool Pvp { get; private set; }
        public int MaxPlayers { get; private set; }
        public float TimeOfDay { get; private set; }
        public int Day { get; private set; }
        public bool TimeUpdated { get; private set; }
        public int RttMs { get; private set; }
        public string Address { get; private set; }

        public readonly Dictionary<int, RemotePlayer> Players = new Dictionary<int, RemotePlayer>();
        public readonly Dictionary<int, NetNpcState> Npcs = new Dictionary<int, NetNpcState>();
        public int NpcTotal { get; private set; }
        /// <summary>Set when a new NPC snapshot arrived this Poll.</summary>
        public bool NpcsUpdated { get; private set; }
        public bool[] ItemActive = new bool[0];
        public bool ItemsUpdated { get; private set; }

        // ---- per-Poll events ----
        public readonly List<ChatMessage> NewChat = new List<ChatMessage>();
        public readonly List<HitResult> Hits = new List<HitResult>();
        public readonly List<NetPlayerInfo> Joined = new List<NetPlayerInfo>();
        public readonly List<NetPlayerInfo> Left = new List<NetPlayerInfo>();
        public readonly List<KeyValuePair<int, int>> Pickups = new List<KeyValuePair<int, int>>();

        readonly NetPlayerInfo _me;
        TcpClient _tcp;
        NetworkStream _stream;
        Thread _reader;
        readonly object _sendLock = new object();
        readonly ConcurrentQueue<byte[]> _inbox = new ConcurrentQueue<byte[]>();
        volatile bool _closed;
        readonly Stopwatch _clock = Stopwatch.StartNew();
        float _pingTimer;

        public GameClient(NetPlayerInfo me) { _me = me; Status = ClientStatus.Connecting; }

        public double Now { get { return _clock.Elapsed.TotalSeconds; } }

        /// <summary>Parses "host", "host:port", "[v6]:port". Returns false for an empty string.</summary>
        public static bool ParseAddress(string text, out string host, out int port)
        {
            host = null; port = NetProtocol.DefaultPort;
            if (string.IsNullOrEmpty(text)) return false;
            text = text.Trim();
            if (text.Length == 0) return false;
            if (text.StartsWith("["))
            {
                int end = text.IndexOf(']');
                if (end < 0) return false;
                host = text.Substring(1, end - 1);
                if (end + 2 < text.Length && text[end + 1] == ':' && !int.TryParse(text.Substring(end + 2), out port)) return false;
            }
            else
            {
                int c = text.LastIndexOf(':');
                if (c > 0 && text.IndexOf(':') == c)
                {
                    host = text.Substring(0, c);
                    if (!int.TryParse(text.Substring(c + 1), out port)) return false;
                }
                else host = text;
            }
            return host.Length > 0 && port > 0 && port < 65536;
        }

        /// <summary>Connects and performs the handshake (blocking, up to timeoutMs). Returns true when the server welcomed us.</summary>
        public bool Connect(string host, int port, int timeoutMs = 5000)
        {
            Address = host + ":" + port;
            try
            {
                _tcp = new TcpClient();
                _tcp.NoDelay = true;
                var ar = _tcp.BeginConnect(host, port, null, null);
                if (!ar.AsyncWaitHandle.WaitOne(timeoutMs)) { Fail("timeout"); return false; }
                _tcp.EndConnect(ar);
                _tcp.SendTimeout = 3000;
                _stream = _tcp.GetStream();
                SendFrame(Wire.Frame(MsgType.Hello, w => { w.Write(NetProtocol.Magic); w.Write(NetProtocol.Version); _me.Write(w); }));
                _tcp.ReceiveTimeout = timeoutMs;
                var f = Wire.ReadFrame(_stream);
                _tcp.ReceiveTimeout = 0;
                if (f == null) { Fail("lost"); return false; }
                using (var r = Wire.Reader(f))
                {
                    var type = (MsgType)f[0];
                    if (type == MsgType.Reject) { Reason = r.ReadString(); Status = ClientStatus.Rejected; Close(); return false; }
                    if (type != MsgType.Welcome) { Fail("protocol"); return false; }
                    int version = r.ReadInt32();
                    if (version != NetProtocol.Version) { Fail("version"); return false; }
                    LocalId = r.ReadInt32(); ServerName = r.ReadString(); MapId = r.ReadString(); Seed = r.ReadInt32();
                    Pvp = r.ReadBoolean(); MaxPlayers = r.ReadInt32(); TimeOfDay = r.ReadSingle(); Day = r.ReadInt32();
                    int n = r.ReadInt32();
                    for (int i = 0; i < n; i++)
                    {
                        var p = NetPlayerInfo.Read(r);
                        if (p.Id != LocalId) Players[p.Id] = new RemotePlayer { Info = p }; // Players = the OTHER players
                    }
                    ReadItemBits(r);
                    ServerId = r.ReadString();
                    Mode = (MatchMode)r.ReadByte();
                    int items = r.ReadInt32();
                    for (int i = 0; i < items; i++) { var s = new ResourceSpawn { Kind = (ResourceKind)r.ReadByte(), Region = (Region)r.ReadByte() }; s.Position = Wire.ReadVector3(r); ItemSpawns.Add(s); }
                }
                _me.Id = LocalId;
                Status = ClientStatus.Connected;
                _reader = new Thread(ReadLoop) { IsBackground = true, Name = "BirdClient.Read" };
                _reader.Start();
                Log.Info("Connected to '" + ServerName + "' (ID " + ServerId + ", " + Address + ") as player " + LocalId + ", map " + MapId);
                return true;
            }
            catch (SocketException e) { Fail(e.SocketErrorCode == SocketError.ConnectionRefused ? "refused" : e.SocketErrorCode == SocketError.TimedOut ? "timeout" : "unreachable"); return false; }
            catch (IOException) { Fail("timeout"); return false; }
            catch (Exception e) { Log.Warn("Connect failed: " + e.Message); Fail("unreachable"); return false; }
        }

        void Fail(string reason) { Reason = reason; Status = ClientStatus.Failed; Close(); }

        void ReadLoop()
        {
            try
            {
                while (!_closed)
                {
                    var f = Wire.ReadFrame(_stream);
                    if (f == null) break;
                    _inbox.Enqueue(f);
                }
            }
            catch { }
            _inbox.Enqueue(null); // closed marker
        }

        /// <summary>Processes received messages (main thread). Also sends a ping every 2 s.</summary>
        public void Poll(float dt)
        {
            NewChat.Clear(); Hits.Clear(); Joined.Clear(); Left.Clear(); Pickups.Clear();
            NpcsUpdated = false; ItemsUpdated = false; TimeUpdated = false; MatchUpdated = false;
            byte[] f;
            int guard = 0;
            while (guard++ < 4000 && _inbox.TryDequeue(out f))
            {
                if (f == null)
                {
                    if (Status == ClientStatus.Connected) { Status = ClientStatus.Disconnected; if (Reason == null) Reason = "lost"; }
                    continue;
                }
                try { Handle(f); }
                catch (Exception e) { Log.Warn("Client: bad message: " + e.Message); }
            }
            if (Status == ClientStatus.Connected)
            {
                _pingTimer -= dt;
                if (_pingTimer <= 0)
                {
                    _pingTimer = 2f;
                    long stamp = _clock.ElapsedTicks;
                    SendFrame(Wire.Frame(MsgType.Ping, w => w.Write(stamp)));
                }
            }
        }

        void Handle(byte[] f)
        {
            var type = (MsgType)f[0];
            using (var r = Wire.Reader(f))
            {
                switch (type)
                {
                    case MsgType.PlayerJoined:
                        {
                            var p = NetPlayerInfo.Read(r);
                            if (p.Id == LocalId) break;
                            Players[p.Id] = new RemotePlayer { Info = p };
                            Joined.Add(p);
                            break;
                        }
                    case MsgType.PlayerLeft:
                        {
                            int id = r.ReadInt32();
                            RemotePlayer rp;
                            if (Players.TryGetValue(id, out rp)) { Players.Remove(id); Left.Add(rp.Info); }
                            break;
                        }
                    case MsgType.PlayerSnapshot:
                        {
                            TimeOfDay = r.ReadSingle(); Day = r.ReadInt32(); TimeUpdated = true;
                            int n = r.ReadInt32();
                            double now = Now;
                            for (int i = 0; i < n; i++)
                            {
                                var s = NetPlayerState.Read(r);
                                if (s.Id == LocalId) continue;
                                RemotePlayer rp;
                                if (Players.TryGetValue(s.Id, out rp)) rp.Push(now, s);
                            }
                            break;
                        }
                    case MsgType.NpcSnapshot:
                        {
                            NpcTotal = r.ReadInt32();
                            int n = r.ReadInt32();
                            Npcs.Clear();
                            for (int i = 0; i < n; i++) { var s = NetNpcState.Read(r); Npcs[s.Index] = s; }
                            NpcsUpdated = true;
                            break;
                        }
                    case MsgType.Chat:
                        {
                            int id = r.ReadInt32(); string name = r.ReadString(); string text = r.ReadString();
                            NewChat.Add(new ChatMessage { Sender = name, Text = text });
                            break;
                        }
                    case MsgType.Hit: Hits.Add(Wire.ReadHit(r)); break;
                    case MsgType.PickupGranted:
                        {
                            int index = r.ReadInt32(), player = r.ReadInt32();
                            if (index >= 0 && index < ItemActive.Length) ItemActive[index] = false;
                            Pickups.Add(new KeyValuePair<int, int>(player, index));
                            break;
                        }
                    case MsgType.ItemState: ReadItemBits(r); break;
                    case MsgType.MatchState: Match = NetMatchInfo.Read(r); MatchUpdated = true; break;
                    case MsgType.Pong:
                        {
                            long stamp = r.ReadInt64();
                            RttMs = (int)((_clock.ElapsedTicks - stamp) * 1000L / Stopwatch.Frequency);
                            break;
                        }
                    case MsgType.Shutdown:
                        Reason = r.ReadString();
                        if (string.IsNullOrEmpty(Reason)) Reason = "host_left";
                        Status = ClientStatus.Disconnected;
                        Close();
                        break;
                }
            }
        }

        void ReadItemBits(BinaryReader r)
        {
            int n = r.ReadInt32();
            var bits = r.ReadBytes((n + 7) / 8);
            if (ItemActive.Length != n) ItemActive = new bool[n];
            for (int i = 0; i < n; i++) ItemActive[i] = (bits[i >> 3] & (1 << (i & 7))) != 0;
            ItemsUpdated = true;
        }

        // ---------------- sending ----------------
        public void SendState(NetPlayerState s) { s.Id = LocalId; SendFrame(Wire.Frame(MsgType.PlayerState, w => s.Write(w))); }
        public void SendChat(string text) { SendFrame(Wire.Frame(MsgType.Chat, w => w.Write(text ?? ""))); }
        public void SendAttack(AttackInfo a, Vector3 pos, Vector3 fwd, float radius)
        {
            var at = new NetAttack { PlayerId = LocalId, Info = a, Position = pos, Forward = fwd, Radius = radius };
            SendFrame(Wire.Frame(MsgType.Attack, w => at.Write(w)));
        }
        public void RequestPickup(int index) { SendFrame(Wire.Frame(MsgType.PickupRequest, w => w.Write(index))); }

        void SendFrame(byte[] frame)
        {
            if (_closed || _stream == null) return;
            try { lock (_sendLock) _stream.Write(frame, 0, frame.Length); }
            catch
            {
                if (Status == ClientStatus.Connected) { Status = ClientStatus.Disconnected; if (Reason == null) Reason = "lost"; }
                Close();
            }
        }

        /// <summary>Leaves the server politely.</summary>
        public void Leave()
        {
            if (Status == ClientStatus.Connected) SendFrame(Wire.Frame(MsgType.Goodbye, null));
            if (Status == ClientStatus.Connected) { Status = ClientStatus.Disconnected; Reason = "left"; }
            Close();
        }

        void Close()
        {
            _closed = true;
            try { if (_stream != null) _stream.Close(); } catch { }
            try { if (_tcp != null) _tcp.Close(); } catch { }
        }

        public void Dispose() { Leave(); }
    }

    /// <summary>A server found on the LAN (or added by Direct connect).</summary>
    public sealed class ServerInfo
    {
        public string Address;
        public int Port;
        public string Name, MapId, HostName;
        /// <summary>The server's random ID ("K7QF-M2XA").</summary>
        public string Id = "";
        public int Players, MaxPlayers, Version;
        public bool Pvp;
        public MatchMode Mode;
        public int PingMs;
        public bool Compatible { get { return Version == NetProtocol.Version; } }
        public bool Full { get { return Players >= MaxPlayers; } }
        public string Endpoint { get { return Address + ":" + Port; } }
    }

    /// <summary>LAN discovery: broadcasts a request on UDP 47778 and collects the replies of hosts.</summary>
    public sealed class LanDiscovery : IDisposable
    {
        readonly int _port;
        UdpClient _udp;
        Thread _thread;
        volatile bool _running;
        readonly object _lock = new object();
        readonly List<ServerInfo> _servers = new List<ServerInfo>();
        readonly Stopwatch _clock = Stopwatch.StartNew();
        double _sentAt;
        public double LastRefresh { get { return _sentAt; } }
        public string Error { get; private set; }
        /// <summary>Extra unicast targets (127.0.0.1 is always asked so a server on this PC is found).</summary>
        public readonly List<IPAddress> ExtraTargets = new List<IPAddress>();

        public LanDiscovery(int discoveryPort = NetProtocol.DiscoveryPort) { _port = discoveryPort; }

        public bool Start()
        {
            try
            {
                _udp = new UdpClient(new IPEndPoint(IPAddress.Any, 0));
                _udp.EnableBroadcast = true;
                _running = true;
                _thread = new Thread(Loop) { IsBackground = true, Name = "BirdLanDiscovery" };
                _thread.Start();
                return true;
            }
            catch (Exception e) { Error = e.Message; Log.Warn("LAN discovery failed: " + e.Message); return false; }
        }

        public void Refresh()
        {
            if (_udp == null && !Start()) return;
            lock (_lock) _servers.Clear();
            _sentAt = _clock.Elapsed.TotalSeconds;
            var req = new byte[NetProtocol.DiscoveryRequest.Length + 4];
            Array.Copy(NetProtocol.DiscoveryRequest, req, NetProtocol.DiscoveryRequest.Length);
            BitConverter.GetBytes(NetProtocol.Version).CopyTo(req, NetProtocol.DiscoveryRequest.Length);
            var targets = new List<IPEndPoint> { new IPEndPoint(IPAddress.Broadcast, _port), new IPEndPoint(IPAddress.Loopback, _port) };
            foreach (var a in ExtraTargets) targets.Add(new IPEndPoint(a, _port));
            foreach (var t in targets)
            {
                try { _udp.Send(req, req.Length, t); }
                catch (Exception e) { Error = e.Message; }
            }
        }

        public List<ServerInfo> Servers { get { lock (_lock) return new List<ServerInfo>(_servers); } }

        /// <summary>The discovered server with this ID (any spelling NormalizeServerId accepts), or null.</summary>
        public ServerInfo Find(string id)
        {
            id = NetProtocol.NormalizeServerId(id);
            if (id == null) return null;
            lock (_lock) return _servers.Find(s => s.Id == id);
        }

        /// <summary>Blocking LAN search for one server ID (asks again every 0.5 s until found or timeout).</summary>
        public static ServerInfo FindById(string id, int timeoutMs, int discoveryPort = NetProtocol.DiscoveryPort)
        {
            using (var d = new LanDiscovery(discoveryPort))
            {
                var sw = Stopwatch.StartNew();
                double next = 0;
                while (sw.ElapsedMilliseconds < timeoutMs)
                {
                    if (sw.Elapsed.TotalSeconds >= next) { d.Refresh(); next = sw.Elapsed.TotalSeconds + 0.5; }
                    Thread.Sleep(50);
                    var f = d.Find(id);
                    if (f != null) return f;
                }
            }
            return null;
        }

        void Loop()
        {
            while (_running)
            {
                try
                {
                    var from = new IPEndPoint(IPAddress.Any, 0);
                    byte[] data = _udp.Receive(ref from);
                    var info = Parse(data, from.Address);
                    if (info == null) continue;
                    info.PingMs = (int)Math.Max(1, (_clock.Elapsed.TotalSeconds - _sentAt) * 1000);
                    lock (_lock)
                    {
                        // the same server can answer on loopback and on its LAN address: keep one entry per port + name
                        int existing = info.Id != "" ? _servers.FindIndex(s => s.Id == info.Id)
                            : _servers.FindIndex(s => s.Port == info.Port && s.Name == info.Name && s.HostName == info.HostName);
                        if (existing >= 0)
                        {
                            if (IPAddress.IsLoopback(from.Address)) _servers[existing] = info; // prefer loopback for our own PC
                            continue;
                        }
                        _servers.Add(info);
                    }
                }
                catch { if (!_running) return; }
            }
        }

        public static ServerInfo Parse(byte[] data, IPAddress from)
        {
            try
            {
                using (var r = new BinaryReader(new MemoryStream(data), Encoding.UTF8))
                {
                    if (r.ReadString() != NetProtocol.DiscoveryReplyTag) return null;
                    var s = new ServerInfo { Address = from.ToString() };
                    s.Version = r.ReadInt32(); s.Name = r.ReadString(); s.MapId = r.ReadString();
                    s.Players = r.ReadInt32(); s.MaxPlayers = r.ReadInt32(); s.Port = r.ReadInt32(); s.Pvp = r.ReadBoolean();
                    s.HostName = r.ReadString();
                    if (r.BaseStream.Position < r.BaseStream.Length) s.Id = r.ReadString(); // 0.2 protocol 2 servers have no ID (shown as incompatible)
                    if (r.BaseStream.Position < r.BaseStream.Length) s.Mode = (MatchMode)r.ReadByte(); // protocol 4: game mode
                    return s;
                }
            }
            catch { return null; }
        }

        public void Dispose()
        {
            _running = false;
            try { if (_udp != null) _udp.Close(); } catch { }
            _udp = null;
        }
    }
}

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Numerics;
using System.Text;
using System.Threading;
using BirdEngine.MathUtil;
using BirdGame.Common;
using BirdGame.Gameplay;

namespace BirdGame.Net
{
    public sealed class ServerConfig
    {
        public string Name = "Bird Server";
        public string MapId = "forest_valley";
        public int Seed = 1337;
        public int MaxPlayers = 8;
        public bool Pvp = true;
        /// <summary>Game mode: free roam, 5x5 Ranked (teams of up to 5, max 10 players) or Duel (1 vs 1, max 2 players).</summary>
        public MatchMode Mode = MatchMode.FreeRoam;
        /// <summary>Random server ID ("K7QF-M2XA"); generated in Start when empty. Shown in the server list and usable in Direct connect.</summary>
        public string Id = "";
        /// <summary>TCP port (0 = any free port, used by tests).</summary>
        public int Port = NetProtocol.DefaultPort;
        /// <summary>UDP discovery port (0 = any free port, -1 = no discovery).</summary>
        public int DiscoveryPort = NetProtocol.DiscoveryPort;
        /// <summary>The server stops when no players are left for this many seconds (after somebody joined).</summary>
        public float EmptyShutdownDelay = 2f;
    }

    /// <summary>
    /// Host-authoritative game server. It runs inside the host's game process (no dedicated server, no central server).
    /// Networking runs on background threads; all game logic runs on the host's main thread in <see cref="Tick"/>.
    /// The host's own player is player <see cref="HostId"/> and talks to the server directly (no socket).
    /// The host's GameScene owns the NPC simulation and the items (<see cref="Npcs"/>, <see cref="Items"/>);
    /// clients only draw what the server sends them.
    /// </summary>
    public sealed partial class GameServer : IDisposable
    {
        public const int HostId = 0;

        sealed class Conn
        {
            public int Id = -1;
            public TcpClient Tcp;
            public NetworkStream Stream;
            public readonly object SendLock = new object();
            public volatile bool Alive = true;
            public bool Welcomed;
            public NetPlayerInfo Info;
            public NetPlayerState State;
            public bool HasState;
            public string Endpoint;
        }

        struct Inbound { public Conn C; public byte[] Frame; public bool Closed; }

        public readonly ServerConfig Config;
        public bool Running { get; private set; }
        public string StopReason { get; private set; }
        public int Port { get; private set; }
        public int DiscoveryPortBound { get; private set; }

        /// <summary>Host game state hooks (set by the host's GameScene; may stay null in tests).</summary>
        public NpcManager Npcs;
        public ResourceField Items;
        public Func<float> TimeOfDay;
        public Func<int> Day;

        // ---- events for the host game (cleared at the start of every Tick) ----
        public readonly List<ChatMessage> NewChat = new List<ChatMessage>();
        /// <summary>All hits resolved this tick (players and NPCs) — the host draws effects and applies hits on itself.</summary>
        public readonly List<HitResult> Hits = new List<HitResult>();
        public readonly List<NetPlayerInfo> Joined = new List<NetPlayerInfo>();
        public readonly List<NetPlayerInfo> Left = new List<NetPlayerInfo>();
        /// <summary>Items picked up this tick: (player id, item index).</summary>
        public readonly List<KeyValuePair<int, int>> Pickups = new List<KeyValuePair<int, int>>();
        /// <summary>Attacks made by remote players this tick (for their animation/sound on the host).</summary>
        public readonly List<NetAttack> RemoteAttacks = new List<NetAttack>();

        TcpListener _listener;
        UdpClient _udp;
        Thread _acceptThread, _udpThread;
        readonly ConcurrentQueue<Inbound> _inbox = new ConcurrentQueue<Inbound>();
        readonly List<Conn> _conns = new List<Conn>();
        readonly object _connLock = new object();
        readonly List<NetAttack> _attacks = new List<NetAttack>();
        readonly Rng _rng = new Rng(Environment.TickCount);
        int _nextId = 1;
        NetPlayerInfo _host;
        NetPlayerState _hostState;
        bool _hostHasState, _hadPlayers;
        float _emptyTimer, _playerSnapTimer, _npcSnapTimer, _itemTimer;
        byte[] _infoCache;

        public GameServer(ServerConfig config) { Config = config ?? new ServerConfig(); }

        public void Start()
        {
            if (Running) return;
            Config.Name = NetProtocol.CleanName(Config.Name, NetProtocol.MaxServerNameLength, "Bird Server");
            Config.MaxPlayers = Math.Max(2, Math.Min(16, Config.MaxPlayers));
            if (Config.Mode != MatchMode.FreeRoam)
            {
                Config.MaxPlayers = MatchState.TeamSize(Config.Mode) * 2;
                Config.Pvp = true;
                Match = new MatchState(Config.Mode);
                ArenaRadius = ArenaRules.Radius(Config.Mode); ArenaCeiling = ArenaRules.Ceiling(Config.Mode);
            }
            Config.Id = NetProtocol.NormalizeServerId(Config.Id) ?? NetProtocol.NewServerId();
            _listener = new TcpListener(IPAddress.Any, Config.Port);
            _listener.Start();
            Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            Running = true;
            _acceptThread = new Thread(AcceptLoop) { IsBackground = true, Name = "BirdServer.Accept" };
            _acceptThread.Start();
            if (Config.DiscoveryPort >= 0)
            {
                try
                {
                    _udp = new UdpClient();
                    _udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                    _udp.Client.Bind(new IPEndPoint(IPAddress.Any, Config.DiscoveryPort));
                    DiscoveryPortBound = ((IPEndPoint)_udp.Client.LocalEndPoint).Port;
                    _udpThread = new Thread(DiscoveryLoop) { IsBackground = true, Name = "BirdServer.Discovery" };
                    _udpThread.Start();
                }
                catch (Exception e) { Log.Warn("LAN discovery unavailable: " + e.Message); _udp = null; }
            }
            Log.Info("Server '" + Config.Name + "' (ID " + Config.Id + ") started on TCP " + Port + (Config.Mode != MatchMode.FreeRoam ? ", mode " + Config.Mode : "") + (DiscoveryPortBound > 0 ? ", discovery UDP " + DiscoveryPortBound : ""));
        }

        // =================== players ===================
        public int PlayerCount { get { lock (_connLock) { int n = _host != null ? 1 : 0; foreach (var c in _conns) if (c.Welcomed && c.Alive) n++; return n; } } }

        /// <summary>Hit radius of a player's bird (0.35 m by default; the hummingbird is much smaller).</summary>
        float HitRadiusOf(int id)
        {
            foreach (var p in PlayerInfos) if (p.Id == id) return Math.Max(0.12f, 0.35f * BirdSpecies.Get(p.Bird).HitboxScale);
            return 0.35f;
        }

        public IEnumerable<NetPlayerInfo> PlayerInfos
        {
            get
            {
                var l = new List<NetPlayerInfo>();
                lock (_connLock)
                {
                    if (_host != null) l.Add(_host);
                    foreach (var c in _conns) if (c.Welcomed && c.Alive) l.Add(c.Info);
                }
                return l;
            }
        }

        /// <summary>Latest known state of every player (host included).</summary>
        public List<NetPlayerState> PlayerStates()
        {
            var l = new List<NetPlayerState>();
            if (_host != null && _hostHasState) l.Add(_hostState);
            lock (_connLock) foreach (var c in _conns) if (c.Welcomed && c.Alive && c.HasState) l.Add(c.State);
            return l;
        }

        public bool TryGetState(int id, out NetPlayerState s)
        {
            if (id == HostId && _host != null) { s = _hostState; return _hostHasState; }
            lock (_connLock) foreach (var c in _conns) if (c.Id == id && c.Welcomed) { s = c.State; return c.HasState; }
            s = default(NetPlayerState);
            return false;
        }

        public void AddHost(NetPlayerInfo info)
        {
            info.Id = HostId; info.IsHost = true;
            info.Name = NetProtocol.CleanName(info.Name, NetProtocol.MaxNameLength, "Host");
            _host = info;
            _hadPlayers = true;
            MatchJoin(HostId);
        }

        public NetPlayerInfo HostInfo { get { return _host; } }

        public void SetHostState(NetPlayerState s) { s.Id = HostId; _hostState = s; _hostHasState = true; }

        /// <summary>The host leaves its own server: the server shuts down for everyone.</summary>
        public void HostLeave() { _host = null; Stop("host_left"); }

        // =================== host actions ===================
        public void HostChat(string text)
        {
            if (_host == null) return;
            BroadcastChat(HostId, _host.Name, text);
        }

        public void HostAttack(AttackInfo a, Vector3 pos, Vector3 fwd, float radius)
        {
            _attacks.Add(new NetAttack { PlayerId = HostId, Info = a, Position = pos, Forward = fwd, Radius = radius });
        }

        /// <summary>Host picks up an item (returns false if somebody else was faster).</summary>
        public bool HostPickup(int index) { return GrantPickup(HostId, index); }

        /// <summary>Publishes hits made by NPCs (from NpcManager.NpcHits) to everybody.</summary>
        public void PublishHits(IList<HitResult> hits)
        {
            foreach (var h in hits) { Hits.Add(h); BroadcastHit(h); }
        }

        /// <summary>Called by the host scene before NpcManager.Update: all living players as NPC targets.</summary>
        public void FillNpcTargets(List<NpcTarget> list, float hostVisibility)
        {
            list.Clear();
            foreach (var s in PlayerStates())
                list.Add(new NpcTarget
                {
                    Id = s.Id, Position = s.Position, Radius = 0.3f, Alive = !s.Has(NetPlayerFlags.KnockedOut) && s.Hp > 0,
                    Visibility = s.Id == HostId ? hostVisibility : s.Has(NetPlayerFlags.Ghost) ? 0.25f : 1f,
                    Invulnerable = s.Has(NetPlayerFlags.Dodging),
                });
        }

        // =================== main-thread tick ===================
        public void Tick(float dt)
        {
            NewChat.Clear(); Hits.Clear(); Joined.Clear(); Left.Clear(); Pickups.Clear(); RemoteAttacks.Clear();
            if (!Running) return;
            Inbound m;
            int guard = 0;
            while (guard++ < 4000 && _inbox.TryDequeue(out m))
            {
                try { Handle(m); }
                catch (Exception e) { Log.Warn("Server: bad message from " + (m.C.Endpoint ?? "?") + ": " + e.Message); Drop(m.C, "protocol"); }
            }
            ResolveAttacks();
            TickMatch(dt);

            _playerSnapTimer += dt; _npcSnapTimer += dt; _itemTimer += dt;
            if (_playerSnapTimer >= 1f / NetProtocol.PlayerSnapshotRate) { _playerSnapTimer = 0; SendPlayerSnapshot(); }
            if (_npcSnapTimer >= 1f / NetProtocol.NpcSnapshotRate) { _npcSnapTimer = 0; SendNpcSnapshots(); }
            if (_itemTimer >= NetProtocol.ItemSyncInterval) { _itemTimer = 0; if (Items != null) Broadcast(Wire.Frame(MsgType.ItemState, WriteItemBits)); }

            int count = PlayerCount;
            if (count > 0) { _hadPlayers = true; _emptyTimer = 0; }
            else if (_hadPlayers)
            {
                _emptyTimer += dt;
                if (_emptyTimer >= Config.EmptyShutdownDelay) Stop("empty");
            }
        }

        void Handle(Inbound m)
        {
            var c = m.C;
            if (m.Closed) { Drop(c, "disconnected"); return; }
            if (!c.Alive) return;
            var type = (MsgType)m.Frame[0];
            using (var r = Wire.Reader(m.Frame))
            {
                if (!c.Welcomed)
                {
                    if (type != MsgType.Hello) { Drop(c, "protocol"); return; }
                    HandleHello(c, r);
                    return;
                }
                switch (type)
                {
                    case MsgType.PlayerState:
                        {
                            var s = NetPlayerState.Read(r);
                            s.Id = c.Id;
                            c.State = s; c.HasState = true;
                            break;
                        }
                    case MsgType.Chat:
                        BroadcastChat(c.Id, c.Info.Name, r.ReadString());
                        break;
                    case MsgType.Attack:
                        {
                            var a = NetAttack.Read(r);
                            a.PlayerId = c.Id;
                            a.Sanitize();
                            if (c.HasState && Vector3.Distance(a.Position, c.State.Position) > 8f) a.Position = c.State.Position; // anti-teleport
                            _attacks.Add(a);
                            RemoteAttacks.Add(a);
                            break;
                        }
                    case MsgType.PickupRequest:
                        GrantPickup(c.Id, r.ReadInt32());
                        break;
                    case MsgType.Ping:
                        {
                            long stamp = r.ReadInt64();
                            Send(c, Wire.Frame(MsgType.Pong, w => w.Write(stamp)));
                            break;
                        }
                    case MsgType.Goodbye:
                        Drop(c, "left");
                        break;
                }
            }
        }

        void HandleHello(Conn c, BinaryReader r)
        {
            uint magic = r.ReadUInt32();
            int version = r.ReadInt32();
            if (magic != NetProtocol.Magic) { Reject(c, "protocol"); return; }
            if (version != NetProtocol.Version) { Reject(c, "version"); return; }
            var info = NetPlayerInfo.Read(r);
            if (PlayerCount >= Config.MaxPlayers) { Reject(c, "full"); return; }
            info.Id = _nextId++;
            info.IsHost = false;
            info.Name = UniqueName(info.Name);
            c.Info = info; c.Id = info.Id; c.Welcomed = true;
            var others = new List<NetPlayerInfo>(PlayerInfos);
            Send(c, Wire.Frame(MsgType.Welcome, w =>
            {
                w.Write(NetProtocol.Version); w.Write(info.Id); w.Write(Config.Name); w.Write(Config.MapId); w.Write(Config.Seed);
                w.Write(Config.Pvp); w.Write(Config.MaxPlayers);
                w.Write(TimeOfDay != null ? TimeOfDay() : 0.3f); w.Write(Day != null ? Day() : 1);
                w.Write(others.Count);
                foreach (var p in others) p.Write(w);
                WriteItemBits(w);
                w.Write(Config.Id);
                w.Write((byte)Config.Mode);
                WriteItemTable(w);
            }));
            BroadcastExcept(c, Wire.Frame(MsgType.PlayerJoined, w => info.Write(w)));
            Joined.Add(info);
            _hadPlayers = true;
            MatchJoin(info.Id);
            if (Match != null) Send(c, Wire.Frame(MsgType.MatchState, w => BuildMatchInfo().Write(w)));
            Log.Info("Server: player " + info.Id + " '" + info.Name + "' joined from " + c.Endpoint);
        }

        string UniqueName(string name)
        {
            var taken = new HashSet<string>();
            foreach (var p in PlayerInfos) taken.Add(p.Name.ToLowerInvariant());
            if (!taken.Contains(name.ToLowerInvariant())) return name;
            for (int i = 2; i < 100; i++)
            {
                string n = name.Length > 13 ? name.Substring(0, 13) : name;
                n += "#" + i;
                if (!taken.Contains(n.ToLowerInvariant())) return n;
            }
            return name;
        }

        void Reject(Conn c, string reason)
        {
            Send(c, Wire.Frame(MsgType.Reject, w => w.Write(reason)));
            Close(c);
        }

        void BroadcastChat(int id, string name, string text)
        {
            text = NetProtocol.CleanName(text, NetProtocol.MaxChatLength, "");
            if (text.Length == 0) return;
            NewChat.Add(new ChatMessage { Sender = name, Text = text });
            Broadcast(Wire.Frame(MsgType.Chat, w => { w.Write(id); w.Write(name); w.Write(text); }));
        }

        bool GrantPickup(int playerId, int index)
        {
            if (Items == null || index < 0 || index >= Items.Points.Count || !Items.Points[index].Active) return false;
            Items.Take(index);
            Pickups.Add(new KeyValuePair<int, int>(playerId, index));
            Broadcast(Wire.Frame(MsgType.PickupGranted, w => { w.Write(index); w.Write(playerId); }));
            return true;
        }

        /// <summary>Kind and place of every item. Items are addressed by index, so clients must not rely on their own copy of the world for this:
        /// floating point differs a little between 32-bit, 64-bit and other runtimes.</summary>
        void WriteItemTable(BinaryWriter w)
        {
            int n = Items != null ? Items.Points.Count : 0;
            w.Write(n);
            for (int i = 0; i < n; i++) { var s = Items.Points[i].Spawn; w.Write((byte)s.Kind); w.Write((byte)s.Region); Wire.Write(w, s.Position); }
        }

        void WriteItemBits(BinaryWriter w)
        {
            int n = Items != null ? Items.Points.Count : 0;
            w.Write(n);
            var bits = new byte[(n + 7) / 8];
            for (int i = 0; i < n; i++) if (Items.Points[i].Active) bits[i >> 3] |= (byte)(1 << (i & 7));
            w.Write(bits);
        }

        // =================== combat ===================
        readonly List<CombatTarget> _targets = new List<CombatTarget>();
        readonly List<HitResult> _hitBuf = new List<HitResult>();

        void ResolveAttacks()
        {
            if (_attacks.Count == 0) return;
            var states = PlayerStates();
            foreach (var a in _attacks)
            {
                _targets.Clear(); _hitBuf.Clear();
                if (Match != null && !MatchCanAttack(a.PlayerId)) continue; // between rounds / not in this round
                if (Npcs != null && Match == null) Npcs.GatherTargets(a.Position, 8f, _targets);
                if (Config.Pvp)
                    foreach (var s in states)
                    {
                        if (s.Id == a.PlayerId || s.Has(NetPlayerFlags.KnockedOut) || s.Hp <= 0) continue;
                        if (Match != null && !MatchCanHit(a.PlayerId, s.Id)) continue; // no friendly fire
                        _targets.Add(new CombatTarget
                        {
                            Id = s.Id, IsPlayer = true, Position = s.Position + Vector3.UnitY * 0.2f, Radius = HitRadiusOf(s.Id),
                            Invulnerable = s.Has(NetPlayerFlags.Dodging), Defense = 0.1f,
                        });
                    }
                CombatMath.Resolve(a.PlayerId, a.Position, a.Forward, a.Radius, a.Info, _targets, _rng, _hitBuf);
                for (int i = 0; i < _hitBuf.Count; i++)
                {
                    var h = _hitBuf[i];
                    if (!h.TargetIsPlayer && Npcs != null && h.TargetId >= 0 && h.TargetId < Npcs.Birds.Count)
                        h.KnockedOut = Npcs.ApplyHit(Npcs.Birds[h.TargetId], h);
                    Hits.Add(h);
                    BroadcastHit(h);
                }
            }
            _attacks.Clear();
        }

        void BroadcastHit(HitResult h) { Broadcast(Wire.Frame(MsgType.Hit, w => Wire.WriteHit(w, h))); }

        // =================== snapshots ===================
        void SendPlayerSnapshot()
        {
            var states = PlayerStates();
            if (states.Count == 0) return;
            float tod = TimeOfDay != null ? TimeOfDay() : 0f; int day = Day != null ? Day() : 1;
            Broadcast(Wire.Frame(MsgType.PlayerSnapshot, w =>
            {
                w.Write(tod); w.Write(day);
                w.Write(states.Count);
                foreach (var s in states) s.Write(w);
            }));
        }

        readonly List<NetNpcState> _npcBuf = new List<NetNpcState>();

        void SendNpcSnapshots()
        {
            if (Npcs == null) return;
            List<Conn> conns;
            lock (_connLock) conns = new List<Conn>(_conns);
            float r2 = NetProtocol.NpcSyncRadius * NetProtocol.NpcSyncRadius;
            foreach (var c in conns)
            {
                if (!c.Welcomed || !c.Alive) continue;
                _npcBuf.Clear();
                Vector3 p = c.HasState ? c.State.Position : Vector3.Zero;
                foreach (var b in Npcs.Birds)
                    if (!c.HasState || Vector3.DistanceSquared(b.Position, p) < r2) _npcBuf.Add(NetNpcState.From(b));
                var frame = Wire.Frame(MsgType.NpcSnapshot, w =>
                {
                    w.Write(Npcs.Birds.Count);
                    w.Write(_npcBuf.Count);
                    foreach (var s in _npcBuf) s.Write(w);
                });
                Send(c, frame);
            }
        }

        // =================== sockets ===================
        void AcceptLoop()
        {
            while (Running)
            {
                TcpClient tcp;
                try { tcp = _listener.AcceptTcpClient(); }
                catch { if (!Running) return; continue; }
                try
                {
                    tcp.NoDelay = true;
                    tcp.SendTimeout = 3000;
                    var c = new Conn { Tcp = tcp, Stream = tcp.GetStream(), Endpoint = tcp.Client.RemoteEndPoint != null ? tcp.Client.RemoteEndPoint.ToString() : "?" };
                    lock (_connLock) _conns.Add(c);
                    var t = new Thread(() => ReadLoop(c)) { IsBackground = true, Name = "BirdServer.Read" };
                    t.Start();
                }
                catch (Exception e) { Log.Warn("Server accept failed: " + e.Message); try { tcp.Close(); } catch { } }
            }
        }

        void ReadLoop(Conn c)
        {
            try
            {
                while (c.Alive)
                {
                    var f = Wire.ReadFrame(c.Stream);
                    if (f == null) break;
                    _inbox.Enqueue(new Inbound { C = c, Frame = f });
                }
            }
            catch { }
            _inbox.Enqueue(new Inbound { C = c, Closed = true });
        }

        void DiscoveryLoop()
        {
            var any = new IPEndPoint(IPAddress.Any, 0);
            while (Running && _udp != null)
            {
                try
                {
                    var from = any;
                    byte[] req = _udp.Receive(ref from);
                    if (req.Length < NetProtocol.DiscoveryRequest.Length) continue;
                    bool ok = true;
                    for (int i = 0; i < NetProtocol.DiscoveryRequest.Length; i++) if (req[i] != NetProtocol.DiscoveryRequest[i]) { ok = false; break; }
                    if (!ok) continue;
                    byte[] reply = BuildInfo();
                    _udp.Send(reply, reply.Length, from);
                }
                catch { if (!Running) return; }
            }
        }

        /// <summary>The LAN discovery reply (public for tests).</summary>
        public byte[] BuildInfo()
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms, Encoding.UTF8))
            {
                w.Write(NetProtocol.DiscoveryReplyTag);
                w.Write(NetProtocol.Version);
                w.Write(Config.Name); w.Write(Config.MapId);
                w.Write(PlayerCount); w.Write(Config.MaxPlayers);
                w.Write(Port); w.Write(Config.Pvp);
                w.Write(_host != null ? _host.Name : "");
                w.Write(Config.Id);
                w.Write((byte)Config.Mode);
                w.Flush();
                _infoCache = ms.ToArray();
                return _infoCache;
            }
        }

        void Send(Conn c, byte[] frame)
        {
            if (!c.Alive) return;
            try { lock (c.SendLock) c.Stream.Write(frame, 0, frame.Length); }
            catch { c.Alive = false; _inbox.Enqueue(new Inbound { C = c, Closed = true }); }
        }

        void Broadcast(byte[] frame) { BroadcastExcept(null, frame); }

        void BroadcastExcept(Conn except, byte[] frame)
        {
            List<Conn> conns;
            lock (_connLock) conns = new List<Conn>(_conns);
            foreach (var c in conns) if (c != except && c.Welcomed && c.Alive) Send(c, frame);
        }

        void Drop(Conn c, string reason)
        {
            bool wasPlayer;
            lock (_connLock)
            {
                if (!_conns.Contains(c)) return;
                _conns.Remove(c);
                wasPlayer = c.Welcomed;
            }
            c.Alive = false;
            Close(c);
            if (wasPlayer)
            {
                Left.Add(c.Info);
                MatchLeave(c.Id);
                Broadcast(Wire.Frame(MsgType.PlayerLeft, w => { w.Write(c.Id); w.Write(reason ?? ""); }));
                Log.Info("Server: player " + c.Id + " '" + c.Info.Name + "' left (" + reason + ")");
            }
        }

        static void Close(Conn c)
        {
            c.Alive = false;
            try { c.Stream.Close(); } catch { }
            try { c.Tcp.Close(); } catch { }
        }

        /// <summary>Stops the server: every client gets a Shutdown message with the reason, then sockets close.</summary>
        public void Stop(string reason)
        {
            if (!Running) return;
            StopReason = reason;
            try { Broadcast(Wire.Frame(MsgType.Shutdown, w => w.Write(reason ?? ""))); } catch { }
            Running = false;
            List<Conn> conns;
            lock (_connLock) { conns = new List<Conn>(_conns); _conns.Clear(); }
            foreach (var c in conns) Close(c);
            try { _listener.Stop(); } catch { }
            try { if (_udp != null) _udp.Close(); } catch { }
            _udp = null;
            Log.Info("Server stopped (" + reason + ")");
        }

        public void Dispose() { Stop("shutdown"); }
    }
}

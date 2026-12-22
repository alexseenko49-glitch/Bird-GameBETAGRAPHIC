using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Numerics;
using System.Threading;
using BirdGame.Gameplay;
using BirdGame.Net;
using BirdGame.World;
using Xunit;

namespace BirdGame.Tests
{
    /// <summary>Real TCP/UDP loopback tests: one in-process server + two clients.</summary>
    public class MultiplayerTests
    {
        sealed class Collected
        {
            public readonly List<ChatMessage> Chat = new List<ChatMessage>();
            public readonly List<HitResult> Hits = new List<HitResult>();
            public readonly List<NetPlayerInfo> Joined = new List<NetPlayerInfo>();
            public readonly List<NetPlayerInfo> Left = new List<NetPlayerInfo>();
            public readonly List<KeyValuePair<int, int>> Pickups = new List<KeyValuePair<int, int>>();
            public bool NpcSnapshot;
        }

        static GameServer StartServer(bool pvp = true, int discovery = -1, float emptyDelay = 0.3f)
        {
            var s = new GameServer(new ServerConfig { Name = "Test Forest", MapId = "snowy_fall", Seed = 77, Port = 0, DiscoveryPort = discovery, Pvp = pvp, MaxPlayers = 4, EmptyShutdownDelay = emptyDelay });
            s.Start();
            return s;
        }

        static GameClient Join(GameServer s, string name, string bird = "parrot")
        {
            var c = new GameClient(new NetPlayerInfo { Name = name, Bird = bird, Cosmetics = { "color_golden" } });
            // the server handles messages in Tick (host main thread): tick it while Connect blocks for the Welcome
            bool done = false;
            var t = new Thread(() => { while (!done) { s.Tick(0.02f); Thread.Sleep(5); } });
            t.Start();
            bool ok = c.Connect("127.0.0.1", s.Port, 3000);
            done = true; t.Join();
            Assert.True(ok, "connect failed: " + c.Reason);
            return c;
        }

        /// <summary>Ticks the server and polls the clients until the condition holds (or 3 s pass).</summary>
        static bool Pump(GameServer s, GameClient[] clients, Collected[] got, Func<bool> until, int ms = 3000)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < ms)
            {
                if (s != null) s.Tick(0.02f);
                for (int i = 0; i < clients.Length; i++)
                {
                    var c = clients[i];
                    if (c == null) continue;
                    c.Poll(0.02f);
                    var g = got[i];
                    g.Chat.AddRange(c.NewChat); g.Hits.AddRange(c.Hits); g.Joined.AddRange(c.Joined); g.Left.AddRange(c.Left); g.Pickups.AddRange(c.Pickups);
                    if (c.NpcsUpdated) g.NpcSnapshot = true;
                }
                if (until()) return true;
                Thread.Sleep(10);
            }
            return until();
        }

        static NetPlayerState State(Vector3 p, float yaw = 0) { return new NetPlayerState { Position = p, Yaw = yaw, Hp = 100, MaxHp = 100 }; }

        [Fact]
        public void TwoClientsJoinSyncAndChat()
        {
            using (var s = StartServer())
            {
                s.AddHost(new NetPlayerInfo { Name = "Host", Bird = "eagle" });
                s.SetHostState(State(new Vector3(5, 0, 5)));
                var a = Join(s, "Alice", "falcon");
                var got = new[] { new Collected(), new Collected() };
                Assert.True(Pump(s, new[] { a, null }, got, () => s.PlayerCount == 2));
                Assert.Equal("snowy_fall", a.MapId);
                Assert.Equal(77, a.Seed);
                Assert.True(a.Players.ContainsKey(GameServer.HostId)); // the host was listed in Welcome
                Assert.False(a.Players.ContainsKey(a.LocalId)); // Players holds only the other players
                var b = Join(s, "Alice", "penguin"); // duplicate name gets a suffix
                var both = new[] { a, b };
                Assert.True(Pump(s, both, got, () => got[0].Joined.Count == 1));
                Assert.Equal("Alice#2", got[0].Joined[0].Name);
                Assert.Equal("penguin", got[0].Joined[0].Bird);
                Assert.Equal(3, s.PlayerCount);
                Assert.NotEqual(a.LocalId, b.LocalId);

                // state sync: A moves, B sees it (interpolated)
                a.SendState(State(new Vector3(10, 2, -3), 1f));
                Assert.True(Pump(s, both, got, () => b.Players.ContainsKey(a.LocalId) && b.Players[a.LocalId].HasState && b.Players[a.LocalId].Latest.Position.X == 10f));
                Assert.Equal(1f, b.Players[a.LocalId].Latest.Yaw, 3);
                Assert.Equal(new[] { "color_golden" }, b.Players[a.LocalId].Info.Cosmetics);
                Assert.True(b.Players[GameServer.HostId].HasState);

                // chat goes to everybody (host included)
                a.SendChat("  hello birds  ");
                Assert.True(Pump(s, both, got, () => got[1].Chat.Count >= 1 && got[0].Chat.Count >= 1));
                Assert.Equal("hello birds", got[1].Chat[0].Text);
                Assert.Equal("Alice", got[1].Chat[0].Sender);
                s.HostChat("welcome!");
                Assert.True(Pump(s, both, got, () => got[1].Chat.Count >= 2));
                Assert.Equal("Host", got[1].Chat[1].Sender);

                // B leaves: A is told
                b.Leave();
                Assert.True(Pump(s, new[] { a, null }, got, () => got[0].Left.Count == 1));
                Assert.Equal(2, s.PlayerCount);
                a.Leave();
            }
        }

        [Fact]
        public void ServerResolvesPvpDamage()
        {
            using (var s = StartServer(pvp: true))
            {
                var a = Join(s, "A"); var b = Join(s, "B");
                var both = new[] { a, b };
                var got = new[] { new Collected(), new Collected() };
                a.SendState(State(Vector3.Zero, 0f));
                b.SendState(State(new Vector3(0, 0, 1.1f)));
                Assert.True(Pump(s, both, got, () => s.PlayerStates().Count == 2));
                var atk = new AttackInfo { Kind = AttackKind.Peck, Damage = 12, Range = 1f, ArcCos = 0.3f, Knockback = 4, CritChance = 0, CritMultiplier = 1.6f };
                a.SendAttack(atk, Vector3.Zero, Vector3.UnitZ, 0.3f);
                Assert.True(Pump(s, both, got, () => got[1].Hits.Count > 0));
                var h = got[1].Hits[0];
                Assert.True(h.TargetIsPlayer);
                Assert.Equal(b.LocalId, h.TargetId);
                Assert.Equal(a.LocalId, h.AttackerId);
                Assert.InRange(h.Damage, 10f, 12f); // 10 % player defense
                // a cheating client cannot send absurd damage
                atk.Damage = 99999;
                a.SendAttack(atk, Vector3.Zero, Vector3.UnitZ, 0.3f);
                Assert.True(Pump(s, both, got, () => got[1].Hits.Count > 1));
                Assert.True(got[1].Hits[1].Damage <= 120f);
                // dodging players are not hit
                var dodge = State(new Vector3(0, 0, 1.1f)); dodge.Flags = NetPlayerFlags.Dodging;
                b.SendState(dodge);
                Pump(s, both, got, () => false, 200);
                a.SendAttack(atk, Vector3.Zero, Vector3.UnitZ, 0.3f);
                Pump(s, both, got, () => false, 300);
                Assert.Equal(2, got[1].Hits.Count);
                a.Leave(); b.Leave();
            }
        }

        [Fact]
        public void PvpOffAndNpcCombatOnTheServer()
        {
            using (var s = StartServer(pvp: false))
            {
                var npcs = new NpcManager(new FlatWorld(), 9);
                s.Npcs = npcs;
                var target = npcs.Birds[3];
                var a = Join(s, "A"); var b = Join(s, "B");
                var both = new[] { a, b };
                var got = new[] { new Collected(), new Collected() };
                a.SendState(State(target.Position - new Vector3(0, 0, 1f)));
                b.SendState(State(target.Position + new Vector3(0, 0, 0.5f)));
                Assert.True(Pump(s, both, got, () => s.PlayerStates().Count == 2 && got[0].NpcSnapshot));
                float hp = target.Hp;
                var atk = new AttackInfo { Kind = AttackKind.Charged, Damage = 8, Range = 1.2f, ArcCos = 0.1f, Knockback = 4, CritChance = 0, CritMultiplier = 1.6f };
                a.SendAttack(atk, target.Position - new Vector3(0, 0, 1f), Vector3.UnitZ, 0.3f);
                Assert.True(Pump(s, both, got, () => got[0].Hits.Count > 0 && got[1].Hits.Count > 0));
                Assert.All(got[1].Hits, h => Assert.False(h.TargetIsPlayer)); // PvP off: B is not hurt
                Assert.Contains(got[0].Hits, h => !h.TargetIsPlayer && h.TargetId == target.Index);
                Assert.True(target.Hp < hp); // damage applied on the host's NPC
                a.Leave(); b.Leave();
            }
        }

        [Fact]
        public void ItemsArePickedUpOnce()
        {
            using (var s = StartServer())
            {
                s.Items = new ResourceField(new[] { new ResourceSpawn { Kind = ResourceKind.Berries, Position = Vector3.Zero }, new ResourceSpawn { Kind = ResourceKind.Seeds, Position = Vector3.One } });
                var a = Join(s, "A"); var b = Join(s, "B");
                Assert.Equal(new[] { true, true }, a.ItemActive);
                Assert.Equal(2, a.ItemSpawns.Count); // the host's item list, so an index means the same thing on every PC
                Assert.Equal(ResourceKind.Seeds, a.ItemSpawns[1].Kind); Assert.Equal(Vector3.One, a.ItemSpawns[1].Position);
                var both = new[] { a, b };
                var got = new[] { new Collected(), new Collected() };
                a.RequestPickup(1);
                b.RequestPickup(1);
                Assert.True(Pump(s, both, got, () => got[0].Pickups.Count >= 1 && got[1].Pickups.Count >= 1));
                Pump(s, both, got, () => false, 200);
                Assert.Single(got[1].Pickups); // only one of them got it
                Assert.False(b.ItemActive[1]);
                Assert.False(s.Items.Points[1].Active);
                Assert.True(s.Items.Points[0].Active);
                a.Leave(); b.Leave();
            }
        }

        [Fact]
        public void HostLeavingShutsTheServerDown()
        {
            var s = StartServer();
            s.AddHost(new NetPlayerInfo { Name = "Host", Bird = "parrot" });
            var a = Join(s, "A"); var b = Join(s, "B");
            var both = new[] { a, b };
            var got = new[] { new Collected(), new Collected() };
            Pump(s, both, got, () => s.PlayerCount == 3);
            s.HostLeave();
            Assert.False(s.Running);
            Assert.True(Pump(null, both, got, () => a.Status == ClientStatus.Disconnected && b.Status == ClientStatus.Disconnected));
            Assert.Equal("host_left", a.Reason);
            // the port is free again
            var again = new GameClient(new NetPlayerInfo { Name = "late", Bird = "parrot" });
            Assert.False(again.Connect("127.0.0.1", s.Port, 1000));
        }

        [Fact]
        public void ServerStopsWhenNoPlayersAreLeft()
        {
            var s = StartServer(emptyDelay: 0.2f);
            var a = Join(s, "A"); var b = Join(s, "B");
            var got = new[] { new Collected(), new Collected() };
            Pump(s, new[] { a, b }, got, () => s.PlayerCount == 2);
            a.Leave(); b.Leave();
            Assert.True(Pump(s, new GameClient[0], new Collected[0], () => !s.Running));
            Assert.Equal("empty", s.StopReason);
        }

        [Fact]
        public void FullServerAndWrongVersionAreRejected()
        {
            using (var s = StartServer())
            {
                var clients = new List<GameClient>();
                for (int i = 0; i < 4; i++) clients.Add(Join(s, "P" + i));
                Pump(s, new GameClient[0], new Collected[0], () => s.PlayerCount == 4);
                var fifth = new GameClient(new NetPlayerInfo { Name = "Fifth", Bird = "parrot" });
                Thread t = new Thread(() => { var sw = Stopwatch.StartNew(); while (sw.ElapsedMilliseconds < 3000 && fifth.Status == ClientStatus.Connecting) { s.Tick(0.02f); Thread.Sleep(10); } });
                t.Start();
                Assert.False(fifth.Connect("127.0.0.1", s.Port, 3000));
                t.Join();
                Assert.Equal(ClientStatus.Rejected, fifth.Status);
                Assert.Equal("full", fifth.Reason);

                // raw socket with a wrong protocol version
                using (var tcp = new TcpClient("127.0.0.1", s.Port))
                {
                    var st = tcp.GetStream();
                    var hello = Wire.Frame(MsgType.Hello, w => { w.Write(NetProtocol.Magic); w.Write(NetProtocol.Version + 100); new NetPlayerInfo { Name = "old", Bird = "parrot" }.Write(w); });
                    st.Write(hello, 0, hello.Length);
                    byte[] reply = null;
                    var reader = new Thread(() => { try { reply = Wire.ReadFrame(st); } catch { } });
                    reader.Start();
                    var sw = Stopwatch.StartNew();
                    while (reader.IsAlive && sw.ElapsedMilliseconds < 3000) { s.Tick(0.02f); Thread.Sleep(10); }
                    Assert.NotNull(reply);
                    Assert.Equal((byte)MsgType.Reject, reply[0]);
                    using (var r = Wire.Reader(reply)) Assert.Equal("version", r.ReadString());
                }
                foreach (var c in clients) c.Leave();
            }
        }

        [Fact]
        public void LanDiscoveryFindsTheServer()
        {
            using (var s = StartServer(discovery: 0))
            {
                s.AddHost(new NetPlayerInfo { Name = "Host", Bird = "parrot" });
                Assert.True(s.DiscoveryPortBound > 0);
                using (var lan = new LanDiscovery(s.DiscoveryPortBound))
                {
                    lan.Refresh();
                    var sw = Stopwatch.StartNew();
                    while (lan.Servers.Count == 0 && sw.ElapsedMilliseconds < 3000) Thread.Sleep(20);
                    var list = lan.Servers;
                    Assert.NotEmpty(list);
                    var info = list[0];
                    Assert.Equal("Test Forest", info.Name);
                    Assert.Equal("snowy_fall", info.MapId);
                    Assert.Equal(s.Port, info.Port);
                    Assert.Equal(1, info.Players);
                    Assert.True(info.Compatible);
                    Assert.Equal("Host", info.HostName);
                }
            }
        }

        [Fact]
        public void ServerIdIsRandomReadableAndTravelsInWelcomeAndDiscovery()
        {
            // format: XXXX-XXXX from the unambiguous alphabet, different every time
            var ids = new System.Collections.Generic.HashSet<string>();
            for (int i = 0; i < 200; i++)
            {
                string id = NetProtocol.NewServerId();
                Assert.Matches("^[A-HJKMNP-Z2-9]{4}-[A-HJKMNP-Z2-9]{4}$", id);
                Assert.Equal(id, NetProtocol.NormalizeServerId(id));
                ids.Add(id);
            }
            Assert.True(ids.Count >= 199);
            // typed spellings
            Assert.Equal("K7QF-M2XA", NetProtocol.NormalizeServerId(" k7qf m2xa "));
            Assert.Equal("K7QF-M2XA", NetProtocol.NormalizeServerId("K7QFM2XA"));
            Assert.Equal("K7QF-M2XA", NetProtocol.NormalizeServerId("#k7qf-m2xa"));
            Assert.Null(NetProtocol.NormalizeServerId("192.168.1.20:47777"));
            Assert.Null(NetProtocol.NormalizeServerId("K7QF-M2X"));   // too short
            Assert.Null(NetProtocol.NormalizeServerId("K7QF-M2X0"));  // 0 is not in the alphabet
            Assert.Null(NetProtocol.NormalizeServerId(""));

            using (var s = StartServer(discovery: 0))
            {
                Assert.NotNull(NetProtocol.NormalizeServerId(s.Config.Id)); // generated on Start
                s.AddHost(new NetPlayerInfo { Name = "Host", Bird = "parrot" });
                var a = Join(s, "Alice", "falcon");
                var got = new[] { new Collected() };
                Assert.True(Pump(s, new[] { a }, got, () => s.PlayerCount == 2));
                Assert.Equal(s.Config.Id, a.ServerId);
                using (var lan = new LanDiscovery(s.DiscoveryPortBound))
                {
                    lan.Refresh();
                    var sw = Stopwatch.StartNew();
                    while (lan.Find(s.Config.Id.ToLowerInvariant()) == null && sw.ElapsedMilliseconds < 3000) Thread.Sleep(20);
                    var f = lan.Find(s.Config.Id.Replace("-", ""));
                    Assert.NotNull(f);
                    Assert.Equal(s.Port, f.Port);
                    Assert.Equal(s.Config.Id, f.Id);
                }
                var byId = LanDiscovery.FindById(s.Config.Id, 3000, s.DiscoveryPortBound);
                Assert.NotNull(byId);
                Assert.Equal(s.Port, byId.Port);
                Assert.Null(LanDiscovery.FindById("ZZZZ-ZZZZ", 600, s.DiscoveryPortBound));
                a.Leave();
            }
            // a fixed ID from the config is kept (normalized)
            using (var s2 = new GameServer(new ServerConfig { Port = 0, DiscoveryPort = -1, Id = "abcd efgh" }))
            {
                s2.Start();
                Assert.Equal("ABCD-EFGH", s2.Config.Id);
            }
        }

        [Fact]
        public void AddressParsingAndLaunchArgs()
        {
            string h; int p;
            Assert.True(GameClient.ParseAddress("192.168.1.20", out h, out p)); Assert.Equal("192.168.1.20", h); Assert.Equal(47777, p);
            Assert.True(GameClient.ParseAddress(" 10.0.0.5:5000 ", out h, out p)); Assert.Equal("10.0.0.5", h); Assert.Equal(5000, p);
            Assert.True(GameClient.ParseAddress("[::1]:4000", out h, out p)); Assert.Equal("::1", h); Assert.Equal(4000, p);
            Assert.False(GameClient.ParseAddress("", out h, out p));
            Assert.False(GameClient.ParseAddress("host:abc", out h, out p));
            Assert.Equal("Bird", NetProtocol.CleanName("   ", 16, "Bird"));
            Assert.Equal(16, NetProtocol.CleanName(new string('x', 40), 16, "Bird").Length);
            Assert.True(MultiplayerConfig.ServersAvailable);
            Assert.False(MultiplayerConfig.VoiceChatEnabled);
        }

        [Fact]
        public void NpcStatePacksAndUnpacks()
        {
            var b = new NpcBird { Index = 7, Def = NpcSpeciesDef.Get("hawk"), Position = new Vector3(1, 2, 3), Yaw = 2.5f, State = NpcState.Attack, Flapping = true, Hp = 30, MaxHp = 65, Bank = 0.4f, Pitch = -0.2f };
            var st = NetNpcState.From(b);
            var ms = new MemoryStream();
            var w = new BinaryWriter(ms); st.Write(w); w.Flush();
            ms.Position = 0;
            var r = NetNpcState.Read(new BinaryReader(ms));
            var c = new NpcBird { Def = b.Def, MaxHp = 65 };
            r.ApplyTo(c);
            Assert.Equal(b.Position, c.Position);
            Assert.Equal(2.5f, c.Yaw, 3);
            Assert.Equal(NpcState.Attack, c.State);
            Assert.True(c.Flapping);
            Assert.InRange(c.Hp, 29.5f, 30.5f);
            Assert.Equal(0.4f, c.Bank, 2);
        }
    }
}

using System.Globalization;
using BirdGame.Common;
using BirdGame.Core;
using BirdGame.Gameplay;
using BirdGame.World;

namespace BirdGame.Net
{
    /// <summary>
    /// What the next GameScene should do on the network: host a server (Server set) or join one (Address/Port set).
    /// Created by HostSetupScene / ServerBrowserScene, or from the command line:
    /// --set mp=host [--set servername=.. --set maxplayers=.. --set pvp=0 --set port=..]
    /// --set mp=join:127.0.0.1:47777, --set mpname=NAME.
    /// </summary>
    public sealed class NetLaunch
    {
        public bool Host;
        public ServerConfig Server;
        public string Address;
        public int Port = NetProtocol.DefaultPort;

        public string Describe() { return Host ? "host '" + Server.Name + "' on " + Server.Port : "join " + Address + ":" + Port; }

        public static NetLaunch HostServer(string name, string mapId, int maxPlayers, bool pvp, int port, MatchMode mode = MatchMode.FreeRoam)
        {
            var info = MapCatalog.Get(mapId) ?? MapCatalog.All[0];
            return new NetLaunch
            {
                Host = true,
                Server = new ServerConfig
                {
                    Name = NetProtocol.CleanName(name, NetProtocol.MaxServerNameLength, "Bird Server"),
                    MapId = info.Id, Seed = info.DefaultSeed, MaxPlayers = maxPlayers, Pvp = pvp, Port = port, Mode = mode,
                },
            };
        }

        /// <summary>--set mode=ranked5v5 | 5v5 | duel (anything else = free roam).</summary>
        public static MatchMode ParseMode(string s)
        {
            s = (s ?? "").ToLowerInvariant();
            if (s == "ranked5v5" || s == "5v5" || s == "ranked" || s == "5x5") return MatchMode.Ranked5v5;
            if (s == "duel") return MatchMode.Duel;
            return MatchMode.FreeRoam;
        }

        public static NetLaunch Join(string address, int port) { return new NetLaunch { Address = address, Port = port }; }

        public static NetLaunch FromArgs(GameArgs a, MultiplayerSettings ms, string mapId)
        {
            string mp = a.Get("mp");
            if (string.IsNullOrEmpty(mp)) return null;
            if (mp == "host")
            {
                int max, port;
                if (!int.TryParse(a.Get("maxplayers", ""), NumberStyles.Integer, CultureInfo.InvariantCulture, out max)) max = ms != null ? ms.MaxPlayers : 8;
                if (!int.TryParse(a.Get("port", ""), NumberStyles.Integer, CultureInfo.InvariantCulture, out port)) port = ms != null ? ms.Port : NetProtocol.DefaultPort;
                string name = a.Get("servername", ms != null && !string.IsNullOrEmpty(ms.ServerName) ? ms.ServerName : "Bird Server");
                var hl = HostServer(name, mapId, max, a.Get("pvp") != "0", port, ParseMode(a.Get("mode")));
                if (a.Has("serverid")) hl.Server.Id = a.Get("serverid"); // fixed ID for tests (normalized in GameServer.Start)
                return hl;
            }
            if (mp.StartsWith("join"))
            {
                string addr = mp.Length > 5 ? mp.Substring(5) : "127.0.0.1";
                string host; int p;
                string id = NetProtocol.NormalizeServerId(addr);
                if (id != null)
                {
                    // mp=join:K7QF-M2XA — find the server with this ID on the LAN
                    int dport;
                    if (!int.TryParse(a.Get("discoveryport", ""), NumberStyles.Integer, CultureInfo.InvariantCulture, out dport)) dport = NetProtocol.DiscoveryPort;
                    var found = LanDiscovery.FindById(id, 4000, dport);
                    if (found != null) { Log.Info("Server ID " + id + " found at " + found.Endpoint); return Join(found.Address, found.Port); }
                    Log.Warn("Server ID " + id + " not found on the LAN");
                    return Join("127.0.0.1", NetProtocol.DefaultPort);
                }
                if (!GameClient.ParseAddress(addr, out host, out p)) { host = "127.0.0.1"; p = NetProtocol.DefaultPort; }
                return Join(host, p);
            }
            Log.Warn("Unknown --set mp=" + mp + " (use host or join:IP[:PORT])");
            return null;
        }
    }
}

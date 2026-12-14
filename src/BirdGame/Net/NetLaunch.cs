using System.Globalization;
using BirdGame.Common;
using BirdGame.Core;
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

        public static NetLaunch HostServer(string name, string mapId, int maxPlayers, bool pvp, int port)
        {
            var info = MapCatalog.Get(mapId) ?? MapCatalog.All[0];
            return new NetLaunch
            {
                Host = true,
                Server = new ServerConfig
                {
                    Name = NetProtocol.CleanName(name, NetProtocol.MaxServerNameLength, "Bird Server"),
                    MapId = info.Id, Seed = info.DefaultSeed, MaxPlayers = maxPlayers, Pvp = pvp, Port = port,
                },
            };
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
                return HostServer(name, mapId, max, a.Get("pvp") != "0", port);
            }
            if (mp.StartsWith("join"))
            {
                string addr = mp.Length > 5 ? mp.Substring(5) : "127.0.0.1";
                string host; int p;
                if (!GameClient.ParseAddress(addr, out host, out p)) { host = "127.0.0.1"; p = NetProtocol.DefaultPort; }
                return Join(host, p);
            }
            Log.Warn("Unknown --set mp=" + mp + " (use host or join:IP[:PORT])");
            return null;
        }
    }
}

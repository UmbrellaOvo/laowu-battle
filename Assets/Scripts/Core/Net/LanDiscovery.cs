using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace LaoWu.Core.Net
{
    public struct RoomInfo
    {
        public string RoomName;
        public string HostName;
        public string Address;
        public int PlayerCount;
        public int MaxPlayers;
        public int TcpPort;

        public string Label
        {
            get
            {
                return RoomName + " · 房主 " + HostName + " (" + PlayerCount + "/" + MaxPlayers + ") " + Address + ":" + TcpPort;
            }
        }
    }

    /// <summary>Listens for LAN discovery broadcasts on a UDP port and replies with room info.</summary>
    public sealed class LanDiscoveryServer : IDisposable
    {
        public const int DefaultPort = 47779;
        internal static readonly byte[] RequestMagic = Encoding.ASCII.GetBytes("LAOWU_DISCOVER_V1");

        private readonly UdpClient _udp;
        private readonly Thread _thread;
        private volatile bool _running = true;
        private readonly Func<byte[]> _builder;

        public LanDiscoveryServer(int port, Func<byte[]> builder)
        {
            _builder = builder;
            _udp = new UdpClient(new IPEndPoint(IPAddress.Any, port));
            _thread = new Thread(Loop) { IsBackground = true, Name = "LaoWuDiscovery" };
            _thread.Start();
        }

        private void Loop()
        {
            var ep = new IPEndPoint(IPAddress.Any, 0);
            while (_running)
            {
                byte[] data;
                try { data = _udp.Receive(ref ep); }
                catch { if (!_running) break; continue; }
                if (data == null || data.Length != RequestMagic.Length) continue;
                bool match = true;
                for (int i = 0; i < RequestMagic.Length; i++) if (data[i] != RequestMagic[i]) { match = false; break; }
                if (!match) continue;
                try
                {
                    byte[] resp = _builder();
                    _udp.Send(resp, resp.Length, ep);
                }
                catch { }
            }
        }

        public void Dispose()
        {
            _running = false;
            try { _udp.Close(); } catch { }
        }
    }

    /// <summary>Finds rooms on the local network by sending a broadcast request and collecting replies.</summary>
    public static class LanDiscoveryClient
    {
        private static readonly byte[] ResponseMagic = BuildMagic("LAOWU_ROOM_V1");

        private static byte[] BuildMagic(string s)
        {
            byte[] m = new byte[16];
            byte[] b = Encoding.ASCII.GetBytes(s);
            Buffer.BlockCopy(b, 0, m, 0, Math.Min(16, b.Length));
            return m;
        }

        public static List<RoomInfo> Scan(int discoveryPort = LanDiscoveryServer.DefaultPort, int timeoutMs = 700)
        {
            var rooms = new List<RoomInfo>();
            var seen = new HashSet<string>();
            using (var udp = new UdpClient())
            {
                udp.EnableBroadcast = true;
                try { udp.Send(LanDiscoveryServer.RequestMagic, LanDiscoveryServer.RequestMagic.Length, new IPEndPoint(IPAddress.Broadcast, discoveryPort)); } catch { }
                try { udp.Send(LanDiscoveryServer.RequestMagic, LanDiscoveryServer.RequestMagic.Length, new IPEndPoint(IPAddress.Loopback, discoveryPort)); } catch { }

                var sw = Stopwatch.StartNew();
                while (sw.ElapsedMilliseconds < timeoutMs)
                {
                    int remaining = timeoutMs - (int)sw.ElapsedMilliseconds;
                    if (remaining <= 0) break;
                    try { udp.Client.ReceiveTimeout = remaining; } catch { break; }
                    var ep = new IPEndPoint(IPAddress.Any, 0);
                    byte[] data;
                    try { data = udp.Receive(ref ep); }
                    catch (SocketException se)
                    {
                        if (se.SocketErrorCode == SocketError.TimedOut || se.SocketErrorCode == SocketError.WouldBlock) break;
                        continue;
                    }
                    catch { break; }

                    RoomInfo? info = ParseResponse(data, ep.Address.ToString());
                    if (info.HasValue)
                    {
                        string key = info.Value.Address + ":" + info.Value.TcpPort;
                        if (seen.Add(key)) rooms.Add(info.Value);
                    }
                }
            }
            rooms.Sort((a, b) => string.CompareOrdinal(a.RoomName, b.RoomName));
            return rooms;
        }

        public static byte[] BuildResponse(string roomName, string hostName, int playerCount, int maxPlayers, int tcpPort)
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write(ResponseMagic);
                NetIO.WriteString(w, roomName);
                NetIO.WriteString(w, hostName);
                w.Write(playerCount);
                w.Write(maxPlayers);
                w.Write(tcpPort);
                return ms.ToArray();
            }
        }

        public static RoomInfo? ParseResponse(byte[] data, string address)
        {
            if (data == null || data.Length < 16) return null;
            for (int i = 0; i < 16; i++) if (data[i] != ResponseMagic[i]) return null;
            try
            {
                using (var r = new BinaryReader(new MemoryStream(data, 16, data.Length - 16)))
                {
                    var info = new RoomInfo
                    {
                        RoomName = NetIO.ReadString(r),
                        HostName = NetIO.ReadString(r),
                        PlayerCount = r.ReadInt32(),
                        MaxPlayers = r.ReadInt32(),
                        TcpPort = r.ReadInt32(),
                        Address = address
                    };
                    return info;
                }
            }
            catch
            {
                return null;
            }
        }
    }
}

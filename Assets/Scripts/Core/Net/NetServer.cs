using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace LaoWu.Core.Net
{
    /// <summary>
    /// LAN room host: TCP control channel (lobby / start / events / result),
    /// UDP input intake and snapshot broadcast. Thread-safe; UI polls LobbyVersion / HostNotices.
    /// </summary>
    public sealed class NetServer : IDisposable
    {
        private sealed class ClientConn
        {
            public int Slot;
            public string Name;
            public uint Token;
            public TcpClient Tcp;
            public NetworkStream Stream;
            public readonly object SendLock = new object();
            public IPEndPoint UdpEndPoint;
            public bool HasInput;
            public InputCommand LatestInput;
            public ushort LastSeq;
            public volatile bool Closed;
        }

        public const int DefaultTcpPort = 47777;

        public int TcpPort { get; }
        public int UdpPort { get; }
        public string RoomName { get; }
        public string HostName { get; }
        public int MaxPlayers { get; } = NetMsg.MaxPlayers;
        public int LobbyVersion { get; private set; }
        public bool MatchStarted { get; private set; }
        public readonly ConcurrentQueue<string> HostNotices = new ConcurrentQueue<string>();

        private readonly object _lock = new object();
        private readonly List<ClientConn> _clients = new List<ClientConn>();
        private readonly HashSet<int> _goneSlots = new HashSet<int>();
        private readonly TcpListener _listener;
        private readonly UdpClient _udpRecv;
        private readonly UdpClient _udpSend;
        private readonly LanDiscoveryServer _discovery;
        private readonly Thread _acceptThread;
        private readonly Thread _udpThread;
        private volatile bool _running = true;
        private uint _nextToken = 1000;
        private ushort _snapId;

        public NetServer(string roomName, string hostName, int tcpPort = DefaultTcpPort, int udpPort = -1, int discoveryPort = -1, bool enableDiscovery = true)
        {
            RoomName = string.IsNullOrEmpty(roomName) ? "老吴房间" : roomName;
            HostName = string.IsNullOrEmpty(hostName) ? "房主" : hostName;
            TcpPort = tcpPort;
            UdpPort = udpPort > 0 ? udpPort : tcpPort + 1;
            try
            {
                _udpRecv = new UdpClient(new IPEndPoint(IPAddress.Any, UdpPort));
                _udpSend = new UdpClient(new IPEndPoint(IPAddress.Any, 0));
                _listener = new TcpListener(IPAddress.Any, TcpPort);
                _listener.Start();
            }
            catch (Exception e)
            {
                try { _udpRecv?.Close(); } catch { }
                try { _udpSend?.Close(); } catch { }
                try { _listener?.Stop(); } catch { }
                throw new IOException("无法监听端口 " + TcpPort + "/" + UdpPort + "：" + (e.InnerException != null ? e.InnerException.Message : e.Message));
            }

            if (enableDiscovery)
            {
                int dp = discoveryPort > 0 ? discoveryPort : LanDiscoveryServer.DefaultPort;
                try { _discovery = new LanDiscoveryServer(dp, BuildDiscoveryResponse); }
                catch { _discovery = null; }
            }

            _acceptThread = new Thread(AcceptLoop) { IsBackground = true, Name = "LaoWuAccept" };
            _acceptThread.Start();
            _udpThread = new Thread(UdpRecvLoop) { IsBackground = true, Name = "LaoWuUdp" };
            _udpThread.Start();
        }

        private byte[] BuildDiscoveryResponse()
        {
            int count;
            lock (_lock) { count = _clients.Count + 1; }
            return LanDiscoveryClient.BuildResponse(RoomName, HostName, count, MaxPlayers, TcpPort);
        }

        public List<LobbyPlayer> GetLobbyPlayers()
        {
            lock (_lock)
            {
                var list = new List<LobbyPlayer>();
                list.Add(new LobbyPlayer { Slot = 0, Name = HostName });
                for (int i = 0; i < _clients.Count; i++)
                {
                    if (!_clients[i].Closed) list.Add(new LobbyPlayer { Slot = _clients[i].Slot, Name = _clients[i].Name });
                }
                list.Sort((a, b) => a.Slot.CompareTo(b.Slot));
                return list;
            }
        }

        // ------------------------------------------------------------------ TCP accept / per-client

        private void AcceptLoop()
        {
            while (_running)
            {
                TcpClient tcp;
                try { tcp = _listener.AcceptTcpClient(); }
                catch { break; }
                var th = new Thread(() => ClientThread(tcp)) { IsBackground = true, Name = "LaoWuConn" };
                th.Start();
            }
        }

        private void ClientThread(TcpClient tcp)
        {
            ClientConn conn = null;
            try
            {
                tcp.NoDelay = true;
                NetworkStream stream = tcp.GetStream();
                try { stream.ReadTimeout = 4000; } catch { }
                byte[] frame = NetIO.ReadFrame(stream);
                string name = NetMessages.ParseJoinRequest(frame);
                if (name == null)
                {
                    try { tcp.Close(); } catch { }
                    return;
                }
                name = name.Trim();
                if (name.Length == 0) name = "玩家";
                if (name.Length > 12) name = name.Substring(0, 12);

                lock (_lock)
                {
                    if (!_running) { try { tcp.Close(); } catch { } return; }
                    if (MatchStarted)
                    {
                        SendReliableRaw(stream, NetMessages.BuildJoinRejected("对局已经开始"));
                        try { tcp.Close(); } catch { }
                        return;
                    }
                    if (_clients.Count + 1 >= MaxPlayers)
                    {
                        SendReliableRaw(stream, NetMessages.BuildJoinRejected("房间已满"));
                        try { tcp.Close(); } catch { }
                        return;
                    }
                    var used = new bool[MaxPlayers];
                    used[0] = true;
                    for (int i = 0; i < _clients.Count; i++) if (!_clients[i].Closed) used[_clients[i].Slot] = true;
                    int slot = 1;
                    while (slot < MaxPlayers && used[slot]) slot++;
                    if (slot >= MaxPlayers)
                    {
                        SendReliableRaw(stream, NetMessages.BuildJoinRejected("房间已满"));
                        try { tcp.Close(); } catch { }
                        return;
                    }
                    conn = new ClientConn { Slot = slot, Name = name, Token = _nextToken++, Tcp = tcp, Stream = stream };
                    _clients.Add(conn);
                }

                SendReliable(conn, NetMessages.BuildJoinAccepted(conn.Slot, conn.Token, RoomName, HostName, UdpPort));
                BroadcastLobbyState();
                HostNotices.Enqueue(name + " 加入了房间");

                try { stream.ReadTimeout = Timeout.Infinite; } catch { }
                while (_running && !conn.Closed)
                {
                    byte[] f = NetIO.ReadFrame(stream);
                    if (f == null) break; // client messages are not required; closing means leave
                }
            }
            catch { }

            if (conn == null)
            {
                try { tcp.Close(); } catch { }
            }
            else
            {
                HandleDisconnect(conn);
            }
        }

        private void HandleDisconnect(ClientConn conn)
        {
            bool wasInList = false;
            lock (_lock)
            {
                if (_clients.Remove(conn))
                {
                    wasInList = true;
                    conn.Closed = true;
                    conn.HasInput = false;
                    if (MatchStarted) _goneSlots.Add(conn.Slot);
                }
            }
            try { conn.Tcp.Close(); } catch { }
            if (!wasInList) return;
            HostNotices.Enqueue(conn.Name + " 离开了");
            if (!MatchStarted) BroadcastLobbyState();
        }

        private void BroadcastLobbyState()
        {
            List<LobbyPlayer> players = GetLobbyPlayers();
            byte[] msg = NetMessages.BuildLobbyState(players, MaxPlayers);
            List<ClientConn> targets;
            lock (_lock)
            {
                LobbyVersion++;
                targets = new List<ClientConn>(_clients);
            }
            for (int i = 0; i < targets.Count; i++)
            {
                if (!targets[i].Closed) SendReliable(targets[i], msg);
            }
        }

        private static bool SendReliableRaw(NetworkStream stream, byte[] payload)
        {
            try { NetIO.WriteFrame(stream, payload); return true; }
            catch { return false; }
        }

        private bool SendReliable(ClientConn conn, byte[] payload)
        {
            lock (conn.SendLock)
            {
                try { NetIO.WriteFrame(conn.Stream, payload); return true; }
                catch { conn.Closed = true; return false; }
            }
        }

        private void Broadcast(byte[] msg)
        {
            List<ClientConn> targets;
            lock (_lock) { targets = new List<ClientConn>(_clients); }
            for (int i = 0; i < targets.Count; i++)
            {
                if (!targets[i].Closed) SendReliable(targets[i], msg);
            }
        }

        // ------------------------------------------------------------------ UDP receive

        private void UdpRecvLoop()
        {
            var ep = new IPEndPoint(IPAddress.Any, 0);
            while (_running)
            {
                byte[] data;
                try { data = _udpRecv.Receive(ref ep); }
                catch { if (!_running) break; else continue; }
                if (data == null || data.Length < 1) continue;

                byte type = data[0];
                if (type == NetMsg.UdpInput && data.Length >= 16)
                {
                    uint token = BitConverter.ToUInt32(data, 1);
                    ushort seq = BitConverter.ToUInt16(data, 5);
                    float x = BitConverter.ToSingle(data, 7);
                    float y = BitConverter.ToSingle(data, 11);
                    byte flags = data[15];
                    if (float.IsNaN(x)) x = 0f;
                    if (float.IsNaN(y)) y = 0f;
                    x = Math.Max(-1f, Math.Min(1f, x));
                    y = Math.Max(-1f, Math.Min(1f, y));
                    lock (_lock)
                    {
                        for (int i = 0; i < _clients.Count; i++)
                        {
                            ClientConn c = _clients[i];
                            if (c.Token != token || c.Closed) continue;
                            c.UdpEndPoint = new IPEndPoint(ep.Address, ep.Port);
                            if (c.HasInput && (short)(seq - c.LastSeq) < 0) break;
                            c.LastSeq = seq;
                            c.HasInput = true;
                            c.LatestInput = NetMessages.DecodeInputFlags(x, y, flags);
                            break;
                        }
                    }
                }
                else if (type == NetMsg.UdpHello && data.Length >= 5)
                {
                    uint token = BitConverter.ToUInt32(data, 1);
                    lock (_lock)
                    {
                        for (int i = 0; i < _clients.Count; i++)
                        {
                            ClientConn c = _clients[i];
                            if (c.Token == token && !c.Closed)
                            {
                                c.UdpEndPoint = new IPEndPoint(ep.Address, ep.Port);
                                break;
                            }
                        }
                    }
                }
            }
        }

        // ------------------------------------------------------------------ match control

        public void SendMatchStart(MatchConfig cfg, List<Cat> cats, List<Prop> props)
        {
            List<ClientConn> targets;
            lock (_lock)
            {
                MatchStarted = true;
                targets = new List<ClientConn>(_clients);
            }
            for (int i = 0; i < targets.Count; i++)
            {
                ClientConn c = targets[i];
                if (c.Closed) continue;
                int localSkill = c.Slot >= 0 && c.Slot < cats.Count ? (int)cats[c.Slot].Skill : 0;
                SendReliable(c, NetMessages.BuildMatchStart(cfg, cats, props, c.Slot, localSkill));
            }
        }

        public void ApplyInputsTo(Simulation sim)
        {
            lock (_lock)
            {
                foreach (int slot in _goneSlots) sim.SetHumanInput(slot, default(InputCommand));
                for (int i = 0; i < _clients.Count; i++)
                {
                    ClientConn c = _clients[i];
                    if (c.Closed) continue;
                    sim.SetHumanInput(c.Slot, c.HasInput ? c.LatestInput : default(InputCommand));
                }
            }
        }

        public void SendSnapshot(byte[] payload)
        {
            List<IPEndPoint> targets = new List<IPEndPoint>();
            lock (_lock)
            {
                for (int i = 0; i < _clients.Count; i++)
                {
                    ClientConn c = _clients[i];
                    if (!c.Closed && c.UdpEndPoint != null) targets.Add(c.UdpEndPoint);
                }
            }
            if (targets.Count == 0) return;
            ushort snapId = unchecked(++_snapId);
            List<byte[]> packets = SnapshotCodec.Fragment(payload, snapId);
            for (int p = 0; p < packets.Count; p++)
            {
                byte[] packet = packets[p];
                for (int t = 0; t < targets.Count; t++)
                {
                    try { _udpSend.Send(packet, packet.Length, targets[t]); }
                    catch { }
                }
            }
        }

        public void BroadcastEvents(List<GameEvent> events, int fromIndex)
        {
            if (fromIndex >= events.Count) return;
            Broadcast(NetMessages.BuildEventBatch(events, fromIndex));
        }

        public void BroadcastMatchEnd(MatchResult result)
        {
            Broadcast(NetMessages.BuildMatchEnd(result));
        }

        public void Dispose()
        {
            if (!_running) return;
            _running = false;
            try { Broadcast(NetMessages.BuildDisconnected("房主离开了房间")); } catch { }
            Thread.Sleep(60);
            try { _discovery?.Dispose(); } catch { }
            try { _listener?.Stop(); } catch { }
            try { _udpRecv?.Close(); } catch { }
            try { _udpSend?.Close(); } catch { }
            lock (_lock)
            {
                for (int i = 0; i < _clients.Count; i++)
                {
                    ClientConn c = _clients[i];
                    c.Closed = true;
                    try { c.Tcp.Close(); } catch { }
                }
                _clients.Clear();
            }
        }
    }
}

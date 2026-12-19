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
    /// Client side of an official match: joins a LAN room over TCP, receives lobby / match start /
    /// events / result messages and snapshot chunks over UDP, and sends the local player's input.
    /// All Unity-facing state is updated only from Pump(), which must run on the main thread.
    /// </summary>
    public sealed class MatchClient : IDisposable
    {
        public int LocalSlot { get; private set; } = -1;
        public uint Token { get; private set; }
        public string LocalName { get; private set; } = "";
        public string RoomName { get; private set; } = "";
        public string HostName { get; private set; } = "";
        public ClientState State { get; private set; }
        public MatchConfig Config { get; private set; }
        public List<LobbyPlayer> LobbyPlayers { get; private set; } = new List<LobbyPlayer>();
        public int MaxPlayers { get; private set; } = NetMsg.MaxPlayers;
        public int LobbyVersion { get; private set; }
        public bool Connected { get; private set; }
        public bool MatchStarted { get; private set; }
        public bool Disconnected { get; private set; }
        public string LastError { get; private set; } = "";

        private TcpClient _tcp;
        private NetworkStream _stream;
        private UdpClient _udpRecv;
        private UdpClient _udpSend;
        private IPEndPoint _udpTarget;
        private Thread _tcpThread;
        private Thread _udpThread;
        private volatile bool _running;
        private volatile bool _disposed;
        private ushort _inputSeq;

        private readonly ConcurrentQueue<byte[]> _tcpFrames = new ConcurrentQueue<byte[]>();
        private readonly ConcurrentQueue<byte[]> _snapshots = new ConcurrentQueue<byte[]>();
        private float _lastHelloSent = -10f;

        public bool Connect(string host, int tcpPort, string playerName, int timeoutMs = 3000)
        {
            LocalName = string.IsNullOrEmpty(playerName) ? "玩家" : playerName.Trim();
            if (LocalName.Length > 12) LocalName = LocalName.Substring(0, 12);
            try
            {
                IPAddress addr;
                if (!IPAddress.TryParse(host, out addr))
                {
                    IPAddress[] all = Dns.GetHostAddresses(host);
                    if (all == null || all.Length == 0) { LastError = "无法解析地址 " + host; return false; }
                    addr = all[0];
                }

                var sock = new Socket(addr.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
                sock.NoDelay = true;
                try
                {
                    IAsyncResult ar = sock.BeginConnect(addr, tcpPort, null, null);
                    if (!ar.AsyncWaitHandle.WaitOne(timeoutMs))
                    {
                        LastError = "连接超时（" + host + ":" + tcpPort + "）";
                        try { sock.Close(); } catch { }
                        return false;
                    }
                    sock.EndConnect(ar);
                }
                catch
                {
                    LastError = "无法连接到 " + host + ":" + tcpPort;
                    try { sock.Close(); } catch { }
                    return false;
                }
                _tcp = new TcpClient();
                _tcp.Client = sock;

                _stream = _tcp.GetStream();
                try { _stream.ReadTimeout = timeoutMs; } catch { }
                NetIO.WriteFrame(_stream, NetMessages.BuildJoinRequest(LocalName));

                byte[] frame = NetIO.ReadFrame(_stream);
                if (frame == null)
                {
                    LastError = "房间没有响应";
                    CloseSockets();
                    return false;
                }
                string rejected = NetMessages.ParseJoinRejected(frame);
                if (rejected != null)
                {
                    LastError = "加入被拒绝：" + rejected;
                    CloseSockets();
                    return false;
                }
                int slot, udpPort;
                uint token;
                string room, hostName;
                if (!NetMessages.ParseJoinAccepted(frame, out slot, out token, out room, out hostName, out udpPort))
                {
                    LastError = "握手消息无效";
                    CloseSockets();
                    return false;
                }

                LocalSlot = slot;
                Token = token;
                RoomName = room;
                HostName = hostName;
                try { _stream.ReadTimeout = Timeout.Infinite; } catch { }

                // One UDP socket for both directions: the host replies to the source port it sees.
                _udpRecv = new UdpClient(new IPEndPoint(IPAddress.Any, 0));
                _udpSend = _udpRecv;
                _udpTarget = new IPEndPoint(addr, udpPort);

                _running = true;
                Connected = true;
                _tcpThread = new Thread(TcpLoop) { IsBackground = true, Name = "LaoWuClientTcp" };
                _tcpThread.Start();
                _udpThread = new Thread(UdpLoop) { IsBackground = true, Name = "LaoWuClientUdp" };
                _udpThread.Start();
                return true;
            }
            catch (Exception e)
            {
                LastError = "连接失败：" + (e.InnerException != null ? e.InnerException.Message : e.Message);
                CloseSockets();
                return false;
            }
        }

        private void TcpLoop()
        {
            while (_running)
            {
                byte[] frame = NetIO.ReadFrame(_stream);
                if (frame == null) break;
                _tcpFrames.Enqueue(frame);
            }
            _running = false;
            if (!_disposed)
            {
                _tcpFrames.Enqueue(NetMessages.BuildDisconnected("与房主断开连接"));
            }
        }

        private void UdpLoop()
        {
            var ep = new IPEndPoint(IPAddress.Any, 0);
            byte[][] chunks = null;
            int expected = 0;
            int got = 0;
            ushort currentId = 0;
            bool assembling = false;

            while (_running)
            {
                byte[] data;
                try { data = _udpRecv.Receive(ref ep); }
                catch { if (!_running) break; else continue; }
                if (data == null || data.Length < 5 || data[0] != NetMsg.UdpSnapshotChunk) continue;

                ushort snapId = BitConverter.ToUInt16(data, 1);
                int idx = data[3];
                int count = data[4];
                if (count <= 0 || idx >= count) continue;

                if (!assembling || snapId != currentId)
                {
                    assembling = true;
                    currentId = snapId;
                    expected = count;
                    got = 0;
                    chunks = new byte[count][];
                }
                if (chunks[idx] == null)
                {
                    int len = data.Length - 5;
                    byte[] chunk = new byte[len];
                    if (len > 0) Buffer.BlockCopy(data, 5, chunk, 0, len);
                    chunks[idx] = chunk;
                    got++;
                }
                if (got == expected)
                {
                    int total = 0;
                    for (int i = 0; i < expected; i++) total += chunks[i].Length;
                    byte[] payload = new byte[total];
                    int off = 0;
                    for (int i = 0; i < expected; i++)
                    {
                        Buffer.BlockCopy(chunks[i], 0, payload, off, chunks[i].Length);
                        off += chunks[i].Length;
                    }
                    _snapshots.Enqueue(payload);
                    assembling = false;
                }
            }
        }

        /// <summary>Main-thread pump: applies all queued network messages to observable state.</summary>
        public void Pump(float nowSeconds)
        {
            byte[] frame;
            while (_tcpFrames.TryDequeue(out frame))
            {
                if (frame == null || frame.Length == 0) continue;
                switch (frame[0])
                {
                    case NetMsg.LobbyState:
                    {
                        LobbyInfo info = NetMessages.ParseLobbyState(frame);
                        if (info != null)
                        {
                            LobbyPlayers = info.Players;
                            MaxPlayers = info.MaxPlayers;
                            LobbyVersion++;
                        }
                        break;
                    }
                    case NetMsg.MatchStart:
                    {
                        MatchConfig cfg;
                        List<CatMeta> metas;
                        List<PropMeta> propMetas;
                        int slot;
                        int localSkill;
                        if (NetMessages.ParseMatchStart(frame, out cfg, out metas, out propMetas, out slot, out localSkill))
                        {
                            Config = cfg;
                            LocalSlot = slot;
                            State = new ClientState();
                            State.Init(cfg, metas, propMetas, slot, localSkill);
                            State.LastSnapshotLocalTime = nowSeconds;
                            MatchStarted = true;
                        }
                        break;
                    }
                    case NetMsg.EventBatch:
                        if (State != null) NetMessages.ParseEventBatch(frame, State.Events);
                        break;
                    case NetMsg.MatchEnd:
                        if (State != null) NetMessages.ParseMatchEnd(frame, State.Result);
                        break;
                    case NetMsg.Disconnected:
                    {
                        string reason = NetMessages.ParseDisconnected(frame);
                        Disconnected = true;
                        Connected = false;
                        if (State != null && !State.Result.Ended)
                        {
                            State.Result.Ended = true;
                            State.Result.IsDraw = true;
                            State.Result.Text = string.IsNullOrEmpty(reason) ? "与房主断开连接" : reason;
                        }
                        break;
                    }
                }
            }

            byte[] snap;
            while (_snapshots.TryDequeue(out snap))
            {
                if (State != null)
                {
                    State.ApplySnapshot(snap);
                    State.LastSnapshotLocalTime = nowSeconds;
                }
            }

            if (MatchStarted && _running && !Disconnected && State != null && !State.HasSnapshot)
            {
                if (nowSeconds - _lastHelloSent > 0.25f)
                {
                    _lastHelloSent = nowSeconds;
                    SendHello();
                }
            }
        }

        private void SendHello()
        {
            if (_udpSend == null || _udpTarget == null) return;
            byte[] p = new byte[5];
            p[0] = NetMsg.UdpHello;
            Buffer.BlockCopy(BitConverter.GetBytes(Token), 0, p, 1, 4);
            try { _udpSend.Send(p, p.Length, _udpTarget); } catch { }
        }

        /// <summary>Send the local player's input (unreliable UDP; latest wins on the host).</summary>
        public void SendInput(InputCommand cmd)
        {
            if (!_running || _udpSend == null || _udpTarget == null || Disconnected || State == null) return;
            _inputSeq++;
            byte[] p = new byte[16];
            p[0] = NetMsg.UdpInput;
            Buffer.BlockCopy(BitConverter.GetBytes(Token), 0, p, 1, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(_inputSeq), 0, p, 5, 2);
            Buffer.BlockCopy(BitConverter.GetBytes(cmd.MoveX), 0, p, 7, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(cmd.MoveY), 0, p, 11, 4);
            p[15] = NetMessages.EncodeInputFlags(cmd);
            try { _udpSend.Send(p, p.Length, _udpTarget); } catch { }
        }

        private void CloseSockets()
        {
            Connected = false;
            try { _udpRecv?.Close(); } catch { }
            try { _udpSend?.Close(); } catch { }
            try { _tcp?.Close(); } catch { }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _running = false;
            CloseSockets();
        }
    }
}

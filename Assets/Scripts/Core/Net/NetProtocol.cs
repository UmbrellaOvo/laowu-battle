using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Text;

namespace LaoWu.Core.Net
{
    /// <summary>Message type ids for the TCP control channel and UDP realtime channel.</summary>
    public static class NetMsg
    {
        // TCP (reliable control)
        public const byte JoinRequest = 1;
        public const byte JoinAccepted = 2;
        public const byte JoinRejected = 3;
        public const byte LobbyState = 4;
        public const byte MatchStart = 5;
        public const byte EventBatch = 6;
        public const byte MatchEnd = 7;
        public const byte Disconnected = 8;

        // UDP (unreliable realtime)
        public const byte UdpHello = 0x11;
        public const byte UdpInput = 0x12;
        public const byte UdpSnapshotChunk = 0x21;

        public const int MaxPlayers = 8;
    }

    public struct LobbyPlayer
    {
        public int Slot;
        public string Name;
    }

    public sealed class LobbyInfo
    {
        public List<LobbyPlayer> Players = new List<LobbyPlayer>();
        public int MaxPlayers = NetMsg.MaxPlayers;
    }

    public struct CatMeta
    {
        public CatKind Kind;
        public int PlayerSlot;
        public int ColorIndex;
        public int CoatPattern;
        public string Name;
    }

    public struct PropMeta
    {
        public PropType Type;
        public Vec2 Pos;
        public float Radius;
    }

    /// <summary>Length-prefixed frame IO over TCP streams plus binary helpers.</summary>
    public static class NetIO
    {
        public static void WriteFrame(NetworkStream stream, byte[] payload)
        {
            byte[] len = BitConverter.GetBytes(payload.Length);
            stream.Write(len, 0, 4);
            stream.Write(payload, 0, payload.Length);
            stream.Flush();
        }

        public static byte[] ReadFrame(NetworkStream stream)
        {
            byte[] len = ReadExact(stream, 4);
            if (len == null) return null;
            int n = BitConverter.ToInt32(len, 0);
            if (n < 0 || n > 4 * 1024 * 1024) return null;
            return ReadExact(stream, n);
        }

        public static byte[] ReadExact(NetworkStream stream, int count)
        {
            byte[] buf = new byte[count];
            int read = 0;
            while (read < count)
            {
                int r;
                try { r = stream.Read(buf, read, count - read); }
                catch { return null; }
                if (r <= 0) return null;
                read += r;
            }
            return buf;
        }

        public static void WriteString(BinaryWriter w, string s)
        {
            if (s == null) s = "";
            if (s.Length > 90) s = s.Substring(0, 90);
            byte[] b = Encoding.UTF8.GetBytes(s);
            w.Write((ushort)b.Length);
            w.Write(b);
        }

        public static string ReadString(BinaryReader r)
        {
            int len = r.ReadUInt16();
            if (len > 1024) throw new IOException("bad string length");
            byte[] b = r.ReadBytes(len);
            if (b.Length != len) throw new IOException("short string");
            return Encoding.UTF8.GetString(b);
        }

        public static void WriteScalar(MatchConfig c, BinaryWriter w)
        {
            w.Write(c.TickSeconds);
            w.Write(c.MatchDuration);
            w.Write(c.StartCountdown);
            w.Write(c.MidPhaseTime);
            w.Write(c.LatePhaseTime);
            w.Write(c.CatMaxHp);
            w.Write(c.CarLength);
            w.Write(c.CarWidth);
            w.Write(c.MovingCars);
            w.Write(c.ParkedCars);
            w.Write(c.BoxRespawn);
            w.Write(c.FishRestock);
            w.Write(c.StaminaMax);
            w.Write(c.SkillCooldown);
            w.Write(c.AiAggressionMode);
            w.Write(c.TimeFlowMode);
            w.Write(c.MapEventMode);
            w.Write(c.RuleViolationPenalty);
        }

        public static MatchConfig ReadScalar(BinaryReader r)
        {
            var c = new MatchConfig();
            c.TickSeconds = r.ReadSingle();
            c.MatchDuration = r.ReadSingle();
            c.StartCountdown = r.ReadSingle();
            c.MidPhaseTime = r.ReadSingle();
            c.LatePhaseTime = r.ReadSingle();
            c.CatMaxHp = r.ReadSingle();
            c.CarLength = r.ReadSingle();
            c.CarWidth = r.ReadSingle();
            c.MovingCars = r.ReadInt32();
            c.ParkedCars = r.ReadInt32();
            c.BoxRespawn = r.ReadSingle();
            c.FishRestock = r.ReadSingle();
            c.StaminaMax = r.ReadSingle();
            c.SkillCooldown = r.ReadSingle();
            c.AiAggressionMode = r.ReadInt32();
            c.TimeFlowMode = r.ReadInt32();
            c.MapEventMode = r.ReadInt32();
            c.RuleViolationPenalty = r.ReadInt32();
            return c;
        }
    }

    /// <summary>Builders and parsers for TCP control messages.</summary>
    public static class NetMessages
    {
        public static byte[] BuildJoinRequest(string name)
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write(NetMsg.JoinRequest);
                NetIO.WriteString(w, name);
                return ms.ToArray();
            }
        }

        public static string ParseJoinRequest(byte[] frame)
        {
            if (frame == null || frame.Length < 1 || frame[0] != NetMsg.JoinRequest) return null;
            using (var r = new BinaryReader(new MemoryStream(frame, 1, frame.Length - 1)))
            {
                return NetIO.ReadString(r);
            }
        }

        public static byte[] BuildJoinAccepted(int slot, uint token, string roomName, string hostName, int udpPort)
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write(NetMsg.JoinAccepted);
                w.Write(slot);
                w.Write(token);
                NetIO.WriteString(w, roomName);
                NetIO.WriteString(w, hostName);
                w.Write(udpPort);
                return ms.ToArray();
            }
        }

        public static bool ParseJoinAccepted(byte[] frame, out int slot, out uint token, out string roomName, out string hostName, out int udpPort)
        {
            slot = -1; token = 0; roomName = ""; hostName = ""; udpPort = 0;
            if (frame == null || frame.Length < 1 || frame[0] != NetMsg.JoinAccepted) return false;
            using (var r = new BinaryReader(new MemoryStream(frame, 1, frame.Length - 1)))
            {
                slot = r.ReadInt32();
                token = r.ReadUInt32();
                roomName = NetIO.ReadString(r);
                hostName = NetIO.ReadString(r);
                udpPort = r.ReadInt32();
                return true;
            }
        }

        public static byte[] BuildJoinRejected(string reason)
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write(NetMsg.JoinRejected);
                NetIO.WriteString(w, reason);
                return ms.ToArray();
            }
        }

        public static string ParseJoinRejected(byte[] frame)
        {
            if (frame == null || frame.Length < 1 || frame[0] != NetMsg.JoinRejected) return null;
            using (var r = new BinaryReader(new MemoryStream(frame, 1, frame.Length - 1)))
            {
                return NetIO.ReadString(r);
            }
        }

        public static byte[] BuildLobbyState(List<LobbyPlayer> players, int maxPlayers)
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write(NetMsg.LobbyState);
                w.Write((byte)players.Count);
                for (int i = 0; i < players.Count; i++)
                {
                    w.Write(players[i].Slot);
                    NetIO.WriteString(w, players[i].Name);
                }
                w.Write((byte)maxPlayers);
                return ms.ToArray();
            }
        }

        public static LobbyInfo ParseLobbyState(byte[] frame)
        {
            if (frame == null || frame.Length < 1 || frame[0] != NetMsg.LobbyState) return null;
            using (var r = new BinaryReader(new MemoryStream(frame, 1, frame.Length - 1)))
            {
                var info = new LobbyInfo();
                int count = r.ReadByte();
                for (int i = 0; i < count; i++)
                {
                    info.Players.Add(new LobbyPlayer { Slot = r.ReadInt32(), Name = NetIO.ReadString(r) });
                }
                info.MaxPlayers = r.ReadByte();
                return info;
            }
        }

        public static byte EncodeInputFlags(InputCommand cmd)
        {
            byte f = 0;
            if (cmd.Attack) f |= 1;
            if (cmd.Interact) f |= 2;
            if (cmd.Sprint) f |= 4;
            if (cmd.Heavy) f |= 8;
            if (cmd.Hiss) f |= 16;
            if (cmd.Yowl) f |= 32;
            if (cmd.Skill) f |= 64;
            if (cmd.Groom) f |= 128;
            return f;
        }

        public static InputCommand DecodeInputFlags(float x, float y, byte f)
        {
            return new InputCommand
            {
                MoveX = x,
                MoveY = y,
                Attack = (f & 1) != 0,
                Interact = (f & 2) != 0,
                Sprint = (f & 4) != 0,
                Heavy = (f & 8) != 0,
                Hiss = (f & 16) != 0,
                Yowl = (f & 32) != 0,
                Skill = (f & 64) != 0,
                Groom = (f & 128) != 0
            };
        }

        public static byte[] BuildMatchStart(MatchConfig cfg, List<Cat> cats, List<Prop> props, int localSlot, int localSkill)
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write(NetMsg.MatchStart);
                w.Write(localSlot);
                w.Write((byte)localSkill);
                NetIO.WriteScalar(cfg, w);
                w.Write((ushort)cats.Count);
                for (int i = 0; i < cats.Count; i++)
                {
                    Cat c = cats[i];
                    w.Write((byte)c.Kind);
                    w.Write(c.PlayerSlot);
                    w.Write((byte)c.ColorIndex);
                    w.Write((byte)c.CoatPattern);
                    NetIO.WriteString(w, c.Name);
                }
                int pc = props != null ? props.Count : 0;
                w.Write((ushort)pc);
                for (int i = 0; i < pc; i++)
                {
                    Prop p = props[i];
                    w.Write((byte)p.Type);
                    w.Write(p.Pos.X);
                    w.Write(p.Pos.Y);
                    w.Write(p.Radius);
                }
                return ms.ToArray();
            }
        }

        public static bool ParseMatchStart(byte[] frame, out MatchConfig cfg, out List<CatMeta> metas, out List<PropMeta> propMetas, out int localSlot, out int localSkill)
        {
            cfg = null; metas = null; propMetas = null; localSlot = -1; localSkill = 0;
            if (frame == null || frame.Length < 1 || frame[0] != NetMsg.MatchStart) return false;
            using (var r = new BinaryReader(new MemoryStream(frame, 1, frame.Length - 1)))
            {
                localSlot = r.ReadInt32();
                localSkill = r.ReadByte();
                cfg = NetIO.ReadScalar(r);
                int count = r.ReadUInt16();
                metas = new List<CatMeta>(count);
                for (int i = 0; i < count; i++)
                {
                    metas.Add(new CatMeta
                    {
                        Kind = (CatKind)r.ReadByte(),
                        PlayerSlot = r.ReadInt32(),
                        ColorIndex = r.ReadByte(),
                        CoatPattern = r.ReadByte(),
                        Name = NetIO.ReadString(r)
                    });
                }
                int pc = r.ReadUInt16();
                propMetas = new List<PropMeta>(pc);
                for (int i = 0; i < pc; i++)
                {
                    propMetas.Add(new PropMeta
                    {
                        Type = (PropType)r.ReadByte(),
                        Pos = new Vec2(r.ReadSingle(), r.ReadSingle()),
                        Radius = r.ReadSingle()
                    });
                }
                return true;
            }
        }

        public static byte[] BuildEventBatch(List<GameEvent> events, int fromIndex)
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write(NetMsg.EventBatch);
                int count = Math.Max(0, events.Count - fromIndex);
                if (count > 65535) { fromIndex = events.Count - 65535; count = 65535; }
                w.Write((ushort)count);
                for (int i = fromIndex; i < fromIndex + count; i++)
                {
                    GameEvent e = events[i];
                    w.Write(e.Seq);
                    w.Write(e.Time);
                    w.Write((byte)e.Kind);
                    w.Write((short)e.CatId);
                    w.Write((short)e.OtherCatId);
                    w.Write((byte)e.Rule);
                    NetIO.WriteString(w, e.Text);
                }
                return ms.ToArray();
            }
        }

        public static void ParseEventBatch(byte[] frame, List<GameEvent> into)
        {
            if (frame == null || frame.Length < 1 || frame[0] != NetMsg.EventBatch) return;
            using (var r = new BinaryReader(new MemoryStream(frame, 1, frame.Length - 1)))
            {
                int count = r.ReadUInt16();
                for (int i = 0; i < count; i++)
                {
                    into.Add(new GameEvent
                    {
                        Seq = r.ReadInt32(),
                        Time = r.ReadSingle(),
                        Kind = (SimEventKind)r.ReadByte(),
                        CatId = r.ReadInt16(),
                        OtherCatId = r.ReadInt16(),
                        Rule = (RuleType)r.ReadByte(),
                        Text = NetIO.ReadString(r)
                    });
                }
            }
        }

        public static byte[] BuildMatchEnd(MatchResult result)
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write(NetMsg.MatchEnd);
                w.Write((byte)result.Reason);
                w.Write(result.WinnerCatId);
                w.Write(result.IsDraw);
                NetIO.WriteString(w, result.WinnerName);
                NetIO.WriteString(w, result.Text);
                return ms.ToArray();
            }
        }

        public static void ParseMatchEnd(byte[] frame, MatchResult into)
        {
            if (frame == null || frame.Length < 1 || frame[0] != NetMsg.MatchEnd || into == null) return;
            using (var r = new BinaryReader(new MemoryStream(frame, 1, frame.Length - 1)))
            {
                into.Reason = (EndReason)r.ReadByte();
                into.WinnerCatId = r.ReadInt32();
                into.IsDraw = r.ReadBoolean();
                into.WinnerName = NetIO.ReadString(r);
                into.Text = NetIO.ReadString(r);
                into.Ended = true;
            }
        }

        public static byte[] BuildDisconnected(string reason)
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write(NetMsg.Disconnected);
                NetIO.WriteString(w, reason);
                return ms.ToArray();
            }
        }

        public static string ParseDisconnected(byte[] frame)
        {
            if (frame == null || frame.Length < 1 || frame[0] != NetMsg.Disconnected) return null;
            using (var r = new BinaryReader(new MemoryStream(frame, 1, frame.Length - 1)))
            {
                return NetIO.ReadString(r);
            }
        }
    }
}

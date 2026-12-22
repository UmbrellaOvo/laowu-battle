using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using LaoWu.Core;
using LaoWu.Core.Net;

namespace LaoWu.Tests
{
    internal static class NetTests
    {
        public static void RunAll(Action<string, Action> run)
        {
            run("LAN discovery finds room", TestDiscovery);
            run("Lobby join / leave updates", TestLobbyJoinLeave);
            run("Official match: 3 players + AI, snapshots & results", TestOfficialMatch);
        }

        private static void Check(bool cond, string msg)
        {
            if (!cond) throw new Exception(msg);
        }

        private static bool WaitUntil(Func<bool> cond, int timeoutMs, Action tick = null)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < timeoutMs)
            {
                tick?.Invoke();
                if (cond()) return true;
                Thread.Sleep(2);
            }
            return cond();
        }

        private static void TestDiscovery()
        {
            int tcp = 57100, udp = 57101, disc = 57102;
            using (var server = new NetServer("测试房", "房主甲", tcp, udp, disc, true))
            {
                List<RoomInfo> rooms = LanDiscoveryClient.Scan(disc, 600);
                Check(rooms.Count >= 1, "should discover at least one room");
                RoomInfo r = rooms[0];
                Check(r.RoomName == "测试房", "room name=" + r.RoomName);
                Check(r.HostName == "房主甲", "host name=" + r.HostName);
                Check(r.TcpPort == tcp, "tcp port=" + r.TcpPort);
                Check(r.PlayerCount == 1, "player count=" + r.PlayerCount);
            }
        }

        private static void TestLobbyJoinLeave()
        {
            int tcp = 57110, udp = 57111;
            using (var server = new NetServer("大厅测试", "房主", tcp, udp, -1, false))
            {
                var c = new MatchClient();
                Check(c.Connect("127.0.0.1", tcp, "小明", 2000), "connect failed: " + c.LastError);
                Check(c.LocalSlot == 1, "slot should be 1, got " + c.LocalSlot);
                Check(WaitUntil(() => c.LobbyPlayers.Count == 2, 1500, () => c.Pump((float)Stopwatch.GetTimestamp() / Stopwatch.Frequency)), "client should see 2 players in lobby, got " + c.LobbyPlayers.Count);
                Check(c.LobbyPlayers[0].Name == "房主" && c.LobbyPlayers[1].Name == "小明", "lobby names");
                Check(server.GetLobbyPlayers().Count == 2, "server should have 2 players");

                // Duplicate connect rejected when room full? Not here; test disconnect propagation.
                c.Dispose();
                Check(WaitUntil(() => server.GetLobbyPlayers().Count == 1, 1500), "server should drop disconnected client, count=" + server.GetLobbyPlayers().Count);

                // Bad port connect fails.
                var bad = new MatchClient();
                Check(!bad.Connect("127.0.0.1", 57199, "路人", 400), "connect to closed port must fail");
                bad.Dispose();
            }
        }

        private static void TestOfficialMatch()
        {
            int tcp = 57200, udp = 57201, disc = 57202;
            var server = new NetServer("正式房", "房主甲", tcp, udp, disc, true);
            var c1 = new MatchClient();
            var c2 = new MatchClient();
            try
            {
                Check(c1.Connect("127.0.0.1", tcp, "客户乙", 2000), "c1 connect: " + c1.LastError);
                Check(c2.Connect("127.0.0.1", tcp, "客户丙", 2000), "c2 connect: " + c2.LastError);
                Check(c1.LocalSlot == 1 && c2.LocalSlot == 2, "slots " + c1.LocalSlot + "," + c2.LocalSlot);

                float Now() => (float)Stopwatch.GetTimestamp() / Stopwatch.Frequency;
                bool BothLobbiesHave3() => c1.LobbyPlayers.Count == 3 && c2.LobbyPlayers.Count == 3;
                Check(WaitUntil(BothLobbiesHave3, 2000, () => { c1.Pump(Now()); c2.Pump(Now()); }), "lobby not propagated");

                bool noticeSeen = false;
                string n;
                while (server.HostNotices.TryDequeue(out n)) if (n.Contains("加入了房间")) noticeSeen = true;
                Check(noticeSeen, "host join notice expected");

                var cfg = new MatchConfig
                {
                    RandomProps = false, MapEventMode = -1,
                    HumanPlayers = 3,
                    AutoAiCount = true,
                    AiMultiplier = 10f,
                    MaxCats = 120,
                    MatchDuration = 2.5f,
                    FirstRuleDelay = 99999f,
                    RuleInterval = 99999f,
                    Seed = 424242,
                    LightSpawnInterval = 99999f,
                    CritterSpawnInterval = 99999f
                };
                var host = new MatchHost(server, cfg, new[] { "房主甲", "客户乙", "客户丙" });
                host.Sim.DebugInvincibleHumans = true;
                Check(host.Sim.Cats.Count == 33, "3 humans + 30 AI = 33, got " + host.Sim.Cats.Count);

                Check(WaitUntil(() => c1.MatchStarted && c2.MatchStarted, 2000, () => { c1.Pump(Now()); c2.Pump(Now()); }), "match start not received");
                Check(c1.State != null && c1.State.Cats.Count == 33, "c1 state cats=" + (c1.State == null ? -1 : c1.State.Cats.Count));
                Check(c1.State.Cats[1].IsHuman && c1.State.Cats[1].Name == "客户乙", "c1 local human meta");
                Check(c2.LocalSlot == 2 && c2.State.Cats[2].Name == "客户丙", "c2 local human meta");
                Check(c1.State.Vehicles.Count == host.Sim.Vehicles.Count, "vehicle count matches, got " + c1.State.Vehicles.Count + " vs " + host.Sim.Vehicles.Count);
                Check(c1.State.Props.Count == host.Sim.Props.Count && c1.State.Props.Count >= 15, "props meta synced, got " + c1.State.Props.Count + " vs " + host.Sim.Props.Count);
                Check(c1.State.Cats[1].Skill == host.Sim.Cats[1].Skill, "client learns its own hidden skill");
                Check(c1.State.Cats[0].Skill == SkillType.None && c1.State.Cats[2].Skill == SkillType.None, "other cats' skills stay hidden on this client");

                // 3rd player joining an in-progress match must be rejected.
                var c3 = new MatchClient();
                Check(!c3.Connect("127.0.0.1", tcp, "迟到者", 1500), "late join must fail");
                Check(c3.LastError.Contains("拒绝"), "late join reason: " + c3.LastError);
                c3.Dispose();

                host.Sim.Cats[0].Stamina = 4f;
                // Spawn anchors are random now: put the two client-controlled humans on open lanes so
                // "moved left" is unambiguous regardless of where they started.
                host.Sim.DebugTeleportHuman(1, new Vec2(12f, 1.0f));
                host.Sim.DebugTeleportHuman(2, new Vec2(-10f, 1.0f));
                // Run the match in fast-forward ticks while clients send inputs.
                int guard = 0;
                bool forcedRule = false;
                while (!host.Sim.Result.Ended && guard++ < 30 * 10)
                {
                    if (!forcedRule && guard == 10)
                    {
                        forcedRule = true;
                        host.Sim.DebugForceRule(RuleType.Grooming);
                    }
                    host.ApplyNetInputs();
                    host.Sim.SetHumanInput(0, new InputCommand { MoveX = 1f });
                    host.Sim.Step();
                    host.AfterSimStep();

                    c1.SendInput(new InputCommand { MoveX = -1f });
                    c2.SendInput(new InputCommand { MoveX = -1f });
                    float now = Now();
                    c1.Pump(now);
                    c2.Pump(now);
                    Thread.Sleep(2);
                }
                Check(host.Sim.Result.Ended, "match should end");

                bool ClientsGotEnd() => c1.State.Result.Ended && c2.State.Result.Ended;
                Check(WaitUntil(ClientsGotEnd, 1500, () => { c1.Pump(Now()); c2.Pump(Now()); }), "clients should receive MatchEnd");
                Check(c1.State.Result.Reason == EndReason.TimeUpDraw, "client result reason=" + c1.State.Result.Reason);
                Check(c2.State.Result.Text == host.Sim.Result.Text, "client result text matches");

                // Let any last snapshots flow in.
                WaitUntil(() => c1.State.HasSnapshot && c2.State.HasSnapshot, 800, () => { c1.Pump(Now()); c2.Pump(Now()); });
                Check(c1.State.HasSnapshot && c2.State.HasSnapshot, "clients should have snapshots");
                Check(c1.State.Time > 2.0f, "client sim time ~ duration, got " + c1.State.Time);

                // Host applied client inputs: both client-controlled humans moved left.
                Cat h1 = host.Sim.Cats[1];
                Cat h2 = host.Sim.Cats[2];
                Check(h1.Pos.X < 10.5f, "client1 human should move left, x=" + h1.Pos.X);
                Check(h2.Pos.X < -11.5f, "client2 human should move left, x=" + h2.Pos.X);

                // Client snapshots agree with the host (within a snapshot of the end state).
                Cat ch1 = c1.State.Cats[1];
                Check(ch1.Pos.X < 11f, "snapshot client1 human x=" + ch1.Pos.X);
                Check(c1.State.Cats[2].Pos.X < -11.0f, "snapshot client2 human x=" + c1.State.Cats[2].Pos.X);
                Check(Math.Abs(c1.State.Cats[0].Stamina - 4f) < 0.3f, "stamina synced to client: " + c1.State.Cats[0].Stamina);
                // v4 snapshot: prop On bit and scoring fields reach the client.
                bool propOnOk = true;
                for (int i = 0; i < host.Sim.Props.Count && i < c1.State.Props.Count; i++)
                    if (host.Sim.Props[i].On != c1.State.Props[i].On) propOnOk = false;
                Check(propOnOk, "prop On bit synced");
                Check(Math.Abs(c1.State.Cats[0].ScoreTotalMirror - host.Sim.Cats[0].ScoreTotal) <= 8,
                    "score total synced: client=" + c1.State.Cats[0].ScoreTotalMirror + " host=" + host.Sim.Cats[0].ScoreTotal);

                // Events (rules) reached the clients over TCP.
                int ruleStarts = 0;
                for (int i = 0; i < c1.State.Events.Count; i++) if (c1.State.Events[i].Kind == SimEventKind.RuleStart) ruleStarts++;
                Check(ruleStarts >= 1, "client should receive rule start events, got " + ruleStarts);
                int hostRules = 0;
                for (int i = 0; i < host.Sim.Events.Count; i++) if (host.Sim.Events[i].Kind == SimEventKind.RuleStart) hostRules++;
                Check(c2.State.Events.Count >= hostRules, "client events should match host count, got " + c2.State.Events.Count + " vs " + hostRules);

                // Host leaving disconnects clients.
                host.Dispose();
                bool Disconnected() => c1.Disconnected && c2.Disconnected;
                Check(WaitUntil(Disconnected, 2000, () => { c1.Pump(Now()); c2.Pump(Now()); }), "clients should see disconnect");
                Check(!c1.Connected && !c2.Connected, "clients should be marked disconnected");
                Check(c1.State.Result.Ended, "result remains ended");
            }
            finally
            {
                c1.Dispose();
                c2.Dispose();
                server.Dispose();
            }
        }
    }
}

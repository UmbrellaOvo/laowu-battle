using System;
using System.Collections.Generic;
using LaoWu.Core;
using LaoWu.Core.Net;

namespace LaoWu.Tests
{
    /// <summary>Tests for M17: zany new props (portal, trampoline, cannon, black hole, rain cloud, giant fan, catnip bomb, yarn ball, UFO).</summary>
    internal static class M17Tests
    {
        public static void RunAll(Action<string, Action> run)
        {
            run("M17 portal: paired teleport", TestPortal);
            run("M17 trampoline & cannon: launch forward", TestTrampolineCannon);
            run("M17 black hole: pulls cats in then bursts", TestBlackHole);
            run("M17 rain cloud: wets zone then lightning", TestRainCloud);
            run("M17 giant fan: blows forward cone", TestGiantFan);
            run("M17 catnip bomb: heals + catnip buff in radius", TestCatnipBomb);
            run("M17 yarn ball: bowling hit along facing", TestYarnBall);
            run("M17 UFO: abducts nearest other cat far away", TestUfo);
            run("M17 prompts, codex & prop counts", TestPromptsAndCounts);
            run("M17 snapshot: wide ItemMask bits >= 16 round trip", TestSnapshotWideMask);
        }

        private static void Check(bool cond, string msg)
        {
            if (!cond) throw new Exception(msg);
        }

        private static void Near(float a, float b, float eps, string msg)
        {
            if (float.IsNaN(a) || Math.Abs(a - b) > eps) throw new Exception(msg + " expected " + b + " got " + a);
        }

        private static MatchConfig Quiet(int humans, int ai)
        {
            return new MatchConfig
            {
                RandomProps = false, MapEventMode = -1,
                HumanPlayers = humans,
                AiCount = ai,
                AutoAiCount = false,
                FirstRuleDelay = 99999f,
                RuleInterval = 99999f,
                LightSpawnInterval = 99999f,
                LightTriggerRadius = 0.01f,
                CritterSpawnInterval = 99999f,
                CritterMax = 0,
                HideTriggerExtra = -5f,
                AiVisionRange = 0f,
                AiMarkedVisionRange = 0f,
                MovingCars = 0,
                ParkedCars = 0,
                MatchDuration = 600f,
                Seed = 171701
            };
        }

        private static Prop FindProp(Simulation sim, PropType type, int index = 0)
        {
            int seen = 0;
            for (int i = 0; i < sim.Props.Count; i++)
            {
                if (sim.Props[i].Type != type) continue;
                if (seen == index) return sim.Props[i];
                seen++;
            }
            return null;
        }

        private static Cat FirstAi(Simulation sim)
        {
            for (int i = 0; i < sim.Cats.Count; i++) if (!sim.Cats[i].IsHuman) return sim.Cats[i];
            return null;
        }

        private static void ParkAi(Cat ai)
        {
            if (ai == null) return;
            ai.Pos = new Vec2(0f, 0f);
            ai.Vel = Vec2.Zero;
            ai.AiIdleTimer = 9999f;
            ai.AttackCooldown = 9999f;
        }

        private static void Interact(Simulation sim)
        {
            sim.SetHumanInput(0, new InputCommand { Interact = true });
            sim.Step();
            sim.SetHumanInput(0, new InputCommand());
        }

        private static void TestPortal()
        {
            var sim = new Simulation(Quiet(1, 1));
            ParkAi(FirstAi(sim));
            Cat h = sim.FindHuman(0);
            Prop a = FindProp(sim, PropType.Portal, 0);
            Prop b = FindProp(sim, PropType.Portal, 1);
            Check(a != null && b != null && a.Available && b.Available, "two portals ready");
            sim.DebugTeleportHuman(0, a.Pos + new Vec2(0f, -(a.Radius + 0.6f)));
            Interact(sim);
            float d = Vec2.Distance(h.Pos, b.Pos);
            Check(d < 1.6f, "teleported to the other portal, d=" + d);
            Check(!a.Available && !b.Available, "both portals on cooldown");
            Check(h.State == CatState.Reflex, "brief startle after portal hop");
            sim.StepSeconds(2.4f);
            Check(a.Available && b.Available, "portals recharge");
        }

        private static void TestTrampolineCannon()
        {
            var cfg = Quiet(1, 1);
            // Trampoline: launches into the air (intangible), expands vision, crushes the trampoline
            var sim = new Simulation(cfg);
            ParkAi(FirstAi(sim));
            Cat h = sim.FindHuman(0);
            Prop tr = FindProp(sim, PropType.Trampoline, 0);
            Check(tr != null && tr.Available, "trampoline ready");
            Vec2 start = tr.Pos + new Vec2(0f, -(tr.Radius + 0.6f));
            sim.DebugTeleportHuman(0, start);
            h.Facing = 0f;
            Interact(sim);
            Check(h.State == CatState.Airborne && h.AirTimer > 0f, "trampoline launches cat airborne");
            Check(!tr.Available && tr.Respawning, "trampoline crushed and waiting to respawn");
            Check((h.ItemMask & (1UL << Scoring.ItemTrampoline)) != 0, "trampoline codex bit");
            sim.DebugDamage(h.Id, 3f);
            Near(h.Hp, cfg.CatMaxHp, 0.001f, "airborne cat ignores damage");
            sim.StepSeconds(cfg.TrampolineAirTime + 0.25f);
            Check(h.State == CatState.Normal, "landed after air time");
            float moved = Vec2.Distance(h.Pos, start);
            Check(moved > 3.0f, "landed ahead of the trampoline, moved=" + moved);
            sim.StepSeconds(cfg.TrampolineRespawn + 0.4f);
            Check(tr.Available && !tr.Respawning, "trampoline reappears at a random spot");

            // Cannon unchanged (still blasts 8m forward)
            var sim2 = new Simulation(cfg);
            ParkAi(FirstAi(sim2));
            Cat h2 = sim2.FindHuman(0);
            Prop cn = FindProp(sim2, PropType.Cannon, 1);
            Check(cn != null && cn.Available, "cannon ready");
            Vec2 cstart = cn.Pos + new Vec2(0f, -(cn.Radius + 0.6f));
            sim2.DebugTeleportHuman(0, cstart);
            h2.Facing = (float)Math.PI;
            Interact(sim2);
            float cmoved = Vec2.Distance(h2.Pos, cstart);
            Check(cmoved > 3.5f, "cannon blasted far, moved=" + cmoved);
            Check(h2.State == CatState.Reflex && h2.Reflex == ReflexType.Startle, "cannon startle");
            Check(!cn.Available, "cannon cooldown");
            sim2.StepSeconds(cfg.CannonCooldown + 0.3f);
            Check(cn.Available, "cannon recharges");
        }
        private static void TestBlackHole()
        {
            var cfg = Quiet(1, 2);
            var sim = new Simulation(cfg);
            Cat h = sim.FindHuman(0);
            Cat ai = FirstAi(sim);
            Prop bh = FindProp(sim, PropType.BlackHole);
            Check(bh != null && bh.Available && !bh.On && !bh.Broken, "black hole ready & off");
            sim.DebugTeleportHuman(0, bh.Pos + new Vec2(0f, -1.5f));
            ai.Pos = bh.Pos + new Vec2(0f, 7.0f);
            ai.Vel = Vec2.Zero;
            ai.AiIdleTimer = 999f;
            ai.AttackCooldown = 999f;
            ai.MaxHp = 100f; ai.Hp = 100f;
            h.MaxHp = 100f; h.Hp = 100f;
            Interact(sim);
            Check(bh.On && !bh.Available, "black hole suction active");
            Near(bh.Timer, cfg.BlackHoleSuctionDuration, 0.05f, "suction duration");
            float d0 = Vec2.Distance(ai.Pos, bh.Pos);
            sim.StepSeconds(2.0f);
            float d1 = Vec2.Distance(ai.Pos, bh.Pos);
            Check(d1 < d0 - 0.8f, "global suction pulls cats across the map: " + d0 + " -> " + d1);
            sim.StepSeconds(2.0f);
            float d2 = Vec2.Distance(ai.Pos, bh.Pos);
            Check(d2 < d1 + 0.2f, "pull continues with ramped strength: " + d1 + " -> " + d2);
            sim.StepSeconds(cfg.BlackHoleSuctionDuration + 0.5f);
            Check(!bh.On && !bh.Available && bh.Broken, "black hole disappears for good after suction");
            float hpAfter = ai.Hp;
            sim.StepSeconds(20f);
            Check(!bh.Available && bh.Broken, "black hole never respawns");
            Check(ai.Hp <= hpAfter + 0.001f, "suction has no burst damage");
        }
        private static void TestRainCloud()
        {
            var cfg = Quiet(1, 1);
            var sim = new Simulation(cfg);
            Cat h = sim.FindHuman(0);
            Cat ai = FirstAi(sim);
            Prop rc = FindProp(sim, PropType.RainCloud, 0);
            Check(rc != null && rc.Available && !rc.On, "rain cloud ready & off");
            sim.DebugTeleportHuman(0, rc.Pos + new Vec2(0f, -1.0f));
            ai.Pos = rc.Pos + new Vec2(1.5f, 0f);
            ai.AiIdleTimer = 999f;
            ai.AttackCooldown = 999f;
            Interact(sim);
            Check(rc.On && !rc.Available, "rain cloud raining");
            sim.StepSeconds(0.2f);
            Check(ai.WetTimer > 0f, "cat in rain gets soaked");
            sim.StepSeconds(cfg.RainCloudDuration + 0.2f);
            Check(!rc.On && !rc.Available, "cloud dispersed, cooldown");
            Near(rc.Timer, cfg.RainCloudRespawn, 0.5f, "respawn timer");
            bool struck = humanDamaged(h, cfg) || humanDamaged(ai, cfg);
            Check(struck, "lightning struck one cat in the rain zone (h=" + h.Hp + " ai=" + ai.Hp + ")");
            sim.StepSeconds(cfg.RainCloudRespawn + 0.4f);
            Check(rc.Available && !rc.On, "rain cloud recharges");
        }

        private static bool humanDamaged(Cat c, MatchConfig cfg)
        {
            return c.Hp <= cfg.CatMaxHp - cfg.RainCloudLightningDamage + 0.001f;
        }

        private static void TestGiantFan()
        {
            var cfg = Quiet(1, 1);
            var sim = new Simulation(cfg);
            Cat h = sim.FindHuman(0);
            Cat ai = FirstAi(sim);
            Prop fan = FindProp(sim, PropType.GiantFan, 0);
            Check(fan != null && fan.Available, "fan ready");
            sim.DebugTeleportHuman(0, fan.Pos + new Vec2(0f, -(fan.Radius + 0.6f)));
            h.Facing = (float)Math.PI * 0.5f;
            ai.Pos = fan.Pos + new Vec2(0f, 2.2f);
            ai.Vel = Vec2.Zero;
            ai.AiIdleTimer = 999f;
            ai.AttackCooldown = 999f;
            float y0 = ai.Pos.Y;
            Interact(sim);
            Check(ai.State == CatState.Reflex && ai.Reflex == ReflexType.Startle, "AI in cone is startled by the fan");
            Check(ai.Pos.Y > y0 + 0.4f, "AI blown forward, y " + y0 + " -> " + ai.Pos.Y);
            Check(h.State == CatState.Normal, "user behind the fan is safe");
            Check(!fan.Available, "fan cooldown");
            sim.StepSeconds(cfg.GiantFanCooldown + 0.3f);
            Check(fan.Available, "fan recharges");
        }

        private static void TestCatnipBomb()
        {
            var cfg = Quiet(1, 1);
            var sim = new Simulation(cfg);
            Cat h = sim.FindHuman(0);
            Cat ai = FirstAi(sim);
            Prop bomb = FindProp(sim, PropType.CatnipBomb);
            Check(bomb != null && bomb.Available, "catnip bomb ready");
            sim.DebugTeleportHuman(0, bomb.Pos + new Vec2(0f, -(bomb.Radius + 0.6f)));
            h.Hp = 8f;
            ai.Pos = bomb.Pos + new Vec2(1.5f, 0f);
            ai.Hp = 5f;
            ai.AiIdleTimer = 999f;
            ai.AttackCooldown = 999f;
            Interact(sim);
            Check(ai.CatnipTimer > cfg.CatnipBombDuration - 0.5f, "AI got catnip zoomies, timer=" + ai.CatnipTimer);
            Check(h.CatnipTimer > cfg.CatnipBombDuration - 0.5f, "user got catnip zoomies");
            Near(ai.Hp, 6f, 0.001f, "AI healed +1");
            Near(h.Hp, 9f, 0.001f, "user healed +1");
            Check(!bomb.Available, "bomb cooldown");
            sim.StepSeconds(cfg.CatnipBombRespawn + 0.4f);
            Check(bomb.Available, "bomb recharges");
        }

        private static void TestYarnBall()
        {
            var cfg = Quiet(1, 1);
            var sim = new Simulation(cfg);
            Cat h = sim.FindHuman(0);
            Cat ai = FirstAi(sim);
            Prop ball = FindProp(sim, PropType.YarnBall, 0);
            Check(ball != null && ball.Available, "yarn ball ready");
            sim.DebugTeleportHuman(0, ball.Pos + new Vec2(0f, -(ball.Radius + 0.6f)));
            h.Facing = (float)Math.PI * 0.5f;
            ai.Pos = ball.Pos + new Vec2(0f, 2.1f);
            ai.Hp = cfg.CatMaxHp;
            ai.AiIdleTimer = 999f;
            ai.AttackCooldown = 999f;
            Interact(sim);
            Near(ai.Hp, cfg.CatMaxHp - cfg.YarnBallDamage, 0.001f, "yarn ball bowling hit for 2, hp=" + ai.Hp);
            Check(!ball.Available, "ball cooldown");
            sim.StepSeconds(cfg.YarnBallCooldown + 0.3f);
            Check(ball.Available, "ball returns");
        }

        private static void TestUfo()
        {
            var cfg = Quiet(1, 1);
            var sim = new Simulation(cfg);
            Cat h = sim.FindHuman(0);
            Cat ai = FirstAi(sim);
            Prop ufo = FindProp(sim, PropType.Ufo);
            Check(ufo != null && ufo.Available, "UFO ready");
            sim.DebugTeleportHuman(0, ufo.Pos + new Vec2(0f, -(ufo.Radius + 0.6f)));
            Vec2 before = ufo.Pos + new Vec2(1.6f, 0f);
            ai.Pos = before;
            ai.Vel = Vec2.Zero;
            ai.AiIdleTimer = 999f;
            ai.AttackCooldown = 999f;
            Interact(sim);
            float moved = Vec2.Distance(ai.Pos, before);
            Check(!ai.Dead, "abducted cat is alive");
            Check(moved > 6f, "cat was teleported far away, moved=" + moved);
            Check(ai.State == CatState.Reflex && ai.Reflex == ReflexType.Startle, "abduction startle");
            Check(Vec2.Distance(h.Pos, ufo.Pos) < 3f, "UFO user stays put");
            Check(!ufo.Available, "UFO cooldown");
            sim.StepSeconds(cfg.UfoCooldown + 0.4f);
            Check(ufo.Available, "UFO returns");
        }

        private static void TestPromptsAndCounts()
        {
            PropType[] types =
            {
                PropType.Portal, PropType.Trampoline, PropType.Cannon, PropType.BlackHole, PropType.RainCloud,
                PropType.GiantFan, PropType.CatnipBomb, PropType.YarnBall, PropType.Ufo,
                PropType.InvisibilityCloak, PropType.BananaPeel, PropType.ClothStrip, PropType.BouncyGlue,
                PropType.LongKnife, PropType.Radar, PropType.Skateboard, PropType.GlassBottle
            };
            ulong mask = 0;
            foreach (PropType t in types)
            {
                Check(Prop.IsInteractiveType(t), "interactive type " + t);
                var p = new Prop { Type = t, Available = true, On = false, Radius = 0.6f };
                Check(p.IsInteractable, "interactable " + t);
                int bit = Scoring.ItemBit(t);
                Check(bit >= 20 && bit < Scoring.ItemCount, "codex bit for " + t + " = " + bit);
                mask |= 1UL << bit;
                string action = PromptLogic.PromptAction(p);
                Check(!string.IsNullOrEmpty(action) && action != "互动", "prompt action " + t + " = " + action);
                Check(PromptLogic.PromptHeight(t) > 0.5f, "prompt height " + t);
            }
            Check(Scoring.CountBits(mask, Scoring.ItemCount) == 17, "17 distinct codex bits");
            Check(Scoring.ItemCount == 37 && Scoring.ItemNames.Length == 37, "codex size 37");
            var blackHole = new Prop { Type = PropType.BlackHole, Available = true, On = true };
            Check(!blackHole.IsInteractable, "active black hole is not interactable");

            Check(MapProps.Spawns.Length == 180, "180 props, got " + MapProps.Spawns.Length);
            int[] counts = new int[types.Length];
            for (int i = 0; i < MapProps.Spawns.Length; i++)
            {
                for (int k = 0; k < types.Length; k++) if (MapProps.Spawns[i].Type == types[k]) counts[k]++;
            }
            int[] expected = { 2, 2, 2, 1, 2, 2, 1, 2, 1, 2, 2, 2, 2, 2, 2, 2, 2 };
            for (int k = 0; k < types.Length; k++)
                Check(counts[k] == expected[k], types[k] + " count expected " + expected[k] + " got " + counts[k]);
        }

        private static void TestSnapshotWideMask()
        {
            var cfg = Quiet(1, 1);
            var sim = new Simulation(cfg, new[] { "甲" });
            Cat h = sim.FindHuman(0);
            ulong wide = (1UL << Scoring.ItemPortal) | (1UL << Scoring.ItemUfo) | (1UL << Scoring.ItemShockBox) | 1UL;
            h.ItemMask = wide;

            var metas = new List<CatMeta>();
            for (int i = 0; i < sim.Cats.Count; i++)
            {
                Cat c = sim.Cats[i];
                metas.Add(new CatMeta { Kind = c.Kind, PlayerSlot = c.PlayerSlot, ColorIndex = c.ColorIndex, CoatPattern = c.CoatPattern, Name = c.Name });
            }
            var propMetas = new List<PropMeta>();
            for (int i = 0; i < sim.Props.Count; i++)
            {
                Prop p = sim.Props[i];
                propMetas.Add(new PropMeta { Type = p.Type, Pos = p.Pos, Radius = p.Radius });
            }
            var cs = new ClientState();
            cs.Init(cfg, metas, propMetas, 0, (int)h.Skill);
            cs.ApplySnapshot(SnapshotCodec.Encode(sim));
            Cat ch = cs.Cats[0];
            Check(ch.ItemMask == wide, "wide item mask synced: " + ch.ItemMask + " vs " + wide);
            Prop hostBh = FindProp(sim, PropType.BlackHole);
            Check(cs.Props[hostBh.Id].On == false, "black hole On=false synced to client");
            Prop hostPortal = FindProp(sim, PropType.Portal, 0);
            Check(cs.Props[hostPortal.Id].Available, "portal available bit synced");
        }
    }
}

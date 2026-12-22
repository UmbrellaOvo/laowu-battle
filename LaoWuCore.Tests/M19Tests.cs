using System;
using System.Collections.Generic;
using LaoWu.Core;
using LaoWu.Core.Net;

namespace LaoWu.Tests
{
    /// <summary>Tests for M19: rhythm rule, bouncy props rule, ice rink, ocean feast event, longer violation protest, relocated prop respawns.</summary>
    internal static class M19Tests
    {
        public static void RunAll(Action<string, Action> run)
        {
            run("M19 rhythm rule: >=80% beats passes, missing violates", TestRhythmRule);
            run("M19 bouncy rule: permanent prop-side bounce, unlimited", TestBouncyRule);
            run("M19 ice rink: slippery momentum inside, normal control outside", TestIceRink);
            run("M19 ocean feast: walking fish wave carries then flings cats", TestOceanFeast);
            run("M19 violation: AI protesters follow the violator much longer", TestViolationFollowsLonger);
            run("M19 relocating props: vanish when used, respawn at a random valid spot", TestRelocatingProps);
            run("M19 snapshot: bouncy/respawning bits & rhythm counters mirror", TestSnapshotM19);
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
                Seed = 191901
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
            ai.Pos = new Vec2(40f, -23.5f);
            ai.Vel = Vec2.Zero;
            ai.AiIdleTimer = 9999f;
            ai.AttackCooldown = 9999f;
            ai.AiWanderTimer = 9999f;
        }

        private static int CountEvents(Simulation sim, SimEventKind kind, RuleType rule = RuleType.None)
        {
            int n = 0;
            for (int i = 0; i < sim.Events.Count; i++)
            {
                if (sim.Events[i].Kind != kind) continue;
                if (rule != RuleType.None && sim.Events[i].Rule != rule) continue;
                n++;
            }
            return n;
        }

        private static void TestRhythmRule()
        {
            var cfg = Quiet(1, 1);
            // --- pass: tap G near every beat ---
            var sim = new Simulation(cfg);
            ParkAi(FirstAi(sim));
            Cat h = sim.FindHuman(0);
            sim.DebugForceRule(RuleType.RhythmCat);
            Check(sim.ActiveRule == RuleType.RhythmCat, "rhythm rule active");
            int n = cfg.RhythmNotes;
            int nextBeat = 0;
            int guard = 0;
            while (sim.ActiveRule == RuleType.RhythmCat && guard++ < 800)
            {
                float elapsed = sim.RuleDuration - sim.RuleTimeLeft;
                bool want = false;
                if (nextBeat < n)
                {
                    float beatT = 0.5f * cfg.RhythmBeatInterval + nextBeat * cfg.RhythmBeatInterval;
                    if (elapsed >= beatT - 0.05f && elapsed <= beatT + 0.02f) want = true;
                }
                sim.SetHumanInput(0, new InputCommand { Groom = want });
                sim.Step();
                if (want) nextBeat++;
                sim.SetHumanInput(0, new InputCommand());
            }
            Check(sim.ActiveRule == RuleType.None, "rhythm rule ended");
            Check(h.RhythmHits == n, "perfect run hit every beat: " + h.RhythmHits + "/" + n);
            Check(h.LastViolatedInstance != 1, "passing rhythm does not violate");
            Check(CountEvents(sim, SimEventKind.Violation, RuleType.RhythmCat) == 0, "no violation on >=80%");
            Check(h.ScoreRules >= cfg.RuleScorePerPass, "passing awards rule score, got " + h.ScoreRules);

            // --- fail: no input at all, all beats missed ---
            var sim2 = new Simulation(cfg);
            ParkAi(FirstAi(sim2));
            Cat h2 = sim2.FindHuman(0);
            h2.ScoreRules = 0;
            sim2.DebugForceRule(RuleType.RhythmCat);
            sim2.StepSeconds(sim2.RuleDuration + 0.3f);
            Check(sim2.ActiveRule == RuleType.None, "fail run ended");
            Check(h2.RhythmMisses >= n, "missed all beats: " + h2.RhythmMisses);
            Check(CountEvents(sim2, SimEventKind.Violation, RuleType.RhythmCat) >= 1, "missing rhythm violates");
            Check(h2.ProtestTimer > 0f, "violator gets protest timer");
            Check(h2.ScoreRules == 0, "violator gets no rule bonus");
        }

        private static void TestBouncyRule()
        {
            var cfg = Quiet(1, 1);
            var sim = new Simulation(cfg);
            ParkAi(FirstAi(sim));
            Cat h = sim.FindHuman(0);
            sim.DebugForceRule(RuleType.BouncyProps);
            Check(sim.ActiveRule == RuleType.BouncyProps, "bouncy rule active");
            int bouncy = 0;
            Prop trap = null;
            for (int i = 0; i < sim.Props.Count; i++)
            {
                if (!sim.Props[i].Bouncy) continue;
                bouncy++;
                if (trap == null && sim.Props[i].Available && !Prop.IsCarryableType(sim.Props[i].Type)) trap = sim.Props[i];
            }
            Check(bouncy > 0 && bouncy <= cfg.BouncyPropCount, "some props are bouncy: " + bouncy);
            Check(trap != null, "bouncy trap prop available");
            sim.DebugTeleportHuman(0, trap.Pos + new Vec2(0f, -(trap.Radius + 0.55f)));
            Vec2 before = h.Pos;
            Vec2 propBefore = trap.Pos;
            sim.SetHumanInput(0, new InputCommand { Interact = true });
            sim.Step();
            sim.SetHumanInput(0, new InputCommand());
            Check(trap.InFlight && !trap.Available, "bouncy prop itself is launched away");
            Check(h.State == CatState.Normal && Vec2.Distance(h.Pos, before) < 0.7f, "the cat is NOT launched this time");
            Check(trap.Bouncy, "bouncy prop stays bouncy");
            sim.StepSeconds(cfg.BouncyThrowFlight + 0.5f);
            Check(trap.Available && trap.Bouncy, "bouncy prop lands and stays bouncy");
            Check(Vec2.Distance(trap.Pos, propBefore) > 1.0f, "bouncy prop moved to a new spot");
            sim.StepSeconds(cfg.BouncyRuleDuration + 0.4f);
            Check(sim.ActiveRule == RuleType.None, "bouncy rule ended");
            Check(trap.Bouncy, "bouncy status persists after the rule ends (not time-limited)");
        }
        private static void TestIceRink()
        {
            var cfg = Quiet(1, 1);
            // normal ground: releasing the key stops almost immediately
            var normal = new Simulation(cfg);
            ParkAi(FirstAi(normal));
            Cat hn = normal.FindHuman(0);
            normal.DebugTeleportHuman(0, new Vec2(0f, 0f));
            normal.SetHumanInput(0, new InputCommand { MoveX = 1f });
            normal.StepSeconds(0.45f);
            normal.SetHumanInput(0, new InputCommand());
            Vec2 n0 = hn.Pos;
            normal.StepSeconds(0.45f);
            float normalCoast = Vec2.Distance(hn.Pos, n0);
            Check(normalCoast < 0.35f, "normal ground stops fast, coast=" + normalCoast);

            // ice rink at the plaza center
            var sim = new Simulation(cfg);
            ParkAi(FirstAi(sim));
            Cat h = sim.FindHuman(0);
            sim.DebugTeleportHuman(0, new Vec2(0f, 0f));
            sim.DebugForceRule(RuleType.IceRink, new Vec2(0f, 0f));
            Check(sim.ActiveRule == RuleType.IceRink, "ice rule active");
            Check(Vec2.Distance(sim.RuleZoneCenter, new Vec2(0f, 0f)) < 0.4f, "ice zone center near plaza");
            Check(sim.RuleZoneRadius >= 5f, "ice radius large: " + sim.RuleZoneRadius);
            sim.SetHumanInput(0, new InputCommand { MoveX = 1f });
            sim.StepSeconds(0.45f);
            sim.SetHumanInput(0, new InputCommand());
            float slideSpeed = h.SlideVel.Length;
            Check(slideSpeed > 1.5f, "momentum built up on ice: " + slideSpeed);
            Vec2 p0 = h.Pos;
            sim.StepSeconds(0.45f);
            float iceCoast = Vec2.Distance(h.Pos, p0);
            Check(iceCoast > normalCoast + 0.4f, "ice has much larger inertia: ice=" + iceCoast + " normal=" + normalCoast);
            sim.StepSeconds(cfg.IceDuration + 0.4f);
            Check(sim.ActiveRule == RuleType.None, "ice rule ended");
            sim.SetHumanInput(0, new InputCommand());
            sim.Step();
            Check(h.SlideVel.Length < 0.05f, "momentum cleared after the rink melts");
        }

        private static void TestOceanFeast()
        {
            var cfg = Quiet(1, 1);
            var sim = new Simulation(cfg);
            Cat h = sim.FindHuman(0);
            ParkAi(FirstAi(sim));
            sim.DebugTriggerFishFeast();
            Critter fish = null;
            int fishCount = 0;
            for (int i = 0; i < sim.Critters.Count; i++)
            {
                Critter c = sim.Critters[i];
                if (c.Kind != CritterKind.WalkingFish || !c.Active) continue;
                fishCount++;
                if (fish == null) fish = c;
            }
            Check(fishCount == cfg.FishFeastCount, "a wave of walking fish spawned: " + fishCount);
            Check(fish != null, "fish exists");
            sim.DebugTeleportHuman(0, fish.Pos + new Vec2(0f, 1.0f));
            bool carried = false;
            int guard = 0;
            while (!carried && guard++ < 120)
            {
                sim.Step();
                if (h.State == CatState.Reflex && h.Reflex == ReflexType.FishCarry) carried = true;
            }
            Check(carried, "walking fish grabbed the nearby cat");
            Vec2 carryPos = h.Pos;
            Vec2 fishBefore = fish.Pos;
            sim.StepSeconds(cfg.FishFeastCarryTime * 0.6f);
            Check(Vec2.Distance(h.Pos, fish.Pos) < 1.2f, "cat is being carried along with the fish");
            Check(Vec2.Distance(fish.Pos, fishBefore) > 0.8f, "fish keeps marching while carrying, moved " + Vec2.Distance(fish.Pos, fishBefore));
            sim.StepSeconds(cfg.FishFeastCarryTime * 0.4f + 0.15f);
            Check(Vec2.Distance(h.Pos, carryPos) > 2.0f, "cat was thrown far forward, moved " + Vec2.Distance(h.Pos, carryPos));
            Check(h.State == CatState.Reflex && h.Reflex == ReflexType.Startle, "thrown cat is startled after the fling");
            int grabMsg = 0, throwMsg = 0;
            for (int i = 0; i < sim.Events.Count; i++)
            {
                string t = sim.Events[i].Text ?? "";
                if (t.Contains("扛走了")) grabMsg++;
                if (t.Contains("扔飞")) throwMsg++;
            }
            Check(grabMsg >= 1 && throwMsg >= 1, "feast events emitted: grab=" + grabMsg + " throw=" + throwMsg);
            sim.StepSeconds(cfg.FishFeastLifetime + 2f);
            for (int i = 0; i < sim.Critters.Count; i++)
                Check(!(sim.Critters[i].Kind == CritterKind.WalkingFish && sim.Critters[i].Active), "fish leave after the feast");
        }

        private static void TestViolationFollowsLonger()
        {
            var cfg = Quiet(1, 1);
            var sim = new Simulation(cfg);
            Cat h = sim.FindHuman(0);
            sim.DebugTeleportHuman(0, new Vec2(-14f, -1f));
            Cat ai = FirstAi(sim);
            ai.Pos = h.Pos + new Vec2(2.2f, 0f);
            ai.AiIdleTimer = 0f;
            ai.AttackCooldown = 9999f;
            sim.DebugForceRule(RuleType.Grooming);
            sim.StepSeconds(cfg.GroomReactionWindow + 0.4f);
            Check(h.ProtestTimer >= 10f, "violator protest lasts much longer: " + h.ProtestTimer);
            Check(ai.AiStandoffTargetId == h.Id && ai.AiStandoffTimer >= 10f, "AI standoff lasts much longer: " + ai.AiStandoffTimer);
            // The violator runs away: the protesters keep following instead of stopping after 5s.
            sim.DebugTeleportHuman(0, h.Pos + new Vec2(7f, 0f));
            sim.StepSeconds(2.5f);
            Check(ai.AiStandoffTargetId == h.Id && ai.AiStandoffTimer >= 5f, "AI still following after 2.5s");
            Check(Vec2.Distance(ai.Pos, h.Pos) < 8.5f, "AI followed the violator, dist=" + Vec2.Distance(ai.Pos, h.Pos));
        }

        private static void TestRelocatingProps()
        {
            var cfg = Quiet(1, 1);
            var sim = new Simulation(cfg);
            Cat h = sim.FindHuman(0);
            ParkAi(FirstAi(sim));
            Prop snack = FindProp(sim, PropType.FishSnack);
            Check(snack != null && snack.Available, "snack available");
            Vec2 oldPos = snack.Pos;
            h.Hp = 5f;
            sim.DebugTeleportHuman(0, snack.Pos + new Vec2(0f, -0.45f));
            sim.SetHumanInput(0, new InputCommand { Interact = true });
            sim.Step();
            sim.SetHumanInput(0, new InputCommand());
            Check(!snack.Available && snack.Respawning, "used snack vanished into respawn state");
            Near(h.Hp, 5f + cfg.FishSnackHeal, 0.001f, "snack effect still worked");
            sim.StepSeconds(cfg.FishSnackRespawn + 0.5f);
            Check(snack.Available && !snack.Respawning, "snack reappeared");
            float moved = Vec2.Distance(snack.Pos, oldPos);
            Check(moved > 2.0f, "snack respawned at a different place, moved=" + moved);
            Check(!Arena.IsBlocked(snack.Pos, 0.3f, sim.BuildingDownMask), "respawn spot is walkable");
            Check(Vec2.Distance(sim.ResolveStaticCollision(snack.Pos, 0.45f), snack.Pos) < 0.2f, "respawn spot is not inside solid props");

            Prop bowl = FindProp(sim, PropType.FoodBowl);
            Check(bowl != null && bowl.Available, "bowl available");
            Vec2 bowlOld = bowl.Pos;
            h.Hp = 4f;
            sim.DebugTeleportHuman(0, bowl.Pos + new Vec2(0f, -(bowl.Radius + 0.45f)));
            sim.SetHumanInput(0, new InputCommand { Interact = true });
            sim.Step();
            sim.SetHumanInput(0, new InputCommand());
            Check(!bowl.Available && bowl.Respawning, "bowl hidden/respawning after use");
            sim.StepSeconds(cfg.FoodBowlEatDuration + cfg.FoodBowlRespawn + 0.6f);
            Check(bowl.Available && !bowl.Respawning, "bowl reappeared");
            Check(Vec2.Distance(bowl.Pos, bowlOld) > 2.0f, "bowl respawned elsewhere");
        }

        private static void TestSnapshotM19()
        {
            var cfg = Quiet(1, 1);
            var sim = new Simulation(cfg);
            Cat h = sim.FindHuman(0);
            h.RhythmHits = 7;
            h.RhythmMisses = 2;
            Prop snack = FindProp(sim, PropType.FishSnack);
            snack.Available = false;
            snack.Respawning = true;
            snack.Timer = 5f;
            Prop catnip = FindProp(sim, PropType.Catnip);
            catnip.Bouncy = true;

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
            Check(cs.Cats[0].RhythmHits == 7 && cs.Cats[0].RhythmMisses == 2, "rhythm counters synced");
            Check(cs.Props[snack.Id].Respawning && !cs.Props[snack.Id].Available, "respawning bit synced");
            Check(cs.Props[catnip.Id].Bouncy, "bouncy bit synced");
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using LaoWu.Core;
using LaoWu.Core.Net;

namespace LaoWu.Tests
{
    /// <summary>Tests for M18: random props, late-game map events (train / giant rat / tornado / meteor shower), AI aggression modes, day cycle.</summary>
    internal static class M18Tests
    {
        public static void RunAll(Action<string, Action> run)
        {
            run("M18 props: random subset per match (seed-deterministic, core minimums kept)", TestRandomProps);
            run("M18 train: warning, crosses map, -4 HP, smashes houses, wrecks cars as obstacles", TestTrain);
            run("M18 giant rat: permanent 30 HP boss, bites for 1, attackable", TestGiantRat);
            run("M18 tornado & meteor shower: pull/fling and sequential meteors", TestTornadoAndShower);
            run("M18 settings: AI aggression modes & time flow", TestSettingsModes);
            run("M18 snapshot: event state, building mask, wrecked car, giant rat, config scalars", TestSnapshotM18);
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
                Seed = 181801
            };
        }

        private static Cat FirstAi(Simulation sim)
        {
            for (int i = 0; i < sim.Cats.Count; i++) if (!sim.Cats[i].IsHuman) return sim.Cats[i];
            return null;
        }

        private static void ParkAi(Cat ai)
        {
            if (ai == null) return;
            ai.Pos = new Vec2(-40f, -23.5f);
            ai.Vel = Vec2.Zero;
            ai.AiIdleTimer = 9999f;
            ai.AttackCooldown = 9999f;
            ai.AiWanderTimer = 9999f;
        }

        private static void TestRandomProps()
        {
            MatchConfig Cfg(int seed)
            {
                return new MatchConfig
                {
                    RandomProps = true, MapEventMode = -1,
                    HumanPlayers = 1, AiCount = 1, AutoAiCount = false,
                    FirstRuleDelay = 99999f, RuleInterval = 99999f, LightSpawnInterval = 99999f, CritterSpawnInterval = 99999f, CritterMax = 0,
                    MovingCars = 0, ParkedCars = 0, HideTriggerExtra = -5f, Seed = seed
                };
            }
            var a = new Simulation(Cfg(111));
            var b = new Simulation(Cfg(111));
            var c = new Simulation(Cfg(222));
            Check(a.Props.Count < 164, "random subset should be fewer than the 164 layout props, got " + a.Props.Count);
            Check(a.Props.Count > 45, "random subset should still be rich, got " + a.Props.Count);
            Check(a.Props.Count == b.Props.Count, "same seed same prop count");
            bool same = true;
            for (int i = 0; i < a.Props.Count && i < b.Props.Count; i++)
            {
                if (a.Props[i].Type != b.Props[i].Type || Vec2.Distance(a.Props[i].Pos, b.Props[i].Pos) > 0.001f) { same = false; break; }
            }
            Check(same, "same seed reproduces the same prop layout");
            bool differs = a.Props.Count != c.Props.Count;
            if (!differs)
            {
                for (int i = 0; i < a.Props.Count && i < c.Props.Count; i++)
                {
                    if (a.Props[i].Type != c.Props[i].Type || Vec2.Distance(a.Props[i].Pos, c.Props[i].Pos) > 0.001f) { differs = true; break; }
                }
            }
            Check(differs, "different seeds roll different prop layouts");

            int[] counts = new int[64];
            for (int i = 0; i < a.Props.Count; i++)
            {
                Check(a.Props[i].Id == i, "prop ids stay sequential for networking");
                counts[(int)a.Props[i].Type]++;
            }
            for (int t = 1; t <= 31; t++) Check(counts[t] >= 1 || (PropType)t == PropType.Pond, "every prop type present: " + (PropType)t);
            Check(counts[(int)PropType.CardboardBox] >= 5, "box minimum");
            Check(counts[(int)PropType.Portal] == 2, "portals spawn as a pair");
            Check(counts[(int)PropType.Bell] >= 2, "bell minimum");
        }

        private static void TestTrain()
        {
            var cfg = Quiet(1, 1);
            cfg.MovingCars = 4;
            cfg.ParkedCars = 6;
            var sim = new Simulation(cfg);
            Cat h = sim.FindHuman(0);
            Cat ai = FirstAi(sim);
            int bIdx = 20; // town house inside the north row
            Vec2 bc = new Vec2(Arena.Buildings[bIdx].X, Arena.Buildings[bIdx].Y);
            Vec2 resolvedBefore = sim.ResolveStaticCollision(bc, 0.35f);
            Check(Vec2.Distance(resolvedBefore, bc) > 1.0f, "building blocks movement before the train");

            sim.DebugTeleportHuman(0, new Vec2(0.6f, 8.5f));
            ai.Pos = new Vec2(-0.9f, 8.5f);
            ai.AiIdleTimer = 9999f;
            ai.AttackCooldown = 9999f;
            ai.AiAggroTimer = 0f;
            sim.DebugTriggerTrain(0);
            Check(sim.MapEvent == MapEventKind.Train, "train event active");
            Check(sim.MapEventWarn > 0f, "train warning phase");
            Near(sim.MapEventWarn, cfg.TrainWarnTime, 0.05f, "warn time");

            sim.StepSeconds(1.0f);
            Check(sim.MapEvent == MapEventKind.Train, "still warning after 1s");
            Near(h.Hp, cfg.CatMaxHp, 0.001f, "no damage during warning");
            Check(sim.BuildingDownMask == 0UL, "houses intact during warning");

            sim.StepSeconds(3.4f); // total 4.4s: train has crossed the middle
            Near(h.Hp, cfg.CatMaxHp - cfg.TrainDamage, 0.001f, "human on the track took 4 damage, hp=" + h.Hp);
            Check(ai.Hp <= cfg.CatMaxHp - cfg.TrainDamage + 0.001f, "AI on the track took 4 damage, hp=" + ai.Hp);
            ulong rowMask = 0;
            for (int i = 17; i < 25; i++) rowMask |= 1UL << i;
            Check((sim.BuildingDownMask & (1UL << bIdx)) != 0, "north row houses shattered");
            Check((sim.BuildingDownMask & (32UL << 25)) == 0UL, "south row untouched by a north train");
            int wrecked = 0;
            for (int i = 0; i < sim.Vehicles.Count; i++) if (sim.Vehicles[i].Wrecked) wrecked++;
            Check(wrecked >= 1 && wrecked <= cfg.TrainWreckCars, "some cars wrecked: " + wrecked);
            bool onRoad = false;
            for (int i = 0; i < sim.Vehicles.Count; i++)
            {
                Vehicle v = sim.Vehicles[i];
                if (!v.Wrecked) continue;
                if (Arena.DistanceToLoop(v.Pos) < 1.8f) onRoad = true;
                Vec2 rp = sim.ResolveStaticCollision(v.Pos, 0.35f);
                Check(Vec2.Distance(rp, v.Pos) > 0.7f, "wrecked car blocks movement like an obstacle");
            }
            Check(onRoad, "wrecked cars landed on the road as obstacles");

            sim.StepSeconds(1.2f); // total 5.6s > warn + travel (5.16s)
            Check(sim.MapEvent == MapEventKind.None, "train left the map");
            Check((sim.BuildingDownMask & rowMask) == rowMask, "all 8 north row houses destroyed");
            Vec2 resolvedAfter = sim.ResolveStaticCollision(bc, 0.35f);
            Check(Vec2.Distance(resolvedAfter, bc) < 0.8f, "destroyed house no longer blocks movement, moved " + Vec2.Distance(resolvedAfter, bc));
        }

        private static void TestGiantRat()
        {
            var cfg = Quiet(1, 2);
            var sim = new Simulation(cfg);
            Cat h = sim.FindHuman(0);
            sim.DebugTeleportHuman(0, new Vec2(0f, 0f));
            Cat ai = null;
            Cat ai2 = null;
            for (int i = 0; i < sim.Cats.Count; i++)
            {
                if (sim.Cats[i].IsHuman) continue;
                if (ai == null) ai = sim.Cats[i];
                else if (ai2 == null) ai2 = sim.Cats[i];
            }
            ai.Pos = new Vec2(1.2f, 0f);
            ai.AiIdleTimer = 9999f; ai.AttackCooldown = 9999f;
            if (ai2 != null) { ai2.Pos = new Vec2(-28f, -18f); ai2.AiIdleTimer = 9999f; ai2.AttackCooldown = 9999f; }
            h.MaxHp = 100f; h.Hp = 100f;
            Critter rat = sim.DebugSpawnGiantRat(new Vec2(2.6f, 0f));
            Check(rat != null && rat.Kind == CritterKind.GiantRat && rat.Active, "giant rat spawned");
            Near(rat.Hp, cfg.GiantRatMaxHp, 0.01f, "giant rat has 30 HP");
            Near(rat.MaxHp, cfg.GiantRatMaxHp, 0.01f, "giant rat max HP 30");
            float d0 = Vec2.Distance(rat.Pos, h.Pos);
            sim.StepSeconds(0.4f);
            float d1 = Vec2.Distance(rat.Pos, h.Pos);
            Check(d1 < d0 - 0.3f || Vec2.Distance(rat.Pos, ai.Pos) < 1.6f, "giant rat chases the nearest cat");
            float hpSum0 = h.Hp + ai.Hp;
            sim.StepSeconds(2.0f);
            Check(h.Hp + ai.Hp <= hpSum0 - 1f, "giant rat bit for 1 damage");
            Check(rat.LastBittenId >= 0, "giant rat records the bitten target to switch aggro");
            // Permanent: does not expire.
            sim.StepSeconds(cfg.GiantRatLifetime + 2f);
            Check(rat.Active, "giant rat is permanent and never leaves on its own");
            // Players can beat it down with normal attacks (30 HP).
            h.State = CatState.Normal; h.Reflex = ReflexType.None; h.ReflexTimer = 0f; h.Vel = Vec2.Zero; h.StressDashTimer = 0f;
            h.Pos = sim.ResolveStaticCollision(rat.Pos + new Vec2(-1.2f, 0f), cfg.CatRadius);
            h.Facing = 0f;
            h.AttackCooldown = 0f;
            float rhp0 = rat.Hp;
            sim.SetHumanInput(0, new InputCommand { Attack = true });
            sim.Step();
            sim.SetHumanInput(0, new InputCommand());
            Check(rat.Hp < rhp0, "normal attack hurts the giant rat: " + rhp0 + " -> " + rat.Hp);
            rat.Hp = 1f;
            sim.Step();
            h.State = CatState.Normal; h.Reflex = ReflexType.None; h.ReflexTimer = 0f; h.Vel = Vec2.Zero; h.StressDashTimer = 0f;
            h.Pos = sim.ResolveStaticCollision(rat.Pos + new Vec2(-1.2f, 0f), cfg.CatRadius);
            h.Facing = 0f;
            h.AttackCooldown = 0f;
            sim.SetHumanInput(0, new InputCommand { Attack = true });
            sim.Step();
            sim.SetHumanInput(0, new InputCommand());
            Check(!rat.Active, "giant rat can be defeated");
        }
        private static void TestTornadoAndShower()
        {
            var cfg = Quiet(1, 1);
            var sim = new Simulation(cfg);
            Cat h = sim.FindHuman(0);
            sim.DebugTeleportHuman(0, new Vec2(0f, 0f));
            ParkAi(FirstAi(sim));
            h.MaxHp = 100f; h.Hp = 100f;
            sim.DebugTriggerTornado(new Vec2(2.0f, 0f));
            Check(sim.MapEvent == MapEventKind.Tornado, "tornado event active");
            sim.StepSeconds(cfg.TornadoWarn + 0.3f);
            float dAfterWarn = Vec2.Distance(h.Pos, sim.MapEventPos);
            sim.StepSeconds(1.0f);
            float dLater = Vec2.Distance(h.Pos, sim.MapEventPos);
            Check(dLater < dAfterWarn - 0.2f || h.Hp < 100f, "tornado pulls the cat toward its eye");
            sim.StepSeconds(2.5f);
            Check(h.Hp <= 99f, "cat flung by the tornado takes 1 damage, hp=" + h.Hp);
            sim.StepSeconds(cfg.TornadoDuration + 1f);
            Check(sim.MapEvent == MapEventKind.None, "tornado disperses");

            // Meteor shower chains the configured number of strikes.
            var sim2 = new Simulation(cfg);
            ParkAi(FirstAi(sim2));
            sim2.DebugTeleportHuman(0, new Vec2(0f, 0f));
            sim2.DebugTriggerMeteorShower();
            Check(sim2.MeteorTimer > 0f, "first shower meteor incoming");
            sim2.StepSeconds(12f);
            int followUps = 0;
            for (int i = 0; i < sim2.Events.Count; i++)
                if (sim2.Events[i].Text != null && sim2.Events[i].Text.Contains("陨石雨还在继续")) followUps++;
            Check(followUps == cfg.MeteorShowerCount - 1, "shower spawned " + cfg.MeteorShowerCount + " meteors, follow-ups=" + followUps);
            Near(sim2.MeteorTimer, 0f, 0.01f, "shower finished");
        }

        private static void TestSettingsModes()
        {
            var c0 = new MatchConfig { AiAggressionMode = 0 };
            var c1 = new MatchConfig { AiAggressionMode = 1 };
            var c2 = new MatchConfig { AiAggressionMode = 2 };
            var c3 = new MatchConfig { AiAggressionMode = 3 };
            Check(c0.EffectiveAiAttackChance() == 0f && c1.EffectiveAiAttackChance() == 0f, "none/passive never start fights");
            Check(c2.EffectiveAiAttackChance() == c2.AiAttackChance, "default chance");
            Check(c3.EffectiveAiAttackChance() > c2.EffectiveAiAttackChance() * 2f, "strong has a much higher attack chance");
            Check(c0.EffectiveAiAggressiveShare() == 0f && c1.EffectiveAiAggressiveShare() == 0f, "none/passive no aggressive personalities");
            Check(c3.EffectiveAiAggressiveShare() > c2.EffectiveAiAggressiveShare(), "strong has more aggressive personalities");

            // Retaliation: human attacks a frozen AI.
            for (int mode = 0; mode <= 1; mode++)
            {
                var cfg = Quiet(1, 1);
                cfg.AiAggressionMode = mode;
                var sim = new Simulation(cfg);
                Cat h = sim.FindHuman(0);
                Cat ai = FirstAi(sim);
                sim.DebugTeleportHuman(0, new Vec2(0f, 0f));
                h.Facing = 0f;
                ai.Pos = new Vec2(1.0f, 0f);
                ai.AiIdleTimer = 9999f;
                ai.AttackCooldown = 9999f;
                sim.SetHumanInput(0, new InputCommand { Attack = true });
                sim.Step();
                sim.SetHumanInput(0, new InputCommand());
                Check(ai.Hp < cfg.CatMaxHp, "mode " + mode + ": human attack landed");
                if (mode == 0) Check(ai.AiAggroTargetId < 0, "AI aggression none: never retaliates");
                else Check(ai.AiAggroTargetId == h.Id, "AI aggression passive: retaliates when attacked");
            }

            Check(DayCycle.PhaseAt(0.1f) == TimeOfDay.Day, "day at 1 min");
            Check(DayCycle.PhaseAt(0.45f) == TimeOfDay.Dusk, "dusk around 4.5 min");
            Check(DayCycle.PhaseAt(0.7f) == TimeOfDay.Night, "night around 7 min");
            Check(DayCycle.PhaseAt(0.824f) == TimeOfDay.Night, "still night just before 8.25 min");
            Check(DayCycle.PhaseAt(DayCycle.MidnightAt) == TimeOfDay.Midnight, "darkest at 8.25 min");
            Check(DayCycle.PhaseAt(1.0f) == TimeOfDay.Dawn, "dawn at 10 min");
            Near(DayCycle.Progress(0.5f, 0), 0.5f, 1e-4f, "default flow");
            Near(DayCycle.Progress(0.5f, 1), 0.75f, 1e-4f, "x1.5 flow");
            Near(DayCycle.Progress(1f, 1), 1f, 1e-4f, "x1.5 clamps at dawn");
            Near(DayCycle.Progress(0.6f, 2), 0f, 1e-4f, "frozen at day");
            Check(DayCycle.PhaseAt(DayCycle.Progress(0.6f, 2)) == TimeOfDay.Day, "frozen mode stays day");
            Check(DayCycle.PhaseAt(DayCycle.Progress(0.6f, 3)) == TimeOfDay.Midnight, "hold-midnight mode always darkest");
        }

        private static void TestSnapshotM18()
        {
            var cfg = Quiet(1, 1);
            cfg.MovingCars = 3;
            cfg.ParkedCars = 5;
            cfg.AiAggressionMode = 3;
            cfg.TimeFlowMode = 1;
            cfg.MapEventMode = 1;
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                NetIO.WriteScalar(cfg, w);
                ms.Position = 0;
                using (var r = new BinaryReader(ms))
                {
                    MatchConfig back = NetIO.ReadScalar(r);
                    Check(back.AiAggressionMode == 3 && back.TimeFlowMode == 1 && back.MapEventMode == 1, "config scalars sync settings");
                }
            }

            var sim = new Simulation(cfg);
            sim.DebugTriggerTrain(0);
            sim.StepSeconds(3.6f); // warning done + train has crossed a few houses
            Critter rat = sim.DebugSpawnGiantRat(new Vec2(-10f, 0f));
            Check(rat != null, "rat spawned");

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
            cs.Init(cfg, metas, propMetas, 0, (int)sim.FindHuman(0).Skill);
            cs.ApplySnapshot(SnapshotCodec.Encode(sim));

            Check(cs.MapEvent == MapEventKind.Train, "event kind synced");
            Near(cs.MapEventTimer, sim.MapEventTimer, 0.05f, "event timer synced");
            Near(cs.MapEventWarn, sim.MapEventWarn, 0.05f, "event warn synced");
            Check(Vec2.Distance(cs.MapEventPos, sim.MapEventPos) < 0.05f, "event position synced");
            Check(Vec2.Distance(cs.MapEventTarget, sim.MapEventTarget) < 0.05f, "event target synced");
            Check(cs.BuildingDownMask == sim.BuildingDownMask, "building destruction mask synced: " + cs.BuildingDownMask + " vs " + sim.BuildingDownMask);
            Check(sim.BuildingDownMask != 0UL, "some house destroyed before snapshot");
            int widx = -1;
            for (int i = 0; i < sim.Vehicles.Count; i++) if (sim.Vehicles[i].Wrecked) { widx = i; break; }
            Check(widx >= 0, "a wrecked car exists");
            Check(cs.Vehicles[widx].Wrecked, "wrecked car flag synced");
            Check(Vec2.Distance(cs.Vehicles[widx].Pos, sim.Vehicles[widx].Pos) < 0.05f, "wrecked car position synced");
            bool hasRat = false;
            for (int i = 0; i < cs.Critters.Count; i++) if (cs.Critters[i].Kind == CritterKind.GiantRat && cs.Critters[i].Active) hasRat = true;
            Check(hasRat, "giant rat critter synced to client");
        }
    }
}

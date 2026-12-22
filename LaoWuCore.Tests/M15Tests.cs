using System;
using System.Collections.Generic;
using LaoWu.Core;
using LaoWu.Core.Net;

namespace LaoWu.Tests
{
    /// <summary>Tests for M15: rule prep + voluntary rules + protest, edge interact, chew gum 10s, rocket/meteor, frisbee, water gun, balloon.</summary>
    internal static class M15Tests
    {
        public static void RunAll(Action<string, Action> run)
        {
            run("M15 rules: 5s preparation before a rule becomes active", TestRulePrep);
            run("M15 rules: violations mean AI surround & protest, no force/attack", TestProtestNoForce);
            run("M15 input: one press = one interact; E no longer grooms; chew 10s/-2 stamina", TestInteractEdgeAndChew);
            run("M15 rocket: interact -> meteor warning -> impact 3 dmg", TestRocketMeteor);
            run("M15 toys: frisbee throw, water gun durability & spray, balloon lure", TestFrisbeeWaterGunBalloon);
            run("M15 snapshot: pending rule, prep, meteor, chew & ext bits", TestSnapshotExtras);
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
                MovingCars = 1,
                ParkedCars = 0,
                MatchDuration = 600f,
                Seed = 777001
            };
        }

        private static void StepFor(Simulation sim, float seconds)
        {
            sim.StepSeconds(seconds);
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

        private static Cat FirstAi(Simulation sim, int skip = 0)
        {
            for (int i = 0; i < sim.Cats.Count; i++)
            {
                if (sim.Cats[i].IsHuman) continue;
                if (skip-- > 0) continue;
                return sim.Cats[i];
            }
            return null;
        }

        private static int CountEvents(Simulation sim, SimEventKind kind, int catId = -2)
        {
            int n = 0;
            for (int i = 0; i < sim.Events.Count; i++)
            {
                if (sim.Events[i].Kind != kind) continue;
                if (catId != -2 && sim.Events[i].CatId != catId) continue;
                n++;
            }
            return n;
        }

        private static void Tap(Simulation sim, int slot, InputCommand cmd)
        {
            sim.SetHumanInput(slot, cmd);
            sim.Step();
            sim.SetHumanInput(slot, new InputCommand());
            sim.Step();
        }

        // ------------------------------------------------------------------

        private static void TestRulePrep()
        {
            var cfg = Quiet(1, 2);
            cfg.FirstRuleDelay = 0.3f;
            cfg.RuleInterval = 6f;
            var sim = new Simulation(cfg);
            StepFor(sim, 0.5f);
            Check(sim.PendingRule != RuleType.None, "rule announced into preparation");
            Check(sim.ActiveRule == RuleType.None, "rule not active during preparation");
            Check(sim.RulePrepLeft > 4.0f && sim.RulePrepLeft <= cfg.RulePrepTime, "5s prep countdown: " + sim.RulePrepLeft);
            Check(CountEvents(sim, SimEventKind.RuleStart) == 0, "no RuleStart event yet");
            for (int i = 0; i < sim.Cats.Count; i++) Check(!sim.Cats[i].GroomDutyActive, "no duty during preparation");
            RuleType pending = sim.PendingRule;
            StepFor(sim, cfg.RulePrepTime - 0.7f);
            Check(sim.ActiveRule == RuleType.None && sim.PendingRule == pending, "still preparing just before 5s, left=" + sim.RulePrepLeft);
            StepFor(sim, 1.0f);
            Check(sim.ActiveRule == pending && sim.PendingRule == RuleType.None, "rule active after prep: " + sim.ActiveRule);
            Check(CountEvents(sim, SimEventKind.RuleStart) >= 1, "RuleStart emitted at activation");
        }

        private static void TestProtestNoForce()
        {
            var cfg = Quiet(1, 4);
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            sim.DebugTeleportHuman(0, new Vec2(-14f, -1f));
            Cat a1 = FirstAi(sim, 0);
            Cat a2 = FirstAi(sim, 1);
            a1.Pos = human.Pos + new Vec2(2.2f, 0f);
            a2.Pos = human.Pos + new Vec2(-2.2f, 0f);
            sim.DebugForceRule(RuleType.Grooming);
            StepFor(sim, cfg.GroomReactionWindow + 0.35f); // ignore the duty -> violation
            Check(human.ProtestTimer > 0f, "violator gets a protest timer: " + human.ProtestTimer);
            Check(human.MarkedTimer <= 0f, "violations no longer mark/aggro the violator");
            int protesters = 0;
            for (int i = 0; i < sim.Cats.Count; i++)
            {
                Cat c = sim.Cats[i];
                if (c.Kind != CatKind.Ai) continue;
                if (c.AiStandoffTargetId == human.Id && c.AiStandoffTimer > 0f) protesters++;
                Check(!(c.AiAggroTargetId == human.Id && c.AiAggroTimer > 0f), "protesting AI must not aggro/attack: " + c.Name);
            }
            Check(protesters >= 1, "nearby AI gather around to protest, count=" + protesters);
            float hp0 = human.Hp;
            sim.SetHumanInput(0, new InputCommand());
            StepFor(sim, 1.2f);
            Check(human.Hp == hp0, "protest does not hurt the violator, hp=" + human.Hp);
            // After the protest timer runs out the cats go back to normal (no permanent mark).
            StepFor(sim, cfg.ProtestDuration + 0.5f);
            Check(human.ProtestTimer <= 0f, "protest fades");
            Check(human.MarkedTimer <= 0f, "never marked");
            Check(human.ScoreRules == 0, "violator lost / missed rule points");
        }

        private static void TestInteractEdgeAndChew()
        {
            var cfg = Quiet(1, 1);
            Check(cfg.ChewDuration == 5f, "chew gum is 5 seconds per HP");
            Check(Math.Abs(cfg.ChewStaminaCost - 6.66f) < 0.01f, "chew gum costs 6.66 stamina: " + cfg.ChewStaminaCost);
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            Cat frozenAi = FirstAi(sim);
            frozenAi.Pos = new Vec2(-42f, -21f);
            frozenAi.AiIdleTimer = 999f; // keeps the match running without interfering

            // One press on a bell picks it up; holding the key must NOT also pass/drop it.
            Prop bell = FindProp(sim, PropType.Bell);
            Check(bell != null, "bell exists");
            sim.DebugTeleportHuman(0, bell.Pos + new Vec2(0f, -0.7f));
            human.Facing = (float)(Math.PI * 0.5);
            sim.SetHumanInput(0, new InputCommand { Interact = true });
            sim.Step();
            Check(human.Carry == CarryKind.Bell && bell.CarrierId == human.Id, "picked up the bell");
            StepFor(sim, 0.35f); // still holding E
            Check(human.Carry == CarryKind.Bell && !bell.InFlight && bell.CarrierId == human.Id, "holding E does not also pass the bell");
            sim.SetHumanInput(0, new InputCommand());
            sim.Step();
            // Next press passes it.
            sim.SetHumanInput(0, new InputCommand { Interact = true });
            sim.Step();
            Check(human.Carry == CarryKind.None && !bell.InFlight && bell.Available, "second press drops the bell when nobody is in front");
            sim.SetHumanInput(0, new InputCommand());
            StepFor(sim, 0.3f);

            // E with nothing in reach no longer starts casual grooming.
            sim.DebugTeleportHuman(0, new Vec2(0f, 0f));
            sim.Step();
            sim.SetHumanInput(0, new InputCommand { Interact = true });
            sim.Step();
            sim.SetHumanInput(0, new InputCommand());
            Check(human.State == CatState.Normal, "E with nothing nearby does nothing, state=" + human.State);

            // Hold G (long press) to chew gum for 5s -> +1 HP and drains 6.66 stamina proportionally.
            human.Hp = 6f;
            human.Stamina = cfg.StaminaMax;
            human.ChewTimer = 0f;
            sim.SetHumanInput(0, new InputCommand { Groom = true });
            sim.Step();
            StepFor(sim, cfg.GroomHoldThreshold + 0.05f);
            Check(human.State == CatState.Normal, "holding G keeps normal state (no groom)");
            Check(human.ChewTimer > 0.01f, "long press G starts chewing");
            StepFor(sim, cfg.ChewDuration - 0.3f);
            Near(human.Hp, 6f, 0.001f, "no heal before 5s of chewing");
            Check(human.ChewTimer > cfg.ChewDuration - 1f, "chew progress tracked for the UI bar: " + human.ChewTimer);
            StepFor(sim, 0.5f);
            Near(human.Hp, 7f, 0.001f, "chewing 5s heals 1 HP");
            Check(human.Stamina <= cfg.StaminaMax - cfg.ChewStaminaCost + 0.5f, "chewing spent ~" + cfg.ChewStaminaCost + " stamina: " + human.Stamina);
            Check(human.ChewTimer < 1f, "chew cycle restarts");
            sim.SetHumanInput(0, new InputCommand());
            sim.Step();
        }

        private static void TestRocketMeteor()
        {
            var cfg = Quiet(1, 2);
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            Cat ai = FirstAi(sim);
            Prop rocket = FindProp(sim, PropType.Rocket);
            Check(rocket != null && rocket.Available, "rocket exists in a corner");
            sim.DebugTeleportHuman(0, rocket.Pos + new Vec2(0f, -(rocket.Radius + 0.55f)));
            sim.SetHumanInput(0, new InputCommand { Interact = true });
            sim.Step();
            sim.SetHumanInput(0, new InputCommand());
            Check(!rocket.Available, "rocket launch started");
            Check((human.ItemMask & (1UL << Scoring.ItemRocket)) != 0, "rocket codex bit");
            StepFor(sim, cfg.RocketLaunchDelay - cfg.MeteorWarnTime + 0.15f);
            Check(rocket.On && sim.MeteorTimer > 0f, "meteor inbound warning started, timer=" + sim.MeteorTimer);
            Vec2 mp = sim.MeteorPos;
            Check(Arena.InBounds(mp, 0.1f), "meteor target is inside the map");
            // Put the AI and the human under the marked spot (human teleported far to stay safe).
            ai.Pos = mp;
            ai.AiIdleTimer = 5f;
            human.Pos = new Vec2(-14f, -1f);
            StepFor(sim, cfg.MeteorWarnTime + 0.25f);
            Near(sim.MeteorTimer, 0f, 0.001f, "meteor impacted");
            Check(sim.MeteorFxTimer > 0f, "meteor explosion fx timer running");
            Near(ai.Hp, cfg.CatMaxHp - cfg.MeteorDamage, 0.001f, "meteor deals 3 integer damage, hp=" + ai.Hp);
            Near(human.Hp, cfg.CatMaxHp, 0.001f, "human far from impact is untouched");
            Check(!rocket.Available && rocket.Respawning, "rocket vanished after launch and is waiting to respawn elsewhere");
            StepFor(sim, cfg.MeteorRespawn + 0.5f);
            Check(rocket.Available && !rocket.Respawning, "rocket reappears at a random spot after respawning");
        }

        private static void TestFrisbeeWaterGunBalloon()
        {
            // --- Frisbee: thrown 6m forward, lands and becomes available again ---
            var cfg = Quiet(1, 1);
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            Cat ai = FirstAi(sim);
            ai.Pos = new Vec2(-40f, -20f);
            ai.AiIdleTimer = 5f;
            Prop fris = FindProp(sim, PropType.Frisbee);
            Check(fris != null && fris.Available, "frisbee exists");
            sim.DebugTeleportHuman(0, fris.Pos + new Vec2(0f, -0.6f));
            human.Facing = (float)(Math.PI * 0.5);
            Vec2 fStart = fris.Pos;
            sim.SetHumanInput(0, new InputCommand { Interact = true });
            sim.Step();
            sim.SetHumanInput(0, new InputCommand());
            Check(fris.InFlight && !fris.Available, "frisbee thrown");
            Check((human.ItemMask & (1UL << Scoring.ItemFrisbee)) != 0, "frisbee codex bit");
            StepFor(sim, cfg.FrisbeeFlightTime + 0.2f);
            Check(fris.Available && !fris.InFlight, "frisbee lands and can be picked up again");
            float thrownDist = Vec2.Distance(fStart, fris.Pos);
            Check(thrownDist > 2.5f, "frisbee travelled a few metres: " + thrownDist);

            // --- Water gun: mouth-carried, fires a forward water column, 1 dmg + stress, 6 uses ---
            var cfg2 = Quiet(1, 1);
            var sim2 = new Simulation(cfg2);
            Cat h2 = sim2.FindHuman(0);
            Cat a2 = FirstAi(sim2);
            a2.AiIdleTimer = 999f;
            a2.AttackCooldown = 999f;
            Prop gun = FindProp(sim2, PropType.WaterGun);
            Check(gun != null && gun.Hp == 6f, "water gun has 6 durability");
            sim2.DebugTeleportHuman(0, gun.Pos + new Vec2(0f, -0.45f));
            sim2.SetHumanInput(0, new InputCommand { Interact = true });
            sim2.Step();
            sim2.SetHumanInput(0, new InputCommand());
            Check(h2.Carry == CarryKind.Prop && gun.Carried && gun.CarrierId == h2.Id, "water gun carried in mouth");
            h2.Facing = 0f;
            a2.Pos = sim2.ResolveStaticCollision(h2.Pos + new Vec2(2.4f, 0f), cfg2.CatRadius);
            a2.Hp = cfg2.CatMaxHp;
            sim2.SetHumanInput(0, new InputCommand { Attack = true });
            sim2.Step();
            sim2.SetHumanInput(0, new InputCommand());
            Check(gun.Hp == 5f, "water gun lost 1 durability, hp=" + gun.Hp);
            Near(a2.Hp, cfg2.CatMaxHp - cfg2.WaterGunDamage, 0.001f, "water column deals 1 damage, hp=" + a2.Hp);
            Check(a2.State == CatState.Reflex, "water gun hit triggers stress reflex");
            Check((h2.ItemMask & (1UL << Scoring.ItemWaterGun)) != 0, "water gun codex bit");
            // Drain the remaining durability (5 more shots).
            for (int shot = 0; shot < 5; shot++)
            {
                StepFor(sim2, cfg2.WaterGunCooldown + 0.05f);
                sim2.SetHumanInput(0, new InputCommand { Attack = true });
                sim2.Step();
                sim2.SetHumanInput(0, new InputCommand());
            }
            Check(gun.Hp == 0f && !gun.Available && gun.Respawning && !gun.Carried && h2.Carry == CarryKind.None, "water gun empties and vanishes");
            StepFor(sim2, cfg2.WaterGunRespawn + 0.3f);
            Check(gun.Available && gun.Hp == 6f && !gun.Respawning, "water gun reappears at a random spot refilled");

            // --- Balloon: carried and attached as a one-hit shield ---
            var cfg3 = Quiet(1, 1);
            var sim3 = new Simulation(cfg3);
            Cat h3 = sim3.FindHuman(0);
            Cat a3 = FirstAi(sim3);
            a3.AiIdleTimer = 999f;
            a3.AttackCooldown = 999f;
            Prop bal = FindProp(sim3, PropType.Balloon);
            Check(bal != null && bal.Available, "balloon exists");
            sim3.DebugTeleportHuman(0, bal.Pos + new Vec2(0f, -0.45f));
            sim3.SetHumanInput(0, new InputCommand { Interact = true });
            sim3.Step();
            sim3.SetHumanInput(0, new InputCommand());
            Check(h3.Carry == CarryKind.Prop && bal.Carried, "balloon picked up");
            sim3.SetHumanInput(0, new InputCommand { Attack = true });
            sim3.Step();
            sim3.SetHumanInput(0, new InputCommand());
            Check(h3.BalloonShield && bal.CarrierId == h3.Id && !bal.Available && h3.Carry == CarryKind.None, "balloon attached to body");
            Check((h3.ItemMask & (1UL << Scoring.ItemBalloon)) != 0, "balloon codex bit");
            h3.Hp = 6f;
            sim3.DebugDamage(h3.Id, 2f);
            Near(h3.Hp, 6f, 0.001f, "balloon blocks one damage instance");
            Check(!h3.BalloonShield && bal.Respawning && !bal.Available, "balloon pops after blocking");
            sim3.DebugDamage(h3.Id, 2f);
            Near(h3.Hp, 4f, 0.001f, "next hit goes through after balloon popped");
            StepFor(sim3, cfg3.BalloonRespawn + 0.3f);
            Check(bal.Available && !bal.Respawning, "balloon respawns");
        }
        private static void TestSnapshotExtras()
        {
            var cfg = Quiet(1, 1);
            cfg.FirstRuleDelay = 0.05f;
            var sim = new Simulation(cfg);
            Cat h = sim.FindHuman(0);
            StepFor(sim, 0.3f);
            Check(sim.PendingRule != RuleType.None, "rule pending");
            h.ChewTimer = 6.4f;
            h.ProtestTimer = 3f;
            h.WetTimer = 2f;
            h.ScoreExplore = 4;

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
            byte[] snap = SnapshotCodec.Encode(sim);
            cs.ApplySnapshot(snap);
            Check(cs.PendingRule == sim.PendingRule, "pending rule synced: " + cs.PendingRule + " vs " + sim.PendingRule);
            Check(Math.Abs(cs.RulePrepLeft - sim.RulePrepLeft) < 0.12f, "prep countdown synced: " + cs.RulePrepLeft + " vs " + sim.RulePrepLeft);
            Check(Math.Abs(cs.Cats[0].ChewTimer - 6.4f) < 0.15f, "chew progress synced for the UI bar: " + cs.Cats[0].ChewTimer);
            Check(cs.Cats[0].ProtestTimer > 0f && cs.Cats[0].WetTimer > 0f, "protest / wet ext bits synced");
            Check(cs.Cats[0].ScoreExplore == 4, "score synced");
        }
    }
}

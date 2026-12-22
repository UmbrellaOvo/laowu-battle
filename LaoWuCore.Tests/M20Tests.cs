using System;
using System.Collections.Generic;
using LaoWu.Core;
using LaoWu.Core.Net;

namespace LaoWu.Tests
{
    /// <summary>Tests for M20: mouth carry, throw flight/trails, reworked items, new items, penalty modes, snapshot v5.</summary>
    internal static class M20Tests
    {
        public static void RunAll(Action<string, Action> run)
        {
            run("M20 carry: pickup in mouth, follows carrier, drop on E/hit", TestCarryBasics);
            run("M20 invisibility cloak: self / other cat, 10s AI blind", TestCloak);
            run("M20 banana peel: bounces in radius, 2 HP, x10 slide until blocked", TestBanana);
            run("M20 cloth strip: sticks on head 20s and force-grooms", TestCloth);
            run("M20 bouncy glue: turns a fixed prop permanently bouncy", TestBouncyGlue);
            run("M20 long knife: hold attack spin, 2 dmg + stamina drain", TestLongKnife);
            run("M20 radar: nearest other human distance helper", TestRadar);
            run("M20 skateboard: x2 speed/inertia, moving board counts as vehicle, 1 dmg then jams", TestSkateboard);
            run("M20 rule penalty: cancel rules / attacked / flash", TestPenaltyModes);
            run("M20 snapshot v5: carry/tool/status/critter HP round trip", TestSnapshotV5);
            run("M20 glass bottle: AI walks over to knock it, humans stay in control", TestGlassBottle);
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
                Seed = 202020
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

        private static Cat FirstAi(Simulation sim, int index = 0)
        {
            int seen = 0;
            for (int i = 0; i < sim.Cats.Count; i++)
            {
                if (sim.Cats[i].IsHuman) continue;
                if (seen == index) return sim.Cats[i];
                seen++;
            }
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

        private static void Press(Simulation sim, InputCommand cmd)
        {
            sim.SetHumanInput(0, cmd);
            sim.Step();
            sim.SetHumanInput(0, new InputCommand());
            sim.Step();
        }

        private static void TestCarryBasics()
        {
            var sim = new Simulation(Quiet(1, 1));
            ParkAi(FirstAi(sim));
            Cat h = sim.FindHuman(0);
            sim.DebugTeleportHuman(0, new Vec2(0f, 0f));
            Prop radar = FindProp(sim, PropType.Radar);
            Check(radar != null && radar.Available, "radar prop present");
            sim.DebugTeleportHuman(0, radar.Pos + new Vec2(0f, -(radar.Radius + 0.45f)));
            Press(sim, new InputCommand { Interact = true });
            Check(h.Carry == CarryKind.Prop && radar.Carried && radar.CarrierId == h.Id, "radar picked up in mouth");
            sim.SetHumanInput(0, new InputCommand { MoveX = 1f });
            sim.StepSeconds(0.5f);
            sim.SetHumanInput(0, new InputCommand());
            sim.Step();
            Check(Vec2.Distance(radar.Pos, h.Pos) < 0.05f, "carried prop follows carrier");
            // E drops it.
            Press(sim, new InputCommand { Interact = true });
            Check(h.Carry == CarryKind.None && !radar.Carried && radar.Available && radar.CarrierId < 0, "E drops carried prop");
            // Picking up again and taking a hit drops it.
            sim.DebugTeleportHuman(0, radar.Pos + new Vec2(0f, -(radar.Radius + 0.45f)));
            h.Facing = (float)Math.PI * 0.5f;
            Press(sim, new InputCommand { Interact = true });
            Check(h.Carry == CarryKind.Prop, "picked up again");
            sim.DebugDamage(h.Id, 2f);
            Check(h.Carry == CarryKind.None && !radar.Carried && radar.Available, "hit forces carried prop to drop");
        }

        private static void TestCloak()
        {
            // self use
            var sim = new Simulation(Quiet(1, 1));
            Cat h = sim.FindHuman(0);
            Cat ai = FirstAi(sim);
            ParkAi(ai);
            sim.DebugTeleportHuman(0, new Vec2(0f, 0f));
            sim.DebugGiveCarried(0, PropType.InvisibilityCloak);
            Prop cloak = sim.GetProp(h.CarryPropId);
            Check(cloak != null && cloak.Type == PropType.InvisibilityCloak, "cloak carried");
            Press(sim, new InputCommand { Attack = true });
            Near(h.InvisTimer, sim.Config.InvisibilityDuration, 0.1f, "self invisibility 10s");
            Check(!cloak.Available && cloak.Respawning, "cloak consumed");
            ai.Pos = h.Pos + new Vec2(2.5f, 0f);
            ai.AiIdleTimer = 0f;
            Check(sim.FindNearestCat(ai, 8f, false) != h, "AI cannot target invisible cat");
            Check(sim.IsConcealedFromAi(ai, h), "invisible cat is concealed from AI");
            sim.StepSeconds(sim.Config.InvisibilityDuration + 0.3f);
            Check(h.InvisTimer <= 0f, "invisibility expires after 10s");
            ai.Pos = h.Pos + new Vec2(2.5f, 0f);
            ai.AiIdleTimer = 9999f; ai.AttackCooldown = 9999f;
            Check(sim.FindNearestCat(ai, 8f, false) == h, "AI can see the cat again");

            // give to another cat
            var sim2 = new Simulation(Quiet(1, 1));
            Cat h2 = sim2.FindHuman(0);
            Cat ai2 = FirstAi(sim2);
            ai2.AiIdleTimer = 9999f; ai2.AttackCooldown = 9999f;
            sim2.DebugTeleportHuman(0, new Vec2(0f, 0f));
            h2.Facing = 0f;
            ai2.Pos = new Vec2(1.8f, 0f);
            sim2.DebugGiveCarried(0, PropType.InvisibilityCloak);
            Prop cloak2 = sim2.GetProp(h2.CarryPropId);
            Press(sim2, new InputCommand { Attack = true });
            Check(cloak2.InFlight && cloak2.TargetId == ai2.Id, "cloak thrown to the other cat");
            Check(h2.InvisTimer <= 0f, "thrower not invisible when targeting another cat");
            sim2.StepSeconds(0.6f);
            Near(ai2.InvisTimer, sim2.Config.InvisibilityDuration, 0.35f, "other cat becomes invisible");
            Check(cloak2.Respawning && !cloak2.InFlight, "cloak consumed on landing");
        }

        private static void TestBanana()
        {
            var sim = new Simulation(Quiet(1, 1));
            Cat h = sim.FindHuman(0);
            ParkAi(FirstAi(sim));
            sim.DebugTeleportHuman(0, new Vec2(0f, 0f));
            h.Facing = 0f;
            sim.DebugGiveCarried(0, PropType.BananaPeel);
            Prop banana = sim.GetProp(h.CarryPropId);
            Press(sim, new InputCommand { Attack = true });
            Check(banana.InFlight && !banana.Carried, "banana thrown");
            sim.StepSeconds(sim.Config.BananaFlightTime + 0.2f);
            Check(banana.Available && banana.BounceActive && !banana.InFlight, "banana landed and is bouncing");
            Near(banana.MaxHp, 2f, 0.01f, "banana has 2 HP");
            Near(banana.Hp, 2f, 0.01f, "banana starts at 2 HP");
            Vec2 origin = banana.BounceOrigin;
            float maxDist = 0f;
            for (int i = 0; i < 30; i++)
            {
                sim.Step();
                maxDist = Math.Max(maxDist, Vec2.Distance(banana.Pos, origin));
            }
            Check(maxDist > 0.3f, "banana hops back and forth: moved " + maxDist);
            Check(maxDist <= sim.Config.BananaBounceRadius + 0.7f, "banana stays in its bounce range: " + maxDist);

            // 2 HP: a normal 2-damage claw attack destroys it.
            var sim2 = new Simulation(Quiet(1, 1));
            Cat h2 = sim2.FindHuman(0);
            ParkAi(FirstAi(sim2));
            sim2.DebugTeleportHuman(0, new Vec2(-1.1f, 0f));
            h2.Facing = 0f;
            Prop b2 = sim2.DebugSpawnProp(PropType.BananaPeel, new Vec2(0f, 0f));
            b2.BounceAngle = 0f;
            h2.AttackCooldown = 0f;
            Press(sim2, new InputCommand { Attack = true });
            Check(!b2.Available && b2.Respawning, "banana peel destroyed by 2 damage (its 2 HP)");

            // Stepping on it: x10 slide until boundary/obstacle, no damage.
            var sim3 = new Simulation(Quiet(1, 1));
            ParkAi(FirstAi(sim3));
            Cat h3 = sim3.FindHuman(0);
            sim3.DebugTeleportHuman(0, new Vec2(0f, 0f));
            h3.Facing = 0f;
            Prop b3 = sim3.DebugSpawnProp(PropType.BananaPeel, new Vec2(0f, 0f));
            b3.BounceAngle = 0f;
            b3.BounceTime = 0f;
            sim3.Step();
            Check(h3.BananaSlipTimer > 0f, "stepping on banana triggers slip");
            Vec2 p0 = h3.Pos;
            sim3.Step();
            float stepDist = Vec2.Distance(h3.Pos, p0);
            Check(stepDist > 0.7f, "banana slide moves at x10 speed, step=" + stepDist);
            sim3.StepSeconds(2.5f);
            Check(h3.BananaSlipTimer <= 0f, "banana slide ends at boundary/obstacle");
            Check(Vec2.Distance(h3.Pos, p0) > 8f, "banana slide travelled far: " + Vec2.Distance(h3.Pos, p0));
            Near(h3.Hp, sim3.Config.CatMaxHp, 0.001f, "banana slide does not deal damage");
        }

        private static void TestCloth()
        {
            var sim = new Simulation(Quiet(1, 1));
            Cat h = sim.FindHuman(0);
            Cat ai = FirstAi(sim);
            ai.AiIdleTimer = 9999f; ai.AttackCooldown = 9999f;
            sim.DebugTeleportHuman(0, new Vec2(0f, 0f));
            h.Facing = 0f;
            ai.Pos = new Vec2(3f, 0f);
            sim.DebugGiveCarried(0, PropType.ClothStrip);
            Prop cloth = sim.GetProp(h.CarryPropId);
            Press(sim, new InputCommand { Attack = true });
            Check(cloth.InFlight && cloth.TargetId == ai.Id, "cloth thrown at the cat in front");
            sim.StepSeconds(sim.Config.ClothFlightTime + 0.25f);
            Check(!cloth.InFlight && cloth.Respawning && !cloth.Available, "cloth sticks (consumed)");
            Near(ai.ClothTimer, sim.Config.ClothDuration, 0.5f, "cloth timer 20s on head");
            // Break its current action with a forced groom.
            ai.State = CatState.Using; ai.Busy = BusyKind.Eat; ai.StateTimer = 1.5f;
            sim.StepSeconds(sim.Config.ClothFirstGroomDelay + 0.25f);
            Check(ai.State == CatState.Grooming && ai.Busy == BusyKind.Groom, "cloth forces grooming and interrupts action");
            sim.StepSeconds(sim.Config.ClothDuration + 1f);
            Check(ai.ClothTimer <= 0f, "cloth effect ends after 20s");
        }

        private static void TestBouncyGlue()
        {
            var sim = new Simulation(Quiet(1, 1));
            Cat h = sim.FindHuman(0);
            ParkAi(FirstAi(sim));
            sim.DebugTeleportHuman(0, new Vec2(0f, -1.1f));
            h.Facing = (float)Math.PI * 0.5f;
            Prop box = sim.DebugSpawnProp(PropType.CardboardBox, new Vec2(0f, 0f));
            sim.DebugGiveCarried(0, PropType.BouncyGlue);
            Prop glue = sim.GetProp(h.CarryPropId);
            Press(sim, new InputCommand { Attack = true });
            Check(glue.InFlight && glue.TargetId == box.Id, "glue thrown at the prop in front");
            sim.StepSeconds(sim.Config.BouncyGlueFlight + 0.2f);
            Check(box.Bouncy, "target prop is permanently bouncy");
            Check(!glue.Available && glue.Respawning, "glue consumed");
            // Using the bouncy prop: the prop itself bounces away, the cat stays.
            Vec2 humanBefore = h.Pos;
            sim.DebugTeleportHuman(0, box.Pos + new Vec2(0f, -(box.Radius + 0.45f)));
            humanBefore = h.Pos;
            Press(sim, new InputCommand { Interact = true });
            Check(box.InFlight && box.Bouncy, "bouncy glue prop launches itself");
            Check(h.State == CatState.Normal && Vec2.Distance(h.Pos, humanBefore) < 0.6f, "cat is not launched");
        }

        private static void TestLongKnife()
        {
            var sim = new Simulation(Quiet(1, 1));
            Cat h = sim.FindHuman(0);
            Cat ai = FirstAi(sim);
            ai.AiIdleTimer = 9999f; ai.AttackCooldown = 9999f;
            sim.DebugTeleportHuman(0, new Vec2(0f, 0f));
            ai.Pos = new Vec2(1.5f, 0f);
            sim.DebugGiveCarried(0, PropType.LongKnife);
            Check(h.Carry == CarryKind.Prop, "knife carried in mouth");
            float stamina0 = h.Stamina;
            sim.SetHumanInput(0, new InputCommand { Attack = true });
            sim.Step();
            Check(h.KnifeSpinning, "holding attack starts spinning");
            Near(ai.Hp, sim.Config.CatMaxHp - sim.Config.KnifeSpinDamage, 0.001f, "spin hit deals 2 damage");
            sim.StepSeconds(0.5f);
            Check(h.Stamina < stamina0 - 0.5f, "spinning drains stamina: " + stamina0 + " -> " + h.Stamina);
            Check(h.KnifeSpinning, "still spinning while held");
            sim.SetHumanInput(0, new InputCommand());
            sim.Step();
            Check(!h.KnifeSpinning, "releasing attack stops spinning");
            Check(h.Carry == CarryKind.Prop, "knife stays carried");
        }

        private static void TestRadar()
        {
            var sim = new Simulation(Quiet(2, 2));
            Cat h = sim.FindHuman(0);
            Cat h2 = sim.FindHuman(1);
            Cat ai = FirstAi(sim);
            Check(ai != null, "AI exists");
            sim.DebugTeleportHuman(0, new Vec2(0f, 0f));
            sim.DebugTeleportHuman(1, new Vec2(12f, 0f));
            ai.Pos = new Vec2(2f, 0f);
            float d = Scoring.NearestOtherHumanDistance(sim, h);
            Near(d, 12f, 0.05f, "radar measures nearest OTHER human, ignoring AI and self");
            // Solo human -> no other human.
            var simSolo = new Simulation(Quiet(1, 1));
            Cat solo = simSolo.FindHuman(0);
            FirstAi(simSolo).Pos = new Vec2(3f, 0f);
            Near(Scoring.NearestOtherHumanDistance(simSolo, solo), -1f, 0.001f, "no other human => -1");
        }

        private static void TestSkateboard()
        {
            // speed & inertia
            var cfg = Quiet(1, 1);
            var sim = new Simulation(cfg);
            Cat h = sim.FindHuman(0);
            ParkAi(FirstAi(sim));
            sim.DebugTeleportHuman(0, new Vec2(-20f, 0f));
            sim.DebugGiveCarried(0, PropType.Skateboard);
            Prop sk = sim.GetProp(h.CarryPropId);
            Press(sim, new InputCommand { Attack = true });
            Check(h.SkateRiding && sk.CarrierId == h.Id && !sk.Available && h.Carry == CarryKind.None, "mounted skateboard");
            sim.SetHumanInput(0, new InputCommand { MoveX = 1f });
            sim.StepSeconds(0.9f);
            float speed = h.SlideVel.Length;
            Check(speed > cfg.CatSpeed * 1.15f, "skateboard is much faster: " + speed);
            Check(h.SkateDurability < sim.Config.SkateDurability, "moving drains durability: " + h.SkateDurability);
            sim.SetHumanInput(0, new InputCommand());
            Vec2 c0 = h.Pos;
            sim.StepSeconds(0.35f);
            Check(Vec2.Distance(h.Pos, c0) > 0.7f, "skateboard has strong inertia/coast: " + Vec2.Distance(h.Pos, c0));

            // moving board triggers the vehicle-like magnet reflex on another cat
            var sim2 = new Simulation(cfg);
            Cat h2 = sim2.FindHuman(0);
            Cat ai2 = FirstAi(sim2);
            ai2.AiIdleTimer = 9999f; ai2.AttackCooldown = 9999f;
            sim2.DebugTeleportHuman(0, new Vec2(-20f, 0f));
            sim2.DebugGiveCarried(0, PropType.Skateboard);
            Press(sim2, new InputCommand { Attack = true });
            ai2.Pos = new Vec2(-16f, 2.1f); // lateral, within magnet range 3, not in direct path
            bool magnet = false;
            sim2.SetHumanInput(0, new InputCommand { MoveX = 1f });
            for (int i = 0; i < 90 && !magnet; i++)
            {
                sim2.Step();
                if (ai2.State == CatState.Reflex && ai2.Reflex == ReflexType.SkateMagnet) magnet = true;
            }
            Check(magnet, "other cats treat a moving skateboard as a vehicle (auto-attract reflex)");

            // direct hit: only 1 damage then skateboard jams at speed 0
            var sim3 = new Simulation(cfg);
            Cat h3 = sim3.FindHuman(0);
            Cat ai3 = FirstAi(sim3);
            ai3.AiIdleTimer = 9999f; ai3.AttackCooldown = 9999f;
            sim3.DebugTeleportHuman(0, new Vec2(-20f, 0f));
            ai3.Pos = new Vec2(-18.5f, 0f);
            sim3.DebugGiveCarried(0, PropType.Skateboard);
            Prop sk3 = sim3.GetProp(h3.CarryPropId);
            Press(sim3, new InputCommand { Attack = true });
            ai3.Pos = new Vec2(-18.5f, 0f);
            bool jammed = false;
            sim3.SetHumanInput(0, new InputCommand { MoveX = 1f });
            for (int i = 0; i < 150 && !jammed; i++)
            {
                sim3.Step();
                if (!h3.SkateRiding) jammed = true;
            }
            sim3.SetHumanInput(0, new InputCommand());
            Check(jammed, "skateboard jams after hitting a cat");
            Near(ai3.Hp, sim3.Config.CatMaxHp - sim3.Config.SkateJamDamage, 0.001f, "skateboard only deals 1 damage");
            Check(sk3.Respawning && !sk3.Available, "jammed skateboard is consumed");
            Check(h3.SlideVel.Length < 0.01f, "speed reset to zero after jamming");
        }

        private static void TestPenaltyModes()
        {
            // cancel rules: no automatic rules at all
            var cfg0 = Quiet(1, 1);
            cfg0.RuleViolationPenalty = 0;
            cfg0.FirstRuleDelay = 0.05f;
            cfg0.RuleInterval = 1f;
            var sim0 = new Simulation(cfg0);
            ParkAi(FirstAi(sim0));
            sim0.StepSeconds(6f);
            Check(sim0.ActiveRule == RuleType.None && sim0.PendingRule == RuleType.None, "cancel-rules mode never spawns rules");

            // attacked: nearby AI aggro and attack the violator
            var cfgAtk = Quiet(1, 1);
            cfgAtk.RuleViolationPenalty = 2;
            var simAtk = new Simulation(cfgAtk);
            Cat hA = simAtk.FindHuman(0);
            Cat aiA = FirstAi(simAtk);
            simAtk.DebugTeleportHuman(0, new Vec2(-14f, -1f));
            aiA.Pos = hA.Pos + new Vec2(1.4f, 0f);
            aiA.AiIdleTimer = 0f;
            aiA.AttackCooldown = 0f;
            simAtk.DebugForceRule(RuleType.Grooming);
            simAtk.StepSeconds(cfgAtk.GroomReactionWindow + 0.35f);
            Check(aiA.AiAggroTargetId == hA.Id && aiA.AiAggroTimer > 0f, "attacked mode: AI aggro on violator");
            Check(hA.ProtestTimer <= 0f, "attacked mode does not use default protest timer");
            float hp0 = hA.Hp;
            simAtk.StepSeconds(3f);
            Check(hA.Hp < hp0 || hA.Dead, "attacked mode: AI attacks the violator, hp " + hp0 + " -> " + hA.Hp);

            // flash: 10s white glow, no AI standoff/aggro
            var cfgF = Quiet(1, 1);
            cfgF.RuleViolationPenalty = 3;
            var simF = new Simulation(cfgF);
            Cat hF = simF.FindHuman(0);
            Cat aiF = FirstAi(simF);
            simF.DebugTeleportHuman(0, new Vec2(-14f, -1f));
            aiF.Pos = hF.Pos + new Vec2(2.2f, 0f);
            aiF.AiIdleTimer = 9999f; aiF.AttackCooldown = 9999f;
            simF.DebugForceRule(RuleType.Grooming);
            simF.StepSeconds(cfgF.GroomReactionWindow + 0.35f);
            Check(hF.GlowTimer > cfgF.ViolationFlashDuration - 0.5f && hF.GlowTimer <= cfgF.ViolationFlashDuration + 0.01f, "flash mode: 10s glow got " + hF.GlowTimer);
            Check(aiF.AiStandoffTargetId != hF.Id || aiF.AiStandoffTimer <= 0f, "flash mode: no standoff");
            Check(!(aiF.AiAggroTargetId == hF.Id && aiF.AiAggroTimer > 0f), "flash mode: no aggro");
            simF.StepSeconds(cfgF.ViolationFlashDuration + 0.5f);
            Check(hF.GlowTimer <= 0f, "flash glow ends after 10s");
        }

        private static void TestGlassBottle()
        {
            var cfg = Quiet(1, 1);
            cfg.AiVisionRange = 9f;
            var sim = new Simulation(cfg);
            Cat h = sim.FindHuman(0);
            Cat ai = FirstAi(sim);
            Check(FindProp(sim, PropType.GlassBottle, 0) != null, "glass bottle layout spawn exists");
            Prop bottle = sim.DebugSpawnProp(PropType.GlassBottle, new Vec2(0f, -8f));
            Check(bottle != null && bottle.Available && !bottle.Toppled, "glass bottle spawns upright");
            ParkAi(ai);
            sim.DebugTeleportHuman(0, bottle.Pos + new Vec2(0.8f, 0f));
            sim.StepSeconds(0.6f);
            Check(!bottle.Toppled && h.State == CatState.Normal, "humans are not auto-controlled by glass bottles");
            h.Facing = (float)Math.Atan2(bottle.Pos.Y - h.Pos.Y, bottle.Pos.X - h.Pos.X);
            sim.SetHumanInput(0, new InputCommand { Interact = true });
            sim.Step();
            sim.SetHumanInput(0, new InputCommand());
            Check(bottle.Toppled, "human E knocks the bottle over");
            bottle.Toppled = false;
            bottle.Timer = 0f;
            sim.DebugTeleportHuman(0, new Vec2(-32f, 20f));
            ai.Pos = sim.ResolveStaticCollision(bottle.Pos + new Vec2(-3.0f, 0f), cfg.CatRadius);
            ai.Vel = Vec2.Zero;
            ai.AiIdleTimer = 0f;
            ai.AttackCooldown = 9999f;
            ai.AiAggroTargetId = -1;
            ai.AiAggroTimer = 0f;
            bool toppled = false;
            for (int i = 0; i < 30 * 5 && !toppled; i++)
            {
                sim.Step();
                if (bottle.Toppled) toppled = true;
            }
            Check(toppled, "AI sees the bottle and knocks it over");
            Check(bottle.Timer > cfg.GlassBottleRespawn - 2f && bottle.Timer <= cfg.GlassBottleRespawn, "knocked bottle respawn timer " + bottle.Timer);
            sim.StepSeconds(cfg.GlassBottleRespawn + 0.5f);
            Check(bottle.Available && !bottle.Toppled, "knocked bottle reappears upright later");
        }

        private static void TestSnapshotV5()
        {
            var cfg = Quiet(1, 1);
            var sim = new Simulation(cfg);
            Cat h = sim.FindHuman(0);
            Cat ai = FirstAi(sim);
            ParkAi(ai);
            h.InvisTimer = 7.5f;
            h.ClothTimer = 8.5f;
            h.ClothGroomTimer = 2.5f;
            h.GlowTimer = 5.5f;
            h.BalloonShield = true;
            h.SkateDurability = 4f;
            h.SkateRiding = true; // just for mirror check
            sim.DebugGiveCarried(0, PropType.WaterGun);
            Prop gun = sim.GetProp(h.CarryPropId);
            gun.Pos = h.Pos;
            Prop flying = sim.DebugSpawnProp(PropType.BananaPeel, new Vec2(3f, 3f));
            flying.InFlight = true; flying.Available = false;
            Critter rat = sim.DebugSpawnGiantRat(new Vec2(5f, 0f));
            rat.Hp = 12f;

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
            Near(ch.InvisTimer, 7.5f, 0.15f, "invis timer synced");
            Near(ch.ClothTimer, 8.5f, 0.15f, "cloth timer synced");
            Near(ch.GlowTimer, 5.5f, 0.15f, "glow timer synced");
            Check(ch.BalloonShield, "balloon shield synced");
            Check(ch.Carry == CarryKind.Prop && ch.CarryPropId == h.CarryPropId, "carried prop id synced");
            Check(ch.SkateDurability >= 3.9f, "skate durability synced");
            Check(cs.Props[gun.Id].Carried, "prop Carried bit synced");
            Check(cs.Props[gun.Id].CarrierId == 0, "client prop carrier mapped");
            Check(cs.Props[flying.Id].InFlight, "prop InFlight bit synced");
            bool ratOk = false;
            for (int i = 0; i < cs.Critters.Count; i++)
            {
                Critter cc = cs.Critters[i];
                if (cc.Active && cc.Kind == CritterKind.GiantRat && Math.Abs(cc.Hp - 12f) < 0.5f && Math.Abs(cc.MaxHp - cfg.GiantRatMaxHp) < 0.01f) ratOk = true;
            }
            Check(ratOk, "giant rat HP synced");
        }
    }
}

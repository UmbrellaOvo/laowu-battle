using System;
using System.Collections.Generic;
using LaoWu.Core;

namespace LaoWu.Tests
{
    /// <summary>Tests for M8-M10: rescale, heavy attack, stress reflex, hiss, yowl, sprint/stamina/chew, skills, bell, pickups, AI names.</summary>
    internal static class Expansion2Tests
    {
        public static void RunAll(Action<string, Action> run)
        {
            run("Scale: HP 10, stamina 10, slow speed config", TestScale);
            run("Heavy attack: 3x dash motion, damage, self cost, stamina", TestHeavy);
            run("Hit: i-frames + stress flinch + involuntary dash", TestHitStress);
            run("Hiss: nearby cat startles and is pushed", TestHiss);
            run("Yowl: pulls AI cats into a standoff ring", TestYowl);
            run("Sprint & stamina: drain, cap, regen, grooming x2", TestSprintStamina);
            run("Chew gum: 5s idle consumes 6.66 stamina and heals 1", TestChewGum);
            run("Skill: Earth Palm pounce & burst", TestSkillEarthPalm);
            run("Skill: Stego Mode damage & speed buff", TestSkillStego);
            run("Skill: Play Dead untargetable, returns after timer", TestSkillPlayDead);
            run("Skill: Tail Whip 360 damage & knockback", TestSkillTailWhip);
            run("Bell: pickup, pass, miss hurts, catch transfers", TestBell);
            run("Pickups: fish snack heals, catnip buffs, do not block", TestPickups);
            run("AI: human-like names, hidden skills, no bot labels", TestAiHumanLike);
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
                Seed = 881001
            };
        }

        private static Cat FirstAi(Simulation sim)
        {
            for (int i = 0; i < sim.Cats.Count; i++) if (!sim.Cats[i].IsHuman) return sim.Cats[i];
            return null;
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

        private static void TestScale()
        {
            var cfg = new MatchConfig();
            Near(cfg.CatMaxHp, 10f, 1e-4f, "HP 10");
            Near(cfg.StaminaMax, 10f, 1e-4f, "stamina 10");
            Check(cfg.CatSpeed < 4.0f && cfg.CatSpeed > 2.5f, "slower base speed: " + cfg.CatSpeed);
            var sim = new Simulation(Quiet(1, 2));
            Cat h = sim.FindHuman(0);
            Near(h.Hp, 10f, 0.001f, "human HP");
            Near(h.Stamina, 10f, 0.001f, "human stamina");
            Check(h.Skill != SkillType.None, "human has a random skill");
            foreach (Cat c in sim.Cats) Check(c.Skill != SkillType.None, "every cat gets a skill: " + c.Name);
        }

        private static void TestHeavy()
        {
            // A) Hold-to-charge, release-to-dash: no dash and no stamina spent while the key is held.
            var cfg = Quiet(1, 1);
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            Cat ai = FirstAi(sim);
            ai.Pos = new Vec2(15f, 9f); // far away, path of dash is clear
            sim.DebugTeleportHuman(0, new Vec2(-14f, -1f));
            human.Facing = (float)(Math.PI * 0.5);
            Vec2 start = human.Pos;
            sim.SetHumanInput(0, new InputCommand { Heavy = true });
            StepFor(sim, 0.4f);
            Check(human.HeavyCharging, "holding heavy starts charging");
            Check(human.HeavyDashTimer <= 0f && human.HeavyRecover <= 0f, "no dash while the key is still held");
            Check(Vec2.Distance(human.Pos, start) < 0.05f, "cat does not move while charging");
            Near(human.Stamina, cfg.StaminaMax, 0.001f, "stamina not spent before release");
            Near(human.HeavyCooldown, 0f, 0.001f, "cooldown starts on release");
            // Release the key -> dash fires immediately; stamina is paid on the release tick.
            sim.SetHumanInput(0, new InputCommand());
            sim.Step();
            Near(human.Stamina, cfg.StaminaMax - cfg.HeavyStaminaCost, 0.001f, "heavy costs stamina on release");
            Check(human.HeavyCooldown > 0f, "heavy cooldown armed on release");
            Check(human.HeavyDashTimer > 0f || human.HeavyRecover > 0f, "dash starts on the release tick");
            StepFor(sim, cfg.HeavyDashTime + 0.15f);
            float moved = Vec2.Distance(start, human.Pos);
            float expected = cfg.CatSpeed * cfg.HeavySpeedFactor * cfg.HeavyDashTime;
            Check(moved > expected * 0.8f, "dash should cover about " + expected + "m, moved=" + moved);
            Check(moved > cfg.CatSpeed * cfg.HeavyDashTime * 1.8f, "dash noticeably faster than walking");

            // B) Charged heavy hit: 4 damage + knockback, attacker takes no damage.
            var cfg2 = Quiet(1, 1);
            var sim2 = new Simulation(cfg2);
            Cat h2 = sim2.FindHuman(0);
            Cat a2 = FirstAi(sim2);
            sim2.DebugTeleportHuman(0, new Vec2(-14f, -1f));
            a2.AttackCooldown = 999f;
            a2.AiIdleTimer = 5f;
            a2.Pos = h2.Pos + new Vec2(0f, 1.8f);
            h2.Facing = (float)(Math.PI * 0.5);
            float aStartY = a2.Pos.Y;
            sim2.SetHumanInput(0, new InputCommand { Heavy = true });
            StepFor(sim2, 0.5f);
            Check(h2.HeavyCharging && a2.Hp >= cfg2.CatMaxHp - 0.01f, "charged, still no hit before release");
            sim2.SetHumanInput(0, new InputCommand());
            sim2.Step();
            Check(h2.HeavyDashTimer > 0f || h2.HeavyRecover > 0f, "charged release triggers the heavy dash");
            StepFor(sim2, 0.7f);
            Near(a2.Hp, cfg2.CatMaxHp - cfg2.HeavyDamage, 0.001f, "heavy damage");
            Near(h2.Hp, cfg2.CatMaxHp, 0.001f, "heavy attacker takes no damage");
            Check(a2.Pos.Y > aStartY + 0.3f, "heavy knockback pushes target away");

            // C) Released before the charge time -> it was only a light attack (2 dmg, no heavy cooldown/stamina).
            var cfg3 = Quiet(1, 1);
            var sim3 = new Simulation(cfg3);
            Cat h3 = sim3.FindHuman(0);
            Cat a3 = FirstAi(sim3);
            sim3.DebugTeleportHuman(0, new Vec2(-14f, -1f));
            a3.AttackCooldown = 999f;
            a3.AiIdleTimer = 5f;
            a3.Pos = h3.Pos + new Vec2(0f, 0.8f);
            h3.Facing = (float)(Math.PI * 0.5);
            float st3 = h3.Stamina;
            sim3.SetHumanInput(0, new InputCommand { Heavy = true });
            sim3.Step();
            Check(h3.HeavyCharging && h3.HeavyChargeTimer < cfg3.HeavyMinCharge, "charging just started");
            sim3.SetHumanInput(0, new InputCommand());
            sim3.Step();
            Near(a3.Hp, cfg3.CatMaxHp - cfg3.AttackDamage, 0.001f, "short press = light attack damage, hp=" + a3.Hp);
            Check(h3.HeavyCooldown <= 0f, "short press does not trigger heavy cooldown");
            Near(h3.Stamina, st3, 0.2f, "short press does not cost heavy stamina");
            Check(h3.AttackCooldown > 0f, "short press uses the light attack cooldown");
        }

        private static void TestHitStress()
        {
            var cfg = Quiet(1, 1);
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            Cat ai = FirstAi(sim);
            ai.AttackCooldown = 999f;
            ai.Pos = human.Pos + new Vec2(0f, 0.8f);
            human.Facing = (float)(Math.PI * 0.5);

            sim.SetHumanInput(0, new InputCommand { Attack = true });
            sim.Step();
            Near(ai.Hp, cfg.CatMaxHp - cfg.AttackDamage, 0.001f, "light hit damage");
            Near(human.Hp, cfg.CatMaxHp, 0.001f, "attacker loses no HP when hitting");
            Check(ai.InvulnTimer > 0f, "short invulnerability after hit");
            Check(ai.State == CatState.Reflex && ai.Reflex == ReflexType.PuffUp, "stress reflex triggered");
            Check(ai.StressDashTimer > 0f && ai.StressDir.SqrLength > 0.5f, "stress dash queued away from attacker");
            Check(ai.StressPath != null && ai.StressPath.Length > 3, "stress plans a zigzag polyline (>3 points)");

            // Second hit inside i-frames must be ignored (no damage, no self cost).
            sim.SetHumanInput(0, new InputCommand());
            ai.Pos = human.Pos + new Vec2(0f, 0.8f);
            human.AttackCooldown = 0f;
            float hpBefore = ai.Hp;
            float humanBefore = human.Hp;
            sim.SetHumanInput(0, new InputCommand { Attack = true });
            sim.Step();
            Near(ai.Hp, hpBefore, 0.001f, "i-frames block immediate second hit");
            Near(human.Hp, humanBefore, 0.001f, "blocked hit leaves HP unchanged");

            // After flinch the cat dashes away involuntarily without input.
            sim.SetHumanInput(0, new InputCommand());
            float dist0 = Vec2.Distance(ai.Pos, human.Pos);
            StepFor(sim, 0.9f);
            float dist1 = Vec2.Distance(ai.Pos, human.Pos);
            Check(dist1 > dist0 + 0.8f, "stress dash moves cat away without input: d0=" + dist0 + " d1=" + dist1);
            Check(ai.State == CatState.Normal, "returns to normal after stress dash, state=" + ai.State);
        }

        private static void TestHiss()
        {
            var cfg = Quiet(1, 1);
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            Cat ai = FirstAi(sim);
            ai.AttackCooldown = 999f;
            ai.Pos = human.Pos + new Vec2(1.5f, 0f);
            float d0 = Vec2.Distance(ai.Pos, human.Pos);

            sim.SetHumanInput(0, new InputCommand { Hiss = true });
            sim.Step();
            Check(human.HissCooldown > 0f, "hiss cooldown");
            Check(ai.State == CatState.Reflex && ai.Reflex == ReflexType.Startle, "nearby cat startled, state=" + ai.State + "/" + ai.Reflex);
            Check(human.Hp == cfg.CatMaxHp && ai.Hp == cfg.CatMaxHp, "hiss deals no damage");
            sim.SetHumanInput(0, new InputCommand());
            StepFor(sim, 0.35f);
            float d1 = Vec2.Distance(ai.Pos, human.Pos);
            Check(d1 > d0 + 0.25f, "hiss pushes nearby cat away: d0=" + d0 + " d1=" + d1);
            StepFor(sim, 0.5f);
            Check(ai.State != CatState.Reflex || ai.Reflex != ReflexType.Startle, "startle ends after a short time");
        }

        private static void TestYowl()
        {
            var cfg = Quiet(1, 3);
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            Cat ai = FirstAi(sim);
            ai.Pos = human.Pos + new Vec2(0f, 5.0f);
            ai.Pos = sim.ResolveStaticCollision(ai.Pos, cfg.CatRadius);
            ai.AttackCooldown = 999f;

            sim.SetHumanInput(0, new InputCommand { Yowl = true });
            sim.Step();
            Check(human.YowlCooldown > 0f && human.YowlTimer > 0f, "yowl started");
            Check(ai.AiStandoffTargetId == human.Id && ai.AiStandoffTimer > 0f, "AI drawn into standoff");
            sim.SetHumanInput(0, new InputCommand());
            float d0 = Vec2.Distance(ai.Pos, human.Pos);
            StepFor(sim, 1.2f);
            float d1 = Vec2.Distance(ai.Pos, human.Pos);
            Check(d1 < d0 - 0.3f, "AI approaches the standoff ring: d0=" + d0 + " d1=" + d1);
            Check(d1 >= cfg.StandoffRingMin - 0.6f, "AI stops around the ring, d1=" + d1);
            Near(human.Hp, cfg.CatMaxHp, 0.001f, "no attacks during the standoff");
            StepFor(sim, cfg.StandoffDuration + 0.5f);
            Check(ai.AiStandoffTimer <= 0f, "standoff ends");
        }

        private static void TestSprintStamina()
        {
            var cfg = Quiet(1, 1);
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            Cat ai = FirstAi(sim);
            ai.Pos = new Vec2(15f, 9f);
            ai.AttackCooldown = 999f;
            // Use a known-open lane so the measurement never depends on the random spawn anchor.
            Vec2 home = new Vec2(-16.5f, 1.5f);
            sim.DebugTeleportHuman(0, home);

            // walk 1s
            sim.DebugTeleportHuman(0, home);
            sim.SetHumanInput(0, new InputCommand { MoveX = 1f });
            StepFor(sim, 1.0f);
            float walkDx = human.Pos.X - home.X;

            // sprint 1s
            sim.DebugTeleportHuman(0, home);
            human.Stamina = cfg.StaminaMax;
            sim.SetHumanInput(0, new InputCommand { MoveX = 1f, Sprint = true });
            StepFor(sim, 1.0f);
            float sprintDx = human.Pos.X - home.X;
            Check(sprintDx > walkDx * 1.2f, "sprint faster than walk: " + walkDx + " vs " + sprintDx);
            Check(human.Stamina < cfg.StaminaMax - 1.0f, "sprinting drains stamina: " + human.Stamina);

            // no stamina -> cannot sprint
            sim.DebugTeleportHuman(0, home);
            human.Stamina = 0.01f;
            sim.SetHumanInput(0, new InputCommand { MoveX = 1f, Sprint = true });
            StepFor(sim, 0.5f);
            float exhaustedDx = human.Pos.X - home.X;
            Check(exhaustedDx < walkDx * 0.6f, "no sprint when exhausted: " + exhaustedDx);

            // idle regen x1
            sim.DebugTeleportHuman(0, home);
            sim.SetHumanInput(0, new InputCommand());
            human.Stamina = 0f;
            StepFor(sim, 2.0f);
            Near(human.Stamina, 2f, 0.15f, "idle regen x1");

            // grooming regen x2
            sim.DebugTeleportHuman(0, home);
            human.Stamina = 0f;
            sim.DebugForceRule(RuleType.Grooming);
            sim.SetHumanInput(0, new InputCommand { Groom = true });
            sim.Step();
            sim.SetHumanInput(0, new InputCommand());
            sim.Step();
            Check(human.State == CatState.Grooming, "grooming started");
            StepFor(sim, 0.8f);
            Check(human.Stamina > 1.4f, "grooming regen faster (x2): " + human.Stamina);
        }

        private static void TestChewGum()
        {
            var cfg = Quiet(1, 1);
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            Cat ai = FirstAi(sim);
            ai.Pos = new Vec2(15f, 9f);
            ai.AttackCooldown = 999f;
            human.Hp = 6f;
            human.Stamina = cfg.StaminaMax;
            // Standing idle while hurt NO LONGER auto-chews: stamina regens, HP unchanged.
            sim.SetHumanInput(0, new InputCommand());
            StepFor(sim, 2f);
            Check(human.ChewTimer < 0.05f && Math.Abs(human.Hp - 6f) < 0.001f, "no auto chew while standing idle");
            human.Stamina = 4f;
            StepFor(sim, 1f);
            Check(human.Stamina > 4.8f && Math.Abs(human.Hp - 6f) < 0.001f, "idle stamina regen no longer conflicts with chew: st=" + human.Stamina);
            // Short tap G still grooms.
            sim.SetHumanInput(0, new InputCommand { Groom = true });
            sim.Step();
            sim.SetHumanInput(0, new InputCommand());
            sim.Step();
            Check(human.State == CatState.Grooming, "short G tap starts grooming");
            StepFor(sim, cfg.GroomDuration + 0.2f);
            Check(human.State == CatState.Normal, "groom finished");
            // Long press G (hold) chews gum: 5s, -6.66 stamina, +1 HP.
            human.Hp = 6f;
            human.Stamina = cfg.StaminaMax;
            human.ChewTimer = 0f;
            sim.SetHumanInput(0, new InputCommand { Groom = true });
            sim.Step();
            StepFor(sim, cfg.GroomHoldThreshold + 0.05f);
            Check(human.State == CatState.Normal, "holding G does not start grooming");
            Check(human.ChewTimer > 0.01f, "long press G starts chewing");
            StepFor(sim, cfg.ChewDuration - 0.3f);
            Near(human.Hp, 6f, 0.001f, "no heal before 5s of chewing");
            Check(human.ChewTimer > cfg.ChewDuration - 1f, "chew progress tracked: " + human.ChewTimer);
            StepFor(sim, 0.5f);
            Near(human.Hp, 7f, 0.001f, "holding G for 5s heals 1 HP");
            Check(human.Stamina <= cfg.StaminaMax - cfg.ChewStaminaCost + 0.6f, "chewing consumed 6.66 stamina: " + human.Stamina);
            Check(human.ChewTimer < 1f, "chew cycle restarts");
            sim.SetHumanInput(0, new InputCommand());
            sim.Step();
            Check(human.ChewTimer <= 0.001f, "releasing G stops chewing");
        }

        private static void TestSkillEarthPalm()
        {
            var cfg = Quiet(1, 1);
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            Cat ai = FirstAi(sim);
            ai.AttackCooldown = 999f;
            ai.Pos = human.Pos + new Vec2(0f, 2.9f);
            human.Facing = (float)(Math.PI * 0.5);
            sim.DebugSetHumanSkill(0, SkillType.EarthPalm);
            sim.SetHumanInput(0, new InputCommand { Skill = true });
            sim.Step();
            Check(human.PalmDashTimer > 0f || human.SkillAnimTimer > 0f, "palm dash started");
            Check(human.SkillCooldown > 0f, "skill cooldown");
            bool skillEvent = false;
            for (int i = 0; i < sim.Events.Count; i++)
                if (sim.Events[i].Kind == SimEventKind.Skill && sim.Events[i].Text.Contains("老吴撼地掌")) skillEvent = true;
            Check(skillEvent, "skill event reveals the skill name");
            sim.SetHumanInput(0, new InputCommand());
            StepFor(sim, 0.6f);
            Near(ai.Hp, cfg.CatMaxHp - cfg.EarthPalmDamage, 0.001f, "palm burst damage");
        }

        private static void TestSkillStego()
        {
            var cfg = Quiet(1, 1);
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            Cat ai = FirstAi(sim);
            ai.AttackCooldown = 999f;
            sim.DebugSetHumanSkill(0, SkillType.StegoMode);
            sim.SetHumanInput(0, new InputCommand { Skill = true });
            sim.Step();
            Check(human.StegoTimer > 0f, "stego buff active");
            sim.SetHumanInput(0, new InputCommand());
            ai.Pos = human.Pos + new Vec2(0f, 0.8f);
            human.Facing = (float)(Math.PI * 0.5);
            human.AttackCooldown = 0f;
            sim.SetHumanInput(0, new InputCommand { Attack = true });
            sim.Step();
            float expected = cfg.CatMaxHp - cfg.AttackDamage * cfg.StegoDamageMult;
            Near(ai.Hp, expected, 0.02f, "stego boosts attack damage");

            // speed boost check on open ground
            var sim2 = new Simulation(Quiet(1, 1));
            Cat h2 = sim2.FindHuman(0);
            Cat a2 = FirstAi(sim2);
            a2.Pos = new Vec2(15f, 9f);
            sim2.DebugSetHumanSkill(0, SkillType.StegoMode);
            h2.Facing = 0f;
            sim2.SetHumanInput(0, new InputCommand { Skill = true });
            sim2.Step();
            sim2.SetHumanInput(0, new InputCommand { MoveX = 1f });
            Vec2 start = h2.Pos;
            StepFor(sim2, 0.8f);
            float dx = h2.Pos.X - start.X;
            Check(dx > cfg.CatSpeed * cfg.StegoSpeedMult * 0.8f - 0.4f, "stego speeds movement up: dx=" + dx);
        }

        private static void TestSkillPlayDead()
        {
            var cfg = Quiet(1, 1);
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            Cat ai = FirstAi(sim);
            sim.DebugSetHumanSkill(0, SkillType.PlayDead);
            sim.SetHumanInput(0, new InputCommand { Skill = true });
            sim.Step();
            Check(human.State == CatState.PlayDead, "play dead state, got " + human.State);
            Check(sim.FindNearestCat(ai, 20f, false) == null, "fake-dead cat is not targetable");
            sim.SetHumanInput(0, new InputCommand { MoveX = 1f });
            Vec2 p = human.Pos;
            StepFor(sim, 1.0f);
            Near(human.Pos.X, p.X, 0.01f, "cannot move while playing dead");
            Check(human.State == CatState.PlayDead, "still faking");
            StepFor(sim, cfg.PlayDeadDuration);
            Check(human.State == CatState.Normal, "returns to normal after timer, state=" + human.State);
        }

        private static void TestSkillTailWhip()
        {
            var cfg = Quiet(1, 1);
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            Cat ai = FirstAi(sim);
            ai.AttackCooldown = 999f;
            ai.Pos = human.Pos + new Vec2(1.5f, 0f);
            float x0 = ai.Pos.X;
            sim.DebugSetHumanSkill(0, SkillType.TailWhip);
            sim.SetHumanInput(0, new InputCommand { Skill = true });
            sim.Step();
            Near(ai.Hp, cfg.CatMaxHp - cfg.TailWhipDamage, 0.001f, "tail whip damage");
            Check(human.SkillCooldown > 0f, "cooldown set");
            sim.SetHumanInput(0, new InputCommand());
            StepFor(sim, 0.4f);
            Check(ai.Pos.X > x0 + 0.3f, "tail whip knocks target away: x0=" + x0 + " x1=" + ai.Pos.X);
        }

        private static void TestBell()
        {
            // --- Pass and miss ---
            var cfg = Quiet(2, 0);
            var sim = new Simulation(cfg);
            Cat p0 = sim.FindHuman(0);
            Cat p1 = sim.FindHuman(1);
            p1.AttackCooldown = 999f;
            Prop bell = FindProp(sim, PropType.Bell);
            Check(bell != null, "bell prop exists");
            sim.DebugTeleportHuman(0, bell.Pos + new Vec2(0f, -0.7f));
            sim.SetHumanInput(0, new InputCommand { Interact = true });
            sim.Step();
            Check(p0.Carry == CarryKind.Bell && bell.CarrierId == p0.Id && !bell.Available, "picked up bell");
            sim.SetHumanInput(0, new InputCommand());
            sim.Step(); // release the key: one press must not also pass the bell in the same hold

            p0.Facing = (float)(Math.PI * 0.5);
            p1.Pos = p0.Pos + new Vec2(0f, 2.6f);
            sim.SetHumanInput(0, new InputCommand { Interact = true });
            sim.Step();
            Check(p0.Carry == CarryKind.None && bell.InFlight && bell.TargetId == p1.Id, "bell passed to target");
            sim.SetHumanInput(0, new InputCommand());
            StepFor(sim, cfg.BellFlightTime + 0.05f);
            Check(p1.IncomingBellPropId == bell.Id && p1.BellCatchTimer > 0f, "target has catch window");
            // p1 does nothing -> miss, takes 2 damage
            float hp0 = p1.Hp;
            StepFor(sim, cfg.BellCatchWindow + 0.1f);
            Near(p1.Hp, hp0 - cfg.BellMissDamage, 0.01f, "missed catch hurts target");
            Check(bell.Available && bell.TargetId < 0, "bell drops on the ground after miss");

            // --- Catch ---
            var sim2 = new Simulation(Quiet(2, 0));
            Cat q0 = sim2.FindHuman(0);
            Cat q1 = sim2.FindHuman(1);
            Prop bell2 = FindProp(sim2, PropType.Bell);
            sim2.DebugTeleportHuman(0, bell2.Pos + new Vec2(0f, -0.7f));
            sim2.SetHumanInput(0, new InputCommand { Interact = true });
            sim2.Step();
            sim2.SetHumanInput(0, new InputCommand());
            sim2.Step();
            q0.Facing = (float)(Math.PI * 0.5);
            q1.Pos = q0.Pos + new Vec2(0f, 2.6f);
            sim2.SetHumanInput(0, new InputCommand { Interact = true });
            sim2.Step();
            sim2.SetHumanInput(0, new InputCommand());
            StepFor(sim2, cfg.BellFlightTime + 0.05f);
            Check(q1.IncomingBellPropId == bell2.Id, "incoming bell");
            sim2.SetHumanInput(1, new InputCommand { Interact = true });
            sim2.Step();
            Check(q1.Carry == CarryKind.Bell && bell2.CarrierId == q1.Id, "catch transfers the bell");
            Check(q1.Hp == cfg.CatMaxHp, "catching avoids damage");
        }

        private static void TestPickups()
        {
            var cfg = Quiet(1, 1);
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            Cat ai = FirstAi(sim);
            ai.Pos = new Vec2(15f, 9f);
            ai.AttackCooldown = 999f;

            Prop snack = FindProp(sim, PropType.FishSnack);
            Check(snack != null && !snack.BlocksMovement, "snack exists and does not block");
            human.Hp = 5f;
            sim.DebugTeleportHuman(0, snack.Pos + new Vec2(0f, -0.4f));
            sim.SetHumanInput(0, new InputCommand { Interact = true });
            sim.Step();
            Near(human.Hp, 5f + cfg.FishSnackHeal, 0.001f, "fish snack heals");
            Check(!snack.Available, "snack consumed");
            sim.SetHumanInput(0, new InputCommand());
            StepFor(sim, cfg.FishSnackRespawn + 0.5f);
            Check(snack.Available, "snack respawns");

            Prop nip = FindProp(sim, PropType.Catnip);
            Check(nip != null && !nip.BlocksMovement, "catnip exists and does not block");
            sim.DebugTeleportHuman(0, nip.Pos + new Vec2(0f, -0.4f));
            sim.SetHumanInput(0, new InputCommand { Interact = true });
            sim.Step();
            Check(human.CatnipTimer > 2.5f, "catnip buff active: " + human.CatnipTimer);
            Check(!nip.Available, "catnip consumed");
        }

        private static void TestAiHumanLike()
        {
            var sim = new Simulation(Quiet(1, 16));
            var seen = new HashSet<string>();
            for (int i = 0; i < sim.Cats.Count; i++)
            {
                Cat c = sim.Cats[i];
                if (c.IsHuman) continue;
                Check(!c.Name.StartsWith("猫#") && !c.Name.Contains("AI") && !c.Name.Contains("机器人"), "AI name should look human: " + c.Name);
                Check(seen.Add(c.Name), "AI names unique: " + c.Name);
                Check(c.Skill >= SkillType.EarthPalm && c.Skill <= SkillType.TailWhip, "AI has a random skill");
            }
        }
    }
}

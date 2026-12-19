using System;
using LaoWu.Core;

namespace LaoWu.Tests
{
    /// <summary>Tests for M16: hazards beyond cars (firecracker, shock box), mystery button absurd outcomes, prompts.</summary>
    internal static class M16Tests
    {
        public static void RunAll(Action<string, Action> run)
        {
            run("M16 hazard: firecracker fuse explodes after 1.5s, hurts everyone in radius", TestFirecracker);
            run("M16 hazard: shock box zaps nearby cats but not the one who slaps it", TestShockBox);
            run("M16 mystery button: prompt text + 5 absurd outcomes", TestMysteryButton);
            run("M16 prompts: new hazard/toy prompts exist", TestPrompts);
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
                Seed = 424242
            };
        }

        private static Prop FindProp(Simulation sim, PropType type)
        {
            for (int i = 0; i < sim.Props.Count; i++) if (sim.Props[i].Type == type) return sim.Props[i];
            return null;
        }

        private static Cat FirstAi(Simulation sim)
        {
            for (int i = 0; i < sim.Cats.Count; i++) if (!sim.Cats[i].IsHuman) return sim.Cats[i];
            return null;
        }

        private static void TestFirecracker()
        {
            var cfg = Quiet(1, 1);
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            Cat ai = FirstAi(sim);
            Prop fc = FindProp(sim, PropType.Firecracker);
            Check(fc != null && fc.Available && !fc.On, "firecracker ready");
            sim.DebugTeleportHuman(0, fc.Pos + new Vec2(0f, -(fc.Radius + 0.55f)));
            ai.Pos = fc.Pos + new Vec2(1.9f, 0f);
            ai.AiIdleTimer = 999f;
            ai.AttackCooldown = 999f;
            sim.SetHumanInput(0, new InputCommand { Interact = true });
            sim.Step();
            sim.SetHumanInput(0, new InputCommand());
            Check(fc.On && !fc.Available, "fuse lit");
            Near(fc.Timer, cfg.FirecrackerFuse, 0.05f, "fuse timer");
            sim.StepSeconds(0.8f);
            Near(ai.Hp, cfg.CatMaxHp, 0.01f, "no explosion before 1.5s");
            sim.StepSeconds(1.0f);
            Near(ai.Hp, cfg.CatMaxHp - cfg.FirecrackerDamage, 0.001f, "AI in blast radius takes 2 damage, hp=" + ai.Hp);
            Near(human.Hp, cfg.CatMaxHp - cfg.FirecrackerDamage, 0.001f, "linger near the firecracker and you get hurt too, hp=" + human.Hp);
            Check(!fc.On && !fc.Available, "firecracker spent, cooling down");
            sim.StepSeconds(cfg.FirecrackerRespawn + 0.4f);
            Check(fc.Available && !fc.On, "firecracker respawns");
        }

        private static void TestShockBox()
        {
            var cfg = Quiet(1, 1);
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            Cat ai = FirstAi(sim);
            Prop box = FindProp(sim, PropType.ShockBox);
            Check(box != null && box.Available, "shock box ready");
            sim.DebugTeleportHuman(0, box.Pos + new Vec2(0f, -(box.Radius + 0.55f)));
            ai.Pos = box.Pos + new Vec2(1.8f, 0f);
            ai.AiIdleTimer = 999f;
            ai.AttackCooldown = 999f;
            sim.SetHumanInput(0, new InputCommand { Interact = true });
            sim.Step();
            sim.SetHumanInput(0, new InputCommand());
            Near(ai.Hp, cfg.CatMaxHp - cfg.ShockDamage, 0.001f, "neighbor gets zapped for 2, hp=" + ai.Hp);
            Near(human.Hp, cfg.CatMaxHp, 0.001f, "the cat who slaps the box is safe, hp=" + human.Hp);
            Check(!box.Available, "shock box on cooldown");
            sim.StepSeconds(cfg.ShockRespawn + 0.4f);
            Check(box.Available, "shock box recharges");
        }

        private static void TestMysteryButton()
        {
            // Outcome 0: swarm of mice pours out
            {
                var cfg = Quiet(1, 1);
                var sim = new Simulation(cfg);
                Cat human = sim.FindHuman(0);
                Prop btn = FindProp(sim, PropType.MysteryButton);
                Check(btn != null && btn.Available, "button exists");
                Check(PromptLogic.PromptAction(btn) == "有一个按钮，按下去会怎么样呢", "button prompt text: " + PromptLogic.PromptAction(btn));
                sim.DebugButtonOutcome = 0;
                sim.DebugTeleportHuman(0, btn.Pos + new Vec2(0f, -0.62f));
                int before = sim.Critters.Count;
                sim.SetHumanInput(0, new InputCommand { Interact = true });
                sim.Step();
                sim.SetHumanInput(0, new InputCommand());
                int spawned = sim.Critters.Count - before;
                Check(spawned >= cfg.MouseSwarmCount, "mouse swarm bursts out: " + spawned + " critters");
                bool miceOnly = true;
                for (int i = before; i < sim.Critters.Count; i++) if (sim.Critters[i].Kind != CritterKind.Mouse) miceOnly = false;
                Check(miceOnly, "the swarm is mice");
                Check(!btn.Available, "button on cooldown");
            }
            // Outcome 1: meteor
            {
                var cfg = Quiet(1, 1);
                var sim = new Simulation(cfg);
                Prop btn = FindProp(sim, PropType.MysteryButton);
                sim.DebugButtonOutcome = 1;
                sim.DebugTeleportHuman(0, btn.Pos + new Vec2(0f, -0.62f));
                sim.SetHumanInput(0, new InputCommand { Interact = true });
                sim.Step();
                sim.SetHumanInput(0, new InputCommand());
                Check(sim.MeteorTimer > 0f, "button outcome: meteor inbound");
            }
            // Outcome 2: catnip fog (+1 HP, catnip buff)
            {
                var cfg = Quiet(1, 1);
                var sim = new Simulation(cfg);
                Cat human = sim.FindHuman(0);
                Prop btn = FindProp(sim, PropType.MysteryButton);
                sim.DebugButtonOutcome = 2;
                human.Hp = 5f;
                sim.DebugTeleportHuman(0, btn.Pos + new Vec2(0f, -0.62f));
                sim.SetHumanInput(0, new InputCommand { Interact = true });
                sim.Step();
                sim.SetHumanInput(0, new InputCommand());
                Check(human.CatnipTimer > 0f, "button outcome: catnip fog buffs nearby cats");
                Near(human.Hp, 6f, 0.001f, "catnip fog heals 1");
            }
            // Outcome 3: yowl lure
            {
                var cfg = Quiet(1, 1);
                var sim = new Simulation(cfg);
                Cat ai = FirstAi(sim);
                Prop btn = FindProp(sim, PropType.MysteryButton);
                sim.DebugButtonOutcome = 3;
                ai.Pos = btn.Pos + new Vec2(3f, 0f);
                ai.AiIdleTimer = 0f;
                sim.DebugTeleportHuman(0, btn.Pos + new Vec2(0f, -0.62f));
                sim.SetHumanInput(0, new InputCommand { Interact = true });
                sim.Step();
                sim.SetHumanInput(0, new InputCommand());
                Check(ai.AiDistractTimer > 0f, "button outcome: yowl lure draws AI over");
            }
            // Outcome 4: boom
            {
                var cfg = Quiet(1, 1);
                var sim = new Simulation(cfg);
                Cat human = sim.FindHuman(0);
                Cat ai = FirstAi(sim);
                Prop btn = FindProp(sim, PropType.MysteryButton);
                sim.DebugButtonOutcome = 4;
                ai.Pos = btn.Pos + new Vec2(1.5f, 0f);
                ai.AiIdleTimer = 999f;
                ai.AttackCooldown = 999f;
                sim.DebugTeleportHuman(0, btn.Pos + new Vec2(0f, -0.62f));
                sim.SetHumanInput(0, new InputCommand { Interact = true });
                sim.Step();
                sim.SetHumanInput(0, new InputCommand());
                Near(ai.Hp, cfg.CatMaxHp - cfg.FirecrackerDamage, 0.001f, "button boom hurts nearby AI");
                Near(human.Hp, cfg.CatMaxHp - cfg.FirecrackerDamage, 0.001f, "button boom can hurt the presser too");
            }
        }

        private static void TestPrompts()
        {
            for (int i = 1; i <= 22; i++)
            {
                PropType t = (PropType)i;
                if (!Prop.IsInteractiveType(t)) continue;
                Prop p = new Prop { Type = t, On = true, Hp = 6, MaxHp = 6 };
                string act = PromptLogic.PromptAction(p);
                Check(!string.IsNullOrEmpty(act) && act != "互动", "prompt action for " + t + " = " + act);
                Check(PromptLogic.PromptHeight(t) > 0.5f, "prompt height for " + t);
            }
            Check(PromptLogic.PromptAction(new Prop { Type = PropType.MysteryButton }) == "有一个按钮，按下去会怎么样呢", "mystery button wording");
        }
    }
}

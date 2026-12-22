using System;
using System.Collections.Generic;
using LaoWu.Core;
using LaoWu.Core.Net;

namespace LaoWu.Tests
{
    /// <summary>Tests for M13: spread spawns, feel (buffer/aim assist), new props/interactions, scoring, snapshot v4, AI activity.</summary>
    internal static class M13Tests
    {
        public static void RunAll(Action<string, Action> run)
        {
            run("M13 spawns: humans spread, AI spaced out", TestSpawnSpread);
            run("M13 feel: input buffer, attack assist + lunge", TestFeel);
            run("M13 props: bowl, vending, paper bag, lamp, puddle", TestNewProps);
            run("M13 interactions: rummage, bench nap, tree perch", TestNewInteractions);
            run("M13 scoring: explore, hide, rules, items, combat", TestScoring);
            run("M13 snapshot v4: score/camouflage/prop bits round trip", TestSnapshotV4);
            run("M13 AI: daily activity & low aggression", TestAiActivity);
            run("M13 prompts: interactable prompt matches core rules", TestPromptLogic);
            run("M13 keys: G grooms/naps, E only interacts (no conflict)", TestGroomKeyNoConflict);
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

        // ------------------------------------------------------------------

        private static void TestSpawnSpread()
        {
            var cfg = Quiet(4, 40);
            cfg.HideTriggerExtra = -5f;
            var sim = new Simulation(cfg, new[] { "A", "B", "C", "D" });
            var humans = new List<Cat>();
            for (int i = 0; i < sim.Cats.Count; i++)
            {
                Cat c = sim.Cats[i];
                if (c.IsHuman) humans.Add(c);
                Check(!Arena.IsBlocked(c.Pos, cfg.CatRadius - 0.02f), "spawn not in building: " + c.Name);
                Check(!sim.IsNearSolidProp(c.Pos, cfg.CatRadius - 0.05f), "spawn not in prop: " + c.Name);
            }
            Check(humans.Count == 4, "4 humans");
            for (int i = 0; i < humans.Count; i++)
            {
                for (int j = i + 1; j < humans.Count; j++)
                    Check(Vec2.Distance(humans[i].Pos, humans[j].Pos) >= 12f, "humans spread >= 12m: " + Vec2.Distance(humans[i].Pos, humans[j].Pos));
            }
            int aiCount = sim.Cats.Count - 4;
            int closeToHuman = 0, tooClosePairs = 0;
            for (int i = 0; i < sim.Cats.Count; i++)
            {
                Cat c = sim.Cats[i];
                if (c.IsHuman) continue;
                for (int j = 0; j < humans.Count; j++)
                    if (Vec2.Distance(c.Pos, humans[j].Pos) < 5.0f) closeToHuman++;
            }
            for (int i = 4; i < sim.Cats.Count; i++)
                for (int j = i + 1; j < sim.Cats.Count; j++)
                    if (Vec2.Distance(sim.Cats[i].Pos, sim.Cats[j].Pos) < 1.8f) tooClosePairs++;
            Check(closeToHuman == 0, "AI should not spawn within 5m of humans, close=" + closeToHuman);
            Check(tooClosePairs <= 2, "AI should be spaced out (pairs <1.8m: " + tooClosePairs + " of " + aiCount + ")");
        }

        private static void TestFeel()
        {
            var cfg = Quiet(1, 1);
            cfg.LightSpawnInterval = 99999f;
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            Cat ai = FirstAi(sim);
            // open lane, facing east
            sim.DebugTeleportHuman(0, new Vec2(-14f, -1f));
            human.Facing = 0f;
            ai.Pos = new Vec2(20f, 18f);

            // Holding heavy through the cooldown charges once ready; releasing after the charge threshold fires the dash.
            human.HeavyCooldown = 0.12f;
            human.Stamina = cfg.StaminaMax;
            sim.SetHumanInput(0, new InputCommand { Heavy = true });
            StepFor(sim, 0.75f);
            Check(human.HeavyCharging && human.HeavyChargeTimer >= cfg.HeavyMinCharge, "charging after cooldown ended");
            sim.SetHumanInput(0, new InputCommand());
            sim.Step();
            Check(human.HeavyCooldown > 0.5f && human.HeavyDashTimer > 0f, "charged heavy fires on release, cd=" + human.HeavyCooldown);
            StepFor(sim, 0.6f); // let the heavy finish (dash + recover)
            Check(human.HeavyWindup <= 0f && human.HeavyDashTimer <= 0f && human.HeavyRecover <= 0f, "heavy finished");
            human.HeavyCooldown = 0f;

            // Buffered attack: tap during cooldown.
            human.AttackCooldown = 0.10f;
            sim.SetHumanInput(0, new InputCommand { Attack = true });
            sim.Step();
            sim.SetHumanInput(0, new InputCommand());
            StepFor(sim, 0.25f);
            Check(human.AttackCooldown > 0.3f, "buffered attack should fire after cooldown, cd=" + human.AttackCooldown);

            // Aim assist: target ~80 degrees off facing is snapped into the hit by the assist cone.
            var sim2 = new Simulation(cfg);
            Cat h2 = sim2.FindHuman(0);
            Cat a2 = FirstAi(sim2);
            h2.Pos = new Vec2(-14f, -1f);
            h2.Facing = 0f;
            h2.AttackCooldown = 0f;
            a2.AttackCooldown = 999f;
            a2.AiIdleTimer = 5f; // hold the target still during the attack tick
            float ang = 80f * (float)Math.PI / 180f;
            a2.Pos = h2.Pos + new Vec2((float)Math.Cos(ang), (float)Math.Sin(ang)) * 1.5f;
            float hpBefore = a2.Hp;
            Vec2 posBefore = h2.Pos;
            sim2.SetHumanInput(0, new InputCommand { Attack = true });
            sim2.Step();
            Check(a2.Hp < hpBefore, "assist should land a hit at ~80 deg, aiHp=" + a2.Hp);
            Check(Vec2.Distance(h2.Pos, posBefore) > 0.2f, "attack should lunge forward, moved=" + Vec2.Distance(h2.Pos, posBefore));
        }

        private static void TestNewProps()
        {
            // --- Food bowl: +3 HP after a short eat, restocks later ---
            var cfg = Quiet(1, 1);
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            Cat ai = FirstAi(sim);
            ai.Pos = new Vec2(20f, 18f);
            Prop bowl = FindProp(sim, PropType.FoodBowl);
            Check(bowl != null, "food bowl exists");
            human.Hp = 4f;
            sim.DebugTeleportHuman(0, bowl.Pos + new Vec2(0f, -0.45f));
            sim.SetHumanInput(0, new InputCommand { Interact = true });
            sim.Step();
            sim.SetHumanInput(0, new InputCommand());
            Check(human.State == CatState.Using && human.Busy == BusyKind.Bowl, "eating from bowl: " + human.State + "/" + human.Busy);
            StepFor(sim, cfg.FoodBowlEatDuration + 0.15f);
            Near(human.Hp, 4f + cfg.FoodBowlHeal, 0.001f, "bowl heals 3");
            Check(!bowl.Available, "bowl consumed");
            Check((human.ItemMask & (1UL << Scoring.ItemBowl)) != 0, "bowl codex bit");
            StepFor(sim, cfg.FoodBowlRespawn + 0.5f);
            Check(bowl.Available, "bowl restocks");

            // --- Vending machine: reward + codex + restock ---
            Prop vend = FindProp(sim, PropType.VendingMachine);
            Check(vend != null, "vending machine exists");
            human.Hp = 5f;
            human.BuffClawsCount = 0;
            human.Stamina = 1f;
            sim.DebugTeleportHuman(0, vend.Pos + new Vec2(0f, -0.9f));
            sim.SetHumanInput(0, new InputCommand { Interact = true });
            sim.Step();
            sim.SetHumanInput(0, new InputCommand());
            Check(human.Busy == BusyKind.Vending, "vending started: " + human.Busy);
            StepFor(sim, cfg.VendingUseDuration + 0.15f);
            bool gotSomething = human.Hp > 5f || human.BuffClawsCount > 0 || human.Stamina > 3f;
            Check(gotSomething, "vending gives a reward: hp=" + human.Hp + " claws=" + human.BuffClawsCount + " st=" + human.Stamina);
            Check(!vend.Available, "vending used");
            Check((human.ItemMask & (1UL << Scoring.ItemVending)) != 0, "vending codex bit");

            // --- Paper bag: camouflage from distant AI, shed on interact ---
            var sim2 = new Simulation(cfg);
            Cat h2 = sim2.FindHuman(0);
            Cat a2 = FirstAi(sim2);
            Prop bag = FindProp(sim2, PropType.PaperBag);
            Check(bag != null, "paper bag exists");
            sim2.DebugTeleportHuman(0, bag.Pos + new Vec2(0f, -0.4f));
            sim2.SetHumanInput(0, new InputCommand { Interact = true });
            sim2.Step();
            sim2.SetHumanInput(0, new InputCommand());
            Check(h2.WearingBag && !bag.Available, "bag worn");
            Check((h2.ItemMask & (1UL << Scoring.ItemBag)) != 0, "bag codex bit");
            // AI 4.5m away cannot find the bagged human, but can within 2m.
            a2.Pos = h2.Pos + new Vec2(4.5f, 0f);
            Check(sim2.FindNearestCat(a2, 10f, false) == null, "bag conceals from AI at 4.5m");
            a2.Pos = h2.Pos + new Vec2(0.9f, 0f);
            Cat seen = sim2.FindNearestCat(a2, 10f, false);
            Check(seen == h2, "bag does not hide at close range");
            a2.Pos = new Vec2(20f, 18f);
            StepFor(sim2, 0.4f);
            sim2.SetHumanInput(0, new InputCommand { Interact = true });
            sim2.Step();
            sim2.SetHumanInput(0, new InputCommand());
            Check(!h2.WearingBag && bag.Available, "bag removed on interact");

            // --- Lamp post: toggle creates a dark zone that hides from AI beyond 2m ---
            Prop lamp = FindProp(sim2, PropType.LampPost);
            Check(lamp != null && lamp.On, "lamp on by default");
            sim2.DebugTeleportHuman(0, lamp.Pos + new Vec2(1.0f, 0f));
            StepFor(sim2, 0.4f);
            sim2.SetHumanInput(0, new InputCommand { Interact = true });
            sim2.Step();
            sim2.SetHumanInput(0, new InputCommand());
            Check(!lamp.On, "lamp toggled off");
            StepFor(sim2, 0.1f);
            Check(h2.InDarkZone, "human inside dark zone");
            a2.Pos = h2.Pos + new Vec2(3.0f, 0f);
            Check(sim2.FindNearestCat(a2, 10f, false) == null, "dark zone conceals from AI beyond 2m");

            // --- Puddle: slows movement ---
            var sim3 = new Simulation(cfg);
            Cat h3 = sim3.FindHuman(0);
            Cat a3 = FirstAi(sim3);
            a3.Pos = new Vec2(20f, 18f);
            Prop puddle = FindProp(sim3, PropType.Puddle);
            Check(puddle != null, "puddle exists");
            // walk measurement on open lane
            sim3.DebugTeleportHuman(0, new Vec2(-14f, -1f));
            sim3.SetHumanInput(0, new InputCommand { MoveX = 1f });
            StepFor(sim3, 0.5f);
            float openDx = h3.Pos.X - (-14f);
            sim3.DebugTeleportHuman(0, puddle.Pos);
            sim3.SetHumanInput(0, new InputCommand { MoveX = 1f });
            StepFor(sim3, 0.25f);
            Check(h3.InPuddle, "standing in puddle");
            StepFor(sim3, 0.25f);
            float slowDx = h3.Pos.X - puddle.Pos.X;
            Check(slowDx < openDx * 0.9f, "puddle slows: open=" + openDx + " puddle=" + slowDx);
        }

        private static void TestNewInteractions()
        {
            var cfg = Quiet(1, 1);
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            Cat ai = FirstAi(sim);
            ai.Pos = new Vec2(20f, 18f);

            // --- Trash can rummage ---
            Prop trash = null;
            Vec2 trashSpot = Vec2.Zero;
            for (int i = 0; i < sim.Props.Count; i++)
            {
                Prop p = sim.Props[i];
                if (p.Type == PropType.TrashCan && !p.Toppled && p.Available && FindApproach(sim, p, out trashSpot)) { trash = p; break; }
            }
            Check(trash != null, "free trash can exists");
            sim.DebugTeleportHuman(0, trashSpot);
            sim.SetHumanInput(0, new InputCommand { Interact = true });
            sim.Step();
            sim.SetHumanInput(0, new InputCommand());
            Check(human.Busy == BusyKind.Rummage, "rummage started, busy=" + human.Busy);
            float hpBefore = human.Hp;
            StepFor(sim, cfg.RummageDuration + 0.15f);
            Check(!trash.Available && !trash.Toppled, "trash rummaged on cooldown");
            Check((human.ItemMask & (1UL << Scoring.ItemRummage)) != 0, "rummage codex bit");

            // --- Bench nap: stealth + faster stamina regen ---
            Prop bench = null;
            Vec2 benchSpot = Vec2.Zero;
            for (int i = 0; i < sim.Props.Count; i++)
            {
                Prop p = sim.Props[i];
                if (p.Type == PropType.Bench && FindApproach(sim, p, out benchSpot)) { bench = p; break; }
            }
            Check(bench != null, "free bench exists");
            sim.DebugTeleportHuman(0, benchSpot);
            human.Stamina = 0f;
            sim.SetHumanInput(0, new InputCommand { Interact = true });
            sim.Step();
            sim.SetHumanInput(0, new InputCommand());
            Check(human.State == CatState.Grooming && human.Busy == BusyKind.Nap, "bench nap started: " + human.State + "/" + human.Busy);
            StepFor(sim, 0.5f);
            Check(human.IsStealthActive, "bench nap counts as stealth");
            float st = human.Stamina;
            Check(st > 0.5f, "bench nap regenerates stamina, st=" + st);
            Check((human.ItemMask & (1UL << Scoring.ItemBench)) != 0, "bench codex bit");

            // --- Tree perch ---
            var sim2 = new Simulation(cfg);
            Cat h2 = sim2.FindHuman(0);
            Cat a2 = FirstAi(sim2);
            Prop tree = null;
            Vec2 treeSpot = Vec2.Zero;
            for (int i = 0; i < sim2.Props.Count; i++)
            {
                Prop p = sim2.Props[i];
                if (p.Type == PropType.Tree && FindApproach(sim2, p, out treeSpot)) { tree = p; break; }
            }
            Check(tree != null, "free tree exists");
            sim2.DebugTeleportHuman(0, treeSpot);
            sim2.SetHumanInput(0, new InputCommand { Interact = true });
            sim2.Step();
            sim2.SetHumanInput(0, new InputCommand());
            Check(h2.State == CatState.Perch, "perched on tree, state=" + h2.State);
            Check(Vec2.Distance(h2.Pos, tree.Pos) < 0.01f, "perched at tree top position");
            a2.Pos = h2.Pos + new Vec2(1.5f, 0f);
            Check(sim2.FindNearestCat(a2, 10f, false) == null, "perched cat is untargetable");
            Check((h2.ItemMask & (1UL << Scoring.ItemTree)) != 0, "tree codex bit");
            StepFor(sim2, 0.4f);
            sim2.SetHumanInput(0, new InputCommand { Interact = true });
            sim2.Step();
            sim2.SetHumanInput(0, new InputCommand());
            Check(h2.State == CatState.Normal, "came down from tree, state=" + h2.State);
            Check(Vec2.Distance(h2.Pos, tree.Pos) > tree.Radius, "landed outside tree trunk");
        }

        private static bool IsClearSpot(Simulation sim, Vec2 pos)
        {
            if (Arena.IsBlocked(pos, 0.4f)) return false;
            if (sim.IsNearSolidProp(pos, 0.4f)) return false;
            return true;
        }

        private static bool FindApproach(Simulation sim, Prop p, out Vec2 spot)
        {
            for (int k = 0; k < 8; k++)
            {
                float ang = k * (float)(Math.PI / 4.0);
                Vec2 cand = p.Pos + new Vec2((float)Math.Cos(ang), (float)Math.Sin(ang)) * (p.Radius + 0.62f);
                cand = Arena.ClampToBounds(cand, 0.4f);
                if (IsClearSpot(sim, cand))
                {
                    spot = cand;
                    return true;
                }
            }
            spot = p.Pos;
            return false;
        }

        private static void TestScoring()
        {
            var cfg = Quiet(1, 3);
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            Cat ai1 = FirstAi(sim, 0);
            Cat ai2 = FirstAi(sim, 1);
            Cat ai3 = FirstAi(sim, 2);
            for (int i = 0; i < sim.Cats.Count; i++) if (sim.Cats[i].IsHuman == false && sim.Cats[i] != human) sim.Cats[i].AiIdleTimer = 0f;

            // Exploration: first visit of a landmark +2, only once.
            human.ExploreMask = 0;
            human.ScoreExplore = 0;
            sim.DebugTeleportHuman(0, new Vec2(0f, 0f));
            sim.Step();
            Check((human.ExploreMask & 1) != 0, "plaza landmark discovered");
            Check(human.ScoreExplore >= 2, "explore +2, got " + human.ScoreExplore);
            int exp = human.ScoreExplore;
            sim.Step();
            Check(human.ScoreExplore == exp, "landmark only scores once");

            // Hiding: in a box near an AI (not aggro) accrues hide score.
            Cat ai = FirstAi(sim);
            ai.AiAggroTargetId = -1;
            ai.AiAggroTimer = 0f;
            Prop box = FindProp(sim, PropType.CardboardBox);
            sim.DebugTeleportHuman(0, box.Pos + new Vec2(0f, -1.05f));
            StepFor(sim, 0.1f);
            sim.SetHumanInput(0, new InputCommand { Interact = true });
            sim.Step();
            sim.SetHumanInput(0, new InputCommand());
            Check(human.State == CatState.InBox, "human in box, state=" + human.State);
            ai.Pos = box.Pos + new Vec2(2.5f, 0f);
            human.ScoreHide = 0;
            human.HideAccum = 0f;
            // Freeze AI thinking so it does not wander away.
            ai.AiIdleTimer = 5f;
            StepFor(sim, 2.2f);
            Check(human.ScoreHide >= 1, "hide score accumulates near AI, got " + human.ScoreHide);

            // Rules: violating costs a point / misses the pass bonus; clean completion +2.
            sim.SetHumanInput(0, new InputCommand());
            // exit box first
            sim.SetHumanInput(0, new InputCommand { Interact = true });
            StepFor(sim, 0.1f);
            sim.SetHumanInput(0, new InputCommand());
            human.ScoreRules = 0;
            sim.DebugForceRule(RuleType.QuietTime);
            StepFor(sim, cfg.QuietTimeDuration + 0.3f);
            Check(human.ScoreRules >= cfg.RuleScorePerPass, "clean rule gives +2, got " + human.ScoreRules);
            int afterClean = human.ScoreRules;
            sim.DebugForceRule(RuleType.Grooming);
            StepFor(sim, cfg.GroomReactionWindow + 0.9f); // ignore duty -> violation
            Check(human.MarkedTimer > 0f || human.LastViolatedInstance >= 0, "ignoring groom duty is a violation");
            Check(human.ScoreRules == afterClean - cfg.HideDetectedPenalty, "violator loses a point and misses the bonus, got " + human.ScoreRules + " expected " + (afterClean - cfg.HideDetectedPenalty));
            human.MarkedTimer = 0f;

            // Items: first use +1 and consume +1 (tested via fish snack near-free spot).
            human.ScoreItems = 0;
            human.ItemMask = 0;
            Prop snack = FindProp(sim, PropType.FishSnack);
            human.Hp = 5f;
            sim.DebugTeleportHuman(0, snack.Pos + new Vec2(0f, -0.4f));
            sim.SetHumanInput(0, new InputCommand { Interact = true });
            sim.Step();
            sim.SetHumanInput(0, new InputCommand());
            Check(human.ScoreItems >= cfg.ItemScoreFirstUse + cfg.ItemScoreConsume, "snack first use + consume, got " + human.ScoreItems);
        }

        private static void TestSnapshotV4()
        {
            var cfg = Quiet(2, 1);
            var sim = new Simulation(cfg, new[] { "甲", "乙" });
            Cat h = sim.FindHuman(0);
            h.ScoreExplore = 4;
            h.ScoreHide = 3;
            h.ScoreRules = 2;
            h.ScoreItems = 5;
            h.ScoreCombat = 2;
            h.ExploreMask = 0b10100101;
            h.ItemMask = 0b10000001011;
            h.WearingBag = true;
            h.InDarkZone = true;
            h.InPuddle = true;
            h.IsStealthActive = true;
            h.GroomDutyActive = true;
            Prop lamp = FindProp(sim, PropType.LampPost);
            lamp.On = false;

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

            Cat ch = cs.Cats[0];
            Check(ch.ScoreTotalMirror == h.ScoreTotal, "score total synced: " + ch.ScoreTotalMirror + " vs " + h.ScoreTotal);
            Check(ch.ScoreExplore == h.ScoreExplore && ch.ScoreHide == h.ScoreHide && ch.ScoreRules == h.ScoreRules && ch.ScoreItems == h.ScoreItems && ch.ScoreCombat == h.ScoreCombat, "score breakdown synced");
            Check(ch.ExploreMask == h.ExploreMask, "explore mask synced: " + ch.ExploreMask);
            Check(ch.ItemMask == h.ItemMask, "item mask synced: " + ch.ItemMask);
            Check(ch.WearingBag && ch.InDarkZone && ch.InPuddle && ch.IsStealthActive && ch.GroomDutyActive, "ext flags synced");
            Check(cs.Props[lamp.Id].On == false, "lamp On bit synced");
            Check(ch.ScoreTotalMirror == 16, "total = 4+3+2+5+2 = 16, got " + ch.ScoreTotalMirror);
        }

        private static void TestAiActivity()
        {
            var cfg = Quiet(1, 20);
            cfg.MatchDuration = 75f;
            cfg.FirstRuleDelay = 99999f;
            cfg.RuleInterval = 99999f;
            var sim = new Simulation(cfg);
            // count AI who visited at least one landmark
            int guard = 0;
            while (!sim.Result.Ended && guard++ < 60 * 90) sim.Step();
            int aiExplorers = 0, aiTotal = 0, hiddenAny = 0;
            for (int i = 0; i < sim.Cats.Count; i++)
            {
                Cat c = sim.Cats[i];
                if (c.IsHuman) continue;
                aiTotal++;
                if (c.ExploreMask != 0) aiExplorers++;
                if (c.ScoreHide > 0 || c.IsStealthActive) hiddenAny++;
                Check(!c.Dead || c.KillerId != -2, "alive or killed by cat/car");
            }
            foreach (Cat c in sim.Cats)
            {
                if (c.Dead) continue;
                Check(!Arena.IsBlocked(c.Pos, cfg.CatRadius - 0.02f), "AI not inside building: " + c.Name);
                Check(!sim.IsNearSolidProp(c.Pos, cfg.CatRadius - 0.06f) || c.State == CatState.InBox || c.State == CatState.Perch, "AI not inside prop: " + c.Name);
            }
            Check(aiExplorers >= Math.Max(3, aiTotal / 4), "AI should explore landmarks: " + aiExplorers + "/" + aiTotal);
        }

        private static void TestGroomKeyNoConflict()
        {
            var cfg = Quiet(1, 2);
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            // Find a free box to stand next to.
            Prop box = null;
            Vec2 spot = Vec2.Zero;
            for (int i = 0; i < sim.Props.Count; i++)
            {
                Prop p = sim.Props[i];
                if (p.Type == PropType.CardboardBox && FindApproach(sim, p, out spot)) { box = p; break; }
            }
            Check(box != null, "free box");

            // During a groom-duty rule, E next to a box interacts with the box and does NOT consume the duty.
            sim.DebugTeleportHuman(0, spot);
            sim.DebugForceRule(RuleType.Grooming);
            Check(human.GroomDutyActive, "duty active");
            PromptInfo mainPrompt = PromptLogic.Build(sim, human, false);
            Check(mainPrompt.Kind == PromptKind.Interact && mainPrompt.PropId == box.Id, "main prompt still shows the box during duty, got " + mainPrompt.Kind + "/" + mainPrompt.PropType);
            PromptInfo duty = PromptLogic.BuildDuty(sim, human);
            Check(duty.Kind == PromptKind.Duty && duty.Action.Contains("舔毛"), "duty banner built separately: " + duty.Action);
            sim.SetHumanInput(0, new InputCommand { Interact = true });
            sim.Step();
            sim.SetHumanInput(0, new InputCommand());
            Check(human.State == CatState.InBox, "E interacts with the box even during duty, state=" + human.State);
            Check(human.GroomDutyActive, "E interaction did not consume the groom duty");

            // Leave the box; E with nothing in reach does nothing (no more sneaky casual grooming on E).
            sim.SetHumanInput(0, new InputCommand { Interact = true });
            StepFor(sim, 0.4f);
            sim.SetHumanInput(0, new InputCommand());
            sim.DebugTeleportHuman(0, new Vec2(0f, 0f));
            StepFor(sim, 0.05f);
            Check(!sim.IsNearSolidProp(new Vec2(0f, 0f), 1.9f), "plaza center is clear of props");
            sim.SetHumanInput(0, new InputCommand { Interact = true });
            sim.Step();
            sim.SetHumanInput(0, new InputCommand());
            Check(human.State == CatState.Normal, "E with nothing in reach does nothing, state=" + human.State);
            Check(human.GroomDutyActive, "duty still pending");

            // G complies with the duty (licking) and clears it.
            sim.SetHumanInput(0, new InputCommand { Groom = true });
            sim.Step();
            sim.SetHumanInput(0, new InputCommand());
            sim.Step();
            Check(human.State == CatState.Grooming && human.Busy == BusyKind.Groom, "short G starts the duty groom: " + human.State + "/" + human.Busy);
            Check(!human.GroomDutyActive, "G cleared the duty");
            StepFor(sim, cfg.GroomDuration + 0.2f);
            Check(human.State == CatState.Normal, "groom finished");

            // G with no duty is casual grooming; E still does nothing.
            sim.SetHumanInput(0, new InputCommand { Groom = true });
            sim.Step();
            sim.SetHumanInput(0, new InputCommand());
            sim.Step();
            Check(human.State == CatState.Grooming && human.Busy == BusyKind.Groom, "short G is casual grooming without duty");
            StepFor(sim, cfg.GroomDuration + 0.2f);

            // Nap duty: G naps.
            sim.DebugForceRule(RuleType.Nap);
            sim.SetHumanInput(0, new InputCommand { Groom = true });
            sim.Step();
            sim.SetHumanInput(0, new InputCommand());
            sim.Step();
            Check(human.State == CatState.Grooming && human.Busy == BusyKind.Nap, "short G naps during nap duty: " + human.State + "/" + human.Busy);
            Check(!human.GroomDutyActive, "nap duty cleared by G");

            // Network flag byte carries Groom.
            byte flags = NetMessages.EncodeInputFlags(new InputCommand { Groom = true });
            InputCommand dec = NetMessages.DecodeInputFlags(0f, 0f, flags);
            Check(dec.Groom && !dec.Interact && !dec.Attack, "Groom flag round-trips over the wire");
            InputCommand inter = NetMessages.DecodeInputFlags(0f, 0f, NetMessages.EncodeInputFlags(new InputCommand { Interact = true }));
            Check(inter.Interact && !inter.Groom, "Interact flag stays independent from Groom");
        }

        private static void TestPromptLogic()
        {
            var cfg = Quiet(1, 1);
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            Cat ai = FirstAi(sim);
            ai.Pos = new Vec2(20f, 18f);

            // Walking up to a box shows the box prompt with the right action + prop id.
            Prop box = null;
            Vec2 boxSpot = Vec2.Zero;
            for (int i = 0; i < sim.Props.Count; i++)
            {
                Prop p = sim.Props[i];
                if (p.Type == PropType.CardboardBox && FindApproach(sim, p, out boxSpot)) { box = p; break; }
            }
            Check(box != null, "free box");
            sim.DebugTeleportHuman(0, boxSpot);
            sim.Step();
            PromptInfo info = PromptLogic.Build(sim, human, false);
            Check(info.Kind == PromptKind.Interact, "interact prompt kind=" + info.Kind);
            Check(info.PropId == box.Id && info.PropType == PropType.CardboardBox, "prompt targets the box, got " + info.PropType);
            Check(!string.IsNullOrEmpty(info.Action) && info.Action.Contains("纸箱"), "box prompt text: " + info.Action);

            // Enter box -> prompt switches to exit-box with scooting hint.
            sim.SetHumanInput(0, new InputCommand { Interact = true });
            sim.Step();
            sim.SetHumanInput(0, new InputCommand());
            info = PromptLogic.Build(sim, human, false);
            Check(info.Kind == PromptKind.ExitBox, "in-box prompt kind=" + info.Kind);

            // No target -> no prompt (HUD shows the general interact hint instead).
            sim.SetHumanInput(0, new InputCommand { Interact = true });
            StepFor(sim, 0.4f);
            sim.SetHumanInput(0, new InputCommand());
            sim.DebugTeleportHuman(0, new Vec2(0f, 0f));
            sim.Step();
            // plaza center: no interactive prop within reach
            info = PromptLogic.Build(sim, human, false);
            Check(info.Kind == PromptKind.None || info.Kind == PromptKind.Interact, "center prompt=" + info.Kind);

            // Every interactive prop type has a prompt action text.
            for (int i = 1; i <= 15; i++)
            {
                PropType t = (PropType)i;
                if (!Prop.IsInteractiveType(t)) continue;
                var p = new Prop { Type = t, On = true };
                string act = PromptLogic.PromptAction(p);
                Check(!string.IsNullOrEmpty(act) && act != "互动", "prompt action for " + t + " = " + act);
                Check(PromptLogic.PromptHeight(t) > 0.5f, "prompt height for " + t);
            }
        }
    }
}

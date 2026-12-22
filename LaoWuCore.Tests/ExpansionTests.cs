using System;
using System.Collections.Generic;
using System.Diagnostics;
using LaoWu.Core;

namespace LaoWu.Tests
{
    /// <summary>Tests for the 3D-era content expansion: props, critters, 10-rule system, AI compliance.</summary>
    internal static class ExpansionTests
    {
        public static void RunAll(Action<string, Action> run)
        {
            run("Props: layout & solid collision", TestPropsLayout);
            run("Box: enter, hidden immunity, exit", TestBoxHide);
            run("Box: attacks break it and nearby box respawns", TestBoxBreak);
            run("FishStall: eat heals and restocks", TestFishStall);
            run("ScratchPost: sharp claws buff", TestScratchPost);
            run("TrashCan: topple noise & critter", TestTrashCan);
            run("Critter: chase reflex & catch heal", TestCritterChase);
            run("Rule: nap duty comply / violate", TestNapRule);
            run("Rule: taboo cat violation & AI avoidance", TestTabooRule);
            run("Rule: reverse walk is voluntary (no forced inversion, forward = violation)", TestReverseRule);
            run("Rule: social distance violation", TestSocialRule);
            run("Rule: away from pond", TestPondRule);
            run("Rule: no vandalism", TestNoVandalismRule);
            run("Rules: all categories cycle, AI never violates", TestRuleSoak);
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

        private static int CountViolations(Simulation sim, int catId)
        {
            int n = 0;
            for (int i = 0; i < sim.Events.Count; i++)
                if (sim.Events[i].Kind == SimEventKind.Violation && sim.Events[i].CatId == catId) n++;
            return n;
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

        // ------------------------------------------------------------------ props & critters

        private static void TestPropsLayout()
        {
            var sim = new Simulation(Quiet(1, 0));
            Check(sim.Props.Count == MapProps.Spawns.Length, "prop count");
            Check(FindProp(sim, PropType.Pond) != null, "pond exists");
            Check(FindProp(sim, PropType.FishStall) != null, "stall exists");
            Check(FindProp(sim, PropType.CardboardBox) != null, "box exists");

            Prop pond = FindProp(sim, PropType.Pond);
            Vec2 pushed = sim.ResolveStaticCollision(pond.Pos, 0.35f);
            float d = Vec2.Distance(pushed, pond.Pos);
            Check(d >= pond.Radius + 0.35f - 0.02f, "pond must push a cat out, dist=" + d);
            Check(!Arena.IsBlocked(pushed, 0.3f), "pushed pos still valid");

            // every prop is inside arena bounds and not inside a building
            for (int i = 0; i < sim.Props.Count; i++)
            {
                Prop p = sim.Props[i];
                Check(Arena.InBounds(p.Pos, 0.2f), "prop inside arena: " + p.Type + " " + p.Pos);
                Check(!Arena.IsBlocked(p.Pos, 0.2f), "prop not in building: " + p.Type + " " + p.Pos);
            }
        }

        private static void TestBoxHide()
        {
            var cfg = Quiet(1, 1);
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            Cat ai = null;
            for (int i = 0; i < sim.Cats.Count; i++) if (!sim.Cats[i].IsHuman) ai = sim.Cats[i];
            Prop box = FindProp(sim, PropType.CardboardBox);
            Check(box != null, "box exists");

            // put human right below the box, facing it (box is north of human)
            Vec2 near = box.Pos + new Vec2(0f, -(box.Radius + 0.75f));
            sim.DebugTeleportHuman(0, near);
            sim.SetHumanInput(0, new InputCommand { Interact = true });
            StepFor(sim, 0.05f);
            Check(human.State == CatState.InBox, "human should be in box, state=" + human.State);
            Check(human.UnderBoxId == box.Id && box.OccupantId == human.Id, "occupant link");
            Check(human.IsHidden, "box hides cat");
            Check(sim.FindNearestCat(ai, 20f, false) == null || sim.FindNearestCat(ai, 20f, false).Id != human.Id, "hidden cat not targetable");

            // box scooting: pushing a direction slowly moves the box with the cat inside, still hidden
            Vec2 before = human.Pos;
            sim.SetHumanInput(0, new InputCommand { MoveX = 1f });
            StepFor(sim, 0.4f);
            Check(human.State == CatState.InBox && human.IsHidden, "still hidden while scooting");
            Check(human.Pos.X > before.X + 0.15f && human.Pos.X < before.X + 0.45f, "box scoots slowly: moved " + (human.Pos.X - before.X));
            Near(human.Pos.X, box.Pos.X, 0.001f, "cat rides inside the box");
            Near(human.Pos.Y, box.Pos.Y, 0.001f, "cat rides inside the box (y)");

            // exit via interact
            sim.SetHumanInput(0, new InputCommand { Interact = true });
            StepFor(sim, 0.05f);
            Check(human.State == CatState.Normal, "exit box state=" + human.State);
            Check(human.UnderBoxId == -1 && box.OccupantId == -1, "box cleared");
            Check(Vec2.Distance(human.Pos, box.Pos) > box.Radius, "ejected outside box");
        }

        private static void TestBoxBreak()
        {
            var cfg = Quiet(1, 1);
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            Prop box = FindProp(sim, PropType.CardboardBox);
            // stand below the box; face north by moving up briefly (but box blocks); use MoveY=1 input to set facing before touching
            Vec2 near = box.Pos + new Vec2(0f, -(box.Radius + 1.1f));
            sim.DebugTeleportHuman(0, near);
            sim.SetHumanInput(0, new InputCommand { MoveY = 1f });
            StepFor(sim, 0.1f); // walking into the box sets facing north and stops
            int guard = 0;
            while (!box.Broken && guard++ < 12)
            {
                sim.SetHumanInput(0, new InputCommand { Attack = true });
                StepFor(sim, 0.7f);
                // keep standing in place facing the box
                sim.SetHumanInput(0, new InputCommand { MoveY = 0.05f });
            }
            Check(box.Broken, "box should break after repeated claw hits");
            // wait for respawn
            sim.SetHumanInput(0, new InputCommand());
            sim.DebugTeleportHuman(0, box.Pos + new Vec2(0f, -(box.Radius + 2.5f)));
            StepFor(sim, cfg.BoxRespawn + 1f);
            Check(!box.Broken && box.Hp > 0f, "box should respawn after timer");
        }

        private static void TestFishStall()
        {
            var cfg = Quiet(1, 1);
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            for (int i = 0; i < sim.Cats.Count; i++)
            {
                if (sim.Cats[i].Kind != CatKind.Ai) continue;
                sim.Cats[i].Pos = new Vec2(-40f, -20f);
                sim.Cats[i].AiIdleTimer = 999f;
            }
            Prop stall = FindProp(sim, PropType.FishStall);
            human.Hp = 3f;
            Vec2 near = stall.Pos + new Vec2(0f, -(stall.Radius + 0.5f));
            sim.DebugTeleportHuman(0, near);
            sim.SetHumanInput(0, new InputCommand { Interact = true });
            sim.Step();
            Check(human.State == CatState.Using && human.Busy == BusyKind.Eat, "should be eating, state=" + human.State + "/" + human.Busy);
            Check(!stall.Available, "fish consumed from stall");
            sim.SetHumanInput(0, new InputCommand());
            StepFor(sim, cfg.EatDuration + 0.15f);
            Near(human.Hp, 3f + cfg.EatHeal, 0.01f, "eat heals");
            Check(human.State == CatState.Normal, "eating finished");
            Check(!stall.Available, "stall still empty before restock");
            StepFor(sim, cfg.FishRestock + 0.6f);
            Check(stall.Available, "stall restocks after timer");
        }

        private static void TestScratchPost()
        {
            var cfg = Quiet(1, 1);
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            Cat ai = null;
            for (int i = 0; i < sim.Cats.Count; i++) if (!sim.Cats[i].IsHuman) ai = sim.Cats[i];
            Prop post = FindProp(sim, PropType.ScratchPost);
            Vec2 near = post.Pos + new Vec2(0f, -(post.Radius + 0.55f));
            sim.DebugTeleportHuman(0, near);
            sim.SetHumanInput(0, new InputCommand { Interact = true });
            sim.Step();
            Check(human.State == CatState.Using && human.Busy == BusyKind.Sharpen, "should be sharpening, state=" + human.State + "/" + human.Busy);
            sim.SetHumanInput(0, new InputCommand());
            StepFor(sim, cfg.SharpenDuration + 0.1f);
            Check(human.BuffClawsCount == cfg.SharpAttacks, "claws buff=" + human.BuffClawsCount);

            // move to open ground and hit an AI standing in front (human facing +Y)
            sim.DebugTeleportHuman(0, new Vec2(0f, -2.8f));
            human.Facing = (float)(Math.PI * 0.5);
            ai.Pos = human.Pos + new Vec2(0f, 0.8f);
            sim.SetHumanInput(0, new InputCommand { Attack = true });
            sim.Step();
            float expected = cfg.CatMaxHp - cfg.AttackDamage * cfg.SharpDamageMult;
            Near(ai.Hp, expected, 0.01f, "sharpened hit damage");
            Check(human.BuffClawsCount == cfg.SharpAttacks - 1, "buff consumed one stack");
        }

        private static void TestTrashCan()
        {
            var cfg = Quiet(1, 1);
            cfg.CritterTrashSpawnChance = 1f;
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            Cat ai = null;
            for (int i = 0; i < sim.Cats.Count; i++) if (!sim.Cats[i].IsHuman) ai = sim.Cats[i];
            Prop trash = FindProp(sim, PropType.TrashCan);
            // AI standing within noise radius, in normal state
            ai.Pos = trash.Pos + new Vec2(0f, 1.6f);
            ai.PuffCooldown = 0f;
            sim.DebugTeleportHuman(0, trash.Pos + new Vec2(0f, -(trash.Radius + 1.0f)));
            sim.SetHumanInput(0, new InputCommand { MoveY = 0.05f });
            sim.Step(); // face north / approach slightly
            sim.SetHumanInput(0, new InputCommand { Attack = true });
            sim.Step();
            Check(trash.Toppled, "trash should topple from one hit");
            Check(ai.PuffCooldown > 0f || (ai.State == CatState.Reflex && ai.Reflex == ReflexType.PuffUp), "nearby cat startled by noise");
            int activeCritters = 0;
            for (int i = 0; i < sim.Critters.Count; i++) if (sim.Critters[i].Active) activeCritters++;
            Check(activeCritters >= 1, "trash should spawn a critter when chance=1");
            bool foundEvent = false;
            for (int i = 0; i < sim.Events.Count; i++) if (sim.Events[i].Kind == SimEventKind.Info && sim.Events[i].Text.Contains("垃圾桶")) foundEvent = true;
            Check(foundEvent, "trash event emitted");
        }

        private static void TestCritterChase()
        {
            var cfg = Quiet(1, 1);
            cfg.CritterSpeed = 1.5f;
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            human.Hp = 5f;
            sim.DebugTriggerReflexForHuman(0, ReflexType.ChaseCritter);
            Check(human.State == CatState.Reflex && human.Reflex == ReflexType.ChaseCritter, "chase reflex started: " + human.State + "/" + human.Reflex);
            Critter cr = null;
            for (int i = 0; i < sim.Critters.Count; i++) if (sim.Critters[i].Active) cr = sim.Critters[i];
            Check(cr != null, "critter spawned");
            // joystick opposite direction is ignored while locked
            sim.SetHumanInput(0, new InputCommand { MoveX = -1f });
            int guard = 0;
            while (human.State == CatState.Reflex && guard++ < 30 * 4) sim.Step();
            Check(human.State == CatState.Normal, "reflex ends (chase or timeout)");
            Check(human.Hp > 5f, "catching prey heals; hp=" + human.Hp);
            Near(human.Hp, 5f + cfg.CritterCatchHeal, 0.01f, "catch heal amount");
            Check(human.CritterCooldown > 0f, "critter cooldown armed");
        }

        // ------------------------------------------------------------------ new rules

        private static void TestNapRule()
        {
            var cfg = Quiet(1, 12);
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            sim.DebugForceRule(RuleType.Nap);
            StepFor(sim, cfg.GroomReactionWindow + 0.25f);
            Check(CountViolations(sim, human.Id) == 1, "idle human violates nap rule");
            bool ruleTag = false;
            for (int i = 0; i < sim.Events.Count; i++)
                if (sim.Events[i].Kind == SimEventKind.Violation) ruleTag = sim.Events[i].Rule == RuleType.Nap;
            Check(ruleTag, "violation tagged Nap");
            for (int i = 0; i < sim.Cats.Count; i++)
            {
                Cat c = sim.Cats[i];
                if (c.IsHuman || c.Dead) continue;
                Check(!c.GroomDutyActive, "AI obeyed nap duty: " + c.Name + " state=" + c.State + " busy=" + c.Busy + " hidden=" + c.IsHidden + " gaze=" + c.GazeTimer + " reflex=" + c.Reflex + " timer=" + c.GroomDutyTimer + " delay=" + c.AiGroomDelay + " input=" + c.Input.Groom + " gazeTarget=" + c.GazeTargetId + " pos=" + c.Pos);
            }

            // obeying human
            var sim2 = new Simulation(Quiet(1, 3));
            Cat h2 = sim2.FindHuman(0);
            sim2.DebugForceRule(RuleType.Nap);
            sim2.SetHumanInput(0, new InputCommand { Groom = true });
            sim2.Step();
            sim2.SetHumanInput(0, new InputCommand());
            sim2.Step();
            Check(h2.State == CatState.Grooming && h2.Busy == BusyKind.Nap, "human naps: " + h2.State + "/" + h2.Busy);
            StepFor(sim2, 4.3f);
            Check(CountViolations(sim2, h2.Id) == 0, "no violation when napping");
        }

        private static void TestTabooRule()
        {
            var cfg = Quiet(1, 8);
            Simulation sim = null;
            Cat human = null;
            // force rule a few times until an AI cat is the taboo cat
            for (int attempt = 0; attempt < 12; attempt++)
            {
                cfg.Seed = 555000 + attempt;
                sim = new Simulation(cfg);
                human = sim.FindHuman(0);
                sim.DebugForceRule(RuleType.TabooCat);
                if (sim.RuleTabooCatId != human.Id && sim.RuleTabooCatId >= 0) break;
            }
            Check(sim.RuleTabooCatId >= 0 && sim.RuleTabooCatId != human.Id, "taboo cat should be an AI");
            Cat taboo = sim.GetCat(sim.RuleTabooCatId);
            taboo.AiIdleTimer = 10f; // keep the taboo cat still so the witness's escape is measured cleanly
            taboo.AiActivityTargetLandmark = -1;

            // an AI standing next to the taboo cat should back away
            Cat witness = null;
            for (int i = 0; i < sim.Cats.Count; i++) if (!sim.Cats[i].IsHuman && sim.Cats[i] != taboo) { witness = sim.Cats[i]; break; }
            Check(witness != null, "witness AI exists");
            Vec2[] offs = { new Vec2(1.5f, 0f), new Vec2(-1.5f, 0f), new Vec2(0f, 1.5f), new Vec2(0f, -1.5f), new Vec2(1.0f, 1.0f), new Vec2(-1.0f, -1.0f) };
            bool placed = false;
            for (int k = 0; k < offs.Length; k++)
            {
                Vec2 cand = sim.ResolveStaticCollision(taboo.Pos + offs[k], cfg.CatRadius);
                float dc = Vec2.Distance(cand, taboo.Pos);
                if (dc > 0.8f && dc < 2.0f && !sim.IsNearSolidProp(cand, cfg.CatRadius + 0.3f)) { witness.Pos = cand; placed = true; break; }
            }
            Check(placed, "found a valid spot next to taboo cat");
            float d0 = Vec2.Distance(witness.Pos, taboo.Pos);
            StepFor(sim, 0.8f);
            float d1 = Vec2.Distance(witness.Pos, taboo.Pos);
            Check(d1 > d0 + 0.8f, "AI should move away from taboo cat: d0=" + d0 + " d1=" + d1 + " pos=" + witness.Pos + " taboo=" + taboo.Pos + " wState=" + witness.State + " wReflex=" + witness.Reflex + " wInput=" + witness.Input.MoveX + "," + witness.Input.MoveY + " wGaze=" + witness.GazeTimer + " rule=" + sim.ActiveRule + " tabooId=" + sim.RuleTabooCatId + " wId=" + witness.Id + " wPers=" + witness.Personality + " wHidden=" + witness.IsHidden + " wDuty=" + witness.GroomDutyActive + " wCooldown=" + witness.HideCooldown);

            // human approaching taboo cat violates
            Vec2 near = taboo.Pos + new Vec2(1.0f, 0f);
            sim.DebugTeleportHuman(0, near);
            // may have been resolved away from props; ensure still within 2.8
            sim.Step();
            Check(CountViolations(sim, human.Id) >= 1, "human near taboo cat violates");
            bool ruleTag = false;
            for (int i = 0; i < sim.Events.Count; i++)
                if (sim.Events[i].Kind == SimEventKind.Violation) ruleTag = sim.Events[i].Rule == RuleType.TabooCat;
            Check(ruleTag, "violation tagged TabooCat");
        }

        private static void TestReverseRule()
        {
            // Voluntary "walk backwards": controls are NOT inverted; walking toward the cat's facing is a violation,
            // backing away is compliant and keeps the facing unchanged.
            var cfg = Quiet(1, 1);
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            sim.DebugTeleportHuman(0, new Vec2(-14f, -1f));
            human.Facing = 0f; // facing east
            Vec2 start = human.Pos;
            sim.DebugForceRule(RuleType.ReverseWalk);
            sim.SetHumanInput(0, new InputCommand { MoveX = 1f }); // pushing forward (toward facing)
            StepFor(sim, 0.5f);
            Check(human.Pos.X > start.X + 0.8f, "controls are not force-inverted: x=" + human.Pos.X);
            Check(CountViolations(sim, human.Id) == 1, "walking forward violates reverse walk, violations=" + CountViolations(sim, human.Id));

            var sim2 = new Simulation(cfg);
            Cat h2 = sim2.FindHuman(0);
            sim2.DebugTeleportHuman(0, new Vec2(-14f, -1f));
            h2.Facing = 0f; // east
            Vec2 start2 = h2.Pos;
            sim2.DebugForceRule(RuleType.ReverseWalk);
            sim2.SetHumanInput(0, new InputCommand { MoveX = -1f }); // backing west, away from facing
            StepFor(sim2, 0.5f);
            Check(h2.Pos.X < start2.X - 0.8f, "backing away moves the cat, x=" + h2.Pos.X);
            Near(h2.Facing, 0f, 0.01f, "facing stays while backing away");
            Check(CountViolations(sim2, h2.Id) == 0, "backing away is compliant");
            // Rule over: facing follows movement again.
            StepFor(sim2, cfg.ReverseWalkDuration + 0.3f);
            sim2.SetHumanInput(0, new InputCommand { MoveX = 1f });
            StepFor(sim2, 0.3f);
            Near(h2.Facing, 0f, 0.2f, "facing updates again after the rule");
        }

        private static void TestSocialRule()
        {
            var cfg = Quiet(1, 1);
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            Cat ai = null;
            for (int i = 0; i < sim.Cats.Count; i++) if (!sim.Cats[i].IsHuman) ai = sim.Cats[i];
            sim.DebugForceRule(RuleType.SocialDistance);
            // keep the AI glued next to the human (AI itself tries to flee each tick)
            for (int i = 0; i < 20 && CountViolations(sim, human.Id) == 0; i++)
            {
                ai.Pos = human.Pos + new Vec2(0.55f, 0f);
                sim.Step();
            }
            Check(CountViolations(sim, human.Id) >= 1, "human too close to another cat should violate after grace");
            bool ruleTag = false;
            for (int i = 0; i < sim.Events.Count; i++)
                if (sim.Events[i].Kind == SimEventKind.Violation) ruleTag = sim.Events[i].Rule == RuleType.SocialDistance;
            Check(ruleTag, "violation tagged SocialDistance");
        }

        private static void TestPondRule()
        {
            var cfg = Quiet(1, 1);
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            Prop pond = FindProp(sim, PropType.Pond);
            sim.DebugForceRule(RuleType.AwayFromPond);
            Check(sim.ActiveRule == RuleType.AwayFromPond, "pond rule active");
            Near(sim.RuleZoneRadius, pond.Radius + cfg.PondZoneExtra, 0.01f, "zone radius includes pond");
            Near(sim.RuleZoneCenter.X, pond.Pos.X, 0.01f, "zone center = pond");
            // place human inside the forbidden ring (outside the water itself)
            sim.DebugTeleportHuman(0, pond.Pos + new Vec2(pond.Radius + 1.2f, 0f));
            sim.Step();
            Check(CountViolations(sim, human.Id) >= 1, "human inside pond ring violates");
            bool ruleTag = false;
            for (int i = 0; i < sim.Events.Count; i++)
                if (sim.Events[i].Kind == SimEventKind.Violation) ruleTag = sim.Events[i].Rule == RuleType.AwayFromPond;
            Check(ruleTag, "violation tagged AwayFromPond");
        }

        private static void TestNoVandalismRule()
        {
            var cfg = Quiet(1, 1);
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            Prop trash = FindProp(sim, PropType.TrashCan);
            sim.DebugForceRule(RuleType.NoVandalism);
            sim.DebugTeleportHuman(0, trash.Pos + new Vec2(0f, -(trash.Radius + 1.0f)));
            sim.SetHumanInput(0, new InputCommand { MoveY = 0.05f });
            sim.Step();
            sim.SetHumanInput(0, new InputCommand { Attack = true });
            sim.Step();
            Check(!trash.Toppled, "no damage to trash during NoVandalism, toppled=" + trash.Toppled);
            Check(CountViolations(sim, human.Id) >= 1, "vandalism attempt should violate");
            bool ruleTag = false;
            for (int i = 0; i < sim.Events.Count; i++)
                if (sim.Events[i].Kind == SimEventKind.Violation) ruleTag = sim.Events[i].Rule == RuleType.NoVandalism;
            Check(ruleTag, "violation tagged NoVandalism");
        }

        private static void TestRuleSoak()
        {
            var cfg = new MatchConfig
            {
                RandomProps = false, MapEventMode = -1,
                HumanPlayers = 1,
                AiCount = 24,
                AutoAiCount = false,
                PracticeMode = true,
                MatchDuration = 300f,
                FirstRuleDelay = 1.0f,
                RuleInterval = 2.5f,
                Seed = 31337
            };
            var sim = new Simulation(cfg);
            sim.DebugInvincibleHumans = true;
            var seenCats = new HashSet<int>();
            var seenRules = new HashSet<RuleType>();
            int ticks = 0;
            while (!sim.Result.Ended && ticks++ < 30 * 305)
            {
                sim.Step();
                if (ticks % 30 == 0)
                {
                    for (int i = 0; i < sim.Cats.Count; i++)
                    {
                        Cat c = sim.Cats[i];
                        if (!c.IsHidden && c.State != CatState.Perch && !Arena.InBounds(c.Pos, cfg.CatRadius - 0.02f))
                            throw new Exception("out of bounds: " + c.Name + " at " + c.Pos);
                        if (!c.IsHidden && c.State != CatState.Perch && Arena.IsBlocked(c.Pos, cfg.CatRadius - 0.02f))
                            throw new Exception("inside building: " + c.Name + " at " + c.Pos);
                        if (!c.IsHidden && c.State != CatState.Perch && sim.IsNearSolidProp(c.Pos, cfg.CatRadius - 0.06f))
                            throw new Exception("inside prop: " + c.Name + " at " + c.Pos);
                    }
                }
            }
            for (int i = 0; i < sim.Events.Count; i++)
            {
                GameEvent e = sim.Events[i];
                if (e.Kind == SimEventKind.RuleStart)
                {
                    seenRules.Add(e.Rule);
                    seenCats.Add((int)Simulation.RuleCategoryOf(e.Rule));
                }
                if (e.Kind == SimEventKind.Violation)
                {
                    Cat offender = sim.GetCat(e.CatId);
                    Check(offender != null && offender.IsHuman, "only humans may violate, got cat " + e.CatId + " (" + e.Text + ")");
                }
            }
            Check(seenCats.Contains((int)RuleCategory.Task), "task rules fired");
            Check(seenCats.Contains((int)RuleCategory.Bizarre), "bizarre rules fired");
            Check(seenCats.Contains((int)RuleCategory.Habit), "habit rules fired");
            Check(seenRules.Count >= 8, "most rule types should appear, got " + seenRules.Count);
            Console.WriteLine("   rule soak: rules=" + seenRules.Count + "/10 violations=" + CountViolationsAll(sim) + " wall done");
        }

        private static int CountViolationsAll(Simulation sim)
        {
            int n = 0;
            for (int i = 0; i < sim.Events.Count; i++) if (sim.Events[i].Kind == SimEventKind.Violation) n++;
            return n;
        }
    }
}

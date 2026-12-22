using System;
using System.Diagnostics;
using LaoWu.Core;

namespace LaoWu.Tests
{
    internal static class Program
    {
        private static int _failed;
        private static int _passed;

        private static int Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            Console.WriteLine("== LaoWu core tests ==");

            Run("Vec2 arithmetic", TestVec2);
            Run("Arena geometry & collision", TestArena);
            Run("Spawn counts & AI multiplier", TestSpawns);
            Run("AI cats move on their own", TestAiMoves);
            Run("Combat: hit, puff reflex, kill & win", TestCombatKill);
            Run("Two humans: last human standing", TestLastHumanStanding);
            Run("Time limit forced draw", TestTimeUpDraw);
            Run("Rule: grooming violated by idle human, AI obeys", TestGroomViolation);
            Run("Rule: grooming obeyed by human", TestGroomObeyed);
            Run("Rule: quiet time violation", TestQuietViolation);
            Run("Rule: peace time violation, no damage", TestPeaceViolation);
            Run("Rule: restricted zone violation", TestZoneViolation);
            Run("Reflex: hide under car (debug) locks & carries", TestHideDebug);
            Run("Reflex: parked/moving car proximity trigger", TestHideProximity);
            Run("Reflex: puff up lock", TestPuff);
            Run("Reflex: chase light lock", TestChaseLight);
            Run("Vehicles: late launch & early/late damage", TestVehicles);
            Run("Under-car: moving car hurts any phase, parked safe", TestUnderCar);
            Run("Stress: zigzag polyline (>3 pts, 20-50 deg turns) at top speed", TestStressPolyline);
            Run("HP: integer damage, marked bonus, no fractions in soak", TestIntegerHp);
            Run("Soak: official 4 players x12 AI full 10 min", TestSoakOfficial);
            Run("Soak: practice 120 cats full 10 min", TestSoakPractice);
            Run("Diagnostic: AI attrition without rules", TestAiAttrition);
            ExpansionTests.RunAll(Run);
            Expansion2Tests.RunAll(Run);
            M13Tests.RunAll(Run);
            M15Tests.RunAll(Run);
            M16Tests.RunAll(Run);
            M17Tests.RunAll(Run);
            M18Tests.RunAll(Run);
            M19Tests.RunAll(Run);
            M20Tests.RunAll(Run);
            NetTests.RunAll(Run);

            Console.WriteLine("== " + _passed + " passed, " + _failed + " failed ==");
            return _failed == 0 ? 0 : 1;
        }

        // ------------------------------------------------------------------ helpers

        private static void Run(string name, Action test)
        {
            var sw = Stopwatch.StartNew();
            try
            {
                test();
                _passed++;
                Console.WriteLine("[PASS] " + name + " (" + sw.ElapsedMilliseconds + " ms)");
            }
            catch (Exception e)
            {
                _failed++;
                Console.WriteLine("[FAIL] " + name + " -> " + e.Message);
            }
        }

        private static void Check(bool cond, string msg)
        {
            if (!cond) throw new Exception(msg);
        }

        private static void Near(float a, float b, float eps, string msg)
        {
            if (float.IsNaN(a) || Math.Abs(a - b) > eps) throw new Exception(msg + " expected " + b + " got " + a);
        }

        /// <summary>Quiet baseline config: no random rules/lights/car triggers interfering.</summary>
        private static MatchConfig QuietConfig(int humans, int ai)
        {
            return new MatchConfig
            {
                RandomProps = false, MapEventMode = -1,
                HumanPlayers = humans,
                AiCount = ai,
                AutoAiCount = false,
                FirstRuleDelay = 9999f,
                RuleInterval = 9999f,
                LightSpawnInterval = 9999f,
                LightTriggerRadius = 0.01f,
                HideTriggerExtra = -5f,
                AiVisionRange = 0f,
                AiMarkedVisionRange = 0f,
                MovingCars = 1,
                ParkedCars = 0,
                MatchDuration = 600f,
                Seed = 123456
            };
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

        private static void StepFor(Simulation sim, float seconds)
        {
            sim.StepSeconds(seconds);
        }

        // ------------------------------------------------------------------ tests

        private static void TestVec2()
        {
            var a = new Vec2(3f, 4f);
            Near(a.Length, 5f, 1e-5f, "length");
            var b = a.Normalized;
            Near(b.X, 0.6f, 1e-5f, "norm x");
            Near(b.Y, 0.8f, 1e-5f, "norm y");
            Near(Vec2.Distance(new Vec2(0f, 0f), new Vec2(3f, 4f)), 5f, 1e-5f, "distance");
            var c = (new Vec2(1f, 2f) + new Vec2(4f, 6f)) * 0.5f;
            Near(c.X, 2.5f, 1e-5f, "add/mul x");
            Near(c.Y, 4f, 1e-5f, "add/mul y");
        }

        private static void TestArena()
        {
            Vec2 dir;
            Vec2 p = Arena.LoopPoint(0f, out dir);
            Near(p.X, -Arena.LoopHalfW, 1e-4f, "loop start x");
            Near(p.Y, Arena.LoopHalfH, 1e-4f, "loop start y");
            Near(dir.X, 1f, 1e-4f, "loop start dir x");
            Near(Arena.LoopLength, 168f, 1e-4f, "loop length");

            Vec2 p2 = Arena.LoopPoint(18f, out dir);
            Near(p2.X, -10f, 1e-4f, "loop point x");
            Near(p2.Y, Arena.LoopHalfH, 1e-4f, "loop point y");

            // Center of a building must get pushed out and become unblocked.
            RectA b = Arena.Buildings[0];
            Vec2 inside = new Vec2(b.X, b.Y);
            Check(Arena.IsBlocked(inside, 0.35f), "building center should block");
            Vec2 outPos = Arena.ResolveCollision(inside, 0.35f);
            Check(!Arena.IsBlocked(outPos, 0.35f), "resolved position should be unblocked");

            // Out-of-bounds point gets clamped.
            Vec2 clamped = Arena.ResolveCollision(new Vec2(100f, 100f), 0.35f);
            Check(Arena.InBounds(clamped, 0.35f), "clamped point should be in bounds");

            // Nearest loop distance round trips near loop points.
            Vec2 lp = Arena.LoopPoint(30f, out dir);
            float d = Arena.NearestLoopDist(lp);
            Near(d, 30f, 0.05f, "nearest loop dist");
        }

        private static void TestSpawns()
        {
            var cfg = QuietConfig(1, 12);
            var sim = new Simulation(cfg);
            Check(sim.Cats.Count == 13, "expected 13 cats, got " + sim.Cats.Count);
            int humans = 0, ais = 0;
            for (int i = 0; i < sim.Cats.Count; i++)
            {
                Cat c = sim.Cats[i];
                Check(c.Id == i, "ids sequential");
                Check(Arena.InBounds(c.Pos, cfg.CatRadius), "spawn in bounds: " + c.Name);
                Check(!Arena.IsBlocked(c.Pos, cfg.CatRadius), "spawn not blocked: " + c.Name);
                Check(c.Hp == cfg.CatMaxHp, "full hp");
                if (c.IsHuman) humans++; else ais++;
            }
            Check(humans == 1 && ais == 12, "human/ai counts");
            Check(sim.FindHuman(0) != null, "find human 0");

            var auto = new MatchConfig { RandomProps = false, MapEventMode = -1, HumanPlayers = 4, AutoAiCount = true, AiMultiplier = 12f, MaxCats = 120 };
            Check(auto.ResolveAiCount() == 48, "4 players x12 -> 48, got " + auto.ResolveAiCount());
            auto.AiMultiplier = 10f;
            Check(auto.ResolveAiCount() == 40, "4 players x10 -> 40");
            auto.AiMultiplier = 20f;
            Check(auto.ResolveAiCount() == 80, "4 players x20 -> 80");
            auto.HumanPlayers = 8;
            Check(auto.ResolveAiCount() == 112, "8 players clamped to 120 total, got " + auto.ResolveAiCount());

            var big = new Simulation(new MatchConfig { RandomProps = false, MapEventMode = -1, HumanPlayers = 8, AutoAiCount = true, AiMultiplier = 20f });
            Check(big.Cats.Count == 160, "hard cap 160 cats, got " + big.Cats.Count);
        }

        private static void TestAiMoves()
        {
            var cfg = QuietConfig(1, 12);
            var sim = new Simulation(cfg);
            var start = new Vec2[sim.Cats.Count];
            for (int i = 0; i < sim.Cats.Count; i++) start[i] = sim.Cats[i].Pos;
            StepFor(sim, 2f);
            int moved = 0;
            for (int i = 0; i < sim.Cats.Count; i++)
            {
                if (sim.Cats[i].IsHuman) continue;
                if (Vec2.Distance(start[i], sim.Cats[i].Pos) > 0.4f) moved++;
            }
            Check(moved >= 8, "most AI cats should wander, moved=" + moved);
        }

        private static void TestCombatKill()
        {
            var cfg = QuietConfig(1, 1);
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            Cat ai = null;
            for (int i = 0; i < sim.Cats.Count; i++) if (sim.Cats[i].Kind == CatKind.Ai) ai = sim.Cats[i];
            Check(ai != null, "ai exists");

            // First hit: place AI right in front of human (human starts facing +Y), attack.
            ai.Pos = human.Pos + new Vec2(0f, 0.8f);
            sim.SetHumanInput(0, new InputCommand { MoveX = 0f, MoveY = 0f, Attack = true });
            sim.Step();
            Check(ai.Hp < cfg.CatMaxHp, "first hit should damage, hp=" + ai.Hp);
            Near(ai.Hp, cfg.CatMaxHp - cfg.AttackDamage, 0.01f, "first hit damage");
            Check(ai.State == CatState.Reflex && ai.Reflex == ReflexType.PuffUp, "hit triggers stress reflex, state=" + ai.State + "/" + ai.Reflex);
            Near(human.Hp, cfg.CatMaxHp, 0.001f, "attacker no longer loses HP when clawing");

            // Keep hitting (prevent AI counter-attacks here to test kill & self-cost deterministically).
            ai.AttackCooldown = 999f;
            int guard = 0;
            while (!sim.Result.Ended && guard++ < 30 * 30)
            {
                if (!ai.Dead)
                {
                    Vec2 to = ai.Pos - human.Pos;
                    float d = to.Length;
                    // keep the duel close so the test does not depend on pathfinding
                    if (d > 3.5f) { ai.Pos = human.Pos + to / d * 1.2f; to = ai.Pos - human.Pos; d = to.Length; }
                    ai.AttackCooldown = 999f;
                    InputCommand cmd = new InputCommand { Attack = true };
                    if (d > 1e-3f) { cmd.MoveX = to.X / d; cmd.MoveY = to.Y / d; }
                    sim.SetHumanInput(0, cmd);
                }
                sim.Step();
            }
            Check(sim.Result.Ended, "match should end after AI dies");
            Check(ai.Dead, "AI should be dead");
            Check(sim.Result.Reason == EndReason.LastHumanStanding, "reason=" + sim.Result.Reason);
            Check(sim.Result.WinnerCatId == human.Id, "human wins");
            Check(!sim.Result.IsDraw, "not draw");
            Check(CountEvents(sim, SimEventKind.Death) >= 1, "death event emitted");
        }

        private static void TestLastHumanStanding()
        {
            var cfg = QuietConfig(2, 0);
            cfg.AttackRange = 2.6f;
            cfg.CatMaxHp = 20f;
            var sim = new Simulation(cfg, new[] { "甲", "乙" });
            Cat p0 = sim.FindHuman(0);
            Cat p1 = sim.FindHuman(1);
            int guard = 0;
            while (!sim.Result.Ended && guard++ < 30 * 30)
            {
                Vec2 to = p1.Pos - p0.Pos;
                float d = to.Length;
                if (d > 3.0f) { p1.Pos = p0.Pos + to / d * 1.3f; to = p1.Pos - p0.Pos; d = to.Length; }
                InputCommand cmd = new InputCommand { Attack = true };
                if (d > 1e-3f) { cmd.MoveX = to.X / d; cmd.MoveY = to.Y / d; }
                sim.SetHumanInput(0, cmd);
                sim.Step();
            }
            Check(p1.Dead, "player 1 should die, hp=" + p1.Hp);
            Check(!p0.Dead, "player 0 alive");
            Check(sim.Result.Ended && sim.Result.Reason == EndReason.LastHumanStanding, "last human standing, got " + sim.Result.Reason);
            Check(sim.Result.WinnerCatId == p0.Id && !sim.Result.IsDraw, "winner is player 0");
        }

        private static void TestTimeUpDraw()
        {
            var cfg = QuietConfig(2, 0);
            cfg.MatchDuration = 2f;
            var sim = new Simulation(cfg);
            StepFor(sim, 2.5f);
            Check(sim.Result.Ended, "should have ended");
            Check(sim.Result.Reason == EndReason.TimeUpDraw, "time up draw, got " + sim.Result.Reason);
            Check(sim.Result.IsDraw, "is draw");
            Check(CountEvents(sim, SimEventKind.MatchEnd) == 1, "match end event once");
        }

        private static void TestGroomViolation()
        {
            var cfg = QuietConfig(1, 15);
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            // Put one AI witness next to the human so the protest is observable.
            for (int i = 0; i < sim.Cats.Count; i++)
            {
                if (sim.Cats[i].Kind != CatKind.Ai) continue;
                sim.Cats[i].Pos = human.Pos + new Vec2(2.2f, 0f);
                sim.Cats[i].AiIdleTimer = 0f;
                break;
            }
            sim.DebugForceRule(RuleType.Grooming);
            Check(sim.ActiveRule == RuleType.Grooming, "rule active");
            Check(human.GroomDutyActive, "human has duty");

            StepFor(sim, cfg.GroomReactionWindow + 0.25f);
            Check(CountEvents(sim, SimEventKind.Violation, human.Id) >= 1, "human violation event");
            Check(human.ProtestTimer > 0f, "violator gets protested, timer=" + human.ProtestTimer);
            Check(human.MarkedTimer <= 0f, "violations no longer mark/aggro cats");
            bool surrounded = false;
            for (int i = 0; i < sim.Cats.Count && !surrounded; i++)
                if (sim.Cats[i].Kind == CatKind.Ai && sim.Cats[i].AiStandoffTargetId == human.Id && sim.Cats[i].AiStandoffTimer > 0f) surrounded = true;
            Check(surrounded, "nearby AI gather around the violator to protest");

            // No AI may ever violate a rule.
            for (int i = 0; i < sim.Events.Count; i++)
            {
                GameEvent e = sim.Events[i];
                if (e.Kind == SimEventKind.Violation)
                {
                    Check(e.CatId == human.Id, "only human may violate, but event catId=" + e.CatId + " text=" + e.Text);
                }
            }
            // All AI must have completed their grooming duty.
            for (int i = 0; i < sim.Cats.Count; i++)
            {
                Cat c = sim.Cats[i];
                if (c.IsHuman || c.Dead) continue;
                Check(!c.GroomDutyActive, "AI must have obeyed grooming, " + c.Name);
            }

            float hpBeforeProtest = human.Hp;
            StepFor(sim, 0.6f);
            Check(sim.ActiveRule == RuleType.None, "rule should end");
            Check(human.ProtestTimer > 0f || human.Hp == hpBeforeProtest, "protest fades without hurting the violator");
        }

        private static void TestGroomObeyed()
        {
            var cfg = QuietConfig(1, 3);
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            sim.DebugForceRule(RuleType.Grooming);
            sim.SetHumanInput(0, new InputCommand { Groom = true });
            sim.Step();
            sim.SetHumanInput(0, default(InputCommand));
            sim.Step();
            Check(human.State == CatState.Grooming, "short G press should start grooming, state=" + human.State);
            Check(!human.GroomDutyActive, "duty cleared by grooming");
            StepFor(sim, 4.5f);
            Check(CountEvents(sim, SimEventKind.Violation, human.Id) == 0, "no violation when obeying");
            Check(human.MarkedTimer <= 0f, "not marked");
            Check(human.State == CatState.Normal, "grooming finished");
        }

        private static void TestQuietViolation()
        {
            var cfg = QuietConfig(1, 10);
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            sim.DebugForceRule(RuleType.QuietTime);
            sim.SetHumanInput(0, new InputCommand { MoveX = 1f });
            sim.Step();
            Check(CountEvents(sim, SimEventKind.Violation, human.Id) == 1, "quiet violation event");
            Check(human.ProtestTimer > 0f, "protested");
            for (int i = 0; i < sim.Events.Count; i++)
            {
                GameEvent e = sim.Events[i];
                if (e.Kind == SimEventKind.Violation) Check(e.Rule == RuleType.QuietTime && e.CatId == human.Id, "quiet rule violation by human");
            }
            // AI must obey: none violated over full rule.
            StepFor(sim, cfg.QuietTimeDuration + 0.5f);
            for (int i = 0; i < sim.Events.Count; i++)
            {
                GameEvent e = sim.Events[i];
                if (e.Kind == SimEventKind.Violation) Check(e.CatId == human.Id, "AI must not violate quiet time");
            }
            Check(sim.ActiveRule == RuleType.None, "rule ended");
        }

        private static void TestPeaceViolation()
        {
            var cfg = QuietConfig(1, 1);
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            Cat ai = null;
            for (int i = 0; i < sim.Cats.Count; i++) if (sim.Cats[i].Kind == CatKind.Ai) ai = sim.Cats[i];

            ai.Pos = human.Pos + new Vec2(0.8f, 0f);
            sim.DebugForceRule(RuleType.PeaceTime);
            sim.SetHumanInput(0, new InputCommand { Attack = true });
            sim.Step();
            Check(CountEvents(sim, SimEventKind.Violation, human.Id) == 1, "peace violation");
            Check(ai.Hp == cfg.CatMaxHp, "no damage during peace time, hp=" + ai.Hp);
            GameEvent v = default;
            for (int i = 0; i < sim.Events.Count; i++) if (sim.Events[i].Kind == SimEventKind.Violation) v = sim.Events[i];
            Check(v.Rule == RuleType.PeaceTime, "rule tag");
        }

        private static void TestZoneViolation()
        {
            var cfg = QuietConfig(1, 8);
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            sim.DebugForceRule(RuleType.RestrictedZone, human.Pos);
            Check(sim.ActiveRule == RuleType.RestrictedZone, "zone rule active");
            sim.Step();
            Check(CountEvents(sim, SimEventKind.Violation, human.Id) == 1, "zone violation event");
            Check(human.ProtestTimer > 0f, "protested");

            // Move human far away: no more violations in this rule instance.
            Vec2 outside = human.Pos + new Vec2(0f, 8f);
            outside = Arena.ResolveCollision(outside, cfg.CatRadius);
            if (Vec2.SqrDistance(outside, sim.RuleZoneCenter) <= sim.RuleZoneRadius * sim.RuleZoneRadius)
            {
                outside = new Vec2(0f, -9f);
            }
            sim.DebugTeleportHuman(0, outside);
            int before = CountEvents(sim, SimEventKind.Violation, human.Id);
            sim.Step();
            Check(CountEvents(sim, SimEventKind.Violation, human.Id) == before, "no repeat violation in same rule instance");
        }

        private static void TestHideDebug()
        {
            var cfg = QuietConfig(1, 1);
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            // On the 88x52 map the only moving car can be far away: stand near it first.
            Vehicle nearCar = sim.Vehicles[0];
            Vec2 toCenter = (new Vec2(0f, 0f) - nearCar.Pos);
            if (toCenter.SqrLength < 1e-4f) toCenter = new Vec2(0f, 1f);
            sim.DebugTeleportHuman(0, nearCar.Pos + toCenter.Normalized * 2.5f);
            float hp0 = human.Hp;
            sim.DebugTriggerReflexForHuman(0, ReflexType.HideUnderCar);
            Check(human.State == CatState.Reflex && human.Reflex == ReflexType.HideUnderCar, "reflex started");
            Check(CountEvents(sim, SimEventKind.Reflex, human.Id) == 1, "reflex event");

            // Human pushes joystick away: control must be ignored while dashing toward the car.
            sim.SetHumanInput(0, new InputCommand { MoveX = -1f, MoveY = 0f });
            bool carHit = false;
            for (int i = 0; i < 30 * 20 && i < 60; i++) // 2 s
            {
                sim.Step();
                if (human.Hp < hp0 - 0.5f)
                {
                    carHit = true;
                    break;
                }
            }
            Check(carHit, "reaching the moving car should hit the human");
            Near(human.Hp, hp0 - 2f, 0.001f, "moving car costs exactly 2 HP");
            Check(human.UnderVehicleId == -1, "moving car cannot be hidden under");
            Check(human.Reflex == ReflexType.PuffUp && human.StressPath != null, "car hit pops stress with an escape polyline, reflex=" + human.Reflex);
            Check(human.HideCooldown > 0f, "hide cooldown armed");

            // The stress polyline runs out without input and returns to normal control.
            sim.SetHumanInput(0, new InputCommand());
            StepFor(sim, cfg.StressLock + cfg.StressDashDuration + 0.2f);
            Check(human.State == CatState.Normal && human.StressDashTimer <= 0f, "stress dash finished, state=" + human.State + " timer=" + human.StressDashTimer);
        }

        private static void TestHideProximity()
        {
            var cfg = QuietConfig(1, 1);
            cfg.HideTriggerExtra = 1.7f;
            cfg.CatSpeed = 6f;
            cfg.MatchDuration = 60f;
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            Vehicle car = sim.Vehicles[0];
            bool triggered = false;
            for (int i = 0; i < 30 * 25 && !sim.Result.Ended; i++)
            {
                if (human.State == CatState.Reflex && human.Reflex == ReflexType.HideUnderCar)
                {
                    triggered = true;
                    break;
                }
                Vec2 to = car.Pos - human.Pos;
                float d = to.Length;
                if (d > 1e-3f) sim.SetHumanInput(0, new InputCommand { MoveX = to.X / d, MoveY = to.Y / d });
                sim.Step();
            }
            Check(triggered, "driving toward a road car should trigger hide reflex");
            Check(CountEvents(sim, SimEventKind.Reflex, human.Id) >= 1, "reflex event for human");
        }

        private static void TestPuff()
        {
            var cfg = QuietConfig(1, 1);
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            sim.DebugTriggerReflexForHuman(0, ReflexType.PuffUp);
            Check(human.State == CatState.Reflex && human.Reflex == ReflexType.PuffUp, "stress flinch started");
            Vec2 before = human.Pos;
            sim.SetHumanInput(0, new InputCommand { MoveX = 1f });
            StepFor(sim, cfg.StressLock - 0.06f);
            Near(human.Pos.X, before.X, 0.03f, "flinching cat cannot move (x)");
            Near(human.Pos.Y, before.Y, 0.03f, "flinching cat cannot move (y)");
            StepFor(sim, 0.2f);
            Check(human.State == CatState.Normal, "flinch over, state=" + human.State);
            Vec2 p1 = human.Pos;
            StepFor(sim, 0.25f);
            Check(Vec2.Distance(p1, human.Pos) > 0.3f, "control restored after flinch");
        }

        private static void TestChaseLight()
        {
            var cfg = QuietConfig(1, 1);
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            sim.DebugTriggerReflexForHuman(0, ReflexType.ChaseLight);
            Check(human.State == CatState.Reflex && human.Reflex == ReflexType.ChaseLight, "chase started");
            LightSpot l = null;
            for (int i = 0; i < sim.Lights.Count; i++) if (sim.Lights[i].Active) l = sim.Lights[i];
            Check(l != null, "light active");
            float d0 = Vec2.Distance(human.Pos, l.Pos);

            // Player tries to run away: joystick ignored, cat chases the light.
            sim.SetHumanInput(0, new InputCommand { MoveX = -1f, MoveY = 0f });
            StepFor(sim, 0.8f);
            float d1 = Vec2.Distance(human.Pos, l.Pos);
            Check(d1 < d0, "cat should approach light. d0=" + d0 + " d1=" + d1);
            Check(human.State == CatState.Reflex, "still chasing");
            StepFor(sim, 1.4f);
            Check(human.State == CatState.Normal, "chase ended after timer, state=" + human.State);
            Check(human.LightCooldown > 0f, "light cooldown armed");
        }

        private static void TestVehicles()
        {
            // Late phase: parked cars start moving, moving cars speed up.
            var cfg = QuietConfig(1, 1);
            cfg.ParkedCars = 2;
            cfg.MatchDuration = 600f;
            var sim = new Simulation(cfg);
            sim.DebugPhaseOverride = (int)GamePhase.Late;
            StepFor(sim, 25f);
            int movingCount = 0;
            float maxSpeed = 0f;
            for (int i = 0; i < sim.Vehicles.Count; i++)
            {
                Vehicle v = sim.Vehicles[i];
                if (!v.Parked) movingCount++;
                if (v.Speed > maxSpeed) maxSpeed = v.Speed;
            }
            Check(movingCount == sim.Vehicles.Count, "all parked cars should launch in late phase, moving=" + movingCount + "/" + sim.Vehicles.Count);
            Check(maxSpeed > 9.5f, "late cars should approach 11 m/s, got " + maxSpeed);

            // Natural phase thresholds.
            var phaseCfg = QuietConfig(1, 1);
            phaseCfg.MidPhaseTime = 1f;
            phaseCfg.LatePhaseTime = 2f;
            phaseCfg.MatchDuration = 30f;
            var psim = new Simulation(phaseCfg);
            Check(psim.Phase == GamePhase.Early, "early at 0");
            StepFor(psim, 1.2f);
            Check(psim.Phase == GamePhase.Mid, "mid at 1.2, got " + psim.Phase);
            StepFor(psim, 1.0f);
            Check(psim.Phase == GamePhase.Late, "late at 2.2, got " + psim.Phase);

            // Reaching a moving car (late phase): instant 2 damage + stress reflex, never hides under a moving car.
            var lateCfg = QuietConfig(1, 1);
            lateCfg.HideTriggerExtra = 1.7f;
            var late = new Simulation(lateCfg);
            late.DebugPhaseOverride = (int)GamePhase.Late;
            Cat lh = late.FindHuman(0);
            Vehicle lv = late.Vehicles[0];
            late.DebugTeleportHuman(0, lv.Pos + lv.Dir * 2.0f);
            float lhp0 = lh.Hp;
            bool lHit = false;
            for (int i = 0; i < 30 * 3; i++)
            {
                late.Step();
                if (lh.Hp < lhp0 - 0.5f) { lHit = true; break; }
            }
            Check(lHit, "reaching a moving car should hit the cat");
            Near(lh.Hp, lhp0 - 2f, 0.001f, "moving car removes exactly 2 HP at once");
            Check(lh.Reflex == ReflexType.PuffUp && lh.StressPath != null && lh.StressPath.Length > 3, "car hit pops stress with a zigzag path");
            Check(lh.UnderVehicleId < 0, "cat is ejected, not hiding under the moving car");

            // Early-phase moving car behaves the same way (instant 2 damage + stress).
            var earlyCfg = QuietConfig(1, 1);
            earlyCfg.HideTriggerExtra = 1.7f;
            var early = new Simulation(earlyCfg);
            early.DebugPhaseOverride = (int)GamePhase.Early;
            Cat eh = early.FindHuman(0);
            Vehicle ev = early.Vehicles[0];
            early.DebugTeleportHuman(0, ev.Pos + ev.Dir * 2.0f);
            float ehp0 = eh.Hp;
            bool eHit = false;
            for (int i = 0; i < 30 * 3; i++)
            {
                early.Step();
                if (eh.Hp < ehp0 - 0.5f) { eHit = true; break; }
            }
            Check(eHit, "early moving car also hits the cat");
            Near(eh.Hp, ehp0 - 2f, 0.001f, "early moving car also removes exactly 2 HP");
            Check(eh.Reflex == ReflexType.PuffUp, "early car hit also pops stress");
        }

        private static void TestUnderCar()
        {
            // Moving car: reaching it deals 2 HP instantly and pops the stress reflex with a zigzag escape.
            var cfg = QuietConfig(1, 1);
            cfg.MovingCars = 1;
            cfg.ParkedCars = 1;
            cfg.CarSpeedEarly = 10f;
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            Vehicle moving = null, parked = null;
            for (int i = 0; i < sim.Vehicles.Count; i++)
            {
                if (sim.Vehicles[i].Parked) parked = sim.Vehicles[i]; else if (moving == null) moving = sim.Vehicles[i];
            }
            Check(moving != null && parked != null, "one moving + one parked car");
            sim.DebugTeleportHuman(0, moving.Pos + (new Vec2(0f, 0f) - moving.Pos).Normalized * 2.4f);
            sim.DebugTriggerReflexForHuman(0, ReflexType.HideUnderCar);
            float before = human.Hp;
            bool hit = false;
            for (int i = 0; i < 120 && !hit; i++)
            {
                sim.Step();
                if (human.Hp < before) hit = true;
            }
            Check(hit, "darting at a moving car should hit the cat immediately");
            Near(human.Hp, before - 2f, 0.001f, "moving car deals exactly 2 HP");
            Check(human.State == CatState.Reflex && human.Reflex == ReflexType.PuffUp, "stress reflex pops: " + human.State + "/" + human.Reflex);
            Check(human.StressPath != null && human.StressPath.Length > 3, "stress escape polyline has more than 3 points");
            Check(human.UnderVehicleId < 0, "no hiding under a moving car");
            Check(human.HideCooldown > 0f, "hide cooldown armed after being hit by the car");

            // After the short flinch the cat runs the polyline at its top speed (sprint speed).
            int guard = 0;
            while (human.State == CatState.Reflex && guard++ < 60) sim.Step();
            Check(human.State == CatState.Normal && human.StressDashTimer > 0f, "stress dash starts after the flinch");
            Vec2 p0 = human.Pos;
            StepFor(sim, 0.4f);
            float moved = Vec2.Distance(p0, human.Pos);
            float top = cfg.CatSpeed * cfg.SprintSpeedFactor;
            Check(moved > top * 0.4f * 0.65f, "stress dash moves at top speed: moved=" + moved + " expected ~" + (top * 0.4f));

            // Parked car: hiding under it is safe at any time.
            var sim2 = new Simulation(cfg);
            Cat h2 = sim2.FindHuman(0);
            Vehicle pv = null;
            for (int i = 0; i < sim2.Vehicles.Count; i++) if (sim2.Vehicles[i].Parked) { pv = sim2.Vehicles[i]; break; }
            Check(pv != null, "parked car exists");
            Vec2 near = pv.Pos + (new Vec2(0f, 0f) - pv.Pos).Normalized * 2.0f;
            sim2.DebugTeleportHuman(0, near);
            sim2.DebugTriggerReflexForHuman(0, ReflexType.HideUnderCar);
            bool hid2 = false;
            for (int i = 0; i < 120; i++)
            {
                sim2.Step();
                if (h2.UnderVehicleId == pv.Id) { hid2 = true; break; }
            }
            Check(hid2, "human hides under the parked car");
            StepFor(sim2, 1.5f);
            Near(h2.Hp, cfg.CatMaxHp, 0.001f, "parked car is safe, hp=" + h2.Hp);
            Near(h2.CarDamageAccum, 0f, 1e-4f, "no damage accumulated under parked car");
        }

        private static void TestStressPolyline()
        {
            var cfg = QuietConfig(1, 1);
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            Cat ai = null;
            for (int i = 0; i < sim.Cats.Count; i++) if (sim.Cats[i].Kind == CatKind.Ai) ai = sim.Cats[i];
            Check(ai != null, "ai exists");
            // Open lane in the plaza: no props nearby so the planned polyline is not clamped.
            sim.DebugTeleportHuman(0, new Vec2(-14f, -1f));
            human.Facing = 0f;
            ai.AttackCooldown = 999f;
            ai.AiIdleTimer = 5f; // hold the target still so the polyline is anchored on a known point
            ai.Pos = new Vec2(-13.2f, -1f);
            Vec2 aiStart = ai.Pos;
            sim.SetHumanInput(0, new InputCommand { Attack = true });
            sim.Step();
            sim.SetHumanInput(0, new InputCommand());
            Check(ai.State == CatState.Reflex && ai.Reflex == ReflexType.PuffUp, "ai hit => stress");
            Vec2[] path = ai.StressPath;
            Check(path != null && path.Length >= 4, "polyline has more than 3 points, got " + (path == null ? 0 : path.Length));
            Check(Vec2.Distance(path[0], aiStart) < 0.01f, "polyline starts at the cat");
            float minTurn = 20f - 6f, maxTurn = 50f + 6f; // planner uses 20-50 deg; collision nudges may shift a few degrees
            for (int i = 2; i < path.Length; i++)
            {
                Vec2 a = path[i - 1] - path[i - 2];
                Vec2 b = path[i] - path[i - 1];
                Check(a.Length > 0.2f && b.Length > 0.2f, "segments have length: " + a.Length + "," + b.Length);
                float cos = Vec2.Dot(a.Normalized, b.Normalized);
                float turn = (float)(Math.Acos(Math.Max(-1f, Math.Min(1f, cos))) * 180.0 / Math.PI);
                Check(turn >= minTurn && turn <= maxTurn, "turn " + i + " should be 20-50 deg, got " + turn);
            }
            // Runs at the cat's top (sprint) speed along the polyline.
            float top = cfg.CatSpeed * cfg.SprintSpeedFactor;
            float expected = top * cfg.StressLock;
            StepFor(sim, cfg.StressLock + 0.05f);
            Check(ai.State == CatState.Normal, "flinch over");
            Vec2 p0 = ai.Pos;
            StepFor(sim, 0.25f);
            float moved = Vec2.Distance(p0, ai.Pos);
            Check(moved > top * 0.25f * 0.85f, "stress dash speed is top speed: moved=" + moved + " expected ~" + (top * 0.25f));
            StepFor(sim, cfg.StressDashDuration + 0.1f);
            Check(ai.StressDashTimer <= 0f, "stress dash finishes after the path");
            Vec2 end = ai.StressPath[ai.StressPath.Length - 1];
            Check(Vec2.Distance(ai.Pos, end) < 0.5f, "cat ends near the last polyline point: " + Vec2.Distance(ai.Pos, end));
        }

        private static void TestIntegerHp()
        {
            // Basic hit 2, marked hit 2 * 1.5 = 3 (rounded), attacker self-cost 1.
            var cfg = QuietConfig(1, 1);
            var sim = new Simulation(cfg);
            Cat human = sim.FindHuman(0);
            Cat ai = null;
            for (int i = 0; i < sim.Cats.Count; i++) if (sim.Cats[i].Kind == CatKind.Ai) ai = sim.Cats[i];
            Check(ai != null, "ai exists");
            ai.Pos = human.Pos + new Vec2(0f, 0.8f);
            sim.SetHumanInput(0, new InputCommand { Attack = true });
            sim.Step();
            Near(ai.Hp, cfg.CatMaxHp - 2f, 0.001f, "basic hit removes exactly 2: hp=" + ai.Hp);
            Near(human.Hp, cfg.CatMaxHp, 0.001f, "attacker keeps full HP: hp=" + human.Hp);

            var sim2 = new Simulation(cfg);
            Cat h2 = sim2.FindHuman(0);
            Cat a2 = null;
            for (int i = 0; i < sim2.Cats.Count; i++) if (sim2.Cats[i].Kind == CatKind.Ai) a2 = sim2.Cats[i];
            a2.MarkedTimer = 5f;
            a2.Pos = h2.Pos + new Vec2(0f, 0.8f);
            sim2.SetHumanInput(0, new InputCommand { Attack = true });
            sim2.Step();
            Near(a2.Hp, cfg.CatMaxHp - 3f, 0.001f, "marked hit removes 3: hp=" + a2.Hp);

            // Fractional buffs/skills stay whole over a noisy fight.
            var cfg3 = QuietConfig(1, 24);
            cfg3.MatchDuration = 25f;
            cfg3.FirstRuleDelay = 99999f;
            cfg3.RuleInterval = 99999f;
            cfg3.HideTriggerExtra = 1.7f;
            var sim3 = new Simulation(cfg3);
            for (int t = 0; t < 30 * 25 && !sim3.Result.Ended; t++)
            {
                sim3.Step();
                for (int i = 0; i < sim3.Cats.Count; i++)
                {
                    Cat c = sim3.Cats[i];
                    if (c.Hp != (float)Math.Floor(c.Hp)) throw new Exception("fractional hp on " + c.Name + ": " + c.Hp);
                    if (c.Hp < 0f || c.Hp > cfg3.CatMaxHp) throw new Exception("hp out of range on " + c.Name + ": " + c.Hp);
                }
            }
        }

        private static void TestSoakOfficial()
        {
            var cfg = new MatchConfig
            {
                RandomProps = false, MapEventMode = -1,
                HumanPlayers = 4,
                AutoAiCount = true,
                AiMultiplier = 12f,
                MaxCats = 120,
                MatchDuration = 600f,
                FirstRuleDelay = 8f,
                RuleInterval = 11f,
                Seed = 20261218
            };
            var sim = new Simulation(cfg);
            sim.DebugInvincibleHumans = true;
            Check(sim.Cats.Count == 52, "4 + 48 cats, got " + sim.Cats.Count);
            var sw = Stopwatch.StartNew();
            int ticks = 0;
            while (!sim.Result.Ended && ticks++ < 30 * 600 + 5)
            {
                sim.Step();
                ValidateInvariants(sim);
            }
            sw.Stop();
            Console.WriteLine("   official soak: time=" + sim.Time.ToString("0.0") + "s ticks=" + ticks + " wall=" + sw.ElapsedMilliseconds + "ms reason=" + sim.Result.Reason +
                              " deaths=" + CountEvents(sim, SimEventKind.Death) + " rules=" + CountEvents(sim, SimEventKind.RuleStart) + " violations=" + CountEvents(sim, SimEventKind.Violation));
            Console.WriteLine("   result: " + sim.Result.Text);
            Check(sim.Result.Ended, "official soak should end");
            Check(sim.Time <= cfg.MatchDuration + 0.1f, "time within limit: " + sim.Time);
            Check(CountEvents(sim, SimEventKind.RuleStart) >= 10, "rules were issued: " + CountEvents(sim, SimEventKind.RuleStart));
            Check(sim.Result.Reason == EndReason.TimeUpDraw && sim.Result.IsDraw, "invincible idle soak should hit 10 min draw, got " + sim.Result.Reason);
            int deaths = CountEvents(sim, SimEventKind.Death);
            int words = 0;
            for (int i = 0; i < sim.Events.Count; i++) if (sim.Events[i].Kind == SimEventKind.Violation) words++;
            int carDeaths = 0, fightDeaths = 0;
            for (int i = 0; i < sim.Events.Count; i++) if (sim.Events[i].Kind == SimEventKind.Death) { if (sim.Events[i].Text.Contains("车")) carDeaths++; else fightDeaths++; }
            Console.WriteLine("   events=" + sim.Events.Count + " deathEvents=" + deaths + " (fight=" + fightDeaths + ", car=" + carDeaths + ") ruleViolations=" + words);
        }

        private static void TestSoakPractice()
        {
            var cfg = new MatchConfig
            {
                RandomProps = false, MapEventMode = -1,
                HumanPlayers = 1,
                AiCount = 119,
                AutoAiCount = false,
                PracticeMode = true,
                MatchDuration = 600f,
                FirstRuleDelay = 8f,
                RuleInterval = 11f,
                Seed = 777
            };
            var sim = new Simulation(cfg);
            sim.DebugInvincibleHumans = true;
            Check(sim.Cats.Count == 120, "120 cats, got " + sim.Cats.Count);
            var sw = Stopwatch.StartNew();
            int ticks = 0;
            while (!sim.Result.Ended && ticks++ < 30 * 600 + 5)
            {
                sim.Step();
                if (ticks % 30 == 0) ValidateInvariants(sim);
            }
            sw.Stop();
            Console.WriteLine("   practice soak: time=" + sim.Time.ToString("0.0") + "s ticks=" + ticks + " wall=" + sw.ElapsedMilliseconds + "ms reason=" + sim.Result.Reason +
                              " deaths=" + CountEvents(sim, SimEventKind.Death) + " rules=" + CountEvents(sim, SimEventKind.RuleStart) +
                              " violations=" + CountEvents(sim, SimEventKind.Violation));
            Console.WriteLine("   result: " + sim.Result.Text);
            Check(sim.Result.Ended, "practice soak should end");
            Check(sim.Time <= cfg.MatchDuration + 0.1f, "time within limit: " + sim.Time);
            Check(sim.Result.Reason == EndReason.TimeUpDraw || sim.Result.Reason == EndReason.LastHumanStanding, "practice ends by timeout or clear-sweep, got " + sim.Result.Reason);
            int carDeaths2 = 0, fightDeaths2 = 0;
            for (int i = 0; i < sim.Events.Count; i++) if (sim.Events[i].Kind == SimEventKind.Death) { if (sim.Events[i].Text.Contains("车")) carDeaths2++; else fightDeaths2++; }
            Console.WriteLine("   practice deaths: fight=" + fightDeaths2 + ", car=" + carDeaths2);
            Check(CountEvents(sim, SimEventKind.Death) > 0, "AI cats should fight among themselves");
            Check(sw.ElapsedMilliseconds < 30000, "practice soak too slow: " + sw.ElapsedMilliseconds + "ms");
        }

        private static void TestAiAttrition()
        {
            var cfg = new MatchConfig
            {
                RandomProps = false, MapEventMode = -1,
                HumanPlayers = 1,
                AiCount = 119,
                AutoAiCount = false,
                PracticeMode = true,
                MatchDuration = 600f,
                FirstRuleDelay = 99999f,
                RuleInterval = 99999f,
                LightSpawnInterval = 99999f,
                Seed = 4242
            };
            var sim = new Simulation(cfg);
            sim.DebugInvincibleHumans = true;
            int ticks = 0;
            while (!sim.Result.Ended && ticks++ < 30 * 600 + 5)
            {
                sim.Step();
                if (ticks % 900 == 0)
                {
                    int alive = 0;
                    for (int i = 0; i < sim.Cats.Count; i++) if (!sim.Cats[i].Dead) alive++;
                    Console.WriteLine("     t=" + sim.Time.ToString("0") + "s alive=" + alive);
                }
            }
            int fight = 0, car = 0;
            for (int i = 0; i < sim.Events.Count; i++)
            {
                if (sim.Events[i].Kind != SimEventKind.Death) continue;
                if (sim.Events[i].Text.Contains("车")) car++; else fight++;
            }
            int aliveEnd = 0;
            for (int i = 0; i < sim.Cats.Count; i++) if (!sim.Cats[i].Dead) aliveEnd++;
            Console.WriteLine("   attrition: time=" + sim.Time.ToString("0.0") + "s aliveEnd=" + aliveEnd + " fight=" + fight + " car=" + car + " reason=" + sim.Result.Reason);
        }

        private static void ValidateInvariants(Simulation sim)
        {
            MatchConfig cfg = sim.Config;
            for (int i = 0; i < sim.Cats.Count; i++)
            {
                Cat c = sim.Cats[i];
                if (float.IsNaN(c.Pos.X) || float.IsNaN(c.Pos.Y) || float.IsInfinity(c.Pos.X) || float.IsInfinity(c.Pos.Y))
                    throw new Exception("NaN/Inf position on " + c.Name);
                if (!c.IsHidden && !Arena.InBounds(c.Pos, cfg.CatRadius - 0.01f))
                    throw new Exception("Cat out of bounds: " + c.Name + " at " + c.Pos);
                if (!c.IsHidden && Arena.IsBlocked(c.Pos, cfg.CatRadius - 0.02f))
                    throw new Exception("Cat inside building: " + c.Name + " at " + c.Pos);
                if (c.Hp < -0.01f || c.Hp > c.MaxHp + 0.01f)
                    throw new Exception("Bad hp on " + c.Name + ": " + c.Hp);
                if (c.Dead && c.GroomDutyActive)
                    throw new Exception("Dead cat with duty");
            }
        }
    }
}

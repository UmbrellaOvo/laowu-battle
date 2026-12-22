using System;

namespace LaoWu.Core
{
    /// <summary>
    /// AI controller. AI cats use the exact same InputCommand pipeline as humans (sprint, heavy,
    /// hiss, yowl, skills, props, chewing) and are tuned to feel like human players with low attack desire.
    /// </summary>
    internal static class CatBrain
    {
        public static InputCommand Think(Simulation sim, Cat c, float dt)
        {
            var cmd = new InputCommand();
            if (c.Dead) return cmd;
            MatchConfig cfg = sim.Config;
            if (c.State != CatState.Normal) return cmd;

            // Locked by an action animation / heavy attack / involuntary stress dash.
            if (c.HeavyWindup > 0f || c.HeavyDashTimer > 0f || c.HeavyRecover > 0f ||
                c.HissTimer > 0f || c.YowlTimer > 0f || c.SkillAnimTimer > 0f ||
                c.PalmDashTimer > 0f || c.StressDashTimer > 0f)
            {
                // Keep holding the heavy key until the charge threshold is reached, then release to dash.
                if (c.HeavyCharging && c.HeavyChargeTimer < cfg.HeavyMinCharge + 0.08f) cmd.Heavy = true;
                return cmd;
            }

            // Incoming bell: try to catch it (decision was rolled on arrival).
            if (c.BellCatchTimer > 0f && c.IncomingBellPropId >= 0 && c.AiWillCatch)
            {
                cmd.Interact = true;
                return cmd;
            }

            // Gazing at a rule violator.
            if (c.GazeTimer > 0f && c.GazeTargetId >= 0)
            {
                Cat gt = sim.GetCat(c.GazeTargetId);
                if (gt != null && !gt.Dead) return cmd;
            }

            // Duty prompt (groom / nap).
            if ((sim.ActiveRule == RuleType.Grooming || sim.ActiveRule == RuleType.Nap) && c.GroomDutyActive)
            {
                if (c.AiGroomDelay > 0f) c.AiGroomDelay -= dt;
                if (c.AiGroomDelay <= 0f) cmd.Groom = true;
                return cmd;
            }

            // Rule: reverse walk — AI holds still, which is always compliant (rules are never force-enforced).
            if (sim.ActiveRule == RuleType.ReverseWalk) return cmd;

            // Rule: taboo cat — keep well clear of the marked "nameless" cat.
            if (sim.ActiveRule == RuleType.TabooCat)
            {
                Cat taboo = sim.GetCat(sim.RuleTabooCatId);
                if (taboo != null && !taboo.Dead && taboo != c)
                {
                    Vec2 d = c.Pos - taboo.Pos;
                    float dist = d.Length;
                    if (dist < 4.4f)
                    {
                        Vec2 dir = dist > 1e-3f ? d / dist : new Vec2(-1f, 0f);
                        Vec2 wp = taboo.Pos + dir * 6.5f;
                        wp = sim.ResolveStaticCollision(Arena.ClampToBounds(wp, cfg.CatRadius), cfg.CatRadius);
                        Steer(c, wp, ref cmd);
                        return cmd;
                    }
                }
            }

            // Rule: social distance — spread out from each other.
            if (sim.ActiveRule == RuleType.SocialDistance)
            {
                Cat nearCat = sim.FindNearestCat(c, 1.9f, false);
                if (nearCat != null)
                {
                    Vec2 d = c.Pos - nearCat.Pos;
                    float dist = d.Length;
                    Vec2 dir = dist > 1e-3f ? d / dist : new Vec2(1f, 0f);
                    Vec2 wp = c.Pos + dir * 3f;
                    wp = sim.ResolveStaticCollision(Arena.ClampToBounds(wp, cfg.CatRadius), cfg.CatRadius);
                    Steer(c, wp, ref cmd);
                    return cmd;
                }
            }

            // Rule: stay out of the forbidden circular zone (restricted zone / pond zone).
            if (sim.ActiveRule == RuleType.RestrictedZone || sim.ActiveRule == RuleType.AwayFromPond)
            {
                float r = sim.RuleZoneRadius;
                Vec2 d = c.Pos - sim.RuleZoneCenter;
                float dist = d.Length;
                if (dist < r + 1.8f)
                {
                    Vec2 dir = dist > 1e-3f ? d / dist : new Vec2(1f, 0f);
                    Vec2 wp = sim.RuleZoneCenter + dir * (r + 3.2f);
                    wp = sim.ResolveStaticCollision(Arena.ClampToBounds(wp, cfg.CatRadius), cfg.CatRadius);
                    Steer(c, wp, ref cmd);
                    return cmd;
                }
            }

            // Carrying the bell: pass it to the nearest cat in front, else wander while holding it.
            if (c.Carry == CarryKind.Bell)
            {
                Cat passTarget = FindPassTarget(sim, c, cfg);
                if (passTarget != null)
                {
                    float d = Vec2.Distance(passTarget.Pos, c.Pos);
                    if (d > 2.2f)
                    {
                        Steer(c, passTarget.Pos, ref cmd);
                        if (d > 4f && c.Stamina > 2.5f && sim.ActiveRule != RuleType.QuietTime) cmd.Sprint = true;
                    }
                    else
                    {
                        cmd.Interact = true;
                    }
                    return cmd;
                }
                Wander(sim, c, cfg, dt, ref cmd);
                return cmd;
            }

            // Timers
            c.AiThinkTimer -= dt;
            c.AiAttackHold -= dt;
            if (c.AiAggroTimer > 0f)
            {
                c.AiAggroTimer -= dt;
                if (c.AiAggroTimer <= 0f) c.AiAggroTargetId = -1;
            }
            if (c.AiRetargetTimer > 0f) c.AiRetargetTimer -= dt;

            // Balloon distraction: walk over to the balloon spot and stare/hiss at it instead of chasing cats.
            if (c.AiDistractTimer > 0f)
            {
                c.AiDistractTimer -= dt;
                float dd = Vec2.Distance(c.Pos, c.AiDistractPos);
                if (dd > 0.55f)
                {
                    Steer(c, c.AiDistractPos, ref cmd);
                    if (dd > 4f && c.Stamina > 3f && sim.ActiveRule != RuleType.QuietTime) cmd.Sprint = true;
                    return cmd;
                }
                c.Facing = (float)Math.Atan2(c.AiDistractPos.Y - c.Pos.Y, c.AiDistractPos.X - c.Pos.X);
                if (c.HissCooldown <= 0f && sim.Rng.Chance(0.015f)) cmd.Hiss = true;
                return cmd;
            }

            // Human-like idle pause (also lets stamina recover / chew gum).
            if (c.AiIdleTimer > 0f)
            {
                c.AiIdleTimer -= dt;
                return cmd;
            }

            // Chaotic standoff around a yowling cat.
            if (c.AiStandoffTimer > 0f)
            {
                Cat y = sim.GetCat(c.AiStandoffTargetId);
                if (y == null || y.Dead || y.IsHidden || y == c)
                {
                    c.AiStandoffTimer = 0f;
                    c.AiStandoffTargetId = -1;
                }
                else
                {
                    float ring = cfg.StandoffRingMin + (c.Id % 5) * 0.22f;
                    float ang = (float)(c.Id * 2.399963);
                    Vec2 slot = y.Pos + new Vec2((float)Math.Cos(ang), (float)Math.Sin(ang)) * ring;
                    slot = sim.ResolveStaticCollision(Arena.ClampToBounds(slot, cfg.CatRadius), cfg.CatRadius);
                    float dy = Vec2.Distance(c.Pos, y.Pos);
                    if (dy < cfg.StandoffRingMin - 0.2f)
                    {
                        Vec2 away = c.Pos - y.Pos;
                        if (away.SqrLength < 1e-4f) away = new Vec2(1f, 0f);
                        Vec2 wp = y.Pos + away.Normalized * (ring + 0.6f);
                        wp = sim.ResolveStaticCollision(Arena.ClampToBounds(wp, cfg.CatRadius), cfg.CatRadius);
                        Steer(c, wp, ref cmd);
                    }
                    else
                    {
                        float ds = Vec2.Distance(c.Pos, slot);
                        if (ds > 0.6f)
                        {
                            Steer(c, slot, ref cmd);
                            if (ds > 4f && c.Stamina > 3f && sim.ActiveRule != RuleType.QuietTime) cmd.Sprint = true;
                        }
                        else
                        {
                            c.Facing = (float)Math.Atan2(y.Pos.Y - c.Pos.Y, y.Pos.X - c.Pos.X);
                        }
                    }
                    // random hissing between bystanders in the standoff
                    if (c.HissCooldown <= 0f && sim.Rng.Chance(0.008f)) cmd.Hiss = true;
                    return cmd;
                }
            }

            // Validate current target
            Cat target = null;
            if (c.AiAggroTargetId >= 0)
            {
                target = sim.GetCat(c.AiAggroTargetId);
                bool tabooTarget = sim.ActiveRule == RuleType.TabooCat && target != null && target.Id == sim.RuleTabooCatId;
                if (target == null || target.Dead || target.IsHidden || target.State == CatState.PlayDead || target.State == CatState.Perch || tabooTarget ||
                    Vec2.Distance(target.Pos, c.Pos) > 24f || sim.IsConcealedFromAi(c, target))
                {
                    target = null;
                    c.AiAggroTargetId = -1;
                    c.AiAggroTimer = 0f;
                }
                // AI-vs-AI scraps break off when hurt (only rule violators are chased to the end).
                if (target != null && c.Kind == CatKind.Ai && target.Kind == CatKind.Ai && target.MarkedTimer <= 0f && c.Hp <= c.MaxHp * 0.4f)
                {
                    target = null;
                    c.AiAggroTargetId = -1;
                    c.AiAggroTimer = 0f;
                    c.AiThinkTimer = 1.2f;
                }
            }

            // Periodic scan: marked rule violators first, then rare proactive aggression.
            if (c.AiThinkTimer <= 0f)
            {
                c.AiThinkTimer = 0.35f + sim.Rng.NextFloat() * 0.4f;
                if (target == null)
                {
                    Cat marked = cfg.AiAggressionMode == 0 ? null : sim.FindNearestCat(c, cfg.AiMarkedVisionRange, true);
                    if (marked != null && !(sim.ActiveRule == RuleType.TabooCat && marked.Id == sim.RuleTabooCatId))
                    {
                        SetAggro(c, marked, 4.5f);
                        target = marked;
                    }
                    else if ((c.Personality == Personality.Aggressive || cfg.AiAggressionMode >= 3) && cfg.AiAggressionMode > 0 && sim.ActiveRule != RuleType.PeaceTime)
                    {
                        float vision = c.InDarkZone ? cfg.AiVisionRange * cfg.LampVisionFactor : cfg.AiVisionRange;
                        Cat near = sim.FindNearestCat(c, vision, false);
                        if (near != null && !(sim.ActiveRule == RuleType.TabooCat && near.Id == sim.RuleTabooCatId) && sim.Rng.Chance(cfg.EffectiveAiAttackChance()))
                        {
                            SetAggro(c, near, 1.4f);
                            target = near;
                        }
                    }
                    // rare human-like "老吴" display when a crowd is around
                    if (c.YowlCooldown <= 0f && c.Personality != Personality.Skittish && sim.Rng.Chance(0.004f))
                    {
                        cmd.Yowl = true;
                        return cmd;
                    }
                }
            }

            // Skittish cats run when badly hurt and someone is close.
            if (c.Personality == Personality.Skittish && c.Hp < c.MaxHp * 0.45f)
            {
                Cat near = sim.FindNearestCat(c, 4.5f, false);
                if (near != null)
                {
                    Vec2 away = c.Pos - near.Pos;
                    if (away.SqrLength < 1e-4f) away = new Vec2(1f, 0f);
                    Vec2 wp = c.Pos + away.Normalized * 4f;
                    wp = sim.ResolveStaticCollision(Arena.ClampToBounds(wp, cfg.CatRadius), cfg.CatRadius);
                    Steer(c, wp, ref cmd);
                    if (c.Stamina > 2f && sim.ActiveRule != RuleType.QuietTime) cmd.Sprint = true;
                    return cmd;
                }
            }

            // Hidden skill usage (AI hesitates a little before using a skill)
            if (c.AiSkillDelay > 0f) c.AiSkillDelay -= dt;
            if (c.SkillCooldown <= 0f && c.AiSkillDelay <= 0f && c.Skill != SkillType.None && c.Carry != CarryKind.Bell)
            {
                SkillType sk = c.Skill;
                bool damagingAllowed = sim.ActiveRule != RuleType.PeaceTime && cfg.AiAggressionMode > 0;
                if (sk == SkillType.StegoMode && target != null && Vec2.Distance(c.Pos, target.Pos) < 4.5f)
                {
                    cmd.Skill = true;
                    return cmd;
                }
                if (sk == SkillType.PlayDead && c.Hp <= c.MaxHp * 0.3f && (target != null || sim.FindNearestCat(c, 4f, false) != null))
                {
                    cmd.Skill = true;
                    return cmd;
                }
                if (sk == SkillType.EarthPalm && damagingAllowed && target != null && Vec2.Distance(c.Pos, target.Pos) <= cfg.EarthPalmRange * 0.9f)
                {
                    cmd.Skill = true;
                    return cmd;
                }
                if (sk == SkillType.TailWhip && damagingAllowed && target != null && Vec2.Distance(c.Pos, target.Pos) <= cfg.TailWhipRadius * 0.9f)
                {
                    cmd.Skill = true;
                    return cmd;
                }
            }

            if (target != null)
            {
                Vec2 to = target.Pos - c.Pos;
                float dist = to.Length;
                if (dist <= cfg.AttackRange * 0.85f)
                {
                    Vec2 dir = dist > 1e-4f ? to / dist : new Vec2(1f, 0f);
                    cmd.MoveX = dir.X * 0.15f;
                    cmd.MoveY = dir.Y * 0.15f;
                    if (c.AiAttackHold <= 0f && c.AttackCooldown <= 0f && sim.ActiveRule != RuleType.PeaceTime && cfg.AiAggressionMode > 0)
                    {
                        if (c.HissCooldown <= 0f && sim.Rng.Chance(0.05f))
                        {
                            cmd.Hiss = true;
                        }
                        else
                        {
                            cmd.Attack = true;
                            c.AiAttackHold = cfg.AiAttackCooldownExtra;
                        }
                    }
                }
                else
                {
                    Steer(c, target.Pos, ref cmd);
                    if (dist > 3.2f && c.Stamina > 2.5f && sim.ActiveRule != RuleType.QuietTime)
                    {
                        cmd.Sprint = true;
                    }
                    else if (dist > 1.5f && dist <= 3.0f && c.HeavyCooldown <= 0f && c.Stamina >= cfg.HeavyStaminaCost + 1f &&
                             sim.ActiveRule != RuleType.QuietTime && sim.ActiveRule != RuleType.PeaceTime &&
                             c.AiAttackHold <= 0f && sim.Rng.Chance(0.002f))
                    {
                        c.Facing = (float)Math.Atan2(to.Y, to.X);
                        cmd.Heavy = true;
                        c.AiAttackHold = 0.3f;
                    }
                    else if (c.AiAttackHold < 0.15f)
                    {
                        c.AiAttackHold = 0.25f;
                    }
                }
                return cmd;
            }

            // M20 glass bottle: AI cats that see a standing bottle walk over and knock it over (humans are never auto-controlled).
            {
                Prop bottle = null;
                float see = cfg.AiVisionRange > 0.1f ? cfg.AiVisionRange : 8f;
                float bestB2 = see * see;
                for (int i = 0; i < sim.Props.Count; i++)
                {
                    Prop bp = sim.Props[i];
                    if (bp.Type != PropType.GlassBottle || !bp.Available || bp.Toppled) continue;
                    float d2 = Vec2.SqrDistance(c.Pos, bp.Pos);
                    if (d2 < bestB2) { bestB2 = d2; bottle = bp; }
                }
                if (bottle != null)
                {
                    float bd = Vec2.Distance(c.Pos, bottle.Pos);
                    float reach = cfg.InteractRange + bottle.Radius - 0.15f;
                    if (bd <= reach)
                    {
                        c.Facing = (float)System.Math.Atan2(bottle.Pos.Y - c.Pos.Y, bottle.Pos.X - c.Pos.X);
                        cmd.Interact = true;
                        return cmd;
                    }
                    Steer(c, bottle.Pos, ref cmd);
                    if (bd > 3.2f && c.Stamina > 2.5f && sim.ActiveRule != RuleType.QuietTime) cmd.Sprint = true;
                    return cmd;
                }
            }

            // ---- Daily activity: explore landmarks, eat from bowls, nap on benches, rummage — AI does more than fight. ----
            if (c.Hp >= c.MaxHp * cfg.BoxAiHideHpRatio)
            {
                if (c.AiActivityCheck <= 0f)
                {
                    c.AiActivityCheck = 3.0f + sim.Rng.NextFloat() * 3.0f;
                    c.AiActivityTargetLandmark = -1;
                    if (sim.Rng.Chance(cfg.AiExploreChance))
                    {
                        int bestLm = -1;
                        float bestLmD = float.MaxValue;
                        for (int lm = 0; lm < Scoring.LandmarkCount; lm++)
                        {
                            if ((c.ExploreMask & (1 << lm)) != 0) continue;
                            float d = Vec2.Distance(c.Pos, Scoring.Landmarks[lm].Pos);
                            if (d < bestLmD) { bestLmD = d; bestLm = lm; }
                        }
                        if (bestLm >= 0)
                        {
                            c.AiActivityTargetLandmark = bestLm;
                            c.AiMoveTarget = sim.ResolveStaticCollision(Arena.ClampToBounds(Scoring.Landmarks[bestLm].Pos, cfg.CatRadius), cfg.CatRadius);
                            c.AiRetargetTimer = 6f;
                        }
                    }
                }
                else
                {
                    c.AiActivityCheck -= dt;
                }

                if (c.AiActivityTargetLandmark >= 0)
                {
                    Scoring.Landmark lm = Scoring.Landmarks[c.AiActivityTargetLandmark];
                    float dl = Vec2.Distance(c.Pos, lm.Pos);
                    if ((c.ExploreMask & (1 << c.AiActivityTargetLandmark)) != 0 || dl < 0.5f)
                    {
                        c.AiActivityTargetLandmark = -1;
                        c.AiRetargetTimer = 0f;
                    }
                    else
                    {
                        Steer(c, c.AiMoveTarget, ref cmd);
                        if (dl > 5f && c.Stamina > 4f && sim.ActiveRule != RuleType.QuietTime) cmd.Sprint = true;
                        return cmd;
                    }
                }

                if (c.Stamina < 4f && c.Hp >= c.MaxHp)
                {
                    Prop bench = sim.FindNearestProp(c.Pos, PropType.Bench, 6f, false);
                    if (bench != null && !sim.IsInActiveRuleZone(bench.Pos, 0.5f))
                    {
                        float d = Vec2.Distance(c.Pos, bench.Pos);
                        if (d <= cfg.InteractRange + bench.Radius) { cmd.Interact = true; return cmd; }
                        Steer(c, bench.Pos, ref cmd);
                        return cmd;
                    }
                }

                if (c.Hp < c.MaxHp - 1f)
                {
                    Prop bowl = sim.FindNearestProp(c.Pos, PropType.FoodBowl, 9f, true);
                    if (bowl == null) bowl = sim.FindNearestProp(c.Pos, PropType.VendingMachine, 7f, true);
                    if (bowl != null && !sim.IsInActiveRuleZone(bowl.Pos, 0.5f))
                    {
                        float d = Vec2.Distance(c.Pos, bowl.Pos);
                        if (d <= cfg.InteractRange + bowl.Radius) { cmd.Interact = true; return cmd; }
                        Steer(c, bowl.Pos, ref cmd);
                        if (d > 4f && c.Stamina > 2f && sim.ActiveRule != RuleType.QuietTime) cmd.Sprint = true;
                        return cmd;
                    }
                }

                if (c.Id % 4 == 0 && c.AiAggroTimer <= 0f && sim.Rng.Chance(0.006f))
                {
                    Prop trash = sim.FindNearestProp(c.Pos, PropType.TrashCan, 4f, true);
                    if (trash != null && !sim.IsInActiveRuleZone(trash.Pos, 0.5f))
                    {
                        float d = Vec2.Distance(c.Pos, trash.Pos);
                        if (d <= cfg.InteractRange + trash.Radius) { cmd.Interact = true; return cmd; }
                        Steer(c, trash.Pos, ref cmd);
                        return cmd;
                    }
                }
            }

            // Utility: low HP -> hide inside a cardboard box.
            if (c.Hp < c.MaxHp * cfg.BoxAiHideHpRatio)
            {
                Prop box = sim.FindNearestProp(c.Pos, PropType.CardboardBox, 8f, true);
                if (box != null)
                {
                    float d = Vec2.Distance(c.Pos, box.Pos);
                    if (d <= cfg.InteractRange + box.Radius)
                    {
                        cmd.Interact = true;
                        return cmd;
                    }
                    Steer(c, box.Pos, ref cmd);
                    if (d < box.Radius + cfg.CatRadius + 0.45f) { cmd.MoveX = 0f; cmd.MoveY = 0f; }
                    if (d > 3.5f && c.Stamina > 2f && sim.ActiveRule != RuleType.QuietTime) cmd.Sprint = true;
                    return cmd;
                }
            }

            // Utility: hungry -> eat fish at the market stall.
            if (c.Hp < c.MaxHp * cfg.AiEatHpRatio)
            {
                Prop stall = sim.FindNearestProp(c.Pos, PropType.FishStall, 9f, true);
                if (stall != null && !sim.IsInActiveRuleZone(stall.Pos, 0.5f))
                {
                    float d = Vec2.Distance(c.Pos, stall.Pos);
                    if (d <= cfg.InteractRange + stall.Radius)
                    {
                        cmd.Interact = true;
                        return cmd;
                    }
                    Steer(c, stall.Pos, ref cmd);
                    if (d > 4f && c.Stamina > 2f && sim.ActiveRule != RuleType.QuietTime) cmd.Sprint = true;
                    return cmd;
                }
            }

            // Utility: catnip nearby when not already excited.
            if (c.CatnipTimer <= 0f)
            {
                Prop nip = sim.FindNearestProp(c.Pos, PropType.Catnip, 3.5f, true);
                if (nip != null && !sim.IsInActiveRuleZone(nip.Pos, 0.5f))
                {
                    float d = Vec2.Distance(c.Pos, nip.Pos);
                    if (d <= cfg.InteractRange + nip.Radius) { cmd.Interact = true; return cmd; }
                    Steer(c, nip.Pos, ref cmd);
                    return cmd;
                }
            }

            // Utility: hurt -> dried fish snack nearby.
            if (c.Hp < c.MaxHp - 1f)
            {
                Prop snack = sim.FindNearestProp(c.Pos, PropType.FishSnack, 4f, true);
                if (snack != null && !sim.IsInActiveRuleZone(snack.Pos, 0.5f))
                {
                    float d = Vec2.Distance(c.Pos, snack.Pos);
                    if (d <= cfg.InteractRange + snack.Radius) { cmd.Interact = true; return cmd; }
                    Steer(c, snack.Pos, ref cmd);
                    return cmd;
                }
            }

            // Utility: sharpen claws when a post is close and no buff is active.
            if (c.BuffClawsCount <= 0)
            {
                Prop post = sim.FindNearestProp(c.Pos, PropType.ScratchPost, 4.5f, false);
                if (post != null && !sim.IsInActiveRuleZone(post.Pos, 0.5f))
                {
                    float d = Vec2.Distance(c.Pos, post.Pos);
                    if (d <= cfg.InteractRange + post.Radius)
                    {
                        cmd.Interact = true;
                        return cmd;
                    }
                    Steer(c, post.Pos, ref cmd);
                    return cmd;
                }
            }

            // Utility: play with a nearby frisbee (picks it up and throws it onward).
            {
                Prop fris = sim.FindNearestProp(c.Pos, PropType.Frisbee, 6f, true);
                if (fris != null && !sim.IsInActiveRuleZone(fris.Pos, 0.5f))
                {
                    float d = Vec2.Distance(c.Pos, fris.Pos);
                    if (d <= cfg.InteractRange + fris.Radius) { cmd.Interact = true; return cmd; }
                    Steer(c, fris.Pos, ref cmd);
                    return cmd;
                }
            }

            // Utility: pick up a bell lying nearby (to pass around).
            {
                Prop bell = sim.FindNearestProp(c.Pos, PropType.Bell, 5f, true);
                if (bell != null && !sim.IsInActiveRuleZone(bell.Pos, 0.5f))
                {
                    float d = Vec2.Distance(c.Pos, bell.Pos);
                    if (d <= cfg.InteractRange + bell.Radius) { cmd.Interact = true; return cmd; }
                    Steer(c, bell.Pos, ref cmd);
                    return cmd;
                }
            }

            // Wander with human-like idle pauses.
            if ((c.AiRetargetTimer <= 0f || Vec2.Distance(c.Pos, c.AiMoveTarget) < 0.6f) && sim.Rng.Chance(cfg.AiIdleChance))
            {
                c.AiRetargetTimer = 1.5f + sim.Rng.NextFloat() * 2f;
                c.AiIdleTimer = 0.7f + sim.Rng.NextFloat() * 1.1f;
                return cmd;
            }
            Wander(sim, c, cfg, dt, ref cmd);
            return cmd;
        }

        private static void Wander(Simulation sim, Cat c, MatchConfig cfg, float dt, ref InputCommand cmd)
        {
            if (c.AiRetargetTimer > 0f) c.AiRetargetTimer -= dt;
            // Moving cars hurt under-car hiders at any time of day, so AI keeps clear of the ring road while wandering.
            if (Arena.DistanceToLoop(c.AiMoveTarget) < 3.0f) c.AiRetargetTimer = 0f;
            if (c.AiRetargetTimer <= 0f || Vec2.Distance(c.Pos, c.AiMoveTarget) < 0.6f)
            {
                Vec2 cand = c.AiMoveTarget;
                bool found = false;
                for (int attempt = 0; attempt < 8; attempt++)
                {
                    float ang = sim.Rng.Range(0f, (float)(Math.PI * 2.0));
                    float radius = sim.Rng.Range(2f, cfg.AiWanderRadius);
                    cand = c.Pos + new Vec2((float)Math.Cos(ang), (float)Math.Sin(ang)) * radius;
                    cand = sim.ResolveStaticCollision(Arena.ClampToBounds(cand, cfg.CatRadius), cfg.CatRadius);
                    if (Vec2.Distance(cand, c.Pos) < 1f) continue;
                    if (sim.IsNearSolidProp(cand, cfg.CatRadius + 0.15f)) continue;
                    if (Arena.DistanceToLoop(cand) < 2.8f) continue;
                    found = true;
                    break;
                }
                if (!found)
                {
                    for (int attempt = 0; attempt < 12; attempt++)
                    {
                        cand = Arena.RandomWalkable(ref sim.Rng, cfg.CatRadius + 0.3f, c.Pos.X, c.Pos.Y, true, 1.2f);
                        if (sim.IsNearSolidProp(cand, cfg.CatRadius + 0.15f)) continue;
                        if (Arena.DistanceToLoop(cand) >= 2.8f) break;
                    }
                }
                c.AiMoveTarget = cand;
                c.AiRetargetTimer = 2.5f + sim.Rng.NextFloat() * 3.5f;
            }
            Steer(c, c.AiMoveTarget, ref cmd);
            float d = Vec2.Distance(c.Pos, c.AiMoveTarget);
            if (d > 4f && c.Stamina > 5f && sim.ActiveRule != RuleType.QuietTime) cmd.Sprint = true;
        }

        private static Cat FindPassTarget(Simulation sim, Cat c, MatchConfig cfg)
        {
            Vec2 fdir = new Vec2((float)Math.Cos(c.Facing), (float)Math.Sin(c.Facing));
            Cat best = null;
            float bestD = cfg.BellPassRange;
            for (int i = 0; i < sim.Cats.Count; i++)
            {
                Cat t = sim.Cats[i];
                if (t == c || t.Dead || t.IsHidden || t.State == CatState.PlayDead || t.State == CatState.Perch) continue;
                if (t.Carry == CarryKind.Bell) continue;
                Vec2 d = t.Pos - c.Pos;
                float dist = d.Length;
                if (dist > bestD || dist < 1e-3f) continue;
                if (Vec2.Dot(fdir, d / dist) < -0.1f) continue;
                bestD = dist;
                best = t;
            }
            return best;
        }

        private static void SetAggro(Cat c, Cat target, float duration)
        {
            c.AiAggroTargetId = target.Id;
            c.AiAggroTimer = duration;
            c.AiAttackHold = 0.25f;
        }

        private static void Steer(Cat c, Vec2 waypoint, ref InputCommand cmd)
        {
            Vec2 d = waypoint - c.Pos;
            float len = d.Length;
            if (len < 1e-3f)
            {
                cmd.MoveX = 0f;
                cmd.MoveY = 0f;
                return;
            }
            cmd.MoveX = d.X / len;
            cmd.MoveY = d.Y / len;
        }
    }
}

namespace LaoWu.Core
{
    /// <summary>All tunable match parameters in one place (rescaled: HP 10 = 5 hearts x 2, stamina 10).</summary>
    public sealed class MatchConfig
    {
        // Population
        public int HumanPlayers = 1;
        public int AiCount = 12;
        public float AiMultiplier = 12f;
        public bool AutoAiCount = false;

        // Clock
        public float MatchDuration = 600f;
        public float TickSeconds = 1f / 30f;
        public float StartCountdown = 0f;
        public int Seed = 20261218;

        // Mode
        public bool PracticeMode = true;

        // Cat stats
        public float CatRadius = 0.35f;
        public float CatSpeed = 3.2f;
        public float QuietTimeSpeedFactor = 0.42f;
        public float CatMaxHp = 10f;
        public float AttackDamage = 2f;
        public float AttackRange = 1.60f;
        public float AttackHalfAngleCos = 0.26f;
        public float AttackCooldown = 0.55f;
        public float AttackKnockback = 3.0f;
        public float KnockbackDecay = 7.5f;
        public float MarkedDamageBonus = 1.5f;
        public float HitSelfCost = 0f;         // attacker no longer loses HP when clawing someone (kept at 0)
        public float InvulnDuration = 0.45f;   // short invulnerability after being hit

        // Stamina & sprint
        public float StaminaMax = 10f;
        public float SprintSpeedFactor = 1.35f;
        public float SprintDrainPerSec = 1.4f;
        public float StaminaRegenIdle = 1.0f;
        public float StaminaRegenGroomFactor = 2.0f; // grooming recovers x2
        public float ChewDuration = 10.0f;     // 10s of idle chewing per +1 HP (self progress bar in HUD)
        public float ChewStaminaCost = 2.0f;
        public float ChewHeal = 1f;

        // Heavy attack (dash-class, 3x walk speed)
        public float HeavyDamage = 4f;
        public float HeavyWindup = 0.12f;
        public float HeavyDashTime = 0.32f;
        public float HeavySpeedFactor = 3.0f;
        public float HeavyKnockback = 6.0f;
        public float HeavyCooldown = 1.3f;
        public float HeavyStaminaCost = 2f;
        public float HeavyHitRadius = 0.95f;
        public float HeavyRecover = 0.08f;
        public float HeavyMaxCharge = 1.0f;       // hold time to reach full charge
        public float HeavyMinCharge = 0.32f;      // release before this = light attack; hold longer = heavy dash

        // Stress reflex (from being hit): short flinch, then runs a random zigzag polyline at the cat's top speed
        public float StressLock = 0.16f;
        public float StressDashDuration = 2.0f;   // upper bound; the dash ends when the polyline finishes
        public float StressDashSpeedFactor = 1.35f; // kept for reference; actual speed = cat's max speed
        public float PuffCooldown = 3f;
        public int StressPathPoints = 5;          // > 3 points, including the start
        public float StressTurnMinDeg = 20f;
        public float StressTurnMaxDeg = 50f;
        public float StressSegMin = 1.3f;
        public float StressSegMax = 1.9f;

        // Hiss "哈！"
        public float HissRadius = 2.8f;
        public float HissLock = 0.20f;
        public float HissCooldown = 2.2f;
        public float HissStressDuration = 0.6f;
        public float HissPush = 2.6f;

        // Yowl "老吴" display
        public float YowlRadius = 10f;
        public float YowlLock = 0.6f;
        public float YowlCooldown = 7f;
        public float StandoffDuration = 3.0f;
        public float StandoffRingMin = 2.3f;
        public float StandoffRingMax = 3.4f;

        // Skills (randomly assigned, hidden until used)
        public float SkillCooldown = 20f;
        public float EarthPalmRange = 4.5f;
        public float EarthPalmDashSpeed = 8.5f;
        public float EarthPalmDashTime = 0.26f;
        public float EarthPalmRadius = 2.6f;
        public float EarthPalmDamage = 2f;
        public float EarthPalmStress = 0.7f;
        public float StegoDuration = 6f;
        public float StegoDamageMult = 1.5f;
        public float StegoSpeedMult = 1.25f;
        public float StegoKnockbackMult = 0.5f;
        public float PlayDeadDuration = 3.0f;
        public float TailWhipRadius = 2.2f;
        public float TailWhipDamage = 2f;
        public float TailWhipKnockback = 5f;
        public float TailWhipStress = 0.4f;

        // Rules
        public float FirstRuleDelay = 8f;
        public float RuleInterval = 11f;
        public float RulePrepTime = 5f;        // 5s preparation warning before a rule becomes active
        public float ProtestDuration = 5f;     // violating a rule: nearby AI gather around and protest (no attack / no forced penalty)
        public float GroomReactionWindow = 4.0f;
        public float GroomDuration = 1.2f;
        public float QuietTimeDuration = 5f;
        public float QuietTimeMoveThreshold = 0.62f;
        public float PeaceTimeDuration = 5f;
        public float RestrictedZoneDuration = 6f;
        public float RestrictedZoneRadius = 3.6f;
        public float ViolationGazeRadius = 12f;
        public float GazeDuration = 2.2f;
        public float MarkedDuration = 8f;
        public float TabooDuration = 7f;
        public float TabooRadius = 2.8f;
        public float ReverseWalkDuration = 5f;
        public float SocialDistanceDuration = 6f;
        public float SocialViolationThreshold = 0.92f;
        public float SocialGrace = 0.30f;
        public float AwayFromPondDuration = 6f;
        public float PondZoneExtra = 3.0f;
        public float NoVandalismDuration = 5f;

        // Reflexes
        public float HideTriggerExtra = 1.7f;
        public float HideDuration = 2.5f;
        public float HideDashSpeed = 13f;
        public float HideCooldown = 4f;
        public float LightTriggerRadius = 7.5f;
        public float LightChaseDuration = 2f;
        public float LightChaseCooldown = 6f;
        public float LightLifetime = 6f;
        public float LightSpawnInterval = 22f;

        // Critters
        public float CritterSpawnInterval = 16f;
        public int CritterMax = 2;
        public float CritterLifetime = 26f;
        public float CritterTriggerRadius = 6.0f;
        public float CritterChaseDuration = 2.5f;
        public float CritterCooldown = 6f;
        public float CritterChaseSpeedFactor = 1.1f;
        public float CritterCatchRadius = 0.5f;
        public float CritterCatchHeal = 1f;
        public float CritterSpeed = 2.0f;

        // Interactive props
        public float BoxHp = 4f;
        public float TrashHp = 2f;
        public float TrashNoiseRadius = 8f;
        public float TrashRespawn = 12f;
        public float BoxRespawn = 20f;
        public float BoxBreakDamage = 1f;
        public float FishRestock = 18f;
        public float EatDuration = 1.2f;
        public float EatHeal = 3f;
        public float SharpenDuration = 1.0f;
        public int SharpAttacks = 3;
        public float SharpDamageMult = 1.5f;
        public float InteractRange = 1.35f;
        public float BoxAiHideHpRatio = 0.45f;
        public float BoxAiHideSeconds = 4.5f;
        public float AiEatHpRatio = 0.70f;
        public float CritterTrashSpawnChance = 0.6f;

        // Carryable bell & pickups
        public float BellCatchWindow = 0.8f;
        public float BellPassRange = 8f;
        public float BellMissDamage = 2f;
        public float BellFlightTime = 0.45f;
        public float BellAiCatchChance = 0.65f;
        public float BellGroundRespawn = 0f;
        public float FishSnackHeal = 2f;
        public float FishSnackRespawn = 25f;
        public float CatnipDuration = 3f;
        public float CatnipSpeedBonus = 1.25f;
        public float CatnipRespawn = 30f;

        // Vehicles / phases
        public float MidPhaseTime = 240f;
        public float LatePhaseTime = 420f;
        public int MovingCars = 5;
        public int ParkedCars = 6;
        public float CarLength = 2.6f;
        public float CarWidth = 1.3f;
        public float CarSpeedEarly = 4.0f;
        public float CarSpeedMid = 7.0f;
        public float CarSpeedLate = 11.0f;
        public float CarUnderDamageFactor = 0.12f; // legacy continuous factor (no longer used)
        public float MovingCarHitDamage = 2f;      // reaching / being under a moving car: instant damage + stress
        public float CarLaunchDelayLate = 12f;

        // AI (human-like, lower attack desire)
        public int MaxCats = 160;
        public float AiVisionRange = 6.0f;
        public float AiMarkedVisionRange = 18f;
        public float AiAttackCooldownExtra = 0.65f;
        public float AiAttackChance = 0.0012f;
        public float AiAggressiveShare = 0.07f;
        public float AiExploreChance = 0.55f;
        public float AiWanderRadius = 6f;
        public float AiIdleChance = 0.25f;

        // Feel: input buffering, attack assist/lunge
        public float InputBufferTime = 0.18f;
        public float AttackAssistRange = 1.9f;
        public float AttackAssistCos = 0.17f;
        public float AttackLungeDistance = 0.45f;
        public float AttackLungeWhiff = 0.22f;
        public float AttackAnimDuration = 0.34f;
        public float HeavyHitAnimDuration = 0.36f;

        // New props & interactions
        public float FoodBowlEatDuration = 1.0f;
        public float FoodBowlHeal = 3f;
        public float FoodBowlRespawn = 22f;
        public float VendingUseDuration = 1.8f;
        public float VendingRespawn = 20f;
        public float VendingHeal = 2f;
        public float PaperBagSpeedFactor = 0.9f;
        public float BagConcealRange = 3.0f;
        public float PaperBagVisionFactor = 0.6f;
        public float LampDarkRadius = 3.2f;
        public float LampVisionFactor = 0.5f;
        public float DarkConcealRange = 2.0f;
        public float PuddleSlowFactor = 0.72f;
        public float RummageDuration = 1.2f;
        public float RummageCooldown = 15f;
        public float RummageHeal = 1f;
        public float RummageCatnipChance = 0.25f;
        public float RummageNoiseRadius = 3.0f;
        public float BenchNapDuration = 2.5f;
        public float BenchStaminaFactor = 2.5f;
        public float TreePerchDuration = 2.5f;
        public float BoxScootSpeed = 0.8f;

        // Rocket & meteor, frisbee, water gun, balloon
        public float RocketLaunchDelay = 3.0f;   // interact -> meteor warning appears at t=1s, impact at t=3s
        public float MeteorWarnTime = 2.0f;
        public float MeteorRadius = 3.0f;
        public float MeteorDamage = 3f;
        public float MeteorKnockback = 5f;
        public float MeteorRespawn = 16f;
        public float FrisbeeThrowRange = 6.0f;
        public float FrisbeeFlightTime = 0.55f;
        public float WaterGunUses = 6f;
        public float WaterGunRange = 4.6f;
        public float WaterGunHalfAngleCos = 0.5f;
        public float WaterGunPush = 3.0f;
        public float WaterGunStartle = 0.45f;
        public float WaterGunWetDuration = 3.0f;
        public float WaterGunWetSlow = 0.82f;
        public float WaterGunRespawn = 25f;
        public float BalloonLureRadius = 8.0f;
        public float BalloonLureDuration = 3.5f;
        public float BalloonRespawn = 22f;
        public float ButtonCooldown = 6f;
        public int MouseSwarmCount = 9;
        public float FirecrackerFuse = 1.5f;
        public float FirecrackerRadius = 2.8f;
        public float FirecrackerDamage = 2f;
        public float FirecrackerKnockback = 4f;
        public float FirecrackerRespawn = 12f;
        public float ShockRadius = 2.8f;
        public float ShockDamage = 2f;
        public float ShockKnockback = 3f;
        public float ShockStun = 0.5f;
        public float ShockRespawn = 10f;

        // Multi-dimensional scoring (hiding / exploration / rules / items / combat)
        public float HideScorePerSecond = 0.6f;
        public int HideScoreCap = 15;
        public float HideNearAiRange = 6f;
        public float HideChaseMemory = 1.5f;
        public int ExploreScorePerLandmark = 2;
        public int RuleScorePerPass = 2;
        public int ItemScoreFirstUse = 1;
        public int ItemScoreConsume = 1;
        public int KillScore = 2;
        public int HideEscapeScore = 2;
        public int HideDetectedPenalty = 1;

        public int ResolveAiCount()
        {
            if (!AutoAiCount) return System.Math.Max(0, System.Math.Min(AiCount, MaxCats - HumanPlayers));
            int n = (int)(HumanPlayers * AiMultiplier + 0.5f);
            if (n < HumanPlayers * 10) n = HumanPlayers * 10;
            if (n > HumanPlayers * 20) n = HumanPlayers * 20;
            if (n > MaxCats - HumanPlayers) n = MaxCats - HumanPlayers;
            return System.Math.Max(0, n);
        }
    }
}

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
        public float ChewDuration = 5.0f;      // 5s of idle chewing per +1 HP (self progress bar in HUD)
        public float ChewStaminaCost = 6.66f;
        public float ChewHeal = 1f;
        public float GroomHoldThreshold = 0.35f; // hold G this long to chew gum for healing; short tap G grooms/naps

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
        public float ProtestDuration = 12f;    // violating a rule: nearby AI follow/protest the violator much longer
        public float GroomReactionWindow = 4.0f;
        public float GroomDuration = 1.2f;
        public float QuietTimeDuration = 5f;
        public float QuietTimeMoveThreshold = 0.62f;
        public float PeaceTimeDuration = 5f;
        public float RestrictedZoneDuration = 6f;
        public float RestrictedZoneRadius = 3.6f;
        public float ViolationGazeRadius = 14f;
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
        public float WaterGunRange = 5.5f;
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

        // M17 zany contraptions
        public float PortalCooldown = 2f;
        public float TrampolineDistance = 5f;
        public float TrampolineStartle = 0.3f;
        public float TrampolineCooldown = 1.2f;
        public float CannonDistance = 8f;
        public float CannonStartle = 0.5f;
        public float CannonCooldown = 1.5f;
        public float BlackHoleRadius = 8f;
        public float BlackHolePullSpeed = 4.2f;
        public float BlackHoleDuration = 1.5f;
        public float BlackHoleBurstRadius = 3.5f;
        public float BlackHoleBurstDamage = 1f;
        public float BlackHoleBurstKnockback = 6f;
        public float BlackHoleCooldown = 15f;
        public float RainCloudRadius = 4.5f;
        public float RainCloudDuration = 4f;
        public float RainCloudLightningDamage = 2f;
        public float RainCloudRespawn = 12f;
        public float GiantFanRange = 6f;
        public float GiantFanHalfAngleCos = 0.4f;
        public float GiantFanPush = 6f;
        public float GiantFanStartle = 0.45f;
        public float GiantFanCooldown = 1.5f;
        public float CatnipBombRadius = 5f;
        public float CatnipBombDuration = 5f;
        public float CatnipBombRespawn = 12f;
        public float YarnBallRange = 8f;
        public float YarnBallHalfWidth = 1.1f;
        public float YarnBallDamage = 2f;
        public float YarnBallKnockback = 5f;
        public float YarnBallCooldown = 2.5f;
        public float UfoRange = 9f;
        public float UfoCooldown = 10f;
        public float UfoStartle = 0.5f;

        // M20 carry / throw / reworked items
        public float InvisibilityDuration = 10f;
        public float InvisibilityTargetRange = 2.2f;
        public float InvisibilityRespawn = 30f;
        public float BananaHp = 2f;
        public float BananaThrowRange = 5f;
        public float BananaFlightTime = 0.45f;
        public float BananaBounceRadius = 2.5f;
        public float BananaBounceSpeed = 1.8f;
        public float BananaSlipRadius = 0.6f;
        public float BananaSlideSpeedFactor = 10f;
        public float BananaRespawn = 18f;
        public float ClothThrowRange = 6f;
        public float ClothFlightTime = 0.45f;
        public float ClothDuration = 20f;
        public float ClothGroomInterval = 4f;
        public float ClothForcedGroomTime = 1f;
        public float ClothFirstGroomDelay = 1.5f;
        public float ClothRespawn = 25f;
        public float WaterGunDamage = 1f;
        public float WaterGunHalfWidth = 0.6f;
        public float WaterGunCooldown = 0.4f;
        public float FirecrackerThrowRange = 5f;
        public float FirecrackerThrowFlight = 0.5f;
        public float BouncyThrowMin = 4f;
        public float BouncyThrowMax = 6f;
        public float BouncyThrowFlight = 0.55f;
        public float BouncyGlueRange = 2.5f;
        public float BouncyGlueFlight = 0.35f;
        public float BouncyGlueRespawn = 25f;
        public float BlackHoleSuctionDuration = 8f;
        public float BlackHolePullMin = 0.8f;
        public float BlackHolePullMax = 5.5f;
        public float BlackHoleSpawnChance = 0.4f;
        public float TrampolineAirTime = 1.5f;
        public float TrampolineAirHeight = 3.2f;
        public float TrampolineAirDistance = 5f;
        public float TrampolineRespawn = 12f;
        public float TrampolineVisionFactor = 1.6f;
        public float GiantRatMaxHp = 30f;
        public float KnifeSpinRadius = 2.0f;
        public float KnifeSpinDamage = 2f;
        public float KnifeSpinPeriod = 0.5f;
        public float KnifeStaminaDrain = 2.5f;
        public float KnifeMoveFactor = 0.5f;
        public float KnifeRespawn = 30f;
        public float RadarRange = 30f;
        public float SkateSpeedFactor = 2f;
        public float SkateSteerRate = 2.0f;
        public float SkateMomentumCap = 1.25f;
        public float SkateDurability = 8f;
        public float SkateDrainPerSec = 1f;
        public float SkateJamDamage = 1f;
        public float SkateRespawn = 20f;
        public float SkateMagnetRange = 3.0f;
        public int RuleViolationPenalty = 1; // 0 cancel rules, 1 default protest, 2 attacked, 3 flash
        public float ViolationAttackDuration = 10f;
        public float ViolationFlashDuration = 10f;
        public float GlassBottleRespawn = 25f;

        // M19 weird rules, ocean feast and relocating props
        public float RhythmBeatInterval = 0.55f;
        public int RhythmNotes = 10;
        public float RhythmHitWindow = 0.19f;
        public float RhythmPassRatio = 0.8f;
        public float BouncyRuleDuration = 8f;
        public int BouncyPropCount = 10;
        public float BouncyLaunchDistance = 5f;
        public float BouncyStartle = 0.4f;
        public float IceDuration = 12f;
        public float IceRadius = 6.5f;
        public float IceSteerRate = 2.2f;
        public float IceMomentumCap = 1.3f;
        public float FishFeastSpeed = 2.3f;
        public float FishFeastCarryTime = 1.6f;
        public float FishFeastThrowDistance = 3.5f;
        public float FishFeastThrowSpeed = 14f;
        public float FishFeastLifetime = 26f;
        public int FishFeastCount = 12;

        // Match settings (menu): AI aggression / time flow / map events
        public int AiAggressionMode = 2;   // 0 none, 1 passive only, 2 default, 3 strong
        public int TimeFlowMode = 0;       // 0 default, 1 x1.5, 2 frozen day, 3 hold midnight
        public int MapEventMode = 0;       // 0 default (late-game), 1 more dangerous, -1 disabled (tests)
        public bool RandomProps = true;    // each match spawns a random subset of the 164 layout props
        public float PropKeepChance = 0.10f;

        // Late-game large-scale map events
        public float TrainSpeed = 44f;
        public float TrainWarnTime = 2.8f;
        public float TrainLength = 12f;
        public float TrainHalfWidth = 1.9f;
        public float TrainDamage = 4f;
        public int TrainWreckCars = 4;
        public float GiantRatSpeed = 3.9f;
        public float GiantRatRadius = 0.95f;
        public float GiantRatLifetime = 26f;
        public float TornadoRadius = 8f;
        public float TornadoDuration = 12f;
        public float TornadoSpeed = 2.0f;
        public float TornadoWarn = 1.6f;
        public int MeteorShowerCount = 6;
        public float MeteorShowerWarn = 1.3f;

        public float EffectiveAiAttackChance()
        {
            if (AiAggressionMode <= 1) return 0f;
            if (AiAggressionMode >= 3) return AiAttackChance * 4.5f;
            return AiAttackChance;
        }

        public float EffectiveAiAggressiveShare()
        {
            if (AiAggressionMode <= 1) return 0f;
            if (AiAggressionMode >= 3) return System.Math.Min(0.4f, AiAggressiveShare * 3f);
            return AiAggressiveShare;
        }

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

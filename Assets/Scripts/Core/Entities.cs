using System;
using System.Collections.Generic;

namespace LaoWu.Core
{
    /// <summary>One tick of player/AI intent. Move components are in [-1, 1].</summary>
    public struct InputCommand
    {
        public float MoveX;
        public float MoveY;
        public bool Attack;
        public bool Interact;
        public bool Sprint;
        public bool Heavy;
        public bool Hiss;
        public bool Yowl;
        public bool Skill;
        public bool Groom;   // dedicated groom / nap key (G) so it never clashes with interact (E)

        public float Magnitude => (float)Math.Sqrt(MoveX * MoveX + MoveY * MoveY);
    }

    public sealed class Cat
    {
        public int Id;
        public CatKind Kind;
        public int PlayerSlot = -1;
        public string Name = "";
        public int ColorIndex;
        public Personality Personality;
        public int CoatPattern;

        public Vec2 Pos;
        public Vec2 Vel;
        public float Facing;
        public float Hp;
        public float MaxHp;
        public bool Dead;
        public int KillerId = -1;
        public int Kills;

        public float AttackCooldown;
        public float AttackAnimTimer;
        public float HitFlashTimer;

        // State machine
        public CatState State;
        public float StateTimer;
        public BusyKind Busy = BusyKind.None;
        public int BusyPropId = -1;

        // Reflex
        public ReflexType Reflex;
        public float ReflexTimer;
        public int ReflexVehicleId = -1;
        public int ReflexLightId = -1;
        public int ReflexCritterId = -1;
        public int UnderVehicleId = -1;
        public int UnderBoxId = -1;
        public float HideCooldown;
        public float PuffCooldown;
        public float LightCooldown;
        public float CritterCooldown;

        // Combat extras
        public float InvulnTimer;
        public float CarDamageAccum;
        public float StressDashTimer;
        public Vec2 StressDir;
        public Vec2[] StressPath;       // pre-planned zigzag escape polyline (>3 points, 20-50 degree turns)
        public int StressPathIndex;

        // Stamina / sprint / chewing
        public float Stamina;
        public float ChewTimer;
        public bool IsSprinting;
        public float GroomHoldTimer;
        public bool GroomPressActive;
        public bool GroomLongFired;

        // Heavy attack
        public float HeavyCooldown;
        public float HeavyWindup;
        public float HeavyDashTimer;
        public float HeavyRecover;
        public bool HeavyHitDone;
        public bool HeavyCharging;      // holding the heavy key to charge; releasing triggers the dash
        public float HeavyChargeTimer;  // 0..HeavyMaxCharge

        // Hiss / yowl
        public float HissCooldown;
        public float HissTimer;
        public float YowlCooldown;
        public float YowlTimer;

        // Skills
        public SkillType Skill;
        public float SkillCooldown;
        public float StegoTimer;
        public float PlayDeadTimer;
        public float SkillAnimTimer;
        public float PalmDashTimer;
        public Vec2 PalmDashDir;
        public int PalmTargetId = -1;

        // Carry items
        public CarryKind Carry;
        public int CarryPropId = -1;
        public int IncomingBellPropId = -1;
        public float BellCatchTimer;
        public bool AiWillCatch;

        // Pickup buffs
        public float CatnipTimer;

        // Rule duty
        public bool GroomDutyActive;
        public float GroomDutyTimer;
        public float ProtestTimer;   // recently caught breaking a rule: nearby AI gather and protest (no forced penalty)

        // Water gun soak (slows movement briefly)
        public float WetTimer;
        // Balloon distraction (AI walks over to look, ignores targets for a moment)
        public float AiDistractTimer;
        public Vec2 AiDistractPos;

        // Gaze / marked
        public float GazeTimer;
        public int GazeTargetId = -1;
        public float MarkedTimer;
        public float CloseViolationTimer;
        public float BoxLatchTimer;

        // Item buffs
        public int BuffClawsCount;
        public bool WearingBag;      // paper bag on head (camouflage)
        public int PerchPropId = -1; // tree being perched in
        public bool InDarkZone;      // inside a switched-off lamp radius
        public bool InPuddle;        // standing in a puddle (slowed)

        // Activity / scoring
        public int ScoreExplore;
        public int ScoreHide;
        public int ScoreRules;
        public int ScoreItems;
        public int ScoreCombat;
        public int ExploreMask;      // 8 landmark bits
        public ulong ItemMask;       // interaction codex bits
        // Rhythm mini-rule / ice sliding
        public int RhythmHits;
        public int RhythmMisses;
        public int RhythmBeatIndex;
        public Vec2 SlideVel;        // ice/skateboard momentum (host simulation only)

        // M20 mouth-carry tools & status effects
        public float ToolCooldown;
        public float InvisTimer;
        public bool BalloonShield;
        public int BalloonPropId = -1;
        public float ClothTimer;
        public float ClothGroomTimer;
        public float GlowTimer;
        public float AirTimer;
        public float AirDuration;
        public Vec2 AirStart;
        public Vec2 AirEnd;
        public bool KnifeSpinning;
        public float KnifeSpinTimer;
        public float KnifeSpinTick;
        public bool SkateRiding;
        public int SkatePropId = -1;
        public float SkateDurability;
        public float SkateDurabilityMax;
        public float BananaSlipTimer;
        public Vec2 BananaSlipDir;
        public float BananaCooldown;
        public float HideAccum;
        public float WasChasedTimer;
        public bool HideDetectedFlag;
        public int ScoreTotal => ScoreExplore + ScoreHide + ScoreRules + ScoreItems + ScoreCombat;
        public int ScoreTotalMirror = -1; // network client: server-computed total (>=0 when mirrored)
        public bool IsStealthActive { get; internal set; }

        // Input buffering & attack lunge (humans)
        public float BufAttack;
        public float BufHeavy;
        public float BufInteract;
        public float BufHiss;
        public float BufYowl;
        public float BufSkill;
        public float BufGroom;
        public bool PrevAttack;
        public bool PrevHeavy;
        public bool PrevInteract;
        public bool PrevHiss;
        public bool PrevYowl;
        public bool PrevSkill;
        public bool PrevGroom;
        public float AttackLungeTimer;

        // AI daily activity
        public float AiActivityTimer;
        public int AiActivityTargetLandmark = -1;
        public float AiActivityCheck;

        // AI scratch
        public Vec2 AiMoveTarget;
        public float AiRetargetTimer;
        public int AiAggroTargetId = -1;
        public float AiAggroTimer;
        public float AiAttackHold;
        public float AiGroomDelay;
        public float AiStuckTimer;
        public float AiWanderTimer;
        public float AiThinkTimer;
        public float AiIdleTimer;
        public int AiStandoffTargetId = -1;
        public float AiStandoffTimer;
        public float AiBellDecisionTimer;
        public float AiSkillDelay;

        public InputCommand Input;
        public bool WantAttack;
        public int LastViolatedInstance = -1;

        public bool IsHidden => UnderVehicleId >= 0 || UnderBoxId >= 0;
        public bool IsHuman => Kind == CatKind.Human;
        public bool IsAlive => !Dead;
        public bool IsControlLocked => State != CatState.Normal;
        public bool IsUntargetable => IsHidden || Dead || State == CatState.PlayDead || State == CatState.Perch || State == CatState.Airborne;
        public bool IsAirborne => State == CatState.Airborne;
        public bool IsInvisible => InvisTimer > 0f;
        public bool IsCarryingProp => Carry == CarryKind.Prop;
    }

    public sealed class Vehicle
    {
        public int Id;
        public bool Parked;
        public float RouteDist;
        public Vec2 Pos;
        public Vec2 Dir;
        public float Speed;
        public float Length;
        public float Width;
        public float LaunchDelay;
        public bool Launched;
        public bool Wrecked;   // smashed by the train: static obstacle on the road
    }

    public sealed class LightSpot
    {
        public int Id;
        public Vec2 Pos;
        public Vec2 Vel;
        public float Timer;
        public bool Active;
    }

    public sealed class Prop
    {
        public int Id;
        public PropType Type;
        public Vec2 Pos;
        public float Radius;
        public float Hp;
        public float MaxHp;
        public bool Available = true;  // fish stock / box usable / pickup on ground / bell on ground
        public bool Toppled;
        public bool Broken;
        public float Timer;
        public int OccupantId = -1;

        // Bell dynamic state
        public bool InFlight;
        public Vec2 FlyFrom;
        public Vec2 FlyTo;
        public float FlyTimer;
        public float FlyDuration;
        public int ThrowerId = -1;
        public int TargetId = -1;
        public int CarrierId = -1;
        public bool On = true;        // lamp post lit state (synced via state bit 3)
        public bool Bouncy;           // rule "弹力极强"/bouncy glue: using it makes the prop itself bounce away
        public bool Respawning;       // used up and hidden, waiting to reappear at a random spot
        public bool Carried;          // held in a cat's mouth (synced via state bit 6)
        public bool BounceActive;     // banana peel bouncing on the ground
        public Vec2 BounceOrigin;
        public float BounceTime;
        public float BounceAngle;

        public static bool IsRelocatingType(PropType t)
        {
            return t == PropType.FishSnack || t == PropType.Catnip || t == PropType.FoodBowl ||
                   t == PropType.WaterGun || t == PropType.Balloon || t == PropType.MysteryButton ||
                   t == PropType.Firecracker || t == PropType.ShockBox || t == PropType.Rocket ||
                   t == PropType.InvisibilityCloak || t == PropType.BananaPeel || t == PropType.ClothStrip ||
                   t == PropType.BouncyGlue || t == PropType.LongKnife || t == PropType.Radar ||
                   t == PropType.Skateboard || t == PropType.Trampoline || t == PropType.GlassBottle;
        }

        public static bool IsCarryableType(PropType t)
        {
            return t == PropType.Bell ||
                   t == PropType.WaterGun || t == PropType.Balloon || t == PropType.Firecracker ||
                   t == PropType.InvisibilityCloak || t == PropType.BananaPeel || t == PropType.ClothStrip ||
                   t == PropType.BouncyGlue || t == PropType.LongKnife || t == PropType.Radar ||
                   t == PropType.Skateboard;
        }

        public bool BlocksMovement =>
            !Broken &&
            (Type == PropType.CardboardBox || Type == PropType.TrashCan || Type == PropType.FishStall ||
             Type == PropType.ScratchPost || Type == PropType.Pond || Type == PropType.Tree ||
             Type == PropType.Bench || Type == PropType.VendingMachine ||
             Type == PropType.Rocket || Type == PropType.ShockBox ||
             Type == PropType.Trampoline || Type == PropType.Cannon ||
             Type == PropType.GiantFan || Type == PropType.YarnBall);

        public bool IsInteractable =>
            (Type == PropType.CardboardBox && !Broken) ||
            Type == PropType.FishStall ||
            Type == PropType.ScratchPost ||
            (Type == PropType.Bell && Available && CarrierId < 0 && !InFlight) ||
            (Type == PropType.FishSnack && Available) ||
            (Type == PropType.Catnip && Available) ||
            (Type == PropType.FoodBowl && Available) ||
            (Type == PropType.VendingMachine && Available) ||
            (Type == PropType.PaperBag && Available) ||
            Type == PropType.LampPost ||
            Type == PropType.Bench ||
            Type == PropType.Tree ||
            (Type == PropType.TrashCan && !Toppled) ||
            (Type == PropType.Rocket && Available) ||
            (Type == PropType.Frisbee && Available && !InFlight) ||
            (Type == PropType.WaterGun && Available && Hp > 0f) ||
            (Type == PropType.Balloon && Available) ||
            (Type == PropType.MysteryButton && Available) ||
            (Type == PropType.Firecracker && Available && !On) ||
            (Type == PropType.ShockBox && Available) ||
            (Type == PropType.Portal && Available) ||
            (Type == PropType.Trampoline && Available) ||
            (Type == PropType.Cannon && Available) ||
            (Type == PropType.BlackHole && Available && !On) ||
            (Type == PropType.RainCloud && Available && !On) ||
            (Type == PropType.GiantFan && Available) ||
            (Type == PropType.CatnipBomb && Available) ||
            (Type == PropType.YarnBall && Available) ||
            (Type == PropType.Ufo && Available) ||
            (Type == PropType.GlassBottle && Available && !Toppled) ||
            (IsCarryableType(Type) && Type != PropType.Bell && Available && CarrierId < 0 && !Carried && !InFlight && !Respawning);

        /// <summary>True for props that are interactive and should show the white outline + prompt.</summary>
        public static bool IsInteractiveType(PropType t)
        {
            return t == PropType.CardboardBox || t == PropType.TrashCan || t == PropType.FishStall ||
                   t == PropType.ScratchPost || t == PropType.Tree || t == PropType.Bench ||
                   t == PropType.Bell || t == PropType.FishSnack || t == PropType.Catnip ||
                   t == PropType.FoodBowl || t == PropType.VendingMachine || t == PropType.PaperBag ||
                   t == PropType.LampPost || t == PropType.Rocket || t == PropType.Frisbee ||
                   t == PropType.WaterGun || t == PropType.Balloon ||
                   t == PropType.MysteryButton || t == PropType.Firecracker || t == PropType.ShockBox ||
                   t == PropType.Portal || t == PropType.Trampoline || t == PropType.Cannon ||
                   t == PropType.BlackHole || t == PropType.RainCloud || t == PropType.GiantFan ||
                   t == PropType.CatnipBomb || t == PropType.YarnBall || t == PropType.Ufo ||
                   t == PropType.InvisibilityCloak || t == PropType.BananaPeel || t == PropType.ClothStrip ||
                   t == PropType.BouncyGlue || t == PropType.LongKnife || t == PropType.Radar ||
                   t == PropType.Skateboard || t == PropType.GlassBottle;
        }
    }

    public sealed class Critter
    {
        public int Id;
        public CritterKind Kind;
        public Vec2 Pos;
        public Vec2 Vel;
        public float Facing;
        public float Lifetime;
        public float WanderTimer;
        public float AttackTimer;
        public Vec2[] Path;       // walking fish route (host-only)
        public int PathIndex;
        public float CarryTimer;
        public int CarryCatId = -1;
        public float Hp;
        public float MaxHp;
        public int LastBittenId = -1; // giant rat retargets to a different cat after each hit
        public bool Active = true;
    }

    public struct GameEvent
    {
        public int Seq;
        public float Time;
        public SimEventKind Kind;
        public string Text;
        public int CatId;
        public int OtherCatId;
        public RuleType Rule;
    }

    public sealed class MatchResult
    {
        public bool Ended;
        public EndReason Reason;
        public int WinnerCatId = -1;
        public string WinnerName = "";
        public string Text = "";
        public bool IsDraw;
    }
}

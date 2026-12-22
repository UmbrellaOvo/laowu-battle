using System;
using System.Collections.Generic;
using System.IO;
using LaoWu.Core.Net;

namespace LaoWu.Core
{
    /// <summary>
    /// Client-side match view built from the host's snapshots. Not simulated locally:
    /// the host is authoritative, so this only stores the latest decoded state.
    /// </summary>
    public sealed class ClientState : IMatchView
    {
        public MatchConfig Config { get; private set; }
        public List<Cat> Cats { get; } = new List<Cat>();
        public List<Vehicle> Vehicles { get; } = new List<Vehicle>();
        public List<LightSpot> Lights { get; } = new List<LightSpot>();
        public List<Prop> Props { get; } = new List<Prop>();
        public List<Critter> Critters { get; } = new List<Critter>();
        public List<GameEvent> Events { get; } = new List<GameEvent>();
        public MatchResult Result { get; } = new MatchResult();

        public float Time { get; private set; }
        public int Tick { get; private set; }
        public RuleType ActiveRule { get; private set; }
        public RuleCategory ActiveRuleCategory => Simulation.RuleCategoryOf(ActiveRule);
        public RuleType PendingRule { get; private set; }
        public float RulePrepLeft { get; private set; }
        public Vec2 MeteorPos { get; private set; }
        public float MeteorTimer { get; private set; }
        public float MeteorFxTimer { get; private set; }
        public MapEventKind MapEvent { get; private set; }
        public Vec2 MapEventPos { get; private set; }
        public Vec2 MapEventTarget { get; private set; }
        public float MapEventTimer { get; private set; }
        public float MapEventWarn { get; private set; }
        public ulong BuildingDownMask { get; private set; }
        public int RuleTabooCatId { get; private set; } = -1;
        public float RuleTimeLeft { get; private set; }
        public float RuleDuration { get; private set; }
        public Vec2 RuleZoneCenter { get; private set; }
        public float RuleZoneRadius { get; private set; }

        public float LastSnapshotLocalTime;
        public bool HasSnapshot;

        private Vec2[] _prevCatPos;
        private Vec2[] _prevVehPos;

        public float TimeRemaining => Math.Max(0f, Config.MatchDuration - Time);

        public GamePhase Phase
        {
            get
            {
                if (Time >= Config.LatePhaseTime) return GamePhase.Late;
                if (Time >= Config.MidPhaseTime) return GamePhase.Mid;
                return GamePhase.Early;
            }
        }

        public Vec2 GetPrevCatPos(int index)
        {
            if (index < 0 || index >= Cats.Count) return Vec2.Zero;
            if (_prevCatPos == null || index >= _prevCatPos.Length) return Cats[index].Pos;
            return _prevCatPos[index];
        }

        public Vec2 GetPrevVehiclePos(int index)
        {
            if (index < 0 || index >= Vehicles.Count) return Vec2.Zero;
            if (_prevVehPos == null || index >= _prevVehPos.Length) return Vehicles[index].Pos;
            return _prevVehPos[index];
        }

        public void Init(MatchConfig cfg, List<CatMeta> metas, List<PropMeta> propMetas, int localSlot, int localSkill)
        {
            Config = cfg;
            Cats.Clear();
            for (int i = 0; i < metas.Count; i++)
            {
                CatMeta m = metas[i];
                Cats.Add(new Cat
                {
                    Id = i,
                    Kind = m.Kind,
                    PlayerSlot = m.PlayerSlot,
                    Name = m.Name ?? "",
                    ColorIndex = m.ColorIndex,
                    CoatPattern = m.CoatPattern,
                    MaxHp = cfg.CatMaxHp,
                    Hp = cfg.CatMaxHp,
                    Stamina = cfg.StaminaMax,
                    Pos = Vec2.Zero,
                    Facing = (float)(Math.PI * 0.5)
                });
            }
            for (int i = 0; i < Cats.Count; i++)
            {
                if (Cats[i].IsHuman && Cats[i].PlayerSlot == localSlot)
                {
                    Cats[i].Skill = (SkillType)localSkill;
                    break;
                }
            }
            _prevCatPos = new Vec2[Cats.Count];

            Vehicles.Clear();
            int moving = Math.Max(1, cfg.MovingCars);
            int parked = Math.Max(0, cfg.ParkedCars);
            for (int i = 0; i < moving + parked; i++)
            {
                Vehicles.Add(new Vehicle
                {
                    Id = i,
                    Parked = i >= moving,
                    Length = cfg.CarLength,
                    Width = cfg.CarWidth,
                    Dir = new Vec2(1f, 0f)
                });
            }
            _prevVehPos = new Vec2[Vehicles.Count];

            Props.Clear();
            if (propMetas != null)
            {
                for (int i = 0; i < propMetas.Count; i++)
                {
                    PropMeta m = propMetas[i];
                    Props.Add(new Prop
                    {
                        Id = i,
                        Type = m.Type,
                        Pos = m.Pos,
                        Radius = m.Radius,
                        MaxHp = 1f,
                        Hp = 1f,
                        Available = true
                    });
                }
            }
            Critters.Clear();
            Lights.Clear();
            Events.Clear();
            HasSnapshot = false;
            RuleTabooCatId = -1;
            PendingRule = RuleType.None;
            RulePrepLeft = 0f;
            MeteorTimer = 0f;
            MeteorFxTimer = 0f;
        }

        public void ApplySnapshot(byte[] payload)
        {
            using (var r = new BinaryReader(new MemoryStream(payload)))
            {
                Tick = r.ReadInt32();
                Time = r.ReadSingle();
                ActiveRule = (RuleType)r.ReadByte();
                RuleTimeLeft = r.ReadSingle();
                RuleDuration = r.ReadSingle();
                float zx = r.ReadSingle();
                float zy = r.ReadSingle();
                RuleZoneCenter = new Vec2(zx, zy);
                RuleZoneRadius = r.ReadSingle();
                RuleTabooCatId = r.ReadSByte();
                PendingRule = (RuleType)r.ReadByte();
                RulePrepLeft = r.ReadSingle();
                float mx = r.ReadSingle();
                float my = r.ReadSingle();
                MeteorPos = new Vec2(mx, my);
                MeteorTimer = r.ReadSingle();
                MeteorFxTimer = r.ReadSingle();
                MapEvent = (MapEventKind)r.ReadByte();
                float ex = r.ReadSingle();
                float ey = r.ReadSingle();
                float tx = r.ReadSingle();
                float ty = r.ReadSingle();
                MapEventPos = new Vec2(ex, ey);
                MapEventTarget = new Vec2(tx, ty);
                MapEventTimer = r.ReadSingle();
                MapEventWarn = r.ReadSingle();
                BuildingDownMask = r.ReadUInt64();

                int catCount = r.ReadUInt16();
                if (catCount != Cats.Count) return;
                for (int i = 0; i < catCount; i++)
                {
                    Cat c = Cats[i];
                    _prevCatPos[i] = c.Pos;
                    float x = r.ReadSingle();
                    float y = r.ReadSingle();
                    short fa = r.ReadInt16();
                    byte hp = r.ReadByte();
                    byte flags = r.ReadByte();
                    byte stateTimer = r.ReadByte();
                    byte markedTimer = r.ReadByte();
                    byte gazeTimer = r.ReadByte();
                    sbyte gazeTarget = r.ReadSByte();
                    byte reflexTimer = r.ReadByte();
                    byte busy = r.ReadByte();
                    byte kills = r.ReadByte();
                    byte claws = r.ReadByte();
                    byte stamina = r.ReadByte();
                    byte skillCd = r.ReadByte();
                    byte misc = r.ReadByte();
                    byte scoreTotal = r.ReadByte();
                    byte scoreHide = r.ReadByte();
                    byte scoreExplore = r.ReadByte();
                    byte scoreRules = r.ReadByte();
                    byte scoreItems = r.ReadByte();
                    byte scoreCombat = r.ReadByte();
                    byte exploreMask = r.ReadByte();
                    ulong itemMask = r.ReadUInt64();
                    byte ext = r.ReadByte();
                    byte chewByte = r.ReadByte();
                    byte rhythmHits = r.ReadByte();
                    byte rhythmMisses = r.ReadByte();
                    byte carriedPropId = r.ReadByte();
                    byte invisByte = r.ReadByte();
                    byte clothByte = r.ReadByte();
                    byte clothGroomByte = r.ReadByte();
                    byte airByte = r.ReadByte();
                    byte glowByte = r.ReadByte();
                    byte skateByte = r.ReadByte();
                    byte ext2 = r.ReadByte();

                    c.Pos = new Vec2(x, y);
                    c.Facing = fa * (float)Math.PI / 10000f;
                    c.Hp = hp;
                    c.Dead = (flags & 1) != 0;
                    bool hidden = (flags & 2) != 0;
                    bool inBox = (flags & 4) != 0;
                    bool action = (flags & 8) != 0;
                    int reflex = (flags >> 4) & 7;
                    c.AttackAnimTimer = (flags & 128) != 0 ? 0.12f : 0f;
                    c.UnderVehicleId = hidden && !inBox ? 0 : -1;
                    c.UnderBoxId = inBox ? 0 : -1;
                    c.Busy = (BusyKind)busy;
                    bool playDead = (misc & 4) != 0;
                    bool onTree = (ext & 2) != 0;
                    if (playDead) c.State = CatState.PlayDead;
                    else if (onTree) { c.State = CatState.Perch; c.PerchPropId = -1; }
                    else if ((ext2 & 8) != 0 || airByte > 0) c.State = CatState.Airborne;
                    else if (action) c.State = (busy != (byte)BusyKind.Groom && busy != (byte)BusyKind.Nap) ? CatState.Using : CatState.Grooming;
                    else if (inBox) c.State = CatState.InBox;
                    else if (reflex != 0) c.State = CatState.Reflex;
                    else c.State = CatState.Normal;
                    c.Reflex = (ReflexType)reflex;
                    c.StateTimer = stateTimer * 0.1f;
                    c.MarkedTimer = markedTimer * 0.1f;
                    c.GazeTimer = gazeTimer * 0.1f;
                    c.GazeTargetId = gazeTarget >= 0 && gazeTarget < catCount ? gazeTarget : -1;
                    c.ReflexTimer = reflexTimer * 0.1f;
                    c.Kills = kills;
                    c.BuffClawsCount = claws;
                    c.Stamina = stamina / 25f;
                    c.SkillCooldown = skillCd * 0.1f;
                    c.IsSprinting = (misc & 1) != 0;
                    c.StegoTimer = (misc & 2) != 0 ? 0.1f : 0f;
                    c.PlayDeadTimer = playDead ? 0.1f : 0f;
                    c.HeavyWindup = (misc & 8) != 0 ? 0.1f : 0f;
                    c.SkillAnimTimer = (misc & 8) != 0 ? 0.1f : 0f;
                    c.ChewTimer = chewByte * 0.1f;
                    c.RhythmHits = rhythmHits;
                    c.RhythmMisses = rhythmMisses;
                    c.CarryPropId = carriedPropId == 255 ? -1 : carriedPropId;
                    c.Carry = (misc & 32) != 0 ? CarryKind.Bell : (carriedPropId != 255 ? CarryKind.Prop : CarryKind.None);
                    c.InvisTimer = invisByte * 0.1f;
                    c.ClothTimer = clothByte * 0.1f;
                    c.ClothGroomTimer = clothGroomByte * 0.1f;
                    c.AirTimer = airByte * 0.1f;
                    c.AirDuration = c.AirTimer > 0f ? Config.TrampolineAirTime : 0f;
                    c.GlowTimer = glowByte * 0.1f;
                    c.SkateDurability = skateByte;
                    c.BalloonShield = (ext2 & 1) != 0;
                    c.SkateRiding = (ext2 & 2) != 0;
                    c.KnifeSpinning = (ext2 & 4) != 0;
                    c.HissTimer = (misc & 64) != 0 ? 0.1f : 0f;
                    c.YowlTimer = (misc & 128) != 0 ? 0.1f : 0f;
                    c.HitFlashTimer = 0f;
                    c.WantAttack = false;
                    // v4 mirror fields
                    c.ScoreHide = scoreHide;
                    c.ScoreExplore = scoreExplore;
                    c.ScoreRules = scoreRules;
                    c.ScoreItems = scoreItems;
                    c.ScoreCombat = scoreCombat;
                    c.ScoreTotalMirror = scoreTotal;
                    c.ExploreMask = exploreMask;
                    c.ItemMask = itemMask;
                    c.WearingBag = (ext & 1) != 0;
                    c.GroomDutyActive = (ext & 4) != 0;
                    c.InDarkZone = (ext & 8) != 0;
                    c.InPuddle = (ext & 16) != 0;
                    c.IsStealthActive = (ext & 32) != 0;
                    c.ProtestTimer = (ext & 64) != 0 ? 1f : 0f;
                    c.WetTimer = (ext & 128) != 0 ? 1f : 0f;
                }

                int vehCount = r.ReadByte();
                for (int i = 0; i < vehCount && i < Vehicles.Count; i++)
                {
                    Vehicle v = Vehicles[i];
                    _prevVehPos[i] = v.Pos;
                    float x = r.ReadSingle();
                    float y = r.ReadSingle();
                    float dx = r.ReadSingle();
                    float dy = r.ReadSingle();
                    byte parked = r.ReadByte();
                    v.Pos = new Vec2(x, y);
                    v.Dir = new Vec2(dx, dy);
                    v.Parked = (parked & 1) != 0;
                    v.Wrecked = (parked & 2) != 0;
                    v.Speed = v.Parked ? 0f : 1f;
                }

                int lightCount = r.ReadByte();
                while (Lights.Count < lightCount)
                {
                    Lights.Add(new LightSpot { Id = Lights.Count + 1 });
                }
                for (int i = 0; i < Lights.Count; i++)
                {
                    if (i < lightCount)
                    {
                        float lx = r.ReadSingle();
                        float ly = r.ReadSingle();
                        Lights[i].Pos = new Vec2(lx, ly);
                        Lights[i].Timer = 1f;
                        Lights[i].Active = true;
                    }
                    else
                    {
                        Lights[i].Active = false;
                        Lights[i].Timer = 0f;
                    }
                }

                int propCount = r.ReadByte();
                for (int i = 0; i < propCount && i < Props.Count; i++)
                {
                    Prop p = Props[i];
                    byte state = r.ReadByte();
                    byte hp = r.ReadByte();
                    byte timer = r.ReadByte();
                    float px = r.ReadSingle();
                    float py = r.ReadSingle();
                    p.Available = (state & 1) != 0;
                    p.Toppled = (state & 2) != 0;
                    p.Broken = (state & 4) != 0;
                    p.On = (state & 8) != 0;
                    p.Bouncy = (state & 16) != 0;
                    p.Respawning = (state & 32) != 0;
                    p.Carried = (state & 64) != 0;
                    p.InFlight = (state & 128) != 0;
                    p.Hp = hp;
                    p.Timer = timer * 0.1f;
                    p.Pos = new Vec2(px, py);
                    p.CarrierId = -1;
                }
                for (int i = 0; i < Cats.Count; i++)
                {
                    Cat c = Cats[i];
                    if (c.CarryPropId >= 0 && c.CarryPropId < Props.Count && c.Carry == CarryKind.Prop)
                    {
                        Props[c.CarryPropId].CarrierId = c.Id;
                        Props[c.CarryPropId].Carried = true;
                    }
                }

                int critterCount = r.ReadByte();
                while (Critters.Count < critterCount)
                {
                    Critters.Add(new Critter { Id = Critters.Count + 1 });
                }
                for (int i = 0; i < Critters.Count; i++)
                {
                    if (i < critterCount)
                    {
                        Critter cr = Critters[i];
                        cr.Kind = (CritterKind)r.ReadByte();
                        float cx = r.ReadSingle();
                        float cy = r.ReadSingle();
                        short cfa = r.ReadInt16();
                        byte chp = r.ReadByte();
                        cr.Pos = new Vec2(cx, cy);
                        cr.Facing = cfa * (float)Math.PI / 10000f;
                        cr.Hp = chp;
                        cr.MaxHp = cr.Kind == CritterKind.GiantRat ? Config.GiantRatMaxHp : 1f;
                        cr.Active = true;
                    }
                    else
                    {
                        Critters[i].Active = false;
                    }
                }
                HasSnapshot = true;
            }
        }
    }
}

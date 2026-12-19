using System;
using System.Collections.Generic;

namespace LaoWu.Core
{
    /// <summary>
    /// Fixed-step, server-authoritative match simulation. Pure C# (no UnityEngine types).
    /// Scale: HP 10 (5 hearts x 2), stamina 10, base walk 3.2 m/s.
    /// </summary>
    public sealed class Simulation : IMatchView
    {
        public MatchConfig Config { get; }
        public List<Cat> Cats { get; } = new List<Cat>();
        public List<Vehicle> Vehicles { get; } = new List<Vehicle>();
        public List<LightSpot> Lights { get; } = new List<LightSpot>();
        public List<Prop> Props { get; } = new List<Prop>();
        public List<Critter> Critters { get; } = new List<Critter>();
        public List<GameEvent> Events { get; } = new List<GameEvent>();
        public MatchResult Result { get; } = new MatchResult();

        private Vec2[] _prevCatPos;
        private Vec2[] _prevVehPos;

        internal Rng Rng;

        public float Time { get; private set; }
        public int Tick { get; private set; }

        public RuleType ActiveRule { get; private set; }
        public RuleCategory ActiveRuleCategory { get; private set; }
        public RuleType PendingRule { get; private set; }
        public float RulePrepLeft { get; private set; }
        public Vec2 MeteorPos { get; private set; }
        public float MeteorTimer { get; private set; }
        public float MeteorFxTimer { get; private set; }
        public int RuleTabooCatId { get; private set; } = -1;
        public float RuleTimeLeft { get; private set; }
        public float RuleDuration { get; private set; }
        public Vec2 RuleZoneCenter { get; private set; }
        public float RuleZoneRadius { get; private set; }

        public int DebugPhaseOverride = -1;
        public bool DebugInvincibleHumans = false;
        public int DebugButtonOutcome = -1; // 0 mice, 1 meteor, 2 catnip fog, 3 yowl lure, 4 boom (test/debug)

        public int InitialHumans => _initialHumans;

        private static readonly string[] BotNames =
        {
            "阿伟", "小明", "隔壁老王", "咸鱼王", "夜猫子", "路人甲", "大橘为重", "哈基米控", "摸鱼达人", "干饭人",
            "奶茶三分糖", "街角恶霸", "静静", "三花聚顶", "铁头娃", "老六", "糖醋里脊", "一只基米", "多吃鱼", "想睡觉",
            "土豆", "花卷", "麻薯", "年糕", "糯米", "可乐", "雪碧", "阿强", "小美", "老王", "阿花", "二狗"
        };

        private int _initialHumans;
        private InputCommand[] _humanInputs;
        private float _nextRuleTimer;
        private float _ruleInterval;
        private RuleType _lastRule = RuleType.None;
        private RuleCategory _lastCategory = RuleCategory.None;
        private int _ruleInstance;
        private float _lightSpawnTimer;
        private float _critterSpawnTimer;
        private int _nextLightId = 1;
        private int _nextCritterId = 1;
        private int _nextEventSeq = 1;
        private List<Vec2> _spawnCandidates;
        private int _spawnCursor;
        private static readonly Vec2[] HumanAnchors =
        {
            new Vec2(-16f, 0f), new Vec2(-33.8f, 0.6f), new Vec2(33.8f, 6.8f), new Vec2(3f, 16.9f),
            new Vec2(22.6f, -19.8f), new Vec2(-19.5f, -20.5f), new Vec2(-22.7f, 17.4f), new Vec2(35.6f, -14.6f)
        };

        public Simulation(MatchConfig config, string[] playerNames = null)
        {
            Config = config ?? new MatchConfig();
            Rng = new Rng((uint)Config.Seed);

            _initialHumans = Math.Max(0, Config.HumanPlayers);
            _humanInputs = new InputCommand[Math.Max(1, _initialHumans)];

            SpawnProps();
            SpawnHumans(playerNames);
            _spawnCandidates = BuildSpawnCandidates();
            SpawnAi();
            InitVehicles();

            _nextRuleTimer = Config.FirstRuleDelay;
            _ruleInterval = Math.Max(3f, Config.RuleInterval);
            _lightSpawnTimer = Math.Min(Config.LightSpawnInterval, 10f);
            _critterSpawnTimer = Math.Min(Config.CritterSpawnInterval, 9f);

            _prevCatPos = new Vec2[Cats.Count];
            _prevVehPos = new Vec2[Vehicles.Count];
            for (int i = 0; i < Cats.Count; i++) _prevCatPos[i] = Cats[i].Pos;
            for (int i = 0; i < Vehicles.Count; i++) _prevVehPos[i] = Vehicles[i].Pos;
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

        // ------------------------------------------------------------------ setup

        private void SpawnProps()
        {
            PropSpawn[] spawns = MapProps.Spawns;
            for (int i = 0; i < spawns.Length; i++)
            {
                PropSpawn sp = spawns[i];
                var p = new Prop
                {
                    Id = i,
                    Type = sp.Type,
                    Pos = sp.Pos,
                    Radius = sp.Radius
                };
                switch (sp.Type)
                {
                    case PropType.CardboardBox:
                        p.MaxHp = Config.BoxHp; p.Hp = p.MaxHp; p.Available = true;
                        break;
                    case PropType.TrashCan:
                        p.MaxHp = Config.TrashHp; p.Hp = p.MaxHp; p.Available = true;
                        break;
                    case PropType.LampPost:
                        p.MaxHp = 1f; p.Hp = 1f; p.Available = true; p.On = true;
                        break;
                    case PropType.WaterGun:
                        p.MaxHp = Config.WaterGunUses; p.Hp = p.MaxHp; p.Available = true;
                        break;
                    case PropType.Rocket:
                    case PropType.Firecracker:
                        p.MaxHp = 1f; p.Hp = 1f; p.Available = true; p.On = false;
                        break;
                    default:
                        p.MaxHp = 1f; p.Hp = 1f; p.Available = true;
                        break;
                }
                Props.Add(p);
            }
        }

        private void SpawnHumans(string[] playerNames)
        {
            // Spread humans across the 8 district anchors (shuffled) so nobody starts on top of someone else.
            int n = HumanAnchors.Length;
            int[] order = new int[n];
            for (int i = 0; i < n; i++) order[i] = i;
            for (int i = n - 1; i > 0; i--)
            {
                int j = Rng.Range(0, i + 1);
                int t = order[i]; order[i] = order[j]; order[j] = t;
            }
            for (int i = 0; i < _initialHumans; i++)
            {
                Vec2 pos = HumanAnchors[order[i % n]];
                if (i >= n)
                {
                    float ang = i * 2.1f;
                    pos = pos + new Vec2((float)Math.Cos(ang), (float)Math.Sin(ang)) * 1.6f;
                }
                pos = ResolveStaticCollision(pos, Config.CatRadius);
                string name = playerNames != null && i < playerNames.Length && !string.IsNullOrEmpty(playerNames[i])
                    ? playerNames[i]
                    : ("玩家" + (i + 1));
                AddCat(CatKind.Human, i, name, pos, i % 8, Personality.Neutral);
            }
        }

        private List<Vec2> BuildSpawnCandidates()
        {
            var list = new List<Vec2>();
            float margin = Config.CatRadius + 0.35f;
            for (float x = -Arena.HalfW + 2.0f; x <= Arena.HalfW - 2.0f; x += 2.4f)
            {
                for (float y = -Arena.HalfH + 2.0f; y <= Arena.HalfH - 2.0f; y += 2.4f)
                {
                    var p = new Vec2(x + Rng.Range(-0.5f, 0.5f), y + Rng.Range(-0.5f, 0.5f));
                    if (!Arena.InBounds(p, margin)) continue;
                    if (Arena.IsBlocked(p, 0.75f)) continue;
                    if (IsNearSolidProp(p, Config.CatRadius + 0.25f)) continue;
                    list.Add(p);
                }
            }
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Rng.Range(0, i + 1);
                Vec2 t = list[i]; list[i] = list[j]; list[j] = t;
            }
            return list;
        }

        private void SpawnAi()
        {
            int aiCount = Config.ResolveAiCount();
            // Shuffle human-like nicknames so AI cats do not look like bots by name.
            var names = new List<string>(BotNames);
            for (int i = names.Count - 1; i > 0; i--)
            {
                int j = Rng.Range(0, i + 1);
                string tmp = names[i]; names[i] = names[j]; names[j] = tmp;
            }
            var used = new HashSet<string>();
            for (int i = 0; i < Cats.Count; i++) used.Add(Cats[i].Name);

            float aggressiveShare = Config.AiAggressiveShare;
            for (int i = 0; i < aiCount; i++)
            {
                Vec2 p = PickAiSpawn();
                float roll = Rng.NextFloat();
                Personality pers = roll < aggressiveShare ? Personality.Aggressive : (roll < aggressiveShare + 0.62f ? Personality.Neutral : Personality.Skittish);
                int color = Rng.Range(0, 8);
                int pattern = Rng.Range(0, 3);
                string baseName = names[i % names.Count];
                string name = baseName;
                int suffix = i / names.Count + 1;
                while (used.Contains(name))
                {
                    name = baseName + suffix;
                    suffix++;
                }
                used.Add(name);
                Cat c = AddCat(CatKind.Ai, -1, name, p, color, pers);
                c.CoatPattern = pattern;
            }
        }

        private Vec2 PickAiSpawn()
        {
            // Stratified greedy placement over the walkable grid: spaced out and never on top of a human.
            if (_spawnCandidates != null && _spawnCandidates.Count > 0)
            {
                float[] minOther = { 2.4f, 2.4f, 1.4f, 0.9f };
                float[] minHuman = { 6.0f, 6.0f, 3.0f, 1.2f };
                int count = _spawnCandidates.Count;
                for (int pass = 0; pass < 4; pass++)
                {
                    for (int k = 0; k < count; k++)
                    {
                        Vec2 p = _spawnCandidates[(_spawnCursor + k) % count];
                        bool ok = true;
                        for (int i = 0; i < Cats.Count; i++)
                        {
                            Cat other = Cats[i];
                            float need = other.IsHuman ? minHuman[pass] : minOther[pass];
                            if (Vec2.SqrDistance(other.Pos, p) < need * need) { ok = false; break; }
                        }
                        if (ok)
                        {
                            _spawnCursor = (_spawnCursor + k + 1) % count;
                            return p;
                        }
                    }
                }
            }
            for (int attempt = 0; attempt < 120; attempt++)
            {
                Vec2 p = Arena.RandomWalkable(ref Rng, Config.CatRadius + 0.35f);
                if (IsNearSolidProp(p, Config.CatRadius + 0.4f)) continue;
                bool ok = true;
                for (int i = 0; i < Cats.Count; i++)
                {
                    Cat other = Cats[i];
                    float need = other.IsHuman ? 6.0f : 1.2f;
                    if (Vec2.SqrDistance(other.Pos, p) < need * need) { ok = false; break; }
                }
                if (ok) return p;
            }
            return Arena.ResolveCollision(new Vec2(0f, 3.5f), Config.CatRadius);
        }

        private Cat AddCat(CatKind kind, int slot, string name, Vec2 pos, int colorIndex, Personality personality)
        {
            var c = new Cat
            {
                Id = Cats.Count,
                Kind = kind,
                PlayerSlot = slot,
                Name = name,
                ColorIndex = colorIndex,
                Personality = personality,
                Pos = pos,
                Facing = (float)(Math.PI * 0.5),
                MaxHp = Config.CatMaxHp,
                Hp = Config.CatMaxHp,
                Stamina = Config.StaminaMax,
                Skill = (SkillType)(1 + Rng.Range(0, 4)),
                AiSkillDelay = Rng.Range(1f, 6f),
                AiMoveTarget = pos
            };
            Cats.Add(c);
            return c;
        }

        private void InitVehicles()
        {
            float loopLen = Arena.LoopLength;
            int moving = Math.Max(1, Config.MovingCars);
            for (int i = 0; i < moving; i++)
            {
                float dist = loopLen * ((i + 0.25f) / moving);
                Vec2 dir;
                Vec2 pos = Arena.LoopPoint(dist, out dir);
                Vehicles.Add(new Vehicle
                {
                    Id = Vehicles.Count,
                    Parked = false,
                    Launched = true,
                    RouteDist = dist,
                    Pos = pos,
                    Dir = dir,
                    Speed = Config.CarSpeedEarly,
                    Length = Config.CarLength,
                    Width = Config.CarWidth
                });
            }

            float[] fracs = { 0.08f, 0.30f, 0.55f, 0.80f, 0.45f, 0.20f, 0.70f, 0.95f };
            int parked = Math.Max(0, Config.ParkedCars);
            for (int i = 0; i < parked; i++)
            {
                float dist = loopLen * fracs[i % fracs.Length];
                Vec2 dir;
                Vec2 p0 = Arena.LoopPoint(dist, out dir);
                Vec2 outward = new Vec2(-dir.Y, dir.X);
                Vec2 pos = p0 - outward * 1.15f;
                Vehicles.Add(new Vehicle
                {
                    Id = Vehicles.Count,
                    Parked = true,
                    Launched = false,
                    RouteDist = dist,
                    Pos = pos,
                    Dir = dir,
                    Speed = 0f,
                    Length = Config.CarLength,
                    Width = Config.CarWidth,
                    LaunchDelay = 2f + i * 3.5f + Rng.Range(0f, 2f)
                });
            }
        }

        // ------------------------------------------------------------------ public helpers

        public Cat GetCat(int id)
        {
            if (id < 0 || id >= Cats.Count) return null;
            return Cats[id];
        }

        public Vehicle GetVehicle(int id)
        {
            if (id < 0 || id >= Vehicles.Count) return null;
            return Vehicles[id];
        }

        public Prop GetProp(int id)
        {
            if (id < 0 || id >= Props.Count) return null;
            return Props[id];
        }

        public Cat FindHuman(int slot)
        {
            for (int i = 0; i < Cats.Count; i++)
                if (Cats[i].IsHuman && Cats[i].PlayerSlot == slot) return Cats[i];
            return null;
        }

        public void SetHumanInput(int slot, InputCommand cmd)
        {
            if (slot < 0 || slot >= _humanInputs.Length) return;
            _humanInputs[slot] = cmd;
        }

        public GamePhase Phase
        {
            get
            {
                if (DebugPhaseOverride >= 0 && DebugPhaseOverride <= 2) return (GamePhase)DebugPhaseOverride;
                if (Time >= Config.LatePhaseTime) return GamePhase.Late;
                if (Time >= Config.MidPhaseTime) return GamePhase.Mid;
                return GamePhase.Early;
            }
        }

        public float TimeRemaining => Math.Max(0f, Config.MatchDuration - Time);

        public static RuleCategory RuleCategoryOf(RuleType rule)
        {
            switch (rule)
            {
                case RuleType.Grooming:
                case RuleType.Nap:
                    return RuleCategory.Task;
                case RuleType.RestrictedZone:
                case RuleType.TabooCat:
                case RuleType.ReverseWalk:
                    return RuleCategory.Bizarre;
                case RuleType.QuietTime:
                case RuleType.PeaceTime:
                case RuleType.SocialDistance:
                case RuleType.AwayFromPond:
                case RuleType.NoVandalism:
                    return RuleCategory.Habit;
                default:
                    return RuleCategory.None;
            }
        }

        public static string RuleCategoryName(RuleCategory cat)
        {
            switch (cat)
            {
                case RuleCategory.Task: return "任务";
                case RuleCategory.Bizarre: return "怪诞";
                case RuleCategory.Habit: return "习性";
                default: return "";
            }
        }

        public static string SkillName(SkillType skill)
        {
            switch (skill)
            {
                case SkillType.EarthPalm: return "老吴撼地掌";
                case SkillType.StegoMode: return "脊背龙模式";
                case SkillType.PlayDead: return "装死";
                case SkillType.TailWhip: return "鱼尾鞭";
                default: return "";
            }
        }

        public static string RuleShortName(RuleType rule)
        {
            switch (rule)
            {
                case RuleType.Grooming: return "我需要舔毛";
                case RuleType.Nap: return "打个盹";
                case RuleType.QuietTime: return "静步时刻";
                case RuleType.PeaceTime: return "和平时刻";
                case RuleType.RestrictedZone: return "禁入区";
                case RuleType.TabooCat: return "无名之基米";
                case RuleType.ReverseWalk: return "倒着走";
                case RuleType.SocialDistance: return "保持距离";
                case RuleType.AwayFromPond: return "离水池远点";
                case RuleType.NoVandalism: return "爱惜物品";
                default: return "";
            }
        }

        public string RuleAnnouncement(RuleType rule)
        {
            string tag = "【" + RuleCategoryName(RuleCategoryOf(rule)) + "】";
            switch (rule)
            {
                case RuleType.Grooming:
                    return tag + "我需要舔毛！" + Config.GroomReactionWindow.ToString("0.#") + " 秒内按 G 键舔毛";
                case RuleType.Nap:
                    return tag + "打个盹！" + Config.GroomReactionWindow.ToString("0.#") + " 秒内按 G 键趴下打盹";
                case RuleType.QuietTime:
                    return tag + "静步时刻！" + Config.QuietTimeDuration.ToString("0.#") + " 秒内只能慢走，不能奔跑";
                case RuleType.PeaceTime:
                    return tag + "和平时刻！" + Config.PeaceTimeDuration.ToString("0.#") + " 秒内不得出手攻击";
                case RuleType.RestrictedZone:
                    return tag + "禁入区！" + Config.RestrictedZoneDuration.ToString("0.#") + " 秒内不得进入红圈";
                case RuleType.TabooCat:
                    return tag + "无名之基米！" + Config.TabooDuration.ToString("0.#") + " 秒内不得靠近被紫圈标记的基米";
                case RuleType.ReverseWalk:
                    return tag + "倒着走！" + Config.ReverseWalkDuration.ToString("0.#") + " 秒内方向反转（系统强制）";
                case RuleType.SocialDistance:
                    return tag + "保持距离！" + Config.SocialDistanceDuration.ToString("0.#") + " 秒内别贴别的基米太近";
                case RuleType.AwayFromPond:
                    return tag + "离水池远点！" + Config.AwayFromPondDuration.ToString("0.#") + " 秒内不得靠近池塘";
                case RuleType.NoVandalism:
                    return tag + "爱惜物品！" + Config.NoVandalismDuration.ToString("0.#") + " 秒内不得攻击纸箱、垃圾桶等设施";
                default:
                    return "";
            }
        }

        /// <summary>Nearest alive, targetable cat within range. markedOnly restricts to rule violators.</summary>
        public Cat FindNearestCat(Cat seeker, float range, bool markedOnly)
        {
            Cat best = null;
            float bestD2 = range * range;
            for (int i = 0; i < Cats.Count; i++)
            {
                Cat c = Cats[i];
                if (c == seeker || c.Dead || c.IsHidden || c.State == CatState.PlayDead || c.State == CatState.Perch || c.State == CatState.Perch) continue;
                if (markedOnly && c.MarkedTimer <= 0f) continue;
                float d2 = Vec2.SqrDistance(c.Pos, seeker.Pos);
                if (d2 < bestD2)
                {
                    if (!markedOnly && d2 > 1e-4f)
                    {
                        float dist = (float)System.Math.Sqrt(d2);
                        if (c.WearingBag && dist > Config.BagConcealRange) continue;
                        if (c.InDarkZone && dist > Config.DarkConcealRange) continue;
                    }
                    bestD2 = d2;
                    best = c;
                }
            }
            return best;
        }

        /// <summary>True when the given position stands in a puddle (slows movement).</summary>
        public bool IsInPuddle(Vec2 pos)
        {
            for (int i = 0; i < Props.Count; i++)
            {
                Prop p = Props[i];
                if (p.Type != PropType.Puddle) continue;
                if (Vec2.SqrDistance(pos, p.Pos) <= p.Radius * p.Radius) return true;
            }
            return false;
        }

        /// <summary>Camouflage check for AI perception: a paper bag hides from afar, a dark zone hides at short range.</summary>
        public bool IsConcealedFromAi(Cat observer, Cat target)
        {
            if (observer == null || target == null || observer == target) return false;
            float dist = Vec2.Distance(observer.Pos, target.Pos);
            if (target.WearingBag && dist > Config.BagConcealRange) return true;
            if (target.InDarkZone && dist > Config.DarkConcealRange) return true;
            return false;
        }

        /// <summary>True when a cat in this position is inside a switched-off lamp's dark zone.</summary>
        public bool IsInDarkZone(Vec2 pos)
        {
            float r2 = Config.LampDarkRadius * Config.LampDarkRadius;
            for (int i = 0; i < Props.Count; i++)
            {
                Prop p = Props[i];
                if (p.Type != PropType.LampPost || p.On) continue;
                if (Vec2.SqrDistance(pos, p.Pos) <= r2) return true;
            }
            return false;
        }

        public Prop FindNearestProp(Vec2 pos, PropType type, float range, bool needUsable)
        {
            Prop best = null;
            float bestD = range;
            for (int i = 0; i < Props.Count; i++)
            {
                Prop p = Props[i];
                if (p.Type != type) continue;
                if (needUsable)
                {
                    if (type == PropType.CardboardBox && (p.Broken || p.OccupantId >= 0)) continue;
                    if (type == PropType.FishStall && !p.Available) continue;
                    if (type == PropType.Bell && (!p.Available || p.CarrierId >= 0 || p.InFlight)) continue;
                    if ((type == PropType.FishSnack || type == PropType.Catnip || type == PropType.FoodBowl ||
                         type == PropType.VendingMachine || type == PropType.PaperBag || type == PropType.Rocket ||
                         type == PropType.Frisbee || type == PropType.WaterGun || type == PropType.Balloon) && !p.Available) continue;
                    if (type == PropType.Frisbee && p.InFlight) continue;
                    if (type == PropType.TrashCan && (p.Toppled || !p.Available)) continue;
                }
                float d = Vec2.Distance(pos, p.Pos);
                if (d <= bestD)
                {
                    bestD = d;
                    best = p;
                }
            }
            return best;
        }

        public bool IsInActiveRuleZone(Vec2 pos, float pad)
        {
            if (ActiveRule != RuleType.RestrictedZone && ActiveRule != RuleType.AwayFromPond) return false;
            return Vec2.SqrDistance(pos, RuleZoneCenter) <= (RuleZoneRadius + pad) * (RuleZoneRadius + pad);
        }

        /// <summary>Circle vs. solid props (buildings + arena bounds included). Small pickups do not block.</summary>
        public Vec2 ResolveStaticCollision(Vec2 p, float radius)
        {
            // Two passes so a prop push away from a building is not undone by the building push.
            for (int pass = 0; pass < 2; pass++)
            {
                p = Arena.ResolveCollision(p, radius);
                for (int i = 0; i < Props.Count; i++)
                {
                    Prop pr = Props[i];
                    if (!pr.BlocksMovement) continue;
                    float min = pr.Radius + radius;
                    float dx = p.X - pr.Pos.X;
                    float dy = p.Y - pr.Pos.Y;
                    float d2 = dx * dx + dy * dy;
                    if (d2 < min * min)
                    {
                        if (d2 > 1e-8f)
                        {
                            float d = (float)Math.Sqrt(d2);
                            float push = min - d + 1e-4f;
                            p.X += dx / d * push;
                            p.Y += dy / d * push;
                        }
                        else
                        {
                            p.X = pr.Pos.X + min + 1e-3f;
                        }
                    }
                }
            }
            return Arena.ResolveCollision(p, radius);
        }

        public bool IsNearSolidProp(Vec2 p, float margin)
        {
            for (int i = 0; i < Props.Count; i++)
            {
                Prop pr = Props[i];
                if (!pr.BlocksMovement) continue;
                float min = pr.Radius + margin;
                if (Vec2.SqrDistance(p, pr.Pos) < min * min) return true;
            }
            return false;
        }

        private void Emit(SimEventKind kind, string text, int catId = -1, int otherId = -1, RuleType rule = RuleType.None)
        {
            Events.Add(new GameEvent
            {
                Seq = _nextEventSeq++,
                Time = Time,
                Kind = kind,
                Text = text,
                CatId = catId,
                OtherCatId = otherId,
                Rule = rule
            });
        }

        // ------------------------------------------------------------------ debug hooks (practice mode)

        public void DebugForceRule(RuleType type)
        {
            DebugForceRule(type, new Vec2(float.NaN, float.NaN));
        }

        public void DebugForceRule(RuleType type, Vec2 zoneCenter)
        {
            if (Result.Ended) return;
            if (type == RuleType.None)
            {
                EndRule();
                PendingRule = RuleType.None;
                RulePrepLeft = 0f;
                return;
            }
            if (ActiveRule != RuleType.None) EndRule();
            PendingRule = RuleType.None;
            RulePrepLeft = 0f;
            _nextRuleTimer = _ruleInterval;
            BeginRule(type);
            if (type == RuleType.RestrictedZone && !float.IsNaN(zoneCenter.X))
            {
                RuleZoneCenter = Arena.ResolveCollision(zoneCenter, RuleZoneRadius);
            }
        }

        public void DebugTeleportHuman(int slot, Vec2 pos)
        {
            Cat human = FindHuman(slot);
            if (human == null || human.Dead) return;
            human.Pos = ResolveStaticCollision(pos, Config.CatRadius);
            human.Vel = Vec2.Zero;
        }

        public void DebugSetHumanSkill(int slot, SkillType skill)
        {
            Cat human = FindHuman(slot);
            if (human == null) return;
            human.Skill = skill;
            human.SkillCooldown = 0f;
        }

        public void DebugTriggerReflexForHuman(int slot, ReflexType type)
        {
            Cat human = FindHuman(slot);
            if (human == null || human.Dead) return;
            if (human.State == CatState.Reflex) EndReflex(human);

            switch (type)
            {
                case ReflexType.HideUnderCar:
                {
                    Vehicle best = null;
                    float bestD = float.MaxValue;
                    for (int i = 0; i < Vehicles.Count; i++)
                    {
                        float d = Vec2.Distance(human.Pos, Vehicles[i].Pos);
                        if (d < bestD) { bestD = d; best = Vehicles[i]; }
                    }
                    if (best != null)
                    {
                        human.HideCooldown = 0f;
                        StartHideReflex(human, best);
                    }
                    break;
                }
                case ReflexType.PuffUp:
                    human.PuffCooldown = 0f;
                    StartStress(human, null);
                    break;
                case ReflexType.ChaseLight:
                {
                    LightSpot l = SpawnLightNear(human.Pos);
                    if (l != null)
                    {
                        human.LightCooldown = 0f;
                        StartChaseLight(human, l);
                    }
                    break;
                }
                case ReflexType.ChaseCritter:
                {
                    Critter cr = SpawnCritterNear(human.Pos, 2.4f);
                    if (cr != null)
                    {
                        human.CritterCooldown = 0f;
                        StartChaseCritter(human, cr);
                    }
                    break;
                }
            }
        }

        public void DebugSpawnLight()
        {
            SpawnLight();
        }

        public void DebugSpawnCritter()
        {
            SpawnCritterRandom();
        }

        public void DebugToppleNearestTrash(Vec2 fromPos)
        {
            Prop best = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < Props.Count; i++)
            {
                Prop p = Props[i];
                if (p.Type != PropType.TrashCan || p.Toppled) continue;
                float d = Vec2.Distance(fromPos, p.Pos);
                if (d < bestD) { bestD = d; best = p; }
            }
            if (best != null) DamageProp(best, 9999f, -1);
        }

        public void DebugEndRule()
        {
            EndRule();
        }

        // ------------------------------------------------------------------ props, bell & critters

        private void UpdateProps(float dt)
        {
            for (int i = 0; i < Props.Count; i++)
            {
                Prop p = Props[i];
                switch (p.Type)
                {
                    case PropType.FishStall:
                        if (!p.Available)
                        {
                            p.Timer -= dt;
                            if (p.Timer <= 0f) { p.Timer = 0f; p.Available = true; Emit(SimEventKind.Info, "鱼摊补货了，新鲜的小鱼！"); }
                        }
                        break;
                    case PropType.TrashCan:
                        if (p.Toppled)
                        {
                            p.Timer -= dt;
                            if (p.Timer <= 0f) { p.Toppled = false; p.Hp = p.MaxHp; p.Available = true; }
                        }
                        else if (!p.Available)
                        {
                            p.Timer -= dt;
                            if (p.Timer <= 0f) { p.Timer = 0f; p.Available = true; }
                        }
                        break;
                    case PropType.FoodBowl:
                    case PropType.VendingMachine:
                        if (!p.Available)
                        {
                            p.Timer -= dt;
                            if (p.Timer <= 0f) { p.Timer = 0f; p.Available = true; }
                        }
                        break;
                    case PropType.Rocket:
                        if (!p.Available)
                        {
                            p.Timer -= dt;
                            if (!p.On && p.Timer <= Config.MeteorWarnTime)
                            {
                                p.On = true;
                                MeteorPos = PickMeteorTarget();
                                MeteorTimer = Config.MeteorWarnTime;
                                Emit(SimEventKind.Info, "火箭升空！一颗陨石正朝标记位置坠落，快躲开！");
                            }
                            if (p.Timer <= 0f)
                            {
                                p.Timer = 0f;
                                p.On = false;
                                p.Available = true;
                            }
                        }
                        break;
                    case PropType.Frisbee:
                        if (p.InFlight)
                        {
                            p.FlyTimer -= dt;
                            float k = 1f - Math.Max(0f, p.FlyTimer / Math.Max(0.01f, p.FlyDuration));
                            p.Pos = Vec2.Lerp(p.FlyFrom, p.FlyTo, k);
                            if (p.FlyTimer <= 0f)
                            {
                                p.InFlight = false;
                                p.Available = true;
                                p.Pos = p.FlyTo;
                                Emit(SimEventKind.Info, "飞盘落在了地上，谁去捡？");
                            }
                        }
                        break;
                    case PropType.WaterGun:
                        if (!p.Available)
                        {
                            p.Timer -= dt;
                            if (p.Timer <= 0f) { p.Timer = 0f; p.Available = true; p.Hp = p.MaxHp; }
                        }
                        break;
                    case PropType.Balloon:
                        if (!p.Available)
                        {
                            p.Timer -= dt;
                            if (p.Timer <= 0f) { p.Timer = 0f; p.Available = true; }
                        }
                        break;
                    case PropType.MysteryButton:
                    case PropType.ShockBox:
                        if (!p.Available)
                        {
                            p.Timer -= dt;
                            if (p.Timer <= 0f) { p.Timer = 0f; p.Available = true; }
                        }
                        break;
                    case PropType.Firecracker:
                        if (p.On)
                        {
                            p.Timer -= dt;
                            if (p.Timer <= 0f)
                            {
                                p.On = false;
                                p.Available = false;
                                p.Timer = Config.FirecrackerRespawn;
                                ExplodeFirecracker(p);
                            }
                        }
                        else if (!p.Available)
                        {
                            p.Timer -= dt;
                            if (p.Timer <= 0f) { p.Timer = 0f; p.Available = true; }
                        }
                        break;
                    case PropType.CardboardBox:
                        if (p.Broken)
                        {
                            p.Timer -= dt;
                            if (p.Timer <= 0f) { p.Broken = false; p.Hp = p.MaxHp; p.Available = true; p.OccupantId = -1; }
                        }
                        break;
                    case PropType.FishSnack:
                        if (!p.Available)
                        {
                            p.Timer -= dt;
                            if (p.Timer <= 0f) { p.Timer = 0f; p.Available = true; }
                        }
                        break;
                    case PropType.Catnip:
                        if (!p.Available)
                        {
                            p.Timer -= dt;
                            if (p.Timer <= 0f) { p.Timer = 0f; p.Available = true; }
                        }
                        break;
                    case PropType.Bell:
                        if (p.CarrierId >= 0)
                        {
                            Cat carrier = GetCat(p.CarrierId);
                            if (carrier != null && !carrier.Dead && carrier.Carry == CarryKind.Bell) p.Pos = carrier.Pos;
                            else if (carrier == null || carrier.Dead || carrier.Carry != CarryKind.Bell)
                            {
                                p.CarrierId = -1; p.Available = true; p.InFlight = false; p.TargetId = -1;
                            }
                        }
                        else if (p.InFlight)
                        {
                            p.FlyTimer -= dt;
                            Cat tgt = GetCat(p.TargetId);
                            if (tgt != null && !tgt.Dead && !tgt.IsHidden) p.FlyTo = tgt.Pos;
                            float k = 1f - Math.Max(0f, p.FlyTimer / Math.Max(0.01f, p.FlyDuration));
                            p.Pos = Vec2.Lerp(p.FlyFrom, p.FlyTo, k);
                            if (p.FlyTimer <= 0f) ArriveBell(p);
                        }
                        break;
                }
            }
        }

        private void ArriveBell(Prop p)
        {
            p.InFlight = false;
            Cat tgt = GetCat(p.TargetId);
            if (tgt != null && !tgt.Dead && !tgt.IsHidden)
            {
                p.Pos = tgt.Pos;
                p.Available = false;
                p.FlyTo = tgt.Pos;
                tgt.IncomingBellPropId = p.Id;
                tgt.BellCatchTimer = Config.BellCatchWindow;
                tgt.AiWillCatch = tgt.Kind == CatKind.Ai && Rng.Chance(Config.BellAiCatchChance);
            }
            else
            {
                p.Available = true;
                p.TargetId = -1;
                p.CarrierId = -1;
            }
        }

        private void DamageProp(Prop p, float amount, int attackerId)
        {
            if (p == null || p.Broken) return;
            switch (p.Type)
            {
                case PropType.CardboardBox:
                    p.Hp -= amount;
                    if (p.Hp <= 0f)
                    {
                        p.Hp = 0f;
                        p.Broken = true;
                        p.Available = false;
                        p.Timer = Config.BoxRespawn;
                        if (p.OccupantId >= 0)
                        {
                            Cat occ = GetCat(p.OccupantId);
                            if (occ != null && !occ.Dead)
                            {
                                ExitBox(occ, p);
                                DamageCat(occ, Config.BoxBreakDamage, attackerId, false, true);
                            }
                            p.OccupantId = -1;
                        }
                        Emit(SimEventKind.Info, "纸箱被撕碎了！", attackerId);
                    }
                    break;
                case PropType.TrashCan:
                    if (!p.Toppled)
                    {
                        p.Toppled = true;
                        p.Available = false;
                        p.Hp = 0f;
                        p.Timer = Config.TrashRespawn;
                        Emit(SimEventKind.Info, "垃圾桶被撞翻了！哐当——附近的基米都吓了一跳");
                        float r2 = Config.TrashNoiseRadius * Config.TrashNoiseRadius;
                        for (int i = 0; i < Cats.Count; i++)
                        {
                            Cat c = Cats[i];
                            if (c.Dead || c.IsHidden || c.Id == attackerId) continue;
                            if (c.State != CatState.Normal) continue;
                            if (Vec2.SqrDistance(c.Pos, p.Pos) > r2) continue;
                            if (c.PuffCooldown <= 0f) StartStress(c, null);
                        }
                        if (Rng.Chance(Config.CritterTrashSpawnChance)) SpawnCritterNear(p.Pos, 1.2f);
                    }
                    break;
            }
        }

        private void EnterBox(Cat c, Prop p)
        {
            if (c == null || p == null || p.Broken || p.OccupantId >= 0) return;
            if (c.State == CatState.Perch) { c.PerchPropId = -1; }
            c.State = CatState.InBox;
            c.UnderBoxId = p.Id;
            p.OccupantId = c.Id;
            c.Pos = p.Pos;
            c.Vel = Vec2.Zero;
            c.Busy = BusyKind.None;
            c.BusyPropId = -1;
            c.StateTimer = Config.BoxAiHideSeconds;
            c.BoxLatchTimer = 0.3f;
            c.WantAttack = false;
            c.HeavyWindup = 0f; c.HeavyDashTimer = 0f; c.HeavyRecover = 0f;
            c.HeavyCharging = false; c.HeavyChargeTimer = 0f;
            c.SkillAnimTimer = 0f; c.HissTimer = 0f; c.YowlTimer = 0f; c.PalmDashTimer = 0f;
            if (c.IsHuman) Emit(SimEventKind.Item, "钻进了纸箱（按互动/攻击 出箱）", c.Id);
        }

        private void ExitBox(Cat c, Prop p)
        {
            if (c == null) return;
            if (p != null && p.OccupantId == c.Id) p.OccupantId = -1;
            c.UnderBoxId = -1;
            if (p != null)
            {
                Vec2 exitPos = p.Pos + new Vec2(0f, -(p.Radius + Config.CatRadius + 0.35f));
                c.Pos = ResolveStaticCollision(exitPos, Config.CatRadius);
            }
            if (c.State == CatState.InBox) c.State = CatState.Normal;
            c.StateTimer = 0f;
            c.Busy = BusyKind.None;
            c.BusyPropId = -1;
            c.BoxLatchTimer = 0.3f;
        }

        private Prop FindInteractableProp(Cat c)
        {
            Prop best = null;
            float bestScore = float.MaxValue;
            float bestD = float.MaxValue;
            float ir = Config.InteractRange;
            for (int i = 0; i < Props.Count; i++)
            {
                Prop p = Props[i];
                if (!p.IsInteractable) continue;
                if (p.Type == PropType.CardboardBox && (p.Broken || p.OccupantId >= 0)) continue;
                if (p.Type == PropType.FishStall && !p.Available) continue;
                float reach = ir + p.Radius;
                float d = Vec2.Distance(c.Pos, p.Pos);
                if (d > reach) continue;
                // Closeness relative to the prop's reach decides; priority only breaks near-ties.
                float score = d / Math.Max(0.2f, reach) + PropRules.Priority(p.Type) * 0.004f;
                if (score < bestScore || (Math.Abs(score - bestScore) < 0.0005f && d < bestD))
                {
                    bestScore = score;
                    bestD = d;
                    best = p;
                }
            }
            return best;
        }

        private void MarkItem(Cat c, PropType type)
        {
            int bit = Scoring.ItemBit(type);
            if (bit < 0) return;
            if ((c.ItemMask & (1 << bit)) == 0)
            {
                c.ItemMask |= 1 << bit;
                c.ScoreItems += Config.ItemScoreFirstUse;
                if (c.IsHuman) Emit(SimEventKind.Item, "图鉴 +1「" + Scoring.ItemNames[bit] + "」", c.Id);
            }
        }

        private void MarkConsume(Cat c)
        {
            c.ScoreItems += Config.ItemScoreConsume;
        }

        private void DropBag(Cat c)
        {
            c.WearingBag = false;
            for (int i = 0; i < Props.Count; i++)
            {
                Prop p = Props[i];
                if (p.Type == PropType.PaperBag && p.CarrierId == c.Id)
                {
                    p.CarrierId = -1;
                    p.Available = true;
                    p.Pos = ResolveStaticCollision(c.Pos + new Vec2(0f, -0.45f), 0.28f);
                    break;
                }
            }
        }

        private void EnterPerch(Cat c, Prop tree)
        {
            if (c == null || tree == null || c.Dead) return;
            c.State = CatState.Perch;
            c.PerchPropId = tree.Id;
            c.Pos = tree.Pos;
            c.Vel = Vec2.Zero;
            c.StateTimer = Config.TreePerchDuration;
            c.BoxLatchTimer = 0.3f;
            c.WantAttack = false;
            CancelActionLock(c);
            if (c.IsHuman) Emit(SimEventKind.Item, "爬上了树（隐蔽中，按互动下树）", c.Id);
        }

        private void ExitPerch(Cat c)
        {
            Prop tree = c.PerchPropId >= 0 ? GetProp(c.PerchPropId) : null;
            c.PerchPropId = -1;
            if (tree != null)
                c.Pos = ResolveStaticCollision(tree.Pos + new Vec2(0f, -(tree.Radius + Config.CatRadius + 0.4f)), Config.CatRadius);
            if (c.State == CatState.Perch) c.State = CatState.Normal;
            c.StateTimer = 0f;
            c.BoxLatchTimer = 0.3f;
        }

        private Vec2 TryMoveBox(Prop box, Vec2 np)
        {
            np = Arena.ResolveCollision(np, box.Radius);
            for (int i = 0; i < Props.Count; i++)
            {
                Prop pr = Props[i];
                if (pr == box || !pr.BlocksMovement) continue;
                float min = pr.Radius + box.Radius;
                if (Vec2.SqrDistance(np, pr.Pos) < min * min) return box.Pos;
            }
            return np;
        }

        private void HandleInteract(Cat c)
        {
            if (c.BoxLatchTimer > 0f) return;
            if (c.WearingBag)
            {
                DropBag(c);
                if (c.IsHuman) Emit(SimEventKind.Item, "取下了纸袋", c.Id);
                return;
            }
            if (c.Carry == CarryKind.Bell)
            {
                PassBell(c);
                return;
            }

            Prop p = FindInteractableProp(c);
            if (p != null)
            {
                switch (p.Type)
                {
                    case PropType.CardboardBox:
                        EnterBox(c, p);
                        return;
                    case PropType.FishStall:
                        if (p.Available)
                        {
                            p.Available = false;
                            p.Timer = Config.FishRestock;
                            StartBusy(c, CatState.Using, BusyKind.Eat, Config.EatDuration, p.Id);
                            MarkItem(c, PropType.FishStall);
                            if (c.IsHuman) Emit(SimEventKind.Item, "偷吃鱼中…", c.Id);
                        }
                        return;
                    case PropType.ScratchPost:
                        StartBusy(c, CatState.Using, BusyKind.Sharpen, Config.SharpenDuration, p.Id);
                        MarkItem(c, PropType.ScratchPost);
                        if (c.IsHuman) Emit(SimEventKind.Item, "磨爪子中…", c.Id);
                        return;
                    case PropType.Bell:
                        if (p.Available && p.CarrierId < 0 && !p.InFlight)
                        {
                            p.Available = false;
                            p.CarrierId = c.Id;
                            p.TargetId = -1;
                            c.Carry = CarryKind.Bell;
                            c.CarryPropId = p.Id;
                            MarkItem(c, PropType.Bell);
                            if (c.IsHuman) Emit(SimEventKind.Item, "叼起了铃铛（互动/攻击 传球）", c.Id);
                        }
                        return;
                    case PropType.FishSnack:
                        if (p.Available)
                        {
                            p.Available = false;
                            p.Timer = Config.FishSnackRespawn;
                            c.Hp = Math.Min(c.MaxHp, c.Hp + (int)Math.Round(Config.FishSnackHeal));
                            MarkItem(c, PropType.FishSnack);
                            MarkConsume(c);
                            if (c.IsHuman) Emit(SimEventKind.Item, "吃到了小鱼干，回了点血", c.Id);
                        }
                        return;
                    case PropType.Catnip:
                        if (p.Available)
                        {
                            p.Available = false;
                            p.Timer = Config.CatnipRespawn;
                            c.CatnipTimer = Config.CatnipDuration;
                            MarkItem(c, PropType.Catnip);
                            MarkConsume(c);
                            if (c.IsHuman) Emit(SimEventKind.Item, "嗅了猫薄荷，兴奋起来了！", c.Id);
                        }
                        return;
                    case PropType.FoodBowl:
                        if (p.Available)
                        {
                            p.Available = false;
                            p.Timer = Config.FoodBowlRespawn;
                            StartBusy(c, CatState.Using, BusyKind.Bowl, Config.FoodBowlEatDuration, p.Id);
                            MarkItem(c, PropType.FoodBowl);
                            if (c.IsHuman) Emit(SimEventKind.Item, "吃猫碗中…", c.Id);
                        }
                        return;
                    case PropType.VendingMachine:
                        if (p.Available)
                        {
                            p.Available = false;
                            p.Timer = Config.VendingRespawn;
                            StartBusy(c, CatState.Using, BusyKind.Vending, Config.VendingUseDuration, p.Id);
                            MarkItem(c, PropType.VendingMachine);
                            if (c.IsHuman) Emit(SimEventKind.Item, "自动售货机启动中…", c.Id);
                        }
                        return;
                    case PropType.PaperBag:
                        if (p.Available && p.CarrierId < 0)
                        {
                            p.Available = false;
                            p.CarrierId = c.Id;
                            c.WearingBag = true;
                            MarkItem(c, PropType.PaperBag);
                            if (c.IsHuman) Emit(SimEventKind.Item, "套上了纸袋（伪装中，再按互动取下）", c.Id);
                        }
                        return;
                    case PropType.LampPost:
                        p.On = !p.On;
                        MarkItem(c, PropType.LampPost);
                        if (c.IsHuman) Emit(SimEventKind.Item, p.On ? "打开了路灯" : "关掉了路灯，周围暗了下来…", c.Id);
                        return;
                    case PropType.Bench:
                        StartBusy(c, CatState.Grooming, BusyKind.Nap, Config.BenchNapDuration, p.Id);
                        MarkItem(c, PropType.Bench);
                        if (c.IsHuman) Emit(SimEventKind.Item, "趴在长椅上打盹（隐蔽中）…", c.Id);
                        return;
                    case PropType.Tree:
                        EnterPerch(c, p);
                        MarkItem(c, PropType.Tree);
                        return;
                    case PropType.TrashCan:
                        if (!p.Toppled && p.Available)
                        {
                            p.Available = false;
                            p.Timer = Config.RummageCooldown;
                            StartBusy(c, CatState.Using, BusyKind.Rummage, Config.RummageDuration, p.Id);
                            MarkItem(c, PropType.TrashCan);
                            if (c.IsHuman) Emit(SimEventKind.Item, "翻垃圾桶中…", c.Id);
                        }
                        return;
                    case PropType.Rocket:
                        if (p.Available)
                        {
                            p.Available = false;
                            p.On = false;
                            p.Timer = Config.RocketLaunchDelay;
                            MarkItem(c, PropType.Rocket);
                            MarkConsume(c);
                            if (c.IsHuman) Emit(SimEventKind.Item, "按下了火箭发射钮！陨石马上就来…", c.Id);
                        }
                        return;
                    case PropType.Frisbee:
                        if (p.Available && !p.InFlight)
                        {
                            p.Available = false;
                            p.InFlight = true;
                            p.ThrowerId = c.Id;
                            p.FlyFrom = p.Pos;
                            Vec2 fdir = new Vec2((float)Math.Cos(c.Facing), (float)Math.Sin(c.Facing));
                            Vec2 landing = ResolveStaticCollision(Arena.ClampToBounds(p.Pos + fdir * Config.FrisbeeThrowRange, 0.5f), 0.45f);
                            p.FlyTo = landing;
                            p.FlyDuration = Config.FrisbeeFlightTime;
                            p.FlyTimer = p.FlyDuration;
                            MarkItem(c, PropType.Frisbee);
                            MarkConsume(c);
                            if (c.IsHuman) Emit(SimEventKind.Item, "扔出了飞盘！", c.Id);
                        }
                        return;
                    case PropType.WaterGun:
                        if (p.Available && p.Hp > 0f)
                        {
                            p.Hp -= 1f;
                            MarkItem(c, PropType.WaterGun);
                            MarkConsume(c);
                            Vec2 fdir = new Vec2((float)Math.Cos(c.Facing), (float)Math.Sin(c.Facing));
                            Cat hit = null;
                            float bestD = Config.WaterGunRange;
                            for (int i = 0; i < Cats.Count; i++)
                            {
                                Cat t = Cats[i];
                                if (t == c || t.IsUntargetable) continue;
                                Vec2 d = t.Pos - c.Pos;
                                float dist = d.Length;
                                if (dist > bestD || dist < 0.1f) continue;
                                if (Vec2.Dot(fdir, d / dist) < Config.WaterGunHalfAngleCos) continue;
                                hit = t;
                                bestD = dist;
                            }
                            if (hit != null)
                            {
                                hit.WetTimer = Config.WaterGunWetDuration;
                                ApplyStartle(hit, c.Pos, Config.WaterGunStartle, Config.WaterGunPush);
                                if (c.IsHuman) Emit(SimEventKind.Item, "滋——水枪喷中了 " + hit.Name + "！（耐久剩 " + (int)p.Hp + "）", c.Id);
                            }
                            else if (c.IsHuman) Emit(SimEventKind.Item, "水枪喷空了（耐久剩 " + (int)p.Hp + "）", c.Id);
                            if (p.Hp <= 0f)
                            {
                                p.Hp = 0f;
                                p.Available = false;
                                p.Timer = Config.WaterGunRespawn;
                                Emit(SimEventKind.Info, "水枪没水了，等待补水…");
                            }
                        }
                        return;
                    case PropType.Balloon:
                        if (p.Available)
                        {
                            p.Available = false;
                            p.Timer = Config.BalloonRespawn;
                            MarkItem(c, PropType.Balloon);
                            MarkConsume(c);
                            int lured = 0;
                            float lr2 = Config.BalloonLureRadius * Config.BalloonLureRadius;
                            for (int i = 0; i < Cats.Count; i++)
                            {
                                Cat o = Cats[i];
                                if (o.Dead || o.Kind != CatKind.Ai || o.State == CatState.Reflex) continue;
                                if (Vec2.SqrDistance(o.Pos, p.Pos) > lr2) continue;
                                float ang = Rng.Angle();
                                float rr = Rng.Range(1.2f, 2.6f);
                                o.AiDistractPos = ResolveStaticCollision(Arena.ClampToBounds(p.Pos + new Vec2((float)Math.Cos(ang), (float)Math.Sin(ang)) * rr, 0.5f), 0.45f);
                                o.AiDistractTimer = Config.BalloonLureDuration;
                                o.AiStandoffTimer = 0f;
                                o.AiStandoffTargetId = -1;
                                lured++;
                            }
                            if (c.IsHuman) Emit(SimEventKind.Item, lured > 0 ? "放开了气球！附近的 " + lured + " 只基米被吸引过去了" : "放开了气球，但它飘走了…", c.Id);
                        }
                        return;
                    case PropType.MysteryButton:
                        if (p.Available)
                        {
                            p.Available = false;
                            p.Timer = Config.ButtonCooldown;
                            MarkItem(c, PropType.MysteryButton);
                            MarkConsume(c);
                            PressMysteryButton(c, p);
                        }
                        return;
                    case PropType.Firecracker:
                        if (p.Available && !p.On)
                        {
                            p.Available = false;
                            p.On = true;
                            p.Timer = Config.FirecrackerFuse;
                            MarkItem(c, PropType.Firecracker);
                            MarkConsume(c);
                            if (c.IsHuman) Emit(SimEventKind.Item, "点燃了鞭炮箱！" + Config.FirecrackerFuse.ToString("0.#") + " 秒后爆炸，快跑！", c.Id);
                        }
                        return;
                    case PropType.ShockBox:
                        if (p.Available)
                        {
                            p.Available = false;
                            p.Timer = Config.ShockRespawn;
                            MarkItem(c, PropType.ShockBox);
                            MarkConsume(c);
                            ShockZap(c, p);
                        }
                        return;
                }
            }

            // Nothing in reach: E does nothing (casual grooming is on its own key, G).
        }

        /// <summary>Dedicated groom / nap key handler. Complies with rule duties first, otherwise grooms in place.</summary>
        private void HandleGroom(Cat c)
        {
            if (c == null || c.Dead) return;
            if ((ActiveRule == RuleType.Grooming || ActiveRule == RuleType.Nap) && c.GroomDutyActive)
            {
                BusyKind kind = ActiveRule == RuleType.Nap ? BusyKind.Nap : BusyKind.Groom;
                c.GroomDutyActive = false;
                StartBusy(c, CatState.Grooming, kind, Config.GroomDuration, -1);
                if (c.IsHuman) Emit(SimEventKind.Groom, kind == BusyKind.Nap ? "趴下打盹，守则遵守 ✓" : "舔毛中，守则遵守 ✓", c.Id);
                return;
            }
            StartBusy(c, CatState.Grooming, BusyKind.Groom, Config.GroomDuration, -1);
        }

        private void StartBusy(Cat c, CatState state, BusyKind kind, float duration, int propId)
        {
            c.State = state;
            c.StateTimer = duration;
            c.Busy = kind;
            c.BusyPropId = propId;
            c.Vel = Vec2.Zero;
            c.WantAttack = false;
            c.HeavyWindup = 0f; c.HeavyDashTimer = 0f; c.HeavyRecover = 0f;
            c.HeavyCharging = false; c.HeavyChargeTimer = 0f;
        }

        // ------------------------------------------------------------------ bell passing

        private void PassBell(Cat c)
        {
            if (c.Carry != CarryKind.Bell) return;
            Prop bell = GetProp(c.CarryPropId);
            if (bell == null)
            {
                c.Carry = CarryKind.None;
                c.CarryPropId = -1;
                return;
            }
            Vec2 fdir = new Vec2((float)Math.Cos(c.Facing), (float)Math.Sin(c.Facing));
            Cat best = null;
            float bestD = Config.BellPassRange;
            for (int i = 0; i < Cats.Count; i++)
            {
                Cat t = Cats[i];
                if (t == c || t.Dead || t.IsHidden || t.State == CatState.PlayDead || t.State == CatState.Perch) continue;
                if (t.Carry == CarryKind.Bell) continue;
                Vec2 d = t.Pos - c.Pos;
                float dist = d.Length;
                if (dist > bestD || dist < 1e-3f) continue;
                if (Vec2.Dot(fdir, d / dist) < -0.1f) continue; // roughly in front
                bestD = dist;
                best = t;
            }
            c.Carry = CarryKind.None;
            c.CarryPropId = -1;
            bell.CarrierId = -1;
            bell.Available = false;
            if (best != null)
            {
                bell.InFlight = true;
                bell.FlyFrom = c.Pos;
                bell.FlyTo = best.Pos;
                bell.FlyDuration = Config.BellFlightTime;
                bell.FlyTimer = bell.FlyDuration;
                bell.ThrowerId = c.Id;
                bell.TargetId = best.Id;
                Emit(SimEventKind.Info, c.Name + " 把铃铛传向 " + best.Name + "！");
            }
            else
            {
                Vec2 land = ResolveStaticCollision(c.Pos + fdir * 2.4f, 0.2f);
                bell.Pos = land;
                bell.Available = true;
                bell.InFlight = false;
                bell.TargetId = -1;
                Emit(SimEventKind.Info, c.Name + " 把铃铛扔在了地上");
            }
        }

        private void CatchBell(Cat c)
        {
            int pid = c.IncomingBellPropId;
            c.IncomingBellPropId = -1;
            c.BellCatchTimer = 0f;
            Prop bell = GetProp(pid);
            if (bell == null || bell.Type != PropType.Bell) return;
            bell.InFlight = false;
            bell.TargetId = -1;
            bell.CarrierId = c.Id;
            bell.Available = false;
            bell.Pos = c.Pos;
            c.Carry = CarryKind.Bell;
            c.CarryPropId = bell.Id;
            Emit(SimEventKind.Item, c.Name + " 接住了铃铛！", c.Id);
        }

        private void MissBell(Cat c)
        {
            int pid = c.IncomingBellPropId;
            c.IncomingBellPropId = -1;
            c.BellCatchTimer = 0f;
            Prop bell = GetProp(pid);
            if (bell == null || bell.TargetId != c.Id || bell.CarrierId >= 0) return;
            Emit(SimEventKind.Info, c.Name + " 没接住铃铛，被砸到了！", c.Id);
            bell.TargetId = -1;
            bell.InFlight = false;
            bell.Available = true;
            bell.Pos = c.Pos;
            if (!c.Dead) DamageCat(c, Config.BellMissDamage, bell.ThrowerId, false);
        }

        // ------------------------------------------------------------------ critters

        private Critter SpawnCritterRandom()
        {
            int active = 0;
            for (int i = 0; i < Critters.Count; i++) if (Critters[i].Active) active++;
            if (active >= Config.CritterMax) return null;
            for (int attempt = 0; attempt < 20; attempt++)
            {
                Vec2 p = Arena.RandomWalkable(ref Rng, 1.0f);
                if (IsNearSolidProp(p, 0.8f)) continue;
                return CreateCritter(p);
            }
            return CreateCritter(Arena.RandomWalkable(ref Rng, 1.0f));
        }

        private Critter SpawnCritterNear(Vec2 origin, float spread)
        {
            for (int attempt = 0; attempt < 12; attempt++)
            {
                float ang = Rng.Angle();
                float r = Rng.Range(0.6f, spread + 0.4f);
                Vec2 p = origin + new Vec2((float)Math.Cos(ang), (float)Math.Sin(ang)) * r;
                p = ResolveStaticCollision(Arena.ClampToBounds(p, 0.5f), 0.5f);
                if (IsNearSolidProp(p, 0.5f)) continue;
                return CreateCritter(p);
            }
            return CreateCritter(origin);
        }

        private Critter CreateCritter(Vec2 p)
        {
            CritterKind kind = Rng.Chance(0.5f) ? CritterKind.Mouse : CritterKind.Bird;
            var cr = new Critter
            {
                Id = _nextCritterId++,
                Kind = kind,
                Pos = p,
                Facing = Rng.Angle(),
                Lifetime = Config.CritterLifetime,
                WanderTimer = 0f,
                Active = true
            };
            Critters.Add(cr);
            Emit(SimEventKind.Info, kind == CritterKind.Mouse ? "一只老鼠窜了出来！" : "一只小鸟落到了街角！");
            return cr;
        }

        private void UpdateCritters(float dt)
        {
            _critterSpawnTimer -= dt;
            int active = 0;
            for (int i = 0; i < Critters.Count; i++) if (Critters[i].Active) active++;
            if (_critterSpawnTimer <= 0f)
            {
                if (active < Config.CritterMax) SpawnCritterRandom();
                _critterSpawnTimer = Config.CritterSpawnInterval * (0.75f + Rng.NextFloat() * 0.5f);
            }

            for (int i = 0; i < Critters.Count; i++)
            {
                Critter cr = Critters[i];
                if (!cr.Active) continue;
                cr.Lifetime -= dt;
                if (cr.Lifetime <= 0f)
                {
                    cr.Active = false;
                    continue;
                }

                Cat threat = null;
                float best = 3.4f;
                for (int k = 0; k < Cats.Count; k++)
                {
                    Cat c = Cats[k];
                    if (c.Dead || c.IsHidden || c.State == CatState.PlayDead || c.State == CatState.Perch) continue;
                    float d = Vec2.Distance(c.Pos, cr.Pos);
                    if (d < best) { best = d; threat = c; }
                }
                cr.WanderTimer -= dt;
                if (threat != null)
                {
                    Vec2 away = cr.Pos - threat.Pos;
                    if (away.SqrLength < 1e-4f) away = new Vec2(1f, 0f);
                    cr.Vel = away.Normalized * Config.CritterSpeed * 1.3f;
                }
                else if (cr.WanderTimer <= 0f)
                {
                    cr.WanderTimer = 0.7f + Rng.NextFloat() * 0.9f;
                    float ang = Rng.Angle();
                    cr.Vel = new Vec2((float)Math.Cos(ang), (float)Math.Sin(ang)) * Config.CritterSpeed * 0.7f;
                }

                Vec2 np = cr.Pos + cr.Vel * dt;
                float minX = -Arena.HalfW + 0.6f, maxX = Arena.HalfW - 0.6f;
                float minY = -Arena.HalfH + 0.6f, maxY = Arena.HalfH - 0.6f;
                if (np.X < minX) { np.X = minX; cr.Vel.X = Math.Abs(cr.Vel.X); cr.WanderTimer = 0f; }
                if (np.X > maxX) { np.X = maxX; cr.Vel.X = -Math.Abs(cr.Vel.X); cr.WanderTimer = 0f; }
                if (np.Y < minY) { np.Y = minY; cr.Vel.Y = Math.Abs(cr.Vel.Y); cr.WanderTimer = 0f; }
                if (np.Y > maxY) { np.Y = maxY; cr.Vel.Y = -Math.Abs(cr.Vel.Y); cr.WanderTimer = 0f; }
                if (Arena.IsBlocked(np, 0.3f) || IsNearSolidProp(np, 0.3f))
                {
                    np = cr.Pos;
                    cr.Vel = cr.Vel * -0.8f;
                    cr.WanderTimer = 0f;
                }
                cr.Pos = np;
                if (cr.Vel.SqrLength > 0.01f) cr.Facing = (float)Math.Atan2(cr.Vel.Y, cr.Vel.X);
            }
        }

        // ------------------------------------------------------------------ rules

        private void UpdateRuleTimer(float dt)
        {
            if (ActiveRule != RuleType.None)
            {
                RuleTimeLeft -= dt;
                if (RuleTimeLeft <= 0f) EndRule();
            }
            else if (PendingRule != RuleType.None)
            {
                // 5-second preparation warning: nothing is enforced yet, players can get ready.
                RulePrepLeft -= dt;
                if (RulePrepLeft <= 0f)
                {
                    RuleType r = PendingRule;
                    PendingRule = RuleType.None;
                    RulePrepLeft = 0f;
                    BeginRule(r);
                }
            }
            else
            {
                _nextRuleTimer -= dt;
                if (_nextRuleTimer <= 0f) StartRule(PickNextRule());
            }
        }

        private RuleType PickNextRule()
        {
            var all = new List<RuleType>(10);
            var diffCat = new List<RuleType>(10);
            for (int r = 1; r <= 10; r++)
            {
                var rt = (RuleType)r;
                if (rt == _lastRule) continue;
                if (rt == RuleType.AwayFromPond && !HasPond()) continue;
                all.Add(rt);
                if (RuleCategoryOf(rt) != _lastCategory) diffCat.Add(rt);
            }
            var pool = diffCat.Count > 0 ? diffCat : all;
            if (pool.Count == 0) return RuleType.Grooming;
            return pool[Rng.Range(0, pool.Count)];
        }

        private bool HasPond()
        {
            for (int i = 0; i < Props.Count; i++) if (Props[i].Type == PropType.Pond) return true;
            return false;
        }

        private Prop FindPond()
        {
            for (int i = 0; i < Props.Count; i++) if (Props[i].Type == PropType.Pond) return Props[i];
            return null;
        }

        /// <summary>Announces an upcoming rule: it becomes active only after RulePrepTime seconds.</summary>
        private void StartRule(RuleType rule)
        {
            if (rule == RuleType.AwayFromPond && !HasPond()) rule = RuleType.QuietTime;
            PendingRule = rule;
            RulePrepLeft = Config.RulePrepTime;
            Emit(SimEventKind.Info, "守则预告：「" + RuleShortName(rule) + "」将在 " + Config.RulePrepTime.ToString("0.#") + " 秒后生效，请做好准备", -1, -1, rule);
        }

        private void BeginRule(RuleType rule)
        {
            if (rule == RuleType.AwayFromPond && !HasPond()) rule = RuleType.QuietTime;
            PendingRule = RuleType.None;
            RulePrepLeft = 0f;
            _ruleInstance++;
            _lastRule = rule;
            _lastCategory = RuleCategoryOf(rule);
            ActiveRule = rule;
            ActiveRuleCategory = RuleCategoryOf(rule);
            RuleTabooCatId = -1;
            RuleZoneCenter = Vec2.Zero;
            RuleZoneRadius = 0f;
            string announcement = RuleAnnouncement(rule);

            switch (rule)
            {
                case RuleType.Grooming:
                case RuleType.Nap:
                    RuleDuration = Config.GroomReactionWindow + 0.6f;
                    for (int i = 0; i < Cats.Count; i++)
                    {
                        Cat c = Cats[i];
                        if (c.Dead) continue;
                        c.GroomDutyActive = true;
                        c.GroomDutyTimer = Config.GroomReactionWindow;
                        c.AiGroomDelay = 0.35f + Rng.NextFloat() * 1.9f;
                    }
                    break;
                case RuleType.QuietTime:
                    RuleDuration = Config.QuietTimeDuration;
                    break;
                case RuleType.PeaceTime:
                    RuleDuration = Config.PeaceTimeDuration;
                    break;
                case RuleType.RestrictedZone:
                    RuleDuration = Config.RestrictedZoneDuration;
                    RuleZoneRadius = Config.RestrictedZoneRadius;
                    RuleZoneCenter = PickOpenCenter();
                    break;
                case RuleType.TabooCat:
                {
                    RuleDuration = Config.TabooDuration;
                    var alive = new List<int>();
                    for (int i = 0; i < Cats.Count; i++) if (!Cats[i].Dead) alive.Add(i);
                    if (alive.Count > 0)
                    {
                        RuleTabooCatId = alive[Rng.Range(0, alive.Count)];
                        announcement = "【怪诞】无名之基米！" + Config.TabooDuration.ToString("0.#") + " 秒内不得靠近「" + Cats[RuleTabooCatId].Name + "」（紫圈标记）";
                    }
                    break;
                }
                case RuleType.ReverseWalk:
                    RuleDuration = Config.ReverseWalkDuration;
                    break;
                case RuleType.SocialDistance:
                    RuleDuration = Config.SocialDistanceDuration;
                    break;
                case RuleType.AwayFromPond:
                {
                    Prop pond = FindPond();
                    RuleDuration = Config.AwayFromPondDuration;
                    RuleZoneCenter = pond.Pos;
                    RuleZoneRadius = pond.Radius + Config.PondZoneExtra;
                    break;
                }
                case RuleType.NoVandalism:
                    RuleDuration = Config.NoVandalismDuration;
                    break;
            }

            RuleTimeLeft = RuleDuration;
            Emit(SimEventKind.RuleStart, announcement, -1, -1, rule);
        }

        private Vec2 PickOpenCenter()
        {
            for (int attempt = 0; attempt < 80; attempt++)
            {
                Vec2 p = Arena.RandomWalkable(ref Rng, 2.0f);
                if (IsNearSolidProp(p, Config.RestrictedZoneRadius * 0.4f)) continue;
                return p;
            }
            return new Vec2(0f, 3.5f);
        }

        private void EndRule()
        {
            if (ActiveRule == RuleType.None) return;
            for (int i = 0; i < Cats.Count; i++)
            {
                Cat c = Cats[i];
                c.GroomDutyActive = false;
                if (!c.Dead && c.LastViolatedInstance != _ruleInstance)
                {
                    c.ScoreRules += Config.RuleScorePerPass;
                    if (c.IsHuman) Emit(SimEventKind.Info, "守则遵守完成！守则 +" + Config.RuleScorePerPass, c.Id);
                }
            }
            ActiveRule = RuleType.None;
            ActiveRuleCategory = RuleCategory.None;
            RuleTabooCatId = -1;
            RuleZoneCenter = Vec2.Zero;
            RuleZoneRadius = 0f;
            RuleTimeLeft = 0f;
            RuleDuration = 0f;
            _nextRuleTimer = _ruleInterval;
        }

        private void FlagViolation(Cat violator, RuleType rule)
        {
            if (violator.Dead) return;
            if (violator.LastViolatedInstance == _ruleInstance) return;
            violator.LastViolatedInstance = _ruleInstance;
            violator.ProtestTimer = Config.ProtestDuration;
            violator.ScoreRules = Math.Max(0, violator.ScoreRules - Config.HideDetectedPenalty);

            // Rules are not enforced by force or attacks: nearby AI cats gather around and protest (hisss / standoff).
            float gazeR2 = Config.ViolationGazeRadius * Config.ViolationGazeRadius;
            int gazers = 0;
            for (int i = 0; i < Cats.Count; i++)
            {
                Cat other = Cats[i];
                if (other == violator || other.Dead) continue;
                if (Vec2.SqrDistance(other.Pos, violator.Pos) > gazeR2) continue;
                if (other.State == CatState.Reflex || other.State == CatState.InBox || other.State == CatState.PlayDead) continue;
                other.GazeTimer = Config.GazeDuration;
                other.GazeTargetId = violator.Id;
                gazers++;
                if (other.Kind == CatKind.Ai)
                {
                    other.AiStandoffTargetId = violator.Id;
                    other.AiStandoffTimer = Math.Max(other.AiStandoffTimer, Config.ProtestDuration);
                }
            }

            string extra = gazers > 0 ? "附近 " + gazers + " 只基米围过来示威" : "附近没有基米看见";
            Emit(SimEventKind.Violation,
                violator.Name + " 没有遵守守则「" + RuleShortName(rule) + "」！" + extra,
                violator.Id, -1, rule);
        }

        // ------------------------------------------------------------------ vehicles & lights

        private float TargetCarSpeed()
        {
            switch (Phase)
            {
                case GamePhase.Mid: return Config.CarSpeedMid;
                case GamePhase.Late: return Config.CarSpeedLate;
                default: return Config.CarSpeedEarly;
            }
        }

        private void UpdateVehicles(float dt)
        {
            float target = TargetCarSpeed();
            for (int i = 0; i < Vehicles.Count; i++)
            {
                Vehicle v = Vehicles[i];
                if (v.Parked)
                {
                    if (Phase == GamePhase.Late)
                    {
                        v.LaunchDelay -= dt;
                        if (v.LaunchDelay <= 0f)
                        {
                            v.Parked = false;
                            v.Launched = true;
                            v.RouteDist = Arena.NearestLoopDist(v.Pos);
                            v.Speed = target * 0.6f;
                            Emit(SimEventKind.Info, "一辆停着的车突然启动了！");
                        }
                    }
                }
                else
                {
                    v.Speed += (target - v.Speed) * Math.Min(1f, dt * 1.5f);
                    v.RouteDist += v.Speed * dt;
                    Vec2 dir;
                    Vec2 p = Arena.LoopPoint(v.RouteDist, out dir);
                    v.Pos = p;
                    v.Dir = dir;
                }
            }
        }

        private LightSpot SpawnLight()
        {
            int activeCount = 0;
            for (int i = 0; i < Lights.Count; i++) if (Lights[i].Active) activeCount++;
            if (activeCount >= 2) return null;
            Vec2 p = Arena.RandomWalkable(ref Rng, 1.2f);
            return SpawnLightAt(p);
        }

        private LightSpot SpawnLightAt(Vec2 pos)
        {
            float ang = Rng.Angle();
            var l = new LightSpot
            {
                Id = _nextLightId++,
                Pos = pos,
                Vel = new Vec2((float)Math.Cos(ang), (float)Math.Sin(ang)) * 2.4f,
                Timer = Config.LightLifetime,
                Active = true
            };
            Lights.Add(l);
            Emit(SimEventKind.Info, "一道光点出现了！附近的基米会不由自主地追过去");
            return l;
        }

        private LightSpot SpawnLightNear(Vec2 origin)
        {
            float ang = Rng.Angle();
            Vec2 dir = new Vec2((float)Math.Cos(ang), (float)Math.Sin(ang));
            Vec2 p = ResolveStaticCollision(Arena.ClampToBounds(origin + dir * 2.4f, 1.2f), 1.0f);
            LightSpot l = SpawnLightAt(p);
            float tang = ang + (float)(Math.PI * 0.5);
            l.Vel = new Vec2((float)Math.Cos(tang), (float)Math.Sin(tang)) * 2.2f;
            return l;
        }

        private void UpdateLights(float dt)
        {
            float minX = -Arena.HalfW + 1.2f;
            float maxX = Arena.HalfW - 1.2f;
            float minY = -Arena.HalfH + 1.2f;
            float maxY = Arena.HalfH - 1.2f;
            for (int i = 0; i < Lights.Count; i++)
            {
                LightSpot l = Lights[i];
                if (!l.Active) continue;
                l.Timer -= dt;
                if (l.Timer <= 0f)
                {
                    l.Active = false;
                    continue;
                }
                Vec2 np = l.Pos + l.Vel * dt;
                if (np.X < minX) { np.X = minX; l.Vel.X = Math.Abs(l.Vel.X); }
                if (np.X > maxX) { np.X = maxX; l.Vel.X = -Math.Abs(l.Vel.X); }
                if (np.Y < minY) { np.Y = minY; l.Vel.Y = Math.Abs(l.Vel.Y); }
                if (np.Y > maxY) { np.Y = maxY; l.Vel.Y = -Math.Abs(l.Vel.Y); }
                l.Pos = np;
            }
        }

        // ------------------------------------------------------------------ reflexes & stress

        private void TryTriggerProximityReflexes(Cat c)
        {
            if (c.HideCooldown <= 0f)
            {
                Vehicle best = null;
                float bestD = float.MaxValue;
                for (int i = 0; i < Vehicles.Count; i++)
                {
                    Vehicle v = Vehicles[i];
                    float trigger = v.Length * 0.5f + Config.HideTriggerExtra;
                    float d = Vec2.Distance(c.Pos, v.Pos);
                    if (d < trigger && d < bestD)
                    {
                        bestD = d;
                        best = v;
                    }
                }
                if (best != null)
                {
                    StartHideReflex(c, best);
                    return;
                }
            }

            if (c.CritterCooldown <= 0f && !c.IsHidden)
            {
                float trigger2 = Config.CritterTriggerRadius * Config.CritterTriggerRadius;
                for (int i = 0; i < Critters.Count; i++)
                {
                    Critter cr = Critters[i];
                    if (!cr.Active) continue;
                    if (Vec2.SqrDistance(cr.Pos, c.Pos) <= trigger2)
                    {
                        StartChaseCritter(c, cr);
                        return;
                    }
                }
            }

            if (c.LightCooldown <= 0f)
            {
                float trigger2 = Config.LightTriggerRadius * Config.LightTriggerRadius;
                for (int i = 0; i < Lights.Count; i++)
                {
                    LightSpot l = Lights[i];
                    if (!l.Active) continue;
                    if (Vec2.SqrDistance(l.Pos, c.Pos) <= trigger2)
                    {
                        StartChaseLight(c, l);
                        return;
                    }
                }
            }
        }

        private void CancelActionLock(Cat c)
        {
            c.Busy = BusyKind.None;
            c.BusyPropId = -1;
            c.HeavyWindup = 0f;
            c.HeavyDashTimer = 0f;
            c.HeavyRecover = 0f;
            c.HeavyCharging = false;
            c.HeavyChargeTimer = 0f;
            c.SkillAnimTimer = 0f;
            c.HissTimer = 0f;
            c.YowlTimer = 0f;
            c.PalmDashTimer = 0f;
        }

        private void StartHideReflex(Cat c, Vehicle v)
        {
            c.State = CatState.Reflex;
            c.Reflex = ReflexType.HideUnderCar;
            c.ReflexTimer = Config.HideDuration;
            c.ReflexVehicleId = v.Id;
            c.UnderVehicleId = -1;
            c.CarDamageAccum = 0f;
            c.StateTimer = 0f;
            CancelActionLock(c);
            if (c.IsHuman) Emit(SimEventKind.Reflex, "躲车底反射！自动冲向车底 " + Config.HideDuration.ToString("0.#") + " 秒", c.Id);
        }

        private void StartChaseLight(Cat c, LightSpot l)
        {
            c.State = CatState.Reflex;
            c.Reflex = ReflexType.ChaseLight;
            c.ReflexTimer = Config.LightChaseDuration;
            c.ReflexLightId = l.Id;
            c.LightCooldown = Config.LightChaseCooldown + Config.LightChaseDuration;
            c.StateTimer = 0f;
            CancelActionLock(c);
            if (c.IsHuman) Emit(SimEventKind.Reflex, "追光反射！控制失效 " + Config.LightChaseDuration.ToString("0.#") + " 秒", c.Id);
        }

        private void StartChaseCritter(Cat c, Critter cr)
        {
            c.State = CatState.Reflex;
            c.Reflex = ReflexType.ChaseCritter;
            c.ReflexTimer = Config.CritterChaseDuration;
            c.ReflexCritterId = cr.Id;
            c.CritterCooldown = Config.CritterCooldown + Config.CritterChaseDuration;
            c.StateTimer = 0f;
            CancelActionLock(c);
            if (c.IsHuman) Emit(SimEventKind.Reflex, "追猎反射！控制失效 " + Config.CritterChaseDuration.ToString("0.#") + " 秒", c.Id);
        }

        /// <summary>Stress reflex after taking a hit: short flinch then an involuntary dash away from the attacker.</summary>
        private void StartStress(Cat c, Cat attacker)
        {
            c.State = CatState.Reflex;
            c.Reflex = ReflexType.PuffUp;
            c.ReflexTimer = Config.StressLock;
            c.StateTimer = 0f;
            c.UnderVehicleId = -1;
            CancelActionLock(c);
            c.PuffCooldown = Config.PuffCooldown;
            if (attacker != null && attacker != c)
            {
                Vec2 away = c.Pos - attacker.Pos;
                if (away.SqrLength < 1e-4f)
                {
                    float ang = Rng.Angle();
                    away = new Vec2((float)Math.Cos(ang), (float)Math.Sin(ang));
                }
                c.StressDir = away.Normalized;
                BuildStressPath(c, c.StressDir);
                c.StressDashTimer = Config.StressLock + Config.StressDashDuration;
            }
            else
            {
                c.StressDir = Vec2.Zero;
                c.StressPath = null;
                c.StressPathIndex = 0;
                c.StressDashTimer = 0f;
            }
            if (c.IsHuman) Emit(SimEventKind.Reflex, "应激反射：炸毛！短定身后会以最快速度折线乱窜", c.Id);
        }

        /// <summary>
        /// Plans a zigzag escape polyline of more than 3 points starting from the cat's position:
        /// every joint turns by 20-50 degrees (alternating sides), each segment 1.3-1.9m.
        /// </summary>
        private void BuildStressPath(Cat c, Vec2 initialDir)
        {
            int n = Math.Max(4, Config.StressPathPoints);
            var pts = new Vec2[n];
            pts[0] = c.Pos;
            double ang;
            if (initialDir.SqrLength > 1e-4f) ang = Math.Atan2(initialDir.Y, initialDir.X);
            else ang = Rng.Angle();
            int sign = Rng.Chance(0.5f) ? 1 : -1;
            Vec2 cur = c.Pos;
            for (int i = 1; i < n; i++)
            {
                Vec2 best = Vec2.Zero;
                double bestAng = ang;
                bool found = false;
                for (int attempt = 0; attempt < 8 && !found; attempt++)
                {
                    float turn = Rng.Range(Config.StressTurnMinDeg, Config.StressTurnMaxDeg) * (float)(Math.PI / 180.0);
                    double candAng = ang + sign * turn;
                    float len = Rng.Range(Config.StressSegMin, Config.StressSegMax);
                    Vec2 dir = new Vec2((float)Math.Cos(candAng), (float)Math.Sin(candAng));
                    Vec2 cand = cur + dir * len;
                    Vec2 resolved = ResolveStaticCollision(Arena.ClampToBounds(cand, Config.CatRadius), Config.CatRadius);
                    if (Vec2.Distance(resolved, cur) >= 0.4f)
                    {
                        best = resolved;
                        bestAng = candAng;
                        found = true;
                    }
                    sign = -sign;
                }
                if (!found)
                {
                    // Tight spot: keep an allowed turn angle and take a short step; collision still applies while running.
                    float turn = Rng.Range(Config.StressTurnMinDeg, Config.StressTurnMaxDeg) * (float)(Math.PI / 180.0);
                    bestAng = ang + sign * turn;
                    Vec2 dir = new Vec2((float)Math.Cos(bestAng), (float)Math.Sin(bestAng));
                    best = Arena.ClampToBounds(cur + dir * 0.7f, Config.CatRadius);
                    if (Vec2.Distance(best, cur) < 0.15f) best = cur + dir * 0.3f;
                }
                pts[i] = best;
                cur = best;
                ang = bestAng;
            }
            c.StressPath = pts;
            c.StressPathIndex = 1;
        }

        /// <summary>The cat's current top speed (sprint + active buffs).</summary>
        public float StressMaxSpeed(Cat c)
        {
            float sp = Config.CatSpeed * Config.SprintSpeedFactor;
            if (c.StegoTimer > 0f) sp *= Config.StegoSpeedMult;
            if (c.CatnipTimer > 0f) sp *= Config.CatnipSpeedBonus;
            if (c.WearingBag) sp *= Config.PaperBagSpeedFactor;
            return sp;
        }

        private void ApplyStartle(Cat target, Vec2 fromPos, float duration, float push)
        {
            if (target.Dead || target.IsHidden) return;
            if (target.State == CatState.Reflex || target.State == CatState.InBox || target.State == CatState.PlayDead || target.State == CatState.Perch) return;
            target.State = CatState.Reflex;
            target.Reflex = ReflexType.Startle;
            target.ReflexTimer = duration;
            target.StateTimer = 0f;
            CancelActionLock(target);
            if (push > 0f)
            {
                Vec2 away = target.Pos - fromPos;
                if (away.SqrLength < 1e-4f)
                {
                    float ang = Rng.Angle();
                    away = new Vec2((float)Math.Cos(ang), (float)Math.Sin(ang));
                }
                target.Vel += away.Normalized * push;
                // small immediate nudge so even a flinching cat is visibly shoved
                target.Pos = ResolveStaticCollision(target.Pos + away.Normalized * (push * 0.14f), Config.CatRadius);
            }
            if (target.IsHuman) Emit(SimEventKind.Reflex, "被哈了！应激定身 " + duration.ToString("0.##") + " 秒", target.Id);
        }

        private void EndReflex(Cat c)
        {
            ReflexType rt = c.Reflex;
            if (rt == ReflexType.HideUnderCar)
            {
                if (c.UnderVehicleId >= 0)
                {
                    Vehicle v = GetVehicle(c.UnderVehicleId);
                    if (v != null)
                    {
                        Vec2 side = new Vec2(-v.Dir.Y, v.Dir.X);
                        float off = v.Width * 0.5f + Config.CatRadius + 0.45f;
                        Vec2 a = ResolveStaticCollision(v.Pos + side * off, Config.CatRadius);
                        Vec2 b = ResolveStaticCollision(v.Pos - side * off, Config.CatRadius);
                        c.Pos = Arena.IsBlocked(a, Config.CatRadius) ? b : a;
                    }
                    c.UnderVehicleId = -1;
                }
                c.HideCooldown = Config.HideCooldown;
            }
            c.Reflex = ReflexType.None;
            c.ReflexVehicleId = -1;
            c.ReflexLightId = -1;
            c.ReflexCritterId = -1;
            c.CarDamageAccum = 0f;
            c.State = CatState.Normal;
            c.StateTimer = 0f;
            c.ReflexTimer = 0f;
            c.Busy = BusyKind.None;
            c.BusyPropId = -1;
        }

        private void UpdateHideReflex(Cat c, float dt)
        {
            Vehicle v = c.ReflexVehicleId >= 0 && c.ReflexVehicleId < Vehicles.Count ? Vehicles[c.ReflexVehicleId] : null;
            if (v == null)
            {
                EndReflex(c);
                return;
            }

            if (c.UnderVehicleId >= 0)
            {
                c.Pos = v.Pos;
                c.Facing = (float)Math.Atan2(v.Dir.Y, v.Dir.X);
                if (!v.Parked && v.Speed > 0.5f)
                {
                    // The car started moving while the cat was under it: instant hit + stress.
                    CarHitsCat(c, v);
                    return;
                }
            }
            else
            {
                Vec2 to = v.Pos - c.Pos;
                float d = to.Length;
                if (d <= 0.6f)
                {
                    if (!v.Parked && v.Speed > 0.5f)
                    {
                        // Reached a moving car: no hiding under it — instant 2 damage and stress reflex.
                        CarHitsCat(c, v);
                        return;
                    }
                    c.UnderVehicleId = v.Id;
                    c.Pos = v.Pos;
                }
                else
                {
                    Vec2 step = to / d * Math.Min(d, Config.HideDashSpeed * dt);
                    c.Pos = ResolveStaticCollision(c.Pos + step, Config.CatRadius);
                    c.Facing = (float)Math.Atan2(to.Y, to.X);
                }
            }
        }

        /// <summary>Reaching (or being under) a moving car: instantly lose 2 HP and pop into the stress reflex.</summary>
        private void CarHitsCat(Cat c, Vehicle v)
        {
            Vec2 side = new Vec2(-v.Dir.Y, v.Dir.X);
            if (Rng.Chance(0.5f)) side = -side;
            float off = v.Width * 0.5f + Config.CatRadius + 0.35f;
            c.UnderVehicleId = -1;
            c.ReflexVehicleId = -1;
            c.HideCooldown = Config.HideCooldown;
            c.Pos = ResolveStaticCollision(v.Pos + side * off, Config.CatRadius);
            c.Facing = (float)Math.Atan2(side.Y, side.X);
            c.Reflex = ReflexType.None;
            c.State = CatState.Normal;
            c.StateTimer = 0f;
            c.ReflexTimer = 0f;
            CancelActionLock(c);
            DamageCat(c, Config.MovingCarHitDamage, -1, true);
            if (c.Dead) return;
            StartStress(c, null);
            c.StressDir = side;
            BuildStressPath(c, side);
            c.StressDashTimer = Config.StressLock + Config.StressDashDuration;
            if (c.IsHuman) Emit(SimEventKind.Reflex, "被行驶的车撞到了！-" + ((int)Math.Round(Config.MovingCarHitDamage)) + " 血，吓得炸毛乱窜！", c.Id);
        }

        private void UpdateChaseLightReflex(Cat c, float dt)
        {
            LightSpot l = null;
            for (int i = 0; i < Lights.Count; i++)
            {
                if (Lights[i].Id == c.ReflexLightId) { l = Lights[i]; break; }
            }
            if (l == null || !l.Active)
            {
                EndReflex(c);
                return;
            }
            Vec2 to = l.Pos - c.Pos;
            float d = to.Length;
            if (d > 0.25f)
            {
                Vec2 step = to / d * Math.Min(d, Config.CatSpeed * 1.05f * dt);
                c.Pos = ResolveStaticCollision(c.Pos + step, Config.CatRadius);
                c.Facing = (float)Math.Atan2(to.Y, to.X);
            }
        }

        private void UpdateChaseCritterReflex(Cat c, float dt)
        {
            Critter cr = null;
            for (int i = 0; i < Critters.Count; i++)
            {
                if (Critters[i].Id == c.ReflexCritterId) { cr = Critters[i]; break; }
            }
            if (cr == null || !cr.Active)
            {
                EndReflex(c);
                return;
            }
            Vec2 to = cr.Pos - c.Pos;
            float d = to.Length;
            if (d <= Config.CritterCatchRadius)
            {
                cr.Active = false;
                c.Hp = Math.Min(c.MaxHp, c.Hp + (int)Math.Round(Config.CritterCatchHeal));
                Emit(SimEventKind.Item, c.IsHuman ? "抓到猎物了！回了点血" : (c.Name + " 抓到了猎物"), c.Id);
                EndReflex(c);
                return;
            }
            Vec2 step = to / d * Math.Min(d, Config.CatSpeed * Config.CritterChaseSpeedFactor * dt);
            c.Pos = ResolveStaticCollision(c.Pos + step, Config.CatRadius);
            c.Facing = (float)Math.Atan2(to.Y, to.X);
        }

        // ------------------------------------------------------------------ new combat actions

        /// <summary>Heavy attack step 1: holding the key starts charging (no stamina/cooldown spent yet).</summary>
        private void StartHeavyCharge(Cat c)
        {
            if (c.HeavyCharging || c.HeavyDashTimer > 0f) return;
            if (c.Stamina < Config.HeavyStaminaCost) return;
            c.HeavyCharging = true;
            c.HeavyChargeTimer = 0f;
            c.HeavyWindup = Config.HeavyMaxCharge; // mirror used by locks / rig / snapshot while charging
            c.HeavyDashTimer = 0f;
            c.HeavyRecover = 0f;
            c.HeavyHitDone = false;
            c.WantAttack = false;
        }

        /// <summary>Heavy attack step 2: releasing the key triggers the dash (stamina + cooldown are paid here).</summary>
        private void TriggerHeavy(Cat c)
        {
            if (!c.HeavyCharging) return;
            bool chargedEnough = c.HeavyChargeTimer >= Config.HeavyMinCharge;
            c.HeavyCharging = false;
            c.HeavyChargeTimer = 0f;
            c.HeavyWindup = 0f;
            if (c.Dead || c.State != CatState.Normal || c.IsHidden) return;
            if (!chargedEnough)
            {
                // Released before the charge threshold: it was just a light attack (no heavy stamina/cooldown).
                if (c.AttackCooldown <= 0f) c.WantAttack = true;
                return;
            }
            if (c.Stamina < Config.HeavyStaminaCost) return;
            c.Stamina -= Config.HeavyStaminaCost;
            c.HeavyCooldown = Config.HeavyCooldown;
            c.HeavyDashTimer = Config.HeavyDashTime;
            c.HeavyRecover = 0f;
            c.HeavyHitDone = false;
            c.WantAttack = false;
            // Heavy is a dash-class move: sprinting during QuietTime violates the rule for humans.
            if (ActiveRule == RuleType.QuietTime && c.IsHuman) FlagViolation(c, RuleType.QuietTime);
        }

        private bool IsAttackableProp(Prop p)
        {
            if (p == null || p.Broken) return false;
            return p.Type == PropType.CardboardBox || p.Type == PropType.TrashCan || p.Type == PropType.FishStall || p.Type == PropType.ScratchPost;
        }

        private bool TryHeavyHit(Cat c, Vec2 fdir)
        {
            Vec2 hitCenter = c.Pos + fdir * 0.55f;
            float r = Config.HeavyHitRadius;
            float r2 = r * r;
            Cat best = null;
            float bestD2 = r2;
            for (int i = 0; i < Cats.Count; i++)
            {
                Cat t = Cats[i];
                if (t == c || t.Dead || t.IsHidden || t.State == CatState.PlayDead || t.State == CatState.Perch) continue;
                float d2 = Vec2.SqrDistance(t.Pos, hitCenter);
                if (d2 <= bestD2) { bestD2 = d2; best = t; }
            }
            if (best != null)
            {
                float dmg = Config.HeavyDamage;
                if (c.StegoTimer > 0f) dmg *= Config.StegoDamageMult;
                if (c.BuffClawsCount > 0) { dmg *= Config.SharpDamageMult; c.BuffClawsCount--; }
                bool hit = DamageCat(best, dmg, c.Id, false, false, Config.HeavyKnockback);
                c.AttackAnimTimer = Config.HeavyHitAnimDuration;
                return true;
            }

            // Heavies can also smash props (and count as vandalism during the rule).
            for (int i = 0; i < Props.Count; i++)
            {
                Prop p = Props[i];
                if (!IsAttackableProp(p)) continue;
                if (p.Type == PropType.TrashCan && p.Toppled) continue;
                if (Vec2.Distance(p.Pos, hitCenter) > p.Radius + 0.7f) continue;
                if (ActiveRule == RuleType.NoVandalism)
                {
                    if (c.IsHuman) FlagViolation(c, RuleType.NoVandalism);
                }
                else
                {
                    DamageProp(p, Config.HeavyDamage, c.Id);
                }
                c.AttackAnimTimer = Config.HeavyHitAnimDuration;
                return true;
            }
            return false;
        }

        private void DoHiss(Cat c)
        {
            c.HissCooldown = Config.HissCooldown;
            c.HissTimer = Config.HissLock;
            c.WantAttack = false;
            float r2 = Config.HissRadius * Config.HissRadius;
            for (int i = 0; i < Cats.Count; i++)
            {
                Cat t = Cats[i];
                if (t == c || t.Dead || t.IsHidden) continue;
                if (Vec2.SqrDistance(t.Pos, c.Pos) > r2) continue;
                ApplyStartle(t, c.Pos, Config.HissStressDuration, Config.HissPush);
            }
            if (c.IsHuman) Emit(SimEventKind.Item, "哈！！", c.Id);
        }

        private void DoYowl(Cat c)
        {
            c.YowlCooldown = Config.YowlCooldown;
            c.YowlTimer = Config.YowlLock;
            c.WantAttack = false;
            float r2 = Config.YowlRadius * Config.YowlRadius;
            bool tabooYowler = ActiveRule == RuleType.TabooCat && c.Id == RuleTabooCatId;
            if (!tabooYowler)
            {
                for (int i = 0; i < Cats.Count; i++)
                {
                    Cat t = Cats[i];
                    if (!t.IsHuman && t.Dead) continue;
                    if (t.Kind != CatKind.Ai) continue;
                    if (t.IsHidden || t.State != CatState.Normal) continue;
                    if (t.Carry == CarryKind.Bell) continue;
                    if (Vec2.SqrDistance(t.Pos, c.Pos) > r2) continue;
                    t.AiStandoffTargetId = c.Id;
                    t.AiStandoffTimer = Config.StandoffDuration;
                    t.AiAggroTargetId = -1;
                    t.AiAggroTimer = 0f;
                    t.AiIdleTimer = 0f;
                }
            }
            Emit(SimEventKind.Info, c.Name + " 发出示威：老吴——！" + (tabooYowler ? "" : "附近的基米被吸引过来了"), c.Id);
        }

        private void ActivateSkill(Cat c)
        {
            SkillType sk = c.Skill;
            if (sk == SkillType.None || c.SkillCooldown > 0f || c.Carry == CarryKind.Bell) return;
            if (c.State != CatState.Normal || c.IsHidden) return;

            switch (sk)
            {
                case SkillType.EarthPalm:
                {
                    Cat target = null;
                    float bestD = Config.EarthPalmRange;
                    for (int i = 0; i < Cats.Count; i++)
                    {
                        Cat t = Cats[i];
                        if (t == c || t.Dead || t.IsHidden || t.State == CatState.PlayDead || t.State == CatState.Perch) continue;
                        float d = Vec2.Distance(t.Pos, c.Pos);
                        if (d <= bestD) { bestD = d; target = t; }
                    }
                    if (target == null)
                    {
                        // whiffed: short cooldown, no dash
                        c.SkillCooldown = 2f;
                        return;
                    }
                    c.SkillCooldown = Config.SkillCooldown;
                    Vec2 dir = target.Pos - c.Pos;
                    c.PalmDashDir = dir.SqrLength > 1e-4f ? dir.Normalized : new Vec2((float)Math.Cos(c.Facing), (float)Math.Sin(c.Facing));
                    c.PalmTargetId = target.Id;
                    c.PalmDashTimer = Config.EarthPalmDashTime;
                    c.Facing = (float)Math.Atan2(c.PalmDashDir.Y, c.PalmDashDir.X);
                    c.WantAttack = false;
                    Emit(SimEventKind.Skill, c.Name + " 使出了「老吴撼地掌」！", c.Id, target.Id);
                    break;
                }
                case SkillType.StegoMode:
                    c.SkillCooldown = Config.SkillCooldown;
                    c.StegoTimer = Config.StegoDuration;
                    Emit(SimEventKind.Skill, c.Name + " 使出了「脊背龙模式」！弓起了背", c.Id);
                    break;
                case SkillType.PlayDead:
                    c.SkillCooldown = Config.SkillCooldown;
                    c.State = CatState.PlayDead;
                    c.PlayDeadTimer = Config.PlayDeadDuration;
                    CancelActionLock(c);
                    c.Vel = Vec2.Zero;
                    Emit(SimEventKind.Skill, c.Name + " 使出了「装死」！", c.Id);
                    break;
                case SkillType.TailWhip:
                {
                    c.SkillCooldown = Config.SkillCooldown;
                    c.SkillAnimTimer = 0.22f;
                    c.AttackAnimTimer = Config.HeavyHitAnimDuration;
                    c.WantAttack = false;
                    Emit(SimEventKind.Skill, c.Name + " 使出了「鱼尾鞭」！", c.Id);
                    float r2 = Config.TailWhipRadius * Config.TailWhipRadius;
                    for (int i = 0; i < Cats.Count; i++)
                    {
                        Cat t = Cats[i];
                        if (t == c || t.Dead || t.IsHidden || t.State == CatState.PlayDead || t.State == CatState.Perch) continue;
                        if (Vec2.SqrDistance(t.Pos, c.Pos) > r2) continue;
                        bool hit = DamageCat(t, Config.TailWhipDamage, c.Id, false, false, Config.TailWhipKnockback);
                        if (hit && !t.Dead && t.State == CatState.Normal)
                        {
                            ApplyStartle(t, c.Pos, Config.TailWhipStress, 0f);
                        }
                    }
                    break;
                }
            }
        }

        private void EarthPalmBurst(Cat c)
        {
            if (c.Dead) return;
            c.SkillAnimTimer = 0.22f;
            c.AttackAnimTimer = Config.HeavyHitAnimDuration;
            float r2 = Config.EarthPalmRadius * Config.EarthPalmRadius;
            for (int i = 0; i < Cats.Count; i++)
            {
                Cat t = Cats[i];
                if (t == c || t.Dead || t.IsHidden || t.State == CatState.PlayDead || t.State == CatState.Perch) continue;
                if (Vec2.SqrDistance(t.Pos, c.Pos) > r2) continue;
                bool hit = DamageCat(t, Config.EarthPalmDamage, c.Id, false, false, 4.0f);
                if (hit && !t.Dead && t.State == CatState.Normal)
                {
                    ApplyStartle(t, c.Pos, Config.EarthPalmStress, 2.4f);
                }
            }
            Emit(SimEventKind.Item, c.Name + " 猛扑到面前开始哈气！", c.Id);
        }

        // ------------------------------------------------------------------ combat

        private bool PerformAttack(Cat c)
        {
            c.AttackCooldown = Config.AttackCooldown + (c.Kind == CatKind.Ai ? Config.AiAttackCooldownExtra : 0f);
            c.AttackAnimTimer = Config.AttackAnimDuration;

            // Soft aim: snap toward the nearest valid target in the forward cone before the hit test.
            if (c.IsHuman)
            {
                float fx = (float)Math.Cos(c.Facing), fy = (float)Math.Sin(c.Facing);
                Cat assist = null;
                float bestA = Config.AttackAssistRange * Config.AttackAssistRange;
                for (int i = 0; i < Cats.Count; i++)
                {
                    Cat t = Cats[i];
                    if (t == c || t.IsUntargetable) continue;
                    Vec2 d = t.Pos - c.Pos;
                    float d2 = d.SqrLength;
                    if (d2 > bestA || d2 < 1e-4f) continue;
                    float dd = (float)Math.Sqrt(d2);
                    if ((d.X * fx + d.Y * fy) / dd < Config.AttackAssistCos) continue;
                    bestA = d2;
                    assist = t;
                }
                if (assist != null)
                {
                    Vec2 ad = assist.Pos - c.Pos;
                    c.Facing = (float)Math.Atan2(ad.Y, ad.X);
                }
            }
            Vec2 dir = new Vec2((float)Math.Cos(c.Facing), (float)Math.Sin(c.Facing));
            float range = Config.AttackRange;
            float range2 = range * range;

            Cat best = null;
            float bestD2 = range2;
            for (int i = 0; i < Cats.Count; i++)
            {
                Cat t = Cats[i];
                if (t == c || t.IsUntargetable) continue;
                Vec2 d = t.Pos - c.Pos;
                float d2 = d.SqrLength;
                if (d2 > bestD2) continue;
                float dist = (float)Math.Sqrt(d2);
                if (dist > Config.CatRadius * 2f + 0.15f)
                {
                    Vec2 nd = d / dist;
                    if (Vec2.Dot(dir, nd) < Config.AttackHalfAngleCos) continue;
                }
                best = t;
                bestD2 = d2;
            }
            // Short lunge into the swing so hits land and the move feels snappy.
            float lunge = best != null ? Config.AttackLungeDistance : Config.AttackLungeWhiff;
            c.Pos = ResolveStaticCollision(c.Pos + dir * lunge, Config.CatRadius);
            c.AttackLungeTimer = 0.1f;
            if (best != null)
            {
                float dmg = Config.AttackDamage;
                if (c.StegoTimer > 0f) dmg *= Config.StegoDamageMult;
                if (c.BuffClawsCount > 0)
                {
                    dmg *= Config.SharpDamageMult;
                    c.BuffClawsCount--;
                }
                bool hit = DamageCat(best, dmg, c.Id, false);
                return true;
            }

            Prop bestProp = null;
            float bestPD = float.MaxValue;
            for (int i = 0; i < Props.Count; i++)
            {
                Prop p = Props[i];
                if (!IsAttackableProp(p)) continue;
                if (p.Type == PropType.TrashCan && p.Toppled) continue;
                Vec2 d = p.Pos - c.Pos;
                float dist = d.Length;
                float reach = p.Radius + 1.1f;
                if (dist > reach || dist >= bestPD) continue;
                if (dist > p.Radius + 0.45f)
                {
                    Vec2 nd = d / dist;
                    if (Vec2.Dot(dir, nd) < Config.AttackHalfAngleCos) continue;
                }
                bestProp = p;
                bestPD = dist;
            }
            if (bestProp != null)
            {
                if (ActiveRule == RuleType.NoVandalism)
                {
                    if (c.IsHuman) FlagViolation(c, RuleType.NoVandalism);
                    return false;
                }
                DamageProp(bestProp, Config.AttackDamage, c.Id);
                return true;
            }
            return false;
        }

        private void ApplySelfCost(Cat c, int opponentId)
        {
            if (c.Dead) return;
            if (c.IsHuman && DebugInvincibleHumans) return;
            c.Hp -= Math.Max(1, (int)Math.Round(Config.HitSelfCost));
            c.HitFlashTimer = 0.08f;
            if (c.Hp <= 0f)
            {
                c.Hp = 0f;
                KillCat(c, opponentId, false);
            }
        }

        private bool DamageCat(Cat target, float amount, int attackerId, bool fromCar, bool bypassInvuln = false, float knockback = -1f)
        {
            if (target.Dead) return false;
            if (target.IsHuman && DebugInvincibleHumans && !bypassInvuln) return false;
            if ((target.State == CatState.PlayDead || target.State == CatState.Perch) && !bypassInvuln) return false;
            if (!fromCar && target.IsHidden) return false;
            if (!fromCar && !bypassInvuln && target.InvulnTimer > 0f) return false;
            if (target.MarkedTimer > 0f) amount *= Config.MarkedDamageBonus;

            // HP is always an integer (10 = 5 hearts x 2); round each hit to whole points.
            int dmg = Math.Max(1, (int)Math.Round(amount, MidpointRounding.AwayFromZero));
            target.Hp -= dmg;
            target.HitFlashTimer = 0.2f;
            if (target.WearingBag && !fromCar) DropBag(target);

            Cat attacker = attackerId >= 0 && attackerId < Cats.Count ? Cats[attackerId] : null;
            if (!fromCar && !bypassInvuln)
            {
                target.InvulnTimer = Config.InvulnDuration;
                if (attacker != null && attacker != target)
                {
                    float kb = knockback >= 0f ? knockback : Config.AttackKnockback;
                    if (target.StegoTimer > 0f) kb *= Config.StegoKnockbackMult;
                    Vec2 dir = target.Pos - attacker.Pos;
                    if (dir.SqrLength < 1e-4f)
                    {
                        float ang = Rng.Angle();
                        dir = new Vec2((float)Math.Cos(ang), (float)Math.Sin(ang));
                    }
                    target.Vel += dir.Normalized * kb;
                }
                target.AiStandoffTimer = 0f;
                target.AiStandoffTargetId = -1;
                if (target.State != CatState.Reflex && target.PuffCooldown <= 0f)
                {
                    StartStress(target, attacker);
                    if (target.Dead) return false;
                    if (target.State == CatState.Reflex) target.ReflexTimer = Config.StressLock;
                }
                if (target.Kind == CatKind.Ai && attacker != null && !attacker.Dead)
                {
                    if (attacker.IsHuman || attacker.MarkedTimer > 0f || target.Personality == Personality.Aggressive)
                    {
                        target.AiAggroTargetId = attacker.Id;
                        target.AiAggroTimer = Math.Max(target.AiAggroTimer, 3.0f);
                        target.AiAttackHold = 0.15f;
                    }
                }
            }

            if (target.Hp <= 0f)
            {
                target.Hp = 0f;
                KillCat(target, attackerId, fromCar);
            }
            return true;
        }

        private void KillCat(Cat target, int killerId, bool fromCar)
        {
            if (target.Dead) return;
            Cat killer = killerId >= 0 && killerId < Cats.Count ? Cats[killerId] : null;
            target.Hp = 0f;
            target.Dead = true;
            target.KillerId = killerId;
            if (killer != null && killer != target && !killer.Dead)
            {
                killer.Kills++;
                killer.ScoreCombat += Config.KillScore;
            }

            if (target.UnderBoxId >= 0)
            {
                Prop box = GetProp(target.UnderBoxId);
                if (box != null && box.OccupantId == target.Id) box.OccupantId = -1;
                target.UnderBoxId = -1;
            }
            if (target.Carry == CarryKind.Bell)
            {
                Prop bell = GetProp(target.CarryPropId);
                if (bell != null)
                {
                    bell.CarrierId = -1; bell.Available = true; bell.Pos = target.Pos; bell.InFlight = false; bell.TargetId = -1;
                }
                target.Carry = CarryKind.None;
                target.CarryPropId = -1;
            }
            if (target.IncomingBellPropId >= 0)
            {
                Prop b = GetProp(target.IncomingBellPropId);
                if (b != null && b.TargetId == target.Id && b.CarrierId < 0)
                {
                    b.TargetId = -1; b.Available = true; b.Pos = target.Pos; b.InFlight = false;
                }
                target.IncomingBellPropId = -1;
                target.BellCatchTimer = 0f;
            }

            if (target.WearingBag) DropBag(target);
            if (target.State == CatState.Perch) target.PerchPropId = -1;
            target.UnderVehicleId = -1;
            target.State = CatState.Normal;
            target.StateTimer = 0f;
            target.Reflex = ReflexType.None;
            target.StressPath = null;
            target.StressPathIndex = 0;
            target.BufAttack = 0f; target.BufHeavy = 0f; target.BufInteract = 0f; target.BufHiss = 0f; target.BufYowl = 0f; target.BufSkill = 0f; target.BufGroom = 0f;
            CancelActionLock(target);
            target.GroomDutyActive = false;
            target.WantAttack = false;
            target.MarkedTimer = 0f;
            target.InvulnTimer = 0f;
            target.CarDamageAccum = 0f;
            target.StressDashTimer = 0f;
            target.PlayDeadTimer = 0f;
            target.Vel = Vec2.Zero;

            for (int i = 0; i < Cats.Count; i++)
            {
                Cat other = Cats[i];
                if (other.GazeTargetId == target.Id) { other.GazeTargetId = -1; other.GazeTimer = 0f; }
                if (other.AiAggroTargetId == target.Id) { other.AiAggroTargetId = -1; other.AiAggroTimer = 0f; }
                if (other.AiStandoffTargetId == target.Id) { other.AiStandoffTargetId = -1; other.AiStandoffTimer = 0f; }
                if (other.PalmTargetId == target.Id) other.PalmTargetId = -1;
            }

            string text;
            if (fromCar) text = target.Name + " 被车拖行致死";
            else if (killer != null) text = target.Name + " 被 " + killer.Name + " 淘汰";
            else text = target.Name + " 倒下了";
            Emit(SimEventKind.Death, text, target.Id, killerId);
        }

        private void ResolveCatCollisions()
        {
            float minDist = Config.CatRadius * 2f;
            float min2 = minDist * minDist;
            for (int i = 0; i < Cats.Count; i++)
            {
                Cat a = Cats[i];
                if (a.Dead || a.IsHidden) continue;
                if (a.State == CatState.PlayDead || a.State == CatState.Perch) continue;
                for (int j = i + 1; j < Cats.Count; j++)
                {
                    Cat b = Cats[j];
                    if (b.Dead || b.IsHidden) continue;
                    if (b.State == CatState.PlayDead || b.State == CatState.Perch) continue;
                    Vec2 d = b.Pos - a.Pos;
                    float d2 = d.SqrLength;
                    if (d2 >= min2) continue;
                    Vec2 n;
                    float dist;
                    if (d2 < 1e-9f)
                    {
                        n = new Vec2(1f, 0f);
                        dist = 0f;
                    }
                    else
                    {
                        dist = (float)Math.Sqrt(d2);
                        n = d / dist;
                    }
                    float overlap = (minDist - dist) * 0.5f;
                    a.Pos = ResolveStaticCollision(a.Pos - n * overlap, Config.CatRadius);
                    b.Pos = ResolveStaticCollision(b.Pos + n * overlap, Config.CatRadius);
                }
            }
        }

        // ------------------------------------------------------------------ end conditions

        private void CheckEnd()
        {
            if (Result.Ended) return;

            int aliveCats = 0;
            int aliveHumans = 0;
            Cat lastHuman = null;
            for (int i = 0; i < Cats.Count; i++)
            {
                Cat c = Cats[i];
                if (c.Dead) continue;
                aliveCats++;
                if (c.IsHuman)
                {
                    aliveHumans++;
                    lastHuman = c;
                }
            }

            if (_initialHumans >= 2)
            {
                if (aliveHumans == 1)
                {
                    EndMatch(EndReason.LastHumanStanding, lastHuman, false, lastHuman.Name + " 成为最后的玩家，获胜！");
                    return;
                }
                if (aliveHumans == 0)
                {
                    EndMatch(EndReason.AllHumansDead, null, true, "所有玩家均被淘汰，平局！");
                    return;
                }
            }
            else if (_initialHumans == 1)
            {
                if (aliveHumans == 0)
                {
                    EndMatch(EndReason.AllHumansDead, null, true, "你被淘汰了！");
                    return;
                }
                if (aliveCats == 1)
                {
                    EndMatch(EndReason.LastHumanStanding, lastHuman, false, lastHuman.Name + " 清场成功，获胜！");
                    return;
                }
            }
            else
            {
                if (aliveCats == 0)
                {
                    EndMatch(EndReason.LastHumanStanding, null, true, "全场无基米存活，平局");
                    return;
                }
            }

            if (Time >= Config.MatchDuration)
            {
                EndMatch(EndReason.TimeUpDraw, null, true, "时间到（" + FormatTime(Config.MatchDuration) + "），强制平局！");
            }
        }

        private static string FormatTime(float seconds)
        {
            int s = (int)Math.Round(seconds);
            return (s / 60).ToString("00") + ":" + (s % 60).ToString("00");
        }

        private void EndMatch(EndReason reason, Cat winner, bool isDraw, string text)
        {
            Result.Ended = true;
            Result.Reason = reason;
            Result.IsDraw = isDraw;
            Result.WinnerCatId = winner != null ? winner.Id : -1;
            Result.WinnerName = winner != null ? winner.Name : "";
            Result.Text = text;
            Emit(SimEventKind.MatchEnd, text, winner != null ? winner.Id : -1);
        }

        // ------------------------------------------------------------------ main tick

        public void Step()
        {
            if (Result.Ended) return;
            float dt = Config.TickSeconds;

            for (int i = 0; i < Cats.Count; i++) _prevCatPos[i] = Cats[i].Pos;
            for (int i = 0; i < Vehicles.Count; i++) _prevVehPos[i] = Vehicles[i].Pos;

            Time += dt;
            Tick++;

            if (Time < Config.StartCountdown) return;

            UpdateProps(dt);
            UpdateMeteor(dt);
            UpdateCritters(dt);
            UpdateVehicles(dt);
            UpdateLights(dt);
            UpdateRuleTimer(dt);

            _lightSpawnTimer -= dt;
            if (_lightSpawnTimer <= 0f)
            {
                SpawnLight();
                _lightSpawnTimer = Config.LightSpawnInterval * (0.8f + Rng.NextFloat() * 0.6f);
            }

            MatchConfig cfg = Config;

            for (int i = 0; i < Cats.Count; i++)
            {
                Cat c = Cats[i];
                if (c.Dead) continue;

                // --- cooldowns & timers ---
                if (c.AttackCooldown > 0f) c.AttackCooldown -= dt;
                if (c.AttackAnimTimer > 0f) c.AttackAnimTimer -= dt;
                if (c.HitFlashTimer > 0f) c.HitFlashTimer -= dt;
                if (c.HideCooldown > 0f) c.HideCooldown -= dt;
                if (c.PuffCooldown > 0f) c.PuffCooldown -= dt;
                if (c.LightCooldown > 0f) c.LightCooldown -= dt;
                if (c.CritterCooldown > 0f) c.CritterCooldown -= dt;
                if (c.MarkedTimer > 0f) c.MarkedTimer -= dt;
                if (c.BoxLatchTimer > 0f) c.BoxLatchTimer -= dt;
                if (c.InvulnTimer > 0f) c.InvulnTimer -= dt;
                if (c.SkillCooldown > 0f)
                {
                    c.SkillCooldown -= dt;
                    if (c.SkillCooldown <= 0f && c.Kind == CatKind.Ai) c.AiSkillDelay = Rng.Range(2f, 7f);
                }
                if (c.StegoTimer > 0f) c.StegoTimer -= dt;
                if (c.CatnipTimer > 0f) c.CatnipTimer -= dt;
                if (c.HeavyCooldown > 0f) c.HeavyCooldown -= dt;
                if (c.HissCooldown > 0f) c.HissCooldown -= dt;
                if (c.YowlCooldown > 0f) c.YowlCooldown -= dt;
                if (c.HissTimer > 0f) c.HissTimer -= dt;
                if (c.YowlTimer > 0f) c.YowlTimer -= dt;
                if (c.SkillAnimTimer > 0f) c.SkillAnimTimer -= dt;
                if (c.AiStandoffTimer > 0f) c.AiStandoffTimer -= dt;
                if (c.AiIdleTimer > 0f) c.AiIdleTimer -= dt;
                if (c.GazeTimer > 0f)
                {
                    c.GazeTimer -= dt;
                    if (c.GazeTimer <= 0f) { c.GazeTimer = 0f; c.GazeTargetId = -1; }
                }
                c.WantAttack = false;
                if (c.BufAttack > 0f) c.BufAttack -= dt;
                if (c.BufHeavy > 0f) c.BufHeavy -= dt;
                if (c.BufInteract > 0f) c.BufInteract -= dt;
                if (c.BufHiss > 0f) c.BufHiss -= dt;
                if (c.BufYowl > 0f) c.BufYowl -= dt;
                if (c.BufSkill > 0f) c.BufSkill -= dt;
                if (c.BufGroom > 0f) c.BufGroom -= dt;
                if (c.AttackLungeTimer > 0f) c.AttackLungeTimer -= dt;
                if (c.ProtestTimer > 0f) c.ProtestTimer -= dt;
                if (c.WetTimer > 0f) c.WetTimer -= dt;

                // Bell catch window countdown
                if (c.BellCatchTimer > 0f)
                {
                    c.BellCatchTimer -= dt;
                    if (c.BellCatchTimer <= 0f) MissBell(c);
                    if (c.Dead) continue;
                }

                // --- state progression ---
                if (c.State == CatState.Grooming || c.State == CatState.Using)
                {
                    c.StateTimer -= dt;
                    if (c.StateTimer <= 0f)
                    {
                        BusyKind was = c.Busy;
                        if (was == BusyKind.Eat)
                        {
                            c.Hp = Math.Min(c.MaxHp, c.Hp + (int)Math.Round(cfg.EatHeal));
                            MarkConsume(c);
                            if (c.IsHuman) Emit(SimEventKind.Item, "吃到了鱼，回了点血", c.Id);
                        }
                        else if (was == BusyKind.Sharpen)
                        {
                            c.BuffClawsCount = cfg.SharpAttacks;
                            if (c.IsHuman) Emit(SimEventKind.Item, "爪子磨锋利了！接下来 " + cfg.SharpAttacks + " 次攻击更痛", c.Id);
                        }
                        else if (was == BusyKind.Bowl)
                        {
                            c.Hp = Math.Min(c.MaxHp, c.Hp + (int)Math.Round(cfg.FoodBowlHeal));
                            MarkConsume(c);
                            if (c.IsHuman) Emit(SimEventKind.Item, "吃完了猫碗，精神多了！", c.Id);
                        }
                        else if (was == BusyKind.Vending)
                        {
                            float vroll = Rng.NextFloat();
                            if (vroll < 0.34f)
                            {
                                c.Hp = Math.Min(c.MaxHp, c.Hp + (int)Math.Round(cfg.VendingHeal));
                                if (c.IsHuman) Emit(SimEventKind.Item, "售货机掉出一包小鱼干，回了点血！", c.Id);
                            }
                            else if (vroll < 0.67f)
                            {
                                c.BuffClawsCount = Math.Max(c.BuffClawsCount, cfg.SharpAttacks);
                                if (c.IsHuman) Emit(SimEventKind.Item, "售货机掉出一块猫爪磨刀石：锋利的爪！", c.Id);
                            }
                            else
                            {
                                c.Stamina = cfg.StaminaMax;
                                if (c.IsHuman) Emit(SimEventKind.Item, "售货机掉出一罐猫能量饮料，体力回满！", c.Id);
                            }
                            MarkConsume(c);
                        }
                        else if (was == BusyKind.Rummage)
                        {
                            float rroll = Rng.NextFloat();
                            if (rroll < 0.5f)
                            {
                                c.Hp = Math.Min(c.MaxHp, c.Hp + (int)Math.Round(cfg.RummageHeal));
                                if (c.IsHuman) Emit(SimEventKind.Item, "翻到了鱼骨头，回了点血", c.Id);
                            }
                            else if (rroll < 0.5f + cfg.RummageCatnipChance)
                            {
                                c.CatnipTimer = Math.Max(c.CatnipTimer, cfg.CatnipDuration);
                                if (c.IsHuman) Emit(SimEventKind.Item, "翻出一袋猫薄荷，沾上了味道！", c.Id);
                            }
                            else
                            {
                                float nr2 = cfg.RummageNoiseRadius * cfg.RummageNoiseRadius;
                                for (int k = 0; k < Cats.Count; k++)
                                {
                                    Cat o = Cats[k];
                                    if (o == c || o.Dead || o.IsHidden || o.State != CatState.Normal) continue;
                                    if (Vec2.SqrDistance(o.Pos, c.Pos) <= nr2) ApplyStartle(o, c.Pos, 0.3f, 1.5f);
                                }
                                if (c.IsHuman) Emit(SimEventKind.Item, "翻出好大动静！附近的基米都吓了一跳", c.Id);
                            }
                            MarkConsume(c);
                        }
                        c.Busy = BusyKind.None;
                        c.BusyPropId = -1;
                        c.State = CatState.Normal;
                        c.StateTimer = 0f;
                    }
                }
                else if (c.State == CatState.Reflex)
                {
                    c.ReflexTimer -= dt;
                    if (c.Reflex == ReflexType.HideUnderCar) UpdateHideReflex(c, dt);
                    else if (c.Reflex == ReflexType.ChaseLight) UpdateChaseLightReflex(c, dt);
                    else if (c.Reflex == ReflexType.ChaseCritter) UpdateChaseCritterReflex(c, dt);
                    if (c.Dead) continue;
                    if (c.State == CatState.Reflex && c.ReflexTimer <= 0f) EndReflex(c);
                }
                else if (c.State == CatState.InBox)
                {
                    if (c.Kind == CatKind.Ai)
                    {
                        c.StateTimer -= dt;
                        if (c.StateTimer <= 0f) ExitBox(c, GetProp(c.UnderBoxId));
                    }
                }
                else if (c.State == CatState.Perch)
                {
                    c.StateTimer -= dt;
                    if (c.StateTimer <= 0f) ExitPerch(c);
                }
                else if (c.State == CatState.PlayDead)
                {
                    c.PlayDeadTimer -= dt;
                    if (c.PlayDeadTimer <= 0f)
                    {
                        c.State = CatState.Normal;
                        c.PlayDeadTimer = 0f;
                    }
                }

                // --- new proximity reflexes ---
                if (c.State == CatState.Normal && c.UnderVehicleId < 0)
                {
                    TryTriggerProximityReflexes(c);
                    if (c.Dead) continue;
                }

                // --- resolve input ---
                InputCommand cmd = default;
                bool inBoxExit = false;
                bool leavePerch = false;
                if (c.State == CatState.Normal && c.UnderVehicleId < 0)
                {
                    if (c.IsHuman)
                    {
                        int slot = c.PlayerSlot >= 0 && c.PlayerSlot < _humanInputs.Length ? c.PlayerSlot : 0;
                        cmd = _humanInputs[slot];
                        float mag = cmd.Magnitude;
                        if (mag > 1f)
                        {
                            cmd.MoveX /= mag;
                            cmd.MoveY /= mag;
                        }
                    }
                    else
                    {
                        cmd = CatBrain.Think(this, c, dt);
                    }
                }
                else if (c.State == CatState.InBox && c.IsHuman)
                {
                    int slot = c.PlayerSlot >= 0 && c.PlayerSlot < _humanInputs.Length ? c.PlayerSlot : 0;
                    InputCommand hcmd = _humanInputs[slot];
                    bool pressInteract = hcmd.Interact && !c.PrevInteract;
                    bool pressAttack = hcmd.Attack && !c.PrevAttack;
                    c.PrevInteract = hcmd.Interact;
                    c.PrevAttack = hcmd.Attack;
                    if ((pressInteract || pressAttack) && c.BoxLatchTimer <= 0f) inBoxExit = true;
                    else if (hcmd.Magnitude > 0.15f && c.UnderBoxId >= 0 && c.UnderBoxId < Props.Count)
                    {
                        Prop box = Props[c.UnderBoxId];
                        if (box.Type == PropType.CardboardBox && box.OccupantId == c.Id)
                        {
                            Vec2 mv = new Vec2(hcmd.MoveX, hcmd.MoveY);
                            float mm = mv.Length;
                            if (mm > 1f) mv = mv / mm;
                            Vec2 np = TryMoveBox(box, box.Pos + mv * (cfg.BoxScootSpeed * dt));
                            if (np.X != box.Pos.X || np.Y != box.Pos.Y)
                            {
                                box.Pos = np;
                                c.Pos = np;
                            }
                        }
                    }
                }
                else if (c.State == CatState.Perch && c.IsHuman)
                {
                    int slot = c.PlayerSlot >= 0 && c.PlayerSlot < _humanInputs.Length ? c.PlayerSlot : 0;
                    InputCommand hcmd = _humanInputs[slot];
                    bool pressInteract = hcmd.Interact && !c.PrevInteract;
                    c.PrevInteract = hcmd.Interact;
                    if (pressInteract && c.BoxLatchTimer <= 0f) leavePerch = true;
                }
                c.Input = cmd;
                if (inBoxExit)
                {
                    ExitBox(c, GetProp(c.UnderBoxId));
                }
                if (leavePerch)
                {
                    ExitPerch(c);
                }
                // Heavy attack: releasing the key triggers the charged dash.
                if (c.HeavyCharging && (c.State != CatState.Normal || !cmd.Heavy))
                {
                    TriggerHeavy(c);
                }

                if (c.IsHuman && c.State == CatState.Normal && c.UnderVehicleId < 0)
                {
                    if (cmd.Attack && !c.PrevAttack) c.BufAttack = cfg.InputBufferTime;
                    if (cmd.Heavy && !c.PrevHeavy) c.BufHeavy = cfg.InputBufferTime;
                    if (cmd.Interact && !c.PrevInteract) c.BufInteract = cfg.InputBufferTime;
                    if (cmd.Hiss && !c.PrevHiss) c.BufHiss = cfg.InputBufferTime;
                    if (cmd.Yowl && !c.PrevYowl) c.BufYowl = cfg.InputBufferTime;
                    if (cmd.Skill && !c.PrevSkill) c.BufSkill = cfg.InputBufferTime;
                    if (cmd.Groom && !c.PrevGroom) c.BufGroom = cfg.InputBufferTime;
                    c.PrevAttack = cmd.Attack; c.PrevHeavy = cmd.Heavy; c.PrevInteract = cmd.Interact;
                    c.PrevHiss = cmd.Hiss; c.PrevYowl = cmd.Yowl; c.PrevSkill = cmd.Skill; c.PrevGroom = cmd.Groom;
                }
                else if (c.IsHuman)
                {
                    c.PrevAttack = false; c.PrevHeavy = false; c.PrevInteract = false;
                    c.PrevHiss = false; c.PrevYowl = false; c.PrevSkill = false; c.PrevGroom = false;
                }

                bool heavyBusy = c.HeavyWindup > 0f || c.HeavyDashTimer > 0f || c.HeavyRecover > 0f;
                bool reverseWalk = ActiveRule == RuleType.ReverseWalk && c.State == CatState.Normal && c.UnderVehicleId < 0 && c.UnderBoxId < 0;

                if (c.State == CatState.Normal && c.UnderVehicleId < 0)
                {
                    // Humans: interact is edge-triggered (via the press buffer) so one press = one action.
                    // AI: CatBrain sets cmd.Interact freshly whenever it wants to interact.
                    bool wantInteract = c.IsHuman ? c.BufInteract > 0f : cmd.Interact;
                    bool caughtBell = false;
                    if (c.IncomingBellPropId >= 0 && c.BellCatchTimer > 0f && !c.IsHidden && wantInteract)
                    {
                        if (c.IsHuman) c.BufInteract = 0f;
                        CatchBell(c);
                        caughtBell = true;
                    }

                    bool actionBusy = heavyBusy || c.PalmDashTimer > 0f || c.StressDashTimer > 0f || c.HissTimer > 0f || c.YowlTimer > 0f || c.SkillAnimTimer > 0f;

                    if (!actionBusy && !caughtBell)
                    {
                        if (wantInteract) { if (c.IsHuman) c.BufInteract = 0f; HandleInteract(c); }
                        if (cmd.Groom || c.BufGroom > 0f) { c.BufGroom = 0f; HandleGroom(c); }
                        if ((cmd.Heavy || c.BufHeavy > 0f) && !c.HeavyCharging && c.HeavyCooldown <= 0f && c.Stamina >= cfg.HeavyStaminaCost)
                        {
                            c.BufHeavy = 0f;
                            StartHeavyCharge(c);
                        }
                        if ((cmd.Hiss || c.BufHiss > 0f) && c.HissCooldown <= 0f && c.HissTimer <= 0f)
                        {
                            c.BufHiss = 0f;
                            DoHiss(c);
                        }
                        if ((cmd.Yowl || c.BufYowl > 0f) && c.YowlCooldown <= 0f && c.YowlTimer <= 0f)
                        {
                            c.BufYowl = 0f;
                            DoYowl(c);
                        }
                        if ((cmd.Skill || c.BufSkill > 0f) && c.SkillCooldown <= 0f && c.Skill != SkillType.None && c.Carry != CarryKind.Bell)
                        {
                            c.BufSkill = 0f;
                            ActivateSkill(c);
                        }
                    }

                    if ((ActiveRule == RuleType.Grooming || ActiveRule == RuleType.Nap) && c.GroomDutyActive)
                    {
                        bool paused = c.Kind == CatKind.Ai && c.GazeTimer > 0f;
                        if (!paused)
                        {
                            c.GroomDutyTimer -= dt;
                            if (c.GroomDutyTimer <= 0f)
                            {
                                c.GroomDutyActive = false;
                                if (c.IsHuman) FlagViolation(c, ActiveRule);
                            }
                        }
                    }

                    if (ActiveRule == RuleType.QuietTime && c.IsHuman && cmd.Magnitude > cfg.QuietTimeMoveThreshold)
                    {
                        FlagViolation(c, RuleType.QuietTime);
                    }

                    if (c.State == CatState.Normal && !(c.HeavyWindup > 0f || c.HeavyDashTimer > 0f || c.HeavyRecover > 0f || c.PalmDashTimer > 0f || c.HissTimer > 0f || c.YowlTimer > 0f || c.SkillAnimTimer > 0f || c.StressDashTimer > 0f))
                    {
                        if (c.Carry == CarryKind.Bell && (cmd.Attack || c.BufAttack > 0f) && !caughtBell)
                        {
                            c.BufAttack = 0f;
                            PassBell(c);
                        }
                        else if (cmd.Attack || c.BufAttack > 0f)
                        {
                            if (c.AttackCooldown <= 0f)
                            {
                                c.WantAttack = true;
                                c.BufAttack = 0f;
                            }
                        }
                    }
                }

                // --- movement & actions ---
                c.IsSprinting = false;
                if (c.State == CatState.Normal && !c.IsHidden && !c.Dead)
                {
                    heavyBusy = c.HeavyWindup > 0f || c.HeavyDashTimer > 0f || c.HeavyRecover > 0f;

                    if (c.PalmDashTimer > 0f)
                    {
                        // Earth Palm pounce
                        c.PalmDashTimer -= dt;
                        c.Pos = ResolveStaticCollision(c.Pos + c.PalmDashDir * (cfg.EarthPalmDashSpeed * dt), cfg.CatRadius);
                        Cat pt = GetCat(c.PalmTargetId);
                        bool reached = pt != null && !pt.Dead && !pt.IsHidden && Vec2.Distance(c.Pos, pt.Pos) <= 1.28f;
                        if (c.PalmDashTimer <= 0f || reached)
                        {
                            c.PalmDashTimer = 0f;
                            EarthPalmBurst(c);
                        }
                    }
                    else if (c.HeavyCharging)
                    {
                        // Holding the heavy key: charge builds up (capped), aim with movement input, no dash yet.
                        c.HeavyChargeTimer = Math.Min(cfg.HeavyMaxCharge, c.HeavyChargeTimer + dt);
                        c.HeavyWindup = Math.Max(0.001f, cfg.HeavyMaxCharge - c.HeavyChargeTimer);
                        Vec2 aim = new Vec2(cmd.MoveX, cmd.MoveY);
                        if (aim.SqrLength > 0.04f && !reverseWalk) c.Facing = (float)Math.Atan2(aim.Y, aim.X);
                        c.Vel = c.Vel * Math.Max(0f, 1f - cfg.KnockbackDecay * dt);
                    }
                    else if (c.HeavyDashTimer > 0f)
                    {
                        c.HeavyDashTimer -= dt;
                        Vec2 fdir = new Vec2((float)Math.Cos(c.Facing), (float)Math.Sin(c.Facing));
                        c.Pos = ResolveStaticCollision(c.Pos + fdir * (cfg.CatSpeed * cfg.HeavySpeedFactor * dt), cfg.CatRadius);
                        if (!c.HeavyHitDone)
                        {
                            if (TryHeavyHit(c, fdir))
                            {
                                c.HeavyHitDone = true;
                                c.HeavyDashTimer = 0f;
                                c.HeavyRecover = cfg.HeavyRecover;
                            }
                            else if (c.HeavyDashTimer <= 0f)
                            {
                                c.HeavyRecover = cfg.HeavyRecover;
                            }
                        }
                    }
                    else if (c.HeavyRecover > 0f)
                    {
                        c.HeavyRecover -= dt;
                    }
                    else if (c.StressDashTimer > 0f)
                    {
                        // Involuntary stress dash: follow the planned zigzag polyline at the cat's top speed.
                        c.StressDashTimer -= dt;
                        float maxSp = StressMaxSpeed(c);
                        float remaining = maxSp * dt;
                        if (c.StressPath != null)
                        {
                            while (remaining > 1e-5f && c.StressPathIndex < c.StressPath.Length)
                            {
                                Vec2 target = c.StressPath[c.StressPathIndex];
                                Vec2 to = target - c.Pos;
                                float d = to.Length;
                                if (d <= remaining)
                                {
                                    if (d > 1e-4f) c.Facing = (float)Math.Atan2(to.Y, to.X);
                                    c.Pos = ResolveStaticCollision(target, cfg.CatRadius);
                                    remaining -= d;
                                    c.StressPathIndex++;
                                }
                                else
                                {
                                    Vec2 step = to / d * remaining;
                                    c.Facing = (float)Math.Atan2(to.Y, to.X);
                                    c.Pos = ResolveStaticCollision(c.Pos + step, cfg.CatRadius);
                                    remaining = 0f;
                                }
                            }
                        }
                        else
                        {
                            Vec2 dir = c.StressDir;
                            if (dir.SqrLength > 0.01f) c.Pos = ResolveStaticCollision(c.Pos + dir.Normalized * remaining, cfg.CatRadius);
                        }
                        c.Vel = c.Vel * Math.Max(0f, 1f - cfg.KnockbackDecay * dt);
                        if (c.StressPath == null || c.StressPathIndex >= c.StressPath.Length) c.StressDashTimer = 0f;
                    }
                    else if (c.HissTimer > 0f || c.YowlTimer > 0f || c.SkillAnimTimer > 0f)
                    {
                        // action animation lock (still slides with residual knockback)
                        c.Vel = c.Vel * Math.Max(0f, 1f - cfg.KnockbackDecay * dt);
                    }
                    else
                    {
                        Vec2 mv = new Vec2(cmd.MoveX, cmd.MoveY);
                        float mag = mv.Length;
                        if (mag > 1f)
                        {
                            mv = mv / mag;
                            mag = 1f;
                        }
                        if (reverseWalk)
                        {
                            // Voluntary "walk backwards": pushing toward where the cat faces counts as not obeying;
                            // backing away keeps facing unchanged (controls are never force-inverted).
                            if (mag > 0.1f)
                            {
                                Vec2 face = new Vec2((float)Math.Cos(c.Facing), (float)Math.Sin(c.Facing));
                                if (Vec2.Dot(mv, face) >= 0.3f && c.IsHuman) FlagViolation(c, RuleType.ReverseWalk);
                            }
                        }
                        else if (mag > 0.03f) c.Facing = (float)Math.Atan2(mv.Y, mv.X);

                        float maxSpeed = cfg.CatSpeed;
                        if (c.StegoTimer > 0f) maxSpeed *= cfg.StegoSpeedMult;
                        if (c.CatnipTimer > 0f) maxSpeed *= cfg.CatnipSpeedBonus;
                        if (c.WearingBag) maxSpeed *= cfg.PaperBagSpeedFactor;
                        if (c.WetTimer > 0f) maxSpeed *= cfg.WaterGunWetSlow;
                        c.InPuddle = IsInPuddle(c.Pos);
                        if (c.InPuddle) maxSpeed *= cfg.PuddleSlowFactor;

                        bool canSprint = cmd.Sprint && c.Stamina > 0.02f && mag > 0.1f;
                        if (canSprint)
                        {
                            maxSpeed *= cfg.SprintSpeedFactor;
                            c.Stamina -= cfg.SprintDrainPerSec * dt;
                            if (c.Stamina < 0f) c.Stamina = 0f;
                            c.IsSprinting = true;
                        }

                        Vec2 disp = mv * (maxSpeed * dt) + c.Vel * dt;
                        c.Vel = c.Vel * Math.Max(0f, 1f - cfg.KnockbackDecay * dt);
                        Vec2 np = ResolveStaticCollision(c.Pos + disp, cfg.CatRadius);

                        if (c.Kind == CatKind.Ai)
                        {
                            float moved = Vec2.Distance(np, c.Pos);
                            if (mag > 0.2f && moved < 0.005f)
                            {
                                c.AiStuckTimer += dt;
                                if (c.AiStuckTimer > 0.7f)
                                {
                                    c.AiStuckTimer = 0f;
                                    c.AiRetargetTimer = 0f;
                                    c.AiAggroTargetId = -1;
                                    c.AiAggroTimer = 0f;
                                }
                            }
                            else
                            {
                                c.AiStuckTimer = 0f;
                            }
                        }
                        c.Pos = np;
                    }
                }

                // --- stamina regen & chewing gum ---
                if (!c.Dead)
                {
                    bool heavyNow = c.HeavyWindup > 0f || c.HeavyDashTimer > 0f || c.HeavyRecover > 0f;
                    bool standing = c.State == CatState.Normal && !c.IsHidden && !c.IsSprinting && !heavyNow &&
                                    c.StressDashTimer <= 0f && c.PalmDashTimer <= 0f && c.HissTimer <= 0f && c.YowlTimer <= 0f && c.SkillAnimTimer <= 0f &&
                                    c.Input.Magnitude < 0.05f;
                    if (standing)
                    {
                        c.Stamina = Math.Min(cfg.StaminaMax, c.Stamina + cfg.StaminaRegenIdle * dt);
                        c.ChewTimer += dt;
                        if (c.ChewTimer >= cfg.ChewDuration)
                        {
                            c.ChewTimer = 0f;
                            if (c.Stamina >= cfg.ChewStaminaCost && c.Hp < c.MaxHp)
                            {
                                c.Stamina -= cfg.ChewStaminaCost;
                                c.Hp = Math.Min(c.MaxHp, c.Hp + (int)Math.Round(cfg.ChewHeal));
                                if (c.IsHuman) Emit(SimEventKind.Item, "嚼了口香糖，回了一点血", c.Id);
                            }
                        }
                    }
                    else
                    {
                        c.ChewTimer = 0f;
                        if (c.State == CatState.Grooming)
                        {
                            float regenFactor = cfg.StaminaRegenGroomFactor;
                            if (c.Busy == BusyKind.Nap && c.BusyPropId >= 0 && c.BusyPropId < Props.Count && Props[c.BusyPropId].Type == PropType.Bench)
                                regenFactor = cfg.BenchStaminaFactor;
                            c.Stamina = Math.Min(cfg.StaminaMax, c.Stamina + cfg.StaminaRegenIdle * regenFactor * dt);
                        }
                        else if (c.State == CatState.InBox)
                        {
                            c.Stamina = Math.Min(cfg.StaminaMax, c.Stamina + cfg.StaminaRegenIdle * dt);
                        }
                    }
                }

                // --- gaze facing ---
                if (c.GazeTimer > 0f && c.GazeTargetId >= 0)
                {
                    Cat gt = GetCat(c.GazeTargetId);
                    if (gt != null && !gt.Dead)
                    {
                        Vec2 gd = gt.Pos - c.Pos;
                        if (gd.SqrLength > 1e-5f) c.Facing = (float)Math.Atan2(gd.Y, gd.X);
                    }
                    else
                    {
                        c.GazeTimer = 0f;
                        c.GazeTargetId = -1;
                    }
                }
            }

            // --- attacks ---
            for (int i = 0; i < Cats.Count; i++)
            {
                Cat c = Cats[i];
                if (c.Dead || !c.WantAttack) continue;
                c.WantAttack = false;
                if (c.State != CatState.Normal || c.IsHidden) continue;
                if (ActiveRule == RuleType.PeaceTime)
                {
                    if (c.IsHuman)
                    {
                        FlagViolation(c, RuleType.PeaceTime);
                        c.AttackCooldown = Math.Max(c.AttackCooldown, 0.25f);
                    }
                    continue;
                }
                if (c.AttackCooldown > 0f) continue;
                PerformAttack(c);
            }

            ResolveCatCollisions();

            // --- rule violation checks after movement ---
            if (ActiveRule == RuleType.RestrictedZone || ActiveRule == RuleType.AwayFromPond)
            {
                float r2 = RuleZoneRadius * RuleZoneRadius;
                for (int i = 0; i < Cats.Count; i++)
                {
                    Cat c = Cats[i];
                    if (c.Dead || !c.IsHuman || c.IsHidden) continue;
                    if (Vec2.SqrDistance(c.Pos, RuleZoneCenter) <= r2) FlagViolation(c, ActiveRule);
                }
            }
            else if (ActiveRule == RuleType.TabooCat)
            {
                Cat taboo = GetCat(RuleTabooCatId);
                if (taboo != null && !taboo.Dead)
                {
                    float r2 = cfg.TabooRadius * cfg.TabooRadius;
                    for (int i = 0; i < Cats.Count; i++)
                    {
                        Cat c = Cats[i];
                        if (c.Dead || !c.IsHuman || c.IsHidden || c == taboo) continue;
                        if (Vec2.SqrDistance(c.Pos, taboo.Pos) <= r2) FlagViolation(c, RuleType.TabooCat);
                    }
                }
            }
            else if (ActiveRule == RuleType.SocialDistance)
            {
                float th2 = cfg.SocialViolationThreshold * cfg.SocialViolationThreshold;
                for (int i = 0; i < Cats.Count; i++)
                {
                    Cat c = Cats[i];
                    if (c.Dead) continue;
                    if (!c.IsHuman || c.IsHidden)
                    {
                        c.CloseViolationTimer = 0f;
                        continue;
                    }
                    bool tooClose = false;
                    for (int k = 0; k < Cats.Count; k++)
                    {
                        Cat o = Cats[k];
                        if (o == c || o.Dead || o.IsHidden) continue;
                        if (Vec2.SqrDistance(o.Pos, c.Pos) <= th2) { tooClose = true; break; }
                    }
                    if (tooClose)
                    {
                        c.CloseViolationTimer += dt;
                        if (c.CloseViolationTimer >= cfg.SocialGrace)
                        {
                            FlagViolation(c, RuleType.SocialDistance);
                            c.CloseViolationTimer = 0f;
                        }
                    }
                    else
                    {
                        c.CloseViolationTimer = 0f;
                    }
                }
            }

            UpdateStealthAndScoring(dt);
            CheckEnd();
        }

        /// <summary>
        /// End-of-tick bookkeeping for the multidimensional score: dark zones/puddles, stealth flags,
        /// hide score (near AI while hidden), chase-escape bonus, detection penalty and landmark exploration.
        /// </summary>
        private void ExplodeFirecracker(Prop p)
        {
            float r2 = Config.FirecrackerRadius * Config.FirecrackerRadius;
            int hits = 0;
            for (int i = 0; i < Cats.Count; i++)
            {
                Cat t = Cats[i];
                if (t.Dead || t.IsHidden || t.State == CatState.PlayDead || t.State == CatState.Perch) continue;
                if (Vec2.SqrDistance(t.Pos, p.Pos) > r2) continue;
                if (DamageCat(t, Config.FirecrackerDamage, -1, false, false, Config.FirecrackerKnockback)) hits++;
            }
            Emit(SimEventKind.Info, "鞭炮箱炸了！轰——" + (hits > 0 ? " " + hits + " 只基米被炸飞" : ""));
        }

        private void ShockZap(Cat user, Prop p)
        {
            float r2 = Config.ShockRadius * Config.ShockRadius;
            int hits = 0;
            for (int i = 0; i < Cats.Count; i++)
            {
                Cat t = Cats[i];
                if (t == user || t.Dead || t.IsHidden || t.State == CatState.PlayDead || t.State == CatState.Perch) continue;
                if (Vec2.SqrDistance(t.Pos, p.Pos) > r2) continue;
                if (DamageCat(t, Config.ShockDamage, user.Id, false, false, Config.ShockKnockback))
                {
                    hits++;
                    if (!t.Dead && t.State == CatState.Normal) ApplyStartle(t, p.Pos, Config.ShockStun, 1.5f);
                }
            }
            if (user.IsHuman) Emit(SimEventKind.Item, hits > 0 ? "噼里啪啦！电箱电到了 " + hits + " 只基米！" : "噼里啪啦！电火花四溅，可惜旁边没有猫", user.Id);
            else Emit(SimEventKind.Info, "噼里啪啦！电箱冒出电火花！");
        }

        private void PressMysteryButton(Cat c, Prop p)
        {
            float roll;
            if (DebugButtonOutcome < 0) roll = Rng.NextFloat();
            else if (DebugButtonOutcome == 0) roll = 0.10f;
            else if (DebugButtonOutcome == 1) roll = 0.50f;
            else if (DebugButtonOutcome == 2) roll = 0.70f;
            else if (DebugButtonOutcome == 3) roll = 0.85f;
            else roll = 0.95f;
            if (roll < 0.45f)
            {
                int n = Math.Max(4, Config.MouseSwarmCount);
                for (int i = 0; i < n; i++)
                {
                    float ang = Rng.Angle();
                    float r = Rng.Range(0.35f, 1.7f);
                    Vec2 pos = ResolveStaticCollision(Arena.ClampToBounds(p.Pos + new Vec2((float)Math.Cos(ang), (float)Math.Sin(ang)) * r, 0.5f), 0.4f);
                    Critters.Add(new Critter { Id = _nextCritterId++, Kind = CritterKind.Mouse, Pos = pos, Facing = Rng.Angle(), Lifetime = Config.CritterLifetime, Active = true, WanderTimer = 0f });
                }
                Emit(SimEventKind.Info, "按钮下面钻出一大群老鼠！吱吱吱——");
            }
            else if (roll < 0.65f)
            {
                MeteorPos = PickMeteorTarget();
                MeteorTimer = Config.MeteorWarnTime;
                Emit(SimEventKind.Info, "按钮：天上怎么掉陨石了？！");
            }
            else if (roll < 0.80f)
            {
                float r2 = 6f * 6f;
                int n = 0;
                for (int i = 0; i < Cats.Count; i++)
                {
                    Cat t = Cats[i];
                    if (t.Dead) continue;
                    if (Vec2.SqrDistance(t.Pos, p.Pos) > r2) continue;
                    t.CatnipTimer = Math.Max(t.CatnipTimer, 4f);
                    t.Hp = Math.Min(t.MaxHp, t.Hp + 1);
                    n++;
                }
                Emit(SimEventKind.Info, "按钮喷出一股猫薄荷味的喷雾！附近的 " + n + " 只基米都兴奋了");
            }
            else if (roll < 0.90f)
            {
                float r2 = 9f * 9f;
                int n = 0;
                for (int i = 0; i < Cats.Count; i++)
                {
                    Cat t = Cats[i];
                    if (t.Dead || t.Kind != CatKind.Ai || t.State == CatState.Reflex) continue;
                    if (Vec2.SqrDistance(t.Pos, p.Pos) > r2) continue;
                    float ang = Rng.Angle();
                    float rr = Rng.Range(1.4f, 2.8f);
                    t.AiDistractPos = ResolveStaticCollision(Arena.ClampToBounds(p.Pos + new Vec2((float)Math.Cos(ang), (float)Math.Sin(ang)) * rr, 0.5f), 0.45f);
                    t.AiDistractTimer = 3f;
                    t.AiStandoffTimer = 0f;
                    t.AiStandoffTargetId = -1;
                    n++;
                }
                Emit(SimEventKind.Info, "按钮播放了老吴的叫声！" + (n > 0 ? "附近的 " + n + " 只基米全围过来了！" : "但附近没有基米"));
            }
            else
            {
                float r2 = Config.FirecrackerRadius * Config.FirecrackerRadius;
                int hits = 0;
                for (int i = 0; i < Cats.Count; i++)
                {
                    Cat t = Cats[i];
                    if (t.Dead || t.IsHidden || t.State == CatState.PlayDead || t.State == CatState.Perch) continue;
                    if (Vec2.SqrDistance(t.Pos, p.Pos) > r2) continue;
                    if (DamageCat(t, Config.FirecrackerDamage, -1, false, false, Config.FirecrackerKnockback)) hits++;
                }
                Emit(SimEventKind.Info, "按钮：轰！！！" + (hits > 0 ? " " + hits + " 只基米被炸飞" : ""));
            }
            if (c.IsHuman) Emit(SimEventKind.Item, "按下了神秘按钮…", c.Id);
        }

        /// <summary>Debug / promo hook: start a meteor warning at a chosen spot.</summary>
        public void DebugTriggerMeteor(Vec2 pos, float warnTime)
        {
            MeteorPos = ResolveStaticCollision(Arena.ClampToBounds(pos, 0.4f), 0.4f);
            MeteorTimer = Math.Max(0.2f, warnTime);
            MeteorFxTimer = 0f;
        }

        private void UpdateMeteor(float dt)
        {
            if (MeteorFxTimer > 0f) MeteorFxTimer -= dt;
            if (MeteorTimer > 0f)
            {
                MeteorTimer -= dt;
                if (MeteorTimer <= 0f)
                {
                    MeteorTimer = 0f;
                    ImpactMeteor();
                }
            }
        }

        private Vec2 PickMeteorTarget()
        {
            for (int attempt = 0; attempt < 24; attempt++)
            {
                Vec2 p;
                if (attempt < 12 && Cats.Count > 0 && Rng.Chance(0.65f))
                {
                    Cat c = null;
                    for (int k = 0; k < 6; k++)
                    {
                        Cat cand = Cats[Rng.Range(0, Cats.Count)];
                        if (!cand.Dead && cand.State != CatState.InBox && cand.UnderVehicleId < 0) { c = cand; break; }
                    }
                    if (c == null) c = Cats[Rng.Range(0, Cats.Count)];
                    float ang = Rng.Angle();
                    float r = Rng.Range(0.8f, 2.6f);
                    p = c.Pos + new Vec2((float)Math.Cos(ang), (float)Math.Sin(ang)) * r;
                }
                else p = Arena.RandomWalkable(ref Rng, 0.6f);
                p = ResolveStaticCollision(Arena.ClampToBounds(p, 0.4f), 0.4f);
                if (Arena.InBounds(p, 0.3f)) return p;
            }
            return new Vec2(0f, 0f);
        }

        private void ImpactMeteor()
        {
            MeteorFxTimer = 1.2f;
            float r2 = Config.MeteorRadius * Config.MeteorRadius;
            int hitCount = 0;
            for (int i = 0; i < Cats.Count; i++)
            {
                Cat c = Cats[i];
                if (c.Dead || c.IsHidden || c.State == CatState.PlayDead || c.State == CatState.Perch) continue;
                if (Vec2.SqrDistance(c.Pos, MeteorPos) > r2) continue;
                bool hit = DamageCat(c, Config.MeteorDamage, -1, false, false, Config.MeteorKnockback);
                if (hit) hitCount++;
            }
            Emit(SimEventKind.Info, "陨石砸了下来！范围内的 " + hitCount + " 只基米受到 " + ((int)Math.Round(Config.MeteorDamage)) + " 点伤害");
        }

        private void UpdateStealthAndScoring(float dt)
        {
            MatchConfig cfg = Config;
            float lampR2 = cfg.LampDarkRadius * cfg.LampDarkRadius;
            for (int i = 0; i < Cats.Count; i++)
            {
                Cat c = Cats[i];
                if (c.Dead) { c.InDarkZone = false; c.InPuddle = false; c.IsStealthActive = false; continue; }
                c.InDarkZone = false;
                c.InPuddle = false;
            }
            for (int pi = 0; pi < Props.Count; pi++)
            {
                Prop p = Props[pi];
                if (p.Type == PropType.Puddle)
                {
                    float pr2 = p.Radius * p.Radius;
                    for (int i = 0; i < Cats.Count; i++)
                    {
                        Cat c = Cats[i];
                        if (c.Dead) continue;
                        if (Vec2.SqrDistance(c.Pos, p.Pos) <= pr2) c.InPuddle = true;
                    }
                }
                else if (p.Type == PropType.LampPost && !p.On)
                {
                    for (int i = 0; i < Cats.Count; i++)
                    {
                        Cat c = Cats[i];
                        if (c.Dead) continue;
                        if (Vec2.SqrDistance(c.Pos, p.Pos) <= lampR2) c.InDarkZone = true;
                    }
                }
            }

            float nearR2 = cfg.HideNearAiRange * cfg.HideNearAiRange;
            for (int i = 0; i < Cats.Count; i++)
            {
                Cat c = Cats[i];
                if (c.Dead) { c.IsStealthActive = false; continue; }
                bool stealth = c.State == CatState.InBox || c.WearingBag || c.State == CatState.PlayDead ||
                               c.State == CatState.Perch || (c.State == CatState.Grooming && c.Busy == BusyKind.Nap) ||
                               c.InDarkZone;
                if (!stealth && c.UnderVehicleId >= 0)
                {
                    Vehicle v = GetVehicle(c.UnderVehicleId);
                    if (v != null && v.Parked) stealth = true;
                }
                c.IsStealthActive = stealth;

                bool chased = false;
                bool nearAi = false;
                for (int k = 0; k < Cats.Count; k++)
                {
                    Cat o = Cats[k];
                    if (o == c || o.Dead || o.Kind != CatKind.Ai) continue;
                    if (o.AiAggroTargetId == c.Id && o.AiAggroTimer > 0f) chased = true;
                    if (Vec2.SqrDistance(o.Pos, c.Pos) <= nearR2) nearAi = true;
                }

                if (chased)
                {
                    c.WasChasedTimer = cfg.HideChaseMemory;
                    if (stealth && !c.HideDetectedFlag)
                    {
                        c.HideDetectedFlag = true;
                        if (c.ScoreHide > 0) c.ScoreHide = Math.Max(0, c.ScoreHide - cfg.HideDetectedPenalty);
                    }
                }
                else
                {
                    c.HideDetectedFlag = false;
                    if (stealth && c.WasChasedTimer > 0f)
                    {
                        c.WasChasedTimer = 0f;
                        c.ScoreHide += cfg.HideEscapeScore;
                        if (c.IsHuman) Emit(SimEventKind.Item, "成功甩掉了追兵！隐藏 +" + cfg.HideEscapeScore, c.Id);
                    }
                }
                if (c.WasChasedTimer > 0f) c.WasChasedTimer -= dt;

                if (stealth && nearAi && !chased && c.ScoreHide < cfg.HideScoreCap)
                {
                    c.HideAccum += cfg.HideScorePerSecond * dt;
                    if (c.HideAccum >= 1f)
                    {
                        c.HideAccum -= 1f;
                        c.ScoreHide += 1;
                    }
                }
                else if (!stealth)
                {
                    c.HideAccum = 0f;
                }

                for (int lm = 0; lm < Scoring.LandmarkCount; lm++)
                {
                    if ((c.ExploreMask & (1 << lm)) != 0) continue;
                    Scoring.Landmark L = Scoring.Landmarks[lm];
                    if (Vec2.SqrDistance(c.Pos, L.Pos) <= L.Radius * L.Radius)
                    {
                        c.ExploreMask |= 1 << lm;
                        c.ScoreExplore += cfg.ExploreScorePerLandmark;
                        if (c.IsHuman) Emit(SimEventKind.Item, "发现地标「" + L.Name + "」探索 +" + cfg.ExploreScorePerLandmark, c.Id);
                    }
                }
            }
        }

        /// <summary>Advance the simulation by a number of seconds (test convenience).</summary>
        public void StepSeconds(float seconds)
        {
            int ticks = (int)Math.Round(seconds / Config.TickSeconds);
            for (int i = 0; i < ticks && !Result.Ended; i++) Step();
        }
    }
}

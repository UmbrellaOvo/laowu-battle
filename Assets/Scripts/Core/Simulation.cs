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
        public MapEventKind MapEvent { get; private set; }
        public Vec2 MapEventPos { get; private set; }
        public Vec2 MapEventTarget { get; private set; }
        public float MapEventTimer { get; private set; }
        public float MapEventWarn { get; private set; }
        public ulong BuildingDownMask => _buildingDownMask;

        private ulong _buildingDownMask;
        private int _defaultEventIdx;
        private int _dangerEventIdx;
        private int _meteorShowerLeft;
        private Vec2 _trainStart;
        private Vec2 _trainDir;
        private float _trainDist;
        private float _trainTotal;
        private int _trainRoute = -1;
        private bool _trainHouseMsg;
        private bool _trainCarsWrecked;
        private float _tornadoMsgTimer;
        private static readonly float[] DefaultEventAt = { 0.55f, 0.77f, 0.90f };
        private static readonly int[] DefaultEventKind = { 0, 1, 5 }; // 0 rat, 1 train, 5 random (rat / meteor shower / fish feast)
        private static readonly float[] DangerEventAt = { 0.26f, 0.35f, 0.44f, 0.52f, 0.60f, 0.68f, 0.76f, 0.84f, 0.91f };
        private static readonly int[] DangerEventKind = { 0, 1, 4, 3, 2, 0, 1, 4, 2 }; // 0 rat, 1 train, 2 tornado, 3 meteor shower, 4 fish feast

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
            bool[] keep = new bool[spawns.Length];
            if (!Config.RandomProps)
            {
                for (int i = 0; i < spawns.Length; i++) keep[i] = true;
            }
            else
            {
                // Every type keeps at least a small core; the rest of the 164-prop layout is rolled per match.
                int[] seen = new int[64];
                float chance = Config.PropKeepChance;
                for (int i = 0; i < spawns.Length; i++)
                {
                    PropType type = spawns[i].Type;
                    int t = (int)type;
                    int min = MinPropsFor(type);
                    bool k = seen[t] < min || Rng.Chance(KeepChanceFor(type, chance));
                    if (k) seen[t]++;
                    keep[i] = k;
                }
            }
            for (int i = 0; i < spawns.Length; i++)
            {
                if (!keep[i]) continue;
                PropSpawn sp = spawns[i];
                var p = new Prop
                {
                    Id = Props.Count,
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
                    case PropType.BananaPeel:
                        p.MaxHp = Config.BananaHp; p.Hp = p.MaxHp; p.Available = true;
                        break;
                    case PropType.Skateboard:
                        p.MaxHp = Config.SkateDurability; p.Hp = p.MaxHp; p.Available = true;
                        break;
                    case PropType.Rocket:
                    case PropType.Firecracker:
                    case PropType.BlackHole:
                    case PropType.RainCloud:
                    case PropType.InvisibilityCloak:
                    case PropType.ClothStrip:
                    case PropType.BouncyGlue:
                    case PropType.LongKnife:
                    case PropType.Radar:
                        p.MaxHp = 1f; p.Hp = 1f; p.Available = true; p.On = false;
                        break;
                    default:
                        p.MaxHp = 1f; p.Hp = 1f; p.Available = true;
                        break;
                }
                Props.Add(p);
            }
        }

        private static int MinPropsFor(PropType type)
        {
            switch (type)
            {
                case PropType.CardboardBox: return 5;
                case PropType.TrashCan: return 3;
                case PropType.Tree: return 8;
                case PropType.Bench: return 3;
                case PropType.Bell: return 2;
                case PropType.FishSnack: return 3;
                case PropType.Catnip: return 2;
                case PropType.ScratchPost: return 2;
                case PropType.Portal: return 2;
                case PropType.BlackHole: return 0;
                case PropType.InvisibilityCloak: return 0;
                case PropType.BananaPeel: return 0;
                case PropType.ClothStrip: return 0;
                case PropType.BouncyGlue: return 0;
                case PropType.LongKnife: return 0;
                case PropType.Radar: return 0;
                case PropType.Skateboard: return 0;
                default: return 1;
            }
        }

        private float KeepChanceFor(PropType type, float baseChance)
        {
            if (type == PropType.BlackHole) return Config.BlackHoleSpawnChance;
            if (type == PropType.InvisibilityCloak || type == PropType.BananaPeel || type == PropType.ClothStrip ||
                type == PropType.BouncyGlue || type == PropType.LongKnife || type == PropType.Radar || type == PropType.Skateboard)
                return 0.5f;
            if (type == PropType.GlassBottle) return 0.55f;
            return baseChance;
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

            float aggressiveShare = Config.EffectiveAiAggressiveShare();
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
            return Arena.ResolveCollision(new Vec2(0f, 3.5f), Config.CatRadius, _buildingDownMask);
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
                case RuleType.RhythmCat:
                    return RuleCategory.Task;
                case RuleType.RestrictedZone:
                case RuleType.TabooCat:
                case RuleType.ReverseWalk:
                case RuleType.BouncyProps:
                    return RuleCategory.Bizarre;
                case RuleType.QuietTime:
                case RuleType.PeaceTime:
                case RuleType.SocialDistance:
                case RuleType.AwayFromPond:
                case RuleType.NoVandalism:
                case RuleType.IceRink:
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
                case RuleType.RhythmCat: return "自信音游猫";
                case RuleType.BouncyProps: return "弹力极强";
                case RuleType.IceRink: return "遛基场";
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
                case RuleType.RhythmCat:
                    return tag + "自信音游猫！跟着节拍按 G 打拍子，命中率达到 80% 就算通过（共 " + Config.RhythmNotes + " 拍）";
                case RuleType.BouncyProps:
                    return tag + "弹力极强！有些道具被永久换成了超高弹力陷阱（外观没变），使用它时道具自己会弹飞，不会恢复；弹力胶也能把道具变成永久弹力";
                case RuleType.IceRink:
                    return tag + "遛基场！场地上出现一块大冰面，在冰上移动惯性极大，小心滑出去！";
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
                if (c == seeker || c.Dead || c.IsHidden || c.State == CatState.PlayDead || c.State == CatState.Perch || c.InvisTimer > 0f) continue;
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
            if (target.InvisTimer > 0f) return true;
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
                p = Arena.ResolveCollision(p, radius, _buildingDownMask);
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
                for (int i = 0; i < Vehicles.Count; i++)
                {
                    Vehicle v = Vehicles[i];
                    if (!v.Wrecked) continue;
                    float min = 0.95f + radius;
                    float dx = p.X - v.Pos.X;
                    float dy = p.Y - v.Pos.Y;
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
                        else p.X = v.Pos.X + min + 1e-3f;
                    }
                }
            }
            return Arena.ResolveCollision(p, radius, _buildingDownMask);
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

        public void DebugSetTime(float seconds)
        {
            Time = System.Math.Max(0f, System.Math.Min(Config.MatchDuration - 1f, seconds));
        }

        public bool DebugDamage(int catIndex, float amount)
        {
            Cat c = GetCat(catIndex);
            if (c == null) return false;
            return DamageCat(c, amount, -1, false);
        }

        public Prop DebugSpawnProp(PropType type, Vec2 pos)
        {
            pos = ResolveStaticCollision(Arena.ClampToBounds(pos, 0.5f), 0.35f);
            var p = new Prop { Id = Props.Count, Type = type, Pos = pos, Radius = 0.35f, Available = true, MaxHp = 1f, Hp = 1f };
            switch (type)
            {
                case PropType.WaterGun:
                    p.MaxHp = Config.WaterGunUses; p.Hp = p.MaxHp; break;
                case PropType.BananaPeel:
                    p.MaxHp = Config.BananaHp; p.Hp = p.MaxHp; break;
                case PropType.Skateboard:
                    p.MaxHp = Config.SkateDurability; p.Hp = p.MaxHp; break;
                case PropType.Firecracker:
                case PropType.BlackHole:
                case PropType.Rocket:
                case PropType.RainCloud:
                case PropType.InvisibilityCloak:
                case PropType.ClothStrip:
                case PropType.BouncyGlue:
                case PropType.LongKnife:
                case PropType.Radar:
                    p.On = false; break;
            }
            Props.Add(p);
            return p;
        }

        public void DebugUseCarried(int slot)
        {
            Cat h = FindHuman(slot);
            if (h == null || h.Dead) return;
            if (h.Carry != CarryKind.Prop) return;
            Prop p = GetProp(h.CarryPropId);
            if (p == null || !p.Carried || p.CarrierId != h.Id) return;
            h.State = CatState.Normal;
            h.ToolCooldown = 0f;
            UseCarriedProp(h, p);
        }

        public void DebugGiveCarried(int slot, PropType type)
        {
            Cat h = FindHuman(slot);
            if (h == null || h.Dead) return;
            if (h.Carry == CarryKind.Prop) DropCarriedProp(h);
            Prop p = DebugSpawnProp(type, h.Pos);
            PickUpProp(h, p);
        }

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
                RuleZoneCenter = Arena.ResolveCollision(zoneCenter, RuleZoneRadius, _buildingDownMask);
            }
            else if (type == RuleType.IceRink && !float.IsNaN(zoneCenter.X))
            {
                RuleZoneCenter = Arena.ResolveCollision(Arena.ClampToBounds(zoneCenter, 0.5f), 0.5f, _buildingDownMask);
            }
        }

        public void DebugTeleportHuman(int slot, Vec2 pos)
        {
            Cat human = FindHuman(slot);
            if (human == null || human.Dead) return;
            human.Pos = ResolveStaticCollision(pos, Config.CatRadius);
            human.Vel = Vec2.Zero;
            human.SlideVel = Vec2.Zero;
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

        private Vec2 PickRandomPropSpot(Prop p)
        {
            for (int attempt = 0; attempt < 70; attempt++)
            {
                Vec2 cand = Arena.RandomWalkable(ref Rng, 1.3f);
                cand = ResolveStaticCollision(Arena.ClampToBounds(cand, 0.6f), Math.Max(0.35f, p.Radius));
                if (Arena.IsBlocked(cand, p.Radius + 0.55f, _buildingDownMask)) continue;
                if (IsNearSolidProp(cand, p.Radius + 0.45f)) continue;
                bool nearOther = false;
                for (int i = 0; i < Props.Count; i++)
                {
                    Prop o = Props[i];
                    if (o == p || !o.Available) continue;
                    float min = o.Radius + p.Radius + 0.35f;
                    if (Vec2.SqrDistance(o.Pos, cand) < min * min) { nearOther = true; break; }
                }
                if (nearOther) continue;
                bool nearCat = false;
                for (int i = 0; i < Cats.Count; i++)
                {
                    if (Cats[i].Dead) continue;
                    if (Vec2.SqrDistance(Cats[i].Pos, cand) < 1.5f * 1.5f) { nearCat = true; break; }
                }
                if (nearCat && attempt < 40) continue;
                return cand;
            }
            return ResolveStaticCollision(Arena.RandomWalkable(ref Rng, 1.0f), 0.35f);
        }

        private static string PropDisplayName(PropType t)
        {
            switch (t)
            {
                case PropType.FishSnack: return "小鱼干";
                case PropType.Catnip: return "猫薄荷";
                case PropType.FoodBowl: return "猫碗";
                case PropType.WaterGun: return "水枪";
                case PropType.Balloon: return "气球";
                case PropType.MysteryButton: return "神秘按钮";
                case PropType.Firecracker: return "炸药";
                case PropType.ShockBox: return "电箱";
                case PropType.Rocket: return "火箭";
                case PropType.InvisibilityCloak: return "隐身衣";
                case PropType.BananaPeel: return "香蕉皮";
                case PropType.ClothStrip: return "布条";
                case PropType.BouncyGlue: return "弹力胶";
                case PropType.LongKnife: return "长刀";
                case PropType.Radar: return "雷达";
                case PropType.Skateboard: return "滑板";
                case PropType.GlassBottle: return "玻璃瓶";
                case PropType.Trampoline: return "蹦床";
                default: return "道具";
            }
        }

        private void RespawnRelocated(Prop p)
        {
            p.Pos = PickRandomPropSpot(p);
            p.Available = true;
            p.Toppled = false;
            p.Broken = false;
            p.On = false;
            p.Hp = p.MaxHp;
            p.Timer = 0f;
            p.Respawning = false;
            p.Bouncy = false;
            p.Carried = false;
            p.CarrierId = -1;
            p.InFlight = false;
            p.BounceActive = false;
            Emit(SimEventKind.Info, PropDisplayName(p.Type) + "在别的地方重新出现了！");
        }

        // ------------------------------------------------------------------ M20 carry & projectile helpers

        private void ClearMouth(Cat c)
        {
            c.Carry = CarryKind.None;
            c.CarryPropId = -1;
        }

        private void DropCarriedProp(Cat c)
        {
            if (c.Carry == CarryKind.Prop)
            {
                Prop p = GetProp(c.CarryPropId);
                ClearMouth(c);
                c.KnifeSpinning = false;
                if (p != null)
                {
                    p.Carried = false;
                    p.CarrierId = -1;
                    p.Pos = ResolveStaticCollision(Arena.ClampToBounds(c.Pos, 0.5f), 0.35f);
                    if (p.Type == PropType.Firecracker && p.On)
                    {
                        p.Available = false;
                    }
                    else
                    {
                        p.Available = true;
                        p.Respawning = false;
                        p.InFlight = false;
                        p.Timer = 0f;
                        if (p.Type == PropType.BananaPeel)
                        {
                            p.BounceActive = true;
                            p.BounceOrigin = p.Pos;
                            p.BounceTime = 0f;
                            p.BounceAngle = Rng.Angle();
                        }
                    }
                }
            }
            else
            {
                c.KnifeSpinning = false;
            }
        }

        private void ConsumeCarried(Cat c, Prop p, float respawn)
        {
            if (c.Carry == CarryKind.Prop && c.CarryPropId == p.Id) ClearMouth(c);
            c.KnifeSpinning = false;
            p.Carried = false;
            p.CarrierId = -1;
            p.Available = false;
            p.InFlight = false;
            p.Respawning = true;
            p.Timer = respawn;
            p.BounceActive = false;
        }

        private void PickUpProp(Cat c, Prop p)
        {
            if (p == null || !p.Available || p.Carried || p.InFlight || p.Respawning || p.CarrierId >= 0) return;
            if (c.Carry != CarryKind.None) return;
            p.Available = false;
            p.Carried = true;
            p.CarrierId = c.Id;
            p.InFlight = false;
            p.BounceActive = false;
            p.Broken = false;
            if (p.Type != PropType.Firecracker || !p.On) p.Timer = 0f;
            c.Carry = CarryKind.Prop;
            c.CarryPropId = p.Id;
            MarkItem(c, p.Type);
            if (c.IsHuman) Emit(SimEventKind.Item, "叼起了" + PropDisplayName(p.Type) + "（攻击=使用 / 互动=放下）", c.Id);
        }

        private void LaunchProp(Prop p, Vec2 from, Vec2 to, float flightTime, int targetId)
        {
            from = ResolveStaticCollision(Arena.ClampToBounds(from, 0.5f), 0.35f);
            to = ResolveStaticCollision(Arena.ClampToBounds(to, 0.5f), 0.35f);
            p.FlyFrom = from;
            p.FlyTo = to;
            p.FlyDuration = Math.Max(0.05f, flightTime);
            p.FlyTimer = p.FlyDuration;
            p.InFlight = true;
            p.Carried = false;
            p.CarrierId = -1;
            p.Available = false;
            p.BounceActive = false;
            p.TargetId = targetId;
        }

        private void UpdateGenericPropFlight(Prop p, float dt)
        {
            if ((p.Type == PropType.InvisibilityCloak || p.Type == PropType.ClothStrip) && p.TargetId >= 0)
            {
                Cat t = GetCat(p.TargetId);
                if (t != null && !t.Dead) p.FlyTo = t.Pos;
            }
            if (p.Type == PropType.Firecracker && p.On)
            {
                p.Timer -= dt;
                if (p.Timer <= 0f)
                {
                    p.InFlight = false;
                    p.On = false;
                    p.Available = false;
                    p.Respawning = true;
                    p.Timer = Config.FirecrackerRespawn;
                    p.Carried = false;
                    p.CarrierId = -1;
                    ExplodeFirecracker(p);
                    return;
                }
            }
            p.FlyTimer -= dt;
            float k = 1f - Math.Max(0f, p.FlyTimer / Math.Max(0.01f, p.FlyDuration));
            if (k > 1f) k = 1f;
            p.Pos = Vec2.Lerp(p.FlyFrom, p.FlyTo, k);
            if (p.FlyTimer <= 0f)
            {
                p.FlyTimer = 0f;
                p.Pos = p.FlyTo;
                p.InFlight = false;
                OnPropLanded(p);
            }
        }

        private void OnPropLanded(Prop p)
        {
            switch (p.Type)
            {
                case PropType.BananaPeel:
                    p.Available = true;
                    p.Respawning = false;
                    p.Hp = Config.BananaHp;
                    p.MaxHp = Config.BananaHp;
                    p.BounceActive = true;
                    p.BounceOrigin = p.Pos;
                    p.BounceTime = 0f;
                    p.BounceAngle = Rng.Angle();
                    break;
                case PropType.Firecracker:
                    p.Available = false;
                    p.Respawning = false;
                    p.Carried = false;
                    p.CarrierId = -1;
                    break;
                case PropType.InvisibilityCloak:
                {
                    Cat t = GetCat(p.TargetId);
                    p.Carried = false;
                    p.CarrierId = -1;
                    p.Available = false;
                    p.Respawning = true;
                    p.Timer = Config.InvisibilityRespawn;
                    if (t != null && !t.Dead)
                    {
                        t.InvisTimer = Config.InvisibilityDuration;
                        Emit(SimEventKind.Info, t.Name + " 披上了隐身衣，隐身 " + Config.InvisibilityDuration.ToString("0.#") + " 秒！");
                    }
                    break;
                }
                case PropType.ClothStrip:
                {
                    Cat t = GetCat(p.TargetId);
                    p.Carried = false;
                    p.CarrierId = -1;
                    if (t != null && !t.Dead)
                    {
                        t.ClothTimer = Config.ClothDuration;
                        t.ClothGroomTimer = Config.ClothFirstGroomDelay;
                        p.Available = false;
                        p.Respawning = true;
                        p.Timer = Config.ClothDuration + Config.ClothRespawn;
                        Emit(SimEventKind.Info, "布条黏在了 " + t.Name + " 头上，会隔一会儿强制舔毛！");
                    }
                    else
                    {
                        p.Available = true;
                        p.Respawning = false;
                    }
                    break;
                }
                case PropType.BouncyGlue:
                {
                    Prop target = p.TargetId >= 0 ? GetProp(p.TargetId) : null;
                    p.Carried = false;
                    p.CarrierId = -1;
                    p.Available = false;
                    p.Respawning = true;
                    p.Timer = Config.BouncyGlueRespawn;
                    if (target != null && target.Available && !target.Carried && !Prop.IsCarryableType(target.Type))
                    {
                        target.Bouncy = true;
                        Emit(SimEventKind.Info, PropDisplayName(target.Type) + " 被涂上了弹力胶，变成永久弹力道具了！");
                    }
                    break;
                }
                default:
                    p.Available = true;
                    p.Respawning = false;
                    p.Carried = false;
                    p.CarrierId = -1;
                    break;
            }
        }

        private void BouncePropAway(Prop p, Cat user)
        {
            float ang = Rng.Angle();
            float dist = Rng.Range(Config.BouncyThrowMin, Config.BouncyThrowMax);
            Vec2 dir = new Vec2((float)Math.Cos(ang), (float)Math.Sin(ang));
            Vec2 from = p.Pos;
            Vec2 to = ResolveStaticCollision(Arena.ClampToBounds(from + dir * dist, 0.5f), 0.35f);
            LaunchProp(p, from, to, Config.BouncyThrowFlight, -1);
            p.Bouncy = true;
            if (user != null && user.IsHuman)
                Emit(SimEventKind.Item, "弹力极强！" + PropDisplayName(p.Type) + " 自己弹走了！", user.Id);
        }

        private void StartAirborne(Cat c, float distance)
        {
            Vec2 fdir = new Vec2((float)Math.Cos(c.Facing), (float)Math.Sin(c.Facing));
            Vec2 dest = ResolveStaticCollision(Arena.ClampToBounds(c.Pos + fdir * distance, 0.5f), Config.CatRadius);
            CancelActionLock(c);
            c.HeavyCharging = false;
            c.HeavyChargeTimer = 0f;
            c.KnifeSpinning = false;
            c.BananaSlipTimer = 0f;
            c.Vel = Vec2.Zero;
            c.SlideVel = Vec2.Zero;
            c.Reflex = ReflexType.None;
            c.ReflexTimer = 0f;
            c.AirStart = c.Pos;
            c.AirEnd = dest;
            c.AirDuration = Config.TrampolineAirTime;
            c.AirTimer = c.AirDuration;
            c.State = CatState.Airborne;
            c.StateTimer = 0f;
        }

        private void UpdateAirborne(Cat c, float dt)
        {
            c.AirTimer -= dt;
            if (c.AirTimer <= 0f)
            {
                c.Pos = ResolveStaticCollision(c.AirEnd, Config.CatRadius);
                c.AirTimer = 0f;
                c.State = CatState.Normal;
                c.StateTimer = 0f;
                Emit(SimEventKind.Info, c.Name + " 落了下来，把蹦床压塌了！", c.Id);
            }
            else
            {
                float k = 1f - c.AirTimer / Math.Max(0.01f, c.AirDuration);
                c.Pos = Vec2.Lerp(c.AirStart, c.AirEnd, k);
            }
        }

        private Cat FindCloakTarget(Cat c)
        {
            Vec2 fdir = new Vec2((float)Math.Cos(c.Facing), (float)Math.Sin(c.Facing));
            Cat best = null;
            float bestD = Config.InvisibilityTargetRange;
            for (int i = 0; i < Cats.Count; i++)
            {
                Cat t = Cats[i];
                if (t == c || t.Dead || t.IsUntargetable) continue;
                Vec2 d = t.Pos - c.Pos;
                float dist = d.Length;
                if (dist > bestD || dist < 0.05f) continue;
                if (Vec2.Dot(fdir, d / dist) < 0.0f) continue;
                best = t;
                bestD = dist;
            }
            return best;
        }

        private Cat FindRayCat(Cat c, Vec2 fdir, float range, float halfWidth)
        {
            Cat best = null;
            float bestP = float.MaxValue;
            for (int i = 0; i < Cats.Count; i++)
            {
                Cat t = Cats[i];
                if (t == c || t.Dead || t.IsUntargetable) continue;
                Vec2 d = t.Pos - c.Pos;
                float proj = Vec2.Dot(d, fdir);
                if (proj < 0.25f || proj > range) continue;
                float perp = Math.Abs(d.X * fdir.Y - d.Y * fdir.X);
                if (perp > halfWidth + Config.CatRadius) continue;
                if (proj < bestP) { bestP = proj; best = t; }
            }
            return best;
        }

        private Prop FindGlueTarget(Cat c)
        {
            Vec2 fdir = new Vec2((float)Math.Cos(c.Facing), (float)Math.Sin(c.Facing));
            Prop best = null;
            float bestD = Config.BouncyGlueRange;
            for (int i = 0; i < Props.Count; i++)
            {
                Prop p = Props[i];
                if (!p.Available || p.Carried || p.InFlight || p.Respawning || p.Bouncy) continue;
                if (!Prop.IsInteractiveType(p.Type) || Prop.IsCarryableType(p.Type)) continue;
                if (p.Type == PropType.Bell || p.Type == PropType.Portal || p.Type == PropType.BlackHole || p.Type == PropType.Rocket) continue;
                Vec2 d = p.Pos - c.Pos;
                float dist = d.Length;
                if (dist > bestD || dist < 0.05f) continue;
                if (Vec2.Dot(fdir, d / dist) < 0.0f) continue;
                best = p;
                bestD = dist;
            }
            return best;
        }

        private void UseCarriedProp(Cat c, Prop p)
        {
            if (p == null || c.Dead || c.State != CatState.Normal || c.ToolCooldown > 0f) return;
            switch (p.Type)
            {
                case PropType.WaterGun: FireWaterGun(c, p); break;
                case PropType.Balloon: EquipBalloon(c, p); break;
                case PropType.Firecracker: UseFirecracker(c, p); break;
                case PropType.InvisibilityCloak: UseCloak(c, p); break;
                case PropType.BananaPeel: ThrowBanana(c, p); break;
                case PropType.ClothStrip: ThrowCloth(c, p); break;
                case PropType.BouncyGlue: UseGlue(c, p); break;
                case PropType.Skateboard: MountSkateboard(c, p); break;
                default: break;
            }
        }

        private void FireWaterGun(Cat c, Prop p)
        {
            if (p.Hp <= 0f) return;
            c.ToolCooldown = Config.WaterGunCooldown;
            p.Hp -= 1f;
            Vec2 fdir = new Vec2((float)Math.Cos(c.Facing), (float)Math.Sin(c.Facing));
            Cat hit = null;
            float bestD = Config.WaterGunRange;
            for (int i = 0; i < Cats.Count; i++)
            {
                Cat t = Cats[i];
                if (t == c || t.Dead || t.IsUntargetable || t.State == CatState.InBox) continue;
                Vec2 d = t.Pos - c.Pos;
                float dist = d.Length;
                if (dist > bestD || dist < 0.1f) continue;
                float proj = Vec2.Dot(d, fdir);
                if (proj < 0.1f) continue;
                float perp = Math.Abs(d.X * fdir.Y - d.Y * fdir.X);
                if (perp > Config.WaterGunHalfWidth + Config.CatRadius) continue;
                hit = t;
                bestD = dist;
            }
            MarkItem(c, PropType.WaterGun);
            MarkConsume(c);
            if (hit != null)
            {
                hit.WetTimer = Math.Max(hit.WetTimer, Config.WaterGunWetDuration);
                DamageCat(hit, Config.WaterGunDamage, c.Id, false, false, 1.5f);
                if (!hit.Dead && hit.State != CatState.Reflex) StartStress(hit, c);
                if (c.IsHuman) Emit(SimEventKind.Item, "滋——水柱射中了 " + hit.Name + "！（耐久剩 " + (int)Math.Max(0f, p.Hp) + "）", c.Id);
            }
            else if (c.IsHuman) Emit(SimEventKind.Item, "水枪射空了（耐久剩 " + (int)Math.Max(0f, p.Hp) + "）", c.Id);
            if (p.Hp <= 0f)
            {
                p.Hp = 0f;
                ConsumeCarried(c, p, Config.WaterGunRespawn);
                Emit(SimEventKind.Info, "水枪没水了，噗地消失了…过一会儿会在别处出现");
            }
        }

        private void EquipBalloon(Cat c, Prop p)
        {
            c.BalloonShield = true;
            c.BalloonPropId = p.Id;
            ClearMouth(c);
            c.KnifeSpinning = false;
            p.Carried = false;
            p.CarrierId = c.Id;
            p.Available = false;
            p.Respawning = false;
            p.InFlight = false;
            p.On = false;
            MarkConsume(c);
            if (c.IsHuman) Emit(SimEventKind.Item, "把气球系在了身上，可以挡下一次伤害！", c.Id);
        }

        private void UseFirecracker(Cat c, Prop p)
        {
            if (!p.On)
            {
                p.On = true;
                p.Timer = Config.FirecrackerFuse;
                MarkItem(c, PropType.Firecracker);
                if (c.IsHuman) Emit(SimEventKind.Item, "点燃了炸药！再按攻击可以把它扔出去！", c.Id);
            }
            else
            {
                Vec2 fdir = new Vec2((float)Math.Cos(c.Facing), (float)Math.Sin(c.Facing));
                Vec2 landing = ResolveStaticCollision(Arena.ClampToBounds(c.Pos + fdir * Config.FirecrackerThrowRange, 0.5f), 0.35f);
                ClearMouth(c);
                LaunchProp(p, c.Pos, landing, Config.FirecrackerThrowFlight, -1);
                p.On = true;
                MarkConsume(c);
                if (c.IsHuman) Emit(SimEventKind.Item, "扔出了点燃的炸药！", c.Id);
            }
        }

        private void UseCloak(Cat c, Prop p)
        {
            Cat target = FindCloakTarget(c);
            if (target != null)
            {
                ClearMouth(c);
                LaunchProp(p, c.Pos, target.Pos, 0.4f, target.Id);
                MarkConsume(c);
                if (c.IsHuman) Emit(SimEventKind.Item, "把隐身衣抛给了 " + target.Name + "！", c.Id);
            }
            else
            {
                c.InvisTimer = Config.InvisibilityDuration;
                ConsumeCarried(c, p, Config.InvisibilityRespawn);
                MarkConsume(c);
                if (c.IsHuman) Emit(SimEventKind.Item, "披上了隐身衣，隐身 " + Config.InvisibilityDuration.ToString("0.#") + " 秒！", c.Id);
            }
        }

        private void ThrowBanana(Cat c, Prop p)
        {
            Vec2 fdir = new Vec2((float)Math.Cos(c.Facing), (float)Math.Sin(c.Facing));
            Vec2 landing = ResolveStaticCollision(Arena.ClampToBounds(c.Pos + fdir * Config.BananaThrowRange, 0.5f), 0.35f);
            ClearMouth(c);
            p.MaxHp = Config.BananaHp;
            p.Hp = Config.BananaHp;
            LaunchProp(p, c.Pos, landing, Config.BananaFlightTime, -1);
            MarkConsume(c);
            if (c.IsHuman) Emit(SimEventKind.Item, "扔出了香蕉皮！", c.Id);
        }

        private void ThrowCloth(Cat c, Prop p)
        {
            Vec2 fdir = new Vec2((float)Math.Cos(c.Facing), (float)Math.Sin(c.Facing));
            Cat hit = FindRayCat(c, fdir, Config.ClothThrowRange, 0.6f);
            Vec2 landing = hit != null ? hit.Pos : ResolveStaticCollision(Arena.ClampToBounds(c.Pos + fdir * Config.ClothThrowRange, 0.5f), 0.35f);
            ClearMouth(c);
            LaunchProp(p, c.Pos, landing, Config.ClothFlightTime, hit != null ? hit.Id : -1);
            MarkConsume(c);
            if (c.IsHuman) Emit(SimEventKind.Item, hit != null ? "朝 " + hit.Name + " 扔出了布条！" : "扔出了布条！", c.Id);
        }

        private void UseGlue(Cat c, Prop p)
        {
            Prop target = FindGlueTarget(c);
            if (target == null)
            {
                if (c.IsHuman) Emit(SimEventKind.Item, "前面没有可以涂弹力胶的道具", c.Id);
                return;
            }
            ClearMouth(c);
            LaunchProp(p, c.Pos, target.Pos, Config.BouncyGlueFlight, target.Id);
            MarkConsume(c);
            if (c.IsHuman) Emit(SimEventKind.Item, "把弹力胶扔向了 " + PropDisplayName(target.Type) + "！", c.Id);
        }

        private void MountSkateboard(Cat c, Prop p)
        {
            ClearMouth(c);
            c.KnifeSpinning = false;
            p.Carried = false;
            p.CarrierId = c.Id;
            p.Available = false;
            p.Respawning = false;
            p.InFlight = false;
            p.Pos = c.Pos;
            c.SkateRiding = true;
            c.SkatePropId = p.Id;
            c.SkateDurability = p.MaxHp > 0.01f ? p.MaxHp : Config.SkateDurability;
            c.SkateDurabilityMax = Config.SkateDurability;
            c.SlideVel = Vec2.Zero;
            MarkConsume(c);
            if (c.IsHuman) Emit(SimEventKind.Item, "踩上了滑板！移动会消耗耐久", c.Id);
        }

        private void EndSkateboard(Cat c, bool broken)
        {
            if (!c.SkateRiding) return;
            Prop sp = GetProp(c.SkatePropId);
            float dur = c.SkateDurability;
            c.SkateRiding = false;
            c.SkatePropId = -1;
            c.SkateDurability = 0f;
            c.SlideVel = Vec2.Zero;
            c.Vel = Vec2.Zero;
            if (sp != null)
            {
                sp.CarrierId = -1;
                sp.InFlight = false;
                sp.Pos = c.Pos;
                if (broken)
                {
                    sp.Available = false;
                    sp.Respawning = true;
                    sp.Timer = Config.SkateRespawn;
                    sp.Hp = 0f;
                    Emit(SimEventKind.Info, "滑板立刻卡死，速度归零！");
                }
                else
                {
                    sp.Available = true;
                    sp.Respawning = false;
                    sp.Hp = Math.Max(1f, dur);
                }
            }
        }

        private void UpdateCarriedTools(Cat c, InputCommand cmd, float dt)
        {
            if (c.ToolCooldown > 0f) c.ToolCooldown -= dt;
            if (c.Carry != CarryKind.Prop) { c.KnifeSpinning = false; return; }
            Prop p = GetProp(c.CarryPropId);
            if (p == null || !p.Carried || p.CarrierId != c.Id)
            {
                ClearMouth(c);
                c.KnifeSpinning = false;
                return;
            }
            if (c.State != CatState.Normal || c.IsHidden || c.IsAirborne || c.Dead)
            {
                c.KnifeSpinning = false;
                return;
            }
            if (p.Type == PropType.LongKnife)
            {
                bool hold = c.IsHuman && cmd.Attack && c.Stamina > 0.01f;
                if (hold)
                {
                    c.KnifeSpinning = true;
                    c.Stamina = Math.Max(0f, c.Stamina - Config.KnifeStaminaDrain * dt);
                    c.KnifeSpinTick -= dt;
                    if (c.KnifeSpinTick <= 0f)
                    {
                        c.KnifeSpinTick = Config.KnifeSpinPeriod;
                        float r2 = Config.KnifeSpinRadius * Config.KnifeSpinRadius;
                        for (int i = 0; i < Cats.Count; i++)
                        {
                            Cat t = Cats[i];
                            if (t == c || t.Dead || t.IsUntargetable || t.State == CatState.InBox) continue;
                            if (Vec2.SqrDistance(t.Pos, c.Pos) > r2) continue;
                            DamageCat(t, Config.KnifeSpinDamage, c.Id, false, false, Config.AttackKnockback);
                        }
                    }
                    if (c.Stamina <= 0.01f) c.KnifeSpinning = false;
                }
                else
                {
                    c.KnifeSpinning = false;
                    c.KnifeSpinTick = 0f;
                }
                return;
            }
            if (c.IsHuman && c.BufAttack > 0f && c.ToolCooldown <= 0f)
            {
                c.BufAttack = 0f;
                UseCarriedProp(c, p);
            }
        }

        private void TickLitFirecrackerInHand(Cat carrier, Prop p, float dt)
        {
            p.Timer -= dt;
            if (p.Timer <= 0f)
            {
                if (carrier != null && carrier.Carry == CarryKind.Prop && carrier.CarryPropId == p.Id) ClearMouth(carrier);
                p.Carried = false;
                p.CarrierId = -1;
                p.On = false;
                p.Available = false;
                p.Respawning = true;
                p.Timer = Config.FirecrackerRespawn;
                ExplodeFirecracker(p);
            }
        }

        private void TickLitFirecracker(Prop p, float dt)
        {
            p.Timer -= dt;
            if (p.Timer <= 0f)
            {
                p.On = false;
                p.Available = false;
                p.Respawning = true;
                p.Timer = Config.FirecrackerRespawn;
                ExplodeFirecracker(p);
            }
        }

        private void UpdateProps(float dt)
        {
            for (int i = 0; i < Props.Count; i++)
            {
                Prop p = Props[i];

                // Mouth-carried prop follows its carrier.
                if (p.Carried)
                {
                    Cat carrier = p.CarrierId >= 0 ? GetCat(p.CarrierId) : null;
                    if (carrier == null || carrier.Dead || carrier.Carry != CarryKind.Prop || carrier.CarryPropId != p.Id)
                    {
                        p.Carried = false;
                        p.CarrierId = -1;
                        if (p.Type == PropType.Firecracker && p.On) p.Available = false;
                        else { p.Available = true; p.Pos = ResolveStaticCollision(Arena.ClampToBounds(p.Pos, 0.5f), 0.35f); }
                        continue;
                    }
                    p.Pos = carrier.Pos;
                    if (p.Type == PropType.Firecracker && p.On) TickLitFirecrackerInHand(carrier, p, dt);
                    continue;
                }

                // Attached balloon / ridden skateboard follow the carrier (hidden prop; visuals are on the cat rig).
                if (p.CarrierId >= 0 && !p.Available && !p.Respawning && !p.InFlight && (p.Type == PropType.Balloon || p.Type == PropType.Skateboard))
                {
                    Cat carrier = GetCat(p.CarrierId);
                    bool stillOn = carrier != null && !carrier.Dead &&
                                   ((p.Type == PropType.Balloon && carrier.BalloonShield && carrier.BalloonPropId == p.Id) ||
                                    (p.Type == PropType.Skateboard && carrier.SkateRiding && carrier.SkatePropId == p.Id));
                    if (stillOn)
                    {
                        p.Pos = carrier.Pos;
                        continue;
                    }
                    p.CarrierId = -1;
                    p.Respawning = true;
                    p.Available = false;
                    p.Timer = p.Type == PropType.Balloon ? Config.BalloonRespawn : Config.SkateRespawn;
                }

                // Generic thrown-prop flight (bell and frisbee have their own flight logic below).
                if (p.InFlight && p.Type != PropType.Bell && p.Type != PropType.Frisbee)
                {
                    UpdateGenericPropFlight(p, dt);
                    continue;
                }

                // Banana peel hops back and forth around its landing point forever until beaten down.
                if (p.Type == PropType.BananaPeel && p.Available && !p.InFlight && !p.Respawning)
                {
                    if (!p.BounceActive)
                    {
                        p.BounceActive = true;
                        p.BounceOrigin = p.Pos;
                        p.BounceTime = 0f;
                        p.BounceAngle = Rng.Angle();
                    }
                    p.BounceTime += dt;
                    float radius = Config.BananaBounceRadius;
                    float speed = Config.BananaBounceSpeed;
                    float phase = p.BounceTime * speed / Math.Max(0.1f, radius);
                    float off = (float)Math.Sin(phase) * radius;
                    Vec2 dir = new Vec2((float)Math.Cos(p.BounceAngle), (float)Math.Sin(p.BounceAngle));
                    p.Pos = ResolveStaticCollision(Arena.ClampToBounds(p.BounceOrigin + dir * off, 0.4f), 0.35f);
                }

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
                        if (p.Respawning)
                        {
                            p.Timer -= dt;
                            if (p.Timer <= 0f) RespawnRelocated(p);
                        }
                        break;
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
                            if (!p.Respawning)
                            {
                                if (!p.On && p.Timer <= Config.MeteorWarnTime)
                                {
                                    p.On = true;
                                    MeteorPos = PickMeteorTarget();
                                    MeteorTimer = Config.MeteorWarnTime;
                                    Emit(SimEventKind.Info, "火箭升空！一颗陨石正朝标记位置坠落，快躲开！");
                                }
                                if (p.Timer <= 0f)
                                {
                                    p.On = false;
                                    p.Timer = Config.MeteorRespawn;
                                    p.Respawning = true;
                                    Emit(SimEventKind.Info, "火箭冲上天消失不见了……过一会儿会在别处重新出现");
                                }
                            }
                            else if (p.Timer <= 0f)
                            {
                                RespawnRelocated(p);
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
                    case PropType.Balloon:
                    case PropType.MysteryButton:
                    case PropType.ShockBox:
                    case PropType.FishSnack:
                    case PropType.Catnip:
                    case PropType.InvisibilityCloak:
                    case PropType.BananaPeel:
                    case PropType.ClothStrip:
                    case PropType.BouncyGlue:
                    case PropType.LongKnife:
                    case PropType.Radar:
                    case PropType.Skateboard:
                    case PropType.Trampoline:
                        if (p.Respawning)
                        {
                            p.Timer -= dt;
                            if (p.Timer <= 0f) RespawnRelocated(p);
                        }
                        break;
                    case PropType.GlassBottle:
                        if (p.Toppled)
                        {
                            p.Timer -= dt;
                            if (p.Timer <= 0f) RespawnRelocated(p);
                        }
                        break;
                    case PropType.Portal:
                    case PropType.Cannon:
                    case PropType.GiantFan:
                    case PropType.CatnipBomb:
                    case PropType.YarnBall:
                    case PropType.Ufo:
                        if (!p.Available)
                        {
                            p.Timer -= dt;
                            if (p.Timer <= 0f) { p.Timer = 0f; p.Available = true; }
                        }
                        break;
                    case PropType.BlackHole:
                        if (p.On) TickBlackHole(p, dt);
                        break;
                    case PropType.RainCloud:
                        if (p.On) TickRainCloud(p, dt);
                        else if (!p.Available && !p.Respawning && p.Timer > 0f)
                        {
                            p.Timer -= dt;
                            if (p.Timer <= 0f) { p.Timer = 0f; p.Available = true; }
                        }
                        break;
                    case PropType.Firecracker:
                        if (p.On) TickLitFirecracker(p, dt);
                        else if (p.Respawning)
                        {
                            p.Timer -= dt;
                            if (p.Timer <= 0f) RespawnRelocated(p);
                        }
                        break;
                    case PropType.CardboardBox:
                        if (p.Broken)
                        {
                            p.Timer -= dt;
                            if (p.Timer <= 0f) { p.Broken = false; p.Hp = p.MaxHp; p.Available = true; p.OccupantId = -1; }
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
                if (!c.IsHuman && Prop.IsCarryableType(p.Type) && p.Type != PropType.Bell) continue;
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
            if ((c.ItemMask & (1UL << bit)) == 0)
            {
                c.ItemMask |= 1UL << bit;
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
            np = Arena.ResolveCollision(np, box.Radius, _buildingDownMask);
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
            if (c.Carry == CarryKind.Prop)
            {
                Prop held = GetProp(c.CarryPropId);
                string heldName = held != null ? PropDisplayName(held.Type) : "道具";
                DropCarriedProp(c);
                if (c.IsHuman) Emit(SimEventKind.Item, "放下了" + heldName, c.Id);
                return;
            }
            if (c.SkateRiding)
            {
                EndSkateboard(c, false);
                if (c.IsHuman) Emit(SimEventKind.Item, "从滑板上下来了", c.Id);
                return;
            }

            Prop p = FindInteractableProp(c);
            if (p != null)
            {
                // Bouncy props (permanent): using one makes the prop itself bounce away, cat stays put.
                if (p.Bouncy)
                {
                    BouncePropAway(p, c);
                    return;
                }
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
                            p.Respawning = true;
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
                            p.Respawning = true;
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
                            p.Respawning = true;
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
                            p.Respawning = false;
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
                    case PropType.Balloon:
                    case PropType.InvisibilityCloak:
                    case PropType.BananaPeel:
                    case PropType.ClothStrip:
                    case PropType.BouncyGlue:
                    case PropType.LongKnife:
                    case PropType.Radar:
                    case PropType.Skateboard:
                        PickUpProp(c, p);
                        return;
                    case PropType.MysteryButton:
                        if (p.Available)
                        {
                            p.Available = false;
                            p.Respawning = true;
                            p.Timer = Config.ButtonCooldown;
                            MarkItem(c, PropType.MysteryButton);
                            MarkConsume(c);
                            PressMysteryButton(c, p);
                        }
                        return;
                    case PropType.Firecracker:
                        PickUpProp(c, p);
                        return;
                    case PropType.GlassBottle:
                        if (p.Available && !p.Toppled)
                        {
                            p.Toppled = true;
                            p.Timer = Config.GlassBottleRespawn;
                            MarkItem(c, PropType.GlassBottle);
                            MarkConsume(c);
                            if (c.IsHuman) Emit(SimEventKind.Item, "碰倒了玻璃瓶，哐当！", c.Id);
                            else Emit(SimEventKind.Info, c.Name + " 把玻璃瓶碰倒了，哐当！");
                        }
                        return;
                    case PropType.ShockBox:
                        if (p.Available)
                        {
                            p.Available = false;
                            p.Respawning = true;
                            p.Timer = Config.ShockRespawn;
                            MarkItem(c, PropType.ShockBox);
                            MarkConsume(c);
                            ShockZap(c, p);
                        }
                        return;
                    case PropType.Portal:
                        if (p.Available)
                        {
                            Prop other = FindOtherPortal(p);
                            if (other != null)
                            {
                                p.Available = false; p.Timer = Config.PortalCooldown;
                                other.Available = false; other.Timer = Config.PortalCooldown;
                                TeleportCat(c, other.Pos, 0.15f);
                                MarkItem(c, PropType.Portal);
                                MarkConsume(c);
                                if (c.IsHuman) Emit(SimEventKind.Item, "钻进了传送门，嗖——从另一头出来了！", c.Id);
                                else Emit(SimEventKind.Info, c.Name + " 钻进了传送门！");
                            }
                        }
                        return;
                    case PropType.Trampoline:
                        if (p.Available && c.State == CatState.Normal)
                        {
                            p.Available = false;
                            p.Respawning = true;
                            p.Timer = Config.TrampolineRespawn;
                            StartAirborne(c, Config.TrampolineAirDistance);
                            MarkItem(c, PropType.Trampoline);
                            MarkConsume(c);
                            if (c.IsHuman) Emit(SimEventKind.Item, "蹦——！飞起来了！（空中虚化，视野变大）", c.Id);
                        }
                        return;
                    case PropType.Cannon:
                        if (p.Available)
                        {
                            p.Available = false; p.Timer = Config.CannonCooldown;
                            Vec2 fdirC = new Vec2((float)Math.Cos(c.Facing), (float)Math.Sin(c.Facing));
                            Vec2 destC = ResolveStaticCollision(Arena.ClampToBounds(p.Pos + fdirC * Config.CannonDistance, 0.5f), Config.CatRadius);
                            TeleportCat(c, destC, Config.CannonStartle);
                            MarkItem(c, PropType.Cannon);
                            MarkConsume(c);
                            if (c.IsHuman) Emit(SimEventKind.Item, "轰——！人间大炮发射！", c.Id);
                            else Emit(SimEventKind.Info, c.Name + " 被大炮轰飞了！");
                        }
                        return;
                    case PropType.BlackHole:
                        if (p.Available && !p.On && !p.Broken)
                        {
                            p.Available = false;
                            p.On = true;
                            p.Respawning = false;
                            p.Timer = Config.BlackHoleSuctionDuration;
                            MarkItem(c, PropType.BlackHole);
                            MarkConsume(c);
                            if (c.IsHuman) Emit(SimEventKind.Item, "启动了黑洞！全图的基米都在被往这里吸——吸完它就会消失！", c.Id);
                            else Emit(SimEventKind.Info, c.Name + " 启动了黑洞，全图的基米都被吸过来了！");
                        }
                        return;
                    case PropType.RainCloud:
                        if (p.Available && !p.On)
                        {
                            p.Available = false; p.On = true; p.Timer = Config.RainCloudDuration;
                            MarkItem(c, PropType.RainCloud);
                            MarkConsume(c);
                            if (c.IsHuman) Emit(SimEventKind.Item, "召唤了一片雷雨云！快离开雨区，最后会落雷！", c.Id);
                        }
                        return;
                    case PropType.GiantFan:
                        if (p.Available)
                        {
                            p.Available = false; p.Timer = Config.GiantFanCooldown;
                            Vec2 fdirF = new Vec2((float)Math.Cos(c.Facing), (float)Math.Sin(c.Facing));
                            float fr2 = Config.GiantFanRange * Config.GiantFanRange;
                            int blown = 0;
                            for (int i = 0; i < Cats.Count; i++)
                            {
                                Cat t = Cats[i];
                                if (t == c || t.Dead || t.IsUntargetable || t.State != CatState.Normal) continue;
                                Vec2 to = t.Pos - p.Pos;
                                float d2 = to.SqrLength;
                                if (d2 > fr2 || d2 < 0.0025f) continue;
                                float d = (float)Math.Sqrt(d2);
                                if ((to.X * fdirF.X + to.Y * fdirF.Y) / d < Config.GiantFanHalfAngleCos) continue;
                                ApplyStartle(t, t.Pos - fdirF * 1.5f, Config.GiantFanStartle, Config.GiantFanPush);
                                blown++;
                            }
                            MarkItem(c, PropType.GiantFan);
                            MarkConsume(c);
                            if (c.IsHuman) Emit(SimEventKind.Item, blown > 0 ? "打开了大风扇！呼呼呼——" + blown + " 只基米被吹飞！" : "打开了大风扇，呼呼呼——可惜前面没有基米", c.Id);
                        }
                        return;
                    case PropType.CatnipBomb:
                        if (p.Available)
                        {
                            p.Available = false; p.Timer = Config.CatnipBombRespawn;
                            float nr2 = Config.CatnipBombRadius * Config.CatnipBombRadius;
                            int n = 0;
                            for (int i = 0; i < Cats.Count; i++)
                            {
                                Cat t = Cats[i];
                                if (t.Dead) continue;
                                if (Vec2.SqrDistance(t.Pos, p.Pos) > nr2) continue;
                                t.CatnipTimer = Math.Max(t.CatnipTimer, Config.CatnipBombDuration);
                                t.Hp = Math.Min(t.MaxHp, t.Hp + 1);
                                n++;
                            }
                            MarkItem(c, PropType.CatnipBomb);
                            MarkConsume(c);
                            Emit(SimEventKind.Info, "猫薄荷炸弹砰地炸开！粉色的雾里 " + n + " 只基米全嗨了！");
                            if (c.IsHuman) Emit(SimEventKind.Item, "引爆了猫薄荷炸弹！", c.Id);
                        }
                        return;
                    case PropType.YarnBall:
                        if (p.Available)
                        {
                            p.Available = false; p.Timer = Config.YarnBallCooldown;
                            Vec2 fdirY = new Vec2((float)Math.Cos(c.Facing), (float)Math.Sin(c.Facing));
                            Cat hit = null;
                            float bestS = Config.YarnBallRange;
                            for (int i = 0; i < Cats.Count; i++)
                            {
                                Cat t = Cats[i];
                                if (t == c || t.Dead || t.IsUntargetable) continue;
                                Vec2 to = t.Pos - p.Pos;
                                float proj = to.X * fdirY.X + to.Y * fdirY.Y;
                                if (proj < -0.2f || proj > Config.YarnBallRange) continue;
                                float perp = Math.Abs(to.X * fdirY.Y - to.Y * fdirY.X);
                                if (perp > Config.YarnBallHalfWidth + Config.CatRadius) continue;
                                if (proj < bestS) { bestS = proj; hit = t; }
                            }
                            MarkItem(c, PropType.YarnBall);
                            MarkConsume(c);
                            if (hit != null)
                            {
                                DamageCat(hit, Config.YarnBallDamage, c.Id, false, false, Config.YarnBallKnockback);
                                Emit(SimEventKind.Info, "巨型毛线球滚滚向前，撞飞了 " + hit.Name + "！");
                            }
                            else if (c.IsHuman) Emit(SimEventKind.Item, "推了巨型毛线球，可惜滚偏了…", c.Id);
                        }
                        return;
                    case PropType.Ufo:
                        if (p.Available)
                        {
                            p.Available = false; p.Timer = Config.UfoCooldown;
                            Cat prey = null;
                            float bestD = Config.UfoRange;
                            for (int i = 0; i < Cats.Count; i++)
                            {
                                Cat t = Cats[i];
                                if (t == c || t.Dead || t.IsUntargetable) continue;
                                float d = Vec2.Distance(t.Pos, p.Pos);
                                if (d < bestD) { bestD = d; prey = t; }
                            }
                            MarkItem(c, PropType.Ufo);
                            MarkConsume(c);
                            if (prey != null)
                            {
                                Vec2 destU = PickFarTeleport(prey.Pos);
                                TeleportCat(prey, destU, Config.UfoStartle);
                                Emit(SimEventKind.Info, "飞碟射下一道光，把 " + prey.Name + " 吸走丢到了地图" + (destU.X >= 0f ? "东" : "西") + "边！");
                                if (c.IsHuman) Emit(SimEventKind.Item, "呼叫了飞碟，吸走了 " + prey.Name + "！", c.Id);
                            }
                            else if (c.IsHuman) Emit(SimEventKind.Item, "飞碟盘旋了一圈，附近没有别的基米可以吸…", c.Id);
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
                if (cr.Kind != CritterKind.GiantRat)
                {
                    cr.Lifetime -= dt;
                    if (cr.Lifetime <= 0f)
                    {
                        cr.Active = false;
                        if (cr.Kind == CritterKind.WalkingFish && cr.CarryCatId >= 0)
                        {
                            Cat carried = GetCat(cr.CarryCatId);
                            if (carried != null && carried.State == CatState.Reflex && carried.Reflex == ReflexType.FishCarry)
                            {
                                carried.State = CatState.Normal;
                                carried.Reflex = ReflexType.None;
                                carried.ReflexTimer = 0f;
                                carried.ReflexCritterId = -1;
                            }
                            cr.CarryCatId = -1;
                        }
                        continue;
                    }
                }
                if (cr.Kind == CritterKind.GiantRat)
                {
                    UpdateGiantRat(cr, dt);
                    continue;
                }
                if (cr.Kind == CritterKind.WalkingFish)
                {
                    UpdateWalkingFish(cr, dt);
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
                if (Arena.IsBlocked(np, 0.3f, _buildingDownMask) || IsNearSolidProp(np, 0.3f))
                {
                    np = cr.Pos;
                    cr.Vel = cr.Vel * -0.8f;
                    cr.WanderTimer = 0f;
                }
                cr.Pos = np;
                if (cr.Vel.SqrLength > 0.01f) cr.Facing = (float)Math.Atan2(cr.Vel.Y, cr.Vel.X);
            }
        }

        private void UpdateWalkingFish(Critter cr, float dt)
        {
            if (cr.CarryCatId >= 0)
            {
                Cat carried = GetCat(cr.CarryCatId);
                if (carried == null || carried.Dead || carried.State != CatState.Reflex || carried.Reflex != ReflexType.FishCarry)
                {
                    cr.CarryCatId = -1;
                }
                else
                {
                    cr.CarryTimer -= dt;
                    MoveFishAlongPath(cr, dt, Config.FishFeastSpeed * 1.15f);
                    Vec2 fdir = new Vec2((float)Math.Cos(cr.Facing), (float)Math.Sin(cr.Facing));
                    carried.Pos = ResolveStaticCollision(cr.Pos + fdir * 0.25f, Config.CatRadius);
                    carried.Facing = cr.Facing;
                    carried.ReflexTimer = Math.Max(carried.ReflexTimer, 0.05f);
                    if (cr.CarryTimer <= 0f)
                    {
                        Vec2 dest = ResolveStaticCollision(Arena.ClampToBounds(carried.Pos + fdir * Config.FishFeastThrowDistance, 0.5f), Config.CatRadius);
                        carried.Pos = dest;
                        carried.Vel += fdir * Config.FishFeastThrowSpeed;
                        carried.State = CatState.Normal;
                        carried.Reflex = ReflexType.None;
                        carried.ReflexTimer = 0f;
                        carried.ReflexCritterId = -1;
                        carried.StateTimer = 0f;
                        carried.InvulnTimer = Math.Max(carried.InvulnTimer, 0.35f);
                        ApplyStartle(carried, cr.Pos, 0.4f, 0f);
                        Emit(SimEventKind.Info, "一条鱼把 " + carried.Name + " 扛了一段路，然后嗖地向前扔飞！");
                        cr.CarryCatId = -1;
                    }
                    return;
                }
            }
            MoveFishAlongPath(cr, dt, Config.FishFeastSpeed);
            if (!cr.Active || cr.CarryCatId >= 0) return;
            Cat prey = null;
            float best = 1.15f;
            for (int i = 0; i < Cats.Count; i++)
            {
                Cat c = Cats[i];
                if (c.Dead || c.IsHidden || c.State == CatState.InBox || c.State == CatState.PlayDead || c.State == CatState.Perch || c.State == CatState.Reflex || c.State == CatState.Airborne) continue;
                float d = Vec2.Distance(c.Pos, cr.Pos);
                if (d < best) { best = d; prey = c; }
            }
            if (prey != null)
            {
                cr.CarryCatId = prey.Id;
                cr.CarryTimer = Config.FishFeastCarryTime;
                prey.State = CatState.Reflex;
                prey.Reflex = ReflexType.FishCarry;
                prey.ReflexTimer = Config.FishFeastCarryTime;
                prey.ReflexCritterId = cr.Id;
                prey.StateTimer = 0f;
                prey.UnderVehicleId = -1;
                prey.UnderBoxId = -1;
                prey.BoxLatchTimer = 0.2f;
                prey.Vel = Vec2.Zero;
                prey.SlideVel = Vec2.Zero;
                prey.InvulnTimer = Math.Max(prey.InvulnTimer, 0.35f);
                CancelActionLock(prey);
                Emit(SimEventKind.Info, "一条会走路的鱼把 " + prey.Name + " 扛走了！");
            }
        }

        private void MoveFishAlongPath(Critter cr, float dt, float speed)
        {
            if (cr.Path == null || cr.PathIndex >= cr.Path.Length)
            {
                Vec2 np = cr.Pos + new Vec2(0f, speed * dt);
                cr.Pos = ResolveStaticCollision(Arena.ClampToBounds(np, 0.4f), 0.35f);
                cr.Facing = (float)Math.PI * 0.5f;
                return;
            }
            Vec2 to = cr.Path[cr.PathIndex] - cr.Pos;
            float d = to.Length;
            if (d < 0.7f) { cr.PathIndex++; return; }
            Vec2 dir = to / d;
            float step = Math.Min(d, speed * dt);
            Vec2 np2 = ResolveStaticCollision(cr.Pos + dir * step, 0.35f);
            if (Vec2.Distance(np2, cr.Pos) < step * 0.15f)
            {
                Vec2 side = new Vec2(-dir.Y, dir.X);
                Vec2 np3 = ResolveStaticCollision(cr.Pos + (dir * 0.4f + side * 0.92f) * step, 0.35f);
                if (Vec2.Distance(np3, cr.Pos) > Vec2.Distance(np2, cr.Pos)) np2 = np3;
                else
                {
                    Vec2 np4 = ResolveStaticCollision(cr.Pos + (dir * 0.4f - side * 0.92f) * step, 0.35f);
                    if (Vec2.Distance(np4, cr.Pos) > Vec2.Distance(np2, cr.Pos)) np2 = np4;
                }
            }
            cr.Pos = np2;
            cr.Facing = (float)Math.Atan2(dir.Y, dir.X);
        }

        private void TriggerFishFeast()
        {
            TriggerFishFeast(float.NaN);
        }

        private void TriggerFishFeast(float forcedX)
        {
            // Start at a wide gap between the south waterfront warehouses so the wave can march ashore.
            float[] gaps = { -19.5f, -9.1f, 1.35f, 11.6f, 22.35f };
            float x0 = float.IsNaN(forcedX) ? gaps[Rng.Range(0, gaps.Length)] : forcedX;
            Vec2 p1 = ResolveStaticCollision(Arena.ClampToBounds(new Vec2(x0 + Rng.Range(-0.8f, 0.8f), -16.0f), 1.0f), 0.4f);
            Vec2 p2 = ResolveStaticCollision(Arena.ClampToBounds(new Vec2(x0 * 0.35f + Rng.Range(-5f, 5f), Rng.Range(-7f, -2f)), 1.0f), 0.4f);
            Vec2 p3 = ResolveStaticCollision(Arena.ClampToBounds(new Vec2(Rng.Range(-14f, 14f), 9.5f), 1.0f), 0.4f);
            int n = Math.Max(1, Config.FishFeastCount);
            for (int i = 0; i < n; i++)
            {
                float off = (i - (n - 1) * 0.5f) * 0.26f;
                Vec2 spawn = ResolveStaticCollision(Arena.ClampToBounds(new Vec2(x0 + off, -24.6f + (i % 3) * 0.3f), 0.5f), 0.35f);
                var path = new Vec2[4];
                path[0] = spawn;
                path[1] = new Vec2(p1.X + off * 0.8f, p1.Y + (i % 4) * 0.45f);
                path[2] = new Vec2(p2.X + off * 0.7f, p2.Y + (i % 3 - 1) * 0.6f);
                path[3] = new Vec2(p3.X + off * 0.6f, p3.Y);
                Critters.Add(new Critter
                {
                    Id = _nextCritterId++,
                    Kind = CritterKind.WalkingFish,
                    Pos = spawn,
                    Facing = (float)Math.PI * 0.5f,
                    Lifetime = Config.FishFeastLifetime,
                    Path = path,
                    PathIndex = 1,
                    Active = true
                });
            }
            Emit(SimEventKind.Info, "海洋盛宴开始了！！成群的鱼排着队从码头走上岸，被它们扛走的基米会被扔飞！");
        }

        public void DebugTriggerFishFeast()
        {
            TriggerFishFeast();
        }

        public void DebugTriggerFishFeast(float x0)
        {
            TriggerFishFeast(Math.Max(-24f, Math.Min(24f, x0)));
        }

        private void UpdateGiantRat(Critter cr, float dt)
        {
            if (cr.AttackTimer > 0f) cr.AttackTimer -= dt;
            Cat target = null;
            float best = float.MaxValue;
            Cat fallback = null;
            float bestFallback = float.MaxValue;
            for (int k = 0; k < Cats.Count; k++)
            {
                Cat c = Cats[k];
                if (c.Dead || c.IsHidden || c.State == CatState.InBox || c.State == CatState.PlayDead ||
                    c.State == CatState.Perch || c.State == CatState.Airborne) continue;
                float d = Vec2.Distance(c.Pos, cr.Pos);
                if (d < bestFallback) { bestFallback = d; fallback = c; }
                if (c.Id == cr.LastBittenId) continue;
                if (d < best) { best = d; target = c; }
            }
            if (target == null) target = fallback;
            if (target != null)
            {
                Vec2 to = target.Pos - cr.Pos;
                float d = to.Length;
                if (d > 0.05f)
                {
                    Vec2 dir = to / d;
                    float step = Math.Min(d, Config.GiantRatSpeed * dt);
                    Vec2 np = ResolveStaticCollision(cr.Pos + dir * step, 0.55f);
                    if (Vec2.Distance(np, cr.Pos) < step * 0.2f)
                    {
                        Vec2 side = new Vec2(-dir.Y, dir.X);
                        Vec2 detour = dir * 0.35f + side * 0.94f;
                        Vec2 np2 = ResolveStaticCollision(cr.Pos + detour * step, 0.55f);
                        if (Vec2.Distance(np2, cr.Pos) > Vec2.Distance(np, cr.Pos)) np = np2;
                        else
                        {
                            detour = dir * 0.35f - side * 0.94f;
                            Vec2 np3 = ResolveStaticCollision(cr.Pos + detour * step, 0.55f);
                            if (Vec2.Distance(np3, cr.Pos) > Vec2.Distance(np, cr.Pos)) np = np3;
                        }
                    }
                    cr.Pos = np;
                    cr.Facing = (float)Math.Atan2(dir.Y, dir.X);
                }
                float biteD = Vec2.Distance(target.Pos, cr.Pos);
                if (biteD <= Config.GiantRatRadius + Config.CatRadius + 0.25f && cr.AttackTimer <= 0f && target.InvulnTimer <= 0f && !target.Dead)
                {
                    cr.AttackTimer = 1.1f;
                    cr.LastBittenId = target.Id; // immediately switch aggro to another cat next tick
                    target.Hp = Math.Max(0f, target.Hp - 1f);
                    target.HitFlashTimer = 0.2f;
                    target.InvulnTimer = 0.9f;
                    Vec2 away = target.Pos - cr.Pos;
                    if (away.SqrLength < 1e-4f) away = new Vec2(1f, 0f);
                    target.Vel += away.Normalized * 2.4f;
                    Emit(SimEventKind.Info, "超级大老鼠咔嚓咬了 " + target.Name + " 一口！-1 血（立刻转向别的基米）");
                    if (target.Hp <= 0f) KillCat(target, -1, false);
                }
            }
            else
            {
                cr.WanderTimer -= dt;
                if (cr.WanderTimer <= 0f)
                {
                    cr.WanderTimer = 0.8f + Rng.NextFloat() * 0.8f;
                    float ang = Rng.Angle();
                    cr.Vel = new Vec2((float)Math.Cos(ang), (float)Math.Sin(ang)) * 1.4f;
                }
                cr.Pos = ResolveStaticCollision(cr.Pos + cr.Vel * dt, 0.55f);
                if (cr.Vel.SqrLength > 0.01f) cr.Facing = (float)Math.Atan2(cr.Vel.Y, cr.Vel.X);
            }
        }

        // ------------------------------------------------------------------ large-scale map events

        private void UpdateMapEvents(float dt)
        {
            if (MapEvent == MapEventKind.Train) UpdateTrain(dt);
            else if (MapEvent == MapEventKind.Tornado) UpdateTornado(dt);

            if (Config.MapEventMode < 0 || Result.Ended) return;
            float dur = Config.MatchDuration > 1f ? Config.MatchDuration : 600f;
            float p = Time / dur;
            if (Config.MapEventMode >= 1)
            {
                while (_dangerEventIdx < DangerEventAt.Length && p >= DangerEventAt[_dangerEventIdx])
                {
                    if (!TryTriggerScheduled(DangerEventKind[_dangerEventIdx])) break;
                    _dangerEventIdx++;
                }
            }
            else
            {
                while (_defaultEventIdx < DefaultEventAt.Length && p >= DefaultEventAt[_defaultEventIdx])
                {
                    int kind = DefaultEventKind[_defaultEventIdx];
                    if (kind == 5)
                    {
                        int pick = Rng.Range(0, 3);
                        kind = pick == 0 ? 0 : (pick == 1 ? 3 : 4);
                    }
                    if (!TryTriggerScheduled(kind)) break;
                    _defaultEventIdx++;
                }
            }
        }

        private bool TryTriggerScheduled(int kind)
        {
            switch (kind)
            {
                case 0:
                    TriggerGiantRat();
                    return true;
                case 3:
                    TriggerMeteorShower();
                    return true;
                case 4:
                    TriggerFishFeast();
                    return true;
                case 1:
                    if (MapEvent != MapEventKind.None) return false;
                    StartTrain(Rng.Chance(0.5f) ? 0 : 1);
                    return true;
                case 2:
                    if (MapEvent != MapEventKind.None) return false;
                    StartTornado(Arena.RandomWalkable(ref Rng, 3.0f));
                    return true;
            }
            return true;
        }

        private void TriggerGiantRat()
        {
            for (int i = 0; i < Critters.Count; i++) if (Critters[i].Active && Critters[i].Kind == CritterKind.GiantRat) return;
            Cat anchor = null;
            if (Cats.Count > 0)
            {
                for (int k = 0; k < 8; k++)
                {
                    Cat cand = Cats[Rng.Range(0, Cats.Count)];
                    if (!cand.Dead) { anchor = cand; break; }
                }
            }
            Vec2 pos;
            if (anchor != null)
            {
                float ang = Rng.Angle();
                float r = Rng.Range(8f, 11f);
                pos = anchor.Pos + new Vec2((float)Math.Cos(ang), (float)Math.Sin(ang)) * r;
            }
            else pos = Arena.RandomWalkable(ref Rng, 1.0f);
            DebugSpawnGiantRat(pos);
        }

        /// <summary>Debug / event hook: spawn a giant rat (chases cats, nibbles for 1 damage).</summary>
        public Critter DebugSpawnGiantRat(Vec2 pos)
        {
            pos = ResolveStaticCollision(Arena.ClampToBounds(pos, 0.8f), 0.55f);
            var cr = new Critter
            {
                Id = _nextCritterId++,
                Kind = CritterKind.GiantRat,
                Pos = pos,
                Facing = Rng.Angle(),
                Lifetime = float.MaxValue,
                Hp = Config.GiantRatMaxHp,
                MaxHp = Config.GiantRatMaxHp,
                WanderTimer = 0f,
                Active = true
            };
            Critters.Add(cr);
            Emit(SimEventKind.Info, "吱——！！一只比猫还大的超级老鼠冲进了小镇，开始追着基米啃！");
            return cr;
        }

        private bool RowDestroyed(bool north)
        {
            int a = north ? 17 : 25;
            for (int i = a; i < a + 8; i++) if ((_buildingDownMask & (1UL << i)) == 0) return false;
            return true;
        }

        public void DebugTriggerTrain(int route = 0)
        {
            StartTrain(((route % 2) + 2) % 2);
        }

        public void DebugTriggerTornado(Vec2 pos)
        {
            StartTornado(pos);
        }

        private void StartTrain(int route)
        {
            bool north = route == 0;
            if (north && RowDestroyed(true)) { route = 1; north = false; }
            else if (!north && RowDestroyed(false)) { route = 0; north = true; }
            _trainRoute = route;
            float y = north ? 8.5f : -8.5f;
            float sx = north ? -52f : 52f;
            float ex = north ? 52f : -52f;
            _trainStart = new Vec2(sx, y);
            _trainDir = new Vec2(north ? 1f : -1f, 0f);
            _trainDist = 0f;
            _trainTotal = Math.Abs(ex - sx);
            _trainHouseMsg = false;
            _trainCarsWrecked = false;
            MapEvent = MapEventKind.Train;
            MapEventWarn = Config.TrainWarnTime;
            MapEventTimer = Config.TrainWarnTime + _trainTotal / Math.Max(1f, Config.TrainSpeed);
            MapEventPos = _trainStart;
            MapEventTarget = new Vec2(ex, y);
            Emit(SimEventKind.Info, north
                ? "呜——！！远处传来火车轰鸣声！列车即将横穿镇中心北侧住宅街（东西向铁轨），快离开轨道！"
                : "呜——！！远处传来火车轰鸣声！列车即将横穿镇中心南侧住宅街（东西向铁轨），快离开轨道！");
        }

        private void UpdateTrain(float dt)
        {
            if (MapEventWarn > 0f)
            {
                MapEventWarn -= dt;
                if (MapEventWarn < 0f) MapEventWarn = 0f;
                MapEventTimer -= dt;
                if (MapEventTimer < 0f) MapEventTimer = 0f;
                return;
            }
            MapEventTimer -= dt;
            _trainDist += Config.TrainSpeed * dt;
            if (_trainDist >= _trainTotal)
            {
                MapEventPos = MapEventTarget;
                MapEvent = MapEventKind.None;
                MapEventWarn = 0f;
                MapEventTimer = 0f;
                Emit(SimEventKind.Info, "列车呼啸着冲出小镇，留下一地废墟…");
                return;
            }
            MapEventPos = _trainStart + _trainDir * _trainDist;
            if (!_trainCarsWrecked)
            {
                _trainCarsWrecked = true;
                WreckCarsFromTrain();
            }

            int a = _trainRoute == 0 ? 17 : 25;
            float headX = MapEventPos.X + _trainDir.X * Config.TrainLength * 0.3f;
            for (int i = a; i < a + 8; i++)
            {
                ulong bit = 1UL << i;
                if ((_buildingDownMask & bit) != 0) continue;
                float bx = Arena.Buildings[i].X;
                bool passed = _trainDir.X > 0f ? headX >= bx - 1.2f : headX <= bx + 1.2f;
                if (passed)
                {
                    _buildingDownMask |= bit;
                    if (!_trainHouseMsg)
                    {
                        _trainHouseMsg = true;
                        Emit(SimEventKind.Info, "轰隆——！！列车直接把房子撞塌成了一片废墟！");
                    }
                }
            }

            Vec2 perp = new Vec2(-_trainDir.Y, _trainDir.X);
            float halfLen = Config.TrainLength * 0.5f + 0.3f;
            float halfW = Config.TrainHalfWidth + Config.CatRadius;
            for (int i = 0; i < Cats.Count; i++)
            {
                Cat c = Cats[i];
                if (c.Dead || c.IsHidden || c.State == CatState.InBox || c.State == CatState.PlayDead || c.State == CatState.Perch || c.State == CatState.Airborne) continue;
                if (c.InvulnTimer > 0f) continue;
                Vec2 rel = c.Pos - MapEventPos;
                float along = Vec2.Dot(rel, _trainDir);
                float lateral = Vec2.Dot(rel, perp);
                if (Math.Abs(along) > halfLen || Math.Abs(lateral) > halfW) continue;
                if (Math.Abs(lateral) < 0.05f) lateral = 0.05f;
                Vec2 pushDir = (perp * Math.Sign(lateral) + _trainDir * 0.55f).Normalized;
                DamageCat(c, Config.TrainDamage, -1, true, true, 0f);
                if (c.Dead) continue;
                c.InvulnTimer = 0.9f;
                c.HideCooldown = Config.HideCooldown;
                c.UnderVehicleId = -1;
                c.UnderBoxId = -1;
                c.BoxLatchTimer = 0.2f;
                c.Vel += pushDir * 11f;
                c.Pos = ResolveStaticCollision(c.Pos + pushDir * 1.1f, Config.CatRadius);
                StartStress(c, null);
                c.StressDir = pushDir;
                BuildStressPath(c, pushDir);
                c.StressDashTimer = Config.StressLock + Config.StressDashDuration * 0.6f;
                if (c.IsHuman) Emit(SimEventKind.Reflex, "被呼啸的列车撞飞了！-" + ((int)Math.Round(Config.TrainDamage)) + " 血", c.Id);
            }
        }

        private void WreckCarsFromTrain()
        {
            int want = Math.Min(Config.TrainWreckCars, Vehicles.Count);
            int done = 0;
            int attempts = 0;
            while (done < want && attempts < 100)
            {
                attempts++;
                Vehicle v = Vehicles[Rng.Range(0, Vehicles.Count)];
                if (v.Wrecked) continue;
                bool occupied = false;
                for (int i = 0; i < Cats.Count; i++) if (Cats[i].UnderVehicleId == v.Id) { occupied = true; break; }
                if (occupied) continue;
                float dist = Rng.Range(0f, Arena.LoopLength);
                Vec2 dir;
                Vec2 road = Arena.LoopPoint(dist, out dir);
                Vec2 side = new Vec2(-dir.Y, dir.X);
                Vec2 pos = road + side * Rng.Range(-0.55f, 0.55f);
                bool clash = false;
                for (int i = 0; i < Vehicles.Count; i++)
                {
                    Vehicle o = Vehicles[i];
                    if (o == v || !o.Wrecked) continue;
                    if (Vec2.SqrDistance(o.Pos, pos) < 9f) { clash = true; break; }
                }
                if (clash) continue;
                v.Wrecked = true;
                v.Parked = true;
                v.Launched = false;
                v.Speed = 0f;
                v.Pos = pos;
                float turn = Rng.Range(-1.1f, 1.1f);
                float ca = (float)Math.Cos(turn), sa = (float)Math.Sin(turn);
                v.Dir = new Vec2(dir.X * ca - dir.Y * sa, dir.X * sa + dir.Y * ca);
                done++;
            }
            if (done > 0) Emit(SimEventKind.Info, "列车掀翻了 " + done + " 辆汽车，横七竖八堵在了路面上！");
        }

        private void StartTornado(Vec2 pos)
        {
            MapEvent = MapEventKind.Tornado;
            MapEventWarn = Config.TornadoWarn;
            MapEventTimer = Config.TornadoDuration;
            MapEventPos = ResolveStaticCollision(Arena.ClampToBounds(pos, 0.6f), 0.6f);
            MapEventTarget = MapEventPos;
            _tornadoMsgTimer = 0f;
            Emit(SimEventKind.Info, "呼——龙卷风来了！！它会追着基米吸，被卷进去会被甩飞！");
        }

        private void UpdateTornado(float dt)
        {
            if (MapEventWarn > 0f)
            {
                MapEventWarn -= dt;
                if (MapEventWarn < 0f) MapEventWarn = 0f;
                return;
            }
            MapEventTimer -= dt;
            if (_tornadoMsgTimer > 0f) _tornadoMsgTimer -= dt;

            Cat prey = null;
            float best = float.MaxValue;
            for (int i = 0; i < Cats.Count; i++)
            {
                Cat c = Cats[i];
                if (c.Dead || c.IsHidden || c.State == CatState.InBox || c.State == CatState.PlayDead || c.State == CatState.Perch || c.State == CatState.Airborne) continue;
                float d = Vec2.Distance(c.Pos, MapEventPos);
                if (d < best) { best = d; prey = c; }
            }
            if (prey != null && best > 2.5f)
            {
                Vec2 to = prey.Pos - MapEventPos;
                MapEventPos = ResolveStaticCollision(MapEventPos + to / best * (Config.TornadoSpeed * dt), 0.6f);
            }

            float r2 = Config.TornadoRadius * Config.TornadoRadius;
            for (int i = 0; i < Cats.Count; i++)
            {
                Cat c = Cats[i];
                if (c.Dead || c.IsHidden || c.State == CatState.InBox || c.State == CatState.PlayDead || c.State == CatState.Perch || c.State == CatState.Airborne) continue;
                Vec2 to = MapEventPos - c.Pos;
                float d2 = to.SqrLength;
                if (d2 > r2) continue;
                float d = (float)Math.Sqrt(d2);
                if (d > 0.15f)
                {
                    Vec2 dir = to / d;
                    Vec2 tang = new Vec2(-dir.Y, dir.X);
                    c.Pos = ResolveStaticCollision(c.Pos + (dir * 3.6f + tang * 2.2f) * dt, Config.CatRadius);
                    c.Facing = (float)Math.Atan2(dir.Y, dir.X);
                    if (c.State == CatState.Grooming || c.State == CatState.Using) CancelActionLock(c);
                }
                if (d < 1.8f && c.InvulnTimer <= 0f)
                {
                    DamageCat(c, 1f, -1, false, false, 0f);
                    if (!c.Dead)
                    {
                        float ang = Rng.Angle();
                        Vec2 fling = new Vec2((float)Math.Cos(ang), (float)Math.Sin(ang));
                        c.Vel += fling * 9f;
                        if (_tornadoMsgTimer <= 0f)
                        {
                            _tornadoMsgTimer = 0.8f;
                            Emit(SimEventKind.Info, "龙卷风把 " + c.Name + " 卷起来甩飞了！");
                        }
                    }
                }
            }
            if (MapEventTimer <= 0f)
            {
                MapEvent = MapEventKind.None;
                MapEventWarn = 0f;
                MapEventTimer = 0f;
                MapEventTarget = MapEventPos;
                Emit(SimEventKind.Info, "龙卷风渐渐消散了…");
            }
        }

        private void TriggerMeteorShower()
        {
            int n = Math.Max(1, Config.MeteorShowerCount);
            _meteorShowerLeft = n - 1;
            MeteorPos = PickMeteorTarget();
            MeteorTimer = Config.MeteorShowerWarn;
            MeteorFxTimer = 0f;
            Emit(SimEventKind.Info, "天降陨石雨！！连续 " + n + " 颗陨石正在坠落，注意地上的红圈！");
        }

        public void DebugTriggerMeteorShower()
        {
            TriggerMeteorShower();
        }

        // ------------------------------------------------------------------ rules

        private void UpdateRuleTimer(float dt)
        {
            if (ActiveRule != RuleType.None)
            {
                if (ActiveRule == RuleType.RhythmCat) UpdateRhythmMisses();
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
                if (_nextRuleTimer <= 0f)
                {
                    if (Config.RuleViolationPenalty == 0) _nextRuleTimer = _ruleInterval;
                    else StartRule(PickNextRule());
                }
            }
        }

        private RuleType PickNextRule()
        {
            var all = new List<RuleType>(13);
            var diffCat = new List<RuleType>(13);
            for (int r = 1; r <= 13; r++)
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
                case RuleType.RhythmCat:
                    RuleDuration = Config.RhythmNotes * Config.RhythmBeatInterval + 0.35f;
                    for (int i = 0; i < Cats.Count; i++)
                    {
                        Cats[i].RhythmHits = 0;
                        Cats[i].RhythmMisses = 0;
                        Cats[i].RhythmBeatIndex = 0;
                    }
                    break;
                case RuleType.BouncyProps:
                {
                    RuleDuration = Config.BouncyRuleDuration;
                    var pool = new List<Prop>();
                    for (int i = 0; i < Props.Count; i++)
                    {
                        Prop p = Props[i];
                        if (!p.Available || p.Bouncy) continue;
                        if (!Prop.IsInteractiveType(p.Type)) continue;
                        if (Prop.IsCarryableType(p.Type)) continue;
                        if (p.Type == PropType.Bell || p.Type == PropType.Portal) continue;
                        pool.Add(p);
                    }
                    int want = Math.Min(Config.BouncyPropCount, pool.Count);
                    for (int i = 0; i < want; i++)
                    {
                        int idx = Rng.Range(0, pool.Count);
                        pool[idx].Bouncy = true;
                        pool.RemoveAt(idx);
                    }
                    break;
                }
                case RuleType.IceRink:
                    RuleDuration = Config.IceDuration;
                    RuleZoneRadius = Config.IceRadius;
                    RuleZoneCenter = PickIceCenter();
                    break;
            }

            RuleTimeLeft = RuleDuration;
            Emit(SimEventKind.RuleStart, announcement, -1, -1, rule);
        }

        private Vec2 PickIceCenter()
        {
            Vec2[] spots =
            {
                new Vec2(0f, 0f), new Vec2(38.5f, -1.0f),
                new Vec2(13.0f, 17.2f), new Vec2(-38.5f, 12.0f)
            };
            Vec2 s = spots[Rng.Range(0, spots.Length)];
            return ResolveStaticCollision(Arena.ClampToBounds(s, Config.IceRadius * 0.35f), 0.5f);
        }

        /// <summary>Event creatures (giant rat / walking fish) are permanent and have HP; cats can beat them down.</summary>
        private void UpdateRhythmMisses()
        {
            if (ActiveRule != RuleType.RhythmCat || RuleDuration <= 0f) return;
            int n = Config.RhythmNotes;
            float elapsed = RuleDuration - RuleTimeLeft;
            for (int i = 0; i < Cats.Count; i++)
            {
                Cat c = Cats[i];
                if (!c.IsHuman || c.Dead) continue;
                while (c.RhythmBeatIndex < n)
                {
                    float beatT = 0.5f * Config.RhythmBeatInterval + c.RhythmBeatIndex * Config.RhythmBeatInterval;
                    if (elapsed <= beatT + Config.RhythmHitWindow) break;
                    c.RhythmMisses++;
                    c.RhythmBeatIndex++;
                }
            }
        }

        private void HandleRhythmTap(Cat c)
        {
            if (c == null || c.Dead || ActiveRule != RuleType.RhythmCat) return;
            int n = Config.RhythmNotes;
            if (c.RhythmBeatIndex >= n) return;
            float elapsed = RuleDuration - RuleTimeLeft;
            float beatT = 0.5f * Config.RhythmBeatInterval + c.RhythmBeatIndex * Config.RhythmBeatInterval;
            if (Math.Abs(elapsed - beatT) <= Config.RhythmHitWindow)
            {
                c.RhythmHits++;
                c.RhythmBeatIndex++;
                if (c.IsHuman) Emit(SimEventKind.Item, "音游命中！ " + c.RhythmHits + "/" + n, c.Id);
            }
            else
            {
                c.RhythmMisses++;
                c.RhythmBeatIndex++;
                if (c.IsHuman) Emit(SimEventKind.Item, "音游失误…（拍子没踩准）", c.Id);
            }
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
            if (ActiveRule == RuleType.RhythmCat)
            {
                int n = Math.Max(1, Config.RhythmNotes);
                for (int i = 0; i < Cats.Count; i++)
                {
                    Cat c = Cats[i];
                    if (!c.IsHuman || c.Dead) continue;
                    while (c.RhythmBeatIndex < n) { c.RhythmMisses++; c.RhythmBeatIndex++; }
                    int hits = Math.Min(n, c.RhythmHits);
                    float acc = hits / (float)n;
                    if (acc < Config.RhythmPassRatio)
                    {
                        FlagViolation(c, RuleType.RhythmCat);
                        Emit(SimEventKind.Item, "音游未通过：命中 " + hits + "/" + n + "（需要 80%）", c.Id);
                    }
                    else Emit(SimEventKind.Item, "音游通过！命中 " + hits + "/" + n, c.Id);
                }
            }
            if (ActiveRule == RuleType.IceRink)
            {
                for (int i = 0; i < Cats.Count; i++) Cats[i].SlideVel = Vec2.Zero;
            }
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
            int mode = Config.RuleViolationPenalty;
            if (mode == 0) return; // rules cancelled for the whole match
            violator.ScoreRules = Math.Max(0, violator.ScoreRules - Config.HideDetectedPenalty);
            float gazeR2 = Config.ViolationGazeRadius * Config.ViolationGazeRadius;

            if (mode == 2)
            {
                // Attacked: nearby AI immediately aggro and chase the violator for a while.
                violator.ProtestTimer = 0f;
                violator.GlowTimer = 0f;
                int attackers = 0;
                for (int i = 0; i < Cats.Count; i++)
                {
                    Cat other = Cats[i];
                    if (other == violator || other.Dead) continue;
                    if (Vec2.SqrDistance(other.Pos, violator.Pos) > gazeR2) continue;
                    if (other.State == CatState.Reflex || other.State == CatState.InBox || other.State == CatState.PlayDead || other.State == CatState.Perch) continue;
                    if (other.Kind == CatKind.Ai)
                    {
                        other.AiStandoffTargetId = -1;
                        other.AiStandoffTimer = 0f;
                        other.AiAggroTargetId = violator.Id;
                        other.AiAggroTimer = Math.Max(other.AiAggroTimer, Config.ViolationAttackDuration);
                        other.AiAttackHold = 0.15f;
                        other.AiIdleTimer = 0f;
                        attackers++;
                    }
                }
                Emit(SimEventKind.Violation,
                    violator.Name + " 没有遵守守则「" + RuleShortName(rule) + "」！" +
                    (attackers > 0 ? "附近 " + attackers + " 只基米被激怒，开始追打违规者！" : "附近没有基米看见"),
                    violator.Id, -1, rule);
                return;
            }
            if (mode == 3)
            {
                // Flash: 10s bright white light reveals the violator (a real human) to everyone.
                violator.ProtestTimer = 0f;
                violator.GlowTimer = Config.ViolationFlashDuration;
                Emit(SimEventKind.Violation,
                    violator.Name + " 没有遵守守则「" + RuleShortName(rule) + "」！违规者身上亮起白光 " +
                    Config.ViolationFlashDuration.ToString("0.#") + " 秒，暴露了真身！",
                    violator.Id, -1, rule);
                return;
            }

            // Default: nearby AI gather around, stare and follow for a long time (no attacks).
            violator.ProtestTimer = Config.ProtestDuration;
            violator.GlowTimer = 0f;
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
                if (v.Wrecked) continue;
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
                    if (v.Wrecked) continue;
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
                    if (!cr.Active || cr.Kind == CritterKind.GiantRat || cr.Kind == CritterKind.WalkingFish) continue;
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

        private void TeleportCat(Cat c, Vec2 dest, float startle)
        {
            if (c == null || c.Dead) return;
            dest = ResolveStaticCollision(Arena.ClampToBounds(dest, 0.5f), Config.CatRadius);
            c.Pos = dest;
            c.Vel = Vec2.Zero;
            c.UnderVehicleId = -1;
            c.UnderBoxId = -1;
            c.BoxLatchTimer = 0.2f;
            if (startle > 0f && c.State == CatState.Normal)
            {
                c.State = CatState.Reflex;
                c.Reflex = ReflexType.Startle;
                c.ReflexTimer = startle;
                c.StateTimer = 0f;
                CancelActionLock(c);
            }
        }

        private Prop FindOtherPortal(Prop p)
        {
            Prop best = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < Props.Count; i++)
            {
                Prop o = Props[i];
                if (o == p || o.Type != PropType.Portal || !o.Available) continue;
                float d = Vec2.SqrDistance(o.Pos, p.Pos);
                if (d < bestD) { bestD = d; best = o; }
            }
            return best;
        }

        private Vec2 PickFarTeleport(Vec2 from)
        {
            Vec2 best = from;
            float bestD = -1f;
            for (int k = 0; k < 20; k++)
            {
                Vec2 cand = Arena.RandomWalkable(ref Rng, 0.6f);
                cand = ResolveStaticCollision(Arena.ClampToBounds(cand, 0.5f), Config.CatRadius);
                float d = Vec2.SqrDistance(cand, from);
                if (d > bestD) { bestD = d; best = cand; }
                if (d > 18f * 18f) return cand;
            }
            return best;
        }

        private void TickBlackHole(Prop p, float dt)
        {
            p.Timer -= dt;
            float dur = Math.Max(0.1f, Config.BlackHoleSuctionDuration);
            float elapsed = dur - Math.Max(0f, p.Timer);
            float t = elapsed / dur;
            if (t < 0f) t = 0f;
            if (t > 1f) t = 1f;
            float curve = (float)Math.Sin(Math.PI * t); // small -> large -> small
            float pull = Config.BlackHolePullMin + (Config.BlackHolePullMax - Config.BlackHolePullMin) * curve;
            for (int i = 0; i < Cats.Count; i++)
            {
                Cat c = Cats[i];
                if (c.Dead || c.IsHidden || c.State == CatState.InBox || c.State == CatState.PlayDead ||
                    c.State == CatState.Perch || c.State == CatState.Airborne) continue;
                Vec2 to = p.Pos - c.Pos;
                float d = to.Length;
                if (d < 0.35f) continue;
                Vec2 dir = to / d;
                float step = Math.Min(d - 0.35f, pull * dt);
                c.Pos = ResolveStaticCollision(c.Pos + dir * step, Config.CatRadius);
                if (c.State == CatState.Grooming || c.State == CatState.Using) CancelActionLock(c);
            }
            if (p.Timer <= 0f)
            {
                p.Timer = 0f;
                p.On = false;
                p.Available = false;
                p.Respawning = false;
                p.Broken = true;
                Emit(SimEventKind.Info, "黑洞吸完最后一口，噗地消失不见了…");
            }
        }

        private void TickRainCloud(Prop p, float dt)
        {
            p.Timer -= dt;
            float r2 = Config.RainCloudRadius * Config.RainCloudRadius;
            for (int i = 0; i < Cats.Count; i++)
            {
                Cat t = Cats[i];
                if (t.Dead) continue;
                if (Vec2.SqrDistance(t.Pos, p.Pos) <= r2 && t.WetTimer < 0.45f) t.WetTimer = 0.45f;
            }
            if (p.Timer <= 0f)
            {
                p.On = false;
                p.Available = false;
                p.Timer = Config.RainCloudRespawn;
                Cat strike = null;
                int count = 0;
                for (int i = 0; i < Cats.Count; i++)
                {
                    Cat t = Cats[i];
                    if (t.Dead || t.IsUntargetable) continue;
                    if (Vec2.SqrDistance(t.Pos, p.Pos) > r2) continue;
                    count++;
                    if (Rng.Chance(1f / (float)count)) strike = t;
                }
                if (strike != null)
                {
                    DamageCat(strike, Config.RainCloudLightningDamage, -1, false, false, 2f);
                    if (!strike.Dead && strike.State == CatState.Normal) ApplyStartle(strike, p.Pos, 0.4f, 0f);
                    Emit(SimEventKind.Info, "一道闪电劈中了 " + strike.Name + "！");
                }
                else Emit(SimEventKind.Info, "雷雨云散开了，雨停了");
            }
        }

        private void PopBalloonShield(Cat target)
        {
            if (!target.BalloonShield && target.BalloonPropId < 0) return;
            target.BalloonShield = false;
            Prop bp = target.BalloonPropId >= 0 ? GetProp(target.BalloonPropId) : null;
            if (bp != null && bp.Type == PropType.Balloon)
            {
                bp.CarrierId = -1;
                bp.Carried = false;
                bp.Available = false;
                bp.InFlight = false;
                bp.On = false;
                bp.Respawning = true;
                bp.Timer = Config.BalloonRespawn;
            }
            target.BalloonPropId = -1;
            Emit(SimEventKind.Info, target.Name + " 身上的气球挡住了一次伤害，啪地破了！");
        }

        private void ForceClothGroom(Cat c)
        {
            if (c.Dead) return;
            if (c.State == CatState.InBox || c.State == CatState.Perch || c.State == CatState.PlayDead || c.State == CatState.Airborne)
            {
                c.ClothGroomTimer = 0.5f;
                return;
            }
            if (c.SkateRiding) EndSkateboard(c, false);
            if (c.KnifeSpinning) c.KnifeSpinning = false;
            CancelActionLock(c);
            c.HeavyCharging = false;
            c.HeavyChargeTimer = 0f;
            c.Reflex = ReflexType.None;
            c.ReflexTimer = 0f;
            c.StressDashTimer = 0f;
            c.PalmDashTimer = 0f;
            c.BananaSlipTimer = 0f;
            c.ReflexVehicleId = -1;
            c.ReflexCritterId = -1;
            c.State = CatState.Grooming;
            c.Busy = BusyKind.Groom;
            c.BusyPropId = -1;
            c.StateTimer = Config.ClothForcedGroomTime;
            c.Vel = Vec2.Zero;
            if (c.IsHuman) Emit(SimEventKind.Item, "头上的布条让你忍不住强制舔毛！", c.Id);
        }

        private void UpdateSkateMagnetReflex(Cat c, float dt)
        {
            Prop sp = c.ReflexCritterId >= 0 ? GetProp(c.ReflexCritterId) : null;
            Cat rider = sp != null && sp.CarrierId >= 0 ? GetCat(sp.CarrierId) : null;
            if (sp == null || rider == null || sp.Type != PropType.Skateboard || !rider.SkateRiding || rider.Dead)
            {
                EndReflex(c);
                return;
            }
            Vec2 to = rider.Pos - c.Pos;
            float d = to.Length;
            if (d <= 0.7f)
            {
                DamageCat(c, Config.SkateJamDamage, rider.Id, false, false, 2f);
                EndSkateboard(rider, true);
                Emit(SimEventKind.Info, "移动的滑板被当成车辆：只撞掉 " + c.Name + " 1 血，滑板立刻卡死速度归零！");
                if (c.State == CatState.Reflex && c.Reflex == ReflexType.SkateMagnet) EndReflex(c);
                return;
            }
            Vec2 step = to / d * Math.Min(d, 8f * dt);
            c.Pos = ResolveStaticCollision(c.Pos + step, Config.CatRadius);
            c.Facing = (float)Math.Atan2(to.Y, to.X);
        }

        private void UpdatePostCatStatuses(float dt)
        {
            for (int i = 0; i < Cats.Count; i++)
            {
                Cat c = Cats[i];
                if (c.Dead) continue;

                // Step on a bouncing banana peel: uncontrollable x10 slide until boundary/obstacle.
                if (c.State == CatState.Normal && c.UnderVehicleId < 0 && c.BananaSlipTimer <= 0f && c.BananaCooldown <= 0f)
                {
                    float br2 = Config.BananaSlipRadius * Config.BananaSlipRadius;
                    for (int k = 0; k < Props.Count; k++)
                    {
                        Prop bp = Props[k];
                        if (bp.Type != PropType.BananaPeel || !bp.Available || bp.InFlight || bp.Carried || bp.Respawning || bp.Broken) continue;
                        if (Vec2.SqrDistance(c.Pos, bp.Pos) > br2) continue;
                        if (c.SkateRiding) EndSkateboard(c, false);
                        if (c.KnifeSpinning) c.KnifeSpinning = false;
                        CancelActionLock(c);
                        c.HeavyCharging = false;
                        c.HeavyChargeTimer = 0f;
                        c.BananaSlipTimer = 2.5f;
                        c.BananaCooldown = 1.2f;
                        c.BananaSlipDir = new Vec2((float)Math.Cos(c.Facing), (float)Math.Sin(c.Facing));
                        c.Vel = Vec2.Zero;
                        c.SlideVel = Vec2.Zero;
                        if (c.IsHuman) Emit(SimEventKind.Item, "踩到了香蕉皮！以 10 倍速度向前滑出去了！", c.Id);
                        break;
                    }
                }

                if (c.SkateRiding && (c.State != CatState.Normal || c.IsHidden))
                {
                    EndSkateboard(c, false);
                    continue;
                }
                if (!c.SkateRiding) continue;
                Prop sp = GetProp(c.SkatePropId);
                if (sp == null)
                {
                    c.SkateRiding = false;
                    c.SkatePropId = -1;
                    continue;
                }
                sp.Pos = c.Pos;
                sp.Hp = Math.Max(0f, c.SkateDurability);
                bool moving = c.SlideVel.SqrLength > 0.64f || c.Input.Magnitude > 0.1f;
                if (moving)
                {
                    c.SkateDurability -= Config.SkateDrainPerSec * dt;
                    sp.Hp = Math.Max(0f, c.SkateDurability);
                    if (c.SkateDurability <= 0f)
                    {
                        EndSkateboard(c, true);
                        continue;
                    }
                }
                float speed = (float)Math.Sqrt(c.SlideVel.SqrLength);
                if (speed > 1.2f || moving)
                {
                    bool jammed = false;
                    for (int k = 0; k < Cats.Count; k++)
                    {
                        Cat o = Cats[k];
                        if (o == c || o.Dead || o.IsHidden || o.State == CatState.InBox || o.State == CatState.PlayDead ||
                            o.State == CatState.Perch || o.State == CatState.Airborne) continue;
                        if (Vec2.Distance(o.Pos, c.Pos) <= 0.75f)
                        {
                            DamageCat(o, Config.SkateJamDamage, c.Id, false, false, 2f);
                            Emit(SimEventKind.Info, "移动的滑板撞到了 " + o.Name + "：只造成 1 伤害，滑板立刻卡死速度归零！");
                            EndSkateboard(c, true);
                            jammed = true;
                            break;
                        }
                    }
                    if (jammed) continue;
                    // Other cats treat the moving skateboard as a moving vehicle: auto-attract reflex.
                    for (int k = 0; k < Cats.Count; k++)
                    {
                        Cat o = Cats[k];
                        if (o == c || o.Dead || o.State != CatState.Normal || o.IsHidden || o.UnderVehicleId >= 0 || o.HideCooldown > 0f) continue;
                        float d = Vec2.Distance(o.Pos, c.Pos);
                        if (d <= 0.75f || d > Config.SkateMagnetRange) continue;
                        CancelActionLock(o);
                        o.State = CatState.Reflex;
                        o.Reflex = ReflexType.SkateMagnet;
                        o.ReflexTimer = 0.5f;
                        o.ReflexCritterId = sp.Id;
                        o.UnderVehicleId = -1;
                        o.StateTimer = 0f;
                    }
                }
            }
        }

        private void ApplyStartle(Cat target, Vec2 fromPos, float duration, float push)
        {
            if (target.Dead || target.IsHidden) return;
            if (target.State == CatState.Reflex || target.State == CatState.InBox || target.State == CatState.PlayDead || target.State == CatState.Perch || target.State == CatState.Airborne) return;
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
            if (v == null || v.Wrecked)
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

        private float MeleeDamage(Cat c, float baseDmg)
        {
            float dmg = baseDmg;
            if (c.StegoTimer > 0f) dmg *= Config.StegoDamageMult;
            if (c.BuffClawsCount > 0) { dmg *= Config.SharpDamageMult; c.BuffClawsCount--; }
            return dmg;
        }

        private void DamageGiantRat(Critter cr, float dmg, Cat attacker)
        {
            if (cr == null || !cr.Active || cr.Kind != CritterKind.GiantRat) return;
            if (cr.MaxHp <= 0f) { cr.MaxHp = Config.GiantRatMaxHp; cr.Hp = Math.Max(cr.Hp, cr.MaxHp); }
            int d = Math.Max(1, (int)Math.Round(dmg, MidpointRounding.AwayFromZero));
            cr.Hp -= d;
            if (cr.Hp > 0f) return;
            cr.Hp = 0f;
            cr.Active = false;
            string who = attacker != null && !attacker.Dead ? attacker.Name : "基米们";
            Emit(SimEventKind.Info, who + " 打倒了超级大老鼠！（30 血）");
        }

        private void DamageBananaPeel(Prop p, float dmg, Cat attacker)
        {
            if (p == null || !p.Available || p.InFlight || p.Carried || p.Respawning || p.Type != PropType.BananaPeel) return;
            int d = Math.Max(1, (int)Math.Round(dmg, MidpointRounding.AwayFromZero));
            p.Hp -= d;
            if (p.Hp > 0f) return;
            p.Hp = 0f;
            p.Available = false;
            p.BounceActive = false;
            p.Respawning = true;
            p.Timer = Config.BananaRespawn;
            if (attacker != null && attacker.IsHuman) Emit(SimEventKind.Item, "打掉了香蕉皮！", attacker.Id);
        }

        private bool TryHitGiantRat(Cat c, Vec2 hitPos, float extraReach, float baseDmg)
        {
            Critter best = null;
            float bestD = float.MaxValue;
            float maxD = extraReach;
            for (int i = 0; i < Critters.Count; i++)
            {
                Critter cr = Critters[i];
                if (!cr.Active || cr.Kind != CritterKind.GiantRat) continue;
                float d = Vec2.Distance(cr.Pos, hitPos);
                if (d <= maxD && d < bestD) { bestD = d; best = cr; }
            }
            if (best == null) return false;
            DamageGiantRat(best, MeleeDamage(c, baseDmg), c);
            return true;
        }

        private bool TryHitBananaPeel(Cat c, Vec2 dir, float baseDmg, float rangeExtra)
        {
            Prop best = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < Props.Count; i++)
            {
                Prop p = Props[i];
                if (p.Type != PropType.BananaPeel || !p.Available || p.InFlight || p.Carried || p.Respawning || p.Broken) continue;
                Vec2 d = p.Pos - c.Pos;
                float dist = d.Length;
                if (dist > Config.AttackRange + rangeExtra || dist < 1e-4f) continue;
                if (dist > 0.8f && Vec2.Dot(dir, d / dist) < Config.AttackHalfAngleCos) continue;
                if (dist < bestD) { bestD = dist; best = p; }
            }
            if (best == null) return false;
            DamageBananaPeel(best, MeleeDamage(c, baseDmg), c);
            return true;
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
            if (TryHitGiantRat(c, hitCenter, Config.HeavyHitRadius + 1.05f, Config.HeavyDamage))
            {
                c.AttackAnimTimer = Config.HeavyHitAnimDuration;
                return true;
            }
            if (TryHitBananaPeel(c, fdir, Config.HeavyDamage, 0.6f))
            {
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

            if (TryHitGiantRat(c, c.Pos + dir * 0.9f, Config.AttackRange + 0.9f, Config.AttackDamage)) return true;
            if (TryHitBananaPeel(c, dir, Config.AttackDamage, 0.35f)) return true;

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
            if (target.State == CatState.Airborne) return false;
            if (!fromCar && target.IsHidden) return false;
            if (!fromCar && !bypassInvuln && target.InvulnTimer > 0f) return false;
            if (target.BalloonShield)
            {
                PopBalloonShield(target);
                return false;
            }
            if (target.MarkedTimer > 0f) amount *= Config.MarkedDamageBonus;

            // HP is always an integer (10 = 5 hearts x 2); round each hit to whole points.
            int dmg = Math.Max(1, (int)Math.Round(amount, MidpointRounding.AwayFromZero));
            target.Hp -= dmg;
            target.HitFlashTimer = 0.2f;
            if (target.WearingBag && !fromCar) DropBag(target);
            if (target.Carry == CarryKind.Prop) DropCarriedProp(target);
            if (target.KnifeSpinning) target.KnifeSpinning = false;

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
                if (target.Kind == CatKind.Ai && attacker != null && !attacker.Dead && Config.AiAggressionMode > 0)
                {
                    bool retaliate = Config.AiAggressionMode == 1 || Config.AiAggressionMode >= 3 ||
                                     attacker.IsHuman || attacker.MarkedTimer > 0f || target.Personality == Personality.Aggressive;
                    if (retaliate)
                    {
                        target.AiAggroTargetId = attacker.Id;
                        target.AiAggroTimer = Math.Max(target.AiAggroTimer, Config.AiAggressionMode >= 3 ? 4.5f : 3.0f);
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
            if (target.Carry == CarryKind.Prop) DropCarriedProp(target);
            if (target.BalloonShield) PopBalloonShield(target);
            if (target.SkateRiding) EndSkateboard(target, false);
            target.KnifeSpinning = false;
            target.AirTimer = 0f;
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
            UpdateMapEvents(dt);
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
                if (c.GlowTimer > 0f) c.GlowTimer -= dt;
                if (c.BananaCooldown > 0f) c.BananaCooldown -= dt;
                if (c.InvisTimer > 0f)
                {
                    c.InvisTimer -= dt;
                    if (c.InvisTimer <= 0f)
                    {
                        c.InvisTimer = 0f;
                        if (c.IsHuman) Emit(SimEventKind.Item, "隐身衣的效果消失了", c.Id);
                    }
                }
                if (c.ClothTimer > 0f)
                {
                    c.ClothTimer -= dt;
                    if (c.ClothTimer <= 0f)
                    {
                        c.ClothTimer = 0f;
                        c.ClothGroomTimer = 0f;
                        if (c.IsHuman) Emit(SimEventKind.Item, "头上的布条掉下来了", c.Id);
                    }
                    else
                    {
                        c.ClothGroomTimer -= dt;
                        if (c.ClothGroomTimer <= 0f)
                        {
                            c.ClothGroomTimer = Config.ClothGroomInterval;
                            ForceClothGroom(c);
                        }
                    }
                }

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
                    else if (c.Reflex == ReflexType.SkateMagnet) UpdateSkateMagnetReflex(c, dt);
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
                else if (c.State == CatState.Airborne)
                {
                    UpdateAirborne(c, dt);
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
                    c.PrevAttack = cmd.Attack; c.PrevHeavy = cmd.Heavy; c.PrevInteract = cmd.Interact;
                    c.PrevHiss = cmd.Hiss; c.PrevYowl = cmd.Yowl; c.PrevSkill = cmd.Skill; c.PrevGroom = cmd.Groom;
                }
                else if (c.IsHuman)
                {
                    c.PrevAttack = false; c.PrevHeavy = false; c.PrevInteract = false;
                    c.PrevHiss = false; c.PrevYowl = false; c.PrevSkill = false; c.PrevGroom = false;
                    c.GroomPressActive = false;
                    c.GroomHoldTimer = 0f;
                    c.GroomLongFired = false;
                }

                bool hadCarriedProp = c.Carry == CarryKind.Prop;
                bool humanChewHold = false;
                UpdateCarriedTools(c, cmd, dt);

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

                    // M20 fix: G is a separated key — short tap grooms/naps, holding G (>= threshold) chews gum to heal.
                    if (c.IsHuman)
                    {
                        if (cmd.Groom)
                        {
                            if (!c.GroomPressActive)
                            {
                                c.GroomPressActive = true;
                                c.GroomHoldTimer = 0f;
                                c.GroomLongFired = false;
                                if (ActiveRule == RuleType.RhythmCat)
                                {
                                    c.BufGroom = 0f;
                                    if (!actionBusy) HandleRhythmTap(c);
                                    c.GroomLongFired = true; // rhythm tap consumed; holding won't chew
                                }
                            }
                            else if (!c.GroomLongFired)
                            {
                                c.GroomHoldTimer += dt;
                                if (c.GroomHoldTimer >= cfg.GroomHoldThreshold) c.GroomLongFired = true;
                            }
                        }
                        else if (c.GroomPressActive)
                        {
                            if (!c.GroomLongFired && c.GroomHoldTimer < cfg.GroomHoldThreshold)
                                c.BufGroom = cfg.InputBufferTime; // short press => groom/nap on release
                            c.GroomPressActive = false;
                            c.GroomHoldTimer = 0f;
                            c.GroomLongFired = false;
                        }
                        humanChewHold = cmd.Groom && c.GroomPressActive && c.GroomLongFired;
                    }

                    if (!actionBusy && !caughtBell)
                    {
                        if (wantInteract) { if (c.IsHuman) c.BufInteract = 0f; HandleInteract(c); }
                        if (!c.IsHuman && (cmd.Groom || c.BufGroom > 0f))
                        {
                            c.BufGroom = 0f;
                            HandleGroom(c);
                        }
                        else if (c.IsHuman && c.BufGroom > 0f)
                        {
                            c.BufGroom = 0f;
                            HandleGroom(c);
                        }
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
                        if (c.Carry == CarryKind.Prop || hadCarriedProp)
                        {
                            c.BufAttack = 0f; // item in mouth uses the attack key (handled in UpdateCarriedTools)
                        }
                        else if (c.Carry == CarryKind.Bell && (cmd.Attack || c.BufAttack > 0f) && !caughtBell)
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

                    if (c.BananaSlipTimer > 0f)
                    {
                        c.BananaSlipTimer -= dt;
                        float slipSpeed = cfg.CatSpeed * cfg.BananaSlideSpeedFactor;
                        Vec2 slipStep = c.BananaSlipDir * (slipSpeed * dt);
                        Vec2 slipBefore = c.Pos;
                        Vec2 slipNp = ResolveStaticCollision(c.Pos + slipStep, cfg.CatRadius);
                        float slipMoved = Vec2.Distance(slipNp, slipBefore);
                        c.Pos = slipNp;
                        c.Vel = Vec2.Zero;
                        c.SlideVel = Vec2.Zero;
                        c.IsSprinting = false;
                        if (slipMoved < slipStep.Length * 0.8f || c.BananaSlipTimer <= 0f)
                        {
                            c.BananaSlipTimer = 0f;
                            c.BananaSlipDir = Vec2.Zero;
                        }
                    }
                    else if (c.PalmDashTimer > 0f)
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
                        if (c.KnifeSpinning) maxSpeed *= cfg.KnifeMoveFactor;
                        if (c.SkateRiding) maxSpeed *= cfg.SkateSpeedFactor;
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

                        bool onIce = ActiveRule == RuleType.IceRink && RuleZoneRadius > 0.1f &&
                                     Vec2.SqrDistance(c.Pos, RuleZoneCenter) <= (RuleZoneRadius + 0.35f) * (RuleZoneRadius + 0.35f);
                        bool skating = c.SkateRiding;
                        Vec2 disp;
                        if (onIce || skating)
                        {
                            Vec2 desired = mv * maxSpeed;
                            float steerRate = skating ? cfg.SkateSteerRate : cfg.IceSteerRate;
                            c.SlideVel += (desired - c.SlideVel) * Math.Min(1f, dt * steerRate);
                            float sp = (float)Math.Sqrt(c.SlideVel.SqrLength);
                            float cap = Math.Max(maxSpeed, cfg.CatSpeed) * (skating ? cfg.SkateMomentumCap : cfg.IceMomentumCap);
                            if (sp > cap && sp > 0.001f) c.SlideVel = c.SlideVel * (cap / sp);
                            disp = c.SlideVel * dt + c.Vel * dt;
                        }
                        else
                        {
                            c.SlideVel = Vec2.Zero;
                            disp = mv * (maxSpeed * dt) + c.Vel * dt;
                        }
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
                    bool wantChew = c.Hp < c.MaxHp && c.Stamina > 0.01f && cfg.ChewDuration > 0.01f &&
                                    (c.IsHuman ? humanChewHold : (standing && c.Stamina > cfg.ChewStaminaCost + 0.5f));
                    if (standing && wantChew)
                    {
                        c.Stamina -= (cfg.ChewStaminaCost / cfg.ChewDuration) * dt;
                        if (c.Stamina < 0f) c.Stamina = 0f;
                        c.ChewTimer += dt;
                        if (c.ChewTimer >= cfg.ChewDuration)
                        {
                            c.ChewTimer = 0f;
                            c.Hp = Math.Min(c.MaxHp, c.Hp + (int)Math.Round(cfg.ChewHeal));
                            if (c.IsHuman) Emit(SimEventKind.Item, "嚼了口香糖，回了一点血", c.Id);
                        }
                        if (c.Stamina <= 0.01f && c.ChewTimer < cfg.ChewDuration) c.ChewTimer = 0f;
                    }
                    else if (standing)
                    {
                        c.Stamina = Math.Min(cfg.StaminaMax, c.Stamina + cfg.StaminaRegenIdle * dt);
                        c.ChewTimer = 0f;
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

            UpdatePostCatStatuses(dt);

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
                    if (_meteorShowerLeft > 0)
                    {
                        _meteorShowerLeft--;
                        MeteorPos = PickMeteorTarget();
                        MeteorTimer = Config.MeteorShowerWarn;
                        Emit(SimEventKind.Info, "陨石雨还在继续！又一颗陨石朝红圈砸下来了！");
                    }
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

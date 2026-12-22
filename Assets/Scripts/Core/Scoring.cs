using System;

namespace LaoWu.Core
{
    /// <summary>Landmarks, interaction codex bits and scoring tables (hide / explore / rules / items / combat).</summary>
    public static class Scoring
    {
        public struct Landmark
        {
            public string Name;
            public Vec2 Pos;
            public float Radius;
        }

        public const int LandmarkCount = 8;
        public static readonly Landmark[] Landmarks =
        {
            new Landmark { Name = "老吴广场", Pos = new Vec2(0f, 0f), Radius = 4.2f },
            new Landmark { Name = "公园池塘", Pos = new Vec2(-37.6f, 1.6f), Radius = 4.2f },
            new Landmark { Name = "公园凉亭", Pos = new Vec2(-38.5f, -10.6f), Radius = 3.8f },
            new Landmark { Name = "夜市灯串", Pos = new Vec2(38.5f, 0f), Radius = 4.5f },
            new Landmark { Name = "魔法高塔街", Pos = new Vec2(15.0f, 18.6f), Radius = 5.2f },
            new Landmark { Name = "云顶山口", Pos = new Vec2(-22.7f, 21.0f), Radius = 2.4f },
            new Landmark { Name = "月影码头", Pos = new Vec2(0f, -23.6f), Radius = 5.0f },
            new Landmark { Name = "猫山石碑", Pos = new Vec2(-35.0f, 16.8f), Radius = 3.5f }
        };

        public const int ItemBox = 0;
        public const int ItemStall = 1;
        public const int ItemScratch = 2;
        public const int ItemBell = 3;
        public const int ItemSnack = 4;
        public const int ItemCatnip = 5;
        public const int ItemBowl = 6;
        public const int ItemVending = 7;
        public const int ItemBag = 8;
        public const int ItemLamp = 9;
        public const int ItemRummage = 10;
        public const int ItemBench = 11;
        public const int ItemTree = 12;
        public const int ItemRocket = 13;
        public const int ItemFrisbee = 14;
        public const int ItemWaterGun = 15;
        public const int ItemBalloon = 16;
        public const int ItemButton = 17;
        public const int ItemFirecracker = 18;
        public const int ItemShockBox = 19;
        public const int ItemPortal = 20;
        public const int ItemTrampoline = 21;
        public const int ItemCannon = 22;
        public const int ItemBlackHole = 23;
        public const int ItemRainCloud = 24;
        public const int ItemGiantFan = 25;
        public const int ItemCatnipBomb = 26;
        public const int ItemYarnBall = 27;
        public const int ItemUfo = 28;
        public const int ItemCloak = 29;
        public const int ItemBanana = 30;
        public const int ItemCloth = 31;
        public const int ItemGlue = 32;
        public const int ItemKnife = 33;
        public const int ItemRadar = 34;
        public const int ItemSkateboard = 35;
        public const int ItemBottle = 36;
        public const int ItemCount = 37;

        public static readonly string[] ItemNames =
        {
            "钻纸箱", "鱼摊", "磨爪子", "铃铛", "小鱼干", "猫薄荷", "猫碗", "自动售货机", "纸袋", "路灯", "翻垃圾桶", "长椅打盹", "爬树",
            "火箭", "飞盘", "水枪", "气球", "神秘按钮", "鞭炮箱", "电箱",
            "传送门", "蹦床", "大炮", "黑洞", "雷雨云", "大风扇", "猫薄荷炸弹", "毛线球", "飞碟",
            "隐身衣", "香蕉皮", "布条", "弹力胶", "长刀", "雷达", "滑板", "玻璃瓶"
        };

        public static int ItemBit(PropType type)
        {
            switch (type)
            {
                case PropType.CardboardBox: return ItemBox;
                case PropType.FishStall: return ItemStall;
                case PropType.ScratchPost: return ItemScratch;
                case PropType.Bell: return ItemBell;
                case PropType.FishSnack: return ItemSnack;
                case PropType.Catnip: return ItemCatnip;
                case PropType.FoodBowl: return ItemBowl;
                case PropType.VendingMachine: return ItemVending;
                case PropType.PaperBag: return ItemBag;
                case PropType.LampPost: return ItemLamp;
                case PropType.TrashCan: return ItemRummage;
                case PropType.Bench: return ItemBench;
                case PropType.Tree: return ItemTree;
                case PropType.Rocket: return ItemRocket;
                case PropType.Frisbee: return ItemFrisbee;
                case PropType.WaterGun: return ItemWaterGun;
                case PropType.Balloon: return ItemBalloon;
                case PropType.MysteryButton: return ItemButton;
                case PropType.Firecracker: return ItemFirecracker;
                case PropType.ShockBox: return ItemShockBox;
                case PropType.Portal: return ItemPortal;
                case PropType.Trampoline: return ItemTrampoline;
                case PropType.Cannon: return ItemCannon;
                case PropType.BlackHole: return ItemBlackHole;
                case PropType.RainCloud: return ItemRainCloud;
                case PropType.GiantFan: return ItemGiantFan;
                case PropType.CatnipBomb: return ItemCatnipBomb;
                case PropType.YarnBall: return ItemYarnBall;
                case PropType.Ufo: return ItemUfo;
                case PropType.InvisibilityCloak: return ItemCloak;
                case PropType.BananaPeel: return ItemBanana;
                case PropType.ClothStrip: return ItemCloth;
                case PropType.BouncyGlue: return ItemGlue;
                case PropType.LongKnife: return ItemKnife;
                case PropType.Radar: return ItemRadar;
                case PropType.Skateboard: return ItemSkateboard;
                case PropType.GlassBottle: return ItemBottle;
                default: return -1;
            }
        }

        public static int CountBits(ulong mask, int bits)
        {
            int n = 0;
            for (int i = 0; i < bits && i < 64; i++) if ((mask & (1UL << i)) != 0) n++;
            return n;
        }

        /// <summary>Radar helper: distance to the nearest OTHER living human (AI ignored); -1 if none.</summary>
        public static float NearestOtherHumanDistance(IMatchView view, Cat self)
        {
            if (view == null || self == null) return -1f;
            float best = -1f;
            for (int i = 0; i < view.Cats.Count; i++)
            {
                Cat c = view.Cats[i];
                if (c == self || c.Dead || c.Kind != CatKind.Human) continue;
                float d = Vec2.Distance(self.Pos, c.Pos);
                if (best < 0f || d < best) best = d;
            }
            return best;
        }
    }

    /// <summary>Shared interact priority table (Simulation and PromptLogic must agree).</summary>
    public static class PropRules
    {
        public static int Priority(PropType type)
        {
            switch (type)
            {
                case PropType.CardboardBox: return 0;
                case PropType.FishStall: return 1;
                case PropType.ScratchPost: return 2;
                case PropType.Bell: return 3;
                case PropType.FishSnack: return 4;
                case PropType.Catnip: return 5;
                case PropType.FoodBowl: return 6;
                case PropType.VendingMachine: return 7;
                case PropType.PaperBag: return 8;
                case PropType.TrashCan: return 9;
                case PropType.Bench: return 10;
                case PropType.Tree: return 11;
                case PropType.LampPost: return 12;
                case PropType.Rocket: return 13;
                case PropType.Frisbee: return 14;
                case PropType.WaterGun: return 15;
                case PropType.Balloon: return 16;
                case PropType.MysteryButton: return 17;
                case PropType.Firecracker: return 18;
                case PropType.ShockBox: return 19;
                case PropType.Portal: return 20;
                case PropType.Trampoline: return 21;
                case PropType.Cannon: return 22;
                case PropType.BlackHole: return 23;
                case PropType.RainCloud: return 24;
                case PropType.GiantFan: return 25;
                case PropType.CatnipBomb: return 26;
                case PropType.YarnBall: return 27;
                case PropType.Ufo: return 28;
                case PropType.InvisibilityCloak: return 29;
                case PropType.BananaPeel: return 30;
                case PropType.ClothStrip: return 31;
                case PropType.BouncyGlue: return 32;
                case PropType.LongKnife: return 33;
                case PropType.Radar: return 34;
                case PropType.Skateboard: return 35;
                case PropType.GlassBottle: return 36;
                default: return 99;
            }
        }
    }
}

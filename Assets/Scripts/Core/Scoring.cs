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
        public const int ItemCount = 20;

        public static readonly string[] ItemNames =
        {
            "钻纸箱", "鱼摊", "磨爪子", "铃铛", "小鱼干", "猫薄荷", "猫碗", "自动售货机", "纸袋", "路灯", "翻垃圾桶", "长椅打盹", "爬树",
            "火箭", "飞盘", "水枪", "气球", "神秘按钮", "鞭炮箱", "电箱"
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
                default: return -1;
            }
        }

        public static int CountBits(int mask, int bits)
        {
            int n = 0;
            for (int i = 0; i < bits; i++) if ((mask & (1 << i)) != 0) n++;
            return n;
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
                default: return 99;
            }
        }
    }
}

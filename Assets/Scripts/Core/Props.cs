namespace LaoWu.Core
{
    public struct PropSpawn
    {
        public PropType Type;
        public Vec2 Pos;
        public float Radius;

        public PropSpawn(PropType type, float x, float y, float radius)
        {
            Type = type;
            Pos = new Vec2(x, y);
            Radius = radius;
        }
    }

    /// <summary>Prop layout for the 88x52 "魔幻老吴镇" map: 178 props (interactive toys, hazards, magic contraptions and carryable items).</summary>
    public static class MapProps
    {
        public static readonly PropSpawn[] Spawns =
        {
            new PropSpawn(PropType.GlassBottle, 9.37f, 12.29f, 0.30f),
            new PropSpawn(PropType.GlassBottle, -18.63f, -12.71f, 0.30f),
            // Cardboard boxes (20)
            new PropSpawn(PropType.CardboardBox, -25.0f, 3.2f, 0.50f),
            new PropSpawn(PropType.CardboardBox, -13.0f, -3.8f, 0.50f),
            new PropSpawn(PropType.CardboardBox, 0.4f, 9.6f, 0.50f),
            new PropSpawn(PropType.CardboardBox, 12.0f, 3.0f, 0.50f),
            new PropSpawn(PropType.CardboardBox, 11.4f, -15.2f, 0.50f),
            new PropSpawn(PropType.CardboardBox, -30.6f, 1.0f, 0.50f),
            new PropSpawn(PropType.CardboardBox, -36.4f, -6.6f, 0.50f),
            new PropSpawn(PropType.CardboardBox, 30.5f, 1.0f, 0.50f),
            new PropSpawn(PropType.CardboardBox, 24.0f, -16.9f, 0.50f),
            new PropSpawn(PropType.CardboardBox, -8.2f, 17.6f, 0.50f),
            new PropSpawn(PropType.CardboardBox, 17.0f, 3.4f, 0.50f),
            new PropSpawn(PropType.CardboardBox, -4.6f, 17.4f, 0.50f),
            new PropSpawn(PropType.CardboardBox, -18.5f, -2.2f, 0.50f),
            new PropSpawn(PropType.CardboardBox, 19.5f, 2.0f, 0.50f),
            new PropSpawn(PropType.CardboardBox, -7.8f, -2.6f, 0.50f),
            new PropSpawn(PropType.CardboardBox, 5.0f, -0.2f, 0.50f),
            new PropSpawn(PropType.CardboardBox, 32.2f, -7.2f, 0.50f),
            new PropSpawn(PropType.CardboardBox, -9.0f, -20.4f, 0.50f),
            new PropSpawn(PropType.CardboardBox, 22.4f, -22.4f, 0.50f),
            new PropSpawn(PropType.CardboardBox, -30.5f, -15.0f, 0.50f),
            // Trash cans (14)
            new PropSpawn(PropType.TrashCan, -20.4f, 3.3f, 0.42f),
            new PropSpawn(PropType.TrashCan, -2.8f, -4.6f, 0.42f),
            new PropSpawn(PropType.TrashCan, 0.9f, 5.2f, 0.42f),
            new PropSpawn(PropType.TrashCan, 16.8f, -3.2f, 0.42f),
            new PropSpawn(PropType.TrashCan, 8.7f, 21.2f, 0.42f),
            new PropSpawn(PropType.TrashCan, -31.4f, -4.6f, 0.42f),
            new PropSpawn(PropType.TrashCan, 42.6f, 6.4f, 0.42f),
            new PropSpawn(PropType.TrashCan, -19.4f, -18.0f, 0.42f),
            new PropSpawn(PropType.TrashCan, 24.0f, 4.2f, 0.42f),
            new PropSpawn(PropType.TrashCan, -13.6f, 17.9f, 0.42f),
            new PropSpawn(PropType.TrashCan, -18.5f, 17.4f, 0.42f),
            new PropSpawn(PropType.TrashCan, -3.0f, -16.0f, 0.42f),
            new PropSpawn(PropType.TrashCan, 30.8f, 11.0f, 0.42f),
            new PropSpawn(PropType.TrashCan, 31.6f, -1.2f, 0.42f),
            // Fish stalls (4)
            new PropSpawn(PropType.FishStall, 38.2f, 1.6f, 1.50f),
            new PropSpawn(PropType.FishStall, 37.6f, -3.6f, 1.50f),
            new PropSpawn(PropType.FishStall, -22.0f, -3.6f, 1.50f),
            new PropSpawn(PropType.FishStall, -35.4f, -15.6f, 1.50f),
            // Scratching posts (8)
            new PropSpawn(PropType.ScratchPost, -35.4f, -3.0f, 0.40f),
            new PropSpawn(PropType.ScratchPost, -33.0f, 7.6f, 0.40f),
            new PropSpawn(PropType.ScratchPost, 9.8f, -3.2f, 0.40f),
            new PropSpawn(PropType.ScratchPost, -11.8f, 2.6f, 0.40f),
            new PropSpawn(PropType.ScratchPost, 33.4f, 8.8f, 0.40f),
            new PropSpawn(PropType.ScratchPost, -17.6f, 0.2f, 0.40f),
            new PropSpawn(PropType.ScratchPost, 20.5f, -1.0f, 0.40f),
            new PropSpawn(PropType.ScratchPost, 36.2f, 6.4f, 0.40f),
            // Park pond (1)
            new PropSpawn(PropType.Pond, -37.6f, 1.6f, 2.40f),
            // Trees (24)
            new PropSpawn(PropType.Tree, -41.6f, 8.6f, 0.45f),
            new PropSpawn(PropType.Tree, -34.2f, 11.0f, 0.45f),
            new PropSpawn(PropType.Tree, -42.0f, -5.4f, 0.45f),
            new PropSpawn(PropType.Tree, -34.0f, -8.8f, 0.45f),
            new PropSpawn(PropType.Tree, -32.4f, 4.6f, 0.45f),
            new PropSpawn(PropType.Tree, -31.8f, -1.6f, 0.45f),
            new PropSpawn(PropType.Tree, -27.8f, 16.8f, 0.45f),
            new PropSpawn(PropType.Tree, -16.0f, 16.8f, 0.45f),
            new PropSpawn(PropType.Tree, 8.0f, 16.8f, 0.45f),
            new PropSpawn(PropType.Tree, 16.8f, 16.8f, 0.45f),
            new PropSpawn(PropType.Tree, 27.0f, 16.6f, 0.45f),
            new PropSpawn(PropType.Tree, -3.4f, 3.4f, 0.45f),
            new PropSpawn(PropType.Tree, 3.6f, -3.4f, 0.45f),
            new PropSpawn(PropType.Tree, -27.4f, -16.8f, 0.45f),
            new PropSpawn(PropType.Tree, 33.6f, -9.4f, 0.45f),
            new PropSpawn(PropType.Tree, -42.2f, -11.6f, 0.45f),
            new PropSpawn(PropType.Tree, -22.6f, 4.2f, 0.45f),
            new PropSpawn(PropType.Tree, 14.2f, -4.6f, 0.45f),
            new PropSpawn(PropType.Tree, -33.0f, -12.6f, 0.45f),
            new PropSpawn(PropType.Tree, 31.6f, -11.8f, 0.45f),
            new PropSpawn(PropType.Tree, -38.0f, 12.2f, 0.45f),
            new PropSpawn(PropType.Tree, -31.4f, -8.6f, 0.45f),
            new PropSpawn(PropType.Tree, 34.2f, -16.6f, 0.45f),
            new PropSpawn(PropType.Tree, 17.4f, 20.6f, 0.45f),
            // Benches (14)
            new PropSpawn(PropType.Bench, -38.8f, 5.6f, 0.60f),
            new PropSpawn(PropType.Bench, -38.4f, -4.2f, 0.60f),
            new PropSpawn(PropType.Bench, -35.2f, 6.2f, 0.60f),
            new PropSpawn(PropType.Bench, -5.4f, -4.5f, 0.60f),
            new PropSpawn(PropType.Bench, 4.6f, 3.6f, 0.60f),
            new PropSpawn(PropType.Bench, 34.6f, 2.2f, 0.60f),
            new PropSpawn(PropType.Bench, 42.0f, -4.0f, 0.60f),
            new PropSpawn(PropType.Bench, 0.0f, -17.2f, 0.60f),
            new PropSpawn(PropType.Bench, -16.6f, -4.4f, 0.60f),
            new PropSpawn(PropType.Bench, 21.2f, 4.4f, 0.60f),
            new PropSpawn(PropType.Bench, 37.8f, -15.4f, 0.60f),
            new PropSpawn(PropType.Bench, -30.5f, -20.4f, 0.60f),
            new PropSpawn(PropType.Bench, -36.8f, 8.6f, 0.60f),
            new PropSpawn(PropType.Bench, 22.6f, 17.2f, 0.60f),
            // Bells (5)
            new PropSpawn(PropType.Bell, 34.6f, -1.0f, 0.24f),
            new PropSpawn(PropType.Bell, -31.6f, 10.4f, 0.24f),
            new PropSpawn(PropType.Bell, 7.5f, -2.4f, 0.24f),
            new PropSpawn(PropType.Bell, -7.2f, 1.6f, 0.24f),
            new PropSpawn(PropType.Bell, 31.4f, -4.8f, 0.24f),
            // Dried fish snacks (9)
            new PropSpawn(PropType.FishSnack, 39.6f, 7.0f, 0.22f),
            new PropSpawn(PropType.FishSnack, 33.8f, -3.4f, 0.22f),
            new PropSpawn(PropType.FishSnack, -33.0f, 1.6f, 0.22f),
            new PropSpawn(PropType.FishSnack, -6.0f, 3.8f, 0.22f),
            new PropSpawn(PropType.FishSnack, 14.4f, -16.9f, 0.22f),
            new PropSpawn(PropType.FishSnack, -14.4f, 1.2f, 0.22f),
            new PropSpawn(PropType.FishSnack, 22.8f, -3.6f, 0.22f),
            new PropSpawn(PropType.FishSnack, -35.6f, 15.6f, 0.22f),
            new PropSpawn(PropType.FishSnack, 32.6f, -20.2f, 0.22f),
            // Catnip (7)
            new PropSpawn(PropType.Catnip, -40.2f, 3.4f, 0.22f),
            new PropSpawn(PropType.Catnip, -30.0f, 6.0f, 0.22f),
            new PropSpawn(PropType.Catnip, 8.6f, 2.6f, 0.22f),
            new PropSpawn(PropType.Catnip, -12.2f, -16.9f, 0.22f),
            new PropSpawn(PropType.Catnip, -15.0f, -1.4f, 0.22f),
            new PropSpawn(PropType.Catnip, 28.0f, -2.4f, 0.22f),
            new PropSpawn(PropType.Catnip, 36.2f, -7.2f, 0.22f),
            // Food bowls (5)
            new PropSpawn(PropType.FoodBowl, -22.2f, 1.0f, 0.32f),
            new PropSpawn(PropType.FoodBowl, 1.4f, 1.2f, 0.32f),
            new PropSpawn(PropType.FoodBowl, 10.6f, 0.2f, 0.32f),
            new PropSpawn(PropType.FoodBowl, -28.8f, 9.0f, 0.32f),
            new PropSpawn(PropType.FoodBowl, 14.6f, 1.0f, 0.32f),
            // Vending machines (3)
            new PropSpawn(PropType.VendingMachine, -9.6f, 4.4f, 0.60f),
            new PropSpawn(PropType.VendingMachine, 27.4f, 4.6f, 0.60f),
            new PropSpawn(PropType.VendingMachine, 1.4f, -20.6f, 0.60f),
            // Paper bags (4)
            new PropSpawn(PropType.PaperBag, -4.8f, 0.8f, 0.28f),
            new PropSpawn(PropType.PaperBag, -29.2f, -2.6f, 0.28f),
            new PropSpawn(PropType.PaperBag, 32.0f, 4.6f, 0.28f),
            new PropSpawn(PropType.PaperBag, 11.6f, -18.9f, 0.28f),
            // Lamp posts (6)
            new PropSpawn(PropType.LampPost, -1.6f, 5.9f, 0.25f),
            new PropSpawn(PropType.LampPost, -16.0f, 5.4f, 0.25f),
            new PropSpawn(PropType.LampPost, 13.2f, -1.4f, 0.25f),
            new PropSpawn(PropType.LampPost, -40.8f, 12.4f, 0.25f),
            new PropSpawn(PropType.LampPost, 31.2f, -9.4f, 0.25f),
            new PropSpawn(PropType.LampPost, -10.8f, 17.6f, 0.25f),
            // Puddles (6)
            new PropSpawn(PropType.Puddle, 0.0f, -4.8f, 0.95f),
            new PropSpawn(PropType.Puddle, -14.0f, -5.0f, 0.95f),
            new PropSpawn(PropType.Puddle, 10.0f, 4.8f, 0.95f),
            new PropSpawn(PropType.Puddle, -36.8f, 5.0f, 0.95f),
            new PropSpawn(PropType.Puddle, 42.4f, -5.8f, 0.95f),
            new PropSpawn(PropType.Puddle, 22.0f, -17.2f, 0.95f),
            // Rocket (1)
            new PropSpawn(PropType.Rocket, 41.2f, -16.8f, 1.10f),

            // Frisbees (3)
            new PropSpawn(PropType.Frisbee, 8.2f, -0.2f, 0.35f),
            new PropSpawn(PropType.Frisbee, -40.9f, -7.6f, 0.35f),
            new PropSpawn(PropType.Frisbee, -6.0f, -17.4f, 0.35f),

            // Water guns (2)
            new PropSpawn(PropType.WaterGun, -10.4f, -1.0f, 0.45f),
            new PropSpawn(PropType.WaterGun, 42.6f, 1.2f, 0.45f),

            // Balloons (4)
            new PropSpawn(PropType.Balloon, -33.6f, -5.4f, 0.30f),
            new PropSpawn(PropType.Balloon, -2.2f, 17.2f, 0.30f),
            new PropSpawn(PropType.Balloon, 28.0f, -17.0f, 0.30f),
            new PropSpawn(PropType.Balloon, -38.8f, 15.2f, 0.30f),
            // Mystery buttons (4): "有一个按钮，按下去会怎么样呢"
            new PropSpawn(PropType.MysteryButton, -42.0f, 16.0f, 0.30f),
            new PropSpawn(PropType.MysteryButton, 34.0f, 12.4f, 0.30f),
            new PropSpawn(PropType.MysteryButton, -9.6f, -17.2f, 0.30f),
            new PropSpawn(PropType.MysteryButton, -42.8f, 4.2f, 0.30f),

            // Firecrackers (3): light the fuse, 1.5s later boom
            new PropSpawn(PropType.Firecracker, -24.0f, -17.0f, 0.40f),
            new PropSpawn(PropType.Firecracker, -13.6f, 4.4f, 0.40f),
            new PropSpawn(PropType.Firecracker, -24.8f, 17.2f, 0.40f),

            // Shock boxes (2): zap nearby cats (except the one who slaps it)
            new PropSpawn(PropType.ShockBox, -15.0f, -16.9f, 0.45f),
            new PropSpawn(PropType.ShockBox, 30.0f, 17.0f, 0.45f),
            // Portals (2): paired teleporters
            new PropSpawn(PropType.Portal, -13.7f, 12.2f, 0.35f),
            new PropSpawn(PropType.Portal, 13.7f, -12.2f, 0.35f),

            // Trampolines (2)
            new PropSpawn(PropType.Trampoline, 24.8f, 1.2f, 0.70f),
            new PropSpawn(PropType.Trampoline, -28.8f, 3.2f, 0.70f),

            // Cannons (2)
            new PropSpawn(PropType.Cannon, -28.8f, -5.8f, 0.55f),
            new PropSpawn(PropType.Cannon, -30.8f, 13.4f, 0.55f),

            // Black hole (1)
            new PropSpawn(PropType.BlackHole, -41.2f, -1.4f, 0.70f),

            // Rain clouds (2)
            new PropSpawn(PropType.RainCloud, 0.0f, 13.9f, 0.60f),
            new PropSpawn(PropType.RainCloud, 20.0f, -16.8f, 0.60f),

            // Giant fans (2)
            new PropSpawn(PropType.GiantFan, 26.3f, -4.7f, 0.55f),
            new PropSpawn(PropType.GiantFan, 4.2f, 17.8f, 0.55f),

            // Catnip bomb (1)
            new PropSpawn(PropType.CatnipBomb, -21.8f, 16.0f, 0.60f),

            // Giant yarn balls (2)
            new PropSpawn(PropType.YarnBall, 17.3f, 0.3f, 0.60f),
            new PropSpawn(PropType.YarnBall, -17.8f, 14.2f, 0.60f),

            // UFO (1)
            new PropSpawn(PropType.Ufo, 10.4f, -12.0f, 0.70f),
            // M20 carryable items (2 each)
            new PropSpawn(PropType.InvisibilityCloak, -0.63f, -0.71f, 0.35f),
            new PropSpawn(PropType.InvisibilityCloak, 0.37f, -10.71f, 0.35f),
            new PropSpawn(PropType.BananaPeel, 1.37f, -5.71f, 0.35f),
            new PropSpawn(PropType.BananaPeel, -9.63f, 1.29f, 0.35f),
            new PropSpawn(PropType.ClothStrip, 6.37f, -4.71f, 0.35f),
            new PropSpawn(PropType.ClothStrip, 7.37f, 5.29f, 0.35f),
            new PropSpawn(PropType.BouncyGlue, -1.63f, 11.29f, 0.35f),
            new PropSpawn(PropType.BouncyGlue, -7.63f, -5.71f, 0.35f),
            new PropSpawn(PropType.LongKnife, -7.63f, 6.29f, 0.35f),
            new PropSpawn(PropType.LongKnife, 3.37f, 12.29f, 0.35f),
            new PropSpawn(PropType.Radar, -4.63f, -11.71f, 0.35f),
            new PropSpawn(PropType.Radar, 7.37f, -9.71f, 0.35f),
            new PropSpawn(PropType.Skateboard, 0.37f, 17.29f, 0.35f),
            new PropSpawn(PropType.Skateboard, 2.37f, -15.71f, 0.35f),
        };
    }
}

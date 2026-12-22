namespace LaoWu.Core
{
    public enum CatKind
    {
        Human = 0,
        Ai = 1
    }

    public enum CatState
    {
        Normal = 0,
        Grooming = 1,   // duty/action: groom or nap
        Reflex = 2,
        InBox = 3,
        Using = 4,      // eating at fish stall / sharpening claws
        PlayDead = 5,   // skill: fake death (invulnerable, AI ignores)
        Perch = 6,      // up a tree (untargetable by melee, interact to come down)
        Airborne = 7    // launched by a trampoline: intangible, immune to forced movement, bigger vision
    }

    public enum BusyKind
    {
        None = 0,
        Groom = 1,
        Nap = 2,
        Eat = 3,
        Sharpen = 4,
        Rummage = 5,    // rummaging a trash can
        Bowl = 6,       // eating from a food bowl
        Vending = 7     // using a vending machine
    }

    public enum ReflexType
    {
        None = 0,
        HideUnderCar = 1,
        PuffUp = 2,       // stress reflex from being hit (flinch + involuntary stress dash)
        ChaseLight = 3,
        ChaseCritter = 4,
        Startle = 5,      // "哈！" hiss stress (short flinch + push)
        FishCarry = 6,    // walking fish carries the cat for a moment, then throws it forward
        SkateMagnet = 7   // auto-attracted to a moving skateboard treated as a vehicle
    }

    public enum RuleType
    {
        None = 0,
        Grooming = 1,
        QuietTime = 2,
        PeaceTime = 3,
        RestrictedZone = 4,
        Nap = 5,
        TabooCat = 6,
        ReverseWalk = 7,
        SocialDistance = 8,
        AwayFromPond = 9,
        NoVandalism = 10,
        RhythmCat = 11,     // 自信音游猫: tap G on the beat, >=80% hits to pass
        BouncyProps = 12,   // 弹力极强: some props secretly launch humans who use them
        IceRink = 13        // 遛基场: a zone turns into slippery ice with heavy inertia
    }

    public enum RuleCategory
    {
        None = 0,
        Task = 1,     // 任务型
        Bizarre = 2,  // 规则怪诞型
        Habit = 3     // 贴近基米习性
    }

    public enum PropType
    {
        CardboardBox = 1,
        TrashCan = 2,
        FishStall = 3,
        ScratchPost = 4,
        Pond = 5,
        Tree = 6,
        Bench = 7,
        Bell = 8,      // carryable / passable
        FishSnack = 9, // direct-use heal pickup
        Catnip = 10,   // direct-use speed pickup
        FoodBowl = 11, // eat +3 HP, restocks
        VendingMachine = 12, // random reward after a short wait
        PaperBag = 13, // wear on head for camouflage
        LampPost = 14, // toggle on/off, off = dark zone
        Puddle = 15,   // non-interactive, slows cats inside
        Rocket = 16,   // interact: launch, then a meteor falls somewhere on the map
        Frisbee = 17,  // interact: throw it 6m; AI cats like to fetch it
        WaterGun = 18, // mounted water gun with durability: sprays push + startle + soak
        Balloon = 19,  // interact: release it to lure nearby AI cats away
        MysteryButton = 20, // "有一个按钮，按下去会怎么样呢" — random absurd / harmful outcomes
        Firecracker = 21,   // light the fuse, explodes after 1.5s (hurts everyone nearby, including you if you stay)
        ShockBox = 22,      // zap: electric burst hurts nearby cats (not the one who slaps it)
        Portal = 23,        // paired teleporters: step in, pop out the other one
        Trampoline = 24,    // bounce 4.5m forward
        Cannon = 25,        // cat cannon: blasts the user 8m along their facing
        BlackHole = 26,     // pulls everyone in 8m, then bursts them away
        RainCloud = 27,     // soaking rain zone, ends with a lightning bolt
        GiantFan = 28,      // blows cats in a forward cone away
        CatnipBomb = 29,    // gives nearby cats catnip zoomies + 1 HP
        YarnBall = 30,      // bowling ball: rolls 8m and knocks over the first cat hit
        Ufo = 31,           // flying saucer abducts the nearest other cat to a far spot
        InvisibilityCloak = 32, // mouth carry: gives self or another cat 10s invisibility
        BananaPeel = 33,        // throw: bounces around, 2 HP, stepping on it causes a x10 slide
        ClothStrip = 34,        // throw: sticks on a cat's head, forces grooming for 20s
        BouncyGlue = 35,        // turns a fixed prop permanently bouncy
        LongKnife = 36,         // held in mouth: hold attack to spin and deal 2 damage
        Radar = 37,             // held in mouth: local-only ring shows nearest other human distance
        Skateboard = 38,        // ride: x2 speed + inertia, moving board counts as a vehicle
        GlassBottle = 39        // AI cats notice it and walk over to knock it over
    }

    public enum CritterKind
    {
        Mouse = 0,
        Bird = 1,
        GiantRat = 2,  // event boss: chases cats, nibbles for 1 damage
        WalkingFish = 3 // ocean feast: marches in a wave, carries cats then flings them
    }

    public enum MapEventKind
    {
        None = 0,
        Train = 1,
        Tornado = 2
    }

    public enum SkillType
    {
        None = 0,
        EarthPalm = 1,  // 老吴撼地掌：突进到面前接哈气
        StegoMode = 2,  // 脊背龙模式：弓背一段时间加强自身
        PlayDead = 3,   // 装死：短时间无敌且 AI 不索敌
        TailWhip = 4    // 鱼尾鞭：360° 甩尾击退
    }

    public enum CarryKind
    {
        None = 0,
        Bell = 1,
        Prop = 2
    }

    public enum Personality
    {
        Aggressive = 0,
        Neutral = 1,
        Skittish = 2
    }

    public enum GamePhase
    {
        Early = 0,
        Mid = 1,
        Late = 2
    }

    public enum TimeOfDay
    {
        Day = 0,
        Dusk = 1,
        Night = 2,
        Midnight = 3,
        Dawn = 4
    }

    public enum EndReason
    {
        None = 0,
        LastHumanStanding = 1,
        TimeUpDraw = 2,
        AllHumansDead = 3
    }

    public enum SimEventKind
    {
        Info = 0,
        RuleStart = 1,
        RuleEnd = 2,
        Violation = 3,
        Gaze = 4,
        Groom = 5,
        Death = 6,
        MatchEnd = 7,
        Reflex = 8,
        Item = 9,
        Skill = 10
    }
}

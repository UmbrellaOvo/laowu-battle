using System.Collections.Generic;
using LaoWu.Core;
using UnityEngine;

namespace LaoWu.Game
{
    /// <summary>Block-built 3D views for interactive props (box, trash can, fish stall, scratch post, pond, tree, bench).</summary>
    public sealed class PropView3D
    {
        public PropType Type;
        public GameObject Root;

        private readonly List<MeshRenderer> _intact = new List<MeshRenderer>();
        private readonly List<MeshRenderer> _broken = new List<MeshRenderer>();
        private readonly List<MeshRenderer> _fish = new List<MeshRenderer>();
        private MeshRenderer _water;
        private MeshRenderer _ball;
        private MeshRenderer _lampHead;
        private Transform _rocketBody;
        private MeshRenderer _flame;
        private MeshRenderer _fxRef;
        private readonly List<MeshRenderer> _outlines = new List<MeshRenderer>();
        private float _highlight = -1f;
        private float _pulse = -1f;
        private readonly List<Vector3> _ballBase = new List<Vector3>();
        private Vector3 _rootPos;

        private static readonly Color Cardboard = new Color(0.74f, 0.57f, 0.34f);
        private static readonly Color CardboardTape = new Color(0.56f, 0.41f, 0.23f);
        private static readonly Color Wood = new Color(0.55f, 0.4f, 0.27f);
        private static readonly Color WoodLight = new Color(0.72f, 0.6f, 0.44f);

        public static PropView3D Create(Transform parent, Prop p)
        {
            BlockKit.Init();
            var v = new PropView3D { Type = p.Type };
            v.Root = new GameObject("Prop" + p.Id + "_" + p.Type);
            v.Root.transform.SetParent(parent, false);
            v._rootPos = new Vector3(p.Pos.X, 0f, p.Pos.Y);
            v.Root.transform.localPosition = v._rootPos;
            Transform t = v.Root.transform;

            // blob shadow
            BlockKit.Part(t, "Shadow", BlockKit.Disc, new Color(0f, 0f, 0f, 0.28f), new Vector3(0f, 0.022f, 0f), Vector3.zero,
                new Vector3(p.Radius * 2.15f, 1f, p.Radius * 2.15f), true);

            switch (p.Type)
            {
                case PropType.CardboardBox:
                {
                    v.AddIntact(BlockKit.Part(t, "BoxBody", BlockKit.UnitBox, Cardboard, new Vector3(0f, 0.3f, 0f), Vector3.zero, new Vector3(0.86f, 0.6f, 0.86f)));
                    v.AddIntact(BlockKit.Part(t, "BoxTape", BlockKit.UnitBox, CardboardTape, new Vector3(0f, 0.61f, 0f), Vector3.zero, new Vector3(0.16f, 0.025f, 0.88f)));
                    v.AddIntact(BlockKit.Part(t, "BoxFlapL", BlockKit.UnitBox, Cardboard, new Vector3(-0.24f, 0.64f, 0f), new Vector3(0f, 0f, 14f), new Vector3(0.42f, 0.04f, 0.86f)));
                    v.AddIntact(BlockKit.Part(t, "BoxFlapR", BlockKit.UnitBox, Cardboard, new Vector3(0.24f, 0.64f, 0f), new Vector3(0f, 0f, -14f), new Vector3(0.42f, 0.04f, 0.86f)));
                    // broken pieces
                    var b1 = BlockKit.Part(t, "Broken1", BlockKit.UnitBox, Cardboard, new Vector3(-0.2f, 0.04f, 0.1f), new Vector3(0f, 18f, 8f), new Vector3(0.8f, 0.07f, 0.62f));
                    var b2 = BlockKit.Part(t, "Broken2", BlockKit.UnitBox, CardboardTape, new Vector3(0.24f, 0.05f, -0.14f), new Vector3(6f, -24f, -10f), new Vector3(0.6f, 0.06f, 0.5f));
                    v.AddBroken(b1); v.AddBroken(b2);
                    break;
                }
                case PropType.TrashCan:
                {
                    v.AddIntact(BlockKit.Part(t, "CanBody", BlockKit.Cylinder, new Color(0.33f, 0.46f, 0.4f), new Vector3(0f, 0.39f, 0f), Vector3.zero, new Vector3(0.78f, 0.78f, 0.78f)));
                    v.AddIntact(BlockKit.Part(t, "CanBand1", BlockKit.Cylinder, new Color(0.25f, 0.36f, 0.32f), new Vector3(0f, 0.22f, 0f), Vector3.zero, new Vector3(0.82f, 0.07f, 0.82f)));
                    v.AddIntact(BlockKit.Part(t, "CanBand2", BlockKit.Cylinder, new Color(0.25f, 0.36f, 0.32f), new Vector3(0f, 0.58f, 0f), Vector3.zero, new Vector3(0.82f, 0.07f, 0.82f)));
                    v.AddIntact(BlockKit.Part(t, "CanLid", BlockKit.Cylinder, new Color(0.26f, 0.38f, 0.34f), new Vector3(0f, 0.82f, 0f), Vector3.zero, new Vector3(0.9f, 0.1f, 0.9f)));
                    v.AddIntact(BlockKit.Part(t, "CanHandle", BlockKit.UnitBox, new Color(0.2f, 0.3f, 0.27f), new Vector3(0f, 0.92f, 0f), Vector3.zero, new Vector3(0.3f, 0.08f, 0.12f)));
                    break;
                }
                case PropType.FishStall:
                {
                    v.AddIntact(BlockKit.Part(t, "Counter", BlockKit.UnitBox, Wood, new Vector3(0f, 0.36f, 0f), Vector3.zero, new Vector3(2.5f, 0.72f, 1.2f)));
                    v.AddIntact(BlockKit.Part(t, "Top", BlockKit.UnitBox, WoodLight, new Vector3(0f, 0.76f, 0f), Vector3.zero, new Vector3(2.72f, 0.1f, 1.42f)));
                    v.AddIntact(BlockKit.Part(t, "Post1", BlockKit.UnitBox, Wood, new Vector3(-1.24f, 1.05f, -0.56f), Vector3.zero, new Vector3(0.11f, 2.1f, 0.11f)));
                    v.AddIntact(BlockKit.Part(t, "Post2", BlockKit.UnitBox, Wood, new Vector3(1.24f, 1.05f, -0.56f), Vector3.zero, new Vector3(0.11f, 2.1f, 0.11f)));
                    v.AddIntact(BlockKit.Part(t, "Post3", BlockKit.UnitBox, Wood, new Vector3(-1.24f, 1.05f, 0.56f), Vector3.zero, new Vector3(0.11f, 2.1f, 0.11f)));
                    v.AddIntact(BlockKit.Part(t, "Post4", BlockKit.UnitBox, Wood, new Vector3(1.24f, 1.05f, 0.56f), Vector3.zero, new Vector3(0.11f, 2.1f, 0.11f)));
                    for (int i = 0; i < 6; i++)
                    {
                        Color c = i % 2 == 0 ? new Color(0.82f, 0.28f, 0.24f) : new Color(0.93f, 0.91f, 0.86f);
                        v.AddIntact(BlockKit.Part(t, "Awning" + i, BlockKit.UnitBox, c, new Vector3(-1.25f + i * 0.5f, 2.1f, -0.12f), new Vector3(-10f, 0f, 0f), new Vector3(0.5f, 0.08f, 1.7f)));
                    }
                    v.AddIntact(BlockKit.Part(t, "Sign", BlockKit.UnitBox, new Color(0.2f, 0.46f, 0.74f), new Vector3(0f, 2.34f, -0.3f), Vector3.zero, new Vector3(1.35f, 0.34f, 0.1f)));
                    // fish on the counter (visible while Available)
                    Color fishA = new Color(0.8f, 0.86f, 0.92f);
                    Color fishB = new Color(0.9f, 0.58f, 0.42f);
                    float[] fx = { -0.78f, -0.26f, 0.28f, 0.78f };
                    for (int i = 0; i < 4; i++)
                    {
                        var fish = BlockKit.Part(t, "Fish" + i, BlockKit.UnitBox, i % 2 == 0 ? fishA : fishB,
                            new Vector3(fx[i], 0.87f, (i % 2 == 0) ? 0.16f : -0.18f), new Vector3(0f, i * 14f - 20f, 0f), new Vector3(0.46f, 0.12f, 0.2f));
                        v._fish.Add(fish);
                    }
                    v._fish.Add(BlockKit.Part(t, "FishEye", BlockKit.UnitBox, Color.white, new Vector3(-0.5f, 0.93f, 0.2f), Vector3.zero, new Vector3(0.06f, 0.06f, 0.06f)));
                    break;
                }
                case PropType.ScratchPost:
                {
                    v.AddIntact(BlockKit.Part(t, "Base", BlockKit.UnitBox, new Color(0.46f, 0.34f, 0.24f), new Vector3(0f, 0.07f, 0f), Vector3.zero, new Vector3(0.82f, 0.14f, 0.82f)));
                    v.AddIntact(BlockKit.Part(t, "Pole", BlockKit.Cylinder, new Color(0.8f, 0.7f, 0.52f), new Vector3(0f, 0.78f, 0f), Vector3.zero, new Vector3(0.16f, 1.32f, 0.16f)));
                    v.AddIntact(BlockKit.Part(t, "Top", BlockKit.UnitBox, new Color(0.55f, 0.42f, 0.3f), new Vector3(0f, 1.5f, 0f), Vector3.zero, new Vector3(0.68f, 0.12f, 0.62f)));
                    var ball = BlockKit.Part(t, "Ball", BlockKit.UnitBox, new Color(0.88f, 0.32f, 0.3f), new Vector3(0f, 1.08f, 0.3f), new Vector3(20f, 30f, 15f), new Vector3(0.16f, 0.16f, 0.16f));
                    v.AddIntact(ball);
                    v._ball = ball;
                    v._ballBase.Add(new Vector3(0f, 1.08f, 0.3f));
                    break;
                }
                case PropType.Pond:
                {
                    v.AddIntact(BlockKit.Part(t, "Rim", BlockKit.Cylinder, new Color(0.6f, 0.58f, 0.54f), new Vector3(0f, 0.15f, 0f), Vector3.zero, new Vector3(3.92f, 0.3f, 3.92f)));
                    v.AddIntact(BlockKit.Part(t, "RimTop", BlockKit.Cylinder, new Color(0.68f, 0.66f, 0.6f), new Vector3(0f, 0.32f, 0f), Vector3.zero, new Vector3(3.98f, 0.06f, 3.98f)));
                    v._water = BlockKit.Part(t, "Water", BlockKit.Disc, new Color(0.22f, 0.52f, 0.78f, 0.97f), new Vector3(0f, 0.37f, 0f), Vector3.zero, new Vector3(3.58f, 1f, 3.58f), true);
                    v.AddIntact(v._water);
                    v.AddIntact(BlockKit.Part(t, "JetBase", BlockKit.Cylinder, new Color(0.62f, 0.6f, 0.56f), new Vector3(0f, 0.52f, 0f), Vector3.zero, new Vector3(0.6f, 0.42f, 0.6f)));
                    v.AddIntact(BlockKit.Part(t, "Jet", BlockKit.UnitBox, new Color(0.72f, 0.9f, 1f), new Vector3(0f, 0.86f, 0f), Vector3.zero, new Vector3(0.16f, 0.44f, 0.16f)));
                    v.AddIntact(BlockKit.Part(t, "Lily1", BlockKit.Disc, new Color(0.3f, 0.62f, 0.3f, 0.98f), new Vector3(-0.75f, 0.385f, 0.55f), Vector3.zero, new Vector3(0.52f, 1f, 0.52f), true));
                    v.AddIntact(BlockKit.Part(t, "Lily2", BlockKit.Disc, new Color(0.36f, 0.68f, 0.34f, 0.98f), new Vector3(0.8f, 0.385f, -0.45f), Vector3.zero, new Vector3(0.46f, 1f, 0.46f), true));
                    break;
                }
                case PropType.Tree:
                {
                    v.AddIntact(BlockKit.Part(t, "Trunk", BlockKit.Cylinder, new Color(0.44f, 0.31f, 0.21f), new Vector3(0f, 0.62f, 0f), Vector3.zero, new Vector3(0.3f, 1.24f, 0.3f)));
                    v.AddIntact(BlockKit.Part(t, "Leaves1", BlockKit.UnitBox, new Color(0.23f, 0.49f, 0.22f), new Vector3(0f, 1.62f, 0f), new Vector3(0f, 12f, 0f), new Vector3(1.18f, 0.78f, 1.18f)));
                    v.AddIntact(BlockKit.Part(t, "Leaves2", BlockKit.UnitBox, new Color(0.3f, 0.58f, 0.26f), new Vector3(0f, 2.16f, 0f), new Vector3(0f, 42f, 0f), new Vector3(0.86f, 0.62f, 0.86f)));
                    v.AddIntact(BlockKit.Part(t, "Leaves3", BlockKit.UnitBox, new Color(0.36f, 0.66f, 0.3f), new Vector3(0f, 2.58f, 0f), new Vector3(0f, 20f, 0f), new Vector3(0.54f, 0.46f, 0.54f)));
                    break;
                }
                case PropType.Bench:
                {
                    v.AddIntact(BlockKit.Part(t, "Seat", BlockKit.UnitBox, Wood, new Vector3(0f, 0.48f, 0f), Vector3.zero, new Vector3(1.35f, 0.1f, 0.46f)));
                    v.AddIntact(BlockKit.Part(t, "Back", BlockKit.UnitBox, Wood, new Vector3(0f, 0.82f, -0.2f), new Vector3(-8f, 0f, 0f), new Vector3(1.35f, 0.5f, 0.09f)));
                    Color metal = new Color(0.24f, 0.26f, 0.3f);
                    v.AddIntact(BlockKit.Part(t, "Leg1", BlockKit.UnitBox, metal, new Vector3(-0.56f, 0.24f, 0.16f), Vector3.zero, new Vector3(0.1f, 0.46f, 0.1f)));
                    v.AddIntact(BlockKit.Part(t, "Leg2", BlockKit.UnitBox, metal, new Vector3(0.56f, 0.24f, 0.16f), Vector3.zero, new Vector3(0.1f, 0.46f, 0.1f)));
                    v.AddIntact(BlockKit.Part(t, "Leg3", BlockKit.UnitBox, metal, new Vector3(-0.56f, 0.24f, -0.16f), Vector3.zero, new Vector3(0.1f, 0.46f, 0.1f)));
                    v.AddIntact(BlockKit.Part(t, "Leg4", BlockKit.UnitBox, metal, new Vector3(0.56f, 0.24f, -0.16f), Vector3.zero, new Vector3(0.1f, 0.46f, 0.1f)));
                    break;
                }
                case PropType.Bell:
                {
                    v.AddIntact(BlockKit.Part(t, "BellBody", BlockKit.Cylinder, new Color(0.96f, 0.8f, 0.24f), new Vector3(0f, 0.19f, 0f), Vector3.zero, new Vector3(0.26f, 0.24f, 0.26f)));
                    v.AddIntact(BlockKit.Part(t, "BellRim", BlockKit.Cylinder, new Color(0.88f, 0.68f, 0.16f), new Vector3(0f, 0.1f, 0f), Vector3.zero, new Vector3(0.3f, 0.06f, 0.3f)));
                    v.AddIntact(BlockKit.Part(t, "BellTop", BlockKit.UnitBox, new Color(0.9f, 0.72f, 0.2f), new Vector3(0f, 0.33f, 0f), new Vector3(0f, 45f, 0f), new Vector3(0.11f, 0.08f, 0.11f)));
                    v.AddIntact(BlockKit.Part(t, "BellClapper", BlockKit.UnitBox, new Color(0.25f, 0.2f, 0.12f), new Vector3(0f, 0.09f, 0.13f), Vector3.zero, new Vector3(0.07f, 0.07f, 0.07f)));
                    break;
                }
                case PropType.FishSnack:
                {
                    v.AddIntact(BlockKit.Part(t, "SnackLeaf", BlockKit.Cylinder, new Color(0.55f, 0.56f, 0.42f), new Vector3(0f, 0.02f, 0f), Vector3.zero, new Vector3(0.6f, 0.04f, 0.6f)));
                    v.AddIntact(BlockKit.Part(t, "SnackFish", BlockKit.UnitBox, new Color(0.9f, 0.62f, 0.4f), new Vector3(0f, 0.1f, 0f), new Vector3(0f, 25f, 0f), new Vector3(0.36f, 0.09f, 0.16f)));
                    v.AddIntact(BlockKit.Part(t, "SnackTail", BlockKit.UnitBox, new Color(0.82f, 0.55f, 0.35f), new Vector3(0.18f, 0.1f, 0.05f), new Vector3(0f, 0f, 20f), new Vector3(0.1f, 0.08f, 0.14f)));
                    break;
                }
                case PropType.Catnip:
                {
                    v.AddIntact(BlockKit.Part(t, "NipBag", BlockKit.UnitBox, new Color(0.36f, 0.62f, 0.3f), new Vector3(0f, 0.14f, 0f), new Vector3(0f, 15f, 0f), new Vector3(0.3f, 0.26f, 0.26f)));
                    v.AddIntact(BlockKit.Part(t, "NipLeaf1", BlockKit.UnitBox, new Color(0.5f, 0.8f, 0.38f), new Vector3(-0.14f, 0.32f, 0.05f), new Vector3(20f, 30f, 35f), new Vector3(0.14f, 0.04f, 0.2f)));
                    v.AddIntact(BlockKit.Part(t, "NipLeaf2", BlockKit.UnitBox, new Color(0.44f, 0.74f, 0.34f), new Vector3(0.13f, 0.34f, -0.03f), new Vector3(-15f, 10f, -30f), new Vector3(0.13f, 0.04f, 0.19f)));
                    break;
                }
                case PropType.FoodBowl:
                {
                    v.AddIntact(BlockKit.Part(t, "BowlBase", BlockKit.Cylinder, new Color(0.7f, 0.42f, 0.28f), new Vector3(0f, 0.11f, 0f), Vector3.zero, new Vector3(0.62f, 0.22f, 0.62f)));
                    v.AddIntact(BlockKit.Part(t, "BowlRim", BlockKit.Cylinder, new Color(0.88f, 0.58f, 0.38f), new Vector3(0f, 0.23f, 0f), Vector3.zero, new Vector3(0.54f, 0.07f, 0.54f)));
                    v._fish.Add(BlockKit.Part(t, "BowlFood", BlockKit.Cylinder, new Color(0.92f, 0.68f, 0.38f), new Vector3(0f, 0.255f, 0f), Vector3.zero, new Vector3(0.4f, 0.05f, 0.4f)));
                    v._fish.Add(BlockKit.Part(t, "BowlFish", BlockKit.UnitBox, new Color(0.8f, 0.86f, 0.92f), new Vector3(0.04f, 0.3f, -0.02f), new Vector3(0f, 35f, 0f), new Vector3(0.3f, 0.06f, 0.12f)));
                    v.AddIntact(BlockKit.Part(t, "BowlShadow", BlockKit.Disc, new Color(0.62f, 0.26f, 0.22f), new Vector3(0f, 0.03f, 0f), Vector3.zero, new Vector3(0.5f, 1f, 0.5f), true));
                    break;
                }
                case PropType.VendingMachine:
                {
                    Color body = new Color(0.2f, 0.32f, 0.58f);
                    v.AddIntact(BlockKit.Part(t, "VendBody", BlockKit.UnitBox, body, new Vector3(0f, 0.92f, 0f), Vector3.zero, new Vector3(1.1f, 1.84f, 0.72f)));
                    v.AddIntact(BlockKit.Part(t, "VendTop", BlockKit.UnitBox, new Color(1f, 0.56f, 0.34f), new Vector3(0f, 1.92f, -0.02f), Vector3.zero, new Vector3(1.16f, 0.2f, 0.78f)));
                    v.AddIntact(BlockKit.Part(t, "VendFoot", BlockKit.UnitBox, new Color(0.16f, 0.18f, 0.24f), new Vector3(0f, 0.1f, 0f), Vector3.zero, new Vector3(1.14f, 0.2f, 0.76f)));
                    v._water = BlockKit.Part(t, "VendPanel", BlockKit.UnitBox, new Color(0.55f, 0.88f, 1f), new Vector3(-0.16f, 1.22f, -0.37f), Vector3.zero, new Vector3(0.62f, 0.96f, 0.06f));
                    v.AddIntact(v._water);
                    v.AddIntact(BlockKit.Part(t, "VendSlot", BlockKit.UnitBox, new Color(0.08f, 0.09f, 0.12f), new Vector3(0f, 0.48f, -0.37f), Vector3.zero, new Vector3(0.86f, 0.22f, 0.06f)));
                    v.AddIntact(BlockKit.Part(t, "VendBtn1", BlockKit.UnitBox, new Color(1f, 0.86f, 0.4f), new Vector3(0.34f, 1.42f, -0.37f), Vector3.zero, new Vector3(0.16f, 0.12f, 0.05f)));
                    v.AddIntact(BlockKit.Part(t, "VendBtn2", BlockKit.UnitBox, new Color(0.6f, 0.96f, 0.6f), new Vector3(0.34f, 1.18f, -0.37f), Vector3.zero, new Vector3(0.16f, 0.12f, 0.05f)));
                    v.AddIntact(BlockKit.Part(t, "VendBtn3", BlockKit.UnitBox, new Color(1f, 0.55f, 0.72f), new Vector3(0.34f, 0.94f, -0.37f), Vector3.zero, new Vector3(0.16f, 0.12f, 0.05f)));
                    break;
                }
                case PropType.PaperBag:
                {
                    Color kraft = new Color(0.82f, 0.68f, 0.46f);
                    v.AddIntact(BlockKit.Part(t, "BagBody", BlockKit.UnitBox, kraft, new Vector3(0f, 0.22f, 0f), new Vector3(0f, 12f, 0f), new Vector3(0.44f, 0.44f, 0.3f)));
                    v.AddIntact(BlockKit.Part(t, "BagFold", BlockKit.UnitBox, new Color(0.72f, 0.58f, 0.38f), new Vector3(0f, 0.45f, 0f), new Vector3(0f, 12f, 0f), new Vector3(0.48f, 0.08f, 0.12f)));
                    v.AddIntact(BlockKit.Part(t, "BagHandleL", BlockKit.UnitBox, new Color(0.6f, 0.48f, 0.3f), new Vector3(-0.15f, 0.35f, -0.16f), new Vector3(0f, 12f, 0f), new Vector3(0.04f, 0.24f, 0.04f)));
                    v.AddIntact(BlockKit.Part(t, "BagHandleR", BlockKit.UnitBox, new Color(0.6f, 0.48f, 0.3f), new Vector3(0.15f, 0.35f, -0.16f), new Vector3(0f, 12f, 0f), new Vector3(0.04f, 0.24f, 0.04f)));
                    v.AddIntact(BlockKit.Part(t, "BagEyeL", BlockKit.UnitBox, new Color(0.25f, 0.2f, 0.15f), new Vector3(-0.09f, 0.26f, -0.155f), new Vector3(0f, 12f, 0f), new Vector3(0.07f, 0.07f, 0.02f)));
                    v.AddIntact(BlockKit.Part(t, "BagEyeR", BlockKit.UnitBox, new Color(0.25f, 0.2f, 0.15f), new Vector3(0.09f, 0.26f, -0.155f), new Vector3(0f, 12f, 0f), new Vector3(0.07f, 0.07f, 0.02f)));
                    break;
                }
                case PropType.LampPost:
                {
                    Color metal = new Color(0.24f, 0.26f, 0.3f);
                    v.AddIntact(BlockKit.Part(t, "LampBase", BlockKit.Cylinder, metal, new Vector3(0f, 0.12f, 0f), Vector3.zero, new Vector3(0.34f, 0.24f, 0.34f)));
                    v.AddIntact(BlockKit.Part(t, "LampPole", BlockKit.Cylinder, metal, new Vector3(0f, 1.35f, 0f), Vector3.zero, new Vector3(0.15f, 2.5f, 0.15f)));
                    v.AddIntact(BlockKit.Part(t, "LampArm", BlockKit.UnitBox, metal, new Vector3(0f, 2.62f, 0f), Vector3.zero, new Vector3(0.46f, 0.08f, 0.46f)));
                    v._lampHead = BlockKit.Part(t, "LampHead", BlockKit.UnitBox, new Color(1f, 0.9f, 0.55f), new Vector3(0f, 2.78f, 0f), Vector3.zero, new Vector3(0.4f, 0.3f, 0.4f));
                    v.AddIntact(v._lampHead);
                    v.AddIntact(BlockKit.Part(t, "LampCap", BlockKit.UnitBox, metal, new Vector3(0f, 2.97f, 0f), Vector3.zero, new Vector3(0.48f, 0.09f, 0.48f)));
                    break;
                }
                case PropType.Puddle:
                {
                    Color water = new Color(0.3f, 0.55f, 0.78f, 0.72f);
                    v._water = BlockKit.Part(t, "PuddleWater", BlockKit.Disc, water, new Vector3(0f, 0.03f, 0f), Vector3.zero, new Vector3(1.9f, 1f, 1.9f), true);
                    v.AddIntact(v._water);
                    v.AddIntact(BlockKit.Part(t, "PuddleShine", BlockKit.Disc, new Color(0.62f, 0.84f, 0.96f, 0.5f), new Vector3(0f, 0.034f, 0f), Vector3.zero, new Vector3(1.1f, 1f, 1.1f), true));
                    v.AddIntact(BlockKit.Part(t, "PuddleShine2", BlockKit.Disc, new Color(0.7f, 0.9f, 1f, 0.4f), new Vector3(0.32f, 0.036f, 0.2f), Vector3.zero, new Vector3(0.4f, 1f, 0.4f), true));
                    break;
                }
                case PropType.Rocket:
                {
                    Color metal = new Color(0.3f, 0.32f, 0.38f);
                    Color bodyCol = new Color(0.92f, 0.92f, 0.95f);
                    Color red = new Color(0.86f, 0.28f, 0.24f);
                    // launch pad + gantry
                    v.AddIntact(BlockKit.Part(t, "Pad", BlockKit.Cylinder, metal, new Vector3(0f, 0.12f, 0f), Vector3.zero, new Vector3(2.1f, 0.24f, 2.1f)));
                    v.AddIntact(BlockKit.Part(t, "PadStripe", BlockKit.Cylinder, new Color(0.95f, 0.78f, 0.25f), new Vector3(0f, 0.25f, 0f), Vector3.zero, new Vector3(1.5f, 0.03f, 1.5f)));
                    v.AddIntact(BlockKit.Part(t, "TowerL", BlockKit.UnitBox, metal, new Vector3(-0.72f, 1.0f, 0.1f), Vector3.zero, new Vector3(0.14f, 1.9f, 0.14f)));
                    v.AddIntact(BlockKit.Part(t, "TowerR", BlockKit.UnitBox, metal, new Vector3(0.72f, 1.0f, 0.1f), Vector3.zero, new Vector3(0.14f, 1.9f, 0.14f)));
                    v.AddIntact(BlockKit.Part(t, "TowerCross", BlockKit.UnitBox, metal, new Vector3(0f, 1.7f, 0.1f), Vector3.zero, new Vector3(1.58f, 0.12f, 0.12f)));
                    var rb = new GameObject("RocketBody").transform;
                    rb.SetParent(t, false);
                    rb.localPosition = new Vector3(0f, 0.45f, 0f);
                    v._rocketBody = rb;
                    BlockKit.Part(rb, "RBandLow", BlockKit.Cylinder, red, new Vector3(0f, 0.35f, 0f), Vector3.zero, new Vector3(0.92f, 0.32f, 0.92f));
                    BlockKit.Part(rb, "RBody", BlockKit.Cylinder, bodyCol, new Vector3(0f, 1.3f, 0f), Vector3.zero, new Vector3(0.86f, 1.6f, 0.86f));
                    BlockKit.Part(rb, "RBandMid", BlockKit.Cylinder, red, new Vector3(0f, 1.5f, 0f), Vector3.zero, new Vector3(0.9f, 0.22f, 0.9f));
                    BlockKit.Part(rb, "RWindow", BlockKit.UnitBox, new Color(0.5f, 0.86f, 1f), new Vector3(0f, 1.2f, -0.44f), Vector3.zero, new Vector3(0.34f, 0.34f, 0.1f));
                    BlockKit.Part(rb, "RNose", BlockKit.Pyramid, red, new Vector3(0f, 2.1f, 0f), Vector3.zero, new Vector3(0.92f, 0.95f, 0.92f));
                    BlockKit.Part(rb, "FinL", BlockKit.UnitBox, red, new Vector3(-0.5f, 0.42f, 0f), new Vector3(0f, 0f, 22f), new Vector3(0.44f, 0.62f, 0.1f));
                    BlockKit.Part(rb, "FinR", BlockKit.UnitBox, red, new Vector3(0.5f, 0.42f, 0f), new Vector3(0f, 0f, -22f), new Vector3(0.44f, 0.62f, 0.1f));
                    BlockKit.Part(rb, "FinB", BlockKit.UnitBox, red, new Vector3(0f, 0.42f, 0.5f), new Vector3(22f, 0f, 0f), new Vector3(0.1f, 0.62f, 0.44f));
                    BlockKit.Part(rb, "FinF", BlockKit.UnitBox, red, new Vector3(0f, 0.42f, -0.5f), new Vector3(-22f, 0f, 0f), new Vector3(0.1f, 0.62f, 0.44f));
                    v._flame = BlockKit.Part(rb, "Flame", BlockKit.Pyramid, new Color(1f, 0.55f, 0.18f, 0.9f), new Vector3(0f, -0.25f, 0f), new Vector3(180f, 0f, 0f), new Vector3(0.5f, 0.9f, 0.5f), true);
                    v._flame.enabled = false;
                    break;
                }
                case PropType.Frisbee:
                {
                    Color orange = new Color(0.98f, 0.52f, 0.18f);
                    v.AddIntact(BlockKit.Part(t, "FrisbeeDisc", BlockKit.Cylinder, orange, new Vector3(0f, 0.07f, 0f), Vector3.zero, new Vector3(0.7f, 0.07f, 0.7f)));
                    v.AddIntact(BlockKit.Part(t, "FrisbeeRim", BlockKit.Cylinder, new Color(0.86f, 0.36f, 0.12f), new Vector3(0f, 0.05f, 0f), Vector3.zero, new Vector3(0.74f, 0.04f, 0.74f)));
                    v.AddIntact(BlockKit.Part(t, "FrisbeeTop", BlockKit.Cylinder, new Color(1f, 0.8f, 0.35f), new Vector3(0f, 0.11f, 0f), Vector3.zero, new Vector3(0.28f, 0.02f, 0.28f)));
                    break;
                }
                case PropType.WaterGun:
                {
                    Color metal = new Color(0.28f, 0.3f, 0.36f);
                    Color blue = new Color(0.3f, 0.66f, 0.92f);
                    v.AddIntact(BlockKit.Part(t, "WGBase", BlockKit.Cylinder, metal, new Vector3(0f, 0.14f, 0f), Vector3.zero, new Vector3(0.8f, 0.28f, 0.8f)));
                    v.AddIntact(BlockKit.Part(t, "WGStand", BlockKit.UnitBox, metal, new Vector3(0f, 0.55f, 0.05f), Vector3.zero, new Vector3(0.3f, 0.6f, 0.3f)));
                    v._water = BlockKit.Part(t, "WGTank", BlockKit.Cylinder, blue, new Vector3(0f, 0.82f, 0.24f), Vector3.zero, new Vector3(0.46f, 0.62f, 0.46f));
                    v.AddIntact(v._water);
                    v.AddIntact(BlockKit.Part(t, "WGTankCap", BlockKit.Cylinder, metal, new Vector3(0f, 1.15f, 0.24f), Vector3.zero, new Vector3(0.2f, 0.1f, 0.2f)));
                    v.AddIntact(BlockKit.Part(t, "WGBarrel", BlockKit.Cylinder, new Color(0.88f, 0.62f, 0.22f), new Vector3(0f, 0.92f, -0.36f), new Vector3(90f, 0f, 0f), new Vector3(0.2f, 0.9f, 0.2f)));
                    v.AddIntact(BlockKit.Part(t, "WGNozzle", BlockKit.Cylinder, metal, new Vector3(0f, 0.92f, -0.82f), new Vector3(90f, 0f, 0f), new Vector3(0.28f, 0.16f, 0.28f)));
                    v.AddIntact(BlockKit.Part(t, "WGPump", BlockKit.UnitBox, new Color(0.86f, 0.3f, 0.26f), new Vector3(0.3f, 0.82f, 0.1f), Vector3.zero, new Vector3(0.12f, 0.42f, 0.12f)));
                    break;
                }
                case PropType.Balloon:
                {
                    Color pink = new Color(0.96f, 0.36f, 0.48f);
                    v.AddIntact(BlockKit.Part(t, "String", BlockKit.Cylinder, new Color(0.9f, 0.9f, 0.86f), new Vector3(0f, 0.7f, 0f), Vector3.zero, new Vector3(0.03f, 1.3f, 0.03f)));
                    v.AddIntact(BlockKit.Part(t, "Knot", BlockKit.UnitBox, new Color(0.8f, 0.25f, 0.36f), new Vector3(0f, 1.36f, 0f), Vector3.zero, new Vector3(0.1f, 0.1f, 0.1f)));
                    v.AddIntact(BlockKit.Part(t, "BalloonBody", BlockKit.Cylinder, pink, new Vector3(0f, 1.72f, 0f), Vector3.zero, new Vector3(0.56f, 0.62f, 0.56f)));
                    v.AddIntact(BlockKit.Part(t, "BalloonTop", BlockKit.Pyramid, pink, new Vector3(0f, 2.03f, 0f), Vector3.zero, new Vector3(0.56f, 0.22f, 0.56f)));
                    v.AddIntact(BlockKit.Part(t, "BalloonShine", BlockKit.UnitBox, new Color(1f, 0.78f, 0.84f), new Vector3(0.14f, 1.86f, -0.2f), new Vector3(0f, 20f, 0f), new Vector3(0.1f, 0.16f, 0.06f)));
                    break;
                }
                case PropType.MysteryButton:
                {
                    Color baseCol = new Color(0.3f, 0.32f, 0.4f);
                    v.AddIntact(BlockKit.Part(t, "BtnPad", BlockKit.Cylinder, new Color(0.22f, 0.24f, 0.3f), new Vector3(0f, 0.08f, 0f), Vector3.zero, new Vector3(0.72f, 0.16f, 0.72f)));
                    v.AddIntact(BlockKit.Part(t, "BtnBox", BlockKit.UnitBox, baseCol, new Vector3(0f, 0.36f, 0f), Vector3.zero, new Vector3(0.56f, 0.42f, 0.56f)));
                    v.AddIntact(BlockKit.Part(t, "BtnRing", BlockKit.Cylinder, new Color(0.95f, 0.78f, 0.25f), new Vector3(0f, 0.6f, 0f), Vector3.zero, new Vector3(0.56f, 0.07f, 0.56f)));
                    v._fxRef = BlockKit.Part(t, "BtnTop", BlockKit.Cylinder, new Color(0.95f, 0.22f, 0.2f), new Vector3(0f, 0.7f, 0f), Vector3.zero, new Vector3(0.44f, 0.16f, 0.44f));
                    v.AddIntact(v._fxRef);
                    v.AddIntact(BlockKit.Part(t, "BtnQ1", BlockKit.UnitBox, new Color(0.96f, 0.96f, 0.9f), new Vector3(-0.14f, 0.52f, -0.29f), Vector3.zero, new Vector3(0.14f, 0.1f, 0.03f)));
                    v.AddIntact(BlockKit.Part(t, "BtnQ2", BlockKit.UnitBox, new Color(0.96f, 0.96f, 0.9f), new Vector3(0.04f, 0.52f, -0.29f), Vector3.zero, new Vector3(0.12f, 0.1f, 0.03f)));
                    break;
                }
                case PropType.Firecracker:
                {
                    Color red = new Color(0.86f, 0.2f, 0.18f);
                    Color gold = new Color(0.96f, 0.78f, 0.26f);
                    v.AddIntact(BlockKit.Part(t, "FcBody", BlockKit.UnitBox, red, new Vector3(0f, 0.28f, 0f), Vector3.zero, new Vector3(0.66f, 0.52f, 0.66f)));
                    v.AddIntact(BlockKit.Part(t, "FcBandL", BlockKit.UnitBox, gold, new Vector3(0f, 0.28f, 0f), Vector3.zero, new Vector3(0.7f, 0.1f, 0.7f)));
                    v.AddIntact(BlockKit.Part(t, "FcBandR", BlockKit.UnitBox, gold, new Vector3(0f, 0.05f, 0f), Vector3.zero, new Vector3(0.72f, 0.08f, 0.72f)));
                    v.AddIntact(BlockKit.Part(t, "FcLabel", BlockKit.UnitBox, new Color(0.98f, 0.94f, 0.8f), new Vector3(0f, 0.32f, -0.335f), Vector3.zero, new Vector3(0.3f, 0.22f, 0.03f)));
                    v.AddIntact(BlockKit.Part(t, "FcFuse", BlockKit.UnitBox, new Color(0.2f, 0.18f, 0.14f), new Vector3(0.12f, 0.6f, 0.06f), new Vector3(0f, 0f, 18f), new Vector3(0.05f, 0.2f, 0.05f)));
                    v._fxRef = BlockKit.Part(t, "FcSpark", BlockKit.UnitBox, gold, new Vector3(0.19f, 0.72f, 0.06f), new Vector3(0f, 45f, 0f), new Vector3(0.16f, 0.16f, 0.16f));
                    v._fxRef.enabled = false;
                    break;
                }
                case PropType.ShockBox:
                {
                    Color metal = new Color(0.26f, 0.28f, 0.34f);
                    Color yellow = new Color(0.96f, 0.82f, 0.22f);
                    v.AddIntact(BlockKit.Part(t, "SbPole", BlockKit.Cylinder, metal, new Vector3(0f, 0.55f, 0f), Vector3.zero, new Vector3(0.18f, 1.1f, 0.18f)));
                    v.AddIntact(BlockKit.Part(t, "SbFoot", BlockKit.Cylinder, metal, new Vector3(0f, 0.08f, 0f), Vector3.zero, new Vector3(0.6f, 0.16f, 0.6f)));
                    v.AddIntact(BlockKit.Part(t, "SbBody", BlockKit.UnitBox, yellow, new Vector3(0f, 1.28f, 0f), Vector3.zero, new Vector3(0.56f, 0.62f, 0.42f)));
                    v.AddIntact(BlockKit.Part(t, "SbBand", BlockKit.UnitBox, new Color(0.14f, 0.14f, 0.16f), new Vector3(0f, 1.28f, 0f), Vector3.zero, new Vector3(0.6f, 0.12f, 0.46f)));
                    v.AddIntact(BlockKit.Part(t, "SbBolt", BlockKit.UnitBox, new Color(0.14f, 0.14f, 0.16f), new Vector3(0f, 1.3f, -0.225f), new Vector3(0f, 0f, 25f), new Vector3(0.1f, 0.3f, 0.03f)));
                    v.AddIntact(BlockKit.Part(t, "SbBolt2", BlockKit.UnitBox, new Color(0.14f, 0.14f, 0.16f), new Vector3(0.02f, 1.3f, -0.228f), new Vector3(0f, 0f, -35f), new Vector3(0.08f, 0.2f, 0.03f)));
                    v._fxRef = BlockKit.Part(t, "SbSpark", BlockKit.UnitBox, new Color(0.55f, 0.9f, 1f), new Vector3(0.34f, 1.46f, 0f), new Vector3(0f, 45f, 0f), new Vector3(0.14f, 0.14f, 0.14f));
                    v._fxRef.enabled = false;
                    break;
                }
            }

            // White outline shells for every interactive prop (shown when the player is near / in range).
            switch (p.Type)
            {
                case PropType.CardboardBox: v.AddOutline(t, BlockKit.UnitBox, new Vector3(0f, 0.32f, 0f), Vector3.zero, new Vector3(0.9f, 0.66f, 0.9f)); break;
                case PropType.TrashCan: v.AddOutline(t, BlockKit.Cylinder, new Vector3(0f, 0.42f, 0f), Vector3.zero, new Vector3(0.94f, 0.9f, 0.94f)); break;
                case PropType.FishStall:
                    v.AddOutline(t, BlockKit.UnitBox, new Vector3(0f, 1.05f, 0f), Vector3.zero, new Vector3(2.78f, 2.2f, 1.5f));
                    break;
                case PropType.ScratchPost:
                    v.AddOutline(t, BlockKit.Cylinder, new Vector3(0f, 0.8f, 0f), Vector3.zero, new Vector3(0.4f, 1.62f, 0.4f));
                    break;
                case PropType.Tree:
                    v.AddOutline(t, BlockKit.Cylinder, new Vector3(0f, 0.68f, 0f), Vector3.zero, new Vector3(0.42f, 1.36f, 0.42f));
                    v.AddOutline(t, BlockKit.UnitBox, new Vector3(0f, 2.05f, 0f), new Vector3(0f, 22f, 0f), new Vector3(1.36f, 1.36f, 1.36f));
                    break;
                case PropType.Bench: v.AddOutline(t, BlockKit.UnitBox, new Vector3(0f, 0.55f, 0f), Vector3.zero, new Vector3(1.46f, 0.95f, 0.62f)); break;
                case PropType.Bell: v.AddOutline(t, BlockKit.Cylinder, new Vector3(0f, 0.2f, 0f), Vector3.zero, new Vector3(0.34f, 0.4f, 0.34f)); break;
                case PropType.FishSnack: v.AddOutline(t, BlockKit.UnitBox, new Vector3(0f, 0.12f, 0f), Vector3.zero, new Vector3(0.44f, 0.2f, 0.22f)); break;
                case PropType.Catnip: v.AddOutline(t, BlockKit.UnitBox, new Vector3(0f, 0.2f, 0f), Vector3.zero, new Vector3(0.38f, 0.4f, 0.34f)); break;
                case PropType.FoodBowl: v.AddOutline(t, BlockKit.Cylinder, new Vector3(0f, 0.16f, 0f), Vector3.zero, new Vector3(0.68f, 0.34f, 0.68f)); break;
                case PropType.VendingMachine: v.AddOutline(t, BlockKit.UnitBox, new Vector3(0f, 0.98f, 0f), Vector3.zero, new Vector3(1.18f, 2.0f, 0.8f)); break;
                case PropType.PaperBag: v.AddOutline(t, BlockKit.UnitBox, new Vector3(0f, 0.25f, 0f), Vector3.zero, new Vector3(0.5f, 0.52f, 0.36f)); break;
                case PropType.LampPost: v.AddOutline(t, BlockKit.Cylinder, new Vector3(0f, 1.5f, 0f), Vector3.zero, new Vector3(0.26f, 3.0f, 0.26f)); break;
                case PropType.Rocket:
                    v.AddOutline(t, BlockKit.Cylinder, new Vector3(0f, 1.7f, 0f), Vector3.zero, new Vector3(1.25f, 2.9f, 1.25f));
                    break;
                case PropType.MysteryButton: v.AddOutline(t, BlockKit.Cylinder, new Vector3(0f, 0.38f, 0f), Vector3.zero, new Vector3(0.78f, 0.82f, 0.78f)); break;
                case PropType.Firecracker: v.AddOutline(t, BlockKit.UnitBox, new Vector3(0f, 0.32f, 0f), Vector3.zero, new Vector3(0.78f, 0.72f, 0.78f)); break;
                case PropType.ShockBox: v.AddOutline(t, BlockKit.UnitBox, new Vector3(0f, 0.95f, 0f), Vector3.zero, new Vector3(0.72f, 1.75f, 0.62f)); break;
                case PropType.Frisbee: v.AddOutline(t, BlockKit.Cylinder, new Vector3(0f, 0.07f, 0f), Vector3.zero, new Vector3(0.8f, 0.16f, 0.8f)); break;
                case PropType.WaterGun: v.AddOutline(t, BlockKit.UnitBox, new Vector3(0f, 0.75f, -0.1f), Vector3.zero, new Vector3(0.95f, 1.35f, 1.35f)); break;
                case PropType.Balloon:
                    v.AddOutline(t, BlockKit.Cylinder, new Vector3(0f, 1.72f, 0f), Vector3.zero, new Vector3(0.66f, 0.96f, 0.66f));
                    break;
            }
            v.Update(p, 0f);
            return v;
        }

        private void AddIntact(MeshRenderer r) { _intact.Add(r); }
        private void AddBroken(MeshRenderer r) { _broken.Add(r); }

        private void AddOutline(Transform t, Mesh mesh, Vector3 pos, Vector3 euler, Vector3 scale)
        {
            MeshRenderer r = BlockKit.OutlinePart(t, "Outline", mesh, pos, euler, new Vector3(scale.x * 1.09f, scale.y * 1.09f, scale.z * 1.09f), new Color(1f, 1f, 1f, 0f));
            r.enabled = false;
            _outlines.Add(r);
        }

        /// <summary>White rim highlight. strength: 0 = off, 0.5 = nearby hint, 1 = in interact range (pulsing).</summary>
        public void SetHighlight(float strength, float time)
        {
            if (_outlines.Count == 0) return;
            if (strength > 0.75f) strength = 0.75f + 0.25f * Mathf.Sin(time * 7f);
            float a = Mathf.Clamp01(strength);
            if (Mathf.Abs(a - _highlight) < 0.015f) return;
            _highlight = a;
            _pulse = time;
            for (int i = 0; i < _outlines.Count; i++)
            {
                BlockKit.SetActive(_outlines[i], a > 0.02f);
                if (a > 0.02f) BlockKit.SetColor(_outlines[i], new Color(1f, 1f, 1f, a));
            }
        }

        public void Update(Prop p, float time)
        {
            // Keep the view glued to the synced prop position (boxes get scooted, bags dropped, lamps stay put).
            if (Type != PropType.Bell && Type != PropType.TrashCan)
            {
                _rootPos = new Vector3(p.Pos.X, 0f, p.Pos.Y);
                if (Type != PropType.FishSnack && Type != PropType.Catnip)
                    Root.transform.localPosition = _rootPos;
            }
            switch (Type)
            {
                case PropType.CardboardBox:
                {
                    Root.transform.localPosition = _rootPos;
                    bool broken = p.Broken;
                    for (int i = 0; i < _intact.Count; i++) BlockKit.SetActive(_intact[i], !broken);
                    for (int i = 0; i < _broken.Count; i++) BlockKit.SetActive(_broken[i], broken);
                    if (p.OccupantId >= 0 && !broken) Root.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(time * 24f) * 4f);
                    else Root.transform.localRotation = Quaternion.identity;
                    break;
                }
                case PropType.TrashCan:
                {
                    if (p.Toppled)
                    {
                        Root.transform.localPosition = _rootPos + new Vector3(0f, 0.38f, 0f);
                        Root.transform.localRotation = Quaternion.Euler(0f, 0f, 86f);
                    }
                    else
                    {
                        Root.transform.localPosition = _rootPos;
                        Root.transform.localRotation = Quaternion.identity;
                    }
                    break;
                }
                case PropType.FishStall:
                {
                    for (int i = 0; i < _fish.Count; i++) BlockKit.SetActive(_fish[i], p.Available);
                    break;
                }
                case PropType.ScratchPost:
                {
                    if (_ball != null)
                    {
                        _ball.transform.localPosition = _ballBase[0] + new Vector3(Mathf.Sin(time * 2.4f) * 0.07f, 0f, 0f);
                        _ball.transform.localRotation = Quaternion.Euler(18f, time * 30f, 12f + Mathf.Sin(time * 2.4f) * 14f);
                    }
                    break;
                }
                case PropType.Pond:
                {
                    if (_water != null)
                    {
                        float s = 0.5f + 0.5f * Mathf.Sin(time * 1.6f);
                        BlockKit.SetColor(_water, Color.Lerp(new Color(0.2f, 0.48f, 0.76f, 0.96f), new Color(0.3f, 0.62f, 0.86f, 0.96f), s));
                    }
                    break;
                }
                case PropType.Bell:
                {
                    bool show = p.Available || p.InFlight;
                    if (Root.activeSelf != show) Root.SetActive(show);
                    if (show)
                    {
                        Root.transform.localPosition = new Vector3(p.Pos.X, p.InFlight ? 0.25f + Mathf.Sin(time * 14f) * 0.1f : 0f, p.Pos.Y);
                        Root.transform.localRotation = p.Available ? Quaternion.Euler(0f, time * 140f, 0f) : Quaternion.identity;
                    }
                    break;
                }
                case PropType.FishSnack:
                {
                    bool show = p.Available;
                    if (Root.activeSelf != show) Root.SetActive(show);
                    if (show)
                    {
                        float bob = 0.02f + 0.015f * Mathf.Sin(time * 3f + p.Id);
                        Root.transform.localPosition = new Vector3(p.Pos.X, 0f, p.Pos.Y);
                        Root.transform.GetChild(1).localPosition = new Vector3(0f, 0.1f + bob, 0f);
                    }
                    break;
                }
                case PropType.Catnip:
                {
                    bool show = p.Available;
                    if (Root.activeSelf != show) Root.SetActive(show);
                    if (show)
                    {
                        Root.transform.localPosition = new Vector3(p.Pos.X, 0f, p.Pos.Y);
                        Root.transform.localRotation = Quaternion.Euler(0f, Mathf.Sin(time * 1.4f + p.Id) * 12f, 0f);
                    }
                    break;
                }
                case PropType.FoodBowl:
                {
                    for (int i = 0; i < _fish.Count; i++) BlockKit.SetActive(_fish[i], p.Available);
                    break;
                }
                case PropType.VendingMachine:
                {
                    if (_water != null)
                    {
                        float pulse = p.Available ? 0.85f + 0.15f * Mathf.Sin(time * 3.2f + p.Id) : 0.28f;
                        BlockKit.SetColor(_water, Color.Lerp(new Color(0.16f, 0.22f, 0.3f), new Color(0.55f, 0.9f, 1f), pulse));
                    }
                    break;
                }
                case PropType.PaperBag:
                {
                    bool show = p.Available;
                    if (Root.activeSelf != show) Root.SetActive(show);
                    if (show) Root.transform.localRotation = Quaternion.Euler(0f, Mathf.Sin(time * 1.1f + p.Id) * 6f, 0f);
                    break;
                }
                case PropType.LampPost:
                {
                    if (_lampHead != null)
                    {
                        if (p.On) BlockKit.SetColor(_lampHead, new Color(1f, 0.9f, 0.55f));
                        else BlockKit.SetColor(_lampHead, new Color(0.24f, 0.26f, 0.3f));
                    }
                    break;
                }
                case PropType.Puddle:
                {
                    if (_water != null)
                    {
                        float s = 0.5f + 0.5f * Mathf.Sin(time * 1.3f + p.Id * 0.7f);
                        BlockKit.SetColor(_water, Color.Lerp(new Color(0.26f, 0.5f, 0.74f, 0.72f), new Color(0.36f, 0.64f, 0.86f, 0.72f), s));
                    }
                    break;
                }
                case PropType.Rocket:
                {
                    if (_rocketBody == null) break;
                    bool launching = !p.Available;
                    float warn = 2f; // MeteorWarnTime
                    float t = Mathf.Max(0f, p.Timer);
                    if (launching)
                    {
                        if (t > warn)
                        {
                            float sh = Mathf.Sin(time * 40f) * 0.025f;
                            _rocketBody.localPosition = new Vector3(sh, 0.45f, 0f);
                            _rocketBody.localRotation = Quaternion.Euler(0f, 0f, sh * 70f);
                            if (_flame != null && _flame.enabled) _flame.enabled = false;
                        }
                        else
                        {
                            float rise = (warn - t) / warn;
                            _rocketBody.localPosition = new Vector3(0f, 0.45f + rise * rise * 13f, 0f);
                            _rocketBody.localRotation = Quaternion.identity;
                            if (_flame != null)
                            {
                                if (!_flame.enabled) _flame.enabled = true;
                                float f = 0.85f + 0.25f * Mathf.Sin(time * 30f);
                                _flame.transform.localScale = new Vector3(0.5f * f, 0.9f * f, 0.5f * f);
                            }
                        }
                    }
                    else
                    {
                        _rocketBody.localPosition = new Vector3(0f, 0.45f, 0f);
                        _rocketBody.localRotation = Quaternion.identity;
                        if (_flame != null && _flame.enabled) _flame.enabled = false;
                    }
                    break;
                }
                case PropType.Frisbee:
                {
                    bool show = p.Available || p.InFlight;
                    if (Root.activeSelf != show) Root.SetActive(show);
                    if (show)
                    {
                        if (p.InFlight) Root.transform.localPosition = _rootPos + new Vector3(0f, 0.55f + Mathf.Sin(time * 18f) * 0.15f, 0f);
                        Root.transform.localRotation = Quaternion.Euler(0f, time * (p.InFlight ? 540f : 60f), p.InFlight ? 16f : 0f);
                    }
                    break;
                }
                case PropType.WaterGun:
                {
                    if (_water != null)
                    {
                        float k = p.MaxHp > 0.01f ? Mathf.Clamp01(p.Hp / p.MaxHp) : 0f;
                        Color dim = new Color(0.22f, 0.26f, 0.32f);
                        Color full = new Color(0.32f, 0.7f, 0.96f);
                        BlockKit.SetColor(_water, Color.Lerp(dim, full, 0.25f + 0.75f * k));
                        _water.transform.localScale = new Vector3(0.46f, 0.25f + 0.4f * k, 0.46f);
                    }
                    break;
                }
                case PropType.Balloon:
                {
                    bool show = p.Available;
                    if (Root.activeSelf != show) Root.SetActive(show);
                    if (show)
                    {
                        Root.transform.localRotation = Quaternion.Euler(Mathf.Sin(time * 1.6f + p.Id) * 5f, 0f, Mathf.Sin(time * 1.1f + p.Id * 0.7f) * 7f);
                    }
                    break;
                }
                case PropType.MysteryButton:
                {
                    if (_fxRef != null)
                    {
                        if (p.Available)
                        {
                            float pulse = 0.5f + 0.5f * Mathf.Sin(time * 5f + p.Id);
                            BlockKit.SetColor(_fxRef, Color.Lerp(new Color(0.86f, 0.18f, 0.16f), new Color(1f, 0.36f, 0.28f), pulse));
                            _fxRef.transform.localPosition = new Vector3(0f, 0.68f + 0.02f * pulse, 0f);
                        }
                        else
                        {
                            BlockKit.SetColor(_fxRef, new Color(0.34f, 0.16f, 0.16f));
                            _fxRef.transform.localPosition = new Vector3(0f, 0.66f, 0f);
                        }
                    }
                    break;
                }
                case PropType.Firecracker:
                {
                    if (_fxRef != null)
                    {
                        if (p.On)
                        {
                            bool lit = Mathf.Sin(time * 34f + p.Id) > 0f;
                            _fxRef.enabled = true;
                            _fxRef.transform.localScale = lit ? new Vector3(0.24f, 0.24f, 0.24f) : new Vector3(0.12f, 0.12f, 0.12f);
                            BlockKit.SetColor(_fxRef, lit ? new Color(1f, 0.95f, 0.55f) : new Color(1f, 0.5f, 0.2f));
                            Root.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(time * 42f + p.Id) * 3.5f);
                        }
                        else
                        {
                            if (_fxRef.enabled) _fxRef.enabled = false;
                            Root.transform.localRotation = Quaternion.identity;
                        }
                    }
                    break;
                }
                case PropType.ShockBox:
                {
                    if (_fxRef != null)
                    {
                        if (p.Available)
                        {
                            bool blink = Mathf.Sin(time * 4f + p.Id) > 0.6f;
                            _fxRef.enabled = blink;
                            BlockKit.SetColor(_fxRef, new Color(0.55f, 0.92f, 1f));
                        }
                        else if (p.Timer < 0.8f)
                        {
                            _fxRef.enabled = Mathf.Sin(time * 50f) > 0f;
                            BlockKit.SetColor(_fxRef, new Color(1f, 0.96f, 0.5f));
                        }
                        else if (_fxRef.enabled)
                        {
                            _fxRef.enabled = false;
                        }
                    }
                    break;
                }
            }
        }
    }
}

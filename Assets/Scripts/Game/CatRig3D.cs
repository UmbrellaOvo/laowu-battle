using System.Collections.Generic;
using LaoWu.Core;
using UnityEngine;

namespace LaoWu.Game
{
    /// <summary>
    /// Block-cat 3D rig: one merged vertex-colored core mesh (body, head, ears, muzzle, eyes, nose,
    /// coat pattern) plus 4 animated leg blocks, 2 tail blocks, puff spikes, attack slash and blob shadow.
    /// </summary>
    public sealed class CatRig3D
    {
        private static readonly Color[] Coats =
        {
            new Color(0.95f, 0.62f, 0.25f), // 0 orange
            new Color(0.91f, 0.91f, 0.95f), // 1 white
            new Color(0.42f, 0.45f, 0.52f), // 2 grey
            new Color(0.27f, 0.24f, 0.22f), // 3 dark
            new Color(0.87f, 0.71f, 0.55f), // 4 cream
            new Color(0.65f, 0.46f, 0.31f), // 5 brown
            new Color(0.78f, 0.56f, 0.67f), // 6 pink
            new Color(0.52f, 0.62f, 0.72f)  // 7 blue-grey
        };

        private static readonly Dictionary<int, Mesh> CoreCache = new Dictionary<int, Mesh>();
        private static readonly Color WhiteFur = new Color(0.93f, 0.91f, 0.87f);
        private static readonly Color Pink = new Color(0.95f, 0.56f, 0.62f);
        private static readonly MatchConfig Cfg = new MatchConfig();

        public GameObject Root;
        private MeshRenderer _core;
        private readonly MeshRenderer[] _legs = new MeshRenderer[4];
        private MeshRenderer _tail1;
        private MeshRenderer _tail2;
        private readonly MeshRenderer[] _spikes = new MeshRenderer[4];
        private MeshRenderer _flash;
        private MeshRenderer _mouthBell;
        private MeshRenderer _bag;
        private MeshRenderer _shadow;
        private MeshRenderer _mouthMain;
        private MeshRenderer _mouthTip;
        private MeshRenderer _mouthSpark;
        private MeshRenderer _slashRing;
        private MeshRenderer _glowShell;
        private MeshRenderer _glowRing;
        private Transform _clothRoot;
        private MeshRenderer _clothTailL;
        private MeshRenderer _clothTailR;
        private Transform _balloonRoot;
        private Transform _boardRoot;
        private readonly MeshRenderer[] _boardWheels = new MeshRenderer[4];
        private bool _fadeTransparent;
        private float _walkPhase;
        private float _yaw;
        private bool _flashed;
        private Color _coat;
        private Color _legCol;
        private Color _tailCol;

        public static Color CoatOf(int colorIndex)
        {
            return Coats[((colorIndex % 8) + 8) % 8];
        }

        private static Mesh GetCoreMesh(int colorIndex, int pattern)
        {
            int key = ((colorIndex % 8) + 8) % 8 * 4 + (pattern % 4);
            Mesh mesh;
            if (CoreCache.TryGetValue(key, out mesh) && mesh != null) return mesh;

            Color coat = CoatOf(colorIndex);
            Color dark = Color.Lerp(coat, new Color(0.06f, 0.05f, 0.05f), 0.42f);
            var b = new MeshBuilder();

            // Body
            b.AddBox(new Vector3(0f, 0.42f, 0f), new Vector3(0.42f, 0.30f, 0.66f), coat);
            // White chest / belly patch
            b.AddBox(new Vector3(0f, 0.385f, 0.27f), new Vector3(0.34f, 0.22f, 0.14f), WhiteFur);
            // Tabby stripes (pattern 1) or back patch (pattern 2)
            if (pattern % 4 == 1)
            {
                b.AddBox(new Vector3(0f, 0.575f, -0.16f), new Vector3(0.36f, 0.05f, 0.09f), dark);
                b.AddBox(new Vector3(0f, 0.575f, 0.0f), new Vector3(0.36f, 0.05f, 0.09f), dark);
                b.AddBox(new Vector3(0f, 0.575f, 0.16f), new Vector3(0.36f, 0.05f, 0.09f), dark);
            }
            else if (pattern % 4 == 2)
            {
                b.AddBox(new Vector3(0.09f, 0.58f, -0.12f), new Vector3(0.2f, 0.045f, 0.24f), dark);
            }
            // Head
            b.AddBox(new Vector3(0f, 0.65f, 0.36f), new Vector3(0.34f, 0.30f, 0.30f), coat);
            if (pattern % 4 == 2)
            {
                b.AddBox(new Vector3(0f, 0.72f, 0.45f), new Vector3(0.10f, 0.14f, 0.14f), WhiteFur);
            }
            // Muzzle + nose + mouth line
            b.AddBox(new Vector3(0f, 0.585f, 0.515f), new Vector3(0.20f, 0.13f, 0.09f), WhiteFur);
            b.AddBox(new Vector3(0f, 0.625f, 0.565f), new Vector3(0.055f, 0.04f, 0.03f), Pink);
            // Ears
            b.AddPyramid(new Vector3(-0.115f, 0.795f, 0.36f), 0.13f, 0.12f, 0.17f, coat);
            b.AddPyramid(new Vector3(0.115f, 0.795f, 0.36f), 0.13f, 0.12f, 0.17f, coat);
            b.AddPyramid(new Vector3(-0.115f, 0.80f, 0.374f), 0.075f, 0.07f, 0.105f, Pink);
            b.AddPyramid(new Vector3(0.115f, 0.80f, 0.374f), 0.075f, 0.07f, 0.105f, Pink);
            // Eyes (amber with dark pupil)
            Color eyeCol = new Color(0.92f, 0.78f, 0.28f);
            Color pupil = new Color(0.06f, 0.06f, 0.08f);
            b.AddBox(new Vector3(-0.088f, 0.688f, 0.512f), new Vector3(0.06f, 0.065f, 0.025f), eyeCol);
            b.AddBox(new Vector3(0.088f, 0.688f, 0.512f), new Vector3(0.06f, 0.065f, 0.025f), eyeCol);
            b.AddBox(new Vector3(-0.088f, 0.688f, 0.527f), new Vector3(0.026f, 0.04f, 0.015f), pupil);
            b.AddBox(new Vector3(0.088f, 0.688f, 0.527f), new Vector3(0.026f, 0.04f, 0.015f), pupil);

            mesh = b.ToMesh("CatCore_" + key);
            CoreCache[key] = mesh;
            return mesh;
        }

        public CatRig3D(Transform parent, Cat c)
        {
            BlockKit.Init();
            _coat = CoatOf(c.ColorIndex);
            _legCol = c.CoatPattern == 2 ? Color.Lerp(_coat, WhiteFur, 0.6f) : Color.Lerp(_coat, new Color(0.06f, 0.06f, 0.07f), 0.1f);
            _tailCol = _coat;

            Root = new GameObject("Cat3D" + c.Id);
            Root.transform.SetParent(parent, false);
            Transform t = Root.transform;

            _core = BlockKit.Part(t, "Core", GetCoreMesh(c.ColorIndex, c.CoatPattern), Color.white, Vector3.zero, Vector3.zero, Vector3.one);

            float[] lx = { 0.14f, -0.14f, 0.14f, -0.14f };
            float[] lz = { 0.22f, 0.22f, -0.22f, -0.22f };
            for (int i = 0; i < 4; i++)
            {
                _legs[i] = BlockKit.Part(t, "Leg" + i, BlockKit.TopPivotBox, _legCol, new Vector3(lx[i], 0.34f, lz[i]), Vector3.zero, new Vector3(0.115f, 0.34f, 0.115f));
            }

            _tail1 = BlockKit.Part(t, "Tail1", BlockKit.UnitBox, _tailCol, new Vector3(0f, 0.5f, -0.4f), Vector3.zero, new Vector3(0.11f, 0.11f, 0.28f));
            Color tipCol = c.CoatPattern == 2 ? Color.Lerp(_tailCol, WhiteFur, 0.65f) : Color.Lerp(_tailCol, new Color(0.06f, 0.06f, 0.07f), 0.22f);
            _tail2 = BlockKit.Part(t, "Tail2", BlockKit.UnitBox, tipCol, new Vector3(0f, 0.6f, -0.6f), Vector3.zero, new Vector3(0.10f, 0.10f, 0.25f));

            Color spikeCol = Color.Lerp(_coat, WhiteFur, 0.35f);
            float[] sx = { 0.11f, -0.11f, 0.11f, -0.11f };
            float[] sz = { 0.08f, 0.08f, -0.16f, -0.16f };
            for (int i = 0; i < 4; i++)
            {
                _spikes[i] = BlockKit.Part(t, "Spike" + i, BlockKit.Pyramid, spikeCol, new Vector3(sx[i], 0.56f, sz[i]), new Vector3(0f, 0f, sx[i] > 0f ? -22f : 22f), new Vector3(0.13f, 0.17f, 0.13f));
                _spikes[i].enabled = false;
            }

            _flash = BlockKit.Part(t, "AttackFlash", BlockKit.UnitBox, new Color(1f, 0.95f, 0.62f, 0.92f), new Vector3(0f, 0.48f, 0.7f), new Vector3(18f, 0f, 0f), new Vector3(0.62f, 0.075f, 0.4f), true);
            _flash.enabled = false;

            _mouthBell = BlockKit.Part(t, "MouthBell", BlockKit.UnitBox, new Color(0.96f, 0.8f, 0.24f), new Vector3(0f, 0.5f, 0.56f), Vector3.zero, new Vector3(0.11f, 0.11f, 0.11f));
            _mouthBell.enabled = false;

            // Paper bag disguise worn over the head.
            _bag = BlockKit.Part(t, "HeadBag", BlockKit.UnitBox, new Color(0.84f, 0.7f, 0.47f), new Vector3(0f, 0.72f, 0.36f), Vector3.zero, new Vector3(0.44f, 0.4f, 0.44f));
            BlockKit.Part(_bag.transform, "BagFold", BlockKit.UnitBox, new Color(0.72f, 0.58f, 0.38f), new Vector3(0f, 0.55f, 0f), Vector3.zero, new Vector3(0.46f, 0.13f, 0.34f));
            BlockKit.Part(_bag.transform, "BagEyeL", BlockKit.UnitBox, new Color(0.24f, 0.19f, 0.14f), new Vector3(-0.2f, 0.05f, 0.42f), Vector3.zero, new Vector3(0.14f, 0.16f, 0.12f));
            BlockKit.Part(_bag.transform, "BagEyeR", BlockKit.UnitBox, new Color(0.24f, 0.19f, 0.14f), new Vector3(0.2f, 0.05f, 0.42f), Vector3.zero, new Vector3(0.14f, 0.16f, 0.12f));
            _bag.enabled = false;

            // M20: cloth strip stuck on the head (striped band + two fluttering tails).
            _clothRoot = new GameObject("ClothHead").transform;
            _clothRoot.SetParent(t, false);
            BlockKit.Part(_clothRoot, "ClothBand", BlockKit.UnitBox, new Color(0.96f, 0.95f, 0.9f), new Vector3(0f, 0.82f, 0.36f), Vector3.zero, new Vector3(0.47f, 0.08f, 0.45f));
            BlockKit.Part(_clothRoot, "ClothBandR", BlockKit.UnitBox, new Color(0.88f, 0.28f, 0.26f), new Vector3(0f, 0.825f, 0.36f), Vector3.zero, new Vector3(0.49f, 0.04f, 0.2f));
            _clothTailL = BlockKit.Part(_clothRoot, "ClothTailL", BlockKit.UnitBox, new Color(0.88f, 0.28f, 0.26f), new Vector3(-0.21f, 0.65f, 0.18f), new Vector3(8f, 0f, 18f), new Vector3(0.1f, 0.42f, 0.06f));
            _clothTailR = BlockKit.Part(_clothRoot, "ClothTailR", BlockKit.UnitBox, new Color(0.96f, 0.95f, 0.9f), new Vector3(0.21f, 0.63f, 0.15f), new Vector3(8f, 0f, -16f), new Vector3(0.1f, 0.44f, 0.06f));
            _clothRoot.gameObject.SetActive(false);

            // M20: balloon tied on the body (blocks one hit).
            _balloonRoot = new GameObject("BalloonPack").transform;
            _balloonRoot.SetParent(t, false);
            Color balPink = new Color(0.96f, 0.36f, 0.48f);
            BlockKit.Part(_balloonRoot, "BalString", BlockKit.Cylinder, new Color(0.9f, 0.9f, 0.86f), new Vector3(0f, 0.95f, -0.2f), Vector3.zero, new Vector3(0.025f, 0.86f, 0.025f));
            BlockKit.Part(_balloonRoot, "BalBody", BlockKit.Cylinder, balPink, new Vector3(0f, 1.58f, -0.24f), Vector3.zero, new Vector3(0.56f, 0.58f, 0.56f));
            BlockKit.Part(_balloonRoot, "BalTop", BlockKit.Pyramid, balPink, new Vector3(0f, 1.88f, -0.24f), Vector3.zero, new Vector3(0.56f, 0.22f, 0.56f));
            BlockKit.Part(_balloonRoot, "BalShine", BlockKit.UnitBox, new Color(1f, 0.78f, 0.84f), new Vector3(0.13f, 1.64f, -0.43f), new Vector3(0f, 20f, 0f), new Vector3(0.08f, 0.14f, 0.05f));
            _balloonRoot.gameObject.SetActive(false);

            // M20: skateboard under the paws.
            _boardRoot = new GameObject("SkateboardRig").transform;
            _boardRoot.SetParent(t, false);
            BlockKit.Part(_boardRoot, "BoardDeck", BlockKit.UnitBox, new Color(0.96f, 0.5f, 0.18f), new Vector3(0f, 0.105f, 0f), Vector3.zero, new Vector3(0.52f, 0.07f, 1.18f));
            BlockKit.Part(_boardRoot, "BoardGrip", BlockKit.UnitBox, new Color(0.16f, 0.18f, 0.22f), new Vector3(0f, 0.145f, 0f), Vector3.zero, new Vector3(0.44f, 0.018f, 1.02f));
            BlockKit.Part(_boardRoot, "BoardStripe", BlockKit.UnitBox, new Color(0.2f, 0.78f, 0.86f), new Vector3(0f, 0.157f, 0f), Vector3.zero, new Vector3(0.13f, 0.014f, 0.94f));
            for (int i = 0; i < 4; i++)
            {
                float bx = (i % 2 == 0 ? 1f : -1f) * 0.27f;
                float bz = (i < 2 ? 1f : -1f) * 0.4f;
                _boardWheels[i] = BlockKit.Part(_boardRoot, "BoardWheel" + i, BlockKit.Cylinder, new Color(0.92f, 0.88f, 0.62f), new Vector3(bx, 0.06f, bz), new Vector3(0f, 0f, 90f), new Vector3(0.16f, 0.07f, 0.16f));
                BlockKit.Part(_boardRoot, "BoardTruck" + i, BlockKit.UnitBox, new Color(0.5f, 0.54f, 0.62f), new Vector3(bx * 0.55f, 0.085f, bz), Vector3.zero, new Vector3(0.22f, 0.05f, 0.07f));
            }
            _boardRoot.gameObject.SetActive(false);

            // M20: mouth-carried item (drawn here so it rotates with the cat's head) + knife slash ring.
            _mouthMain = BlockKit.Part(t, "MouthItem", BlockKit.UnitBox, new Color(0.9f, 0.9f, 0.9f), new Vector3(0f, 0.52f, 0.68f), Vector3.zero, new Vector3(0.1f, 0.1f, 0.1f));
            _mouthMain.enabled = false;
            _mouthTip = BlockKit.Part(t, "MouthItemTip", BlockKit.UnitBox, new Color(0.9f, 0.9f, 0.9f), new Vector3(0f, 0.52f, 0.86f), Vector3.zero, new Vector3(0.06f, 0.06f, 0.06f));
            _mouthTip.enabled = false;
            _mouthSpark = BlockKit.Part(t, "MouthSpark", BlockKit.UnitBox, new Color(1f, 0.9f, 0.4f), new Vector3(0f, 0.63f, 0.64f), new Vector3(0f, 45f, 0f), new Vector3(0.1f, 0.1f, 0.1f));
            _mouthSpark.enabled = false;
            _slashRing = BlockKit.Part(t, "KnifeSlash", BlockKit.Ring, new Color(1f, 0.97f, 0.85f, 0.6f), new Vector3(0f, 0.38f, 0f), Vector3.zero, new Vector3(4f, 1f, 4f), true);
            _slashRing.enabled = false;

            // M20: violation flash / glow shell.
            _glowShell = BlockKit.Part(t, "GlowShell", BlockKit.UnitBox, new Color(1f, 1f, 1f, 0.35f), new Vector3(0f, 0.48f, 0f), Vector3.zero, new Vector3(0.8f, 1.02f, 1.28f), true);
            _glowShell.enabled = false;
            _glowRing = BlockKit.Part(t, "GlowRing", BlockKit.Ring, new Color(1f, 1f, 1f, 0.7f), new Vector3(0f, 0.05f, 0f), Vector3.zero, new Vector3(1.8f, 1f, 1.8f), true);
            _glowRing.enabled = false;

            // Blob shadow lives as a sibling so it stays flat on the ground even when the rig tips over.
            _shadow = BlockKit.Part(parent, "CatShadow" + c.Id, BlockKit.Disc, new Color(0f, 0f, 0f, 0.34f), new Vector3(c.Pos.X, 0.024f, c.Pos.Y), Vector3.zero, new Vector3(0.88f, 1f, 0.94f), true);

            _yaw = 90f - c.Facing * Mathf.Rad2Deg;
        }

        public Vector3 Position3D(Cat c)
        {
            return Root.transform.position;
        }

        public void Update(Cat c, Vec2 prev, Vec2 cur, float alpha, float dt, float time, float animTime, float animDt,
            PropType carriedType = (PropType)0, bool carriedLit = false, float fade = 1f)
        {
            Vec2 p = Vec2.Lerp(prev, cur, alpha);
            _shadow.transform.position = new Vector3(p.X, 0.024f, p.Y);

            if (c.Dead)
            {
                Root.SetActive(true);
                _shadow.enabled = true;
                Root.transform.position = new Vector3(cur.X, 0.16f, cur.Y);
                _yaw = Mathf.LerpAngle(_yaw, 90f - c.Facing * Mathf.Rad2Deg, 1f - Mathf.Exp(-8f * dt));
                Root.transform.rotation = Quaternion.Euler(0f, _yaw, 78f);
                _core.enabled = true;
                _core.transform.localPosition = Vector3.zero;
                _core.transform.localRotation = Quaternion.identity;
                _core.transform.localScale = Vector3.one;
                for (int i = 0; i < 4; i++) _legs[i].enabled = true;
                _tail1.enabled = true;
                _tail2.enabled = true;
                for (int i = 0; i < 4; i++) _spikes[i].enabled = false;
                _flash.enabled = false;
                if (_mouthBell != null) _mouthBell.enabled = false;
                if (_bag != null) _bag.enabled = false;
                DisableM20Parts();
                return;
            }

            if (c.IsHidden)
            {
                Root.SetActive(false);
                _shadow.enabled = false;
                DisableM20Parts();
                return;
            }

            _shadow.enabled = c.State != CatState.Perch;
            Root.SetActive(true);
            Vector3 pos3 = new Vector3(p.X, 0f, p.Y);
            float targetYaw = 90f - c.Facing * Mathf.Rad2Deg;
            _yaw = Mathf.LerpAngle(_yaw, targetYaw, 1f - Mathf.Exp(-14f * dt));

            bool napping = false;
            bool perched = c.State == CatState.Perch;
            float corePitch = 0f;
            float coreScale = 1f;
            float coreRoll = 0f;
            float coreY = 0f;
            bool puff = false;
            bool sharpening = false;
            bool stego = c.StegoTimer > 0f;
            bool playDead = c.State == CatState.PlayDead;
            bool sprinting = c.IsSprinting;
            bool riding = c.SkateRiding && !playDead && !c.IsHidden;
            bool airborne = c.State == CatState.Airborne && !playDead;
            float lift = riding ? 0.13f : 0f;

            if (playDead)
            {
                napping = true;
            }
            else if (perched)
            {
                corePitch = -8f;
            }
            else if (c.State == CatState.Reflex)
            {
                if (c.Reflex == ReflexType.PuffUp) { puff = true; coreScale = 1.24f; }
                else if (c.Reflex == ReflexType.Startle) { corePitch = 8f; }
            }
            else if (c.State == CatState.Grooming)
            {
                if (c.Busy == BusyKind.Nap) napping = true;
                else corePitch = 16f + Mathf.Sin(animTime * 13f + c.Id) * 3f;
            }
            else if (c.State == CatState.Using)
            {
                if (c.Busy == BusyKind.Eat) corePitch = 24f + Mathf.Sin(animTime * 14f + c.Id) * 7f;
                else if (c.Busy == BusyKind.Sharpen) { sharpening = true; corePitch = 7f + Mathf.Sin(animTime * 20f + c.Id) * 3f; }
            }
            else if (c.State == CatState.Normal)
            {
                if (c.HeavyWindup > 0f) { corePitch = -9f; coreY = -0.04f; }
                else if (c.HeavyDashTimer > 0f) { corePitch = 16f; }
                else if (c.HeavyRecover > 0f) { corePitch = 6f; }
                else if (c.HissTimer > 0f) { corePitch = 13f; }
                else if (c.YowlTimer > 0f) { corePitch = -16f; coreScale = 1.1f; }
                else if (c.SkillAnimTimer > 0f) { coreRoll = Mathf.Sin(animTime * 24f + c.Id) * 12f; corePitch = 4f; }
                else if (c.ChewTimer > 0.6f) { corePitch = Mathf.Sin(animTime * 16f + c.Id) * 5f; }
                else if (stego) { corePitch = -10f; coreScale = 1.08f; }
                else if (sprinting) { corePitch = 9f; }
            }

            Vec2 vel = (cur - prev) / Mathf.Max(dt, 0.001f);
            float speed = vel.Length;
            bool moving = c.State == CatState.Normal && speed > 0.25f && !playDead;
            if (moving) _walkPhase += speed * animDt * (sprinting ? 4.2f : 3.0f);
            float legAmp = moving ? Mathf.Clamp(speed * (sprinting ? 11f : 8f), sprinting ? 26f : 12f, 46f) : 0f;
            float swing = legAmp > 0f ? Mathf.Sin(_walkPhase) * legAmp : 0f;
            float sharpSwing = sharpening ? Mathf.Sin(animTime * 26f + c.Id) * 34f : 0f;

            for (int i = 0; i < 4; i++)
            {
                _legs[i].enabled = !napping && !perched && !airborne;
                if (napping || perched || airborne) continue;
                float ang;
                if (sharpening && i < 2) ang = sharpSwing;
                else if (i == 0 || i == 3) ang = swing;
                else ang = -swing;
                _legs[i].transform.localRotation = Quaternion.Euler(ang, 0f, 0f);
                float lx = (i == 0 || i == 3) ? 0.14f : -0.14f;
                float lz = i < 2 ? 0.22f : -0.22f;
                _legs[i].transform.localPosition = new Vector3(lx, 0.34f + lift, lz);
            }

            if (napping)
            {
                _core.transform.localPosition = new Vector3(0f, -0.22f, 0f);
                _core.transform.localRotation = Quaternion.Euler(0f, 0f, 78f);
                _core.transform.localScale = Vector3.one;
                _tail1.enabled = false;
                _tail2.enabled = false;
            }
            else
            {
                _core.transform.localPosition = new Vector3(0f, coreY + lift, c.HeavyDashTimer > 0f ? 0.1f : 0f);
                _core.transform.localRotation = Quaternion.Euler(corePitch, 0f, coreRoll);
                _core.transform.localScale = new Vector3(coreScale, coreScale, coreScale);
                _tail1.enabled = true;
                _tail2.enabled = true;

                float t1 = (puff ? 68f : stego ? 50f : (moving ? 16f + Mathf.Sin(_walkPhase) * 7f : 24f)) + Mathf.Sin(animTime * 3.1f + c.Id) * 7f;
                float t2 = t1 + 18f + Mathf.Sin(animTime * 4.3f + c.Id) * 10f;
                Vector3 tailBase = new Vector3(0f, 0.47f + lift, -0.32f);
                Vector3 tailEnd = PlaceTail(_tail1, tailBase, t1, 0.24f, puff ? 0.14f : 0.10f);
                PlaceTail(_tail2, tailEnd, t2, 0.20f, puff ? 0.13f : 0.09f);
            }

            bool spikesOn = puff || stego || c.SkillAnimTimer > 0f || (c.State == CatState.Reflex && c.Reflex == ReflexType.Startle);
            for (int i = 0; i < 4; i++)
            {
                _spikes[i].enabled = spikesOn;
                if (spikesOn)
                {
                    Color sc = stego ? new Color(1f, 0.78f, 0.22f) : (puff ? Color.Lerp(_coat, WhiteFur, 0.35f) : new Color(1f, 0.55f, 0.3f));
                    BlockKit.SetColor(_spikes[i], sc);
                }
            }

            if (_mouthBell != null)
            {
                _mouthBell.enabled = c.Carry == CarryKind.Bell;
                if (_mouthBell.enabled)
                {
                    _mouthBell.transform.localPosition = new Vector3(Mathf.Sin(_walkPhase) * 0.04f, 0.5f + Mathf.Sin(animTime * 10f) * 0.015f, 0.56f);
                    _mouthBell.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(animTime * 12f + c.Id) * 16f);
                }
            }

            // ---- M20 mouth-carried prop / cloth / balloon / skateboard / knife slash ----
            bool hasCarry = c.Carry == CarryKind.Prop && carriedType != (PropType)0 && !playDead;
            _mouthMain.enabled = hasCarry;
            _mouthTip.enabled = false;
            _mouthSpark.enabled = false;
            if (hasCarry)
            {
                Vector3 mp = new Vector3(0f, 0.51f + Mathf.Sin(_walkPhase) * 0.03f, 0.68f);
                Vector3 ms = new Vector3(0.11f, 0.11f, 0.11f);
                Vector3 mr = Vector3.zero;
                Color mc = new Color(0.92f, 0.9f, 0.86f);
                bool tip = false;
                Vector3 tp = new Vector3(0f, 0.51f, 0.86f);
                Vector3 ts = new Vector3(0.06f, 0.06f, 0.06f);
                Color tc = new Color(0.3f, 0.32f, 0.38f);
                switch (carriedType)
                {
                    case PropType.WaterGun:
                        mp = new Vector3(0f, 0.5f, 0.72f); ms = new Vector3(0.11f, 0.12f, 0.32f); mc = new Color(0.9f, 0.94f, 0.98f);
                        tip = true; tp = new Vector3(0f, 0.5f, 0.93f); ts = new Vector3(0.09f, 0.09f, 0.12f); tc = new Color(0.96f, 0.58f, 0.2f);
                        break;
                    case PropType.LongKnife:
                        mp = new Vector3(0f, 0.5f, 0.96f); ms = new Vector3(0.075f, 0.075f, 1.25f); mc = new Color(0.82f, 0.86f, 0.92f);
                        tip = true; tp = new Vector3(0f, 0.5f, 0.24f); ts = new Vector3(0.1f, 0.1f, 0.26f); tc = new Color(0.42f, 0.26f, 0.16f);
                        break;
                    case PropType.InvisibilityCloak:
                        ms = new Vector3(0.17f, 0.14f, 0.17f); mc = new Color(0.68f, 0.86f, 1f); mr = new Vector3(0f, 0f, 15f);
                        break;
                    case PropType.BananaPeel:
                        ms = new Vector3(0.15f, 0.12f, 0.16f); mc = new Color(0.98f, 0.86f, 0.22f);
                        tip = true; tp = new Vector3(0f, 0.59f, 0.67f); ts = new Vector3(0.05f, 0.12f, 0.05f); tc = new Color(0.46f, 0.34f, 0.16f);
                        break;
                    case PropType.ClothStrip:
                        ms = new Vector3(0.11f, 0.14f, 0.13f); mc = new Color(0.96f, 0.95f, 0.9f); mr = new Vector3(0f, 0f, 20f);
                        tip = true; tp = new Vector3(0f, 0.5f, 0.74f); ts = new Vector3(0.1f, 0.06f, 0.08f); tc = new Color(0.88f, 0.28f, 0.26f);
                        break;
                    case PropType.BouncyGlue:
                        ms = new Vector3(0.13f, 0.16f, 0.13f); mc = new Color(0.24f, 0.82f, 0.62f);
                        tip = true; tp = new Vector3(0f, 0.61f, 0.68f); ts = new Vector3(0.1f, 0.05f, 0.1f); tc = new Color(0.64f, 1f, 0.84f);
                        break;
                    case PropType.Radar:
                        ms = new Vector3(0.15f, 0.055f, 0.15f); mc = new Color(0.32f, 0.95f, 0.56f); mr = new Vector3(16f, 0f, 0f);
                        tip = true; tp = new Vector3(0f, 0.6f, 0.66f); ts = new Vector3(0.06f, 0.06f, 0.06f); tc = Mathf.Sin(time * 8f) > 0f ? new Color(1f, 0.3f, 0.24f) : new Color(0.3f, 0.9f, 0.5f);
                        break;
                    case PropType.Firecracker:
                        ms = new Vector3(0.14f, 0.15f, 0.14f); mc = new Color(0.86f, 0.2f, 0.18f);
                        tip = true; tp = new Vector3(0f, 0.61f, 0.68f); ts = new Vector3(0.11f, 0.04f, 0.11f); tc = new Color(0.96f, 0.78f, 0.26f);
                        break;
                    case PropType.Balloon:
                        ms = new Vector3(0.1f, 0.1f, 0.1f); mc = new Color(0.96f, 0.36f, 0.48f);
                        break;
                    case PropType.Skateboard:
                        ms = new Vector3(0.11f, 0.1f, 0.22f); mc = new Color(0.96f, 0.5f, 0.18f); mr = new Vector3(18f, 0f, 0f);
                        break;
                }
                _mouthMain.transform.localPosition = mp;
                _mouthMain.transform.localScale = ms;
                _mouthMain.transform.localRotation = Quaternion.Euler(mr);
                BlockKit.SetColor(_mouthMain, mc);
                _mouthTip.enabled = tip;
                if (tip)
                {
                    _mouthTip.transform.localPosition = tp;
                    _mouthTip.transform.localScale = ts;
                    BlockKit.SetColor(_mouthTip, tc);
                }
                _mouthSpark.enabled = carriedType == PropType.Firecracker && carriedLit;
                if (_mouthSpark.enabled)
                {
                    bool l = Mathf.Sin(time * 36f + c.Id) > 0f;
                    _mouthSpark.transform.localScale = l ? new Vector3(0.17f, 0.17f, 0.17f) : new Vector3(0.09f, 0.09f, 0.09f);
                    BlockKit.SetColor(_mouthSpark, l ? new Color(1f, 0.95f, 0.55f) : new Color(1f, 0.5f, 0.2f));
                }
            }

            _slashRing.enabled = c.KnifeSpinning && !playDead;
            if (_slashRing.enabled)
            {
                float sc = Cfg.KnifeSpinRadius * 2f;
                _slashRing.transform.localScale = new Vector3(sc, 1f, sc);
                _slashRing.transform.localRotation = Quaternion.Euler(0f, time * 720f, 0f);
                BlockKit.SetColor(_slashRing, new Color(1f, 0.97f, 0.85f, 0.42f + 0.28f * Mathf.Sin(time * 24f)));
            }

            bool clothOn = c.ClothTimer > 0f && !playDead;
            if (_clothRoot.gameObject.activeSelf != clothOn) _clothRoot.gameObject.SetActive(clothOn);
            if (clothOn)
            {
                float sway = Mathf.Sin(time * 7f + c.Id) * 16f;
                _clothTailL.transform.localRotation = Quaternion.Euler(8f + sway * 0.5f, 0f, 18f + sway);
                _clothTailR.transform.localRotation = Quaternion.Euler(8f - sway * 0.5f, 0f, -16f - sway);
            }

            bool balOn = c.BalloonShield && !playDead;
            if (_balloonRoot.gameObject.activeSelf != balOn) _balloonRoot.gameObject.SetActive(balOn);
            if (balOn)
            {
                _balloonRoot.localPosition = new Vector3(Mathf.Sin(time * 2.1f + c.Id) * 0.04f, Mathf.Sin(time * 3f + c.Id) * 0.04f, 0f);
                _balloonRoot.localRotation = Quaternion.Euler(Mathf.Sin(time * 1.6f + c.Id) * 4f, 0f, Mathf.Sin(time * 1.3f + c.Id) * 6f);
            }

            if (_boardRoot.gameObject.activeSelf != riding) _boardRoot.gameObject.SetActive(riding);
            if (riding)
            {
                float roll = (c.SlideVel.X * Mathf.Cos(c.Facing) + c.SlideVel.Y * Mathf.Sin(c.Facing)) * dt * 140f;
                for (int w = 0; w < 4; w++) _boardWheels[w].transform.Rotate(0f, roll, 0f, Space.Self);
                _boardRoot.localRotation = Quaternion.Euler(0f, Mathf.Sin(time * 2f + c.Id) * 2f, Mathf.Sin(time * 5f + c.Id) * 2.5f);
            }

            bool glowOn = c.GlowTimer > 0f && !playDead;
            if (_glowShell != null)
            {
                _glowShell.enabled = glowOn;
                _glowRing.enabled = glowOn;
                if (glowOn)
                {
                    float gp = 0.6f + 0.4f * Mathf.Sin(time * 14f + c.Id);
                    _glowShell.transform.localScale = new Vector3(0.8f + 0.1f * gp, 1.04f + 0.1f * gp, 1.3f + 0.12f * gp);
                    BlockKit.SetColor(_glowShell, new Color(1f, 1f, 1f, 0.24f + 0.34f * gp));
                    _glowRing.transform.localRotation = Quaternion.Euler(0f, time * 110f, 0f);
                    _glowRing.transform.localScale = new Vector3(1.8f + 0.25f * gp, 1f, 1.8f + 0.25f * gp);
                    BlockKit.SetColor(_glowRing, new Color(1f, 1f, 1f, 0.5f + 0.4f * gp));
                }
            }

            bool flash = c.AttackAnimTimer > 0f;
            _flash.enabled = flash;
            if (flash)
            {
                float k = Mathf.Clamp01(c.AttackAnimTimer / 0.34f);
                _flash.transform.localPosition = new Vector3(0f, 0.5f, 0.62f + (1f - k) * 0.36f);
                _flash.transform.localRotation = Quaternion.Euler(20f, 0f, 0f);
                _flash.transform.localScale = new Vector3(0.62f * (0.65f + k * 0.5f), 0.075f, 0.38f);
                BlockKit.SetColor(_flash, new Color(1f, 0.95f, 0.62f, 0.92f * k));
            }

            float shake = puff ? Mathf.Sin(animTime * 70f) * 0.024f : (c.SkillAnimTimer > 0f ? Mathf.Sin(animTime * 60f) * 0.03f : 0f);
            if (perched) pos3 = new Vector3(p.X, 1.95f, p.Y);
            if (airborne)
            {
                float airK = c.AirDuration > 0.01f ? Mathf.Clamp01(1f - c.AirTimer / c.AirDuration) : 0.5f;
                pos3.y += Mathf.Sin(airK * Mathf.PI) * Cfg.TrampolineAirHeight;
            }
            Root.transform.position = pos3 + new Vector3(shake, 0f, 0f);
            Root.transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            if (_bag != null)
            {
                _bag.enabled = c.WearingBag && !playDead;
                if (_bag.enabled) _bag.transform.localPosition = new Vector3(0f, 0.72f + Mathf.Sin(animTime * 5f + c.Id) * 0.012f, 0.36f);
            }

            ApplyFade(c, fade);
        }

        private void DisableM20Parts()
        {
            if (_mouthMain != null) _mouthMain.enabled = false;
            if (_mouthTip != null) _mouthTip.enabled = false;
            if (_mouthSpark != null) _mouthSpark.enabled = false;
            if (_slashRing != null) _slashRing.enabled = false;
            if (_glowShell != null) _glowShell.enabled = false;
            if (_glowRing != null) _glowRing.enabled = false;
            if (_clothRoot != null && _clothRoot.gameObject.activeSelf) _clothRoot.gameObject.SetActive(false);
            if (_balloonRoot != null && _balloonRoot.gameObject.activeSelf) _balloonRoot.gameObject.SetActive(false);
            if (_boardRoot != null && _boardRoot.gameObject.activeSelf) _boardRoot.gameObject.SetActive(false);
        }

        private void ApplyFade(Cat c, float fade)
        {
            float a = Mathf.Clamp01(fade);
            bool transparent = a < 0.98f;
            if (transparent != _fadeTransparent)
            {
                _fadeTransparent = transparent;
                Material m = transparent ? BlockKit.TransMat : BlockKit.OpaqueMat;
                _core.sharedMaterial = m;
                for (int i = 0; i < 4; i++) _legs[i].sharedMaterial = m;
                _tail1.sharedMaterial = m;
                _tail2.sharedMaterial = m;
                if (_bag != null) _bag.sharedMaterial = m;
                if (_mouthMain != null) _mouthMain.sharedMaterial = m;
                if (_mouthTip != null) _mouthTip.sharedMaterial = m;
                if (_bag != null && _bag.transform.childCount > 0)
                {
                    for (int i = 0; i < _bag.transform.childCount; i++)
                    {
                        MeshRenderer mr = _bag.transform.GetChild(i).GetComponent<MeshRenderer>();
                        if (mr != null) mr.sharedMaterial = m;
                    }
                }
            }
            bool fl = c.HitFlashTimer > 0f;
            float mult = fl ? 2.1f : 1f;
            bool glow = c.GlowTimer > 0f;
            Color coreTint = glow ? new Color(1.9f, 1.9f, 1.9f, a) : new Color(mult, mult, mult, a);
            Color lc = new Color(_legCol.r * mult, _legCol.g * mult, _legCol.b * mult, a);
            if (c.IsInvisible && !fl && !glow)
            {
                coreTint = new Color(0.62f, 0.84f, 1f, a);
                lc = new Color(0.55f, 0.78f, 0.98f, a);
            }
            else if (c.State == CatState.Airborne && !fl && !glow)
            {
                coreTint = new Color(0.82f, 0.92f, 1f, a);
                lc = new Color(0.7f, 0.86f, 1f, a);
            }
            BlockKit.SetColor(_core, coreTint);
            if (glow) lc = new Color(Mathf.Min(1f, _legCol.r * 1.7f + 0.3f), Mathf.Min(1f, _legCol.g * 1.7f + 0.3f), Mathf.Min(1f, _legCol.b * 1.7f + 0.3f), a);
            for (int i = 0; i < 4; i++) BlockKit.SetColor(_legs[i], lc);
            BlockKit.SetColor(_tail1, lc);
            BlockKit.SetColor(_tail2, lc);
            if (_mouthBell != null && _mouthBell.enabled) BlockKit.SetColor(_mouthBell, new Color(0.96f, 0.8f, 0.24f, a));
        }

        private static Vector3 PlaceTail(MeshRenderer seg, Vector3 basePos, float angleDeg, float len, float thick)
        {
            float a = angleDeg * Mathf.Deg2Rad;
            Vector3 dir = new Vector3(0f, Mathf.Sin(a), -Mathf.Cos(a));
            Vector3 center = basePos + dir * (len * 0.5f);
            seg.transform.localPosition = center;
            seg.transform.localRotation = Quaternion.LookRotation(dir);
            seg.transform.localScale = new Vector3(thick, thick, len);
            return basePos + dir * len;
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using LaoWu.Core;
using LaoWu.Core.Net;
using UnityEngine;
using UnityEngine.UI;

namespace LaoWu.Game
{
    /// <summary>
    /// Runs a match in true 3D (block/polygon art) for Practice / OfficialHost / OfficialClient.
    /// Adds day-night cycle + night vision, fur particles, speech bubbles, procedural sfx.
    /// </summary>
    public class GameRoot : MonoBehaviour
    {
        private const float CamPitchDeg = 56f;
        private const float CamDist = 30f;
        private const float CamOrthoSize = 8.6f;
        private const int RingPoolSize = 14;
        private const int FurPool = 96;

        private static readonly string[] MeowPhrases = { "啊", "吴", "吴↑", "老吴", "啊囔囔囔", "哦内内个" };

        private GameMode _mode;
        private bool _isPractice;
        private IMatchView _view;
        private Simulation _sim;
        private MatchHost _host;
        private MatchClient _client;
        private MatchConfig _cfg;
        private Cat _localHuman;
        private Camera _cam;

        private GameObject _dynamicRoot;
        private CatRig3D[] _catRigs;
        private PropView3D[] _propViews;
        private VehicleView3D[] _vehicleViews;
        private readonly List<CritterView3D> _critterViews = new List<CritterView3D>();
        private readonly List<LightView> _lightViews = new List<LightView>();
        private readonly List<MeshRenderer> _ringPool = new List<MeshRenderer>();
        private MeshRenderer _zoneFill;
        private MeshRenderer _zoneRing;
        private readonly List<LineRenderer> _gazeLines = new List<LineRenderer>();

        private sealed class LightView
        {
            public MeshRenderer Disc;
            public MeshRenderer Cube;
        }

        private sealed class FurParticle
        {
            public MeshRenderer R;
            public Vector3 Vel;
            public float Life;
            public float MaxLife;
            public float Spin;
            public Vector3 Axis;
        }
        private FurParticle[] _fur;
        private int _furIdx;
        private System.Random _fxRng;

        private float[] _lastHp;
        private bool[] _lastAttackAnim;
        private bool[] _lastHiss;
        private bool[] _lastYowl;
        private float[] _meowTimer;

        private Vec2 _camTarget;
        private Vec2 _camLook;
        private float _animClock;
        private float _shakeTimer;
        private float _shakeMag;
        private MeshRenderer _meteorWarnDisc;
        private MeshRenderer _meteorWarnRing;
        private MeshRenderer _meteorRock;
        private MeshRenderer _meteorFxRing;
        private float _lastMeteorTimer;
        private float[] _lastPropHp;
        private bool[] _propPrevAvail;
        private bool[] _propPrevOn;

        private struct EnvKey
        {
            public float night, bgR, bgG, bgB, dr, dg, db, da, radius, soft, inner;
        }
        private static readonly EnvKey EnvDay = new EnvKey { night = 0f, bgR = 0.09f, bgG = 0.11f, bgB = 0.15f, dr = 0f, dg = 0f, db = 0f, da = 0f, radius = 14f, soft = 0.5f, inner = 0f };
        private static readonly EnvKey EnvDusk = new EnvKey { night = 0.06f, bgR = 0.17f, bgG = 0.10f, bgB = 0.16f, dr = 0.16f, dg = 0.07f, db = 0.2f, da = 0.58f, radius = 8.4f, soft = 0.5f, inner = 0f };
        private static readonly EnvKey EnvNight = new EnvKey { night = 0.34f, bgR = 0.02f, bgG = 0.035f, bgB = 0.09f, dr = 0.01f, dg = 0.02f, db = 0.06f, da = 0.86f, radius = 6.4f, soft = 0.42f, inner = 0f };
        private static readonly EnvKey EnvMidnight = new EnvKey { night = 0.92f, bgR = 0.01f, bgG = 0.06f, bgB = 0.07f, dr = 0f, dg = 0.05f, db = 0.08f, da = 0.9f, radius = 5.4f, soft = 0.42f, inner = 0.07f };
        private bool _useTouchUi;
        private float _acc;
        private float _clientAlpha;
        private float _speedFactor = 1f;
        private int _consumedEvents;
        private bool _resultShown;
        private int _debugTimePhase = -1;

        private Canvas _canvas;
        private GameHud _hud;
        private PlayerInput _input;
        private bool _showDebug;

        private float _elapsed;
        private int _frames;
        private string _smokeOut;
        private float _smokeSeconds = 2.5f;
        private bool _smokeDone;
        private Vec2 _smokeStart;

        private string _shotPath;
        private float _shotDelay = 1.6f;
        private bool _shotDone;
        private float _shotAt;
        private float _quitAfter;
        private int _testRule;
        private float _autoTimer;
        private bool _hasTeleport;
        private Vec2 _teleportPos;
        private string _promoDir;
        private int _promoFrame;
        private float _promoTime;
        private int _promoBeat = -1;
        private int _promoEndFrames;
        private bool _promoRocketCompressed;
        private bool _promoMeteorFollow;

        private GUIStyle _gButton;
        private GUIStyle _gLabel;

        private void Awake()
        {
            Application.runInBackground = true;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Application.targetFrameRate = 60;

            ParseArgs();

            _mode = Session.Mode;
            _isPractice = _mode == GameMode.Practice;

            if (_mode == GameMode.OfficialClient && Session.Client != null && Session.Client.State != null)
            {
                _client = Session.Client;
                _view = _client.State;
                _cfg = _view.Config;
                _sim = null;
            }
            else if (_mode == GameMode.OfficialHost && Session.Host != null)
            {
                _host = Session.Host;
                _sim = _host.Sim;
                _view = _sim;
                _cfg = _sim.Config;
            }
            else
            {
                _mode = GameMode.Practice;
                _isPractice = true;
                if (Session.Config == null)
                {
                    Session.Config = Session.CreatePracticeConfig(Session.PracticeAiCount);
                    Session.PlayerNames = new[] { "玩家1" };
                }
                _cfg = Session.Config;
            }

            if (!string.IsNullOrEmpty(_smokeOut)) _cfg.StartCountdown = 0f;
            if (!string.IsNullOrEmpty(_promoDir))
            {
                _cfg.StartCountdown = 0f;
                _cfg.FirstRuleDelay = 99999f;
                _cfg.RuleInterval = 99999f;
            }
            _fxRng = new System.Random(20261219);
            if (Sfx.Instance == null) gameObject.AddComponent<Sfx>();

            BlockKit.Init();
            SetupCamera();
            BuildStaticWorld();
            StartSimulation();
            SetupUi();

            if (_isPractice && _hasTeleport && _sim != null)
            {
                _sim.DebugTeleportHuman(0, _teleportPos);
                _localHuman = _sim.FindHuman(0);
            }
            if (_localHuman != null) _smokeStart = _localHuman.Pos;
            _camTarget = _localHuman != null ? _localHuman.Pos : Vec2.Zero;
            SnapCamera();
            if (_localHuman != null) _hud.SetVisionTarget(new Vector3(_localHuman.Pos.X, 0.35f, _localHuman.Pos.Y));

            if (!string.IsNullOrEmpty(_smokeOut))
            {
                _input.ForceCommand = true;
                _input.Forced = new InputCommand { MoveX = 1f };
            }
            if (HasArg("-autoplay") && _input != null)
            {
                _input.ForceCommand = true;
            }
            if (!string.IsNullOrEmpty(_promoDir) && _input != null)
            {
                Directory.CreateDirectory(_promoDir);
                Time.captureFramerate = 30;
                Application.targetFrameRate = 30;
                QualitySettings.vSyncCount = 0;
                _input.ForceCommand = true;
                _promoFrame = 0;
                _promoBeat = -1;
                _promoTime = 0f;
                _promoEndFrames = 0;
                GameObject dbgBtn = GameObject.Find("DebugToggle");
                if (dbgBtn != null) dbgBtn.SetActive(false);
            }
            if (HasArg("-showdebug")) _showDebug = true;
            if (_isPractice && _sim != null && _testRule >= 1 && _testRule <= 10) _sim.DebugForceRule((RuleType)_testRule);
            TimeOfDay tod = CurrentTimeOfDay();
            ApplyEnvironment(tod);
            if (_view != null) _hud.UpdateHud(_view, _localHuman, _speedFactor, tod);
        }

        private void ParseArgs()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-smoketest" && i + 1 < args.Length) _smokeOut = args[i + 1];
                if (args[i] == "-shot" && i + 1 < args.Length) _shotPath = args[i + 1];
                if (args[i] == "-shotdelay" && i + 1 < args.Length) float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _shotDelay);
                if (args[i] == "-quitafter" && i + 1 < args.Length) float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _quitAfter);
                if (args[i] == "-promo" && i + 1 < args.Length) _promoDir = args[i + 1];
                if (args[i] == "-testrule" && i + 1 < args.Length) int.TryParse(args[i + 1], out _testRule);
                if (args[i] == "-timephase" && i + 1 < args.Length) int.TryParse(args[i + 1], out _debugTimePhase);
                if (args[i] == "-teleport" && i + 1 < args.Length)
                {
                    string[] parts = args[i + 1].Split(',');
                    float tx, ty;
                    if (parts.Length == 2 && float.TryParse(parts[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out tx) &&
                        float.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out ty))
                    {
                        _hasTeleport = true;
                        _teleportPos = new Vec2(tx, ty);
                    }
                }
            }
        }

        private static bool HasArg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++) if (args[i] == name) return true;
            return false;
        }

        // ------------------------------------------------------------------ scene setup

        private void SetupCamera()
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            _cam = camGo.AddComponent<Camera>();
            _cam.orthographic = true;
            _cam.orthographicSize = CamOrthoSize;
            _cam.nearClipPlane = 0.3f;
            _cam.farClipPlane = 150f;
            _cam.backgroundColor = new Color(0.09f, 0.11f, 0.15f);
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.transform.rotation = Quaternion.Euler(CamPitchDeg, 0f, 0f);
            _cam.transform.position = new Vector3(0f, Mathf.Sin(CamPitchDeg * Mathf.Deg2Rad) * CamDist, -Mathf.Cos(CamPitchDeg * Mathf.Deg2Rad) * CamDist);
            camGo.AddComponent<AudioListener>();
        }

        private void BuildStaticWorld()
        {
            World3D.Build(transform);
        }

        private void SetupUi()
        {
            UiKit.EnsureEventSystem();
            _canvas = UiKit.CreateCanvas("GameCanvas");
            _hud = _canvas.gameObject.AddComponent<GameHud>();
            _useTouchUi = Application.isMobilePlatform || HasArg("-showtouch");
            _hud.Build(_canvas.transform, _isPractice, ToggleDebug, _view);
            _hud.SetCamera(_cam);
            _hud.SetTouchUi(_useTouchUi);

            _input = gameObject.AddComponent<PlayerInput>();
            BuildTouchControls();
        }

        private void ToggleDebug()
        {
            _showDebug = !_showDebug;
        }

        private TouchButton MakeTouchButton(string name, string label, Color color, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, int fontSize)
        {
            Image img = UiKit.CreateImage(_canvas.transform, name, color, SpriteFactory.Circle, anchor, anchor, pivot, pos, size);
            img.raycastTarget = true;
            UiKit.CreateText(img.transform, "Label", label, fontSize, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            return img.gameObject.AddComponent<TouchButton>();
        }

        private void BuildTouchControls()
        {
            bool showTouch = Application.isMobilePlatform || HasArg("-showtouch");
            if (!showTouch) return;

            Image baseImg = UiKit.CreateImage(_canvas.transform, "JoystickBase", new Color(1f, 1f, 1f, 0.22f), SpriteFactory.Circle,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(40f, 40f), new Vector2(300f, 300f));
            baseImg.raycastTarget = true;
            var vj = baseImg.gameObject.AddComponent<VirtualJoystick>();
            vj.radius = 95f;
            Image knob = UiKit.CreateImage(baseImg.transform, "Knob", new Color(1f, 1f, 1f, 0.6f), SpriteFactory.Circle,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(130f, 130f));
            knob.raycastTarget = false;
            vj.knob = knob.rectTransform;
            _input.Joystick = vj;

            Vector2 br = new Vector2(1f, 0f);
            Vector2 bp = new Vector2(1f, 0f);
            _input.AttackButton = MakeTouchButton("AttackButton", "攻击", new Color(0.86f, 0.27f, 0.22f, 0.62f), br, bp, new Vector2(-40f, 40f), new Vector2(160f, 160f), 30);
            _input.HeavyButton = MakeTouchButton("HeavyButton", "重击", new Color(0.92f, 0.5f, 0.18f, 0.62f), br, bp, new Vector2(-200f, 36f), new Vector2(128f, 128f), 26);
            _input.InteractButton = MakeTouchButton("InteractButton", "互动", new Color(0.26f, 0.55f, 0.86f, 0.62f), br, bp, new Vector2(-335f, 48f), new Vector2(120f, 120f), 25);
            _input.SkillButton = MakeTouchButton("SkillButton", "技能", new Color(0.62f, 0.4f, 0.88f, 0.62f), br, bp, new Vector2(-42f, 210f), new Vector2(118f, 118f), 25);
            _input.HissButton = MakeTouchButton("HissButton", "哈", new Color(0.95f, 0.62f, 0.25f, 0.62f), br, bp, new Vector2(-168f, 182f), new Vector2(108f, 108f), 26);
            _input.YowlButton = MakeTouchButton("YowlButton", "老吴", new Color(0.85f, 0.72f, 0.25f, 0.62f), br, bp, new Vector2(-282f, 190f), new Vector2(112f, 112f), 24);
            _input.SprintButton = MakeTouchButton("SprintButton", "跑", new Color(0.3f, 0.7f, 0.55f, 0.58f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(355f, 70f), new Vector2(110f, 110f), 26);
            _input.GroomButton = MakeTouchButton("GroomButton", "舔毛", new Color(0.42f, 0.66f, 0.36f, 0.62f), br, bp, new Vector2(-408f, 172f), new Vector2(106f, 106f), 24);
        }

        // ------------------------------------------------------------------ match lifecycle

        private Cat FindLocalHuman()
        {
            if (_view == null) return null;
            for (int i = 0; i < _view.Cats.Count; i++)
            {
                Cat c = _view.Cats[i];
                if (c.IsHuman && c.PlayerSlot == Session.LocalPlayerSlot) return c;
            }
            return null;
        }

        private void StartSimulation()
        {
            if (_mode == GameMode.Practice)
            {
                _sim = new Simulation(_cfg, Session.PlayerNames);
                _view = _sim;
            }
            _localHuman = FindLocalHuman();
            BuildDynamicViews();
            _acc = 0f;
            _consumedEvents = 0;
            _resultShown = false;
        }

        private void DestroyDynamicViews()
        {
            if (_dynamicRoot != null) Destroy(_dynamicRoot);
            _dynamicRoot = null;
            _catRigs = null;
            _propViews = null;
            _lastPropHp = null;
            _propPrevAvail = null;
            _propPrevOn = null;
            _vehicleViews = null;
            _critterViews.Clear();
            _lightViews.Clear();
            _ringPool.Clear();
            _gazeLines.Clear();
            _zoneFill = null;
            _zoneRing = null;
            _fur = null;
        }

        private void OnRetry()
        {
            if (_mode != GameMode.Practice) return;
            DestroyDynamicViews();
            _hud.HideResult();
            _hud.ClearFeed();
            StartSimulation();
            _camTarget = _localHuman != null ? _localHuman.Pos : Vec2.Zero;
            SnapCamera();
        }

        private void BuildDynamicViews()
        {
            if (_view == null) return;
            _dynamicRoot = new GameObject("Dynamic3D");
            _dynamicRoot.transform.SetParent(transform, false);
            Transform root = _dynamicRoot.transform;

            List<Cat> cats = _view.Cats;
            _catRigs = new CatRig3D[cats.Count];
            _lastHp = new float[cats.Count];
            _lastAttackAnim = new bool[cats.Count];
            _lastHiss = new bool[cats.Count];
            _lastYowl = new bool[cats.Count];
            _meowTimer = new float[cats.Count];
            for (int i = 0; i < cats.Count; i++)
            {
                _catRigs[i] = new CatRig3D(root, cats[i]);
                _lastHp[i] = cats[i].Hp;
                _meowTimer[i] = 2f + (float)_fxRng.NextDouble() * 7f;
            }

            List<Prop> props = _view.Props;
            _propViews = new PropView3D[props.Count];
            _lastPropHp = new float[props.Count];
            _propPrevAvail = new bool[props.Count];
            _propPrevOn = new bool[props.Count];
            for (int i = 0; i < props.Count; i++)
            {
                _propViews[i] = PropView3D.Create(root, props[i]);
                _lastPropHp[i] = props[i].Hp;
                _propPrevAvail[i] = props[i].Available;
                _propPrevOn[i] = props[i].On;
            }

            List<Vehicle> vehicles = _view.Vehicles;
            _vehicleViews = new VehicleView3D[vehicles.Count];
            for (int i = 0; i < vehicles.Count; i++) _vehicleViews[i] = VehicleView3D.Create(root, vehicles[i]);

            _critterViews.Clear();
            _lightViews.Clear();
            _ringPool.Clear();
            _gazeLines.Clear();

            for (int i = 0; i < RingPoolSize; i++)
            {
                MeshRenderer ring = BlockKit.Part(root, "Ring" + i, BlockKit.Ring, Color.white, new Vector3(0f, 0.06f, 0f), Vector3.zero, new Vector3(1f, 1f, 1f), true);
                ring.enabled = false;
                _ringPool.Add(ring);
            }

            _zoneFill = BlockKit.Part(root, "ZoneFill", BlockKit.Disc, new Color(1f, 0.15f, 0.12f, 0.2f), new Vector3(0f, 0.065f, 0f), Vector3.zero, new Vector3(1f, 1f, 1f), true);
            _zoneFill.enabled = false;
            _zoneRing = BlockKit.Part(root, "ZoneRing", BlockKit.Ring, new Color(1f, 0.2f, 0.15f, 0.85f), new Vector3(0f, 0.07f, 0f), Vector3.zero, new Vector3(1f, 1f, 1f), true);
            _zoneRing.enabled = false;

            for (int i = 0; i < 64; i++)
            {
                var go = new GameObject("Gaze" + i);
                go.transform.SetParent(root, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.material = BlockKit.TransMat;
                lr.positionCount = 2;
                lr.useWorldSpace = true;
                lr.startWidth = 0.07f;
                lr.endWidth = 0.07f;
                lr.numCapVertices = 2;
                lr.sortingOrder = 5;
                lr.enabled = false;
                _gazeLines.Add(lr);
            }

            // Meteor warning / falling rock / impact ring
            _meteorWarnDisc = BlockKit.Part(root, "MeteorWarnDisc", BlockKit.Disc, new Color(1f, 0.2f, 0.15f, 0.22f), new Vector3(0f, 0.07f, 0f), Vector3.zero, new Vector3(1f, 1f, 1f), true);
            _meteorWarnDisc.enabled = false;
            _meteorWarnRing = BlockKit.Part(root, "MeteorWarnRing", BlockKit.Ring, new Color(1f, 0.3f, 0.22f, 0.9f), new Vector3(0f, 0.085f, 0f), Vector3.zero, new Vector3(1f, 1f, 1f), true);
            _meteorWarnRing.enabled = false;
            _meteorRock = BlockKit.Part(root, "MeteorRock", BlockKit.UnitBox, new Color(1f, 0.46f, 0.2f), new Vector3(0f, 14f, 0f), new Vector3(20f, 30f, 15f), new Vector3(0.65f, 0.65f, 0.65f));
            _meteorRock.enabled = false;
            _meteorFxRing = BlockKit.Part(root, "MeteorFxRing", BlockKit.Ring, new Color(1f, 0.55f, 0.25f, 1f), new Vector3(0f, 0.09f, 0f), Vector3.zero, new Vector3(1f, 1f, 1f), true);
            _meteorFxRing.enabled = false;
            _lastMeteorTimer = 0f;

            // Fur particle pool
            _fur = new FurParticle[FurPool];
            _furIdx = 0;
            for (int i = 0; i < FurPool; i++)
            {
                MeshRenderer r = BlockKit.Part(root, "Fur" + i, BlockKit.UnitBox, Color.white, new Vector3(0f, -5f, 0f), Vector3.zero, new Vector3(0.1f, 0.02f, 0.15f));
                r.enabled = false;
                _fur[i] = new FurParticle { R = r, Life = 0f };
            }
        }

        // ------------------------------------------------------------------ day / night

        private TimeOfDay CurrentTimeOfDay()
        {
            if (_debugTimePhase >= 0 && _debugTimePhase <= 3) return (TimeOfDay)_debugTimePhase;
            if (_view == null) return TimeOfDay.Day;
            float dur = _view.Config.MatchDuration;
            float p = dur > 1f ? Mathf.Clamp01(_view.Time / dur) : 0f;
            if (p < 0.30f) return TimeOfDay.Day;
            if (p < 0.55f) return TimeOfDay.Dusk;
            if (p < 0.80f) return TimeOfDay.Night;
            return TimeOfDay.Midnight;
        }

        private static float NightVisionAmount(TimeOfDay tod)
        {
            switch (tod)
            {
                case TimeOfDay.Dusk: return 0.06f;
                case TimeOfDay.Night: return 0.34f;
                case TimeOfDay.Midnight: return 0.92f;
                default: return 0f;
            }
        }

        private static EnvKey LerpEnv(EnvKey a, EnvKey b, float t)
        {
            t = Mathf.Clamp01(t);
            return new EnvKey
            {
                night = Mathf.Lerp(a.night, b.night, t),
                bgR = Mathf.Lerp(a.bgR, b.bgR, t), bgG = Mathf.Lerp(a.bgG, b.bgG, t), bgB = Mathf.Lerp(a.bgB, b.bgB, t),
                dr = Mathf.Lerp(a.dr, b.dr, t), dg = Mathf.Lerp(a.dg, b.dg, t), db = Mathf.Lerp(a.db, b.db, t),
                da = Mathf.Lerp(a.da, b.da, t), radius = Mathf.Lerp(a.radius, b.radius, t),
                soft = Mathf.Lerp(a.soft, b.soft, t), inner = Mathf.Lerp(a.inner, b.inner, t)
            };
        }

        private void ApplyEnvironment(TimeOfDay tod)
        {
            if (_cam == null) return;
            float p = _view != null && _view.Config.MatchDuration > 1f ? Mathf.Clamp01(_view.Time / _view.Config.MatchDuration) : 0f;
            EnvKey k;
            if (_debugTimePhase >= 0 && _debugTimePhase <= 3)
            {
                k = _debugTimePhase == 0 ? EnvDay : (_debugTimePhase == 1 ? EnvDusk : (_debugTimePhase == 2 ? EnvNight : EnvMidnight));
            }
            else
            {
                // Smooth 6%-of-match transition windows around each boundary; the lit camera circle shrinks gradually.
                const float w = 0.030f;
                if (p < 0.30f - w) k = EnvDay;
                else if (p < 0.30f + w) k = LerpEnv(EnvDay, EnvDusk, (p - (0.30f - w)) / (2f * w));
                else if (p < 0.55f - w) k = EnvDusk;
                else if (p < 0.55f + w) k = LerpEnv(EnvDusk, EnvNight, (p - (0.55f - w)) / (2f * w));
                else if (p < 0.80f - w) k = EnvNight;
                else if (p < 0.80f + w) k = LerpEnv(EnvNight, EnvMidnight, (p - (0.80f - w)) / (2f * w));
                else k = EnvMidnight;
            }
            Shader.SetGlobalFloat("_LaoWuNight", k.night);
            _cam.backgroundColor = new Color(k.bgR, k.bgG, k.bgB);
            if (_hud != null) _hud.SetLighting(tod, new Color(k.dr, k.dg, k.db), k.da, k.radius, k.soft, k.inner);
        }

        // ------------------------------------------------------------------ main loop

        private void Update()
        {
            _frames++;
            _elapsed += Time.deltaTime;
            if (_promoDir != null)
            {
                _promoTime = _promoFrame / 30f;
                PromoScript(_promoTime);
            }

            if (Input.GetKeyDown(KeyCode.Escape) && string.IsNullOrEmpty(_smokeOut) && _quitAfter <= 0f)
            {
                Session.ReturnToMenu();
                return;
            }
            if (_isPractice && Input.GetKeyDown(KeyCode.F1)) _showDebug = !_showDebug;

            if (_mode == GameMode.OfficialClient) UpdateClient();
            else UpdateAuthoritative();

            if (!string.IsNullOrEmpty(_smokeOut) && !_smokeDone && _elapsed >= _smokeSeconds)
            {
                _smokeDone = true;
                WriteSmokeReport();
                Application.Quit(0);
            }

            if (!string.IsNullOrEmpty(_shotPath))
            {
                if (!_shotDone && _elapsed >= _shotDelay)
                {
                    _shotDone = true;
                    _shotAt = _elapsed;
                    string dir = Path.GetDirectoryName(_shotPath);
                    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                    ScreenCapture.CaptureScreenshot(_shotPath);
                }
                else if (_shotDone && _elapsed >= _shotAt + 0.8f)
                {
                    Application.Quit(0);
                }
            }

            if (_quitAfter > 0f && _elapsed >= _quitAfter)
            {
                _quitAfter = 0f;
                Application.Quit(0);
            }

            if (!string.IsNullOrEmpty(_promoDir))
            {
                if (_promoFrame < 300)
                {
                    string ppath = Path.Combine(_promoDir, "f_" + _promoFrame.ToString("0000") + ".png");
                    ScreenCapture.CaptureScreenshot(ppath);
                    _promoFrame++;
                }
                else
                {
                    _promoEndFrames++;
                    if (_promoEndFrames >= 4) Application.Quit(0);
                }
            }
        }

        private void PromoTeleport(Vec2 pos)
        {
            if (_sim == null) return;
            _sim.DebugTeleportHuman(0, pos);
            _localHuman = _sim.FindHuman(0);
            if (_localHuman == null) return;
            _camTarget = _localHuman.Pos;
            _camLook = Vec2.Zero;
            SnapCamera();
            _hud.SetVisionTarget(new Vector3(_localHuman.Pos.X, 0.35f, _localHuman.Pos.Y));
        }

        private void PromoPlaceAi(Vec2 center, int count, float radius, float phase, float cooldown)
        {
            if (_sim == null) return;
            int placed = 0;
            for (int i = 0; i < _sim.Cats.Count && placed < count; i++)
            {
                Cat c = _sim.Cats[i];
                if (c.IsHuman || c.Dead) continue;
                float ang = phase + placed * (Mathf.PI * 2f / Mathf.Max(1, count));
                c.Pos = _sim.ResolveStaticCollision(center + new Vec2(Mathf.Cos(ang), Mathf.Sin(ang)) * radius, 0.45f);
                c.State = CatState.Normal;
                c.Busy = BusyKind.None;
                c.UnderBoxId = -1;
                c.UnderVehicleId = -1;
                c.Reflex = ReflexType.None;
                c.StressDashTimer = 0f;
                c.AiIdleTimer = 0f;
                c.AiAggroTargetId = -1;
                c.AiAggroTimer = 0f;
                c.AiStandoffTimer = 0f;
                c.AiStandoffTargetId = -1;
                c.AiDistractTimer = 0f;
                c.AiActivityTargetLandmark = -1;
                c.AttackCooldown = cooldown;
                c.Vel = Vec2.Zero;
                placed++;
            }
        }

        private InputCommand PromoInput(float t)
        {
            var cmd = new InputCommand();
            if (t < 1.8f)
            {
                cmd.MoveX = 0.25f;
                if (t >= 0.55f && t < 0.72f) cmd.Hiss = true;
                if (t >= 0.95f && t < 1.12f) cmd.Yowl = true;
            }
            else if (t < 4.0f)
            {
                if (t >= 2.30f && t < 2.44f) cmd.Interact = true;
                if (t > 3.0f) cmd.MoveX = 0.25f;
            }
            else if (t < 5.8f)
            {
                cmd.MoveX = 0.28f;
                cmd.MoveY = 0.1f;
                if (t >= 4.45f && t < 4.6f) cmd.Hiss = true;
            }
            else if (t < 8.8f)
            {
                if (t >= 6.10f && t < 6.24f) cmd.Interact = true;
            }
            else
            {
                if (t >= 9.05f && t < 9.2f) cmd.Yowl = true;
            }
            return cmd;
        }

        private void PromoScript(float t)
        {
            if (_sim == null) return;
            int beat = t < 1.8f ? 0 : (t < 4.0f ? 1 : (t < 5.8f ? 2 : (t < 8.8f ? 3 : 4)));
            if (beat != _promoBeat)
            {
                _promoBeat = beat;
                _debugTimePhase = beat == 2 ? 2 : (beat == 4 ? 3 : 0);
                _sim.DebugForceRule(RuleType.None);
                if (beat == 0)
                {
                    PromoTeleport(new Vec2(0f, -0.5f));
                    if (_localHuman != null) _localHuman.Facing = 0f;
                    PromoPlaceAi(new Vec2(0f, -0.5f), 7, 1.9f, 0.3f, 2.0f);
                }
                else if (beat == 1)
                {
                    _sim.DebugButtonOutcome = 0; // guaranteed mouse swarm
                    PromoTeleport(new Vec2(-42.0f, 15.25f));
                    if (_localHuman != null) _localHuman.Facing = (float)(Math.PI * 0.5);
                    PromoPlaceAi(new Vec2(-40.6f, 13.9f), 5, 2.6f, 0.9f, 3f);
                }
                else if (beat == 2)
                {
                    PromoTeleport(new Vec2(0f, -0.5f));
                    PromoPlaceAi(new Vec2(0f, -0.5f), 8, 2.1f, 0.2f, 3f);
                }
                else if (beat == 3)
                {
                    Prop rocket = null;
                    for (int i = 0; i < _sim.Props.Count; i++) if (_sim.Props[i].Type == PropType.Rocket) { rocket = _sim.Props[i]; break; }
                    if (rocket != null)
                    {
                        _promoRocketCompressed = false;
                        _promoMeteorFollow = false;
                        PromoTeleport(new Vec2(rocket.Pos.X, rocket.Pos.Y - (rocket.Radius + 0.55f)));
                        if (_localHuman != null) _localHuman.Facing = (float)(Math.PI * 0.5);
                        PromoPlaceAi(new Vec2(rocket.Pos.X - 1.6f, rocket.Pos.Y - 1.4f), 3, 2.0f, 0.5f, 3f);
                    }
                }
                else
                {
                    PromoTeleport(new Vec2(0f, -0.5f));
                    PromoPlaceAi(new Vec2(0f, -0.5f), 8, 1.9f, 0.15f, 3f);
                }
            }
            if (beat == 2 && t >= 4.92f) _debugTimePhase = 3;
            if (beat == 3)
            {
                Prop rocket = null;
                for (int i = 0; i < _sim.Props.Count; i++) if (_sim.Props[i].Type == PropType.Rocket) { rocket = _sim.Props[i]; break; }
                if (rocket != null && !rocket.Available && !_promoRocketCompressed && t >= 6.24f)
                {
                    // Promo edit: shorten the launch so the meteor lands inside the 10 second clip.
                    rocket.Timer = 1.55f;
                    _promoRocketCompressed = true;
                }
                if (t >= 6.30f && !_promoMeteorFollow)
                {
                    // Promo edit: land the meteor on the central plaza so the warning, falling rock and blast are on camera.
                    _promoMeteorFollow = true;
                    Vec2 mp = new Vec2(3.0f, 1.0f);
                    _sim.DebugTriggerMeteor(mp, 2.0f);
                    PromoPlaceAi(mp, 4, 1.6f, 0.6f, 3f);
                    PromoTeleport(new Vec2(6.8f, -0.8f));
                    if (_localHuman != null) _localHuman.Facing = (float)(Math.PI * 0.8);
                }
            }
        }

        private void UpdateAuthoritative()
        {
            if (_input != null && _sim != null)
            {
                if (_promoDir != null) _input.Forced = PromoInput(_promoTime);
                else if (_input.ForceCommand && HasArg("-autoplay")) _input.Forced = AutoPlayCommand();
                _sim.SetHumanInput(0, _input.Read());
            }
            if (_sim == null) return;

            float dt = _cfg.TickSeconds;
            float delta = Mathf.Min(Time.deltaTime, 0.1f);
            _acc += delta * _speedFactor;
            int steps = 0;
            while (_acc >= dt && steps < 8)
            {
                if (_host != null) _host.ApplyNetInputs();
                _sim.Step();
                if (_host != null) _host.AfterSimStep();
                _acc -= dt;
                steps++;
                ConsumeEvents();
            }
            if (steps >= 8) _acc = 0f;
            float alpha = Mathf.Clamp01(_acc / dt);

            TimeOfDay tod = CurrentTimeOfDay();
            ApplyEnvironment(tod);
            RenderWorld(alpha);
            UpdateCamera(alpha);
            _hud.UpdateHud(_view, _localHuman, _speedFactor, tod);

            if (_view.Result.Ended && !_resultShown)
            {
                _resultShown = true;
                _hud.ShowResult(_view, _isPractice, OnRetry, Session.ReturnToMenu, BuildStatsLine());
            }
        }

        private string BuildStatsLine()
        {
            if (_view == null) return "";
            int sec = (int)Math.Round(Math.Min(_view.Time, _view.Config.MatchDuration));
            string time = (sec / 60).ToString("00") + ":" + (sec % 60).ToString("00");
            int kills = _localHuman != null ? _localHuman.Kills : 0;
            Cat h = _localHuman;
            string score = h != null
                ? ("\n积分 " + h.ScoreTotal + "（隐藏 " + h.ScoreHide + " · 探索 " + h.ScoreExplore + " · 守则 " + h.ScoreRules + " · 互动 " + h.ScoreItems + " · 对抗 " + h.ScoreCombat + "）")
                : "";
            return "存活时间 " + time + "　　击杀 " + kills + score;
        }

        private InputCommand AutoPlayCommand()
        {
            _autoTimer += Time.deltaTime;
            float ang = _autoTimer * 0.9f;
            return new InputCommand
            {
                MoveX = (float)Math.Cos(ang),
                MoveY = (float)Math.Sin(ang),
                Attack = false,
                Interact = false
            };
        }

        private void UpdateClient()
        {
            if (_client == null) return;
            if (_input != null)
            {
                if (_input.ForceCommand && HasArg("-autoplay")) _input.Forced = AutoPlayCommand();
                _client.SendInput(_input.Read());
            }
            _client.Pump(Time.time);
            if (_client.State != null)
            {
                _view = _client.State;
                if (_localHuman == null) _localHuman = FindLocalHuman();
                float dt = Mathf.Max(0.001f, _view.Config.TickSeconds);
                _clientAlpha = Mathf.Clamp01((Time.time - _client.State.LastSnapshotLocalTime) / dt);
            }
            ConsumeEvents();
            if (_view == null) return;

            TimeOfDay tod = CurrentTimeOfDay();
            ApplyEnvironment(tod);
            RenderWorld(_clientAlpha);
            UpdateCamera(_clientAlpha);
            _hud.UpdateHud(_view, _localHuman, 1f, tod);

            if (_view.Result.Ended && !_resultShown)
            {
                _resultShown = true;
                _hud.ShowResult(_view, false, null, Session.ReturnToMenu, BuildStatsLine());
            }
        }

        private void ConsumeEvents()
        {
            if (_view == null) return;
            List<GameEvent> events = _view.Events;
            while (_consumedEvents < events.Count)
            {
                GameEvent e = events[_consumedEvents];
                _consumedEvents++;
                Color col;
                switch (e.Kind)
                {
                    case SimEventKind.RuleStart: col = new Color(1f, 0.86f, 0.35f); break;
                    case SimEventKind.Violation: col = new Color(1f, 0.42f, 0.36f); break;
                    case SimEventKind.Death: col = new Color(0.86f, 0.86f, 0.9f); break;
                    case SimEventKind.Reflex: col = new Color(0.55f, 0.88f, 1f); break;
                    case SimEventKind.Groom: col = new Color(0.6f, 1f, 0.7f); break;
                    case SimEventKind.Item: col = new Color(0.98f, 0.9f, 0.55f); break;
                    case SimEventKind.Skill: col = new Color(0.85f, 0.62f, 1f); break;
                    case SimEventKind.MatchEnd: col = new Color(1f, 0.86f, 0.35f); break;
                    default: col = new Color(0.72f, 0.76f, 0.82f); break;
                }
                _hud.PushFeed(e.Text, col);

                if (e.Kind == SimEventKind.Skill && e.CatId >= 0 && e.CatId < _view.Cats.Count)
                {
                    Cat sc = _view.Cats[e.CatId];
                    string shortName = null;
                    if (e.Text.Contains("老吴撼地掌")) shortName = "老吴撼地掌！";
                    else if (e.Text.Contains("脊背龙模式")) shortName = "脊背龙模式！";
                    else if (e.Text.Contains("装死")) shortName = "装死…";
                    else if (e.Text.Contains("鱼尾鞭")) shortName = "鱼尾鞭！";
                    if (shortName != null)
                    {
                        _hud.PushBubble(shortName, new Vector3(sc.Pos.X, 0f, sc.Pos.Y), new Color(0.86f, 0.62f, 1f, 1f));
                        if (Sfx.Instance != null) Sfx.Instance.PlayYowl();
                    }
                }
                else if (e.Kind == SimEventKind.Info && e.Text.Contains("被砸到了"))
                {
                    if (Sfx.Instance != null) Sfx.Instance.PlayBell();
                }
            }
            if (_host != null)
            {
                List<string> notices = _host.DrainNotices();
                for (int i = 0; i < notices.Count; i++) _hud.PushFeed(notices[i], new Color(0.8f, 0.82f, 0.9f));
            }
        }

        // ------------------------------------------------------------------ rendering & fx

        private void SpawnFur(Vec2 pos, Color coat, int count)
        {
            if (_fur == null) return;
            for (int k = 0; k < count; k++)
            {
                FurParticle f = _fur[_furIdx];
                _furIdx = (_furIdx + 1) % _fur.Length;
                float ang = (float)(_fxRng.NextDouble() * Math.PI * 2.0);
                float sp = 1.1f + (float)_fxRng.NextDouble() * 2.1f;
                f.Vel = new Vector3(Mathf.Cos(ang) * sp, 2.2f + (float)_fxRng.NextDouble() * 2.2f, Mathf.Sin(ang) * sp);
                f.MaxLife = 0.8f + (float)_fxRng.NextDouble() * 0.45f;
                f.Life = f.MaxLife;
                f.Spin = 240f + (float)_fxRng.NextDouble() * 320f;
                f.Axis = new Vector3((float)_fxRng.NextDouble() - 0.5f, (float)_fxRng.NextDouble() - 0.5f, (float)_fxRng.NextDouble() - 0.5f).normalized;
                f.R.enabled = true;
                f.R.transform.position = new Vector3(pos.X + ((float)_fxRng.NextDouble() - 0.5f) * 0.3f, 0.55f, pos.Y + ((float)_fxRng.NextDouble() - 0.5f) * 0.3f);
                f.R.transform.localScale = new Vector3(0.19f, 0.045f, 0.27f);
                f.R.transform.rotation = Quaternion.Euler((float)_fxRng.NextDouble() * 180f, (float)_fxRng.NextDouble() * 360f, 0f);
                // mix bright white/cream tufts so the shed fur reads clearly against any coat or ground
                float light = k % 4 == 0 ? 0.75f + (float)_fxRng.NextDouble() * 0.25f : (float)_fxRng.NextDouble() * 0.35f;
                BlockKit.SetColor(f.R, Color.Lerp(coat, Color.white, light));
            }
        }

        private void PropFx(int i, Prop p)
        {
            if (_propPrevAvail == null || i >= _propPrevAvail.Length) return;
            bool prevAvail = _propPrevAvail[i];
            bool prevOn = _propPrevOn[i];
            float prevHp = _lastPropHp[i];
            switch (p.Type)
            {
                case PropType.WaterGun:
                    if (p.Hp < prevHp - 0.5f)
                    {
                        SpawnFur(p.Pos, new Color(0.45f, 0.76f, 1f), 10);
                        SpawnFur(p.Pos, new Color(0.8f, 0.93f, 1f), 5);
                        if (Sfx.Instance != null) Sfx.Instance.PlayHit();
                    }
                    break;
                case PropType.Rocket:
                    if (prevAvail && !p.Available)
                    {
                        SpawnFur(p.Pos, new Color(0.86f, 0.86f, 0.92f), 14);
                        SpawnFur(p.Pos, new Color(1f, 0.62f, 0.3f), 8);
                        if (Sfx.Instance != null) Sfx.Instance.PlayYowl();
                    }
                    break;
                case PropType.Firecracker:
                    if (prevOn && !p.On && !p.Available)
                    {
                        SpawnFur(p.Pos, new Color(1f, 0.5f, 0.2f), 24);
                        SpawnFur(p.Pos, new Color(0.96f, 0.86f, 0.4f), 12);
                        if (Sfx.Instance != null) { Sfx.Instance.PlayHit(); Sfx.Instance.PlayHiss(); }
                        if (_localHuman != null && Vec2.Distance(_localHuman.Pos, p.Pos) < 12f) { _shakeTimer = 0.28f; _shakeMag = 0.3f; }
                    }
                    break;
                case PropType.ShockBox:
                    if (prevAvail && !p.Available)
                    {
                        SpawnFur(p.Pos, new Color(1f, 0.93f, 0.35f), 16);
                        SpawnFur(p.Pos, new Color(0.75f, 0.92f, 1f), 6);
                        if (Sfx.Instance != null) Sfx.Instance.PlayHit();
                    }
                    break;
                case PropType.MysteryButton:
                    if (prevAvail && !p.Available) SpawnFur(p.Pos, new Color(1f, 0.82f, 0.38f), 8);
                    break;
                case PropType.Balloon:
                    if (prevAvail && !p.Available) SpawnFur(p.Pos, new Color(1f, 0.5f, 0.66f), 10);
                    break;
                case PropType.Frisbee:
                    if (prevAvail && !p.Available) SpawnFur(p.Pos, new Color(1f, 0.62f, 0.26f), 6);
                    break;
            }
            _propPrevAvail[i] = p.Available;
            _propPrevOn[i] = p.On;
            _lastPropHp[i] = p.Hp;
        }

        private void UpdateMeteorView(float dt)
        {
            if (_view == null || _meteorRock == null) return;
            Vec2 mp = _view.MeteorPos;
            float mt = _view.MeteorTimer;
            float fx = _view.MeteorFxTimer;
            if (mt > 0f)
            {
                float rad = _cfg != null ? _cfg.MeteorRadius : 3.0f;
                float warn = _cfg != null ? Mathf.Max(0.1f, _cfg.MeteorWarnTime) : 2f;
                _meteorWarnDisc.enabled = true;
                _meteorWarnRing.enabled = true;
                _meteorWarnDisc.transform.position = new Vector3(mp.X, 0.07f, mp.Y);
                _meteorWarnDisc.transform.localScale = new Vector3(rad * 2f, 1f, rad * 2f);
                float pulse = 0.72f + 0.28f * Mathf.Sin(Time.time * 12f);
                _meteorWarnRing.transform.position = new Vector3(mp.X, 0.085f, mp.Y);
                _meteorWarnRing.transform.localScale = new Vector3(rad * 2f * pulse, 1f, rad * 2f * pulse);
                _meteorWarnRing.transform.Rotate(0f, 90f * dt, 0f);
                float k = Mathf.Clamp01(mt / warn);
                _meteorRock.enabled = true;
                _meteorRock.transform.position = new Vector3(mp.X, 0.35f + k * 14f, mp.Y);
                _meteorRock.transform.Rotate(260f * dt, 200f * dt, 140f * dt, Space.World);
                float sc = 0.55f + 0.25f * (1f - k);
                _meteorRock.transform.localScale = new Vector3(sc, sc, sc);
            }
            else
            {
                if (_meteorWarnDisc.enabled) _meteorWarnDisc.enabled = false;
                if (_meteorWarnRing.enabled) _meteorWarnRing.enabled = false;
                if (_meteorRock.enabled) _meteorRock.enabled = false;
            }
            if (fx > 0f)
            {
                float k = Mathf.Clamp01(fx / 1.2f);
                float rad = _cfg != null ? _cfg.MeteorRadius : 3.0f;
                if (!_meteorFxRing.enabled) _meteorFxRing.enabled = true;
                _meteorFxRing.transform.position = new Vector3(mp.X, 0.09f, mp.Y);
                _meteorFxRing.transform.rotation = Quaternion.identity;
                float sc = rad * 2f * (1.75f - k * 0.75f);
                _meteorFxRing.transform.localScale = new Vector3(sc, 1f, sc);
                BlockKit.SetColor(_meteorFxRing, new Color(1f, 0.55f, 0.25f, k));
            }
            else if (_meteorFxRing.enabled)
            {
                _meteorFxRing.enabled = false;
            }
            // Impact happened this frame: debris burst, sound and a camera jolt nearby.
            if (_lastMeteorTimer > 0f && mt <= 0f && fx > 0f)
            {
                SpawnFur(mp, new Color(1f, 0.55f, 0.25f), 24);
                SpawnFur(mp, new Color(0.34f, 0.32f, 0.35f), 14);
                if (Sfx.Instance != null) { Sfx.Instance.PlayHit(); Sfx.Instance.PlayYowl(); }
                if (_localHuman != null && Vec2.Distance(_localHuman.Pos, mp) < 16f)
                {
                    _shakeTimer = 0.32f;
                    _shakeMag = 0.34f;
                }
            }
            _lastMeteorTimer = mt;
        }

        private void UpdateFur(float dt)
        {
            if (_fur == null) return;
            for (int i = 0; i < _fur.Length; i++)
            {
                FurParticle f = _fur[i];
                if (f.Life <= 0f) continue;
                f.Life -= dt;
                if (f.Life <= 0f)
                {
                    f.R.enabled = false;
                    continue;
                }
                f.Vel.y -= 8f * dt;
                Vector3 p = f.R.transform.position + f.Vel * dt;
                if (p.y < 0.03f) { p.y = 0.03f; f.Vel = new Vector3(f.Vel.x * 0.6f, 0f, f.Vel.z * 0.6f); }
                f.R.transform.position = p;
                f.R.transform.Rotate(f.Axis, f.Spin * dt, Space.World);
                float k = Mathf.Clamp01(f.Life / f.MaxLife);
                f.R.transform.localScale = new Vector3(0.19f * (0.55f + k * 0.45f), 0.045f, 0.27f * (0.55f + k * 0.45f));
            }
        }

        private void RenderWorld(float alpha)
        {
            if (_view == null || _catRigs == null) return;
            float time = Time.time;
            float rdt = Mathf.Min(Time.deltaTime, 0.1f);
            // All character/prop animations run at half speed on their own clock; gameplay timers stay real-time.
            float animDt = rdt * 0.5f;
            _animClock += animDt;
            float animTime = _animClock;

            List<Cat> cats = _view.Cats;

            // --- HP drop detection => fur particles + hit sound ---
            for (int i = 0; i < _lastHp.Length && i < cats.Count; i++)
            {
                Cat c = cats[i];
                if (c.Hp < _lastHp[i] - 0.05f)
                {
                    Vec2 p = Vec2.Lerp(_view.GetPrevCatPos(i), c.Pos, alpha);
                    SpawnFur(p, CatRig3D.CoatOf(c.ColorIndex), c.Hp <= 0f ? 26 : 18);
                    if (Sfx.Instance != null) Sfx.Instance.PlayHit();
                    bool isLocal = _localHuman != null && c.Id == _localHuman.Id;
                    if (isLocal)
                    {
                        _shakeTimer = 0.16f;
                        _shakeMag = 0.22f;
                        _hud.FlashDamage(1f);
                    }
                    else if (_localHuman != null && Vec2.Distance(c.Pos, _localHuman.Pos) < 3.2f)
                    {
                        _shakeTimer = 0.1f;
                        _shakeMag = 0.10f;
                    }
                }
                _lastHp[i] = c.Hp;
            }

            // --- cats ---
            for (int i = 0; i < _catRigs.Length && i < cats.Count; i++)
            {
                Cat c = cats[i];
                _catRigs[i].Update(c, _view.GetPrevCatPos(i), c.Pos, alpha, rdt, time, animTime, animDt);

                // speech / sound cues driven by state transitions
                bool atk = c.AttackAnimTimer > 0f;
                if (atk && !_lastAttackAnim[i] && !c.Dead && !c.IsHidden)
                {
                    _hud.PushBubble("哈！", new Vector3(c.Pos.X, 0f, c.Pos.Y), new Color(1f, 0.58f, 0.38f, 1f));
                    if (Sfx.Instance != null) Sfx.Instance.PlayHiss();
                }
                _lastAttackAnim[i] = atk;
                bool hiss = c.HissTimer > 0f;
                if (hiss && !_lastHiss[i] && !c.Dead)
                {
                    _hud.PushBubble("哈！！", new Vector3(c.Pos.X, 0f, c.Pos.Y), new Color(1f, 0.45f, 0.3f, 1f));
                    if (Sfx.Instance != null) Sfx.Instance.PlayHiss();
                }
                _lastHiss[i] = hiss;
                bool yowl = c.YowlTimer > 0f;
                if (yowl && !_lastYowl[i] && !c.Dead)
                {
                    _hud.PushBubble("老吴——！", new Vector3(c.Pos.X, 0f, c.Pos.Y), new Color(1f, 0.86f, 0.35f, 1f));
                    if (Sfx.Instance != null) Sfx.Instance.PlayYowl();
                }
                _lastYowl[i] = yowl;

                // random meows when nearby & visible
                if (_meowTimer != null && i < _meowTimer.Length && !c.Dead && !c.IsHidden)
                {
                    _meowTimer[i] -= rdt;
                    if (_meowTimer[i] <= 0f)
                    {
                        _meowTimer[i] = 6f + (float)_fxRng.NextDouble() * 8f;
                        float dc = Vec2.Distance(c.Pos, _camTarget);
                        if (dc < 14f)
                        {
                            string phrase;
                            bool nearFish = false;
                            List<Prop> ps = _view.Props;
                            for (int k = 0; k < ps.Count; k++)
                            {
                                if (ps[k].Type == PropType.FishStall && Vec2.Distance(ps[k].Pos, c.Pos) < 3.4f) { nearFish = true; break; }
                            }
                            if (nearFish && _fxRng.NextDouble() < 0.6) phrase = "我要鱼";
                            else phrase = MeowPhrases[_fxRng.Next(MeowPhrases.Length)];
                            _hud.PushBubble(phrase, new Vector3(c.Pos.X, 0f, c.Pos.Y), new Color(0.96f, 0.96f, 1f, 0.95f));
                            if (Sfx.Instance != null) Sfx.Instance.PlayMeow();
                        }
                    }
                }
            }

            UpdateMeteorView(rdt);
            UpdateFur(rdt);

            // --- vehicles ---
            List<Vehicle> vehs = _view.Vehicles;
            for (int i = 0; i < _vehicleViews.Length && i < vehs.Count; i++)
            {
                _vehicleViews[i].Update(vehs[i], _view.GetPrevVehiclePos(i), vehs[i].Pos, alpha, animTime);
            }

            // --- props ---
            List<Prop> props = _view.Props;
            for (int i = 0; i < _propViews.Length && i < props.Count; i++)
            {
                _propViews[i].Update(props[i], animTime);
                PropFx(i, props[i]);
            }

            // --- interactable prompts + white rim highlights ---
            PromptInfo prompt = PromptLogic.Build(_view, _localHuman, _useTouchUi);
            _hud.SetPrompt(prompt, _localHuman);
            for (int i = 0; i < _propViews.Length && i < props.Count; i++)
            {
                Prop p = props[i];
                if (!Prop.IsInteractiveType(p.Type)) continue;
                float strength = 0f;
                if (_localHuman != null && !_localHuman.Dead)
                {
                    if (i == prompt.PropId && prompt.Highlight) strength = 1f;
                    else if (!_localHuman.IsHidden && _localHuman.State != CatState.InBox && _localHuman.State != CatState.Perch)
                    {
                        float d = Vec2.Distance(_localHuman.Pos, p.Pos);
                        if (d < 5.0f) strength = Mathf.Clamp01(1f - (d - 1.5f) / 3.5f) * 0.55f;
                    }
                }
                _propViews[i].SetHighlight(strength, time);
            }

            // --- critters ---
            List<Critter> critters = _view.Critters;
            for (int i = 0; i < critters.Count; i++)
            {
                Critter cr = critters[i];
                if (i >= _critterViews.Count) _critterViews.Add(CritterView3D.Create(_dynamicRoot.transform, cr.Kind, cr.Id));
                if (cr.Active) _critterViews[i].Update(cr, animTime);
                else _critterViews[i].Hide();
            }
            for (int i = critters.Count; i < _critterViews.Count; i++) _critterViews[i].Hide();

            // --- light spots ---
            List<LightSpot> lights = _view.Lights;
            while (_lightViews.Count < lights.Count)
            {
                var lv = new LightView();
                lv.Disc = BlockKit.Part(_dynamicRoot.transform, "LightDisc", BlockKit.Disc, new Color(1f, 0.93f, 0.35f, 0.75f), Vector3.zero, Vector3.zero, new Vector3(1.3f, 1f, 1.3f), true);
                lv.Cube = BlockKit.Part(_dynamicRoot.transform, "LightCube", BlockKit.UnitBox, new Color(1f, 0.96f, 0.55f), Vector3.zero, Vector3.zero, new Vector3(0.22f, 0.22f, 0.22f));
                lv.Disc.enabled = false;
                lv.Cube.enabled = false;
                _lightViews.Add(lv);
            }
            for (int i = 0; i < _lightViews.Count; i++)
            {
                LightSpot l = i < lights.Count ? lights[i] : null;
                bool on = l != null && l.Active;
                _lightViews[i].Disc.enabled = on;
                _lightViews[i].Cube.enabled = on;
                if (on)
                {
                    float pulse = 0.5f + 0.08f * Mathf.Sin(time * 9f + i);
                    Vector3 p = new Vector3(l.Pos.X, 0f, l.Pos.Y);
                    _lightViews[i].Disc.transform.position = p + new Vector3(0f, 0.075f, 0f);
                    _lightViews[i].Disc.transform.localScale = new Vector3(1.3f + pulse * 0.5f, 1f, 1.3f + pulse * 0.5f);
                    _lightViews[i].Cube.transform.position = p + new Vector3(0f, 0.36f + 0.06f * Mathf.Sin(time * 5f), 0f);
                    _lightViews[i].Cube.transform.Rotate(0f, 90f * rdt, 0f);
                }
            }

            // --- restricted zone / pond zone ---
            bool zoneOn = (_view.ActiveRule == RuleType.RestrictedZone || _view.ActiveRule == RuleType.AwayFromPond) && _view.RuleTimeLeft > 0f;
            _zoneFill.enabled = zoneOn;
            _zoneRing.enabled = zoneOn;
            if (zoneOn)
            {
                bool pond = _view.ActiveRule == RuleType.AwayFromPond;
                Vector3 zc = new Vector3(_view.RuleZoneCenter.X, 0f, _view.RuleZoneCenter.Y);
                float d = _view.RuleZoneRadius * 2f;
                _zoneFill.transform.position = zc + new Vector3(0f, 0.065f, 0f);
                _zoneFill.transform.localScale = new Vector3(d, 1f, d);
                float pulse = 0.18f + 0.07f * Mathf.Sin(time * 8f);
                BlockKit.SetColor(_zoneFill, pond ? new Color(0.3f, 0.72f, 1f, pulse) : new Color(1f, 0.13f, 0.12f, pulse));
                _zoneRing.transform.position = zc + new Vector3(0f, 0.07f, 0f);
                _zoneRing.transform.localScale = new Vector3(d, 1f, d);
                BlockKit.SetColor(_zoneRing, pond ? new Color(0.4f, 0.82f, 1f, 0.9f) : new Color(1f, 0.2f, 0.15f, 0.88f));
            }

            // --- rings (own player / marked violators / taboo cat) ---
            int ri = 0;
            if (_localHuman != null && !_localHuman.Dead && !_localHuman.IsHidden && _localHuman.State != CatState.PlayDead)
            {
                Vec2 hp = Vec2.Lerp(_view.GetPrevCatPos(_localHuman.Id), _localHuman.Pos, alpha);
                ri = PlaceRing(ri, hp, 1.05f + 0.05f * Mathf.Sin(time * 4f), new Color(1f, 1f, 1f, 0.85f));
            }
            for (int i = 0; i < cats.Count && ri < _ringPool.Count; i++)
            {
                Cat c = cats[i];
                if (c.Dead || c.IsHidden || c.MarkedTimer <= 0f) continue;
                Vec2 p = Vec2.Lerp(_view.GetPrevCatPos(i), c.Pos, alpha);
                ri = PlaceRing(ri, p, 1.0f + 0.07f * Mathf.Sin(time * 9f), new Color(1f, 0.18f, 0.13f, 0.85f));
            }
            if (_view.ActiveRule == RuleType.TabooCat && _view.RuleTabooCatId >= 0 && _view.RuleTabooCatId < cats.Count)
            {
                Cat t = cats[_view.RuleTabooCatId];
                if (!t.Dead)
                {
                    Vec2 p = Vec2.Lerp(_view.GetPrevCatPos(_view.RuleTabooCatId), t.Pos, alpha);
                    ri = PlaceRing(ri, p, 1.55f + 0.09f * Mathf.Sin(time * 6f), new Color(0.78f, 0.45f, 1f, 0.9f), 0.07f);
                }
            }
            for (int i = ri; i < _ringPool.Count; i++)
            {
                if (_ringPool[i].enabled) _ringPool[i].enabled = false;
            }

            // --- gaze lines ---
            int li = 0;
            for (int i = 0; i < cats.Count && li < _gazeLines.Count; i++)
            {
                Cat c = cats[i];
                if (c.Dead || c.GazeTimer <= 0f || c.GazeTargetId < 0) continue;
                Cat t = c.GazeTargetId >= 0 && c.GazeTargetId < cats.Count ? cats[c.GazeTargetId] : null;
                if (t == null || t.Dead || t == c) continue;
                LineRenderer lr = _gazeLines[li];
                lr.enabled = true;
                lr.SetPosition(0, new Vector3(c.Pos.X, 0.95f, c.Pos.Y));
                lr.SetPosition(1, new Vector3(t.Pos.X, 0.8f, t.Pos.Y));
                float a = Mathf.Clamp01(c.GazeTimer / 0.4f);
                var cc = new Color(1f, 0.93f, 0.5f, 0.6f * a);
                lr.startColor = cc;
                lr.endColor = cc;
                li++;
            }
            for (int i = li; i < _gazeLines.Count; i++)
            {
                if (_gazeLines[i].enabled) _gazeLines[i].enabled = false;
            }
        }

        private int PlaceRing(int index, Vec2 pos, float diameter, Color color, float y = 0.06f)
        {
            if (index >= _ringPool.Count) return index;
            MeshRenderer r = _ringPool[index];
            r.enabled = true;
            r.transform.position = new Vector3(pos.X, y, pos.Y);
            r.transform.localRotation = Quaternion.identity;
            r.transform.localScale = new Vector3(diameter, 1f, diameter);
            BlockKit.SetColor(r, color);
            return index + 1;
        }

        private void SnapCamera()
        {
            ApplyCameraTarget(_camTarget, 1f);
        }

        private void UpdateCamera(float alpha)
        {
            if (_view != null && _localHuman != null && !_localHuman.Dead && _localHuman.Id >= 0 && _localHuman.Id < _view.Cats.Count)
            {
                _camTarget = Vec2.Lerp(_view.GetPrevCatPos(_localHuman.Id), _localHuman.Pos, alpha);
                Vec2 mv = new Vec2(_localHuman.Input.MoveX, _localHuman.Input.MoveY);
                if (mv.SqrLength > 0.04f) mv = mv.Normalized; else mv = Vec2.Zero;
                float lk = 1f - Mathf.Exp(-6f * Time.deltaTime);
                _camLook = Vec2.Lerp(_camLook, mv * 1.2f, lk);
            }
            float smooth = string.IsNullOrEmpty(_smokeOut) ? 1f - Mathf.Exp(-11f * Time.deltaTime) : 1f;
            ApplyCameraTarget(_camTarget + _camLook, smooth);
            Vec2 visionPos = (_view != null && _localHuman != null && !_localHuman.Dead) ? _localHuman.Pos : _camTarget;
            _hud.SetVisionTarget(new Vector3(visionPos.X, 0.35f, visionPos.Y));
            _hud.SetVisionRadiusFactor(_localHuman != null && _localHuman.WearingBag ? _cfg.PaperBagVisionFactor : 1f);
        }

        private void ApplyCameraTarget(Vec2 target, float smooth)
        {
            float halfW = _cam.orthographicSize * _cam.aspect;
            float halfZ = _cam.orthographicSize / Mathf.Sin(CamPitchDeg * Mathf.Deg2Rad);
            float tx = halfW >= Arena.HalfW ? 0f : Mathf.Clamp(target.X, -(Arena.HalfW - halfW), Arena.HalfW - halfW);
            // The south edge is 月影码头: let the camera pan 3.4m further south so the water and boats show.
            float tz = halfZ >= Arena.HalfH ? 0f : Mathf.Clamp(target.Y, -(Arena.HalfH - halfZ) - 3.4f, Arena.HalfH - halfZ);
            float h = Mathf.Sin(CamPitchDeg * Mathf.Deg2Rad) * CamDist;
            float back = Mathf.Cos(CamPitchDeg * Mathf.Deg2Rad) * CamDist;
            Vector3 desired = new Vector3(tx, h, tz - back);
            if (_shakeTimer > 0f)
            {
                _shakeTimer -= Time.deltaTime;
                float k = Mathf.Clamp01(_shakeTimer / 0.16f) * _shakeMag;
                float nx = Mathf.PerlinNoise(Time.time * 42f, 0.37f) - 0.5f;
                float nz = Mathf.PerlinNoise(0.71f, Time.time * 42f) - 0.5f;
                desired += new Vector3(nx * 2.2f * k, 0f, nz * 2.2f * k);
            }
            _cam.transform.position = Vector3.Lerp(_cam.transform.position, desired, smooth);
        }

        // ------------------------------------------------------------------ smoke test report

        private void WriteSmokeReport()
        {
            try
            {
                string dir = Path.GetDirectoryName(_smokeOut);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                var sb = new StringBuilder();
                sb.AppendLine("ok");
                sb.AppendLine("mode=" + _mode);
                sb.AppendLine("frames=" + _frames);
                sb.AppendLine("elapsed=" + _elapsed.ToString("0.00"));
                sb.AppendLine("unity=" + Application.unityVersion);
                sb.AppendLine("platform=" + Application.platform);
                sb.AppendLine("screen=" + Screen.width + "x" + Screen.height);
                if (_view != null)
                {
                    Cat h = _localHuman;
                    float moved = h != null ? Vec2.Distance(_smokeStart, h.Pos) : 0f;
                    sb.AppendLine("cats=" + _view.Cats.Count);
                    sb.AppendLine("vehicles=" + _view.Vehicles.Count);
                    sb.AppendLine("props=" + _view.Props.Count);
                    sb.AppendLine("ticks=" + _view.Tick);
                    sb.AppendLine("simTime=" + _view.Time.ToString("0.00"));
                    sb.AppendLine("humanMoved=" + moved.ToString("0.00"));
                    sb.AppendLine("humanPos=" + (h != null ? h.Pos.ToString() : ""));
                    sb.AppendLine("humanHp=" + (h != null ? h.Hp.ToString("0") : ""));
                    sb.AppendLine("humanStamina=" + (h != null ? h.Stamina.ToString("0.0") : ""));
                    sb.AppendLine("events=" + _view.Events.Count);
                    sb.AppendLine("resultEnded=" + _view.Result.Ended);
                }
                File.WriteAllText(_smokeOut, sb.ToString());
            }
            catch (Exception e)
            {
                Debug.LogError("[LaoWu] smoke report failed: " + e);
            }
        }

        // ------------------------------------------------------------------ practice debug panel (IMGUI)

        private void EnsureGuiStyles()
        {
            if (_gButton != null) return;
            Font f = UiFont.Get();
            _gButton = new GUIStyle(GUI.skin.button);
            _gButton.font = f;
            _gButton.fontSize = 14;
            _gButton.fixedHeight = 27f;
            _gLabel = new GUIStyle(GUI.skin.label);
            _gLabel.font = f;
            _gLabel.fontSize = 14;
            _gLabel.normal.textColor = Color.white;
        }

        private void OnGUI()
        {
            if (!_isPractice || !_showDebug || _sim == null) return;
            EnsureGuiStyles();

            float w = 336f;
            float x = Screen.width - w - 16f;
            float y = 60f;
            float h = Mathf.Min(Screen.height - y - 8f, 740f);
            GUI.Box(new Rect(x - 6f, y - 6f, w + 12f, h + 12f), GUIContent.none, GUI.skin.box);
            GUILayout.BeginArea(new Rect(x, y, w, h - 4f));

            GUILayout.Label("练习模式调试面板", _gLabel);
            GUILayout.Label("守则：" + (Simulation.RuleShortName(_sim.ActiveRule) == "" ? "无" : Simulation.RuleCategoryName(_sim.ActiveRuleCategory) + "·" + Simulation.RuleShortName(_sim.ActiveRule)), _gLabel);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("舔毛", _gButton)) _sim.DebugForceRule(RuleType.Grooming);
            if (GUILayout.Button("打盹", _gButton)) _sim.DebugForceRule(RuleType.Nap);
            if (GUILayout.Button("静步", _gButton)) _sim.DebugForceRule(RuleType.QuietTime);
            if (GUILayout.Button("和平", _gButton)) _sim.DebugForceRule(RuleType.PeaceTime);
            if (GUILayout.Button("结束", _gButton)) _sim.DebugEndRule();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("禁入区", _gButton)) _sim.DebugForceRule(RuleType.RestrictedZone);
            if (GUILayout.Button("无名基米", _gButton)) _sim.DebugForceRule(RuleType.TabooCat);
            if (GUILayout.Button("倒着走", _gButton)) _sim.DebugForceRule(RuleType.ReverseWalk);
            if (GUILayout.Button("保持距离", _gButton)) _sim.DebugForceRule(RuleType.SocialDistance);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("离水池", _gButton)) _sim.DebugForceRule(RuleType.AwayFromPond);
            if (GUILayout.Button("爱惜物品", _gButton)) _sim.DebugForceRule(RuleType.NoVandalism);
            if (GUILayout.Button("刷光点", _gButton)) _sim.DebugSpawnLight();
            if (GUILayout.Button("刷老鼠", _gButton)) _sim.DebugSpawnCritter();
            GUILayout.EndHorizontal();

            GUILayout.Space(3f);
            GUILayout.Label("反射 / 玩家", _gLabel);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("躲车底", _gButton)) _sim.DebugTriggerReflexForHuman(0, ReflexType.HideUnderCar);
            if (GUILayout.Button("炸毛", _gButton)) _sim.DebugTriggerReflexForHuman(0, ReflexType.PuffUp);
            if (GUILayout.Button("追光", _gButton)) _sim.DebugTriggerReflexForHuman(0, ReflexType.ChaseLight);
            if (GUILayout.Button("追猎物", _gButton)) _sim.DebugTriggerReflexForHuman(0, ReflexType.ChaseCritter);
            if (GUILayout.Button("撞垃圾桶", _gButton) && _localHuman != null) _sim.DebugToppleNearestTrash(_localHuman.Pos);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("技能: 撼地掌", _gButton) && _localHuman != null) _sim.DebugSetHumanSkill(0, SkillType.EarthPalm);
            if (GUILayout.Button("脊背龙", _gButton) && _localHuman != null) _sim.DebugSetHumanSkill(0, SkillType.StegoMode);
            if (GUILayout.Button("装死", _gButton) && _localHuman != null) _sim.DebugSetHumanSkill(0, SkillType.PlayDead);
            if (GUILayout.Button("鱼尾鞭", _gButton) && _localHuman != null) _sim.DebugSetHumanSkill(0, SkillType.TailWhip);
            GUILayout.EndHorizontal();

            GUILayout.Space(3f);
            GUILayout.Label("昼夜（当前: " + TimeOfDayName(CurrentTimeOfDay()) + (_debugTimePhase >= 0 ? " 锁定" : " 自动") + "）", _gLabel);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("白天", _gButton)) _debugTimePhase = (int)TimeOfDay.Day;
            if (GUILayout.Button("黄昏", _gButton)) _debugTimePhase = (int)TimeOfDay.Dusk;
            if (GUILayout.Button("夜晚", _gButton)) _debugTimePhase = (int)TimeOfDay.Night;
            if (GUILayout.Button("深夜", _gButton)) _debugTimePhase = (int)TimeOfDay.Midnight;
            if (GUILayout.Button("自动", _gButton)) _debugTimePhase = -1;
            GUILayout.EndHorizontal();

            GUILayout.Space(3f);
            GUILayout.Label("车辆阶段（当前: " + PhaseName(_sim.Phase) + (_sim.DebugPhaseOverride >= 0 ? " 锁定" : " 自动") + "）", _gLabel);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("前期", _gButton)) _sim.DebugPhaseOverride = (int)GamePhase.Early;
            if (GUILayout.Button("中期", _gButton)) _sim.DebugPhaseOverride = (int)GamePhase.Mid;
            if (GUILayout.Button("后期", _gButton)) _sim.DebugPhaseOverride = (int)GamePhase.Late;
            if (GUILayout.Button("自动", _gButton)) _sim.DebugPhaseOverride = -1;
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("x1", _gButton)) _speedFactor = 1f;
            if (GUILayout.Button("x2", _gButton)) _speedFactor = 2f;
            if (GUILayout.Button("x4", _gButton)) _speedFactor = 4f;
            if (GUILayout.Button("无敌: " + (_sim.DebugInvincibleHumans ? "开" : "关"), _gButton)) _sim.DebugInvincibleHumans = !_sim.DebugInvincibleHumans;
            if (GUILayout.Button("重置", _gButton)) OnRetry();
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("体力回满", _gButton) && _localHuman != null) _localHuman.Stamina = _cfg.StaminaMax;
            if (GUILayout.Button("技能就绪", _gButton) && _localHuman != null) _localHuman.SkillCooldown = 0f;
            if (GUILayout.Button("回满生命", _gButton) && _localHuman != null) _localHuman.Hp = _localHuman.MaxHp;
            GUILayout.EndHorizontal();

            int alive = 0;
            for (int i = 0; i < _sim.Cats.Count; i++) if (!_sim.Cats[i].Dead) alive++;
            GUILayout.Label("时间 " + _sim.Time.ToString("0.0") + "s  存活 " + alive + "/" + _sim.Cats.Count + "  倍速 x" + _speedFactor.ToString("0"), _gLabel);
            Cat hc = _localHuman;
            if (hc != null)
            {
                GUILayout.Label("生命 " + HeartsText(hc) + "  体力 " + BlocksText(hc.Stamina / _cfg.StaminaMax) + "  " + hc.State + (hc.Busy != BusyKind.None ? "·" + hc.Busy : ""), _gLabel);
                if (hc.Skill != SkillType.None) GUILayout.Label("技能：" + Simulation.SkillName(hc.Skill) + (hc.SkillCooldown <= 0f ? " 就绪" : " 冷却 " + hc.SkillCooldown.ToString("0.0") + "s"), _gLabel);
            }
            GUILayout.EndArea();
        }

        private static string TimeOfDayName(TimeOfDay t)
        {
            switch (t)
            {
                case TimeOfDay.Dusk: return "黄昏";
                case TimeOfDay.Night: return "夜晚";
                case TimeOfDay.Midnight: return "深夜夜视";
                default: return "白天";
            }
        }

        private static string HeartsText(Cat c)
        {
            int full = Mathf.Clamp(Mathf.CeilToInt(c.Hp / 2f), 0, 5);
            var sb = new StringBuilder();
            for (int i = 0; i < 5; i++) sb.Append(i < full ? "♥" : "♡");
            return sb.ToString();
        }

        private static string BlocksText(float ratio)
        {
            float r = Mathf.Clamp01(ratio);
            int n = Mathf.RoundToInt(r * 5f);
            var sb = new StringBuilder();
            for (int i = 0; i < 5; i++) sb.Append(i < n ? "▮" : "▯");
            return sb.ToString();
        }

        private static string PhaseName(GamePhase p)
        {
            switch (p)
            {
                case GamePhase.Early: return "前期";
                case GamePhase.Mid: return "中期";
                default: return "后期";
            }
        }
    }
}

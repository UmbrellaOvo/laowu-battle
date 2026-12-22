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
        private MeshRenderer _zoneSpark;
        private bool _sawWalkingFish;
        private bool _argFishFeast;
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
        private bool[] _propPrevInFlight;
        private bool[] _propPrevRespawning;
        private float[] _propTrailTimer;
        private MeshRenderer _waterBeam;
        private MeshRenderer _waterSplash;
        private float _waterBeamTimer;
        private MeshRenderer _radarRing;
        private MeshRenderer _radarRing2;

        // Large-scale events & destructible world
        private Transform[] _buildingViews;
        private ulong _shownBuildingMask;
        private Transform _trainRoot;
        private Transform _trackRoot;
        private MeshRenderer _trackBlink;
        private Transform _tornadoRoot;
        private readonly List<Transform> _tornadoSegs = new List<Transform>();
        private readonly List<GameObject> _rubble = new List<GameObject>();
        private MapEventKind _lastEventKind = MapEventKind.None;
        private float _eventFxTimer;
        private int _argAggro = -1;
        private int _argPenalty = -1;
        private int _argGive = -1;
        private string _demoKind = null;
        private string _reelName = null;
        private string _clipOut = null;
        private int _clipFrames = 0;
        private int _clipHold = 0;
        private int _clipFrame = 0;
        private int _reelTickCount = 0;
        private int _reelSeed = -1;
        private float _reelTime = -1f;
        private bool _hasReelPos;
        private Vec2 _reelPos;
        private bool _reelFlagA;
        private bool _reelFlagB;
        private int _argTimeFlow = -1;
        private int _argMapEvents = -1;
        private int _argTrain = -1;
        private bool _argRat;
        private bool _argTornado;
        private bool _argShower;

        private struct EnvKey
        {
            public float night, bgR, bgG, bgB, dr, dg, db, da, radius, soft, inner;
        }
        private static readonly EnvKey EnvDay = new EnvKey { night = 0f, bgR = 0.09f, bgG = 0.11f, bgB = 0.15f, dr = 0f, dg = 0f, db = 0f, da = 0f, radius = 14f, soft = 0.5f, inner = 0f };
        private static readonly EnvKey EnvDusk = new EnvKey { night = 0.06f, bgR = 0.17f, bgG = 0.10f, bgB = 0.16f, dr = 0.16f, dg = 0.07f, db = 0.2f, da = 0.58f, radius = 8.4f, soft = 0.5f, inner = 0f };
        private static readonly EnvKey EnvNight = new EnvKey { night = 0.34f, bgR = 0.02f, bgG = 0.035f, bgB = 0.09f, dr = 0.01f, dg = 0.02f, db = 0.06f, da = 0.86f, radius = 6.4f, soft = 0.42f, inner = 0f };
        private static readonly EnvKey EnvMidnight = new EnvKey { night = 0.92f, bgR = 0.01f, bgG = 0.06f, bgB = 0.07f, dr = 0f, dg = 0.05f, db = 0.08f, da = 0.9f, radius = 5.4f, soft = 0.42f, inner = 0.07f };
        private static readonly EnvKey EnvDawn = new EnvKey { night = 0.02f, bgR = 0.23f, bgG = 0.16f, bgB = 0.15f, dr = 0.28f, dg = 0.15f, db = 0.1f, da = 0.2f, radius = 12f, soft = 0.46f, inner = 0.02f };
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

            if (_argAggro >= 0) _cfg.AiAggressionMode = _argAggro;
            if (_argTimeFlow >= 0) _cfg.TimeFlowMode = _argTimeFlow;
            if (_argMapEvents >= 0) _cfg.MapEventMode = _argMapEvents;
            if (_isPractice && _argPenalty >= 0) _cfg.RuleViolationPenalty = Mathf.Clamp(_argPenalty, 0, 3);
            if (!string.IsNullOrEmpty(_demoKind)) _cfg.StartCountdown = 0f;
            if (!string.IsNullOrEmpty(_reelName))
            {
                _cfg.StartCountdown = 0f;
                _cfg.AiAggressionMode = 2;
                _cfg.TimeFlowMode = 0;
                _cfg.MapEventMode = -1;
                _cfg.FirstRuleDelay = 99999f;
                _cfg.RuleInterval = 99999f;
                _cfg.LightSpawnInterval = 99999f;
                _cfg.CritterSpawnInterval = 99999f;
                _cfg.CritterMax = 0;
                if (_reelSeed > 0) _cfg.Seed = _reelSeed;
                if (_reelName == "rules_prep") { _cfg.FirstRuleDelay = 0.45f; _cfg.RuleInterval = 99999f; }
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
            if (_isPractice && _sim != null)
            {
                if (_argGive >= 0)
                {
                    _sim.DebugGiveCarried(0, (PropType)_argGive);
                    _localHuman = _sim.FindHuman(0);
                }
                ApplyDemoSetup();
                if (_argTrain >= 0) _sim.DebugTriggerTrain(_argTrain);
                if (_argRat && _localHuman != null) _sim.DebugSpawnGiantRat(_localHuman.Pos + new Vec2(6f, 0f));
                if (_argTornado) _sim.DebugTriggerTornado(_localHuman != null ? _localHuman.Pos + new Vec2(3f, 0f) : new Vec2(3f, 0f));
                if (_argShower) _sim.DebugTriggerMeteorShower();
                if (_argFishFeast) _sim.DebugTriggerFishFeast(_hasTeleport ? _teleportPos.X : float.NaN);
            }
            if (!string.IsNullOrEmpty(_clipOut))
            {
                Directory.CreateDirectory(_clipOut);
                Time.captureFramerate = 30;
                Application.targetFrameRate = 30;
                QualitySettings.vSyncCount = 0;
                if (_clipFrames <= 0) _clipFrames = 120;
                _clipFrame = 0;
                _promoEndFrames = 0;
                GameObject dbg = GameObject.Find("DebugToggle");
                if (dbg != null) dbg.SetActive(false);
            }
            if (!string.IsNullOrEmpty(_reelName) && _sim != null) ReelBegin();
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
            if (_isPractice && _sim != null && _testRule >= 1 && _testRule <= 13)
            {
                if (_testRule == 13) _sim.DebugForceRule(RuleType.IceRink, new Vec2(0f, 0f));
                else _sim.DebugForceRule((RuleType)_testRule);
            }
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
                if (args[i] == "-aggro" && i + 1 < args.Length) int.TryParse(args[i + 1], out _argAggro);
                if (args[i] == "-timeflow" && i + 1 < args.Length) int.TryParse(args[i + 1], out _argTimeFlow);
                if (args[i] == "-mapevents" && i + 1 < args.Length) int.TryParse(args[i + 1], out _argMapEvents);
                if (args[i] == "-penalty" && i + 1 < args.Length) int.TryParse(args[i + 1], out _argPenalty);
                if (args[i] == "-give" && i + 1 < args.Length) int.TryParse(args[i + 1], out _argGive);
                if (args[i] == "-m20demo" && i + 1 < args.Length) _demoKind = args[i + 1];
                if (args[i] == "-reel" && i + 1 < args.Length) _reelName = args[i + 1];
                if (args[i] == "-clipout" && i + 1 < args.Length) _clipOut = args[i + 1];
                if (args[i] == "-clipframes" && i + 1 < args.Length) int.TryParse(args[i + 1], out _clipFrames);
                if (args[i] == "-cliphold" && i + 1 < args.Length) int.TryParse(args[i + 1], out _clipHold);
                if (args[i] == "-reelseed" && i + 1 < args.Length) int.TryParse(args[i + 1], out _reelSeed);
                if (args[i] == "-reeltime" && i + 1 < args.Length) float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _reelTime);
                if (args[i] == "-reelpos" && i + 1 < args.Length)
                {
                    string[] rp = args[i + 1].Split(',');
                    float rx, ry;
                    if (rp.Length == 2 && float.TryParse(rp[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out rx) &&
                        float.TryParse(rp[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out ry))
                    {
                        _hasReelPos = true;
                        _reelPos = new Vec2(rx, ry);
                    }
                }
                if (args[i] == "-train" && i + 1 < args.Length) int.TryParse(args[i + 1], out _argTrain);
                if (args[i] == "-rat") _argRat = true;
                if (args[i] == "-tornado") _argTornado = true;
                if (args[i] == "-shower") _argShower = true;
                if (args[i] == "-fishfeast") _argFishFeast = true;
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
            _buildingViews = World3D.Build(transform);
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
            _propPrevInFlight = null;
            _propPrevRespawning = null;
            _propTrailTimer = null;
            _waterBeam = null;
            _waterSplash = null;
            _waterBeamTimer = 0f;
            _radarRing = null;
            _radarRing2 = null;
            _vehicleViews = null;
            _critterViews.Clear();
            _lightViews.Clear();
            _ringPool.Clear();
            _gazeLines.Clear();
            _zoneFill = null;
            _zoneRing = null;
            _zoneSpark = null;
            _sawWalkingFish = false;
            _fur = null;
            _trainRoot = null;
            _trackRoot = null;
            _trackBlink = null;
            _tornadoRoot = null;
            _tornadoSegs.Clear();
            _rubble.Clear();
            _shownBuildingMask = 0UL;
            _lastEventKind = MapEventKind.None;
            if (_buildingViews != null)
            {
                for (int i = 0; i < _buildingViews.Length; i++)
                    if (_buildingViews[i] != null) _buildingViews[i].gameObject.SetActive(true);
            }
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
            _shownBuildingMask = 0UL;
            _lastEventKind = MapEventKind.None;
            _eventFxTimer = 0f;
            _rubble.Clear();
            _tornadoSegs.Clear();
            _trackRoot = CreateTrackView(root);
            _trainRoot = CreateTrainView(root);
            _tornadoRoot = CreateTornadoView(root);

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
            _propPrevInFlight = new bool[props.Count];
            _propPrevRespawning = new bool[props.Count];
            _propTrailTimer = new float[props.Count];
            for (int i = 0; i < props.Count; i++)
            {
                _propViews[i] = PropView3D.Create(root, props[i]);
                _lastPropHp[i] = props[i].Hp;
                _propPrevAvail[i] = props[i].Available;
                _propPrevOn[i] = props[i].On;
                _propPrevInFlight[i] = props[i].InFlight;
                _propPrevRespawning[i] = props[i].Respawning;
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
            _zoneSpark = BlockKit.Part(root, "ZoneSpark", BlockKit.Ring, new Color(1f, 1f, 1f, 0.6f), new Vector3(0f, 0.075f, 0f), Vector3.zero, new Vector3(1f, 1f, 1f), true);
            _zoneSpark.enabled = false;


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

            // M20: water column beam / hit splash + radar rings (radar only shown for the local player)
            _waterBeam = BlockKit.Part(root, "WaterBeam", BlockKit.UnitBox, new Color(0.55f, 0.85f, 1f, 0.85f), new Vector3(0f, -10f, 0f), Vector3.zero, new Vector3(0.55f, 0.34f, 5.5f), true);
            _waterBeam.enabled = false;
            _waterSplash = BlockKit.Part(root, "WaterSplash", BlockKit.Ring, new Color(0.72f, 0.93f, 1f, 0.9f), new Vector3(0f, -10f, 0f), Vector3.zero, new Vector3(1f, 1f, 1f), true);
            _waterSplash.enabled = false;
            _waterBeamTimer = 0f;
            _radarRing = BlockKit.Part(root, "RadarRing", BlockKit.Ring, new Color(0.3f, 1f, 0.6f, 0.8f), new Vector3(0f, -10f, 0f), Vector3.zero, new Vector3(1f, 1f, 1f), true);
            _radarRing.enabled = false;
            _radarRing2 = BlockKit.Part(root, "RadarPulse", BlockKit.Ring, new Color(0.3f, 1f, 0.6f, 0.6f), new Vector3(0f, -10f, 0f), Vector3.zero, new Vector3(1f, 1f, 1f), true);
            _radarRing2.enabled = false;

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
            if (_debugTimePhase >= 0 && _debugTimePhase <= 4) return (TimeOfDay)_debugTimePhase;
            if (_view == null) return TimeOfDay.Day;
            float dur = _view.Config.MatchDuration;
            float raw = dur > 1f ? Mathf.Clamp01(_view.Time / dur) : 0f;
            int flow = _view.Config != null ? _view.Config.TimeFlowMode : 0;
            return DayCycle.PhaseAt(DayCycle.Progress(raw, flow));
        }

        private static float NightVisionAmount(TimeOfDay tod)
        {
            switch (tod)
            {
                case TimeOfDay.Dusk: return 0.06f;
                case TimeOfDay.Night: return 0.34f;
                case TimeOfDay.Midnight: return 0.92f;
                case TimeOfDay.Dawn: return 0.02f;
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
            if (_debugTimePhase >= 0 && _debugTimePhase <= 4)
            {
                switch (_debugTimePhase)
                {
                    case 0: k = EnvDay; break;
                    case 1: k = EnvDusk; break;
                    case 2: k = EnvNight; break;
                    case 3: k = EnvMidnight; break;
                    default: k = EnvDawn; break;
                }
            }
            else
            {
                // 10-minute day: dusk 3:00, night 5:12, darkest 8:15, dawn 9:24..10:00 (time flow can speed/freeze/hold it).
                int flow = _view != null && _view.Config != null ? _view.Config.TimeFlowMode : 0;
                p = DayCycle.Progress(p, flow);
                const float w = 0.022f;
                if (p < DayCycle.DuskAt - w) k = EnvDay;
                else if (p < DayCycle.DuskAt + w) k = LerpEnv(EnvDay, EnvDusk, (p - (DayCycle.DuskAt - w)) / (2f * w));
                else if (p < DayCycle.NightAt - w) k = EnvDusk;
                else if (p < DayCycle.NightAt + w) k = LerpEnv(EnvDusk, EnvNight, (p - (DayCycle.NightAt - w)) / (2f * w));
                else if (p < DayCycle.MidnightAt - w) k = EnvNight;
                else if (p < DayCycle.MidnightAt + w) k = LerpEnv(EnvNight, EnvMidnight, (p - (DayCycle.MidnightAt - w)) / (2f * w));
                else if (p < DayCycle.DawnAt - w) k = EnvMidnight;
                else if (p < DayCycle.DawnAt + w) k = LerpEnv(EnvMidnight, EnvDawn, (p - (DayCycle.DawnAt - w)) / (2f * w));
                else k = EnvDawn;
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
            if (!string.IsNullOrEmpty(_clipOut))
            {
                if (_clipFrame < _clipFrames)
                {
                    string cpath = Path.Combine(_clipOut, "f_" + _clipFrame.ToString("0000") + ".png");
                    ScreenCapture.CaptureScreenshot(cpath);
                    _clipFrame++;
                }
                else if (_clipFrame < _clipFrames + _clipHold)
                {
                    _clipFrame++;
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
                InputCommand demoCmd = _input.Read();
                if (!string.IsNullOrEmpty(_reelName) && _localHuman != null && _sim != null)
                {
                    float rt = _clipFrame / 30f;
                    ReelTick(rt);
                    _sim.SetHumanInput(0, ReelCommand(rt));
                }
                else
                {
                    if (!string.IsNullOrEmpty(_demoKind) && _localHuman != null && !_localHuman.Dead)
                    {
                        demoCmd = new InputCommand();
                        if (_demoKind == "water") { if (((int)(_elapsed * 4f) % 2) == 0) demoCmd.Attack = true; }
                        else if (_demoKind == "knife") { demoCmd.Attack = true; }
                        else if (_demoKind == "banana" || _demoKind == "fire" || _demoKind == "throw") { if (_elapsed < 0.12f) demoCmd.Attack = true; }
                    }
                    _sim.SetHumanInput(0, demoCmd);
                }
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
            UpdateEventViews(Mathf.Min(Time.deltaTime, 0.1f), _animClock);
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
            UpdateEventViews(Mathf.Min(Time.deltaTime, 0.1f), _animClock);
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

        private void SpawnFur(Vec2 pos, Color coat, int count, float baseY = 0.55f)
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
                f.R.transform.position = new Vector3(pos.X + ((float)_fxRng.NextDouble() - 0.5f) * 0.3f, baseY, pos.Y + ((float)_fxRng.NextDouble() - 0.5f) * 0.3f);
                f.R.transform.localScale = new Vector3(0.19f, 0.045f, 0.27f);
                f.R.transform.rotation = Quaternion.Euler((float)_fxRng.NextDouble() * 180f, (float)_fxRng.NextDouble() * 360f, 0f);
                // mix bright white/cream tufts so the shed fur reads clearly against any coat or ground
                float light = k % 4 == 0 ? 0.75f + (float)_fxRng.NextDouble() * 0.25f : (float)_fxRng.NextDouble() * 0.35f;
                BlockKit.SetColor(f.R, Color.Lerp(coat, Color.white, light));
            }
        }

        private static Color PropFxColor(PropType t)
        {
            switch (t)
            {
                case PropType.WaterGun: return new Color(0.45f, 0.8f, 1f);
                case PropType.Balloon: return new Color(1f, 0.5f, 0.66f);
                case PropType.Firecracker: return new Color(1f, 0.55f, 0.22f);
                case PropType.InvisibilityCloak: return new Color(0.72f, 0.9f, 1f);
                case PropType.BananaPeel: return new Color(0.98f, 0.86f, 0.24f);
                case PropType.ClothStrip: return new Color(0.96f, 0.9f, 0.86f);
                case PropType.BouncyGlue: return new Color(0.34f, 0.9f, 0.72f);
                case PropType.LongKnife: return new Color(0.86f, 0.9f, 0.96f);
                case PropType.Radar: return new Color(0.35f, 0.95f, 0.6f);
                case PropType.Skateboard: return new Color(1f, 0.58f, 0.24f);
                default: return new Color(0.86f, 0.86f, 0.9f);
            }
        }

        private void FireWaterBeam(Prop p, bool playSfx)
        {
            Cat carrier = p.CarrierId >= 0 && p.CarrierId < _view.Cats.Count ? _view.Cats[p.CarrierId] : null;
            if (carrier == null) return;
            Vec2 fdir = new Vec2(Mathf.Cos(carrier.Facing), Mathf.Sin(carrier.Facing));
            Vec2 start = carrier.Pos + fdir * 0.55f;
            float len = _cfg.WaterGunRange;
            if (_waterBeam != null)
            {
                _waterBeam.enabled = true;
                Vector3 dir3 = new Vector3(fdir.X, 0f, fdir.Y);
                _waterBeam.transform.position = new Vector3(start.X, 0.52f, start.Y) + dir3 * (len * 0.5f);
                _waterBeam.transform.rotation = Quaternion.LookRotation(dir3);
                _waterBeam.transform.localScale = new Vector3(0.55f, 0.34f, len);
                BlockKit.SetColor(_waterBeam, new Color(0.55f, 0.86f, 1f, 0.9f));
            }
            _waterBeamTimer = 0.26f;
            // Hit splash at nearest cat along the water column (visual only).
            Cat hit = null;
            float bestD = len;
            for (int k = 0; k < _view.Cats.Count; k++)
            {
                Cat t = _view.Cats[k];
                if (t == carrier || t.Dead || t.IsUntargetable) continue;
                Vec2 d = t.Pos - carrier.Pos;
                float dist = d.Length;
                if (dist > bestD || dist < 0.1f) continue;
                float proj = Vec2.Dot(d, fdir);
                if (proj < 0.1f) continue;
                if (Mathf.Abs(d.X * fdir.Y - d.Y * fdir.X) > _cfg.WaterGunHalfWidth + _cfg.CatRadius) continue;
                hit = t; bestD = dist;
            }
            if (_waterSplash != null)
            {
                _waterSplash.enabled = true;
                Vec2 sp = hit != null ? hit.Pos : start + fdir * len;
                _waterSplash.transform.position = new Vector3(sp.X, 0.09f, sp.Y);
                _waterSplash.transform.rotation = Quaternion.identity;
                _waterSplash.transform.localScale = new Vector3(1.1f, 1f, 1.1f);
                BlockKit.SetColor(_waterSplash, new Color(0.72f, 0.93f, 1f, 0.9f));
                SpawnFur(sp, new Color(0.55f, 0.86f, 1f), 8, 0.55f);
            }
            AddTrailPieces(carrier.Pos, fdir, new Color(0.62f, 0.88f, 1f, 0.85f), len);
            SpawnFur(start, new Color(0.7f, 0.92f, 1f), 4, 0.55f);
            if (playSfx && Sfx.Instance != null) Sfx.Instance.PlayHiss();
            if (_localHuman != null && Vec2.Distance(_localHuman.Pos, carrier.Pos) < 10f)
            {
                _shakeTimer = Mathf.Max(_shakeTimer, 0.1f);
                _shakeMag = Mathf.Max(_shakeMag, 0.12f);
            }
        }

        private void AddTrailPieces(Vec2 from, Vec2 dir, Color color, float length)
        {
            // Color the ground streak between muzzle and hit point with temporary fur-pool pieces.
            if (_fur == null || _fur.Length == 0) return;
            for (int k = 0; k < 5; k++)
            {
                float along = length * (0.15f + 0.2f * k) + (float)_fxRng.NextDouble() * 0.3f;
                Vec2 pos = from + dir * along;
                SpawnFur(pos, color, 1, 0.42f + (float)_fxRng.NextDouble() * 0.25f);
            }
        }

        private void PropFx(int i, Prop p)
        {
            if (_propPrevAvail == null || i >= _propPrevAvail.Length) return;
            bool prevAvail = _propPrevAvail[i];
            bool prevOn = _propPrevOn[i];
            float prevHp = _lastPropHp[i];
            bool prevFlight = _propPrevInFlight != null && i < _propPrevInFlight.Length && _propPrevInFlight[i];
            bool prevResp = _propPrevRespawning != null && i < _propPrevRespawning.Length && _propPrevRespawning[i];

            // Generic projectile feeling: launch puff, colored trail, landing burst.
            if (p.Type != PropType.Bell && p.Type != PropType.Frisbee)
            {
                Color tc = PropFxColor(p.Type);
                if (p.InFlight)
                {
                    if (!prevFlight)
                    {
                        SpawnFur(p.Pos, tc, 5, 0.55f);
                    }
                    if (_propTrailTimer != null && i < _propTrailTimer.Length)
                    {
                        _propTrailTimer[i] -= Time.deltaTime;
                        if (_propTrailTimer[i] <= 0f)
                        {
                            _propTrailTimer[i] = 0.028f;
                            float hy = 0.55f + Mathf.Sin(Time.time * 14f + p.Id) * 0.25f;
                            SpawnFur(p.Pos, tc, 1, hy);
                        }
                    }
                }
                else if (prevFlight)
                {
                    SpawnFur(p.Pos, tc, 12, 0.5f);
                    SpawnFur(p.Pos, new Color(1f, 1f, 1f, 1f), 4, 0.55f);
                    if (Sfx.Instance != null && p.Type != PropType.Firecracker) Sfx.Instance.PlayBell();
                    if (_localHuman != null && Vec2.Distance(_localHuman.Pos, p.Pos) < 9f)
                    {
                        _shakeTimer = Mathf.Max(_shakeTimer, 0.1f);
                        _shakeMag = Mathf.Max(_shakeMag, 0.12f);
                    }
                }
            }
            switch (p.Type)
            {
                case PropType.WaterGun:
                    if (p.Hp < prevHp - 0.5f)
                    {
                        FireWaterBeam(p, true);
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
                    if (p.Respawning && !prevResp)
                    {
                        SpawnFur(p.Pos, new Color(1f, 0.5f, 0.66f), 16);
                        SpawnFur(p.Pos, new Color(1f, 0.9f, 0.94f), 8);
                        if (Sfx.Instance != null) Sfx.Instance.PlayMeow();
                        if (_localHuman != null && Vec2.Distance(_localHuman.Pos, p.Pos) < 9f) { _shakeTimer = Mathf.Max(_shakeTimer, 0.14f); _shakeMag = Mathf.Max(_shakeMag, 0.16f); }
                    }
                    else if (prevAvail && !p.Available) SpawnFur(p.Pos, new Color(1f, 0.5f, 0.66f), 10);
                    break;
                case PropType.BananaPeel:
                    if (p.Respawning && !prevResp && !prevFlight)
                    {
                        SpawnFur(p.Pos, new Color(0.98f, 0.86f, 0.24f), 14);
                        if (Sfx.Instance != null) Sfx.Instance.PlayHit();
                    }
                    break;
                case PropType.InvisibilityCloak:
                    if (p.Respawning && !prevResp && !prevFlight)
                    {
                        SpawnFur(p.Pos, new Color(0.72f, 0.9f, 1f), 14);
                        if (Sfx.Instance != null) Sfx.Instance.PlayBell();
                    }
                    break;
                case PropType.Skateboard:
                    if (p.Respawning && !prevResp)
                    {
                        SpawnFur(p.Pos, new Color(1f, 0.6f, 0.26f), 16);
                        SpawnFur(p.Pos, new Color(0.3f, 0.3f, 0.34f), 6);
                        if (Sfx.Instance != null) { Sfx.Instance.PlayHit(); Sfx.Instance.PlayHiss(); }
                        if (_localHuman != null && Vec2.Distance(_localHuman.Pos, p.Pos) < 9f) { _shakeTimer = Mathf.Max(_shakeTimer, 0.16f); _shakeMag = Mathf.Max(_shakeMag, 0.18f); }
                    }
                    break;
                case PropType.Frisbee:
                    if (prevAvail && !p.Available) SpawnFur(p.Pos, new Color(1f, 0.62f, 0.26f), 6);
                    break;
                case PropType.Portal:
                    if (prevAvail && !p.Available)
                    {
                        bool blue = (p.Id & 1) == 0;
                        SpawnFur(p.Pos, blue ? new Color(0.35f, 0.78f, 1f) : new Color(1f, 0.58f, 0.24f), 12);
                        SpawnFur(p.Pos, new Color(0.78f, 0.66f, 1f), 6);
                        if (Sfx.Instance != null) Sfx.Instance.PlayBell();
                    }
                    break;
                case PropType.Trampoline:
                    if (prevAvail && !p.Available)
                    {
                        SpawnFur(p.Pos, new Color(0.4f, 0.74f, 0.98f), 10);
                        if (Sfx.Instance != null) Sfx.Instance.PlayMeow();
                    }
                    break;
                case PropType.Cannon:
                    if (prevAvail && !p.Available)
                    {
                        SpawnFur(p.Pos, new Color(0.5f, 0.52f, 0.58f), 14);
                        SpawnFur(p.Pos, new Color(1f, 0.68f, 0.3f), 8);
                        if (Sfx.Instance != null) { Sfx.Instance.PlayHit(); Sfx.Instance.PlayHiss(); }
                        if (_localHuman != null && Vec2.Distance(_localHuman.Pos, p.Pos) < 12f) { _shakeTimer = 0.2f; _shakeMag = 0.22f; }
                    }
                    break;
                case PropType.BlackHole:
                    if (prevAvail && !p.Available)
                    {
                        SpawnFur(p.Pos, new Color(0.55f, 0.3f, 0.9f), 12);
                        if (Sfx.Instance != null) Sfx.Instance.PlayYowl();
                    }
                    if (prevOn && !p.On && !p.Available)
                    {
                        SpawnFur(p.Pos, new Color(0.45f, 0.2f, 0.78f), 22);
                        SpawnFur(p.Pos, new Color(0.86f, 0.74f, 1f), 10);
                        if (Sfx.Instance != null) Sfx.Instance.PlayHit();
                        if (_localHuman != null && Vec2.Distance(_localHuman.Pos, p.Pos) < 14f) { _shakeTimer = 0.26f; _shakeMag = 0.28f; }
                    }
                    break;
                case PropType.RainCloud:
                    if (prevAvail && !p.Available) SpawnFur(p.Pos, new Color(0.55f, 0.72f, 0.95f), 10);
                    if (prevOn && !p.On && !p.Available)
                    {
                        SpawnFur(p.Pos, new Color(1f, 0.94f, 0.42f), 20);
                        SpawnFur(p.Pos, new Color(0.6f, 0.8f, 1f), 10);
                        if (Sfx.Instance != null) { Sfx.Instance.PlayHit(); Sfx.Instance.PlayHiss(); }
                        if (_localHuman != null && Vec2.Distance(_localHuman.Pos, p.Pos) < 12f) { _shakeTimer = 0.18f; _shakeMag = 0.2f; }
                    }
                    break;
                case PropType.GiantFan:
                    if (prevAvail && !p.Available)
                    {
                        SpawnFur(p.Pos, new Color(0.86f, 0.92f, 1f), 14);
                        SpawnFur(p.Pos, new Color(0.72f, 0.86f, 1f), 8);
                        if (Sfx.Instance != null) Sfx.Instance.PlayHiss();
                    }
                    break;
                case PropType.CatnipBomb:
                    if (prevAvail && !p.Available)
                    {
                        SpawnFur(p.Pos, new Color(0.45f, 0.9f, 0.42f), 16);
                        SpawnFur(p.Pos, new Color(1f, 0.62f, 0.82f), 10);
                        if (Sfx.Instance != null) Sfx.Instance.PlayMeow();
                    }
                    break;
                case PropType.YarnBall:
                    if (prevAvail && !p.Available)
                    {
                        SpawnFur(p.Pos, new Color(0.96f, 0.42f, 0.58f), 12);
                        SpawnFur(p.Pos, new Color(0.98f, 0.82f, 0.46f), 6);
                        if (Sfx.Instance != null) Sfx.Instance.PlayHit();
                    }
                    break;
                case PropType.Ufo:
                    if (prevAvail && !p.Available)
                    {
                        SpawnFur(p.Pos, new Color(0.5f, 0.92f, 1f), 14);
                        SpawnFur(p.Pos, new Color(1f, 0.9f, 0.4f), 8);
                        if (Sfx.Instance != null) Sfx.Instance.PlayYowl();
                    }
                    break;
            }
            _propPrevAvail[i] = p.Available;
            _propPrevOn[i] = p.On;
            _lastPropHp[i] = p.Hp;
            if (_propPrevInFlight != null && i < _propPrevInFlight.Length) _propPrevInFlight[i] = p.InFlight;
            if (_propPrevRespawning != null && i < _propPrevRespawning.Length) _propPrevRespawning[i] = p.Respawning;
        }

        // ------------------------------------------------------------------ map event views & destruction

        private Transform CreateTrackView(Transform parent)
        {
            var go = new GameObject("EventTrack");
            Transform t = go.transform;
            t.SetParent(parent, false);
            Color rail = new Color(0.56f, 0.52f, 0.46f);
            Color tie = new Color(0.25f, 0.2f, 0.17f);
            BlockKit.Part(t, "Bed", BlockKit.UnitBox, new Color(0.2f, 0.17f, 0.16f, 0.9f), new Vector3(0f, 0.065f, 0f), Vector3.zero, new Vector3(96f, 0.05f, 4.2f), true);
            BlockKit.Part(t, "RailA", BlockKit.UnitBox, rail, new Vector3(0f, 0.12f, -0.85f), Vector3.zero, new Vector3(94f, 0.1f, 0.16f));
            BlockKit.Part(t, "RailB", BlockKit.UnitBox, rail, new Vector3(0f, 0.12f, 0.85f), Vector3.zero, new Vector3(94f, 0.1f, 0.16f));
            for (float x = -42f; x <= 42f; x += 3.2f)
                BlockKit.Part(t, "Tie", BlockKit.UnitBox, tie, new Vector3(x, 0.1f, 0f), Vector3.zero, new Vector3(0.34f, 0.08f, 3.2f));
            for (float z = -2.5f; z <= 2.5f; z += 1.25f)
                for (float x = -40f; x <= 40f; x += 10f)
                    BlockKit.Part(t, "Post", BlockKit.UnitBox, new Color(1f, 0.3f, 0.22f), new Vector3(x, 0.55f, z), Vector3.zero, new Vector3(0.2f, 0.9f, 0.2f));
            _trackBlink = BlockKit.Part(t, "WarnBar", BlockKit.UnitBox, new Color(1f, 0.25f, 0.18f, 0.9f), new Vector3(0f, 1.12f, 2.5f), Vector3.zero, new Vector3(82f, 0.18f, 0.18f), true);
            t.gameObject.SetActive(false);
            return t;
        }

        private Transform CreateTrainView(Transform parent)
        {
            var go = new GameObject("EventTrain");
            Transform t = go.transform;
            t.SetParent(parent, false);
            Color body = new Color(0.24f, 0.26f, 0.32f);
            Color copper = new Color(0.62f, 0.2f, 0.18f);
            Color stripe = new Color(0.95f, 0.72f, 0.22f);
            Color dark = new Color(0.12f, 0.13f, 0.16f);
            float[] zs = { -4.0f, 0f, 4.0f };
            for (int i = 0; i < 3; i++)
            {
                float z = zs[i];
                BlockKit.Part(t, "Body" + i, BlockKit.UnitBox, i == 2 ? copper : body, new Vector3(0f, 1.5f, z), Vector3.zero, new Vector3(2.9f, 2.1f, 3.4f));
                BlockKit.Part(t, "Roof" + i, BlockKit.UnitBox, dark, new Vector3(0f, 2.66f, z), Vector3.zero, new Vector3(2.72f, 0.25f, 3.25f));
                BlockKit.Part(t, "Skirt" + i, BlockKit.UnitBox, dark, new Vector3(0f, 0.45f, z), Vector3.zero, new Vector3(2.72f, 0.5f, 3.3f));
                BlockKit.Part(t, "Stripe" + i, BlockKit.UnitBox, stripe, new Vector3(0f, 1.36f, z), Vector3.zero, new Vector3(2.97f, 0.26f, 3.44f));
                for (int w = 0; w < 4; w++)
                {
                    float wx = (w % 2 == 0 ? 1f : -1f) * 1.16f;
                    float wz = z + (w < 2 ? 1.0f : -1.0f);
                    BlockKit.Part(t, "Wheel", BlockKit.Cylinder, dark, new Vector3(wx, 0.34f, wz), new Vector3(0f, 0f, 90f), new Vector3(0.55f, 0.18f, 0.55f));
                }
                BlockKit.Part(t, "WinL", BlockKit.UnitBox, new Color(1f, 0.93f, 0.62f), new Vector3(-1.47f, 1.95f, z), Vector3.zero, new Vector3(0.05f, 0.5f, 2.2f));
                BlockKit.Part(t, "WinR", BlockKit.UnitBox, new Color(1f, 0.93f, 0.62f), new Vector3(1.47f, 1.95f, z), Vector3.zero, new Vector3(0.05f, 0.5f, 2.2f));
            }
            BlockKit.Part(t, "Chimney", BlockKit.Cylinder, dark, new Vector3(0f, 3.15f, 4.35f), Vector3.zero, new Vector3(0.58f, 0.9f, 0.58f));
            BlockKit.Part(t, "ChimneyTop", BlockKit.Cylinder, stripe, new Vector3(0f, 3.63f, 4.35f), Vector3.zero, new Vector3(0.72f, 0.14f, 0.72f));
            BlockKit.Part(t, "Lamp", BlockKit.UnitBox, new Color(1f, 0.95f, 0.62f), new Vector3(0f, 2.12f, 5.74f), Vector3.zero, new Vector3(0.62f, 0.46f, 0.18f));
            BlockKit.Part(t, "Plow", BlockKit.UnitBox, stripe, new Vector3(0f, 0.52f, 5.76f), new Vector3(20f, 0f, 0f), new Vector3(2.72f, 0.72f, 0.42f));
            t.gameObject.SetActive(false);
            return t;
        }

        private Transform CreateTornadoView(Transform parent)
        {
            var go = new GameObject("EventTornado");
            Transform t = go.transform;
            t.SetParent(parent, false);
            Color[] cols = { new Color(0.24f, 0.25f, 0.3f, 0.86f), new Color(0.38f, 0.4f, 0.46f, 0.82f), new Color(0.52f, 0.54f, 0.6f, 0.78f) };
            for (int i = 0; i < 7; i++)
            {
                float y = 0.6f + i * 1.15f;
                float d = 1.7f + i * 0.62f;
                var seg = new GameObject("Seg" + i).transform;
                seg.SetParent(t, false);
                seg.localPosition = new Vector3(0f, y, 0f);
                BlockKit.Part(seg, "Ring", BlockKit.Cylinder, cols[i % 3], Vector3.zero, Vector3.zero, new Vector3(d, 0.92f, d), true);
                BlockKit.Part(seg, "Arm", BlockKit.UnitBox, new Color(0.72f, 0.7f, 0.64f, 0.78f), new Vector3(d * 0.36f, 0f, 0f), new Vector3(0f, 0f, 18f), new Vector3(d * 0.3f, 0.55f, 0.22f), true);
                _tornadoSegs.Add(seg);
            }
            BlockKit.Part(t, "Debris", BlockKit.Disc, new Color(0.2f, 0.18f, 0.16f, 0.7f), new Vector3(0f, 0.07f, 0f), Vector3.zero, new Vector3(7.6f, 1f, 7.6f), true);
            t.gameObject.SetActive(false);
            return t;
        }

        private void SpawnRubble(int idx)
        {
            if (_dynamicRoot == null) return;
            RectA b = Arena.Buildings[idx];
            var go = new GameObject("Rubble" + idx);
            go.transform.SetParent(_dynamicRoot.transform, false);
            go.transform.localPosition = new Vector3(b.X, 0f, b.Y);
            var rng = new System.Random(777 + idx * 131);
            Color[] cols = { new Color(0.54f, 0.5f, 0.46f), new Color(0.68f, 0.6f, 0.5f), new Color(0.44f, 0.4f, 0.38f), new Color(0.6f, 0.42f, 0.34f) };
            for (int i = 0; i < 10; i++)
            {
                float x = ((float)rng.NextDouble() - 0.5f) * b.W * 0.72f;
                float z = ((float)rng.NextDouble() - 0.5f) * b.H * 0.72f;
                float sx = 0.5f + (float)rng.NextDouble() * 1.15f;
                float sy = 0.22f + (float)rng.NextDouble() * 0.55f;
                float sz = 0.5f + (float)rng.NextDouble() * 1.15f;
                BlockKit.Part(go.transform, "Debris" + i, BlockKit.UnitBox, cols[i % cols.Length], new Vector3(x, sy * 0.5f, z),
                    new Vector3(((float)rng.NextDouble() - 0.5f) * 28f, ((float)rng.NextDouble() - 0.5f) * 50f, ((float)rng.NextDouble() - 0.5f) * 28f), new Vector3(sx, sy, sz));
            }
            BlockKit.Part(go.transform, "Dust", BlockKit.Disc, new Color(0.62f, 0.58f, 0.52f, 0.22f), new Vector3(0f, 0.06f, 0f), Vector3.zero, new Vector3(b.W * 1.15f, 1f, b.H * 1.15f), true);
            _rubble.Add(go);
        }

        private void UpdateEventViews(float dt, float time)
        {
            if (_view == null) return;
            ulong mask = _view.BuildingDownMask;
            ulong fresh = mask & ~_shownBuildingMask;
            if (fresh != 0UL)
            {
                float nearest = float.MaxValue;
                for (int i = 0; i < Arena.Buildings.Length && i < 64; i++)
                {
                    if ((fresh & (1UL << i)) == 0) continue;
                    if (_buildingViews != null && i < _buildingViews.Length && _buildingViews[i] != null) _buildingViews[i].gameObject.SetActive(false);
                    SpawnRubble(i);
                    Vec2 bc = new Vec2(Arena.Buildings[i].X, Arena.Buildings[i].Y);
                    SpawnFur(bc, new Color(0.62f, 0.58f, 0.54f), 16);
                    SpawnFur(bc, new Color(0.78f, 0.52f, 0.36f), 10);
                    if (_localHuman != null) nearest = Mathf.Min(nearest, Vec2.Distance(_localHuman.Pos, bc));
                }
                _shownBuildingMask |= fresh;
                if (nearest < 22f) { _shakeTimer = 0.45f; _shakeMag = 0.42f; }
                if (Sfx.Instance != null) { Sfx.Instance.PlayHit(); Sfx.Instance.PlayHiss(); }
            }
            else _shownBuildingMask = mask;

            bool fishOn = false;
            for (int i = 0; i < _view.Critters.Count; i++)
            {
                Critter cr = _view.Critters[i];
                if (cr.Active && cr.Kind == CritterKind.WalkingFish) { fishOn = true; break; }
            }
            if (fishOn && !_sawWalkingFish)
            {
                if (Sfx.Instance != null) { Sfx.Instance.PlayYowl(); Sfx.Instance.PlayMeow(); }
                _shakeTimer = 0.25f;
                _shakeMag = 0.2f;
            }
            _sawWalkingFish = fishOn;

            MapEventKind ev = _view.MapEvent;
            if (ev != _lastEventKind)
            {
                if (ev == MapEventKind.Train)
                {
                    if (Sfx.Instance != null) { Sfx.Instance.PlayYowl(); Sfx.Instance.PlayHiss(); }
                    _shakeTimer = 0.3f;
                    _shakeMag = 0.25f;
                }
                else if (ev == MapEventKind.Tornado)
                {
                    if (Sfx.Instance != null) { Sfx.Instance.PlayHiss(); Sfx.Instance.PlayYowl(); }
                    _shakeTimer = 0.25f;
                    _shakeMag = 0.22f;
                }
                _lastEventKind = ev;
            }

            bool trainOn = ev == MapEventKind.Train && _trainRoot != null;
            if (_trainRoot != null && _trainRoot.gameObject.activeSelf != trainOn) _trainRoot.gameObject.SetActive(trainOn);
            if (_trackRoot != null && _trackRoot.gameObject.activeSelf != trainOn) _trackRoot.gameObject.SetActive(trainOn);
            if (trainOn)
            {
                Vec2 pos = _view.MapEventPos;
                Vec2 to = _view.MapEventTarget - pos;
                Vec2 dir = to.SqrLength > 0.01f ? to.Normalized : new Vec2(1f, 0f);
                float yaw = Mathf.Atan2(dir.X, dir.Y) * Mathf.Rad2Deg;
                bool moving = _view.MapEventWarn <= 0f;
                float sh = moving ? 0.045f : 0.015f;
                _trainRoot.position = new Vector3(pos.X + Mathf.Sin(time * 41f) * sh, 0f, pos.Y + Mathf.Cos(time * 37f) * sh);
                _trainRoot.rotation = Quaternion.Euler(0f, yaw, 0f);
                _trackRoot.position = new Vector3(0f, 0f, _view.MapEventTarget.Y);
                if (_trackBlink != null)
                {
                    bool blink = Mathf.Sin(time * 9f) > 0f;
                    BlockKit.SetColor(_trackBlink, blink ? new Color(1f, 0.25f, 0.18f, 0.95f) : new Color(1f, 0.85f, 0.3f, 0.75f));
                }
                _eventFxTimer -= dt;
                if (moving && _eventFxTimer <= 0f)
                {
                    _eventFxTimer = 0.05f;
                    SpawnFur(pos, new Color(0.56f, 0.55f, 0.57f), 2);
                    SpawnFur(pos, new Color(0.86f, 0.6f, 0.38f), 1);
                    if (_localHuman != null && Vec2.Distance(_localHuman.Pos, pos) < 18f)
                    {
                        _shakeTimer = Mathf.Max(_shakeTimer, 0.08f);
                        _shakeMag = Mathf.Max(_shakeMag, 0.16f);
                    }
                }
            }

            bool tornadoOn = ev == MapEventKind.Tornado && _tornadoRoot != null;
            if (_tornadoRoot != null && _tornadoRoot.gameObject.activeSelf != tornadoOn) _tornadoRoot.gameObject.SetActive(tornadoOn);
            if (tornadoOn)
            {
                Vec2 pos = _view.MapEventPos;
                float warn = _view.MapEventWarn;
                float grow = warn > 0f ? Mathf.Clamp01(1f - warn / 1.6f) : 1f;
                float scale = 0.25f + 0.75f * grow;
                _tornadoRoot.position = new Vector3(pos.X, 0f, pos.Y);
                _tornadoRoot.localScale = new Vector3(scale, scale, scale);
                for (int i = 0; i < _tornadoSegs.Count; i++)
                {
                    _tornadoSegs[i].localRotation = Quaternion.Euler(0f, time * (200f + i * 55f) * (i % 2 == 0 ? 1f : -1f), 0f);
                    _tornadoSegs[i].localPosition = new Vector3(Mathf.Sin(time * 7f + i) * 0.28f, 0.6f + i * 1.15f, Mathf.Cos(time * 6f + i * 1.4f) * 0.28f);
                }
                _eventFxTimer -= dt;
                if (warn <= 0f && _eventFxTimer <= 0f)
                {
                    _eventFxTimer = 0.08f;
                    float ang = time * 4f;
                    SpawnFur(new Vec2(pos.X + Mathf.Cos(ang) * 2.4f, pos.Y + Mathf.Sin(ang) * 2.4f), new Color(0.62f, 0.6f, 0.56f), 2);
                }
            }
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
            List<Prop> allProps = _view.Props;
            if (_propViews != null && allProps.Count > _propViews.Length)
            {
                int oldLen = _propViews.Length;
                Array.Resize(ref _propViews, allProps.Count);
                Array.Resize(ref _lastPropHp, allProps.Count);
                Array.Resize(ref _propPrevAvail, allProps.Count);
                Array.Resize(ref _propPrevOn, allProps.Count);
                Array.Resize(ref _propPrevInFlight, allProps.Count);
                Array.Resize(ref _propPrevRespawning, allProps.Count);
                Array.Resize(ref _propTrailTimer, allProps.Count);
                Transform droot = _dynamicRoot.transform;
                for (int i = oldLen; i < allProps.Count; i++)
                {
                    Prop np = allProps[i];
                    _propViews[i] = PropView3D.Create(droot, np);
                    _lastPropHp[i] = np.Hp;
                    _propPrevAvail[i] = np.Available;
                    _propPrevOn[i] = np.On;
                    _propPrevInFlight[i] = np.InFlight;
                    _propPrevRespawning[i] = np.Respawning;
                }
            }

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
                PropType carriedType = (PropType)0;
                bool carriedLit = false;
                if (c.Carry == CarryKind.Prop && c.CarryPropId >= 0 && c.CarryPropId < allProps.Count)
                {
                    Prop cp = allProps[c.CarryPropId];
                    carriedType = cp.Type;
                    carriedLit = cp.On;
                }
                float fade = 1f;
                if (c.State == CatState.Airborne) fade = 0.34f;
                else if (c.IsInvisible) fade = (_localHuman != null && c.Id == _localHuman.Id) ? 0.36f : 0.16f;
                _catRigs[i].Update(c, _view.GetPrevCatPos(i), c.Pos, alpha, rdt, time, animTime, animDt, carriedType, carriedLit, fade);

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
                if (i >= _critterViews.Count)
                {
                    _critterViews.Add(CritterView3D.Create(_dynamicRoot.transform, cr.Kind, cr.Id));
                    if (cr.Kind == CritterKind.GiantRat)
                    {
                        if (Sfx.Instance != null) { Sfx.Instance.PlayHiss(); Sfx.Instance.PlayYowl(); }
                        _shakeTimer = 0.35f;
                        _shakeMag = 0.4f;
                    }
                }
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

            // --- restricted zone / pond zone / ice rink ---
            bool iceRule = _view.ActiveRule == RuleType.IceRink;
            bool zoneOn = (_view.ActiveRule == RuleType.RestrictedZone || _view.ActiveRule == RuleType.AwayFromPond || iceRule) && _view.RuleTimeLeft > 0f;
            _zoneFill.enabled = zoneOn;
            _zoneRing.enabled = zoneOn;
            if (_zoneSpark != null) _zoneSpark.enabled = zoneOn && iceRule;
            if (zoneOn)
            {
                bool pond = _view.ActiveRule == RuleType.AwayFromPond;
                Vector3 zc = new Vector3(_view.RuleZoneCenter.X, 0f, _view.RuleZoneCenter.Y);
                float d = _view.RuleZoneRadius * 2f;
                _zoneFill.transform.position = zc + new Vector3(0f, 0.065f, 0f);
                _zoneFill.transform.localScale = new Vector3(d, 1f, d);
                float pulse = 0.18f + 0.07f * Mathf.Sin(time * 8f);
                if (iceRule)
                {
                    float sheen = 0.26f + 0.09f * Mathf.Sin(time * 3.2f);
                    BlockKit.SetColor(_zoneFill, new Color(0.66f, 0.9f, 1f, sheen));
                    _zoneRing.transform.position = zc + new Vector3(0f, 0.07f, 0f);
                    _zoneRing.transform.localScale = new Vector3(d, 1f, d);
                    BlockKit.SetColor(_zoneRing, new Color(0.86f, 0.97f, 1f, 0.95f));
                    if (_zoneSpark != null)
                    {
                        float ss = d * (0.58f + 0.08f * Mathf.Sin(time * 2.4f));
                        _zoneSpark.transform.position = zc + new Vector3(0f, 0.075f, 0f);
                        _zoneSpark.transform.localScale = new Vector3(ss, 1f, ss);
                        _zoneSpark.transform.localRotation = Quaternion.Euler(0f, time * 46f, 0f);
                        BlockKit.SetColor(_zoneSpark, new Color(1f, 1f, 1f, 0.55f));
                    }
                }
                else
                {
                    BlockKit.SetColor(_zoneFill, pond ? new Color(0.3f, 0.72f, 1f, pulse) : new Color(1f, 0.13f, 0.12f, pulse));
                    _zoneRing.transform.position = zc + new Vector3(0f, 0.07f, 0f);
                    _zoneRing.transform.localScale = new Vector3(d, 1f, d);
                    BlockKit.SetColor(_zoneRing, pond ? new Color(0.4f, 0.82f, 1f, 0.9f) : new Color(1f, 0.2f, 0.15f, 0.88f));
                }
            }

            // --- rings (own player / marked violators / taboo cat) ---
            int ri = 0;
            if (_localHuman != null && !_localHuman.Dead && !_localHuman.IsHidden && _localHuman.State != CatState.PlayDead)
            {
                Vec2 hp = Vec2.Lerp(_view.GetPrevCatPos(_localHuman.Id), _localHuman.Pos, alpha);
                ri = PlaceRing(ri, hp, 1.05f + 0.05f * Mathf.Sin(time * 4f), new Color(1f, 1f, 1f, 0.85f));
                // Radar ring: only computed/drawn for the local human's own view.
                bool radarOn = _localHuman.Carry == CarryKind.Prop && _localHuman.CarryPropId >= 0 && _localHuman.CarryPropId < allProps.Count &&
                               allProps[_localHuman.CarryPropId].Type == PropType.Radar;
                if (radarOn)
                {
                    float nd = Scoring.NearestOtherHumanDistance(_view, _localHuman);
                    float close = nd > 0f ? Mathf.Clamp01(1f - nd / Mathf.Max(1f, _cfg.RadarRange)) : 0f;
                    float pulseSpeed = nd > 0f ? 2.6f + close * 9f : 1.4f;
                    float pulse = 0.5f + 0.5f * Mathf.Sin(time * pulseSpeed);
                    Color rc = nd > 0f ? Color.Lerp(new Color(0.3f, 0.95f, 0.66f), new Color(1f, 0.26f, 0.2f), close) : new Color(0.4f, 0.72f, 0.82f);
                    float ra = nd > 0f ? Mathf.Clamp01(0.42f + 0.45f * close + 0.2f * pulse) : 0.24f;
                    rc.a = ra;
                    if (_radarRing != null)
                    {
                        _radarRing.enabled = true;
                        _radarRing.transform.position = new Vector3(hp.X, 0.072f, hp.Y);
                        _radarRing.transform.localRotation = Quaternion.Euler(0f, time * (20f + close * 90f), 0f);
                        float d1 = 1.3f + close * 2.6f + 0.22f * pulse;
                        _radarRing.transform.localScale = new Vector3(d1, 1f, d1);
                        BlockKit.SetColor(_radarRing, rc);
                    }
                    if (_radarRing2 != null)
                    {
                        _radarRing2.enabled = true;
                        _radarRing2.transform.position = new Vector3(hp.X, 0.074f, hp.Y);
                        _radarRing2.transform.localRotation = Quaternion.identity;
                        float kk = Mathf.Repeat(time * pulseSpeed * 0.35f, 1f);
                        float d2 = 1.0f + kk * (1.6f + close * 3.4f);
                        _radarRing2.transform.localScale = new Vector3(d2, 1f, d2);
                        Color rc2 = rc;
                        rc2.a = ra * (1f - kk) * 0.8f;
                        BlockKit.SetColor(_radarRing2, rc2);
                    }
                }
                else
                {
                    if (_radarRing != null && _radarRing.enabled) _radarRing.enabled = false;
                    if (_radarRing2 != null && _radarRing2.enabled) _radarRing2.enabled = false;
                }
            }
            else
            {
                if (_radarRing != null && _radarRing.enabled) _radarRing.enabled = false;
                if (_radarRing2 != null && _radarRing2.enabled) _radarRing2.enabled = false;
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

            // --- M20 water column fade ---
            if (_waterBeamTimer > 0f)
            {
                _waterBeamTimer -= rdt;
                if (_waterBeamTimer <= 0f)
                {
                    if (_waterBeam != null && _waterBeam.enabled) _waterBeam.enabled = false;
                    if (_waterSplash != null && _waterSplash.enabled) _waterSplash.enabled = false;
                }
                else
                {
                    float wk = Mathf.Clamp01(_waterBeamTimer / 0.26f);
                    if (_waterBeam != null && _waterBeam.enabled) BlockKit.SetColor(_waterBeam, new Color(0.55f, 0.86f, 1f, 0.9f * wk));
                    if (_waterSplash != null && _waterSplash.enabled)
                    {
                        float ss = 1.1f + (1f - wk) * 1.4f;
                        _waterSplash.transform.localScale = new Vector3(ss, 1f, ss);
                        BlockKit.SetColor(_waterSplash, new Color(0.72f, 0.93f, 1f, 0.9f * wk));
                    }
                }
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
            float visionFactor = _localHuman != null && _localHuman.WearingBag ? _cfg.PaperBagVisionFactor : 1f;
            if (_localHuman != null && _localHuman.State == CatState.Airborne) visionFactor *= _cfg.TrampolineVisionFactor;
            _hud.SetVisionRadiusFactor(visionFactor);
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
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("自信音游", _gButton)) _sim.DebugForceRule(RuleType.RhythmCat);
            if (GUILayout.Button("弹力极强", _gButton)) _sim.DebugForceRule(RuleType.BouncyProps);
            if (GUILayout.Button("遛基场", _gButton)) _sim.DebugForceRule(RuleType.IceRink);
            GUILayout.EndHorizontal();

            GUILayout.Space(3f);
            GUILayout.Label("M20 道具（直接叼到嘴里）", _gLabel);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("隐身衣", _gButton)) _sim.DebugGiveCarried(0, PropType.InvisibilityCloak);
            if (GUILayout.Button("水枪", _gButton)) _sim.DebugGiveCarried(0, PropType.WaterGun);
            if (GUILayout.Button("香蕉皮", _gButton)) _sim.DebugGiveCarried(0, PropType.BananaPeel);
            if (GUILayout.Button("布条", _gButton)) _sim.DebugGiveCarried(0, PropType.ClothStrip);
            if (GUILayout.Button("弹力胶", _gButton)) _sim.DebugGiveCarried(0, PropType.BouncyGlue);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("长刀", _gButton)) _sim.DebugGiveCarried(0, PropType.LongKnife);
            if (GUILayout.Button("雷达", _gButton)) _sim.DebugGiveCarried(0, PropType.Radar);
            if (GUILayout.Button("滑板", _gButton)) _sim.DebugGiveCarried(0, PropType.Skateboard);
            if (GUILayout.Button("炸药", _gButton)) _sim.DebugGiveCarried(0, PropType.Firecracker);
            if (GUILayout.Button("气球", _gButton)) _sim.DebugGiveCarried(0, PropType.Balloon);
            GUILayout.EndHorizontal();

            GUILayout.Space(3f);
            GUILayout.Label("地图事件（主菜单【对局设置】可选 默认/更危险）", _gLabel);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("火车(北)", _gButton)) _sim.DebugTriggerTrain(0);
            if (GUILayout.Button("火车(南)", _gButton)) _sim.DebugTriggerTrain(1);
            if (GUILayout.Button("大老鼠", _gButton) && _localHuman != null) _sim.DebugSpawnGiantRat(_localHuman.Pos + new Vec2(6f, 0f));
            if (GUILayout.Button("龙卷风", _gButton)) _sim.DebugTriggerTornado(_localHuman != null ? _localHuman.Pos + new Vec2(3f, 0f) : new Vec2(3f, 0f));
            if (GUILayout.Button("陨石雨", _gButton)) _sim.DebugTriggerMeteorShower();
            if (GUILayout.Button("海洋盛宴", _gButton)) _sim.DebugTriggerFishFeast();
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
            if (GUILayout.Button("黎明", _gButton)) _debugTimePhase = (int)TimeOfDay.Dawn;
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

        private static bool RPulse(float t, float s, float d)
        {
            return t >= s && t < s + d;
        }

        private void ReelBegin()
        {
            if (_sim == null) return;
            _sim.Config.StartCountdown = 0f;
            _sim.Config.AiAggressionMode = 2;
            _sim.Config.TimeFlowMode = 0;
            _sim.Config.MapEventMode = -1;
            if (_hasReelPos) _sim.DebugTeleportHuman(0, _reelPos);
            _localHuman = _sim.FindHuman(0);
            if (_reelTime >= 0f) _sim.DebugSetTime(_reelTime);
            if (_localHuman != null) _localHuman.Facing = 0f;
            _reelFlagA = false; _reelFlagB = false;
            _reelTickCount = 0;
            ReelSetup();
            if (_localHuman != null)
            {
                _camTarget = _localHuman.Pos;
                _camLook = Vec2.Zero;
                SnapCamera();
            }
        }

        private void ReelSetup()
        {
            if (_sim == null || _localHuman == null) return;
            Cat h = _localHuman;
            switch (_reelName)
            {
                case "opening":
                    PromoPlaceAi(h.Pos + new Vec2(1.4f, 0f), 6, 2.0f, 0.3f, 2.0f);
                    break;
                case "origin_life":
                    PromoPlaceAi(h.Pos + new Vec2(0f, -0.4f), 12, 2.6f, 0.2f, 1.6f);
                    break;
                case "origin_fun":
                    _sim.DebugButtonOutcome = 0;
                    _sim.DebugSpawnProp(PropType.MysteryButton, h.Pos + new Vec2(1.15f, 0f));
                    PromoPlaceAi(h.Pos + new Vec2(1.4f, 0f), 8, 2.8f, 0.3f, 4f);
                    break;
                case "rules_prep":
                    PromoPlaceAi(h.Pos + new Vec2(0f, 0f), 8, 2.5f, 0.3f, 3f);
                    break;
                case "groom":
                    PromoPlaceAi(h.Pos + new Vec2(2.2f, 0f), 5, 2.2f, 0.4f, 4f);
                    break;
                case "nap":
                    _sim.DebugForceRule(RuleType.Nap);
                    PromoPlaceAi(h.Pos + new Vec2(2.2f, 0f), 5, 2.2f, 0.4f, 4f);
                    break;
                case "cloak":
                    _sim.DebugGiveCarried(0, PropType.InvisibilityCloak);
                    PromoPlaceAi(h.Pos + new Vec2(6f, 0f), 5, 2.0f, 0.3f, 3f);
                    break;
                case "act_banana":
                    _sim.DebugGiveCarried(0, PropType.BananaPeel);
                    PromoPlaceAi(h.Pos + new Vec2(-4f, 1.5f), 3, 1.8f, 0.2f, 4f);
                    break;
                case "act_train":
                    _sim.DebugTriggerTrain(0);
                    PromoPlaceAi(h.Pos + new Vec2(0f, 2.6f), 5, 1.8f, 0.1f, 6f);
                    break;
                case "act_rat":
                {
                    Critter cr = _sim.DebugSpawnGiantRat(h.Pos + new Vec2(4.5f, 0f));
                    PromoPlaceAi(h.Pos + new Vec2(-4f, 1f), 3, 2.0f, 0.3f, 4f);
                    break;
                }
                case "act_meteor":
                    PromoPlaceAi(h.Pos + new Vec2(0f, 0f), 8, 2.6f, 0.2f, 5f);
                    break;
                case "act_fish":
                    _sim.DebugTriggerFishFeast(h.Pos.X);
                    PromoPlaceAi(h.Pos + new Vec2(0f, 0f), 6, 2.5f, 0.3f, 5f);
                    break;
                case "act_hole":
                {
                    Prop bh = _sim.DebugSpawnProp(PropType.BlackHole, h.Pos + new Vec2(1.15f, 0f));
                    PromoPlaceAi(bh.Pos, 9, 5.0f, 0.2f, 8f);
                    break;
                }
                case "ev_train":
                    _sim.DebugTriggerTrain(0);
                    PromoPlaceAi(h.Pos + new Vec2(0f, 2.8f), 8, 2.2f, 0.1f, 6f);
                    break;
                case "ev_rat":
                    _sim.DebugSpawnGiantRat(h.Pos + new Vec2(4.2f, 0f));
                    PromoPlaceAi(h.Pos + new Vec2(-5f, 0f), 5, 2.2f, 0.3f, 4f);
                    break;
                case "ev_tornado":
                    _sim.DebugTriggerTornado(h.Pos + new Vec2(3.2f, 0f));
                    PromoPlaceAi(h.Pos + new Vec2(4.5f, 0f), 8, 2.5f, 0.3f, 6f);
                    break;
                case "ev_meteor":
                    PromoPlaceAi(h.Pos + new Vec2(0f, 0f), 10, 3.0f, 0.2f, 5f);
                    break;
                case "ev_fish":
                    _sim.DebugTriggerFishFeast(h.Pos.X);
                    PromoPlaceAi(h.Pos + new Vec2(0f, 0f), 7, 2.5f, 0.3f, 5f);
                    break;
                case "water":
                    _sim.DebugGiveCarried(0, PropType.WaterGun);
                    PromoPlaceAi(h.Pos + new Vec2(3.4f, 0f), 3, 1.1f, 0.3f, 8f);
                    break;
                case "radar":
                    _sim.DebugGiveCarried(0, PropType.Radar);
                    for (int i = 0; i < _sim.Cats.Count; i++)
                    {
                        Cat oc = _sim.Cats[i];
                        if (!oc.IsHuman || oc.Id == h.Id) continue;
                        if (oc.PlayerSlot >= 0) _sim.DebugTeleportHuman(oc.PlayerSlot, h.Pos + new Vec2(8f, 0f));
                    }
                    PromoPlaceAi(h.Pos + new Vec2(4f, 0f), 5, 2.5f, 0.2f, 5f);
                    break;
                case "skate":
                    _sim.DebugGiveCarried(0, PropType.Skateboard);
                    PromoPlaceAi(h.Pos + new Vec2(7f, 2.5f), 2, 1.5f, 0.2f, 8f);
                    break;
                case "cloth":
                    _sim.DebugGiveCarried(0, PropType.ClothStrip);
                    PromoPlaceAi(h.Pos + new Vec2(2.5f, 0f), 1, 0.2f, 0f, 8f);
                    for (int i = 0; i < _sim.Cats.Count; i++)
                    {
                        Cat oc = _sim.Cats[i];
                        if (oc.IsHuman) continue;
                        oc.AiIdleTimer = 9999f;
                        oc.AttackCooldown = 9999f;
                    }
                    break;
                case "glue":
                    _sim.DebugSpawnProp(PropType.CardboardBox, h.Pos + new Vec2(2.3f, 0f));
                    _sim.DebugGiveCarried(0, PropType.BouncyGlue);
                    break;
                case "balloon":
                    _sim.DebugGiveCarried(0, PropType.Balloon);
                    PromoPlaceAi(h.Pos + new Vec2(-5f, 0f), 3, 2.0f, 0.2f, 5f);
                    break;
                case "fire":
                    _sim.DebugGiveCarried(0, PropType.Firecracker);
                    PromoPlaceAi(h.Pos + new Vec2(4.2f, 0f), 3, 1.1f, 0.2f, 8f);
                    break;
                case "skill_stress":
                    _sim.DebugSetHumanSkill(0, SkillType.StegoMode);
                    PromoPlaceAi(h.Pos + new Vec2(2.8f, 0f), 4, 2.0f, 0.2f, 5f);
                    break;
                case "outro":
                    PromoPlaceAi(h.Pos + new Vec2(0f, 0f), 10, 2.2f, 0.2f, 1.2f);
                    break;
                case "poster_bg":
                    PromoPlaceAi(h.Pos + new Vec2(0f, 0f), 9, 2.4f, 0.3f, 1.5f);
                    break;
                default:
                    PromoPlaceAi(h.Pos + new Vec2(0f, 0f), 6, 2.4f, 0.3f, 4f);
                    break;
            }
        }

        private void ReelTick(float t)
        {
            if (_sim == null) return;
            switch (_reelName)
            {
                case "origin_fun":
                    if (t >= 2.7f && !_reelFlagA)
                    {
                        _reelFlagA = true;
                        _sim.DebugGiveCarried(0, PropType.LongKnife);
                    }
                    break;
                case "balloon":
                    if (t >= 1.15f && !_reelFlagA)
                    {
                        _reelFlagA = true;
                        _sim.DebugDamage(0, 1f);
                    }
                    break;
                case "skill_stress":
                    if (t >= 1.45f && !_reelFlagA)
                    {
                        _reelFlagA = true;
                        _sim.DebugTriggerReflexForHuman(0, ReflexType.PuffUp);
                    }
                    break;
                case "act_meteor":
                    if (_localHuman != null)
                    {
                        if (t >= 0.06f && _reelTickCount == 0)
                        {
                            _reelTickCount = 1;
                            _sim.DebugTriggerMeteor(_localHuman.Pos + new Vec2(1.1f, 2.0f), 1.8f);
                        }
                        else if (t >= 2.1f && _reelTickCount == 1)
                        {
                            _reelTickCount = 2;
                            _sim.DebugTriggerMeteor(_localHuman.Pos + new Vec2(-1.3f, 1.5f), 1.8f);
                        }
                    }
                    break;
                case "ev_meteor":
                    if (_localHuman != null)
                    {
                        if (t >= 0.06f && _reelTickCount == 0)
                        {
                            _reelTickCount = 1;
                            _sim.DebugTriggerMeteor(_localHuman.Pos + new Vec2(1.2f, 2.1f), 1.7f);
                        }
                        else if (t >= 1.85f && _reelTickCount == 1)
                        {
                            _reelTickCount = 2;
                            _sim.DebugTriggerMeteor(_localHuman.Pos + new Vec2(-1.6f, 1.4f), 1.7f);
                        }
                        else if (t >= 3.55f && _reelTickCount == 2)
                        {
                            _reelTickCount = 3;
                            _sim.DebugTriggerMeteor(_localHuman.Pos + new Vec2(0.2f, -0.6f), 1.7f);
                        }
                    }
                    break;
            }
        }

        private InputCommand ReelCommand(float t)
        {
            var cmd = new InputCommand();
            switch (_reelName)
            {
                case "opening":
                {
                    float a = t < 2.0f ? 0.5f : 0.15f;
                    cmd.MoveX = Mathf.Cos(t * 1.1f) * a;
                    cmd.MoveY = Mathf.Sin(t * 1.1f) * a;
                    if ((t % 0.7f) < 0.1f) cmd.Attack = true;
                    if (RPulse(t, 1.9f, 0.1f)) cmd.Hiss = true;
                    break;
                }
                case "origin_life":
                    cmd.MoveX = Mathf.Cos(t * 0.85f) * 0.25f;
                    cmd.MoveY = Mathf.Sin(t * 0.85f) * 0.25f;
                    if (RPulse(t, 0.7f, 0.1f)) cmd.Hiss = true;
                    if (RPulse(t, 2.1f, 0.12f)) cmd.Yowl = true;
                    break;
                case "origin_fun":
                    if (RPulse(t, 0.32f, 0.08f)) cmd.Interact = true;
                    if (RPulse(t, 1.5f, 0.1f)) cmd.Hiss = true;
                    if (t >= 2.8f && t < 5.7f) cmd.Attack = true;
                    cmd.MoveX = Mathf.Sin(t * 2.1f) * 0.2f;
                    break;
                case "rules_prep":
                    cmd.MoveX = Mathf.Cos(t * 0.9f) * 0.25f;
                    cmd.MoveY = Mathf.Sin(t * 0.9f) * 0.25f;
                    break;
                case "groom":
                case "nap":
                    if (RPulse(t, 0.3f, 0.22f)) cmd.Groom = true;
                    break;
                case "cloak":
                    if (RPulse(t, 0.2f, 0.08f)) cmd.Attack = true;
                    if (t > 0.55f) { cmd.MoveX = -0.55f; cmd.MoveY = Mathf.Sin(t * 2f) * 0.3f; }
                    break;
                case "act_banana":
                    if (RPulse(t, 0.2f, 0.08f)) cmd.Attack = true;
                    if (t > 1.0f && t < 4.2f) cmd.MoveX = 0.9f;
                    break;
                case "act_train":
                case "ev_train":
                    cmd.MoveX = t < 2.4f ? -0.3f : 0.2f;
                    break;
                case "act_rat":
                    cmd.MoveX = -0.45f;
                    cmd.MoveY = Mathf.Sin(t * 2.2f) * 0.55f;
                    break;
                case "ev_rat":
                    cmd.MoveX = -0.55f;
                    cmd.MoveY = Mathf.Sin(t * 2.0f) * 0.45f;
                    break;
                case "act_meteor":
                case "ev_meteor":
                case "act_fish":
                case "ev_fish":
                    cmd.MoveX = Mathf.Cos(t * 0.9f) * 0.3f;
                    cmd.MoveY = Mathf.Sin(t * 0.9f) * 0.3f;
                    break;
                case "act_hole":
                    if (RPulse(t, 0.22f, 0.08f)) cmd.Interact = true;
                    cmd.MoveX = Mathf.Cos(t * 0.8f) * 0.15f;
                    break;
                case "water":
                    if ((t % 0.55f) < 0.09f) cmd.Attack = true;
                    break;
                case "radar":
                    cmd.MoveX = Mathf.Cos(t * 0.8f) * 0.35f;
                    cmd.MoveY = Mathf.Sin(t * 0.8f) * 0.35f;
                    break;
                case "skate":
                    if (RPulse(t, 0.22f, 0.08f)) cmd.Attack = true;
                    if (t > 0.36f) { cmd.MoveX = 0.85f; cmd.MoveY = Mathf.Sin(t * 1.8f) * 0.25f; }
                    break;
                case "cloth":
                    if (RPulse(t, 0.22f, 0.08f)) cmd.Attack = true;
                    if (t > 0.9f && t < 1.9f) cmd.MoveX = 0.35f;
                    break;
                case "glue":
                    if (RPulse(t, 0.22f, 0.08f)) cmd.Attack = true;
                    if (t > 0.72f && t < 1.5f) cmd.MoveX = 0.75f;
                    if (RPulse(t, 1.62f, 0.08f)) cmd.Interact = true;
                    break;
                case "balloon":
                    if (RPulse(t, 0.2f, 0.08f)) cmd.Attack = true;
                    if (t > 0.5f) { cmd.MoveX = Mathf.Cos(t * 1.5f) * 0.25f; cmd.MoveY = Mathf.Sin(t * 1.5f) * 0.25f; }
                    break;
                case "fire":
                    if (RPulse(t, 0.2f, 0.08f)) cmd.Attack = true;
                    if (RPulse(t, 0.8f, 0.08f)) cmd.Attack = true;
                    break;
                case "ev_tornado":
                    cmd.MoveX = -0.3f;
                    break;
                case "skill_stress":
                    if (RPulse(t, 0.15f, 0.08f)) cmd.Skill = true;
                    if (t > 0.6f) { cmd.MoveX = Mathf.Cos(t * 1.4f) * 0.3f; cmd.MoveY = Mathf.Sin(t * 1.4f) * 0.3f; }
                    break;
                case "outro":
                case "poster_bg":
                    cmd.MoveX = Mathf.Cos(t * 1.0f) * 0.35f;
                    cmd.MoveY = Mathf.Sin(t * 1.0f) * 0.35f;
                    if ((t % 0.65f) < 0.09f) cmd.Attack = true;
                    if (RPulse(t, 0.6f, 0.1f)) cmd.Yowl = true;
                    if (RPulse(t, 1.9f, 0.1f)) cmd.Hiss = true;
                    break;
                default:
                    cmd.MoveX = Mathf.Cos(t * 0.8f) * 0.25f;
                    cmd.MoveY = Mathf.Sin(t * 0.8f) * 0.25f;
                    break;
            }
            return cmd;
        }

        private void ApplyDemoSetup()
        {
            if (string.IsNullOrEmpty(_demoKind) || _sim == null || _localHuman == null) return;
            Cat h = _localHuman;
            h.Facing = Mathf.PI * 0.5f;
            for (int i = 0; i < _sim.Cats.Count; i++)
            {
                Cat oc = _sim.Cats[i];
                if (oc.IsHuman) continue;
                oc.Pos = new Vec2(40f, -23.5f);
                oc.Vel = Vec2.Zero;
                oc.AiIdleTimer = 99999f;
                oc.AiAttackHold = 99999f;
                oc.AttackCooldown = 99999f;
            }
            switch (_demoKind)
            {
                case "cloak": h.InvisTimer = 30f; break;
                case "cloth": h.ClothTimer = 30f; h.ClothGroomTimer = 30f; break;
                case "balloon": h.BalloonShield = true; break;
                case "glow": h.GlowTimer = 30f; break;
                case "skate": _sim.DebugGiveCarried(0, PropType.Skateboard); _sim.DebugUseCarried(0); break;
                case "air":
                    h.AirStart = h.Pos;
                    h.AirEnd = h.Pos + new Vec2(Mathf.Cos(h.Facing), Mathf.Sin(h.Facing)) * _cfg.TrampolineAirDistance;
                    h.AirDuration = _cfg.TrampolineAirTime;
                    h.AirTimer = _cfg.TrampolineAirTime;
                    h.State = CatState.Airborne;
                    break;
                case "water": _sim.DebugGiveCarried(0, PropType.WaterGun); break;
                case "banana": _sim.DebugGiveCarried(0, PropType.BananaPeel); break;
                case "fire":
                    _sim.DebugGiveCarried(0, PropType.Firecracker);
                    break;
                case "knife": _sim.DebugGiveCarried(0, PropType.LongKnife); break;
                case "radar": _sim.DebugGiveCarried(0, PropType.Radar); break;
                case "throw": _sim.DebugGiveCarried(0, PropType.ClothStrip); break;
            }
            _localHuman = _sim.FindHuman(0);
        }

        private static string TimeOfDayName(TimeOfDay t)
        {
            switch (t)
            {
                case TimeOfDay.Dusk: return "黄昏";
                case TimeOfDay.Night: return "夜晚";
                case TimeOfDay.Midnight: return "深夜最黑";
                case TimeOfDay.Dawn: return "黎明";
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

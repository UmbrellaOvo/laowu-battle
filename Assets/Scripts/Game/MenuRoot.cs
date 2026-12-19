using System;
using System.Collections.Generic;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using LaoWu.Core;
using LaoWu.Core.Net;
using UnityEngine;
using UnityEngine.UI;

namespace LaoWu.Game
{
    /// <summary>
    /// Main menu + LAN lobby UI: practice mode, official host room, join room (LAN scan or manual IP),
    /// and the pre-match lobby for both host and clients.
    /// </summary>
    public class MenuRoot : MonoBehaviour
    {
        private static readonly int[] AiPresets = { 12, 30, 60, 119 };
        private static readonly float[] MultPresets = { 10f, 12f, 15f, 20f };

        private static readonly Color Gold = new Color(1f, 0.86f, 0.35f, 1f);
        private static readonly Color SoftWhite = new Color(0.93f, 0.94f, 0.96f, 1f);
        private static readonly Color Dim = new Color(0.64f, 0.70f, 0.78f, 1f);

        private Canvas _canvas;
        private GameObject _mainGroup;
        private GameObject _hostOverlay;
        private GameObject _joinOverlay;
        private GameObject _lobbyOverlay;

        private InputField _nameField;
        private Text _statusText;
        private int _selectedAi = 12;
        private readonly Button[] _aiButtons = new Button[4];

        // Host lobby
        private NetServer _server;
        private int _serverLobbyVersion = -1;
        private float _aiMultiplier = 12f;
        private int _selectedMult = 1;
        private readonly Button[] _multButtons = new Button[4];
        private Text _hostInfoText;
        private Text _hostPlayersText;
        private Text _hostStatusText;

        // Client join / lobby
        private MatchClient _client;
        private int _clientLobbyVersion = -1;
        private InputField _ipField;
        private InputField _portField;
        private Text _joinStatusText;
        private Text _lobbyPlayersText;
        private Text _lobbyStatusText;
        private RectTransform _roomsRoot;
        private Text _lobbiesText;
        private readonly List<Button> _roomButtons = new List<Button>();
        private List<RoomInfo> _scannedRooms = new List<RoomInfo>();

        // Automation / screenshot flags
        private string _menuShotPath;
        private float _menuTime;
        private bool _menuShotDone;
        private float _menuShotAt;
        private bool _autoHost;
        private int _autoHostPort = NetServer.DefaultTcpPort;
        private int _autoStartPlayers = 1;
        private float _autoStartSec;
        private string _autoClientAddress;
        private float _stateTimer;
        private bool _autoStarted;
        private bool _openJoin;
        private float _scanTimer;
        private string _roomSignature = "";

        private void Start()
        {
            Application.runInBackground = true;
            Application.targetFrameRate = 60;
            if (TryAutoPractice()) return;
            ParseMenuArgs();
            BuildUi();
            if (!string.IsNullOrEmpty(_autoClientAddress))
            {
                OpenJoinPanel();
                string ip;
                int port;
                SplitAddress(_autoClientAddress, out ip, out port);
                ConnectClient(ip, port);
            }
            else if (_autoHost)
            {
                OpenHostLobby();
            }
            else if (_openJoin)
            {
                OpenJoinPanel();
            }
        }

        private bool TryAutoPractice()
        {
            string[] args = Environment.GetCommandLineArgs();
            bool auto = false;
            int ai = 12;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-practice" || args[i] == "-smoketest") auto = true;
                if (args[i] == "-ai" && i + 1 < args.Length)
                {
                    int parsed;
                    if (int.TryParse(args[i + 1], out parsed)) ai = parsed;
                }
            }
            if (!auto) return false;
            if (ai < 1) ai = 1;
            if (ai > 119) ai = 119;
            Session.StartPractice(ai);
            return true;
        }

        private void ParseMenuArgs()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-menushot" && i + 1 < args.Length) _menuShotPath = args[i + 1];
                if (args[i] == "-autohost")
                {
                    _autoHost = true;
                    int p;
                    if (i + 1 < args.Length && int.TryParse(args[i + 1], out p)) _autoHostPort = p;
                }
                if (args[i] == "-autostartplayers" && i + 1 < args.Length) int.TryParse(args[i + 1], out _autoStartPlayers);
                if (args[i] == "-autostartsec" && i + 1 < args.Length) float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _autoStartSec);
                if (args[i] == "-autoclient" && i + 1 < args.Length) _autoClientAddress = args[i + 1];
                if (args[i] == "-openjoin") _openJoin = true;
                if (args[i] == "-mult" && i + 1 < args.Length)
                {
                    float m;
                    if (float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out m))
                    {
                        _aiMultiplier = Math.Max(10f, Math.Min(20f, m));
                    }
                }
            }
            for (int i = 0; i < MultPresets.Length; i++)
                if (Math.Abs(MultPresets[i] - _aiMultiplier) < 0.01f) _selectedMult = i;
        }

        private static void SplitAddress(string addr, out string ip, out int port)
        {
            ip = addr ?? "127.0.0.1";
            port = NetServer.DefaultTcpPort;
            int colon = ip.LastIndexOf(':');
            if (colon > 0)
            {
                int p;
                if (int.TryParse(ip.Substring(colon + 1), out p)) port = p;
                ip = ip.Substring(0, colon);
            }
        }

        private void Update()
        {
            if (_server != null)
            {
                if (_server.LobbyVersion != _serverLobbyVersion)
                {
                    _serverLobbyVersion = _server.LobbyVersion;
                    RefreshHostLobby();
                }
                if (_autoHost && !_autoStarted)
                {
                    _stateTimer += Time.deltaTime;
                    int pc = _server.GetLobbyPlayers().Count;
                    bool enough = pc >= _autoStartPlayers && _stateTimer >= 1.2f;
                    bool timeout = _autoStartSec > 0f && _stateTimer >= _autoStartSec && pc >= 1;
                    if (enough || timeout)
                    {
                        _autoStarted = true;
                        StartMatchFromHostLobby();
                        return;
                    }
                }
            }

            if (_client != null)
            {
                _client.Pump(Time.time);
                if (_client.LobbyVersion != _clientLobbyVersion)
                {
                    _clientLobbyVersion = _client.LobbyVersion;
                    RefreshClientLobby();
                }
                if (_client.MatchStarted && _client.State != null)
                {
                    MatchClient c = _client;
                    _client = null; // ownership moves to Session
                    Session.StartOfficialClient(c);
                    return;
                }
                if (_client.Disconnected)
                {
                    if (_lobbyStatusText != null) _lobbyStatusText.text = "与房主断开连接";
                    if (_joinStatusText != null) _joinStatusText.text = "与房主断开连接";
                    LeaveClient();
                    return;
                }
            }

            // LAN join panel: keep scanning automatically every few seconds.
            if (_joinOverlay != null && _joinOverlay.activeSelf && _client == null && _server == null)
            {
                _scanTimer -= Time.deltaTime;
                if (_scanTimer <= 0f)
                {
                    _scanTimer = 2.5f;
                    SearchRooms(true);
                }
            }

            if (!string.IsNullOrEmpty(_menuShotPath))
            {
                _menuTime += Time.deltaTime;
                if (!_menuShotDone && _menuTime >= 0.8f)
                {
                    _menuShotDone = true;
                    _menuShotAt = _menuTime;
                    ScreenCapture.CaptureScreenshot(_menuShotPath);
                }
                else if (_menuShotDone && _menuTime >= _menuShotAt + 0.8f)
                {
                    Application.Quit(0);
                }
            }
        }

        // ------------------------------------------------------------------ UI construction

        private void BuildUi()
        {
            Session.LoadPrefs();
            var camGo = new GameObject("MenuCamera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.08f, 0.12f, 1f);
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            camGo.AddComponent<AudioListener>();

            UiKit.EnsureEventSystem();
            _canvas = UiKit.CreateCanvas("MenuCanvas");

            RectTransform main = UiKit.CreateRect(_canvas.transform, "MainGroup", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _mainGroup = main.gameObject;
            Transform root = main;

            // ---------- title ----------
            Text title = UiKit.CreateText(root, "Title", "老吴争霸赛", 86, Gold, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 326f), new Vector2(1000f, 104f));
            title.fontStyle = FontStyle.Bold;
            var sh = title.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.75f);
            sh.effectDistance = new Vector2(3f, -3f);

            UiKit.CreateText(root, "Subtitle", "The Great Lao Wu: Last Cat Standing", 28, new Color(0.76f, 0.81f, 0.89f), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 258f), new Vector2(1000f, 38f));
            UiKit.CreateText(root, "Tagline", "混进基米群的你，能成为最后一只站着的基米吗？", 22, Dim, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 220f), new Vector2(1000f, 32f));

            // ---------- nickname ----------
            UiKit.CreateText(root, "NameLabel", "昵称：", 22, SoftWhite, TextAnchor.MiddleRight,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-190f, 176f), new Vector2(100f, 44f));
            _nameField = UiKit.CreateInputField(root, "NameField", Session.EnsurePlayerName(), 23, new Color(0.16f, 0.19f, 0.26f, 1f), Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(30f, 176f), new Vector2(300f, 46f), 10);

            // ---------- practice card ----------
            Image card1 = UiKit.CreateImage(root, "PracticeCard", new Color(0.11f, 0.13f, 0.19f, 0.95f), null,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 36f), new Vector2(1020f, 240f));

            UiKit.CreateText(card1.transform, "PracticeTitle", "练习模式（单机 · 测试用）", 29, SoftWhite, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -12f), new Vector2(520f, 40f)).fontStyle = FontStyle.Bold;
            UiKit.CreateText(card1.transform, "PracticeDesc", "熟悉操作、测试守则、技能与道具；带调试面板，可自由设定 AI 基米数量与昼夜时段。", 19, Dim, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -50f), new Vector2(940f, 28f));

            UiKit.CreateText(card1.transform, "AiLabel", "AI 基米数量：", 22, SoftWhite, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -96f), new Vector2(180f, 46f));

            for (int i = 0; i < AiPresets.Length; i++)
            {
                int idx = i;
                Button b = UiKit.CreateButton(card1.transform, "AiPreset" + i, AiPresets[i].ToString(), 24, new Color(0.24f, 0.28f, 0.36f, 1f), Color.white,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(178f + i * 140f, -96f), new Vector2(126f, 46f), null);
                b.onClick.AddListener(() => SelectAi(idx));
                _aiButtons[i] = b;
            }

            UiKit.CreateButton(card1.transform, "StartPractice", "进入练习模式", 28, new Color(0.20f, 0.55f, 0.32f, 1f), Color.white,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(380f, 60f),
                () => { NameFromField(); Session.StartPractice(_selectedAi); }).GetComponentInChildren<Text>().fontStyle = FontStyle.Bold;

            // ---------- official card ----------
            Image card2 = UiKit.CreateImage(root, "OfficialCard", new Color(0.11f, 0.13f, 0.19f, 0.95f), null,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -232f), new Vector2(1020f, 230f));

            UiKit.CreateText(card2.transform, "OfficialTitle", "正式模式（局域网联机）", 29, SoftWhite, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -12f), new Vector2(620f, 40f)).fontStyle = FontStyle.Bold;
            UiKit.CreateText(card2.transform, "OfficialDesc", "1–8 名玩家同场竞技，AI 基米按人数 10–20 倍混入；最后一名存活玩家获胜，10 分钟强制平局。", 19, Dim, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -50f), new Vector2(960f, 28f));

            UiKit.CreateButton(card2.transform, "HostBtn", "创建房间", 26, new Color(0.22f, 0.48f, 0.36f, 1f), Color.white,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-160f, 28f), new Vector2(290f, 60f),
                OpenHostLobby);
            UiKit.CreateButton(card2.transform, "JoinBtn", "加入房间", 26, new Color(0.26f, 0.38f, 0.58f, 1f), Color.white,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(160f, 28f), new Vector2(290f, 60f),
                OpenJoinPanel);

            _statusText = UiKit.CreateText(root, "Status", "", 22, Gold, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -378f), new Vector2(1100f, 32f));

            // ---------- footer ----------
            UiKit.CreateText(root, "Hints",
                "Windows：WASD / 方向键 移动 · 空格 / J 攻击 · E / K 舔毛互动 · F1 调试面板（练习）· Esc 返回菜单\n" +
                "手机：左下摇杆 · 右下 攻击/重击/互动/哈/老吴/技能/跑 按钮　　局域网联机：同一 Wi-Fi 下创建/加入房间",
                19, Dim, TextAnchor.LowerLeft,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(24f, 16f), new Vector2(1250f, 64f));

            UiKit.CreateText(root, "Version", "v0.4 · 基米争霸", 18, new Color(0.5f, 0.55f, 0.62f, 1f), TextAnchor.LowerRight,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-20f, 18f), new Vector2(420f, 26f));

            BuildHostOverlay();
            BuildJoinOverlay();
            BuildLobbyOverlay();

            SelectAi(0);
            SelectMult(_selectedMult);
        }

        private Transform CreateOverlay(string name, out GameObject overlay, float cardW, float cardH)
        {
            Image bg = UiKit.CreateImage(_canvas.transform, name, new Color(0.03f, 0.04f, 0.07f, 0.88f), null,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            bg.raycastTarget = true;
            overlay = bg.gameObject;
            Image card = UiKit.CreateImage(overlay.transform, "Card", new Color(0.10f, 0.12f, 0.18f, 0.98f), null,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(cardW, cardH));
            overlay.SetActive(false);
            return card.transform;
        }

        private void BuildHostOverlay()
        {
            Transform card = CreateOverlay("HostOverlay", out _hostOverlay, 1020f, 620f);

            UiKit.CreateText(card, "Title", "房间已创建（局域网联机）", 36, Gold, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(940f, 48f)).fontStyle = FontStyle.Bold;

            _hostInfoText = UiKit.CreateText(card, "Info", "", 20, Dim, TextAnchor.UpperCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -78f), new Vector2(940f, 70f));

            _hostPlayersText = UiKit.CreateText(card, "Players", "", 23, SoftWhite, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(60f, -160f), new Vector2(900f, 200f));

            UiKit.CreateText(card, "MultLabel", "AI 猫倍率（按玩家数）：", 21, SoftWhite, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(60f, -372f), new Vector2(300f, 40f));
            for (int i = 0; i < MultPresets.Length; i++)
            {
                int idx = i;
                Button b = UiKit.CreateButton(card, "Mult" + i, MultPresets[i].ToString("0") + "×", 22, new Color(0.24f, 0.28f, 0.36f, 1f), Color.white,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(330f + i * 118f, -372f), new Vector2(104f, 40f), null);
                b.onClick.AddListener(() => SelectMult(idx));
                _multButtons[i] = b;
            }

            _hostStatusText = UiKit.CreateText(card, "Status", "", 20, Gold, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 112f), new Vector2(940f, 30f));

            UiKit.CreateButton(card, "StartBtn", "开始对局", 28, new Color(0.20f, 0.55f, 0.32f, 1f), Color.white,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-170f, 30f), new Vector2(300f, 64f),
                StartMatchFromHostLobby).GetComponentInChildren<Text>().fontStyle = FontStyle.Bold;
            UiKit.CreateButton(card, "LeaveBtn", "离开房间", 26, new Color(0.40f, 0.28f, 0.28f, 1f), Color.white,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(170f, 30f), new Vector2(300f, 64f),
                LeaveHostLobby);
        }

        private void BuildJoinOverlay()
        {
            Transform card = CreateOverlay("JoinOverlay", out _joinOverlay, 1020f, 620f);

            UiKit.CreateText(card, "Title", "加入房间（正式模式）", 36, Gold, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(940f, 48f)).fontStyle = FontStyle.Bold;
            UiKit.CreateText(card, "Info", "自动扫描同 Wi-Fi 的局域网房间（每 2.5 秒刷新），点列表即可加入；也保留上次输入可手动连接", 20, Dim, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -74f), new Vector2(940f, 30f));
            string defIp = "127.0.0.1";
            string defPort = "47777";
            if (!string.IsNullOrEmpty(Session.LastAddress))
            {
                int dp;
                SplitAddress(Session.LastAddress, out defIp, out dp);
                defPort = dp.ToString();
            }

            UiKit.CreateText(card, "IpLabel", "房主 IP：", 23, SoftWhite, TextAnchor.MiddleRight,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(60f, -122f), new Vector2(120f, 48f));
            _ipField = UiKit.CreateInputField(card, "IpField", defIp, 24, new Color(0.16f, 0.19f, 0.26f, 1f), Color.white,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(190f, -122f), new Vector2(290f, 48f), 32);

            UiKit.CreateText(card, "PortLabel", "端口：", 23, SoftWhite, TextAnchor.MiddleRight,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(490f, -122f), new Vector2(88f, 48f));
            _portField = UiKit.CreateInputField(card, "PortField", defPort, 24, new Color(0.16f, 0.19f, 0.26f, 1f), Color.white,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(588f, -122f), new Vector2(130f, 48f), 5);

            UiKit.CreateButton(card, "ConnectBtn", "连接", 24, new Color(0.20f, 0.55f, 0.32f, 1f), Color.white,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(60f, -190f), new Vector2(200f, 54f),
                ConnectFromFields);
            UiKit.CreateButton(card, "ScanBtn", "搜索局域网房间", 24, new Color(0.26f, 0.38f, 0.58f, 1f), Color.white,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(275f, -190f), new Vector2(260f, 54f),
                SearchRooms);
            UiKit.CreateButton(card, "BackBtn", "返回", 24, new Color(0.28f, 0.31f, 0.38f, 1f), Color.white,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(550f, -190f), new Vector2(160f, 54f),
                ShowMain);

            _joinStatusText = UiKit.CreateText(card, "Status", "", 21, Gold, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(60f, -258f), new Vector2(900f, 32f));

            UiKit.CreateText(card, "RoomsTitle", "局域网房间（点击直接加入）：", 21, SoftWhite, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(60f, -306f), new Vector2(600f, 30f));

            _roomsRoot = UiKit.CreateRect(card, "RoomsRoot", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(60f, -344f), new Vector2(900f, 230f));
            _lobbiesText = UiKit.CreateText(_roomsRoot, "LobbiesHint", "（正在自动扫描同 Wi-Fi 下的房间…）", 20, Dim, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(900f, 30f));
        }

        private void BuildLobbyOverlay()
        {
            Transform card = CreateOverlay("LobbyOverlay", out _lobbyOverlay, 1020f, 520f);

            UiKit.CreateText(card, "Title", "已加入房间", 36, Gold, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(940f, 48f)).fontStyle = FontStyle.Bold;
            _lobbyStatusText = UiKit.CreateText(card, "Status", "已加入房间，等待房主开始对局…", 22, Gold, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -82f), new Vector2(940f, 32f));
            _lobbyPlayersText = UiKit.CreateText(card, "Players", "", 23, SoftWhite, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(60f, -150f), new Vector2(900f, 220f));
            UiKit.CreateButton(card, "LeaveBtn", "离开房间", 26, new Color(0.40f, 0.28f, 0.28f, 1f), Color.white,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(300f, 64f),
                LeaveClient);
        }

        private void ShowOverlay(GameObject overlay)
        {
            _mainGroup.SetActive(false);
            _hostOverlay.SetActive(overlay == _hostOverlay);
            _joinOverlay.SetActive(overlay == _joinOverlay);
            _lobbyOverlay.SetActive(overlay == _lobbyOverlay);
        }

        private void ShowMain()
        {
            _hostOverlay.SetActive(false);
            _joinOverlay.SetActive(false);
            _lobbyOverlay.SetActive(false);
            _mainGroup.SetActive(true);
        }

        // ------------------------------------------------------------------ helpers

        private string NameFromField()
        {
            string n = _nameField != null ? (_nameField.text ?? "").Trim() : "";
            if (n.Length == 0) n = Session.EnsurePlayerName();
            if (n.Length > 10) n = n.Substring(0, 10);
            bool changed = n != Session.PlayerName;
            Session.PlayerName = n;
            if (changed) Session.SavePrefs(null);
            if (_nameField != null && _nameField.text != n) _nameField.text = n;
            return n;
        }

        private static string GetLocalAddresses()
        {
            try
            {
                var list = new List<string>();
                NetworkInterface[] nis = NetworkInterface.GetAllNetworkInterfaces();
                for (int i = 0; i < nis.Length; i++)
                {
                    NetworkInterface ni = nis[i];
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    UnicastIPAddressInformationCollection addrs = ni.GetIPProperties().UnicastAddresses;
                    for (int k = 0; k < addrs.Count; k++)
                    {
                        if (addrs[k].Address.AddressFamily == AddressFamily.InterNetwork)
                        {
                            list.Add(addrs[k].Address.ToString());
                        }
                    }
                }
                if (list.Count == 0) return "127.0.0.1";
                return string.Join(" / ", list.ToArray());
            }
            catch
            {
                return "127.0.0.1";
            }
        }

        // ------------------------------------------------------------------ host flow

        private void OpenHostLobby()
        {
            string name = NameFromField();
            int port = _autoHost ? _autoHostPort : NetServer.DefaultTcpPort;
            try
            {
                _server = new NetServer(name + " 的房间", name, port, -1, -1, true);
            }
            catch (Exception e)
            {
                if (_statusText != null) _statusText.text = e.Message;
                return;
            }
            _serverLobbyVersion = -1;
            _stateTimer = 0f;
            _autoStarted = false;
            if (_hostStatusText != null) _hostStatusText.text = "等待玩家加入，然后点击【开始对局】";
            ShowOverlay(_hostOverlay);
            RefreshHostLobby();
        }

        private void RefreshHostLobby()
        {
            if (_server == null) return;
            List<LobbyPlayer> players = _server.GetLobbyPlayers();
            var sb = new StringBuilder();
            for (int i = 0; i < players.Count; i++)
            {
                sb.AppendLine((i + 1) + ". " + players[i].Name + (players[i].Slot == 0 ? "（你 · 房主）" : ""));
            }
            if (players.Count < 2) sb.AppendLine("\n等待其他玩家加入…（对方在【加入房间】里搜索或输入本机 IP）");
            _hostPlayersText.text = sb.ToString();
            _hostInfoText.text = "房间：" + _server.RoomName + "    端口：TCP " + _server.TcpPort + " / UDP " + _server.UdpPort +
                                 "\n本机局域网地址：" + GetLocalAddresses() +
                                 "\n最多 8 人 · 当前 " + players.Count + "/8 · AI 猫 = 玩家数 × " + _aiMultiplier.ToString("0") + "（上限 120）";
        }

        private void SelectMult(int idx)
        {
            _selectedMult = Math.Max(0, Math.Min(idx, MultPresets.Length - 1));
            _aiMultiplier = MultPresets[_selectedMult];
            for (int i = 0; i < _multButtons.Length; i++)
            {
                if (_multButtons[i] == null) continue;
                Image img = _multButtons[i].GetComponent<Image>();
                Text label = _multButtons[i].GetComponentInChildren<Text>();
                bool sel = i == _selectedMult;
                img.color = sel ? new Color(0.95f, 0.68f, 0.25f, 1f) : new Color(0.24f, 0.28f, 0.36f, 1f);
                if (label != null) label.color = sel ? new Color(0.12f, 0.1f, 0.06f, 1f) : Color.white;
            }
            if (_server != null) RefreshHostLobby();
        }

        private void StartMatchFromHostLobby()
        {
            if (_server == null) return;
            List<LobbyPlayer> players = _server.GetLobbyPlayers();
            players.Sort((a, b) => a.Slot.CompareTo(b.Slot));
            int count = players.Count;
            string[] names = new string[count];
            for (int i = 0; i < count; i++) names[i] = players[i].Name;
            MatchConfig cfg = Session.CreateOfficialConfig(count, _aiMultiplier);
            try
            {
                var host = new MatchHost(_server, cfg, names);
                _server = null; // ownership transferred to MatchHost/Session
                Session.StartOfficialHost(host, cfg, names);
            }
            catch (Exception e)
            {
                if (_hostStatusText != null) _hostStatusText.text = "开局失败：" + e.Message;
            }
        }

        private void LeaveHostLobby()
        {
            if (_server != null)
            {
                try { _server.Dispose(); } catch { }
                _server = null;
            }
            ShowMain();
        }

        // ------------------------------------------------------------------ client flow

        private void OpenJoinPanel()
        {
            Session.LoadPrefs();
            if (_joinStatusText != null) _joinStatusText.text = "正在自动扫描局域网房间…";
            _scannedRooms.Clear();
            _roomSignature = "";
            RebuildRoomList();
            ShowOverlay(_joinOverlay);
            _scanTimer = 0.05f; // auto-scan immediately; Update keeps refreshing every 2.5s
        }

        private void SearchRooms()
        {
            SearchRooms(false);
        }

        private void SearchRooms(bool auto)
        {
            if (!auto && _joinStatusText != null) _joinStatusText.text = "正在搜索局域网房间…（约 0.7 秒）";
            _scannedRooms = LanDiscoveryClient.Scan(LanDiscoveryServer.DefaultPort, auto ? 420 : 700);
            var sb = new StringBuilder();
            for (int i = 0; i < _scannedRooms.Count; i++)
            {
                RoomInfo r = _scannedRooms[i];
                sb.Append(r.Address).Append(':').Append(r.TcpPort).Append('|').Append(r.Label).Append(';');
            }
            string sig = sb.ToString();
            if (sig != _roomSignature)
            {
                _roomSignature = sig;
                RebuildRoomList();
            }
            if (_joinStatusText != null)
            {
                _joinStatusText.text = _scannedRooms.Count > 0
                    ? "自动发现 " + _scannedRooms.Count + " 个局域网房间（每 2.5 秒自动刷新），点击下方列表即可加入"
                    : "正在自动扫描局域网房间…未发现时可手动输入房主 IP 后点【连接】";
            }
        }

        private void RebuildRoomList()
        {
            for (int i = 0; i < _roomButtons.Count; i++)
            {
                if (_roomButtons[i] != null) Destroy(_roomButtons[i].gameObject);
            }
            _roomButtons.Clear();

            if (_scannedRooms.Count == 0)
            {
                if (_lobbiesText != null)
                {
                    _lobbiesText.gameObject.SetActive(true);
                    _lobbiesText.text = "（正在自动扫描同 Wi-Fi 下的房间…每 2.5 秒自动刷新，发现后会显示在这里）";
                }
                return;
            }
            if (_lobbiesText != null) _lobbiesText.gameObject.SetActive(false);

            int n = Math.Min(4, _scannedRooms.Count);
            for (int i = 0; i < n; i++)
            {
                RoomInfo r = _scannedRooms[i];
                string ip = r.Address;
                int port = r.TcpPort;
                Button b = UiKit.CreateButton(_roomsRoot, "Room" + i, r.Label, 20, new Color(0.20f, 0.34f, 0.48f, 1f), Color.white,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -i * 54f), new Vector2(900f, 46f), null);
                b.onClick.AddListener(() => { if (_ipField != null) _ipField.text = ip; if (_portField != null) _portField.text = port.ToString(); ConnectClient(ip, port); });
                _roomButtons.Add(b);
            }
        }

        private void ConnectFromFields()
        {
            string ip = _ipField != null ? _ipField.text.Trim() : "";
            int port;
            if (_portField == null || !int.TryParse(_portField.text.Trim(), out port) || port <= 0) port = NetServer.DefaultTcpPort;
            ConnectClient(ip, port);
        }

        private void ConnectClient(string ip, int port)
        {
            if (string.IsNullOrEmpty(ip))
            {
                if (_joinStatusText != null) _joinStatusText.text = "请输入房主 IP";
                return;
            }
            if (_client != null)
            {
                try { _client.Dispose(); } catch { }
                _client = null;
            }
            if (_joinStatusText != null) _joinStatusText.text = "正在连接 " + ip + ":" + port + " …";
            var c = new MatchClient();
            if (!c.Connect(ip, port, NameFromField(), 2500))
            {
                if (_joinStatusText != null) _joinStatusText.text = c.LastError;
                c.Dispose();
                return;
            }
            _client = c;
            _clientLobbyVersion = -1;
            Session.SavePrefs(ip + ":" + port);
            if (_ipField != null) _ipField.text = ip;
            if (_portField != null) _portField.text = port.ToString();
            if (_lobbyStatusText != null) _lobbyStatusText.text = "已加入房间，等待房主开始对局…";
            if (_lobbyPlayersText != null) _lobbyPlayersText.text = "正在同步玩家列表…";
            ShowOverlay(_lobbyOverlay);
        }

        private void RefreshClientLobby()
        {
            if (_client == null) return;
            var sb = new StringBuilder();
            List<LobbyPlayer> players = _client.LobbyPlayers;
            for (int i = 0; i < players.Count; i++)
            {
                string tag = players[i].Slot == 0 ? "（房主）" : (players[i].Slot == _client.LocalSlot ? "（你）" : "");
                sb.AppendLine((i + 1) + ". " + players[i].Name + tag);
            }
            if (_lobbyPlayersText != null) _lobbyPlayersText.text = sb.ToString();
            if (_lobbyStatusText != null) _lobbyStatusText.text = "已加入房间，等待房主开始对局…（房主：" + _client.HostName + "）";
        }

        private void LeaveClient()
        {
            if (_client != null)
            {
                try { _client.Dispose(); } catch { }
                _client = null;
            }
            if (_lobbyOverlay != null && _lobbyOverlay.activeSelf) ShowMain();
        }

        // ------------------------------------------------------------------ practice selectors

        private void SelectAi(int idx)
        {
            _selectedAi = AiPresets[Math.Max(0, Math.Min(idx, AiPresets.Length - 1))];
            for (int i = 0; i < _aiButtons.Length; i++)
            {
                if (_aiButtons[i] == null) continue;
                Image img = _aiButtons[i].GetComponent<Image>();
                Text label = _aiButtons[i].GetComponentInChildren<Text>();
                bool sel = i == idx;
                img.color = sel ? new Color(0.95f, 0.68f, 0.25f, 1f) : new Color(0.24f, 0.28f, 0.36f, 1f);
                if (label != null) label.color = sel ? new Color(0.12f, 0.1f, 0.06f, 1f) : Color.white;
            }
        }
    }
}

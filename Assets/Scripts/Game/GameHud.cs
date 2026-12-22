using System;
using System.Collections.Generic;
using LaoWu.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LaoWu.Game
{
    /// <summary>
    /// In-match HUD: hearts (5 x 2 HP) + stamina bar, skill/buff lines, day-night vignette overlay,
    /// rule banner by category, minimap, speech bubbles, event feed, lock banner, countdown, result.
    /// </summary>
    public class GameHud : MonoBehaviour
    {
        private const int FeedMax = 5;
        private const int MapW = 220;
        private const int MapH = 130;
        private const int BubblePool = 18;

        private Text _timerText;
        private Text _phaseText;
        private Text _ruleName;
        private Text _ruleHint;
        private Image _ruleBar;

        private Text _nameText;
        private Text _markedText;
        private Text _buffText;
        private Text _skillText;
        private Text _killsText;
        private readonly Image[] _heartFills = new Image[5];
        private Image _staminaFill;
        private Text _lockBanner;
        private Text _countdownText;

        private Canvas _canvas;
        private Camera _cam;
        private RawImage _darkOverlay;
        private Material _darkMat;
        private float _visionRadiusWorld = 100f;
        private float _visionFactor = 1f;
        private float _bagVisionFactor = 1f;
        private bool _touchUi;
        private RawImage _dmgFlashImage;
        private float _dmgFlash;
        private Text _scoreText;
        private Text _legendText;
        private Text _countdownSub;
        private Text _catchText;
        private Text _dutyText;
        private GameObject _chewBarBg;
        private Image _chewFill;
        private Text _chewLabel;
        private Image _catchBar;
        private GameObject _catchBarBg;
        private Image _promptBg;
        private Image _promptRing;
        private Text _promptKey;
        private Text _promptAction;
        private PromptInfo _prompt;
        private readonly Text[] _boardLines = new Text[3];
        private readonly Image[] _mapLandmarkDots = new Image[8];
        private static readonly int CatUvId = Shader.PropertyToID("_CatUV");
        private static readonly int RadiusId = Shader.PropertyToID("_Radius");
        private static readonly int SoftId = Shader.PropertyToID("_Soft");
        private static readonly int AspectId = Shader.PropertyToID("_Aspect");
        private static readonly int InnerTintId = Shader.PropertyToID("_InnerTint");
        private static readonly int DarkColorId = Shader.PropertyToID("_Color");

        private sealed class Bubble
        {
            public Text T;
            public Vector3 WorldPos;
            public float Age;
            public float Life;
            public Color BaseColor;
        }
        private readonly List<Bubble> _bubbles = new List<Bubble>();

        private RawImage _mapImage;
        private RectTransform _mapArea;
        private Image _mapPlayer;
        private Image _mapTaboo;
        private Image _mapZone;
        private readonly List<Image> _carMarkers = new List<Image>();
        private readonly List<Image> _critterMarkers = new List<Image>();
        private readonly List<Image> _bellMarkers = new List<Image>();

        private readonly List<Text> _feedLines = new List<Text>();
        private struct FeedEntry { public string Text; public Color Color; }
        private readonly List<FeedEntry> _feed = new List<FeedEntry>();

        private GameObject _resultOverlay;
        private Text _resultText;
        private Text _statsText;
        private Button _retryBtn;
        private Button _menuBtn;

        private static readonly Color PanelBg = new Color(0.05f, 0.06f, 0.09f, 0.62f);
        private static readonly Color Gold = new Color(1f, 0.86f, 0.35f, 1f);
        private static readonly Color SoftWhite = new Color(0.93f, 0.94f, 0.96f, 1f);
        private static readonly Color Dim = new Color(0.68f, 0.72f, 0.78f, 1f);
        private static readonly Color CatTask = new Color(1f, 0.86f, 0.35f, 1f);
        private static readonly Color CatBizarre = new Color(0.84f, 0.58f, 1f, 1f);
        private static readonly Color CatHabit = new Color(0.58f, 0.95f, 0.74f, 1f);

        public void Build(Transform parent, bool isPractice, Action onToggleDebug, IMatchView mapSource)
        {
            // ---------- day/night vision circle (first child => drawn behind all HUD widgets) ----------
            RectTransform ovRt = UiKit.CreateRect(parent, "DarkOverlay", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _darkOverlay = ovRt.gameObject.AddComponent<RawImage>();
            Shader sd = Shader.Find("LaoWu/ScreenDark");
            if (sd != null)
            {
                _darkMat = new Material(sd);
                _darkMat.SetVector(CatUvId, new Vector4(0.5f, 0.5f, 0f, 0f));
                _darkMat.SetFloat(RadiusId, 0.42f);
                _darkMat.SetFloat(SoftId, 0.42f);
                _darkMat.SetFloat(AspectId, 16f / 9f);
                _darkMat.SetFloat(InnerTintId, 0f);
                _darkMat.SetColor(DarkColorId, new Color(0.01f, 0.02f, 0.06f, 0f));
                _darkOverlay.material = _darkMat;
            }
            _darkOverlay.texture = Texture2D.whiteTexture;
            _darkOverlay.color = Color.white;
            _darkOverlay.raycastTarget = false;
            _darkOverlay.enabled = false;

            // ---------- speech bubbles (above overlay, below HUD panels) ----------
            for (int i = 0; i < BubblePool; i++)
            {
                Text t = UiKit.CreateText(parent, "Bubble" + i, "", 26, Color.white, TextAnchor.MiddleCenter,
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520f, 40f));
                t.fontStyle = FontStyle.Bold;
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                var sh = t.gameObject.AddComponent<Shadow>();
                sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
                sh.effectDistance = new Vector2(2f, -2f);
                t.gameObject.SetActive(false);
                _bubbles.Add(new Bubble { T = t, Age = 10f, Life = 1f });
            }

            // ---------- red edge flash when the local cat is hurt ----------
            RectTransform dfRt = UiKit.CreateRect(parent, "DamageFlash", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _dmgFlashImage = dfRt.gameObject.AddComponent<RawImage>();
            _dmgFlashImage.texture = BuildEdgeVignetteTexture();
            _dmgFlashImage.color = new Color(1f, 0.16f, 0.12f, 0f);
            _dmgFlashImage.raycastTarget = false;

            // ---------- world-anchored interact prompt (floating white label + ring) ----------
            _promptRing = UiKit.CreateImage(parent, "PromptRing", new Color(1f, 1f, 1f, 0.8f), SpriteFactory.Ring,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(90f, 90f));
            _promptRing.raycastTarget = false;
            _promptRing.gameObject.SetActive(false);

            _promptBg = UiKit.CreateImage(parent, "PromptBg", new Color(0.98f, 0.97f, 0.93f, 0.96f), null,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(260f, 46f));
            _promptBg.raycastTarget = false;
            _promptBg.gameObject.SetActive(false);

            Image keyBadge = UiKit.CreateImage(_promptBg.transform, "KeyBadge", new Color(0.12f, 0.14f, 0.2f, 1f), null,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(7f, 0f), new Vector2(40f, 32f));
            _promptKey = UiKit.CreateText(keyBadge.transform, "KeyText", "E", 21, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _promptKey.fontStyle = FontStyle.Bold;
            _promptAction = UiKit.CreateText(_promptBg.transform, "Action", "", 21, new Color(0.08f, 0.09f, 0.13f, 1f), TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(55f, 0f), new Vector2(420f, 32f));
            _promptAction.fontStyle = FontStyle.Bold;
            _promptAction.horizontalOverflow = HorizontalWrapMode.Overflow;

            // ---------- incoming-bell catch banner + bar ----------
            _catchText = UiKit.CreateText(parent, "CatchText", "", 34, new Color(1f, 0.42f, 0.34f, 1f), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -118f), new Vector2(980f, 46f));
            _catchText.fontStyle = FontStyle.Bold;
            var catchShadow = _catchText.gameObject.AddComponent<Shadow>();
            catchShadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            catchShadow.effectDistance = new Vector2(2f, -2f);
            _catchText.gameObject.SetActive(false);
            Image catchBg = UiKit.CreateImage(parent, "CatchBg", new Color(0f, 0f, 0f, 0.62f), null,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -150f), new Vector2(380f, 14f));
            _catchBar = UiKit.CreateImage(catchBg.transform, "CatchBar", new Color(1f, 0.35f, 0.3f, 1f), null,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _catchBar.type = Image.Type.Filled;
            _catchBar.fillMethod = Image.FillMethod.Horizontal;
            _catchBar.fillOrigin = (int)Image.OriginHorizontal.Left;
            _catchBar.fillAmount = 1f;
            _catchBarBg = catchBg.gameObject;
            _catchBarBg.SetActive(false);

            // ---------- rule duty banner (dedicated G key / 舔毛 button, never blocks E interact) ----------
            _dutyText = UiKit.CreateText(parent, "DutyBanner", "", 26, new Color(1f, 0.92f, 0.52f, 1f), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -168f), new Vector2(820f, 40f));
            _dutyText.fontStyle = FontStyle.Bold;
            var dutyShadow = _dutyText.gameObject.AddComponent<Shadow>();
            dutyShadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            dutyShadow.effectDistance = new Vector2(2f, -2f);
            _dutyText.gameObject.SetActive(false);

            // ---------- top center: clock / phase / rule ----------
            Image topPanel = UiKit.CreateImage(parent, "TopPanel", PanelBg, null,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(680f, 152f));

            _timerText = UiKit.CreateText(topPanel.transform, "Timer", "10:00", 38, SoftWhite, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(300f, 42f));
            _timerText.fontStyle = FontStyle.Bold;

            _phaseText = UiKit.CreateText(topPanel.transform, "Phase", "", 18, Dim, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -46f), new Vector2(660f, 24f));

            _ruleName = UiKit.CreateText(topPanel.transform, "RuleName", "", 26, Gold, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -72f), new Vector2(660f, 34f));
            _ruleName.fontStyle = FontStyle.Bold;

            Image barBg = UiKit.CreateImage(topPanel.transform, "RuleBarBg", new Color(1f, 1f, 1f, 0.14f), null,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -106f), new Vector2(560f, 10f));
            _ruleBar = UiKit.CreateImage(barBg.transform, "RuleBar", new Color(1f, 0.55f, 0.2f, 1f), null,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _ruleBar.type = Image.Type.Filled;
            _ruleBar.fillMethod = Image.FillMethod.Horizontal;
            _ruleBar.fillOrigin = (int)Image.OriginHorizontal.Left;
            _ruleBar.fillAmount = 0f;

            _ruleHint = UiKit.CreateText(topPanel.transform, "RuleHint", "", 21, SoftWhite, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -119f), new Vector2(660f, 28f));

            // ---------- top left: hearts, stamina, buffs, skill ----------
            Image hpPanel = UiKit.CreateImage(parent, "HpPanel", PanelBg, null,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -12f), new Vector2(392f, 232f));

            _nameText = UiKit.CreateText(hpPanel.transform, "Name", "", 22, SoftWhite, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -4f), new Vector2(250f, 26f));
            _nameText.fontStyle = FontStyle.Bold;
            _killsText = UiKit.CreateText(hpPanel.transform, "Kills", "", 19, SoftWhite, TextAnchor.MiddleRight,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(270f, -5f), new Vector2(110f, 24f));

            for (int i = 0; i < 5; i++)
            {
                Image bg = UiKit.CreateImage(hpPanel.transform, "HeartBg" + i, new Color(0.16f, 0.07f, 0.09f, 0.8f), SpriteFactory.Heart,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f + i * 40f, -30f), new Vector2(38f, 34f));
                Image fill = UiKit.CreateImage(bg.transform, "HeartFill", new Color(0.95f, 0.26f, 0.3f, 1f), SpriteFactory.Heart,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Horizontal;
                fill.fillOrigin = (int)Image.OriginHorizontal.Left;
                fill.fillAmount = 1f;
                _heartFills[i] = fill;
            }

            Image stBg = UiKit.CreateImage(hpPanel.transform, "StaminaBg", new Color(0f, 0f, 0f, 0.55f), null,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -68f), new Vector2(210f, 11f));
            _staminaFill = UiKit.CreateImage(stBg.transform, "StaminaFill", new Color(0.98f, 0.72f, 0.26f, 1f), null,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _staminaFill.type = Image.Type.Filled;
            _staminaFill.fillMethod = Image.FillMethod.Horizontal;
            _staminaFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            _staminaFill.fillAmount = 1f;

            _buffText = UiKit.CreateText(hpPanel.transform, "Buffs", "", 18, Gold, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -84f), new Vector2(370f, 22f));
            _skillText = UiKit.CreateText(hpPanel.transform, "Skill", "", 18, new Color(0.72f, 0.86f, 1f, 1f), TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -106f), new Vector2(370f, 22f));
            _markedText = UiKit.CreateText(hpPanel.transform, "Marked", "", 17, new Color(1f, 0.4f, 0.35f, 1f), TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -130f), new Vector2(372f, 26f));
            _scoreText = UiKit.CreateText(hpPanel.transform, "Score", "", 18, new Color(1f, 0.86f, 0.46f, 1f), TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -160f), new Vector2(372f, 28f));
            _scoreText.fontStyle = FontStyle.Bold;

            // chew-gum progress bar (visible only while chewing; local player feedback)
            Image chewBg = UiKit.CreateImage(hpPanel.transform, "ChewRow", new Color(0f, 0f, 0f, 0.32f), null,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(10f, -188f), new Vector2(372f, 38f));
            _chewBarBg = chewBg.gameObject;
            _chewLabel = UiKit.CreateText(chewBg.transform, "ChewLabel", "", 15, new Color(0.78f, 0.96f, 0.9f, 1f), TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(4f, -1f), new Vector2(364f, 20f));
            Image chewTrack = UiKit.CreateImage(chewBg.transform, "ChewTrack", new Color(0f, 0f, 0f, 0.55f), null,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(4f, -23f), new Vector2(200f, 10f));
            _chewFill = UiKit.CreateImage(chewTrack.transform, "ChewFill", new Color(0.5f, 0.95f, 0.78f, 1f), null,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _chewFill.type = Image.Type.Filled;
            _chewFill.fillMethod = Image.FillMethod.Horizontal;
            _chewFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            _chewFill.fillAmount = 0f;
            _chewBarBg.SetActive(false);

            // ---------- center banner: reflex / lock / hidden ----------
            _lockBanner = UiKit.CreateText(parent, "LockBanner", "", 36, new Color(1f, 0.88f, 0.35f, 1f), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -160f), new Vector2(1200f, 64f));
            _lockBanner.fontStyle = FontStyle.Bold;
            var shadow = _lockBanner.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
            shadow.effectDistance = new Vector2(2f, -2f);

            // ---------- countdown ----------
            _countdownText = UiKit.CreateText(parent, "Countdown", "", 130, new Color(1f, 0.9f, 0.45f, 1f), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(900f, 180f));
            _countdownText.fontStyle = FontStyle.Bold;
            var cdShadow = _countdownText.gameObject.AddComponent<Shadow>();
            cdShadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            cdShadow.effectDistance = new Vector2(4f, -4f);
            _countdownText.gameObject.SetActive(false);

            _countdownSub = UiKit.CreateText(parent, "CountdownSub", "探索 · 伪装 · 守则 · 互动 都能加分 —— 成为最后的基米！", 24, new Color(0.98f, 0.9f, 0.64f, 1f), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -34f), new Vector2(1000f, 34f));
            var subShadow = _countdownSub.gameObject.AddComponent<Shadow>();
            subShadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
            subShadow.effectDistance = new Vector2(2f, -2f);
            _countdownSub.gameObject.SetActive(false);

            // ---------- bottom control legend ----------
            _legendText = UiKit.CreateText(parent, "Legend", "", 18, new Color(0.86f, 0.88f, 0.92f, 0.82f), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(1240f, 26f));
            var legShadow = _legendText.gameObject.AddComponent<Shadow>();
            legShadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            legShadow.effectDistance = new Vector2(1f, -1f);
            _legendText.text = "WASD 移动 · Shift 奔跑 · 空格 攻击 · L 重击 · E 互动 · G 轻按舔毛/打盹 · 长按 G 嚼口香糖回血 · Q 哈 · R 老吴 · T 技能  |  叼着道具：攻击键使用 / 互动键放下";

            // ---------- minimap (top right) ----------
            Image mapBg = UiKit.CreateImage(parent, "MapBg", new Color(0.05f, 0.07f, 0.1f, 0.92f), null,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-16f, -64f), new Vector2(MapW + 8f, MapH + 8f));
            _mapArea = UiKit.CreateRect(mapBg.transform, "MapArea", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(4f, 4f), new Vector2(MapW, MapH));
            _mapImage = _mapArea.gameObject.AddComponent<RawImage>();
            _mapImage.texture = BuildMapTexture(mapSource);
            _mapImage.color = Color.white;
            _mapImage.raycastTarget = false;

            _mapZone = UiKit.CreateImage(_mapArea, "MapZone", new Color(1f, 0.2f, 0.15f, 0.85f), SpriteFactory.Ring,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10f, 10f));
            _mapZone.gameObject.SetActive(false);

            if (mapSource != null)
            {
                for (int i = 0; i < mapSource.Vehicles.Count; i++)
                {
                    Image m = UiKit.CreateImage(_mapArea, "CarDot" + i, new Color(0.2f, 0.2f, 0.22f, 1f), SpriteFactory.Square,
                        new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6f, 6f));
                    _carMarkers.Add(m);
                }
                for (int i = 0; i < mapSource.Props.Count; i++)
                {
                    if (mapSource.Props[i].Type != PropType.Bell) continue;
                    Image m = UiKit.CreateImage(_mapArea, "BellDot" + i, new Color(1f, 0.82f, 0.25f, 1f), SpriteFactory.Square,
                        new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6f, 6f));
                    _bellMarkers.Add(m);
                }
            }
            for (int i = 0; i < 3; i++)
            {
                Image m = UiKit.CreateImage(_mapArea, "CritterDot" + i, new Color(1f, 0.9f, 0.4f, 0.95f), SpriteFactory.Square,
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4f, 4f));
                m.gameObject.SetActive(false);
                _critterMarkers.Add(m);
            }
            _mapTaboo = UiKit.CreateImage(_mapArea, "MapTaboo", new Color(0.78f, 0.45f, 1f, 1f), SpriteFactory.Circle,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(11f, 11f));
            _mapTaboo.gameObject.SetActive(false);
            _mapPlayer = UiKit.CreateImage(_mapArea, "MapPlayer", Color.white, SpriteFactory.Circle,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(9f, 9f));
            for (int i = 0; i < _mapLandmarkDots.Length; i++)
            {
                Image dot = UiKit.CreateImage(_mapArea, "LandmarkDot" + i, new Color(1f, 0.95f, 0.62f, 0.95f), SpriteFactory.Square,
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(7f, 7f));
                dot.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                _mapLandmarkDots[i] = dot;
            }

            // ---------- live scoreboard (top 3 under the minimap) ----------
            Image boardBg = UiKit.CreateImage(parent, "BoardBg", PanelBg, null,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-16f, -208f), new Vector2(MapW + 8f, 94f));
            for (int i = 0; i < 3; i++)
            {
                _boardLines[i] = UiKit.CreateText(boardBg.transform, "BoardLine" + i, "", 17, SoftWhite, TextAnchor.MiddleLeft,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(10f, -6f - i * 27f), new Vector2(MapW - 12f, 25f));
            }

            // ---------- event feed ----------
            RectTransform feedRoot = UiKit.CreateRect(parent, "Feed", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(18f, 356f), new Vector2(860f, 150f));
            for (int i = 0; i < FeedMax; i++)
            {
                Text line = UiKit.CreateText(feedRoot, "Line" + i, "", 21, SoftWhite, TextAnchor.MiddleLeft,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -i * 28f), new Vector2(860f, 27f));
                _feedLines.Add(line);
            }

            // ---------- result overlay ----------
            Image overlayImg = UiKit.CreateImage(parent, "ResultOverlay", new Color(0f, 0f, 0f, 0.72f), null,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            overlayImg.raycastTarget = true;
            _resultOverlay = overlayImg.gameObject;

            Image card = UiKit.CreateImage(_resultOverlay.transform, "ResultCard", new Color(0.09f, 0.11f, 0.16f, 0.97f), null,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(880f, 500f));
            UiKit.CreateText(card.transform, "ResultTitle", "对局结束", 30, Dim, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 180f), new Vector2(760f, 40f));
            _resultText = UiKit.CreateText(card.transform, "ResultText", "", 42, SoftWhite, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 72f), new Vector2(800f, 150f));
            _resultText.fontStyle = FontStyle.Bold;
            _resultText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _statsText = UiKit.CreateText(card.transform, "StatsText", "", 22, Dim, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -52f), new Vector2(820f, 72f));

            _retryBtn = UiKit.CreateButton(card.transform, "RetryBtn", "再来一局", 28, new Color(0.22f, 0.55f, 0.30f, 1f), Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-170f, -150f), new Vector2(280f, 72f), null);
            _menuBtn = UiKit.CreateButton(card.transform, "MenuBtn", "返回主菜单", 28, new Color(0.26f, 0.33f, 0.45f, 1f), Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(170f, -150f), new Vector2(280f, 72f), null);

            _resultOverlay.SetActive(false);

            if (isPractice)
            {
                UiKit.CreateButton(parent, "DebugToggle", "调试面板 (F1)", 20, new Color(0.25f, 0.27f, 0.34f, 0.92f), Color.white,
                    new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-16f, -12f), new Vector2(200f, 44f), onToggleDebug);
            }
            _canvas = parent.GetComponentInParent<Canvas>();
        }

        public void SetCamera(Camera cam)
        {
            _cam = cam;
        }

        /// <summary>
        /// Continuous day/night lighting: the camera display range is simply a lit circle around the cat that
        /// smoothly shrinks as the day progresses (GameRoot interpolates colour, alpha and radius between keyframes).
        /// </summary>
        public void SetLighting(TimeOfDay tod, Color darkRgb, float darkAlpha, float radiusWorld, float soft, float innerTint)
        {
            _visionRadiusWorld = radiusWorld;
            _visionFactor = 1f;
            if (_darkMat == null) return;
            _darkMat.SetColor(DarkColorId, new Color(darkRgb.r, darkRgb.g, darkRgb.b, darkAlpha));
            float ortho = _cam != null ? _cam.orthographicSize : 8.6f;
            _darkMat.SetFloat(RadiusId, Mathf.Clamp(radiusWorld * _bagVisionFactor / (2f * ortho), 0.05f, 4f));
            _darkMat.SetFloat(SoftId, soft);
            _darkMat.SetFloat(InnerTintId, innerTint);
            if (_darkOverlay != null) _darkOverlay.enabled = darkAlpha > 0.001f;
        }

        /// <summary>Exact keyframe environment for a given time of day (debug / fallback).</summary>
        public void SetTimeOfDay(TimeOfDay tod)
        {
            switch (tod)
            {
                case TimeOfDay.Dusk: SetLighting(tod, new Color(0.16f, 0.07f, 0.2f), 0.58f, 8.4f, 0.5f, 0f); break;
                case TimeOfDay.Night: SetLighting(tod, new Color(0.01f, 0.02f, 0.06f), 0.86f, 6.4f, 0.42f, 0f); break;
                case TimeOfDay.Midnight: SetLighting(tod, new Color(0.0f, 0.05f, 0.08f), 0.9f, 5.4f, 0.42f, 0.07f); break;
                case TimeOfDay.Dawn: SetLighting(tod, new Color(0.3f, 0.16f, 0.08f), 0.18f, 12f, 0.46f, 0.02f); break;
                default: SetLighting(tod, new Color(0f, 0f, 0f), 0f, 14f, 0.4f, 0f); break;
            }
        }

        /// <summary>Moves the lit vision circle so it always stays centred on the player's cat.</summary>
        public void SetVisionTarget(Vector3 worldPos)
        {
            if (_darkMat == null || _cam == null) return;
            Vector3 vp = _cam.WorldToViewportPoint(worldPos);
            _darkMat.SetVector(CatUvId, new Vector4(vp.x, vp.y, 0f, 0f));
            _darkMat.SetFloat(AspectId, _cam.aspect);
        }

        public void SetVisionRadiusFactor(float factor)
        {
            if (Mathf.Abs(factor - _bagVisionFactor) < 0.01f) return;
            _bagVisionFactor = factor;
        }

        public void FlashDamage(float strength)
        {
            _dmgFlash = Mathf.Max(_dmgFlash, Mathf.Clamp01(strength));
        }

        public void SetTouchUi(bool touch)
        {
            _touchUi = touch;
            if (_legendText != null)
            {
                _legendText.text = touch
                    ? "左下摇杆移动 · 右下按钮：攻击 / 重击 / 互动 / 舔毛（长按嚼口香糖回血） / 哈 / 老吴 / 技能 / 跑  |  叼着道具：【攻击】使用 / 【互动】放下"
                    : "WASD 移动 · Shift 奔跑 · 空格 攻击 · L 重击 · E 互动 · G 轻按舔毛/打盹 · 长按 G 嚼口香糖回血 · Q 哈 · R 老吴 · T 技能  |  叼着道具：攻击键使用 / 互动键放下";
            }
        }

        public void SetPrompt(PromptInfo prompt, Cat human)
        {
            _prompt = prompt;
        }

        private static Texture2D BuildEdgeVignetteTexture()
        {
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f;
                    float dy = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01((d - 0.62f) / 0.55f);
                    a = a * a * (3f - 2f * a);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        public void PushBubble(string text, Vector3 worldPos, Color color)
        {
            if (string.IsNullOrEmpty(text) || _bubbles.Count == 0) return;
            Bubble best = null;
            for (int i = 0; i < _bubbles.Count; i++)
            {
                Bubble b = _bubbles[i];
                if (b.Age >= b.Life) { best = b; break; }
                if (best == null || b.Life - b.Age < best.Life - best.Age) best = b;
            }
            if (best == null) return;
            best.WorldPos = worldPos;
            best.Age = 0f;
            best.Life = 1.35f;
            best.BaseColor = color;
            best.T.text = text;
            best.T.fontSize = text.Length <= 2 ? 34 : 27;
            best.T.gameObject.SetActive(true);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            float scale = _canvas != null && _canvas.scaleFactor > 0.001f ? _canvas.scaleFactor : 1f;

            // damage flash decay
            if (_dmgFlash > 0f)
            {
                _dmgFlash = Mathf.Max(0f, _dmgFlash - dt * 2.6f);
                if (_dmgFlashImage != null) _dmgFlashImage.color = new Color(1f, 0.16f, 0.12f, _dmgFlash * 0.62f);
            }

            // world-anchored interact prompt + highlight ring
            bool showPrompt = _cam != null && _prompt.Kind != PromptKind.None;
            if (showPrompt)
            {
                Vector3 sp = _cam.WorldToScreenPoint(new Vector3(_prompt.WorldPos.X, _prompt.Height, _prompt.WorldPos.Y));
                if (sp.z <= -1f)
                {
                    showPrompt = false;
                }
                else
                {
                    bool carryPrompt = _prompt.Kind == PromptKind.CarryProp;
                    string key = carryPrompt ? (_touchUi ? "攻击" : "空格") : (_touchUi ? "互动" : "E");
                    string text = _prompt.Action;
                    if (!string.IsNullOrEmpty(_prompt.Detail)) text = text + " · " + _prompt.Detail;
                    _promptKey.text = key;
                    _promptKey.fontSize = _touchUi ? 16 : (carryPrompt ? 17 : 21);
                    _promptAction.text = text;
                    float keyW = _touchUi ? 52f : (carryPrompt ? 46f : 40f);
                    float textW = 0f;
                    for (int i = 0; i < text.Length; i++) textW += text[i] > 0x2E7F ? 21.5f : 11.5f;
                    float bgW = keyW + 22f + textW + 14f;
                    _promptBg.rectTransform.sizeDelta = new Vector2(bgW, 46f);
                    // Keep the floating label fully on screen even when the prop sits at the map edge.
                    float canvasW = _canvas != null ? _canvas.GetComponent<RectTransform>().rect.width : 1280f;
                    float canvasH = _canvas != null ? _canvas.GetComponent<RectTransform>().rect.height : 720f;
                    float lx = Mathf.Clamp(sp.x / scale, bgW * 0.5f + 10f, Mathf.Max(bgW * 0.5f + 10f, canvasW - bgW * 0.5f - 10f));
                    float ly = Mathf.Clamp(sp.y / scale + 18f, 40f, Mathf.Max(40f, canvasH - 40f));
                    _promptBg.rectTransform.anchoredPosition = new Vector2(lx, ly);
                    _promptBg.gameObject.SetActive(true);
                    Vector3 gs = _cam.WorldToScreenPoint(new Vector3(_prompt.GroundPos.X, 0.06f, _prompt.GroundPos.Y));
                    if (gs.z > -1f && _prompt.Radius > 0.05f)
                    {
                        _promptRing.gameObject.SetActive(true);
                        _promptRing.rectTransform.anchoredPosition = new Vector2(gs.x / scale, gs.y / scale);
                        float pxPerWorld = Screen.height / Mathf.Max(0.1f, 2f * _cam.orthographicSize * (_cam.aspect > 0f ? 1f : 1f));
                        float size = Mathf.Clamp(_prompt.Radius * 2f * pxPerWorld * 1.35f + 26f, 44f, 240f);
                        _promptRing.rectTransform.sizeDelta = new Vector2(size, size);
                        float pulse = 0.72f + 0.28f * Mathf.Sin(Time.time * 7f);
                        _promptRing.color = new Color(1f, 1f, 1f, 0.55f + 0.35f * pulse);
                        _promptRing.rectTransform.localRotation = Quaternion.identity;
                    }
                    else
                    {
                        _promptRing.gameObject.SetActive(false);
                    }
                }
            }
            if (!showPrompt)
            {
                if (_promptBg != null && _promptBg.gameObject.activeSelf) _promptBg.gameObject.SetActive(false);
                if (_promptRing != null && _promptRing.gameObject.activeSelf) _promptRing.gameObject.SetActive(false);
            }
            if (_bubbles.Count == 0) return;
            for (int i = 0; i < _bubbles.Count; i++)
            {
                Bubble b = _bubbles[i];
                if (b.Age >= b.Life) continue;
                b.Age += dt;
                if (b.Age >= b.Life)
                {
                    b.T.gameObject.SetActive(false);
                    continue;
                }
                if (_cam == null)
                {
                    b.T.gameObject.SetActive(false);
                    continue;
                }
                Vector3 wp = b.WorldPos + new Vector3(0f, 0.95f + b.Age * 0.55f, 0f);
                Vector3 sp = _cam.WorldToScreenPoint(wp);
                if (sp.z < -1f)
                {
                    b.T.gameObject.SetActive(false);
                    continue;
                }
                b.T.rectTransform.anchoredPosition = new Vector2(sp.x / scale, sp.y / scale);
                float a = Mathf.Clamp01((b.Life - b.Age) / 0.35f);
                b.T.color = new Color(b.BaseColor.r, b.BaseColor.g, b.BaseColor.b, a * b.BaseColor.a);
            }
        }

        private static Texture2D BuildMapTexture(IMatchView view)
        {
            var tex = new Texture2D(MapW, MapH, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[MapW * MapH];
            Color32 grass = new Color32(74, 112, 62, 255);
            Color32 park = new Color32(56, 102, 56, 255);
            Color32 sidewalk = new Color32(140, 136, 126, 255);
            Color32 road = new Color32(62, 65, 74, 255);
            Color32 plaza = new Color32(156, 148, 134, 255);
            Color32 market = new Color32(126, 104, 90, 255);
            Color32 quay = new Color32(118, 114, 106, 255);
            Color32 dock = new Color32(132, 100, 66, 255);
            Color32 rock = new Color32(118, 116, 128, 255);
            Color32 snow = new Color32(214, 222, 232, 255);
            Color32 towerB = new Color32(150, 118, 190, 255);
            Color32 harborB = new Color32(132, 146, 162, 255);
            Color32 gazeboB = new Color32(110, 160, 140, 255);
            Color32 innB = new Color32(188, 124, 108, 255);
            Color32 houseB = new Color32(170, 146, 122, 255);

            for (int y = 0; y < MapH; y++)
            {
                float wy = ((y + 0.5f) / MapH) * (Arena.HalfH * 2f) - Arena.HalfH;
                for (int x = 0; x < MapW; x++)
                {
                    float wx = ((x + 0.5f) / MapW) * (Arena.HalfW * 2f) - Arena.HalfW;
                    Color32 c = grass;
                    if (wy < -24.4f) c = dock;
                    else if (wy < -18.4f) c = quay;
                    else if (wx > 31.8f && wx < 43.4f && Mathf.Abs(wy) < 9.1f) c = market;
                    else if (wx < -28.5f && wy > -12.5f && wy < 13f) c = park;
                    else if (wx > -43.5f && wx < -9f && wy > 16f) c = rock;
                    if (Mathf.Abs(wy) < 6.3f && Mathf.Abs(wx) < 29.5f) c = plaza;
                    if (Mathf.Abs(wx) < 2.3f && Mathf.Abs(wy) < 11.6f) c = plaza;
                    float dl = Arena.DistanceToLoop(new Vec2(wx, wy));
                    if (dl <= 2.45f) c = sidewalk;
                    if (dl <= 1.5f) c = road;
                    for (int b = 0; b < Arena.Mountains.Length; b++)
                    {
                        RectA r = Arena.Mountains[b];
                        if (wx >= r.Left && wx <= r.Right && wy >= r.Bottom && wy <= r.Top)
                        {
                            float ix = Mathf.Abs(wx - r.X) / (r.W * 0.5f);
                            float iy = Mathf.Abs(wy - r.Y) / (r.H * 0.5f);
                            c = (ix < 0.45f && iy < 0.45f && wy > r.Y) ? snow : rock;
                            break;
                        }
                    }
                    for (int b = 0; b < Arena.Buildings.Length; b++)
                    {
                        RectA r = Arena.Buildings[b];
                        if (wx >= r.Left && wx <= r.Right && wy >= r.Bottom && wy <= r.Top)
                        {
                            c = b < 6 ? towerB : (b < 14 ? harborB : (b == 14 ? gazeboB : (b < 17 ? innB : houseB)));
                            break;
                        }
                    }
                    px[y * MapW + x] = c;
                }
            }

            if (view != null)
            {
                List<Prop> props = view.Props;
                for (int i = 0; i < props.Count; i++)
                {
                    Prop p = props[i];
                    Color32 col;
                    switch (p.Type)
                    {
                        case PropType.CardboardBox: col = new Color32(186, 144, 86, 255); break;
                        case PropType.TrashCan: col = new Color32(62, 96, 84, 255); break;
                        case PropType.FishStall: col = new Color32(206, 72, 60, 255); break;
                        case PropType.ScratchPost: col = new Color32(224, 200, 150, 255); break;
                        case PropType.Pond: col = new Color32(64, 136, 196, 255); break;
                        case PropType.Tree: col = new Color32(40, 86, 40, 255); break;
                        case PropType.Bell: col = new Color32(250, 206, 62, 255); break;
                        case PropType.FishSnack: col = new Color32(226, 150, 96, 255); break;
                        case PropType.Catnip: col = new Color32(112, 190, 86, 255); break;
                        case PropType.FoodBowl: col = new Color32(204, 126, 84, 255); break;
                        case PropType.VendingMachine: col = new Color32(84, 124, 214, 255); break;
                        case PropType.PaperBag: col = new Color32(214, 180, 122, 255); break;
                        case PropType.LampPost: col = new Color32(250, 232, 140, 255); break;
                        case PropType.Puddle: col = new Color32(96, 150, 196, 255); break;
                        case PropType.Rocket: col = new Color32(236, 96, 72, 255); break;
                        case PropType.Frisbee: col = new Color32(255, 146, 64, 255); break;
                        case PropType.WaterGun: col = new Color32(96, 186, 236, 255); break;
                        case PropType.Balloon: col = new Color32(255, 112, 156, 255); break;
                        case PropType.MysteryButton: col = new Color32(255, 206, 64, 255); break;
                        case PropType.Firecracker: col = new Color32(232, 60, 48, 255); break;
                        case PropType.ShockBox: col = new Color32(250, 226, 72, 255); break;
                        case PropType.Portal: col = new Color32(170, 110, 255, 255); break;
                        case PropType.Trampoline: col = new Color32(70, 190, 235, 255); break;
                        case PropType.Cannon: col = new Color32(120, 96, 76, 255); break;
                        case PropType.BlackHole: col = new Color32(70, 36, 104, 255); break;
                        case PropType.RainCloud: col = new Color32(150, 180, 220, 255); break;
                        case PropType.GiantFan: col = new Color32(160, 170, 190, 255); break;
                        case PropType.CatnipBomb: col = new Color32(80, 200, 110, 255); break;
                        case PropType.YarnBall: col = new Color32(240, 100, 150, 255); break;
                        case PropType.Ufo: col = new Color32(120, 240, 220, 255); break;
                        case PropType.InvisibilityCloak: col = new Color32(170, 220, 255, 255); break;
                        case PropType.BananaPeel: col = new Color32(250, 220, 60, 255); break;
                        case PropType.ClothStrip: col = new Color32(240, 230, 220, 255); break;
                        case PropType.BouncyGlue: col = new Color32(70, 220, 160, 255); break;
                        case PropType.LongKnife: col = new Color32(200, 210, 225, 255); break;
                        case PropType.Radar: col = new Color32(80, 240, 150, 255); break;
                        case PropType.Skateboard: col = new Color32(255, 130, 60, 255); break;
                        case PropType.GlassBottle: col = new Color32(130, 230, 170, 255); break;
                        default: col = new Color32(122, 92, 62, 255); break;
                    }
                    float cx = (p.Pos.X + Arena.HalfW) / (Arena.HalfW * 2f) * MapW;
                    float cy = (p.Pos.Y + Arena.HalfH) / (Arena.HalfH * 2f) * MapH;
                    float rad = Mathf.Max(1.2f, p.Radius * MapW / (Arena.HalfW * 2f));
                    int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - rad));
                    int x1 = Mathf.Min(MapW - 1, Mathf.CeilToInt(cx + rad));
                    int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - rad));
                    int y1 = Mathf.Min(MapH - 1, Mathf.CeilToInt(cy + rad));
                    for (int yy = y0; yy <= y1; yy++)
                    {
                        for (int xx = x0; xx <= x1; xx++)
                        {
                            float dx = xx + 0.5f - cx;
                            float dy = yy + 0.5f - cy;
                            if (dx * dx + dy * dy <= rad * rad) px[yy * MapW + xx] = col;
                        }
                    }
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        private Vector2 WorldToMap(Vec2 p)
        {
            float u = (p.X + Arena.HalfW) / (Arena.HalfW * 2f) * MapW;
            float v = (p.Y + Arena.HalfH) / (Arena.HalfH * 2f) * MapH;
            return new Vector2(Mathf.Clamp(u, 0f, MapW), Mathf.Clamp(v, 0f, MapH));
        }

        public void UpdateHud(IMatchView sim, Cat human, float speedFactor, TimeOfDay tod)
        {
            float remain = sim.TimeRemaining;
            int sec = (int)Math.Ceiling(remain);
            _timerText.text = (sec / 60).ToString("00") + ":" + (sec % 60).ToString("00");

            string todName;
            switch (tod)
            {
                case TimeOfDay.Day: todName = "白天"; break;
                case TimeOfDay.Dusk: todName = "黄昏"; break;
                case TimeOfDay.Night: todName = "夜晚"; break;
                case TimeOfDay.Midnight: todName = "深夜（最黑）"; break;
                default: todName = "黎明"; break;
            }
            string phaseName;
            switch (sim.Phase)
            {
                case GamePhase.Early: phaseName = "前期 · 车少而慢（行驶中的车撞到 -2 血并炸毛，停着的车安全）"; break;
                case GamePhase.Mid: phaseName = "中期 · 车辆提速，别往行驶的车底钻！"; break;
                default: phaseName = "后期 · 车辆疾驰，被撞 -2 血并吓到炸毛！"; break;
            }
            _phaseText.text = todName + " · " + phaseName;

            if (sim.ActiveRule != RuleType.None)
            {
                Color catCol = sim.ActiveRuleCategory == RuleCategory.Task ? CatTask : (sim.ActiveRuleCategory == RuleCategory.Bizarre ? CatBizarre : CatHabit);
                _ruleName.color = catCol;
                _ruleBar.color = catCol;
                _ruleName.text = "守则·" + Simulation.RuleCategoryName(sim.ActiveRuleCategory) + "：「" + Simulation.RuleShortName(sim.ActiveRule) + "」 " + sim.RuleTimeLeft.ToString("0.0") + "s";
                _ruleBar.fillAmount = sim.RuleDuration > 0f ? Mathf.Clamp01(sim.RuleTimeLeft / sim.RuleDuration) : 0f;
                string groomKey = _touchUi ? "【舔毛】按钮" : "【G】键";
                string interactKey = _touchUi ? "【互动】按钮" : "【E】键";
                _ruleHint.color = new Color(0.86f, 0.88f, 0.92f, 1f);
                switch (sim.ActiveRule)
                {
                    case RuleType.Grooming: _ruleHint.text = "按" + groomKey + "原地舔毛（" + sim.Config.GroomReactionWindow.ToString("0.#") + " 秒内）"; break;
                    case RuleType.Nap: _ruleHint.text = "按" + groomKey + "原地趴下打盹（" + sim.Config.GroomReactionWindow.ToString("0.#") + " 秒内）"; break;
                    case RuleType.QuietTime: _ruleHint.text = "慢走！轻推方向键、别奔跑重击（不强制，不遵守会被围住示威）"; break;
                    case RuleType.PeaceTime: _ruleHint.text = "不要出手攻击！"; break;
                    case RuleType.RestrictedZone: _ruleHint.text = "远离红圈区域！"; break;
                    case RuleType.TabooCat: _ruleHint.text = "别靠近紫圈标记的无名之基米！"; break;
                    case RuleType.ReverseWalk: _ruleHint.text = "倒着走：朝猫头相反方向后退或原地不动，别朝前走（方向不再被强制反转）"; break;
                    case RuleType.SocialDistance: _ruleHint.text = "别贴别的基米太近（保持 0.9 米）"; break;
                    case RuleType.AwayFromPond: _ruleHint.text = "远离池塘周围！"; break;
                    case RuleType.NoVandalism: _ruleHint.text = "别攻击纸箱、垃圾桶等设施！"; break;
                    case RuleType.RhythmCat:
                    {
                        int hits = human != null ? human.RhythmHits : 0;
                        int misses = human != null ? human.RhythmMisses : 0;
                        int total = sim.Config.RhythmNotes;
                        int judged = hits + misses;
                        float elapsed = sim.RuleDuration - sim.RuleTimeLeft;
                        float beatT = 0.5f * sim.Config.RhythmBeatInterval + judged * sim.Config.RhythmBeatInterval;
                        float dtBeat = beatT - elapsed;
                        float acc = judged > 0 ? hits / (float)judged : 1f;
                        bool hot = Mathf.Abs(dtBeat) <= sim.Config.RhythmHitWindow;
                        string cue = hot ? "★ 现在按！" : (dtBeat > 0f ? "下一拍 " + dtBeat.ToString("0.00") + "s" : "拍子过了…");
                        _ruleHint.text = "跟着节拍按" + groomKey + "打拍子！命中 " + hits + "/" + total + " · 命中率 " + (acc * 100f).ToString("0") + "% · " + cue + "（≥80% 通过）";
                        _ruleHint.color = hot ? new Color(0.55f, 1f, 0.6f, 1f) : new Color(0.86f, 0.88f, 0.92f, 1f);
                        break;
                    }
                    case RuleType.BouncyProps: _ruleHint.text = "小心！有些道具被悄悄换成了超高弹力陷阱（外观完全一样），使用它时道具自己会弹飞，并且永久保持弹力！"; break;
                    case RuleType.IceRink: _ruleHint.text = "遛基场：蓝色冰面上惯性极大，提前松开方向键滑行，别冲过头！"; break;
                }
            }
            else if (sim.PendingRule != RuleType.None)
            {
                RuleCategory pc = Simulation.RuleCategoryOf(sim.PendingRule);
                Color catCol = pc == RuleCategory.Task ? CatTask : (pc == RuleCategory.Bizarre ? CatBizarre : CatHabit);
                _ruleName.color = catCol;
                _ruleBar.color = catCol;
                _ruleName.text = "守则预告·" + Simulation.RuleCategoryName(pc) + "：「" + Simulation.RuleShortName(sim.PendingRule) + "」 " + sim.RulePrepLeft.ToString("0.0") + "s 后生效";
                _ruleBar.fillAmount = Mathf.Clamp01(sim.RulePrepLeft / Mathf.Max(0.01f, sim.Config.RulePrepTime));
                _ruleHint.text = "预备时间：现在不用执行，生效后再遵守（守则不强制，不遵守会被 AI 围住示威）";
            }
            else
            {
                _ruleName.text = "暂无生效中的守则";
                _ruleName.color = Dim;
                _ruleBar.color = new Color(1f, 0.55f, 0.2f, 1f);
                _ruleBar.fillAmount = 0f;
                if (sim.Config.RuleViolationPenalty == 0) _ruleHint.text = "本局已关闭守则系统（违规惩罚：取消规则）";
                else _ruleHint.text = speedFactor > 1.01f ? "时间倍速 x" + speedFactor.ToString("0") : "";
            }

            if (human != null)
            {
                _nameText.text = human.Name;
                float ratio = human.MaxHp > 0f ? Mathf.Clamp01(human.Hp / human.MaxHp) : 0f;
                float total = ratio * 5f;
                for (int i = 0; i < 5; i++)
                {
                    float f = Mathf.Clamp01(total - i);
                    _heartFills[i].fillAmount = f;
                    _heartFills[i].color = f > 0.01f ? new Color(0.95f, 0.26f, 0.3f, 1f) : new Color(0.2f, 0.1f, 0.12f, 0.6f);
                }
                float st = sim.Config.StaminaMax > 0.01f ? Mathf.Clamp01(human.Stamina / sim.Config.StaminaMax) : 0f;
                _staminaFill.fillAmount = st;
                if (st < 0.2f)
                {
                    float blink = 0.55f + 0.45f * Mathf.Sin(Time.time * 10f);
                    _staminaFill.color = new Color(1f, 0.35f, 0.25f, 0.55f + 0.45f * blink);
                }
                else _staminaFill.color = human.IsSprinting ? new Color(1f, 0.85f, 0.4f, 1f) : new Color(0.98f, 0.72f, 0.26f, 1f);
                _killsText.text = "击杀 " + human.Kills;
                _scoreText.text = "积分 " + human.ScoreTotal + " · 隐藏 " + human.ScoreHide + " · 探索 " + Scoring.CountBits((ulong)human.ExploreMask, Scoring.LandmarkCount) + "/" + Scoring.LandmarkCount + " · 图鉴 " + Scoring.CountBits(human.ItemMask, Scoring.ItemCount) + "/" + Scoring.ItemCount;
                bool chewOn = !human.Dead && human.ChewTimer > 0.05f && human.State == CatState.Normal;
                if (_chewBarBg.activeSelf != chewOn) _chewBarBg.SetActive(chewOn);
                if (chewOn)
                {
                    float chewDur = Mathf.Max(0.1f, sim.Config.ChewDuration);
                    _chewFill.fillAmount = Mathf.Clamp01(human.ChewTimer / chewDur);
                    _chewLabel.text = "嚼口香糖回血 " + human.ChewTimer.ToString("0.0") + "/" + chewDur.ToString("0") + "s → +1 血（-" + sim.Config.ChewStaminaCost.ToString("0.##") + " 体力）";
                    _chewFill.color = new Color(0.5f + 0.3f * _chewFill.fillAmount, 0.95f, 0.78f, 1f);
                }

                string buffs = "";
                if (human.BuffClawsCount > 0) buffs += "锋利的爪 ×" + human.BuffClawsCount;
                if (human.StegoTimer > 0f) buffs += (buffs.Length > 0 ? " · " : "") + "脊背龙模式";
                if (human.CatnipTimer > 0f) buffs += (buffs.Length > 0 ? " · " : "") + "猫薄荷兴奋";
                if (human.Carry == CarryKind.Bell) buffs += (buffs.Length > 0 ? " · " : "") + "叼着铃铛";
                Prop carried = null;
                if (human.Carry == CarryKind.Prop && human.CarryPropId >= 0 && human.CarryPropId < sim.Props.Count) carried = sim.Props[human.CarryPropId];
                if (carried != null)
                {
                    string cn = CarryName(carried.Type);
                    if (carried.Type == PropType.WaterGun) cn += " 耐久 " + (int)Mathf.Max(0f, carried.Hp) + "/6";
                    else if (carried.Type == PropType.Firecracker && carried.On) cn += " 已点燃 " + carried.Timer.ToString("0.0") + "s";
                    buffs += (buffs.Length > 0 ? " · " : "") + "叼着" + cn;
                }
                if (human.BalloonShield) buffs += (buffs.Length > 0 ? " · " : "") + "气球护盾（挡一次伤害）";
                if (human.InvisTimer > 0f) buffs += (buffs.Length > 0 ? " · " : "") + "隐身 " + human.InvisTimer.ToString("0.0") + "s";
                if (human.ClothTimer > 0f) buffs += (buffs.Length > 0 ? " · " : "") + "头上有布条 " + human.ClothTimer.ToString("0.0") + "s";
                if (human.GlowTimer > 0f) buffs += (buffs.Length > 0 ? " · " : "") + "违规闪光 " + human.GlowTimer.ToString("0.0") + "s";
                if (human.SkateRiding) buffs += (buffs.Length > 0 ? " · " : "") + "滑板耐久 " + Mathf.CeilToInt(human.SkateDurability) + "/" + sim.Config.SkateDurability.ToString("0");
                if (human.State == CatState.Airborne) buffs += (buffs.Length > 0 ? " · " : "") + "空中虚化（视野放大）";
                if (human.KnifeSpinning) buffs += (buffs.Length > 0 ? " · " : "") + "长刀旋转中（持续耗体力）";
                if (human.WearingBag) buffs += (buffs.Length > 0 ? " · " : "") + "纸袋伪装（远处认不出）";
                if (human.InDarkZone) buffs += (buffs.Length > 0 ? " · " : "") + "暗处躲藏";
                if (human.InPuddle) buffs += (buffs.Length > 0 ? " · " : "") + "踩水减速";
                if (human.IsHidden) buffs += (buffs.Length > 0 ? " · " : "") + (human.UnderBoxId >= 0 ? "纸箱掩护" : "车底掩护");
                _buffText.text = buffs;

                if (human.Skill != SkillType.None)
                {
                    string sk = "技能：" + Simulation.SkillName(human.Skill);
                    if (human.SkillCooldown <= 0f) _skillText.text = sk + " · 就绪";
                    else _skillText.text = sk + " · 冷却 " + human.SkillCooldown.ToString("0.0") + "s";
                    _skillText.color = human.SkillCooldown <= 0f ? new Color(0.72f, 0.95f, 1f, 1f) : new Color(0.55f, 0.65f, 0.78f, 1f);
                }
                else
                {
                    _skillText.text = "";
                }

                if (human.Dead)
                {
                    _markedText.text = "已阵亡（观战中）";
                    _markedText.color = new Color(0.7f, 0.72f, 0.76f, 1f);
                }
                else if (human.GlowTimer > 0f)
                {
                    _markedText.text = "没遵守守则！白光暴露真身 " + human.GlowTimer.ToString("0.0") + "s";
                    _markedText.color = new Color(1f, 0.95f, 0.8f, 1f);
                }
                else if (human.ProtestTimer > 0f)
                {
                    _markedText.text = "没遵守守则！附近的基米正围着你示威 " + human.ProtestTimer.ToString("0.0") + "s";
                    _markedText.color = new Color(1f, 0.55f, 0.3f, 1f);
                }
                else if (sim.Config.RuleViolationPenalty == 0)
                {
                    _markedText.text = "本局守则系统已关闭";
                    _markedText.color = new Color(0.55f, 0.62f, 0.7f, 1f);
                }
                else
                {
                    _markedText.text = sim.Config.RuleViolationPenalty == 3 ? "遵守守则，否则白光会暴露真身" : "遵守守则，别让别的基米围着你示威";
                    _markedText.color = new Color(0.55f, 0.62f, 0.7f, 1f);
                }

                if (human.Dead)
                {
                    _lockBanner.text = "";
                }
                else if (human.State == CatState.Airborne)
                {
                    _lockBanner.text = "蹦床起飞！空中虚化·免疫强制位移，落地会压塌蹦床 " + Mathf.Max(0f, human.AirTimer).ToString("0.0") + "s";
                    _lockBanner.color = new Color(0.65f, 0.9f, 1f, 1f);
                }
                else if (human.BananaSlipTimer > 0f)
                {
                    _lockBanner.text = "踩到香蕉皮！以 10 倍速度滑行！";
                    _lockBanner.color = new Color(1f, 0.9f, 0.35f, 1f);
                }
                else if (human.State == CatState.InBox)
                {
                    _lockBanner.text = "躲在纸箱里 · 隐蔽中（互动/攻击 出箱，方向键推着纸箱慢慢挪）";
                    _lockBanner.color = new Color(0.85f, 0.72f, 0.5f, 1f);
                }
                else if (human.State == CatState.Perch)
                {
                    _lockBanner.text = "躲在树上 · 隐蔽中（按互动下树）";
                    _lockBanner.color = new Color(0.62f, 0.88f, 0.56f, 1f);
                }
                else if (human.State == CatState.PlayDead)
                {
                    _lockBanner.text = "装死中… " + Mathf.Max(0f, human.PlayDeadTimer).ToString("0.0") + "s（无敌，基米不索敌）";
                    _lockBanner.color = new Color(0.82f, 0.82f, 0.9f, 1f);
                }
                else if (human.State == CatState.Reflex)
                {
                    string what;
                    switch (human.Reflex)
                    {
                        case ReflexType.HideUnderCar: what = human.UnderVehicleId >= 0 ? "躲在停着的车底 · 安全" : "躲车底反射！"; break;
                        case ReflexType.PuffUp: what = "应激炸毛！短定身后会窜开"; break;
                        case ReflexType.Startle: what = "被哈了！应激定身"; break;
                        case ReflexType.FishCarry: what = "被会走路的鱼扛走了！"; break;
                        case ReflexType.ChaseLight: what = "追光反射！"; break;
                        case ReflexType.ChaseCritter: what = "追猎反射！"; break;
                        case ReflexType.SkateMagnet: what = "被移动的滑板吸引！"; break;
                        default: what = "反射！"; break;
                    }
                    _lockBanner.text = what + (human.UnderVehicleId >= 0 || human.Reflex == ReflexType.Startle ? "" : "  " + Mathf.Max(0f, human.ReflexTimer).ToString("0.0") + "s");
                    _lockBanner.color = new Color(1f, 0.86f, 0.35f, 1f);
                }
                else if (human.State == CatState.Grooming || human.State == CatState.Using)
                {
                    string what = "动作中…";
                    if (human.Busy == BusyKind.Groom) what = human.ClothTimer > 0f ? "被布条逼着舔毛…" : "舔毛中…";
                    else if (human.Busy == BusyKind.Nap) what = "趴下打盹中…";
                    else if (human.Busy == BusyKind.Eat) what = "偷吃鱼中…";
                    else if (human.Busy == BusyKind.Sharpen) what = "磨爪子中…";
                    _lockBanner.text = what + " " + Mathf.Max(0f, human.StateTimer).ToString("0.0") + "s";
                    _lockBanner.color = new Color(0.65f, 0.92f, 1f, 1f);
                }
                else if (human.HeavyWindup > 0f || human.HeavyDashTimer > 0f || human.HeavyRecover > 0f)
                {
                    _lockBanner.text = human.HeavyDashTimer > 0f ? "重击突进！" : (human.HeavyWindup > 0f ? "重击蓄力中…松开按键突进！" : "收招…");
                    _lockBanner.color = new Color(1f, 0.7f, 0.4f, 1f);
                }
                else if (human.StressDashTimer > 0f)
                {
                    _lockBanner.text = "应激窜逃！控制失效 " + human.StressDashTimer.ToString("0.0") + "s";
                    _lockBanner.color = new Color(1f, 0.65f, 0.45f, 1f);
                }
                else if (human.YowlTimer > 0f)
                {
                    _lockBanner.text = "老吴——！示威中";
                    _lockBanner.color = new Color(1f, 0.86f, 0.35f, 1f);
                }
                else if (human.HissTimer > 0f)
                {
                    _lockBanner.text = "哈！！";
                    _lockBanner.color = new Color(1f, 0.55f, 0.35f, 1f);
                }
                else if (human.SkillAnimTimer > 0f)
                {
                    _lockBanner.text = "技能发动！";
                    _lockBanner.color = new Color(0.85f, 0.62f, 1f, 1f);
                }
                else
                {
                    _lockBanner.text = "";
                }
            }

            // rule duty banner (groom / nap) — separate from the E interact prompt
            PromptInfo duty = PromptLogic.BuildDuty(sim, human);
            bool dutyOn = duty.Kind == PromptKind.Duty;
            if (_dutyText.gameObject.activeSelf != dutyOn) _dutyText.gameObject.SetActive(dutyOn);
            if (dutyOn)
            {
                float dp = 0.72f + 0.28f * Mathf.Sin(Time.time * 8f);
                string dk = _touchUi ? "【舔毛】" : "【G】";
                _dutyText.text = "守则任务：按 " + dk + " " + duty.Action + " · " + duty.Detail;
                _dutyText.color = new Color(1f, 0.92f, 0.52f, 0.65f + 0.35f * dp);
            }

            // incoming bell catch banner
            bool catching = human != null && !human.Dead && human.BellCatchTimer > 0f && human.IncomingBellPropId >= 0;
            if (_catchText.gameObject.activeSelf != catching) _catchText.gameObject.SetActive(catching);
            if (_catchBarBg.activeSelf != catching) _catchBarBg.SetActive(catching);
            if (catching)
            {
                float pulse = 0.6f + 0.4f * Mathf.Sin(Time.time * 16f);
                _catchText.text = "铃铛飞来！按【" + (_touchUi ? "互动" : "E") + " / 攻击】接住  " + human.BellCatchTimer.ToString("0.0") + "s";
                _catchText.color = new Color(1f, 0.35f, 0.28f, 0.65f + 0.35f * pulse);
                _catchBar.fillAmount = Mathf.Clamp01(human.BellCatchTimer / Mathf.Max(0.01f, sim.Config.BellCatchWindow));
            }

            // leaderboard (top 3 by multidimensional score)
            int n1 = -1, n2 = -1, n3 = -1;
            int s1 = -1, s2 = -1, s3 = -1;
            List<Cat> allCats = sim.Cats;
            for (int i = 0; i < allCats.Count; i++)
            {
                Cat c = allCats[i];
                int sc = c.ScoreTotal;
                if (sc > s1) { n3 = n2; s3 = s2; n2 = n1; s2 = s1; n1 = i; s1 = sc; }
                else if (sc > s2) { n3 = n2; s3 = s2; n2 = i; s2 = sc; }
                else if (sc > s3) { n3 = i; s3 = sc; }
            }
            int[] topIdx = { n1, n2, n3 };
            int[] topScore = { s1, s2, s3 };
            for (int k = 0; k < 3; k++)
            {
                if (topIdx[k] < 0) { _boardLines[k].text = ""; continue; }
                Cat bc = allCats[topIdx[k]];
                bool isMe = human != null && bc.Id == human.Id;
                _boardLines[k].text = (k + 1) + ". " + bc.Name + (bc.Dead ? "（淘汰）" : "") + "  " + topScore[k] + " 分";
                _boardLines[k].color = isMe ? Gold : (bc.Dead ? new Color(0.55f, 0.58f, 0.64f, 1f) : SoftWhite);
            }

            // landmark dots on the minimap (unvisited only)
            if (human != null)
            {
                for (int i = 0; i < _mapLandmarkDots.Length && i < Scoring.LandmarkCount; i++)
                {
                    bool show = (human.ExploreMask & (1 << i)) == 0;
                    if (_mapLandmarkDots[i].gameObject.activeSelf != show) _mapLandmarkDots[i].gameObject.SetActive(show);
                    if (show) _mapLandmarkDots[i].rectTransform.anchoredPosition = WorldToMap(Scoring.Landmarks[i].Pos);
                }
            }

            float cd = sim.Config.StartCountdown;
            if (cd > 0f && sim.Time < cd + 0.6f)
            {
                _countdownText.gameObject.SetActive(true);
                if (_countdownSub != null && !_countdownSub.gameObject.activeSelf) _countdownSub.gameObject.SetActive(true);
                if (sim.Time < cd)
                {
                    int n = Mathf.Max(1, Mathf.CeilToInt(cd - sim.Time));
                    _countdownText.text = n.ToString();
                    _countdownText.fontSize = 130;
                }
                else
                {
                    _countdownText.text = "开始！";
                    _countdownText.fontSize = 96;
                }
            }
            else
            {
                if (_countdownText.gameObject.activeSelf) _countdownText.gameObject.SetActive(false);
                if (_countdownSub != null && _countdownSub.gameObject.activeSelf) _countdownSub.gameObject.SetActive(false);
            }

            if (human != null)
            {
                _mapPlayer.rectTransform.anchoredPosition = WorldToMap(human.Pos);
            }
            List<Vehicle> vehs = sim.Vehicles;
            for (int i = 0; i < _carMarkers.Count && i < vehs.Count; i++)
            {
                _carMarkers[i].rectTransform.anchoredPosition = WorldToMap(vehs[i].Pos);
                _carMarkers[i].color = vehs[i].Wrecked ? new Color(0.35f, 0.33f, 0.36f, 1f) : (vehs[i].Parked ? new Color(0.55f, 0.72f, 0.95f, 1f) : new Color(0.98f, 0.35f, 0.28f, 1f));
            }
            int bm = 0;
            List<Prop> props = sim.Props;
            for (int i = 0; i < props.Count && bm < _bellMarkers.Count; i++)
            {
                if (props[i].Type != PropType.Bell) continue;
                bool show = props[i].Available || props[i].InFlight;
                _bellMarkers[bm].gameObject.SetActive(show);
                if (show) _bellMarkers[bm].rectTransform.anchoredPosition = WorldToMap(props[i].Pos);
                bm++;
            }
            bool zoneOn = (sim.ActiveRule == RuleType.RestrictedZone || sim.ActiveRule == RuleType.AwayFromPond || sim.ActiveRule == RuleType.IceRink) && sim.RuleTimeLeft > 0f;
            _mapZone.gameObject.SetActive(zoneOn);
            if (zoneOn)
            {
                _mapZone.rectTransform.anchoredPosition = WorldToMap(sim.RuleZoneCenter);
                float dpx = sim.RuleZoneRadius * 2f / (Arena.HalfW * 2f) * MapW;
                _mapZone.rectTransform.sizeDelta = new Vector2(dpx, dpx);
                _mapZone.color = sim.ActiveRule == RuleType.IceRink ? new Color(0.7f, 0.94f, 1f, 0.95f)
                    : (sim.ActiveRule == RuleType.AwayFromPond ? new Color(0.4f, 0.82f, 1f, 0.9f) : new Color(1f, 0.25f, 0.2f, 0.9f));
            }
            bool tabooOn = sim.ActiveRule == RuleType.TabooCat && sim.RuleTabooCatId >= 0 && sim.RuleTabooCatId < sim.Cats.Count && !sim.Cats[sim.RuleTabooCatId].Dead;
            _mapTaboo.gameObject.SetActive(tabooOn);
            if (tabooOn) _mapTaboo.rectTransform.anchoredPosition = WorldToMap(sim.Cats[sim.RuleTabooCatId].Pos);
            List<Critter> critters = sim.Critters;
            int cm = 0;
            for (int i = 0; i < critters.Count && cm < _critterMarkers.Count; i++)
            {
                if (!critters[i].Active) continue;
                _critterMarkers[cm].gameObject.SetActive(true);
                _critterMarkers[cm].rectTransform.anchoredPosition = WorldToMap(critters[i].Pos);
                bool giant = critters[i].Kind == CritterKind.GiantRat;
                bool fish = critters[i].Kind == CritterKind.WalkingFish;
                _critterMarkers[cm].color = giant ? new Color(1f, 0.2f, 0.16f, 1f) : (fish ? new Color(0.4f, 0.86f, 1f, 1f) : new Color(1f, 0.9f, 0.4f, 0.95f));
                _critterMarkers[cm].rectTransform.sizeDelta = giant ? new Vector2(9f, 9f) : (fish ? new Vector2(5f, 5f) : new Vector2(4f, 4f));
                cm++;
            }
            for (int i = cm; i < _critterMarkers.Count; i++) _critterMarkers[i].gameObject.SetActive(false);
        }

        private static string CarryName(PropType t)
        {
            switch (t)
            {
                case PropType.WaterGun: return "水枪";
                case PropType.Balloon: return "气球";
                case PropType.Firecracker: return "炸药";
                case PropType.InvisibilityCloak: return "隐身衣";
                case PropType.BananaPeel: return "香蕉皮";
                case PropType.ClothStrip: return "布条";
                case PropType.BouncyGlue: return "弹力胶";
                case PropType.LongKnife: return "长刀";
                case PropType.Radar: return "雷达";
                case PropType.Skateboard: return "滑板";
                default: return "道具";
            }
        }

        public void ClearFeed()
        {
            _feed.Clear();
            RefreshFeed();
        }

        public void PushFeed(string text, Color color)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (_feed.Count >= FeedMax) _feed.RemoveAt(0);
            _feed.Add(new FeedEntry { Text = text, Color = color });
            RefreshFeed();
        }

        private void RefreshFeed()
        {
            for (int i = 0; i < _feedLines.Count; i++)
            {
                if (i < _feed.Count)
                {
                    _feedLines[i].gameObject.SetActive(true);
                    _feedLines[i].text = _feed[i].Text;
                    _feedLines[i].color = _feed[i].Color;
                }
                else
                {
                    _feedLines[i].gameObject.SetActive(false);
                }
            }
        }

        public void HideResult()
        {
            _resultOverlay.SetActive(false);
        }

        public void ShowResult(IMatchView sim, bool isPractice, Action onRetry, Action onMenu, string statsLine = "")
        {
            _resultText.text = sim.Result.Text;
            _resultText.color = sim.Result.IsDraw ? new Color(0.9f, 0.9f, 0.92f, 1f) : Gold;
            _statsText.text = statsLine ?? "";
            _retryBtn.gameObject.SetActive(isPractice);
            _retryBtn.onClick.RemoveAllListeners();
            if (onRetry != null) _retryBtn.onClick.AddListener(() => onRetry());
            _menuBtn.onClick.RemoveAllListeners();
            if (onMenu != null) _menuBtn.onClick.AddListener(() => onMenu());
            _resultOverlay.SetActive(true);
        }
    }
}

using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Yantra.UI;

namespace SDFcl.GamePlay.QuestSystem
{
    /// <summary>
    /// Quest HUD สไตล์ Far Cry 5 แบบมินิมอลสำหรับเกมสยองขวัญ:
    ///   1) ขึ้นป้ายใหญ่กลางจอ (สัญลักษณ์ + เส้นขยาย + ชื่อเควส) แล้วค่อยๆ ย่อตัวไหลไปจอดมุมซ้ายบน
    ///   2) มุมซ้ายบนมีแค่ 1 สล็อตบางๆ (ไม่มีกรอบทึบ) + Auto-Fade คืนจอโล่ง
    ///   3) กดปุ่ม [V] (เพ่งสัมผัส) เพื่อปลุก HUD + กางภาพรวมย่อ + ยิงจุดมาร์คเป้าหมาย 5 วินาทีแล้วจางเอง
    /// วางใต้ UIRoot/HUDScreen เพื่อให้ซ่อนอัตโนมัติใน MainMenu, Pause, Cutscene และ EndingCutscene
    /// </summary>
    public sealed class QuestHUDController : MonoBehaviour
    {
        public static QuestHUDController Instance { get; private set; }

        [Header("โหมดการแสดงผล (ปรับคุยกับ Lead ได้ทันทีตอน Play)")]
        [Tooltip("AutoFade = จางหาย 0% เมื่อครบเวลา (จอโล่งสุด)\nGhostDim = หรี่จางค้างมุมจอ (แนะนำ: ไม่รกแต่เหลือบดูได้ตลอด)\nAlwaysVisible = ค้างชัดตลอด")]
        [SerializeField] private QuestHUDFadeMode _fadeMode = QuestHUDFadeMode.GhostDim;

        [Tooltip("แสดงชัด 100% กี่วินาทีก่อนจะ Auto-Fade / Ghost-Dim")]
        [SerializeField, Min(1f)] private float _visibleDuration = 5.5f;

        [Tooltip("ความทึบตอนพักในโหมด GhostDim")]
        [SerializeField, Range(0.05f, 0.7f)] private float _ghostAlpha = 0.30f;

        [Tooltip("ความเร็วในการเฟดเข้า/ออก")]
        [SerializeField, Min(0.5f)] private float _fadeSpeed = 2.6f;

        [Header("Hero Intro → ย่อเข้ามุมซ้ายบน")]
        [Tooltip("ติ๊ก = ขึ้นป้ายใหญ่กลางจอตอนเริ่มเควสใหม่ แล้วค่อยย่อไหลเข้ามุมซ้ายบน")]
        [SerializeField] private bool _enableHeroIntro = true;

        [Tooltip("ค้างป้ายใหญ่กลางจอกี่วินาที (เควสเนื้อเรื่อง)")]
        [SerializeField, Min(0.4f)] private float _heroHoldDuration = 1.85f;

        [Tooltip("ค้างป้ายใหญ่กลางจอกี่วินาที (ตอนโดนล็อคห้องบาเรียฆ่ามอน — กระชับไม่บังการต่อสู้)")]
        [SerializeField, Min(0.3f)] private float _combatHeroHoldDuration = 1.05f;

        [Tooltip("เวลาที่ป้ายใหญ่ย่อขนาดและไหลไปจอดมุมซ้ายบน")]
        [SerializeField, Min(0.2f)] private float _heroFlyDuration = 0.55f;

        [SerializeField] private Vector2 _heroCenterOffset = new Vector2(0f, 130f);
        [SerializeField] private Vector2 _dockTopLeftOffset = new Vector2(46f, -42f);

        [Header("จุดมาร์คเป้าหมาย + ปุ่มเพ่งสัมผัส")]
        [Tooltip("PulseOnDemand = โผล่ 5 วิตอนรับเควสใหม่หรือกด [V] แล้วจางเอง (แนะนำ)\nDimAlways = ลอยจางๆ ตลอด\nOff = ปิดจุดมาร์ค")]
        [SerializeField] private QuestWaypointMode _waypointMode = QuestWaypointMode.PulseOnDemand;

        [Tooltip("ปุ่มกดปลุก HUD + ยิงจุดมาร์ค (Tab ใช้เปิดกระเป๋าแล้ว — แนะนำ V หรือ T)")]
        [SerializeField] private Key _senseKey = Key.V;

        [Tooltip("จุดมาร์คสว่างอยู่นานกี่วินาทีหลังรับเควสใหม่หรือกด [V]")]
        [SerializeField, Min(1f)] private float _waypointPulseDuration = 5f;

        [Tooltip("ความทึบจุดมาร์คตอนพักในโหมด DimAlways")]
        [SerializeField, Range(0.05f, 0.8f)] private float _waypointDimAlpha = 0.35f;

        [Tooltip("จางมาร์คหายเมื่อเดินเข้าใกล้เป้าหมายกว่ากี่เมตร (กันบังปุ่มกด E)")]
        [SerializeField, Min(2f)] private float _proximityHideDistance = 9f;

        [Tooltip("เป้าหมายอยู่นอกจอ/ข้างหลัง → แสดงลูกศรชี้ขอบจอระหว่างช่วง Pulse 5 วิ")]
        [SerializeField] private bool _clampOffscreenWaypoints = true;

        [Tooltip("แสดงวงคลื่นสัมผัสบางๆ ตอนกดปุ่ม [V]")]
        [SerializeField] private bool _showSenseRipple = true;

        [Header("ฟอนต์และสี (ว่าง = ดึงฟอนต์ไทยจาก UIRoot อัตโนมัติ)")]
        [SerializeField] private TMP_FontAsset _titleFont;
        [SerializeField] private TMP_FontAsset _bodyFont;

        [SerializeField] private Color _goldColor = new Color(0.95f, 0.78f, 0.36f, 1f);
        [SerializeField] private Color _skyColor = new Color(0.45f, 0.78f, 0.96f, 1f);
        [SerializeField] private Color _redColor = new Color(0.94f, 0.28f, 0.28f, 1f);
        [SerializeField] private Color _emeraldColor = new Color(0.36f, 0.84f, 0.58f, 1f);

        [Header("Custom Icons (ว่าง = ใช้ไอคอนยันต์ Procedural คมชัดในตัว)")]
        [SerializeField] private Sprite _yantraIconOverride;
        [SerializeField] private Sprite _clueIconOverride;
        [SerializeField] private Sprite _combatIconOverride;
        [SerializeField] private Sprite _waypointDiamondOverride;

        // ---------- Runtime UI References ----------

        private RectTransform _rootRect;
        private CanvasGroup _rootCanvasGroup;
        private bool _uiBuilt;

        // Hero Intro
        private RectTransform _heroRect;
        private CanvasGroup _heroGroup;
        private Image _heroEmblem;
        private RectTransform _heroLineL;
        private RectTransform _heroLineR;
        private Image _heroLineLImg;
        private Image _heroLineRImg;
        private TextMeshProUGUI _heroTagText;
        private TextMeshProUGUI _heroTitleText;
        private TextMeshProUGUI _heroSubText;

        // Top-Left Minimal Dock
        private RectTransform _dockRect;
        private CanvasGroup _dockGroup;
        private Image _dockAccentBar;
        private Image _dockMiniIcon;
        private TextMeshProUGUI _dockTagText;
        private TextMeshProUGUI _dockMainText;
        private TextMeshProUGUI _dockSubText;
        private TextMeshProUGUI _dockFeedbackText;
        private CanvasGroup _dockFeedbackGroup;

        // [V] Quick-Peek Summary Drawer
        private RectTransform _peekRect;
        private CanvasGroup _peekGroup;
        private TextMeshProUGUI _peekBodyText;

        // Sense Ripple
        private RectTransform _rippleRect;
        private Image _rippleImage;
        private float _rippleTime = -1f;

        // Waypoints (Primary + Secondary)
        private sealed class WaypointView
        {
            public RectTransform Root;
            public CanvasGroup Group;
            public Image Diamond;
            public RectTransform ChevronRect;
            public Image Chevron;
            public TextMeshProUGUI DistanceText;
            public TextMeshProUGUI LabelText;
        }

        private WaypointView _wpPrimary;
        private WaypointView _wpSecondary;

        // Runtime state
        private QuestHUDState _currentState;
        private QuestHUDState _deferredHeroState;
        private Coroutine _heroRoutine;
        private bool _heroPlaying;

        private float _dockWakeTimer;
        private float _dockAlpha;
        private float _dockSlideOffset;

        private float _peekTimer;
        private float _peekAlpha;

        private float _feedbackTimer;
        private float _feedbackAlpha;

        private float _waypointPulseTimer;
        private float _waypointMasterAlpha;
        private bool _showSecondaryDuringPulse;

        private PlayerCameraController _playerCam;
        private float _nextCamFindTime;
        private float _unblockGraceTimer;
        private bool _wasBlocked = true;
        private readonly StringBuilder _sb = new StringBuilder(192);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            EnsureBuilt();
        }

        private void OnEnable()
        {
            QuestHUDService.StateUpdated += HandleStateUpdated;
            QuestHUDService.FeedbackPushed += HandleFeedback;
            QuestHUDService.SensePulseRequested += TriggerSensePulse;
            QuestHUDService.Cleared += HandleCleared;

            if (QuestHUDService.CurrentState != null)
                HandleStateUpdated(QuestHUDService.CurrentState, false);
        }

        private void OnDisable()
        {
            QuestHUDService.StateUpdated -= HandleStateUpdated;
            QuestHUDService.FeedbackPushed -= HandleFeedback;
            QuestHUDService.SensePulseRequested -= TriggerSensePulse;
            QuestHUDService.Cleared -= HandleCleared;

            if (_heroRoutine != null)
            {
                StopCoroutine(_heroRoutine);
                _heroRoutine = null;
            }
            _heroPlaying = false;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // =====================================================================
        // Public API / Events
        // =====================================================================

        private void HandleStateUpdated(QuestHUDState state, bool triggerHeroIntro)
        {
            EnsureBuilt();
            _currentState = state;
            if (state == null)
            {
                HandleCleared();
                return;
            }

            ApplyDockedContent(state);

            if (triggerHeroIntro && _enableHeroIntro && state.AllowHeroIntro)
            {
                if (IsBlockedByMenuOrCutscene())
                {
                    _deferredHeroState = state;
                }
                else
                {
                    StartHeroIntro(state);
                }
            }
            else if (!_heroPlaying)
            {
                WakeDock(_visibleDuration);
                if (state.PrimaryWaypoint.HasTarget && _waypointMode != QuestWaypointMode.Off)
                    PulseWaypoints(_waypointPulseDuration, includeSecondary: false);
            }
        }

        private void HandleFeedback(string message)
        {
            EnsureBuilt();
            if (_dockFeedbackText == null) return;
            _dockFeedbackText.text = "✓ " + message;
            _dockFeedbackText.gameObject.SetActive(true);
            _feedbackTimer = 2.8f;
            _feedbackAlpha = 1f;
            if (_dockFeedbackGroup != null) _dockFeedbackGroup.alpha = 1f;
            if (!_heroPlaying) WakeDock(Mathf.Max(_visibleDuration, 4f));
        }

        private void HandleCleared()
        {
            _currentState = null;
            _deferredHeroState = null;
            _playerCam = null;
            _nextCamFindTime = 0f;
            if (_heroRoutine != null)
            {
                StopCoroutine(_heroRoutine);
                _heroRoutine = null;
            }
            _heroPlaying = false;
            if (_heroGroup != null) _heroGroup.alpha = 0f;
            if (_dockGroup != null) _dockGroup.alpha = 0f;
            if (_peekGroup != null) _peekGroup.alpha = 0f;
            if (_wpPrimary != null) _wpPrimary.Group.alpha = 0f;
            if (_wpSecondary != null) _wpSecondary.Group.alpha = 0f;
        }

        [ContextMenu("Test/Replay Hero Intro")]
        private void DebugReplayHeroIntro()
        {
            if (Application.isPlaying && _currentState != null)
                StartHeroIntro(_currentState);
        }

        [ContextMenu("Test/Trigger Sense Pulse (V)")]
        private void DebugTriggerSensePulse()
        {
            if (Application.isPlaying)
                TriggerSensePulse();
        }

        public void TriggerSensePulse()
        {
            if (_currentState == null || IsBlockedByMenuOrCutscene()) return;

            WakeDock(Mathf.Max(_visibleDuration, 5f));

            if (_currentState.PeekLines != null && _currentState.PeekLines.Count > 0)
            {
                ApplyPeekContent(_currentState);
                _peekTimer = 4.8f;
            }

            PulseWaypoints(_waypointPulseDuration, includeSecondary: true);

            if (_showSenseRipple && _rippleImage != null)
            {
                _rippleTime = 0f;
                _rippleImage.color = WithAlpha(GetThemeColor(_currentState.Theme), 0.24f);
                _rippleRect.gameObject.SetActive(true);
            }
        }

        private void WakeDock(float duration)
        {
            _dockWakeTimer = Mathf.Max(_dockWakeTimer, duration);
        }

        private void PulseWaypoints(float duration, bool includeSecondary)
        {
            if (_waypointMode == QuestWaypointMode.Off) return;
            _waypointPulseTimer = Mathf.Max(_waypointPulseTimer, duration);
            if (includeSecondary) _showSecondaryDuringPulse = true;
        }

        // =====================================================================
        // Frame Update
        // =====================================================================

        private void Update()
        {
            if (!_uiBuilt) return;

            float dt = Time.unscaledDeltaTime;
            bool blocked = IsBlockedByMenuOrCutscene();

            if (blocked)
            {
                _wasBlocked = true;
                _unblockGraceTimer = 0.45f;
            }
            else if (_wasBlocked)
            {
                _unblockGraceTimer -= dt;
                if (_unblockGraceTimer <= 0f)
                    _wasBlocked = false;
            }

            // ตรวจปุ่ม [V] (เพ่งสัมผัส) เฉพาะตอนเล่นเกมปกติ
            if (!blocked && _currentState != null && _senseKey != Key.None && Keyboard.current != null)
            {
                if (Keyboard.current[_senseKey].wasPressedThisFrame)
                    TriggerSensePulse();
            }

            // ถ้ามี Hero Intro รอคิวอยู่หลัง Taxi / Cutscene / Tutorial จบ → รอจังหวะสว่าง 0.45s แล้วเล่นทันที!
            if (!blocked && !_wasBlocked && _deferredHeroState != null && !_heroPlaying)
            {
                QuestHUDState next = _deferredHeroState;
                _deferredHeroState = null;
                if (next == _currentState)
                    StartHeroIntro(next);
            }

            UpdateDockVisibility(dt, blocked);
            UpdateFeedback(dt);
            UpdatePeekDrawer(dt, blocked);
            UpdateSenseRipple(dt);
            UpdateWaypoints(dt, blocked);
        }

        private void UpdateDockVisibility(float dt, bool blocked)
        {
            if (_dockGroup == null) return;

            if (_heroPlaying) return;

            if (_currentState == null)
            {
                _dockAlpha = Mathf.MoveTowards(_dockAlpha, 0f, dt * 6f);
                _dockGroup.alpha = _dockAlpha;
                return;
            }

            if (!blocked && _dockWakeTimer > 0f)
                _dockWakeTimer = Mathf.Max(0f, _dockWakeTimer - dt);

            float targetAlpha;
            if (_currentState.KeepVisible || _peekTimer > 0f || _dockWakeTimer > 0f)
            {
                targetAlpha = 1f;
            }
            else
            {
                targetAlpha = _fadeMode switch
                {
                    QuestHUDFadeMode.AlwaysVisible => 1f,
                    QuestHUDFadeMode.GhostDim => _ghostAlpha,
                    _ => 0f
                };
            }

            float speed = targetAlpha > _dockAlpha ? _fadeSpeed * 2.4f : _fadeSpeed;
            _dockAlpha = Mathf.MoveTowards(_dockAlpha, targetAlpha, dt * speed);
            _dockGroup.alpha = _dockAlpha;

            if (Mathf.Abs(_dockSlideOffset) > 0.01f)
            {
                _dockSlideOffset = Mathf.MoveTowards(_dockSlideOffset, 0f, dt * 65f);
                _dockRect.anchoredPosition = new Vector2(_dockTopLeftOffset.x + _dockSlideOffset, _dockTopLeftOffset.y);
            }
        }

        private void UpdateFeedback(float dt)
        {
            if (_dockFeedbackGroup == null) return;

            if (_feedbackTimer > 0f)
            {
                _feedbackTimer -= dt;
                _feedbackAlpha = Mathf.MoveTowards(_feedbackAlpha, 1f, dt * 6f);
            }
            else
            {
                _feedbackAlpha = Mathf.MoveTowards(_feedbackAlpha, 0f, dt * 2.5f);
                if (_feedbackAlpha <= 0.001f && _dockFeedbackText.gameObject.activeSelf)
                    _dockFeedbackText.gameObject.SetActive(false);
            }

            _dockFeedbackGroup.alpha = _feedbackAlpha;
        }

        private void UpdatePeekDrawer(float dt, bool blocked)
        {
            if (_peekGroup == null) return;

            if (blocked) _peekTimer = 0f;
            else if (_peekTimer > 0f) _peekTimer = Mathf.Max(0f, _peekTimer - dt);

            float target = _peekTimer > 0f && !_heroPlaying ? 1f : 0f;
            _peekAlpha = Mathf.MoveTowards(_peekAlpha, target, dt * (target > _peekAlpha ? 6f : 2.5f));
            _peekGroup.alpha = _peekAlpha;
            if (_peekRect != null)
                _peekRect.gameObject.SetActive(_peekAlpha > 0.005f);
        }

        private void UpdateSenseRipple(float dt)
        {
            if (_rippleTime < 0f || _rippleRect == null || _rippleImage == null) return;

            const float duration = 0.7f;
            _rippleTime += dt;
            float t = Mathf.Clamp01(_rippleTime / duration);
            float ease = 1f - Mathf.Pow(1f - t, 3f);
            float scale = Mathf.Lerp(0.35f, 3.2f, ease);
            _rippleRect.localScale = new Vector3(scale, scale, 1f);

            Color c = _rippleImage.color;
            c.a = Mathf.Lerp(0.24f, 0f, ease);
            _rippleImage.color = c;

            if (t >= 1f)
            {
                _rippleTime = -1f;
                _rippleRect.gameObject.SetActive(false);
            }
        }

        private void UpdateWaypoints(float dt, bool blocked)
        {
            if (_wpPrimary == null || _wpSecondary == null) return;

            if (_currentState == null || _waypointMode == QuestWaypointMode.Off || blocked)
            {
                _waypointMasterAlpha = Mathf.MoveTowards(_waypointMasterAlpha, 0f, dt * 6f);
                _wpPrimary.Group.alpha = 0f;
                _wpSecondary.Group.alpha = 0f;
                return;
            }

            if (_waypointPulseTimer > 0f)
            {
                _waypointPulseTimer = Mathf.Max(0f, _waypointPulseTimer - dt);
                if (_waypointPulseTimer <= 0f) _showSecondaryDuringPulse = false;
            }

            float targetMaster = _waypointPulseTimer > 0f
                ? 1f
                : (_waypointMode == QuestWaypointMode.DimAlways ? _waypointDimAlpha : 0f);

            _waypointMasterAlpha = Mathf.MoveTowards(_waypointMasterAlpha, targetMaster, dt * (targetMaster > _waypointMasterAlpha ? 5f : 1.8f));

            Camera cam = Camera.main;
            if (cam == null || _waypointMasterAlpha <= 0.005f)
            {
                _wpPrimary.Group.alpha = 0f;
                _wpSecondary.Group.alpha = 0f;
                return;
            }

            UpdateSingleWaypoint(_wpPrimary, _currentState.PrimaryWaypoint, cam, _waypointMasterAlpha, allowOffscreen: _clampOffscreenWaypoints);

            bool showSec = _currentState.SecondaryWaypoint.HasTarget &&
                           (_showSecondaryDuringPulse || !string.IsNullOrEmpty(_currentState.SubRowText));
            UpdateSingleWaypoint(_wpSecondary, _currentState.SecondaryWaypoint, cam, showSec ? _waypointMasterAlpha * 0.78f : 0f, allowOffscreen: false);
        }

        private void UpdateSingleWaypoint(WaypointView view, QuestWaypointTarget target, Camera cam, float masterAlpha, bool allowOffscreen)
        {
            if (!target.HasTarget || masterAlpha <= 0.005f)
            {
                view.Group.alpha = 0f;
                return;
            }

            Vector3 worldPos = target.WorldPosition;
            float distance = Vector3.Distance(cam.transform.position, worldPos);

            // จางหายอัตโนมัติเมื่อเดินใกล้ถึงเป้าหมาย (กันบังปุ่มกด E)
            float proximityFade = Mathf.Clamp01((distance - (_proximityHideDistance * 0.45f)) / (_proximityHideDistance * 0.55f));
            float finalAlpha = masterAlpha * proximityFade;
            if (finalAlpha <= 0.005f)
            {
                view.Group.alpha = 0f;
                return;
            }

            Vector3 vp = cam.WorldToViewportPoint(worldPos);
            bool inFront = vp.z > 0.01f;
            bool onScreen = inFront && vp.x >= 0.06f && vp.x <= 0.94f && vp.y >= 0.08f && vp.y <= 0.92f;

            if (!onScreen && !allowOffscreen)
            {
                view.Group.alpha = 0f;
                return;
            }

            Rect rect = _rootRect.rect;
            Vector2 pos;

            if (onScreen)
            {
                pos = new Vector2((vp.x - 0.5f) * rect.width, (vp.y - 0.5f) * rect.height);
                view.Diamond.gameObject.SetActive(true);
                view.Chevron.gameObject.SetActive(false);
                view.LabelText.gameObject.SetActive(!string.IsNullOrEmpty(target.Label));
            }
            else
            {
                // ฉายทิศทางไปที่ขอบจอ + หมุนลูกศรชี้หาเป้าหมาย (ใช้เฉพาะช่วง Pulse 5 วิ)
                Vector2 dir = new Vector2(vp.x - 0.5f, vp.y - 0.5f);
                if (!inFront) dir = -dir;
                if (dir.sqrMagnitude < 0.0001f) dir = Vector2.up;
                dir.Normalize();

                float halfW = rect.width * 0.44f;
                float halfH = rect.height * 0.42f;
                float tx = Mathf.Abs(dir.x) > 0.0001f ? halfW / Mathf.Abs(dir.x) : float.MaxValue;
                float ty = Mathf.Abs(dir.y) > 0.0001f ? halfH / Mathf.Abs(dir.y) : float.MaxValue;
                pos = dir * Mathf.Min(tx, ty);

                float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
                view.ChevronRect.localRotation = Quaternion.Euler(0f, 0f, angle);

                view.Diamond.gameObject.SetActive(false);
                view.Chevron.gameObject.SetActive(true);
                view.LabelText.gameObject.SetActive(false);
                finalAlpha *= 0.85f;
            }

            Color c = GetThemeColor(target.Theme);
            view.Diamond.color = c;
            view.Chevron.color = c;
            view.DistanceText.color = Color.Lerp(c, Color.white, 0.35f);
            view.DistanceText.text = $"{Mathf.RoundToInt(distance)}m";
            if (!string.IsNullOrEmpty(target.Label))
                view.LabelText.text = target.Label;

            view.Root.anchoredPosition = pos;
            view.Group.alpha = finalAlpha;
        }

        // =====================================================================
        // Hero Intro -> Shrink & Fly to Top-Left Dock Coroutine
        // =====================================================================

        private void StartHeroIntro(QuestHUDState state)
        {
            if (_heroRoutine != null) StopCoroutine(_heroRoutine);
            _heroRoutine = StartCoroutine(HeroIntroRoutine(state));
        }

        private IEnumerator HeroIntroRoutine(QuestHUDState state)
        {
            _heroPlaying = true;
            _peekTimer = 0f;
            _dockAlpha = 0f;
            if (_dockGroup != null) _dockGroup.alpha = 0f;

            // เตรียมเนื้อหาป้ายใหญ่กลางจอ
            Color themeColor = GetThemeColor(state.Theme);
            _heroEmblem.sprite = ResolveIconSprite(state.Icon);
            _heroEmblem.color = themeColor;
            _heroLineLImg.color = themeColor;
            _heroLineRImg.color = themeColor;
            _heroTagText.color = Color.Lerp(themeColor, Color.white, 0.35f);
            _heroTagText.text = state.HeroTag;
            _heroTitleText.text = state.HeroTitle;
            _heroSubText.text = state.HeroSubtitle;
            _heroSubText.gameObject.SetActive(!string.IsNullOrEmpty(state.HeroSubtitle));

            _heroRect.gameObject.SetActive(true);
            _heroRect.anchoredPosition = _heroCenterOffset;
            _heroRect.localScale = Vector3.one * 0.9f;
            _heroGroup.alpha = 0f;

            // ยิงจุดมาร์ค Pulse 5 วิพร้อมกันตอนขึ้นเควสใหม่!
            if (state.PrimaryWaypoint.HasTarget && _waypointMode != QuestWaypointMode.Off)
                PulseWaypoints(_waypointPulseDuration + 1.5f, includeSecondary: !string.IsNullOrEmpty(state.SubRowText));

            // 1) Fade & Scale In + ขยายเส้นแนวนอนซ้าย-ขวา (Far Cry 5 signature)
            const float inDur = 0.34f;
            float t = 0f;
            while (t < inDur)
            {
                if (!IsBlockedByMenuOrCutscene()) t += Time.unscaledDeltaTime;
                float k = EaseOutCubic(Mathf.Clamp01(t / inDur));
                _heroGroup.alpha = k;
                _heroRect.localScale = Vector3.one * Mathf.Lerp(0.90f, 1f, k);
                _heroRect.anchoredPosition = _heroCenterOffset + Vector2.down * Mathf.Lerp(14f, 0f, k);
                _heroLineL.localScale = new Vector3(k, 1f, 1f);
                _heroLineR.localScale = new Vector3(k, 1f, 1f);
                yield return null;
            }

            _heroGroup.alpha = 1f;
            _heroRect.localScale = Vector3.one;
            _heroLineL.localScale = Vector3.one;
            _heroLineR.localScale = Vector3.one;

            // 2) ค้างให้อ่านชัดกลางจอ
            float hold = state.FastHeroIntro ? _combatHeroHoldDuration : _heroHoldDuration;
            float waited = 0f;
            while (waited < hold)
            {
                if (!IsBlockedByMenuOrCutscene()) waited += Time.unscaledDeltaTime;
                yield return null;
            }

            // 3) ย่อขนาดและไหลไปจอดที่มุมซ้ายบน!
            Rect r = _rootRect.rect;
            Vector2 startPos = _heroCenterOffset;
            Vector2 endPos = new Vector2(
                -r.width * 0.5f + _dockTopLeftOffset.x + 115f,
                r.height * 0.5f + _dockTopLeftOffset.y - 26f);

            float flyDur = Mathf.Max(0.15f, _heroFlyDuration);
            float f = 0f;
            bool dockedSwapped = false;

            while (f < flyDur)
            {
                if (!IsBlockedByMenuOrCutscene()) f += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(f / flyDur);
                float ease = EaseInOutCubic(p);

                _heroRect.anchoredPosition = Vector2.Lerp(startPos, endPos, ease);
                _heroRect.localScale = Vector3.one * Mathf.Lerp(1f, 0.34f, ease);

                // ช่วง 45% ท้ายค่อยๆ cross-fade เข้าสู่แถบมุมซ้ายบน
                if (p > 0.55f)
                {
                    float fadeK = Mathf.InverseLerp(0.55f, 1f, p);
                    _heroGroup.alpha = 1f - fadeK;
                    if (!dockedSwapped)
                    {
                        dockedSwapped = true;
                        _dockSlideOffset = -12f;
                        WakeDock(_visibleDuration);
                    }
                    _dockAlpha = fadeK;
                    _dockGroup.alpha = _dockAlpha;
                }

                yield return null;
            }

            _heroGroup.alpha = 0f;
            _heroRect.gameObject.SetActive(false);
            _heroPlaying = false;
            _heroRoutine = null;

            if (!dockedSwapped)
            {
                _dockSlideOffset = -10f;
                WakeDock(_visibleDuration);
            }
            _dockAlpha = 1f;
            _dockGroup.alpha = 1f;
        }

        // =====================================================================
        // Apply Content
        // =====================================================================

        private void ApplyDockedContent(QuestHUDState state)
        {
            Color themeColor = GetThemeColor(state.Theme);
            _dockAccentBar.color = themeColor;
            _dockMiniIcon.sprite = ResolveIconSprite(state.Icon);
            _dockMiniIcon.color = themeColor;
            _dockTagText.color = Color.Lerp(themeColor, Color.white, 0.35f);
            _dockTagText.text = state.DockTag;

            if (state.TargetCount > 1)
            {
                string hex = ColorUtility.ToHtmlStringRGB(Color.Lerp(themeColor, Color.white, 0.25f));
                _dockMainText.text = $"{state.DockTitle}  <color=#{hex}>{state.CurrentCount}/{state.TargetCount}</color>";
            }
            else
            {
                _dockMainText.text = state.DockTitle;
            }

            bool hasSub = !string.IsNullOrEmpty(state.SubRowText);
            _dockSubText.gameObject.SetActive(hasSub);
            if (hasSub) _dockSubText.text = "◇  " + state.SubRowText;
        }

        private void ApplyPeekContent(QuestHUDState state)
        {
            if (_peekBodyText == null || state.PeekLines == null) return;

            _sb.Clear();
            _sb.AppendLine("<color=#9ca3af><size=82%>ภาพรวมพื้นที่</size></color>");
            for (int i = 0; i < state.PeekLines.Count; i++)
            {
                QuestPeekLine line = state.PeekLines[i];
                string hex = ColorUtility.ToHtmlStringRGB(GetThemeColor(line.Theme));
                string bullet = line.Completed ? $"<color=#{ColorUtility.ToHtmlStringRGB(_emeraldColor)}>✓</color>" : $"<color=#{hex}>◆</color>";
                string counter = string.IsNullOrEmpty(line.Counter) ? "" : $"  <color=#{hex}>{line.Counter}</color>";
                _sb.Append(bullet).Append(' ').Append(line.Label).Append(counter);
                if (i < state.PeekLines.Count - 1) _sb.AppendLine();
            }
            _peekBodyText.text = _sb.ToString();
        }

        // =====================================================================
        // Procedural Runtime UI Builder (สะอาด เบา ไม่พึ่งพา Prefab ย่อย)
        // =====================================================================

        public void EnsureBuilt()
        {
            if (_uiBuilt) return;
            _uiBuilt = true;

            _rootRect = transform as RectTransform;
            if (_rootRect == null) _rootRect = gameObject.AddComponent<RectTransform>();
            StretchFull(_rootRect);

            _rootCanvasGroup = GetComponent<CanvasGroup>();
            if (_rootCanvasGroup == null) _rootCanvasGroup = gameObject.AddComponent<CanvasGroup>();
            _rootCanvasGroup.interactable = false;
            _rootCanvasGroup.blocksRaycasts = false;

            ResolveThaiFonts();

            BuildRippleLayer();
            BuildWaypointsLayer();
            BuildHeroLayer();
            BuildDockedTracker();
        }

        private void BuildRippleLayer()
        {
            var go = new GameObject("SenseRipple", typeof(RectTransform));
            go.transform.SetParent(_rootRect, false);
            _rippleRect = (RectTransform)go.transform;
            _rippleRect.anchorMin = _rippleRect.anchorMax = _rippleRect.pivot = new Vector2(0.5f, 0.5f);
            _rippleRect.sizeDelta = new Vector2(280f, 280f);
            _rippleImage = go.AddComponent<Image>();
            _rippleImage.sprite = QuestHUDIconFactory.SoftRing;
            _rippleImage.raycastTarget = false;
            go.SetActive(false);
        }

        private void BuildWaypointsLayer()
        {
            var layerGo = new GameObject("WaypointsLayer", typeof(RectTransform));
            layerGo.transform.SetParent(_rootRect, false);
            var layerRt = (RectTransform)layerGo.transform;
            StretchFull(layerRt);

            _wpPrimary = CreateWaypointView("Waypoint_Primary", layerRt, diamondSize: 32f, fontSize: 18f);
            _wpSecondary = CreateWaypointView("Waypoint_Secondary", layerRt, diamondSize: 24f, fontSize: 16f);
        }

        private WaypointView CreateWaypointView(string name, RectTransform parent, float diamondSize, float fontSize)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(180f, 80f);

            var cg = go.AddComponent<CanvasGroup>();
            cg.alpha = 0f;
            cg.interactable = false;
            cg.blocksRaycasts = false;

            var dGo = new GameObject("Diamond", typeof(RectTransform));
            dGo.transform.SetParent(rt, false);
            var dRt = (RectTransform)dGo.transform;
            dRt.anchorMin = dRt.anchorMax = dRt.pivot = new Vector2(0.5f, 0.5f);
            dRt.sizeDelta = new Vector2(diamondSize, diamondSize);
            var diamond = dGo.AddComponent<Image>();
            diamond.sprite = _waypointDiamondOverride != null ? _waypointDiamondOverride : QuestHUDIconFactory.WaypointDiamond;
            diamond.raycastTarget = false;

            var cGo = new GameObject("Chevron", typeof(RectTransform));
            cGo.transform.SetParent(rt, false);
            var cRt = (RectTransform)cGo.transform;
            cRt.anchorMin = cRt.anchorMax = cRt.pivot = new Vector2(0.5f, 0.5f);
            cRt.sizeDelta = new Vector2(26f, 26f);
            var chevron = cGo.AddComponent<Image>();
            chevron.sprite = QuestHUDIconFactory.OffscreenChevron;
            chevron.raycastTarget = false;
            cGo.SetActive(false);

            var dist = CreateReadableText("Distance", rt, _bodyFont, fontSize, FontStyles.Bold, TextAlignmentOptions.Center);
            dist.rectTransform.anchorMin = dist.rectTransform.anchorMax = dist.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            dist.rectTransform.anchoredPosition = new Vector2(0f, -diamondSize * 0.5f - 13f);
            dist.rectTransform.sizeDelta = new Vector2(120f, 24f);

            var lbl = CreateReadableText("Label", rt, _bodyFont, fontSize - 2f, FontStyles.Normal, TextAlignmentOptions.Center);
            lbl.color = new Color(0.92f, 0.92f, 0.92f, 0.9f);
            lbl.rectTransform.anchorMin = lbl.rectTransform.anchorMax = lbl.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            lbl.rectTransform.anchoredPosition = new Vector2(0f, -diamondSize * 0.5f - 33f);
            lbl.rectTransform.sizeDelta = new Vector2(220f, 24f);

            return new WaypointView
            {
                Root = rt,
                Group = cg,
                Diamond = diamond,
                ChevronRect = cRt,
                Chevron = chevron,
                DistanceText = dist,
                LabelText = lbl
            };
        }

        private void BuildHeroLayer()
        {
            var go = new GameObject("HeroIntroCard", typeof(RectTransform));
            go.transform.SetParent(_rootRect, false);
            _heroRect = (RectTransform)go.transform;
            _heroRect.anchorMin = _heroRect.anchorMax = _heroRect.pivot = new Vector2(0.5f, 0.5f);
            _heroRect.anchoredPosition = _heroCenterOffset;
            _heroRect.sizeDelta = new Vector2(740f, 190f);

            _heroGroup = go.AddComponent<CanvasGroup>();
            _heroGroup.alpha = 0f;
            _heroGroup.interactable = false;
            _heroGroup.blocksRaycasts = false;

            // Emblem
            var eGo = new GameObject("Emblem", typeof(RectTransform));
            eGo.transform.SetParent(_heroRect, false);
            var eRt = (RectTransform)eGo.transform;
            eRt.anchorMin = eRt.anchorMax = eRt.pivot = new Vector2(0.5f, 1f);
            eRt.anchoredPosition = new Vector2(0f, -6f);
            eRt.sizeDelta = new Vector2(54f, 54f);
            _heroEmblem = eGo.AddComponent<Image>();
            _heroEmblem.raycastTarget = false;

            // Tag + Left/Right Expanding Gradient Lines
            var tagRow = new GameObject("TagRow", typeof(RectTransform));
            tagRow.transform.SetParent(_heroRect, false);
            var tagRowRt = (RectTransform)tagRow.transform;
            tagRowRt.anchorMin = tagRowRt.anchorMax = tagRowRt.pivot = new Vector2(0.5f, 1f);
            tagRowRt.anchoredPosition = new Vector2(0f, -68f);
            tagRowRt.sizeDelta = new Vector2(520f, 28f);

            var lineLGo = new GameObject("LineLeft", typeof(RectTransform));
            lineLGo.transform.SetParent(tagRowRt, false);
            _heroLineL = (RectTransform)lineLGo.transform;
            _heroLineL.anchorMin = _heroLineL.anchorMax = new Vector2(0.5f, 0.5f);
            _heroLineL.pivot = new Vector2(1f, 0.5f);
            _heroLineL.anchoredPosition = new Vector2(-88f, 0f);
            _heroLineL.sizeDelta = new Vector2(115f, 2.2f);
            _heroLineLImg = lineLGo.AddComponent<Image>();
            _heroLineLImg.sprite = QuestHUDIconFactory.LineGradientLeft;
            _heroLineLImg.raycastTarget = false;

            var lineRGo = new GameObject("LineRight", typeof(RectTransform));
            lineRGo.transform.SetParent(tagRowRt, false);
            _heroLineR = (RectTransform)lineRGo.transform;
            _heroLineR.anchorMin = _heroLineR.anchorMax = new Vector2(0.5f, 0.5f);
            _heroLineR.pivot = new Vector2(0f, 0.5f);
            _heroLineR.anchoredPosition = new Vector2(88f, 0f);
            _heroLineR.sizeDelta = new Vector2(115f, 2.2f);
            _heroLineRImg = lineRGo.AddComponent<Image>();
            _heroLineRImg.sprite = QuestHUDIconFactory.LineGradientRight;
            _heroLineRImg.raycastTarget = false;

            _heroTagText = CreateReadableText("Tag", tagRowRt, _titleFont, 21f, FontStyles.Bold, TextAlignmentOptions.Center);
            _heroTagText.characterSpacing = 6f;
            StretchFull(_heroTagText.rectTransform);

            // Big Hero Title
            _heroTitleText = CreateReadableText("Title", _heroRect, _titleFont, 44f, FontStyles.Bold, TextAlignmentOptions.Center);
            _heroTitleText.color = Color.white;
            _heroTitleText.rectTransform.anchorMin = _heroTitleText.rectTransform.anchorMax = _heroTitleText.rectTransform.pivot = new Vector2(0.5f, 1f);
            _heroTitleText.rectTransform.anchoredPosition = new Vector2(0f, -96f);
            _heroTitleText.rectTransform.sizeDelta = new Vector2(720f, 54f);

            // Short Subtitle
            _heroSubText = CreateReadableText("Subtitle", _heroRect, _bodyFont, 22f, FontStyles.Normal, TextAlignmentOptions.Center);
            _heroSubText.color = new Color(0.92f, 0.92f, 0.92f, 0.9f);
            _heroSubText.rectTransform.anchorMin = _heroSubText.rectTransform.anchorMax = _heroSubText.rectTransform.pivot = new Vector2(0.5f, 1f);
            _heroSubText.rectTransform.anchoredPosition = new Vector2(0f, -150f);
            _heroSubText.rectTransform.sizeDelta = new Vector2(680f, 34f);

            go.SetActive(false);
        }

        private void BuildDockedTracker()
        {
            var go = new GameObject("TopLeftMinimalDock", typeof(RectTransform));
            go.transform.SetParent(_rootRect, false);
            _dockRect = (RectTransform)go.transform;
            _dockRect.anchorMin = _dockRect.anchorMax = _dockRect.pivot = new Vector2(0f, 1f);
            _dockRect.anchoredPosition = _dockTopLeftOffset;
            _dockRect.sizeDelta = new Vector2(560f, 180f);

            _dockGroup = go.AddComponent<CanvasGroup>();
            _dockGroup.alpha = 0f;
            _dockGroup.interactable = false;
            _dockGroup.blocksRaycasts = false;

            // Main Row Container (Vertical layout for Main + Sub + Feedback + Peek)
            var rootLayout = go.AddComponent<VerticalLayoutGroup>();
            rootLayout.childAlignment = TextAnchor.UpperLeft;
            rootLayout.childControlWidth = true;
            rootLayout.childControlHeight = true;
            rootLayout.childForceExpandWidth = false;
            rootLayout.childForceExpandHeight = false;
            rootLayout.spacing = 12f;

            var rootFitter = go.AddComponent<ContentSizeFitter>();
            rootFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            rootFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Top Slot (Accent Bar + Text Stack)
            var slotGo = new GameObject("PrimarySlot", typeof(RectTransform));
            slotGo.transform.SetParent(_dockRect, false);
            var slotLayout = slotGo.AddComponent<HorizontalLayoutGroup>();
            slotLayout.childAlignment = TextAnchor.UpperLeft;
            slotLayout.childControlWidth = true;
            slotLayout.childControlHeight = true;
            slotLayout.childForceExpandWidth = false;
            slotLayout.childForceExpandHeight = true;
            slotLayout.spacing = 12f;

            // 3px Vertical Accent Bar (Far Cry 5 DNA)
            var barGo = new GameObject("AccentBar", typeof(RectTransform));
            barGo.transform.SetParent(slotGo.transform, false);
            _dockAccentBar = barGo.AddComponent<Image>();
            _dockAccentBar.sprite = QuestHUDIconFactory.SolidWhite;
            _dockAccentBar.raycastTarget = false;
            var barLe = barGo.AddComponent<LayoutElement>();
            barLe.minWidth = 3f;
            barLe.preferredWidth = 3f;
            barLe.flexibleWidth = 0f;

            // Text Column
            var colGo = new GameObject("TextColumn", typeof(RectTransform));
            colGo.transform.SetParent(slotGo.transform, false);
            var colLayout = colGo.AddComponent<VerticalLayoutGroup>();
            colLayout.childAlignment = TextAnchor.UpperLeft;
            colLayout.childControlWidth = true;
            colLayout.childControlHeight = true;
            colLayout.childForceExpandWidth = true;
            colLayout.childForceExpandHeight = false;
            colLayout.spacing = 3f;
            var colLe = colGo.AddComponent<LayoutElement>();
            colLe.preferredWidth = 520f;

            // Row 1: Mini Icon + Tag
            var tagRow = new GameObject("TagRow", typeof(RectTransform));
            tagRow.transform.SetParent(colGo.transform, false);
            var tagRowLayout = tagRow.AddComponent<HorizontalLayoutGroup>();
            tagRowLayout.childAlignment = TextAnchor.MiddleLeft;
            tagRowLayout.childControlWidth = true;
            tagRowLayout.childControlHeight = true;
            tagRowLayout.childForceExpandWidth = false;
            tagRowLayout.childForceExpandHeight = false;
            tagRowLayout.spacing = 7f;

            var miniIconGo = new GameObject("MiniIcon", typeof(RectTransform));
            miniIconGo.transform.SetParent(tagRow.transform, false);
            _dockMiniIcon = miniIconGo.AddComponent<Image>();
            _dockMiniIcon.raycastTarget = false;
            var iconLe = miniIconGo.AddComponent<LayoutElement>();
            iconLe.minWidth = 17f;
            iconLe.preferredWidth = 17f;
            iconLe.minHeight = 17f;
            iconLe.preferredHeight = 17f;

            _dockTagText = CreateReadableText("DockTag", (RectTransform)tagRow.transform, _titleFont, 18f, FontStyles.Bold, TextAlignmentOptions.Left);
            _dockTagText.characterSpacing = 3f;
            var tagLe = _dockTagText.gameObject.AddComponent<LayoutElement>();
            tagLe.preferredWidth = 480f;

            // Row 2: Main 1-Line Objective + Counter
            _dockMainText = CreateReadableText("DockMain", (RectTransform)colGo.transform, _titleFont, 26f, FontStyles.Bold, TextAlignmentOptions.Left);
            _dockMainText.color = new Color(0.97f, 0.97f, 0.96f, 1f);

            // Row 3: Optional slim 2nd line (for 3 branches)
            _dockSubText = CreateReadableText("DockSub", (RectTransform)colGo.transform, _bodyFont, 20f, FontStyles.Normal, TextAlignmentOptions.Left);
            _dockSubText.color = new Color(0.84f, 0.87f, 0.90f, 0.86f);
            _dockSubText.gameObject.SetActive(false);

            // Row 4: Micro-Feedback (in-place ✓ line)
            _dockFeedbackText = CreateReadableText("DockFeedback", (RectTransform)colGo.transform, _bodyFont, 19f, FontStyles.Bold, TextAlignmentOptions.Left);
            _dockFeedbackText.color = _emeraldColor;
            _dockFeedbackGroup = _dockFeedbackText.gameObject.AddComponent<CanvasGroup>();
            _dockFeedbackGroup.alpha = 0f;
            _dockFeedbackText.gameObject.SetActive(false);

            // [V] Quick-Peek Drawer (hidden until player taps V)
            var peekGo = new GameObject("PeekDrawer", typeof(RectTransform));
            peekGo.transform.SetParent(_dockRect, false);
            _peekRect = (RectTransform)peekGo.transform;
            _peekGroup = peekGo.AddComponent<CanvasGroup>();
            _peekGroup.alpha = 0f;
            _peekGroup.interactable = false;
            _peekGroup.blocksRaycasts = false;

            var peekH = peekGo.AddComponent<HorizontalLayoutGroup>();
            peekH.childAlignment = TextAnchor.UpperLeft;
            peekH.childControlWidth = true;
            peekH.childControlHeight = true;
            peekH.childForceExpandWidth = false;
            peekH.childForceExpandHeight = true;
            peekH.spacing = 12f;

            var peekBarGo = new GameObject("PeekLine", typeof(RectTransform));
            peekBarGo.transform.SetParent(peekGo.transform, false);
            var peekBar = peekBarGo.AddComponent<Image>();
            peekBar.sprite = QuestHUDIconFactory.SolidWhite;
            peekBar.color = new Color(1f, 1f, 1f, 0.25f);
            peekBar.raycastTarget = false;
            var peekBarLe = peekBarGo.AddComponent<LayoutElement>();
            peekBarLe.minWidth = 2f;
            peekBarLe.preferredWidth = 2f;

            _peekBodyText = CreateReadableText("PeekBody", _peekRect, _bodyFont, 19f, FontStyles.Normal, TextAlignmentOptions.TopLeft);
            _peekBodyText.color = new Color(0.92f, 0.93f, 0.95f, 0.92f);
            _peekBodyText.lineSpacing = 6f;
            var peekBodyLe = _peekBodyText.gameObject.AddComponent<LayoutElement>();
            peekBodyLe.preferredWidth = 500f;

            peekGo.SetActive(false);
        }

        private TextMeshProUGUI CreateReadableText(
            string name,
            RectTransform parent,
            TMP_FontAsset font,
            float size,
            FontStyles style,
            TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;

            // ขอบดำ + เงาฟุ้งอ่านชัดบนทั้งฉากมืดและสว่าง (แนวเดียวกับ TMPReadable โดยไม่แก้ shared material)
            if (tmp.font != null)
            {
                Material mat = tmp.fontMaterial;
                if (mat != null)
                {
                    tmp.outlineWidth = 0.14f;
                    tmp.outlineColor = new Color(0f, 0f, 0f, 0.92f);
                    if (mat.HasProperty(ShaderUtilities.ID_FaceDilate))
                        mat.SetFloat(ShaderUtilities.ID_FaceDilate, 0.12f);
                    mat.EnableKeyword(ShaderUtilities.Keyword_Underlay);
                    if (mat.HasProperty(ShaderUtilities.ID_UnderlayColor))
                        mat.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0f, 0f, 0f, 0.88f));
                    if (mat.HasProperty(ShaderUtilities.ID_UnderlayOffsetX))
                        mat.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0f);
                    if (mat.HasProperty(ShaderUtilities.ID_UnderlayOffsetY))
                        mat.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.35f);
                    if (mat.HasProperty(ShaderUtilities.ID_UnderlayDilate))
                        mat.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.55f);
                    if (mat.HasProperty(ShaderUtilities.ID_UnderlaySoftness))
                        mat.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.55f);
                    tmp.UpdateMeshPadding();
                }
            }

            return tmp;
        }

        // =====================================================================
        // Helpers
        // =====================================================================

        private void ResolveThaiFonts()
        {
            if (_titleFont != null && _bodyFont != null) return;

            TMP_FontAsset foundRegular = null;
            TMP_FontAsset foundBold = null;

            // ดึงฟอนต์ไทยจาก UIRoot ที่มีอยู่แล้ว (SubtitleText ใช้ RSU Text_Regular SDF)
            Transform uiRoot = transform.root;
            if (uiRoot != null)
            {
                foreach (var tmp in uiRoot.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (tmp == null || tmp.font == null) continue;
                    string n = tmp.font.name;
                    if (n.IndexOf("RSU", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        if (n.IndexOf("Bold", System.StringComparison.OrdinalIgnoreCase) >= 0) foundBold = tmp.font;
                        else foundRegular = tmp.font;
                    }
                    else if (foundRegular == null)
                    {
                        foundRegular = tmp.font;
                    }
                }
            }

            if (foundRegular == null)
            {
                foreach (var f in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
                {
                    if (f == null) continue;
                    if (f.name.IndexOf("RSU", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        if (f.name.IndexOf("Bold", System.StringComparison.OrdinalIgnoreCase) >= 0) foundBold = f;
                        else foundRegular = f;
                    }
                }
            }

            if (foundRegular == null) foundRegular = TMP_Settings.defaultFontAsset;
            if (_bodyFont == null) _bodyFont = foundRegular;
            if (_titleFont == null) _titleFont = foundBold != null ? foundBold : _bodyFont;
        }

        private bool IsBlockedByMenuOrCutscene()
        {
            if (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading) return true;

            var ui = UIManager.Instance;
            if (ui != null && ui.HasAnyOpen) return true;

            if (_playerCam == null && Time.unscaledTime >= _nextCamFindTime)
            {
                _nextCamFindTime = Time.unscaledTime + 0.5f;
                _playerCam = FindAnyObjectByType<PlayerCameraController>();
            }
            // IsCutsceneMode = คัตซีนทั่วไป / IsLookLocked = ช่วง TaxiDriveAway, Examine, วาดยันต์
            if (_playerCam != null && (_playerCam.IsCutsceneMode || _playerCam.IsLookLocked)) return true;

            // เช็กว่า TaxiDriveAway / GhostEncounterCutscene กำลังกด alpha ของ QuestHUD เป็น 0 อยู่หรือไม่
            if (_rootCanvasGroup != null && _rootCanvasGroup.alpha < 0.05f) return true;

            // เช็กว่า HUDScreen โดนปิดอยู่หรือไม่ (เช่น ตอน EndingCutsceneController)
            if (!gameObject.activeInHierarchy) return true;

            return false;
        }

        private Sprite ResolveIconSprite(QuestHUDIconType type)
        {
            return type switch
            {
                QuestHUDIconType.YantraSeal => _yantraIconOverride != null ? _yantraIconOverride : QuestHUDIconFactory.YantraSeal,
                QuestHUDIconType.ClueEye => _clueIconOverride != null ? _clueIconOverride : QuestHUDIconFactory.ClueEye,
                QuestHUDIconType.CombatDanger => _combatIconOverride != null ? _combatIconOverride : QuestHUDIconFactory.CombatDanger,
                _ => QuestHUDIconFactory.CheckDone
            };
        }

        private Color GetThemeColor(QuestHUDTheme theme)
        {
            return theme switch
            {
                QuestHUDTheme.SideSky => _skyColor,
                QuestHUDTheme.CombatRed => _redColor,
                QuestHUDTheme.SuccessEmerald => _emeraldColor,
                _ => _goldColor
            };
        }

        private static Color WithAlpha(Color c, float a)
        {
            c.a = a;
            return c;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static float EaseOutCubic(float t) => 1f - Mathf.Pow(1f - t, 3f);

        private static float EaseInOutCubic(float t) =>
            t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
    }
}

using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Yantra.UI;

namespace SDFcl.GamePlay.QuestSystem
{
    // Far Cry 5 style quest HUD: center banner -> top-left tracker, with a queued transition sequencer.
    public sealed class QuestHUDController : MonoBehaviour
    {
        public static QuestHUDController Instance { get; private set; }

        [Header("Visibility")]
        [Tooltip("AutoFade = hide completely when idle\nGhostDim = stay faintly visible (recommended)\nAlwaysVisible = never fade")]
        [SerializeField] private QuestHUDFadeMode _fadeMode = QuestHUDFadeMode.GhostDim;
        [SerializeField, Min(1f)] private float _visibleDuration = 6f;
        [SerializeField, Range(0.05f, 0.7f)] private float _ghostAlpha = 0.32f;
        [SerializeField, Min(0.5f)] private float _fadeSpeed = 2.4f;

        [Header("Banners & Transitions")]
        [SerializeField] private bool _enableHeroIntro = true;
        [SerializeField, Min(0.4f)] private float _heroHoldDuration = 2.2f;
        [SerializeField, Min(0.3f)] private float _combatHeroHoldDuration = 1.1f;
        [SerializeField, Min(0.3f)] private float _areaHoldDuration = 1.6f;
        [SerializeField, Min(0.3f)] private float _completeHoldDuration = 1.0f;
        [SerializeField, Min(0.4f)] private float _bannerHoldDuration = 2.0f;
        [SerializeField, Min(0.2f)] private float _heroFlyDuration = 0.6f;
        [SerializeField] private Vector2 _heroCenterOffset = new Vector2(0f, 170f);
        [SerializeField] private Vector2 _dockTopLeftOffset = new Vector2(56f, -50f);

        [Header("Waypoints")]
        [Tooltip("DimAlways = markers stay faint, brighten on new objectives or [V]\nPulseOnDemand = only show for a few seconds\nOff = never")]
        [SerializeField] private QuestWaypointMode _waypointMode = QuestWaypointMode.DimAlways;
        [SerializeField] private Key _senseKey = Key.V;
        [SerializeField, Min(1f)] private float _waypointPulseDuration = 5f;
        [SerializeField, Range(0.05f, 0.8f)] private float _waypointDimAlpha = 0.45f;
        [SerializeField, Min(2f)] private float _proximityHideDistance = 9f;
        [SerializeField] private bool _clampOffscreenWaypoints = true;
        [SerializeField] private bool _showSenseRipple = true;

        [Header("Fonts & Colors (empty = taken from UIRoot)")]
        [SerializeField] private TMP_FontAsset _titleFont;
        [SerializeField] private TMP_FontAsset _bodyFont;
        [SerializeField] private Color _goldColor = new Color(0.96f, 0.78f, 0.38f, 1f);
        [SerializeField] private Color _skyColor = new Color(0.47f, 0.79f, 0.96f, 1f);
        [SerializeField] private Color _redColor = new Color(0.93f, 0.30f, 0.27f, 1f);
        [SerializeField] private Color _emeraldColor = new Color(0.40f, 0.86f, 0.60f, 1f);

        [Header("Custom Icons (empty = built-in)")]
        [SerializeField] private Sprite _yantraIconOverride;
        [SerializeField] private Sprite _clueIconOverride;
        [SerializeField] private Sprite _combatIconOverride;
        [SerializeField] private Sprite _waypointDiamondOverride;

        private const int MaxChecklist = 4;
        private const int MaxToasts = 3;
        private const int MaxWaypoints = 6;
        private const float BandAlpha = 0.55f;
        private const float BackdropAlpha = 0.5f;
        private const float RowIndent = 28f;

        private sealed class Pending
        {
            public QuestHUDState State;
            public QuestHUDTransitionInfo Info;
        }

        private sealed class ListRow
        {
            public GameObject Go;
            public Image Box;
            public TextMeshProUGUI Label;
            public TextMeshProUGUI Counter;
            public bool Completed;
            public float Pop;
        }

        private sealed class Toast
        {
            public GameObject Go;
            public RectTransform Inner;
            public CanvasGroup Group;
            public TextMeshProUGUI Text;
            public float Age;
            public bool Active;
        }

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

        private RectTransform _rootRect;
        private CanvasGroup _rootCanvasGroup;
        private bool _uiBuilt;

        // Hero banner
        private RectTransform _heroRect;
        private CanvasGroup _heroGroup;
        private RectTransform _heroBand;
        private Image _heroBandImg;
        private RectTransform _heroGlowRect;
        private Image _heroGlow;
        private RectTransform _heroEmblemRect;
        private Image _heroEmblem;
        private RectTransform _heroLineL;
        private RectTransform _heroLineR;
        private Image _heroLineLImg;
        private Image _heroLineRImg;
        private TextMeshProUGUI _heroTagText;
        private TextMeshProUGUI _heroTitleText;
        private TextMeshProUGUI _heroSubText;
        private Color _heroColor;

        // Dock
        private RectTransform _dockRect;
        private CanvasGroup _dockGroup;
        private Image _dockAccent;
        private Image _dockIcon;
        private TextMeshProUGUI _dockTagText;
        private Image _objHighlight;
        private RectTransform _objBoxRect;
        private Image _objBox;
        private TextMeshProUGUI _objText;
        private TextMeshProUGUI _objCounter;
        private RectTransform _objStrike;
        private Image _objStrikeImg;
        private readonly ListRow[] _checklist = new ListRow[MaxChecklist];

        // Toasts
        private RectTransform _toastRoot;
        private readonly Toast[] _toasts = new Toast[MaxToasts];
        private float _toastY;

        // Ripple
        private RectTransform _rippleRect;
        private Image _rippleImage;
        private float _rippleTime = -1f;

        // Waypoints
        private readonly WaypointView[] _wpViews = new WaypointView[MaxWaypoints];
        private readonly List<QuestWaypointTarget> _wpTargets = new List<QuestWaypointTarget>(MaxWaypoints);
        private float _wpPop;
        private float _pulseK;

        // Runtime state
        private QuestHUDState _currentState;
        private QuestHUDState _shownState;
        private Pending _pending;
        private Pending _active;
        private Coroutine _sequence;
        private bool _dockLocked;

        private float _dockAlpha;
        private float _dockWakeTimer;
        private float _counterPunch;
        private Color _counterBaseColor = Color.white;
        private float _highlightTimer;
        private float _highlightDuration = 1f;
        private Color _highlightColor = Color.white;

        private float _waypointPulseTimer;
        private bool _showSecondaryDuringPulse;

        private PlayerCameraController _playerCam;
        private float _nextCamFindTime;
        private float _unblockGrace;
        private bool _wasBlocked = true;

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

            if (_currentState == null && QuestHUDService.CurrentState != null)
                HandleStateUpdated(QuestHUDService.CurrentState, QuestHUDTransitionInfo.Of(QuestHUDTransition.Resume));
        }

        private void OnDisable()
        {
            QuestHUDService.StateUpdated -= HandleStateUpdated;
            QuestHUDService.FeedbackPushed -= HandleFeedback;
            QuestHUDService.SensePulseRequested -= TriggerSensePulse;
            QuestHUDService.Cleared -= HandleCleared;

            if (_sequence != null)
            {
                StopCoroutine(_sequence);
                _sequence = null;
            }
            if (_active != null && _pending == null)
                _pending = new Pending { State = _active.State, Info = QuestHUDTransitionInfo.Of(QuestHUDTransition.Resume) };
            _active = null;
            _dockLocked = false;
            if (_uiBuilt)
            {
                HideHero();
                SetDockOffset(0f);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // =====================================================================
        // Incoming events
        // =====================================================================

        private void HandleStateUpdated(QuestHUDState state, QuestHUDTransitionInfo info)
        {
            EnsureBuilt();
            if (state == null)
            {
                HandleCleared();
                return;
            }

            _currentState = state;

            if (info.Transition == QuestHUDTransition.Refresh)
            {
                if (_sequence == null && _pending == null && _shownState != null && _shownState.Id == state.Id)
                {
                    ApplyDock(state, true);
                    WakeDock(_visibleDuration);
                    return;
                }
                if (_active != null && _active.State.Id == state.Id)
                {
                    _active.State = state;
                    return;
                }
                if (_pending != null && _pending.State.Id == state.Id)
                {
                    _pending.State = state;
                    return;
                }
                info.Transition = QuestHUDTransition.Resume;
            }

            Enqueue(state, info);
        }

        private void Enqueue(QuestHUDState state, QuestHUDTransitionInfo info)
        {
            if (_pending == null)
            {
                _pending = new Pending { State = state, Info = info };
            }
            else
            {
                QuestHUDTransitionInfo merged = _pending.Info;
                if (Rank(info.Transition) >= Rank(merged.Transition))
                    merged.Transition = info.Transition;
                if (info.CompletePrevious && !merged.CompletePrevious)
                {
                    merged.CompletePrevious = true;
                    merged.CompleteLabel = info.CompleteLabel;
                }
                if (info.HasBanner)
                {
                    merged.BannerTag = info.BannerTag;
                    merged.BannerTitle = info.BannerTitle;
                    merged.BannerSubtitle = info.BannerSubtitle;
                }
                _pending.State = state;
                _pending.Info = merged;
            }

            if (_sequence == null && isActiveAndEnabled)
                _sequence = StartCoroutine(SequenceRoutine());
        }

        private static int Rank(QuestHUDTransition t)
        {
            switch (t)
            {
                case QuestHUDTransition.Interrupt: return 5;
                case QuestHUDTransition.NewQuest: return 4;
                case QuestHUDTransition.AreaEnter: return 3;
                case QuestHUDTransition.NextObjective: return 2;
                case QuestHUDTransition.Resume: return 1;
                default: return 0;
            }
        }

        private void HandleFeedback(string message)
        {
            EnsureBuilt();
            PushToast(message);
            if (!_dockLocked) WakeDock(Mathf.Max(_visibleDuration * 0.7f, 4f));
        }

        private void HandleCleared()
        {
            if (_sequence != null)
            {
                StopCoroutine(_sequence);
                _sequence = null;
            }
            _pending = null;
            _active = null;
            _currentState = null;
            _shownState = null;
            _dockLocked = false;
            _playerCam = null;
            _nextCamFindTime = 0f;
            _waypointPulseTimer = 0f;

            if (!_uiBuilt) return;
            HideHero();
            _dockAlpha = 0f;
            _dockGroup.alpha = 0f;
            SetDockOffset(0f);
            foreach (var t in _toasts)
            {
                t.Active = false;
                t.Go.SetActive(false);
            }
            foreach (var v in _wpViews)
                v.Group.alpha = 0f;
        }

        [ContextMenu("Test/Replay Banner")]
        private void DebugReplayBanner()
        {
            if (Application.isPlaying && _currentState != null)
                Enqueue(_currentState, QuestHUDTransitionInfo.Of(QuestHUDTransition.NewQuest));
        }

        [ContextMenu("Test/Complete Then Replay")]
        private void DebugCompleteThenReplay()
        {
            if (!Application.isPlaying || _currentState == null) return;
            var info = QuestHUDTransitionInfo.Of(QuestHUDTransition.NewQuest);
            info.CompletePrevious = true;
            info.CompleteLabel = "OBJECTIVE COMPLETE";
            info.BannerTag = "QUEST COMPLETE";
            info.BannerTitle = _currentState.DockTag;
            _shownState = new QuestHUDState { Id = "debug_prev", DockTag = _currentState.DockTag, DockTitle = _currentState.DockTitle };
            ApplyDock(_shownState, false);
            Enqueue(_currentState, info);
        }

        [ContextMenu("Test/Sense Pulse (V)")]
        private void DebugSensePulse()
        {
            if (Application.isPlaying) TriggerSensePulse();
        }

        public void TriggerSensePulse()
        {
            if (_currentState == null || IsBlockedByMenuOrCutscene()) return;

            if (!_dockLocked)
                WakeDock(Mathf.Max(_visibleDuration, 5f));

            PulseWaypoints(_waypointPulseDuration, true);

            if (_showSenseRipple && _rippleImage != null)
            {
                _rippleTime = 0f;
                _rippleImage.color = WithAlpha(GetThemeColor(_currentState.Theme), 0.26f);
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
            if (_waypointPulseTimer <= 0f) _wpPop = 1f;
            _waypointPulseTimer = Mathf.Max(_waypointPulseTimer, duration);
            if (includeSecondary) _showSecondaryDuringPulse = true;
        }

        // =====================================================================
        // Sequencer
        // =====================================================================

        private IEnumerator SequenceRoutine()
        {
            while (_pending != null)
            {
                _active = _pending;
                _pending = null;

                while (IsBlockedByMenuOrCutscene() || _wasBlocked)
                    yield return null;

                QuestHUDTransitionInfo info = _active.Info;
                bool interrupt = info.Transition == QuestHUDTransition.Interrupt;

                if (!interrupt && info.CompletePrevious && _shownState != null && _shownState.Id != _active.State.Id)
                    yield return CompleteDockRoutine(string.IsNullOrEmpty(info.CompleteLabel) ? "OBJECTIVE COMPLETE" : info.CompleteLabel);

                if (!interrupt && info.HasBanner)
                    yield return BannerRoutine(info.BannerTag, info.BannerTitle, info.BannerSubtitle);

                switch (info.Transition)
                {
                    case QuestHUDTransition.NewQuest:
                    case QuestHUDTransition.AreaEnter:
                    case QuestHUDTransition.Interrupt:
                        if (_enableHeroIntro && _active.State.AllowHeroIntro)
                            yield return HeroRoutine(info.Transition);
                        else
                            yield return SwapDockRoutine(true);
                        break;
                    case QuestHUDTransition.NextObjective:
                        yield return SwapDockRoutine(true);
                        break;
                    default:
                        yield return SwapDockRoutine(false);
                        break;
                }

                _active = null;
            }
            _sequence = null;
        }

        private float SeqDelta()
        {
            if (IsBlockedByMenuOrCutscene()) return 0f;
            float dt = Time.unscaledDeltaTime;
            bool rush = _pending != null && _pending.Info.Transition == QuestHUDTransition.Interrupt &&
                        (_active == null || _active.Info.Transition != QuestHUDTransition.Interrupt);
            return rush ? dt * 4f : dt;
        }

        private IEnumerator WaitSeq(float seconds)
        {
            float t = 0f;
            while (t < seconds)
            {
                t += SeqDelta();
                yield return null;
            }
        }

        private IEnumerator FadeDockRoutine(float from, float to, float duration, float xFrom, float xTo)
        {
            float t = 0f;
            while (t < duration)
            {
                t += SeqDelta();
                float p = Mathf.Clamp01(t / duration);
                float k = to > from ? EaseOutCubic(p) : EaseInCubic(p);
                _dockAlpha = Mathf.Lerp(from, to, k);
                _dockGroup.alpha = _dockAlpha;
                SetDockOffset(Mathf.Lerp(xFrom, xTo, k));
                yield return null;
            }
            _dockAlpha = to;
            _dockGroup.alpha = to;
            SetDockOffset(xTo);
        }

        private IEnumerator SwapDockRoutine(bool flashNew)
        {
            _dockLocked = true;

            if (_shownState != null && _dockAlpha > 0.02f)
                yield return FadeDockRoutine(_dockAlpha, 0f, 0.22f, 0f, -18f);

            QuestHUDState s = _active.State;
            ApplyDock(s, false);
            _shownState = s;

            yield return FadeDockRoutine(0f, 1f, 0.4f, -28f, 0f);

            if (flashNew)
            {
                FlashHighlight(GetThemeColor(s.Theme), 1.2f);
                _objBoxRect.localScale = Vector3.one * 1.5f;
            }
            if (s.HasAnyWaypoint)
                PulseWaypoints(_waypointPulseDuration, true);

            _dockLocked = false;
            WakeDock(_visibleDuration);
        }

        private IEnumerator CompleteDockRoutine(string label)
        {
            _dockLocked = true;

            if (_dockAlpha < 0.98f)
                yield return FadeDockRoutine(_dockAlpha, 1f, 0.2f, -10f, 0f);

            Color em = _emeraldColor;
            Color theme = GetThemeColor(_shownState.Theme);
            Color doneText = Color.Lerp(Color.white, em, 0.55f);

            _objBox.sprite = QuestHUDIconFactory.CheckBoxTicked;
            _dockIcon.sprite = QuestHUDIconFactory.CheckDone;
            _dockTagText.text = label;
            for (int i = 0; i < MaxChecklist; i++)
            {
                if (!_checklist[i].Go.activeSelf) continue;
                _checklist[i].Box.sprite = QuestHUDIconFactory.CheckBoxTicked;
                _checklist[i].Box.color = em;
            }

            float textW = Mathf.Min(_objText.preferredWidth, 600f);
            _objStrike.sizeDelta = new Vector2(textW, 2.4f);
            _objStrikeImg.color = WithAlpha(em, 0.9f);
            _objStrike.localScale = new Vector3(0f, 1f, 1f);
            _objStrike.gameObject.SetActive(true);
            FlashHighlight(em, 1.1f);

            const float dur = 0.34f;
            float t = 0f;
            while (t < dur)
            {
                t += SeqDelta();
                float p = Mathf.Clamp01(t / dur);
                float k = EaseOutCubic(p);
                _objBoxRect.localScale = Vector3.one * Mathf.Lerp(1.7f, 1f, k);
                _objBox.color = Color.Lerp(theme, em, k);
                _objText.color = Color.Lerp(Color.white, doneText, k);
                _objCounter.color = Color.Lerp(_counterBaseColor, em, k);
                _dockAccent.color = Color.Lerp(theme, em, k);
                _dockIcon.color = Color.Lerp(theme, em, k);
                _dockTagText.color = Color.Lerp(Color.white, em, k);
                _dockTagText.characterSpacing = Mathf.Lerp(14f, 5f, k);
                _objStrike.localScale = new Vector3(EaseOutQuart(p), 1f, 1f);
                yield return null;
            }

            yield return WaitSeq(_completeHoldDuration);
            yield return FadeDockRoutine(1f, 0f, 0.32f, 0f, -22f);
        }

        private IEnumerator BannerRoutine(string tag, string title, string subtitle)
        {
            _dockLocked = true;
            if (_dockAlpha > 0.02f)
                yield return FadeDockRoutine(_dockAlpha, 0f, 0.2f, 0f, -16f);

            PrepareHero(QuestHUDIconFactory.CheckDone, _emeraldColor,
                string.IsNullOrEmpty(tag) ? "QUEST COMPLETE" : tag, title, subtitle);
            yield return HeroInRoutine(false);
            yield return WaitSeq(_bannerHoldDuration);

            const float outDur = 0.45f;
            float t = 0f;
            while (t < outDur)
            {
                t += SeqDelta();
                float k = EaseInCubic(Mathf.Clamp01(t / outDur));
                _heroGroup.alpha = 1f - k;
                _heroRect.localScale = Vector3.one * Mathf.Lerp(1f, 1.05f, k);
                yield return null;
            }
            HideHero();
            yield return WaitSeq(0.15f);
        }

        private IEnumerator HeroRoutine(QuestHUDTransition transition)
        {
            _dockLocked = true;

            if (_dockAlpha > 0.02f)
                yield return FadeDockRoutine(_dockAlpha, 0f, 0.2f, 0f, -16f);

            QuestHUDState s = _active.State;
            bool fast = transition == QuestHUDTransition.Interrupt || s.FastHeroIntro;
            float hold = fast ? _combatHeroHoldDuration
                       : transition == QuestHUDTransition.AreaEnter ? _areaHoldDuration
                       : _heroHoldDuration;

            PrepareHero(ResolveIconSprite(s.Icon), GetThemeColor(s.Theme), s.HeroTag, s.HeroTitle, s.HeroSubtitle);

            if (s.HasAnyWaypoint)
                PulseWaypoints(_waypointPulseDuration + hold, true);

            yield return HeroInRoutine(fast);
            yield return WaitSeq(hold);

            if (transition == QuestHUDTransition.AreaEnter)
            {
                const float outDur = 0.35f;
                float t = 0f;
                while (t < outDur)
                {
                    t += SeqDelta();
                    float k = EaseInCubic(Mathf.Clamp01(t / outDur));
                    _heroGroup.alpha = 1f - k;
                    _heroRect.anchoredPosition = _heroCenterOffset + Vector2.up * Mathf.Lerp(0f, 18f, k);
                    yield return null;
                }
                HideHero();

                s = _active.State;
                ApplyDock(s, false);
                _shownState = s;
                yield return FadeDockRoutine(0f, 1f, 0.4f, -28f, 0f);
                FlashHighlight(GetThemeColor(s.Theme), 1.1f);
            }
            else
            {
                yield return HeroFlyToDockRoutine(fast);
            }

            _dockLocked = false;
            WakeDock(_visibleDuration);
        }

        private void PrepareHero(Sprite icon, Color color, string tag, string title, string subtitle)
        {
            _heroColor = color;
            _heroRect.gameObject.SetActive(true);
            _heroRect.anchoredPosition = _heroCenterOffset;
            _heroRect.localScale = Vector3.one;
            _heroGroup.alpha = 0f;

            _heroBandImg.color = new Color(0f, 0f, 0f, BandAlpha);
            _heroBand.localScale = new Vector3(0.2f, 1f, 1f);

            _heroEmblem.sprite = icon;
            _heroEmblem.color = color;
            _heroGlow.color = WithAlpha(color, 0f);

            _heroLineLImg.color = WithAlpha(color, 0.9f);
            _heroLineRImg.color = WithAlpha(color, 0.9f);

            _heroTagText.text = tag ?? string.Empty;
            _heroTagText.color = Color.Lerp(color, Color.white, 0.25f);
            _heroTagText.characterSpacing = 8f;
            float halfTag = Mathf.Max(50f, _heroTagText.preferredWidth * 0.5f) + 22f;
            _heroLineL.anchoredPosition = new Vector2(-halfTag, 0f);
            _heroLineR.anchoredPosition = new Vector2(halfTag, 0f);

            _heroTitleText.text = title ?? string.Empty;
            _heroTitleText.characterSpacing = 4f;

            bool hasSub = !string.IsNullOrEmpty(subtitle);
            _heroSubText.gameObject.SetActive(hasSub);
            _heroSubText.text = hasSub ? subtitle : string.Empty;
            _heroSubText.alpha = 0f;
        }

        private IEnumerator HeroInRoutine(bool fast)
        {
            float dur = fast ? 0.32f : 0.6f;
            float t = 0f;
            while (t < dur)
            {
                t += SeqDelta();
                float p = Mathf.Clamp01(t / dur);
                float k = EaseOutCubic(p);
                float kq = EaseOutQuart(p);

                _heroGroup.alpha = Mathf.Clamp01(p * 2.2f);
                _heroRect.anchoredPosition = _heroCenterOffset + Vector2.down * Mathf.Lerp(12f, 0f, k);
                _heroBand.localScale = new Vector3(Mathf.Lerp(0.2f, 1f, kq), 1f, 1f);
                _heroLineL.localScale = new Vector3(kq, 1f, 1f);
                _heroLineR.localScale = new Vector3(kq, 1f, 1f);
                _heroEmblemRect.localScale = Vector3.one * Mathf.Lerp(1.5f, 1f, kq);
                _heroGlowRect.localScale = Vector3.one * Mathf.Lerp(0.5f, 1.7f, k);
                _heroGlow.color = WithAlpha(_heroColor, Mathf.Lerp(0.6f, 0f, k));
                _heroTitleText.characterSpacing = Mathf.Lerp(30f, 4f, kq);
                _heroTagText.characterSpacing = Mathf.Lerp(22f, 8f, kq);
                _heroSubText.alpha = Mathf.Clamp01((p - 0.35f) / 0.65f) * 0.92f;
                yield return null;
            }

            _heroGroup.alpha = 1f;
            _heroRect.anchoredPosition = _heroCenterOffset;
            _heroBand.localScale = Vector3.one;
            _heroLineL.localScale = Vector3.one;
            _heroLineR.localScale = Vector3.one;
            _heroEmblemRect.localScale = Vector3.one;
            _heroGlow.color = WithAlpha(_heroColor, 0f);
            _heroTitleText.characterSpacing = 4f;
            _heroTagText.characterSpacing = 8f;
            _heroSubText.alpha = 0.92f;
        }

        private IEnumerator HeroFlyToDockRoutine(bool fast)
        {
            QuestHUDState s = _active.State;
            ApplyDock(s, false);
            _shownState = s;
            _dockAlpha = 0f;
            _dockGroup.alpha = 0f;

            Rect r = _rootRect.rect;
            const float endScale = 0.42f;
            float titleW = _heroTitleText.preferredWidth;
            float titleCenterY = _heroRect.rect.height * 0.5f - 108f - 33f;

            Vector2 start = _heroRect.anchoredPosition;
            Vector2 end = new Vector2(
                -r.width * 0.5f + _dockTopLeftOffset.x + RowIndent + 16f + titleW * endScale * 0.5f,
                r.height * 0.5f + _dockTopLeftOffset.y - 46f - titleCenterY * endScale);

            float dur = fast ? _heroFlyDuration * 0.75f : _heroFlyDuration;
            float f = 0f;
            while (f < dur)
            {
                f += SeqDelta();
                float p = Mathf.Clamp01(f / dur);
                float e = EaseInOutCubic(p);

                _heroRect.anchoredPosition = Vector2.Lerp(start, end, e);
                _heroRect.localScale = Vector3.one * Mathf.Lerp(1f, endScale, e);
                _heroBandImg.color = new Color(0f, 0f, 0f, BandAlpha * (1f - Mathf.Clamp01(p * 2.4f)));

                float x = Mathf.InverseLerp(0.4f, 1f, p);
                _heroGroup.alpha = 1f - x;
                float dk = EaseOutCubic(x);
                _dockAlpha = dk;
                _dockGroup.alpha = dk;
                SetDockOffset(Mathf.Lerp(-16f, 0f, dk));
                yield return null;
            }

            HideHero();
            _dockAlpha = 1f;
            _dockGroup.alpha = 1f;
            SetDockOffset(0f);
            FlashHighlight(GetThemeColor(s.Theme), 1.1f);
        }

        private void HideHero()
        {
            if (_heroRect == null) return;
            _heroGroup.alpha = 0f;
            _heroRect.localScale = Vector3.one;
            _heroRect.anchoredPosition = _heroCenterOffset;
            _heroRect.gameObject.SetActive(false);
        }

        // =====================================================================
        // Content
        // =====================================================================

        private void ApplyDock(QuestHUDState state, bool animateChanges)
        {
            if (state == null) return;

            Color theme = GetThemeColor(state.Theme);
            bool sameObjective = _shownState != null && _shownState.Id == state.Id;
            int prevCount = sameObjective ? _shownState.CurrentCount : -1;

            _dockAccent.color = theme;
            _dockIcon.sprite = ResolveIconSprite(state.Icon);
            _dockIcon.color = theme;
            _dockTagText.text = state.DockTag ?? string.Empty;
            _dockTagText.color = Color.Lerp(theme, Color.white, 0.3f);
            _dockTagText.characterSpacing = 5f;

            _objBox.sprite = QuestHUDIconFactory.CheckBoxEmpty;
            _objBox.color = theme;
            _objBoxRect.localScale = Vector3.one;
            _objText.text = state.DockTitle ?? string.Empty;
            _objText.color = Color.white;
            _objStrike.gameObject.SetActive(false);

            int target = Mathf.Max(0, state.TargetCount);
            int current = Mathf.Clamp(state.CurrentCount, 0, target);
            _counterBaseColor = Color.Lerp(theme, Color.white, 0.2f);
            bool showCounter = target > 1;
            _objCounter.gameObject.SetActive(showCounter);
            if (showCounter)
            {
                _objCounter.text = $"{current}/{target}";
                _objCounter.color = _counterBaseColor;
                _objCounter.rectTransform.localScale = Vector3.one;
            }

            int lines = state.Checklist != null ? Mathf.Min(state.Checklist.Count, MaxChecklist) : 0;
            for (int i = 0; i < MaxChecklist; i++)
            {
                ListRow row = _checklist[i];
                bool on = i < lines;
                row.Go.SetActive(on);
                if (!on)
                {
                    row.Completed = false;
                    continue;
                }

                QuestPeekLine line = state.Checklist[i];
                Color lineColor = GetThemeColor(line.Theme);
                bool wasDone = row.Completed;
                row.Completed = line.Completed;

                row.Box.sprite = line.Completed ? QuestHUDIconFactory.CheckBoxTicked : QuestHUDIconFactory.CheckBoxEmpty;
                row.Box.color = line.Completed ? _emeraldColor : lineColor;
                row.Label.text = line.Label ?? string.Empty;
                row.Label.color = line.Completed ? new Color(0.78f, 0.9f, 0.82f, 0.62f) : new Color(0.93f, 0.93f, 0.93f, 0.92f);
                bool hasCounter = !string.IsNullOrEmpty(line.Counter);
                row.Counter.gameObject.SetActive(hasCounter);
                if (hasCounter)
                {
                    row.Counter.text = line.Counter;
                    row.Counter.color = line.Completed ? WithAlpha(_emeraldColor, 0.8f) : Color.Lerp(lineColor, Color.white, 0.2f);
                }

                if (animateChanges && sameObjective && line.Completed && !wasDone)
                    row.Pop = 1f;
            }

            if (animateChanges && sameObjective && current > prevCount && prevCount >= 0)
            {
                _counterPunch = 1f;
                FlashHighlight(theme, 0.8f);
            }
        }

        private void FlashHighlight(Color color, float duration)
        {
            _highlightColor = color;
            _highlightDuration = Mathf.Max(0.1f, duration);
            _highlightTimer = _highlightDuration;
        }

        private void PushToast(string message)
        {
            if (string.IsNullOrEmpty(message) || !_uiBuilt) return;

            Toast slot = null;
            foreach (var t in _toasts)
            {
                if (!t.Active)
                {
                    slot = t;
                    break;
                }
            }
            if (slot == null)
            {
                slot = _toasts[0];
                foreach (var t in _toasts)
                    if (t.Age > slot.Age) slot = t;
            }

            slot.Active = true;
            slot.Age = 0f;
            slot.Text.text = message;
            slot.Group.alpha = 0f;
            slot.Go.SetActive(true);
            slot.Go.transform.SetAsLastSibling();
        }

        // =====================================================================
        // Frame update
        // =====================================================================

        private void Update()
        {
            if (!_uiBuilt) return;

            float dt = Time.unscaledDeltaTime;
            bool blocked = IsBlockedByMenuOrCutscene();

            if (blocked)
            {
                _wasBlocked = true;
                _unblockGrace = 0.45f;
            }
            else if (_wasBlocked)
            {
                _unblockGrace -= dt;
                if (_unblockGrace <= 0f) _wasBlocked = false;
            }

            if (!blocked && _currentState != null && _senseKey != Key.None && Keyboard.current != null &&
                Keyboard.current[_senseKey].wasPressedThisFrame)
            {
                TriggerSensePulse();
            }

            if (_sequence == null && _pending != null && isActiveAndEnabled)
                _sequence = StartCoroutine(SequenceRoutine());

            UpdateDockVisibility(dt, blocked);
            UpdateDockEffects(dt);
            UpdateToasts(dt, blocked);
            UpdateRipple(dt);
            UpdateWaypoints(dt, blocked);
        }

        private void UpdateDockVisibility(float dt, bool blocked)
        {
            if (_dockLocked) return;

            if (_shownState == null)
            {
                _dockAlpha = Mathf.MoveTowards(_dockAlpha, 0f, dt * 6f);
                _dockGroup.alpha = _dockAlpha;
                return;
            }

            if (!blocked && _dockWakeTimer > 0f)
                _dockWakeTimer = Mathf.Max(0f, _dockWakeTimer - dt);

            float target;
            if (_shownState.KeepVisible || _dockWakeTimer > 0f)
                target = 1f;
            else if (_fadeMode == QuestHUDFadeMode.AlwaysVisible)
                target = 1f;
            else if (_fadeMode == QuestHUDFadeMode.GhostDim)
                target = _ghostAlpha;
            else
                target = 0f;

            float speed = target > _dockAlpha ? _fadeSpeed * 2.5f : _fadeSpeed * 0.6f;
            _dockAlpha = Mathf.MoveTowards(_dockAlpha, target, dt * speed);
            _dockGroup.alpha = _dockAlpha;
        }

        private void UpdateDockEffects(float dt)
        {
            if (_counterPunch > 0f)
            {
                _counterPunch = Mathf.Max(0f, _counterPunch - dt * 2.8f);
                float k = _counterPunch * _counterPunch;
                _objCounter.rectTransform.localScale = Vector3.one * (1f + 0.45f * k);
                _objCounter.color = Color.Lerp(_counterBaseColor, Color.white, k);
            }

            if (_objBoxRect.localScale.x > 1.001f && !_dockLocked)
                _objBoxRect.localScale = Vector3.one * Mathf.MoveTowards(_objBoxRect.localScale.x, 1f, dt * 2.2f);

            for (int i = 0; i < MaxChecklist; i++)
            {
                ListRow row = _checklist[i];
                if (row.Pop <= 0f) continue;
                row.Pop = Mathf.Max(0f, row.Pop - dt * 3f);
                float k = row.Pop * row.Pop;
                row.Box.rectTransform.localScale = Vector3.one * (1f + 0.7f * k);
            }

            if (_highlightTimer > 0f)
            {
                _highlightTimer = Mathf.Max(0f, _highlightTimer - dt);
                float a = _highlightTimer / _highlightDuration;
                _objHighlight.color = WithAlpha(_highlightColor, 0.34f * a * a);
            }
            else if (_objHighlight.color.a > 0f)
            {
                _objHighlight.color = WithAlpha(_highlightColor, 0f);
            }
        }

        private void UpdateToasts(float dt, bool blocked)
        {
            const float inDur = 0.28f;
            const float hold = 3.2f;
            const float outDur = 0.55f;

            foreach (var t in _toasts)
            {
                if (!t.Active) continue;
                if (!blocked) t.Age += dt;

                float alpha;
                float slide;
                if (t.Age < inDur)
                {
                    float k = EaseOutCubic(t.Age / inDur);
                    alpha = k;
                    slide = Mathf.Lerp(-22f, 0f, k);
                }
                else if (t.Age < hold)
                {
                    alpha = 1f;
                    slide = 0f;
                }
                else
                {
                    float k = Mathf.Clamp01((t.Age - hold) / outDur);
                    alpha = 1f - k;
                    slide = Mathf.Lerp(0f, -10f, k);
                    if (k >= 1f)
                    {
                        t.Active = false;
                        t.Go.SetActive(false);
                        continue;
                    }
                }

                t.Group.alpha = alpha;
                t.Inner.anchoredPosition = new Vector2(slide, 0f);
            }

            float dockH = _dockRect.rect.height;
            float targetY = _dockTopLeftOffset.y - (_dockAlpha > 0.08f ? dockH + 18f : 0f);
            _toastY = Mathf.Lerp(_toastY, targetY, 1f - Mathf.Exp(-dt * 12f));
            _toastRoot.anchoredPosition = new Vector2(_dockTopLeftOffset.x + 3f, _toastY);
        }

        private void UpdateRipple(float dt)
        {
            if (_rippleTime < 0f) return;

            const float duration = 0.75f;
            _rippleTime += dt;
            float t = Mathf.Clamp01(_rippleTime / duration);
            float ease = EaseOutCubic(t);
            float scale = Mathf.Lerp(0.35f, 3.4f, ease);
            _rippleRect.localScale = new Vector3(scale, scale, 1f);

            Color c = _rippleImage.color;
            c.a = Mathf.Lerp(0.26f, 0f, ease);
            _rippleImage.color = c;

            if (t >= 1f)
            {
                _rippleTime = -1f;
                _rippleRect.gameObject.SetActive(false);
            }
        }

        private void UpdateWaypoints(float dt, bool blocked)
        {
            if (_currentState == null || _waypointMode == QuestWaypointMode.Off || blocked)
            {
                _pulseK = 0f;
                HideWaypointViews(0);
                return;
            }

            if (_waypointPulseTimer > 0f)
            {
                _waypointPulseTimer = Mathf.Max(0f, _waypointPulseTimer - dt);
                if (_waypointPulseTimer <= 0f) _showSecondaryDuringPulse = false;
            }

            float pulseTarget = _waypointPulseTimer > 0f ? 1f : 0f;
            _pulseK = Mathf.MoveTowards(_pulseK, pulseTarget, dt * (pulseTarget > _pulseK ? 5f : 1.4f));
            if (_wpPop > 0f) _wpPop = Mathf.Max(0f, _wpPop - dt * 2.5f);

            float baseAlpha = _waypointMode == QuestWaypointMode.DimAlways ? _waypointDimAlpha : 0f;
            float primaryAlpha = Mathf.Lerp(baseAlpha, 1f, _pulseK);
            float secondaryAlpha = _showSecondaryDuringPulse ? 0.75f * _pulseK : 0f;
            float popScale = 1f + 0.35f * _wpPop * _wpPop;
            bool offscreen = _clampOffscreenWaypoints && _pulseK > 0.05f;

            Camera cam = Camera.main;
            if (cam == null || (primaryAlpha <= 0.005f && secondaryAlpha <= 0.005f))
            {
                HideWaypointViews(0);
                return;
            }

            GatherWaypointTargets(_currentState);

            int used = 0;
            for (int i = 0; i < _wpTargets.Count && used < MaxWaypoints; i++)
            {
                QuestWaypointTarget t = _wpTargets[i];
                float a = t.IsSecondary ? secondaryAlpha : primaryAlpha;
                UpdateSingleWaypoint(_wpViews[used], t, cam, a, _pulseK, offscreen && !t.IsSecondary, popScale);
                used++;
            }
            HideWaypointViews(used);
        }

        private void GatherWaypointTargets(QuestHUDState s)
        {
            _wpTargets.Clear();
            if (s.PrimaryWaypoint.HasTarget) _wpTargets.Add(s.PrimaryWaypoint);
            if (s.Waypoints != null)
            {
                foreach (var w in s.Waypoints)
                    if (w.HasTarget) _wpTargets.Add(w);
            }
            if (s.SecondaryWaypoint.HasTarget) _wpTargets.Add(s.SecondaryWaypoint);
        }

        private void HideWaypointViews(int fromIndex)
        {
            for (int i = fromIndex; i < MaxWaypoints; i++)
                _wpViews[i].Group.alpha = 0f;
        }

        private void UpdateSingleWaypoint(WaypointView view, QuestWaypointTarget target, Camera cam,
            float masterAlpha, float labelAlpha, bool allowOffscreen, float popScale)
        {
            if (!target.HasTarget || masterAlpha <= 0.005f)
            {
                view.Group.alpha = 0f;
                return;
            }

            Vector3 worldPos = target.WorldPosition;
            float distance = Vector3.Distance(cam.transform.position, worldPos);

            float proximityFade = Mathf.Clamp01((distance - _proximityHideDistance * 0.45f) / (_proximityHideDistance * 0.55f));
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
            bool hasLabel = !string.IsNullOrEmpty(target.Label);

            if (onScreen)
            {
                pos = new Vector2((vp.x - 0.5f) * rect.width, (vp.y - 0.5f) * rect.height);
                view.Diamond.gameObject.SetActive(true);
                view.Chevron.gameObject.SetActive(false);
                view.LabelText.gameObject.SetActive(hasLabel && labelAlpha > 0.01f);
            }
            else
            {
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
            view.DistanceText.color = Color.Lerp(c, Color.white, 0.4f);
            view.DistanceText.text = $"{Mathf.RoundToInt(distance)} m";
            if (hasLabel)
            {
                view.LabelText.text = target.Label;
                view.LabelText.alpha = 0.88f * labelAlpha;
            }

            view.Root.anchoredPosition = pos;
            view.Root.localScale = Vector3.one * popScale;
            view.Group.alpha = finalAlpha;
        }

        // =====================================================================
        // UI builder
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

            ResolveFonts();

            BuildRippleLayer();
            BuildWaypointsLayer();
            BuildDock();
            BuildToasts();
            BuildHero();

            _toastY = _dockTopLeftOffset.y;
        }

        private void BuildRippleLayer()
        {
            _rippleImage = CreateImage("SenseRipple", _rootRect, QuestHUDIconFactory.SoftRing, Color.clear);
            _rippleRect = _rippleImage.rectTransform;
            _rippleRect.anchorMin = _rippleRect.anchorMax = _rippleRect.pivot = new Vector2(0.5f, 0.5f);
            _rippleRect.sizeDelta = new Vector2(280f, 280f);
            _rippleImage.gameObject.SetActive(false);
        }

        private void BuildWaypointsLayer()
        {
            var layer = NewRect("WaypointsLayer", _rootRect);
            StretchFull(layer);
            for (int i = 0; i < MaxWaypoints; i++)
                _wpViews[i] = CreateWaypointView("Waypoint" + i, layer, 30f, 16f);
        }

        private WaypointView CreateWaypointView(string name, RectTransform parent, float diamondSize, float fontSize)
        {
            var rt = NewRect(name, parent);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(200f, 90f);

            var cg = rt.gameObject.AddComponent<CanvasGroup>();
            cg.alpha = 0f;
            cg.interactable = false;
            cg.blocksRaycasts = false;

            var diamond = CreateImage("Diamond", rt,
                _waypointDiamondOverride != null ? _waypointDiamondOverride : QuestHUDIconFactory.WaypointDiamond, Color.white);
            SetCenter(diamond.rectTransform, Vector2.zero, new Vector2(diamondSize, diamondSize));

            var chevron = CreateImage("Chevron", rt, QuestHUDIconFactory.OffscreenChevron, Color.white);
            SetCenter(chevron.rectTransform, Vector2.zero, new Vector2(26f, 26f));
            chevron.gameObject.SetActive(false);

            var dist = CreateText("Distance", rt, _bodyFont, fontSize, FontStyles.Bold, TextAlignmentOptions.Center);
            SetCenter(dist.rectTransform, new Vector2(0f, -diamondSize * 0.5f - 12f), new Vector2(140f, 24f));

            var lbl = CreateText("Label", rt, _titleFont, fontSize - 2f, FontStyles.Bold | FontStyles.UpperCase, TextAlignmentOptions.Center);
            lbl.characterSpacing = 3f;
            lbl.color = new Color(0.93f, 0.93f, 0.93f, 0.88f);
            SetCenter(lbl.rectTransform, new Vector2(0f, diamondSize * 0.5f + 12f), new Vector2(300f, 22f));

            return new WaypointView
            {
                Root = rt,
                Group = cg,
                Diamond = diamond,
                ChevronRect = chevron.rectTransform,
                Chevron = chevron,
                DistanceText = dist,
                LabelText = lbl
            };
        }

        private void BuildDock()
        {
            _dockRect = NewRect("QuestDock", _rootRect);
            _dockRect.anchorMin = _dockRect.anchorMax = _dockRect.pivot = new Vector2(0f, 1f);
            _dockRect.anchoredPosition = _dockTopLeftOffset;
            _dockRect.sizeDelta = new Vector2(640f, 120f);

            _dockGroup = _dockRect.gameObject.AddComponent<CanvasGroup>();
            _dockGroup.alpha = 0f;
            _dockGroup.interactable = false;
            _dockGroup.blocksRaycasts = false;

            var rootV = AddVLayout(_dockRect.gameObject, 10f);
            rootV.childForceExpandWidth = false;
            var fitter = _dockRect.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var backdrop = CreateImage("Backdrop", _dockRect, QuestHUDIconFactory.DockBackdrop, new Color(0f, 0f, 0f, BackdropAlpha));
            backdrop.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var bRt = backdrop.rectTransform;
            bRt.anchorMin = Vector2.zero;
            bRt.anchorMax = Vector2.one;
            bRt.offsetMin = new Vector2(-50f, -26f);
            bRt.offsetMax = new Vector2(40f, 24f);

            var slot = NewRect("PrimarySlot", _dockRect);
            var slotH = AddHLayout(slot.gameObject, 14f, TextAnchor.UpperLeft);
            slotH.childForceExpandHeight = true;

            _dockAccent = CreateImage("AccentBar", slot, QuestHUDIconFactory.SolidWhite, Color.white);
            var accentLe = _dockAccent.gameObject.AddComponent<LayoutElement>();
            accentLe.minWidth = 3f;
            accentLe.preferredWidth = 3f;
            accentLe.flexibleWidth = 0f;

            var col = NewRect("Column", slot);
            AddVLayout(col.gameObject, 5f);
            var colLe = col.gameObject.AddComponent<LayoutElement>();
            colLe.preferredWidth = 560f;

            // Quest name
            var tagRow = NewRect("TagRow", col);
            AddHLayout(tagRow.gameObject, 8f, TextAnchor.MiddleLeft);
            _dockIcon = CreateImage("Icon", tagRow, QuestHUDIconFactory.YantraSeal, Color.white);
            FixSize(_dockIcon, 18f, 18f);
            _dockTagText = CreateText("QuestName", tagRow, _titleFont, 16f, FontStyles.Bold | FontStyles.UpperCase, TextAlignmentOptions.Left);
            _dockTagText.characterSpacing = 5f;

            // Objective
            var objRow = NewRect("ObjectiveRow", col);
            AddHLayout(objRow.gameObject, 10f, TextAnchor.MiddleLeft);

            _objHighlight = CreateImage("Highlight", objRow, QuestHUDIconFactory.LineGradientRight, Color.clear);
            _objHighlight.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var hRt = _objHighlight.rectTransform;
            hRt.anchorMin = Vector2.zero;
            hRt.anchorMax = Vector2.one;
            hRt.offsetMin = new Vector2(-16f, -4f);
            hRt.offsetMax = new Vector2(60f, 4f);

            _objBox = CreateImage("CheckBox", objRow, QuestHUDIconFactory.CheckBoxEmpty, Color.white);
            FixSize(_objBox, 18f, 18f);
            _objBoxRect = _objBox.rectTransform;

            _objText = CreateText("Objective", objRow, _titleFont, 26f, FontStyles.Bold, TextAlignmentOptions.Left);

            _objStrikeImg = CreateImage("Strike", _objText.rectTransform, QuestHUDIconFactory.SolidWhite, Color.white);
            _objStrike = _objStrikeImg.rectTransform;
            _objStrike.anchorMin = _objStrike.anchorMax = new Vector2(0f, 0.5f);
            _objStrike.pivot = new Vector2(0f, 0.5f);
            _objStrike.anchoredPosition = new Vector2(0f, -1f);
            _objStrike.gameObject.SetActive(false);

            _objCounter = CreateText("Counter", objRow, _titleFont, 24f, FontStyles.Bold, TextAlignmentOptions.Left);

            // Sub objectives
            for (int i = 0; i < MaxChecklist; i++)
                _checklist[i] = CreateListRow("Check" + i, col, 15f, 19f, (int)RowIndent);
        }

        private ListRow CreateListRow(string name, RectTransform parent, float boxSize, float fontSize, int indent)
        {
            var rt = NewRect(name, parent);
            AddHLayout(rt.gameObject, 9f, TextAnchor.MiddleLeft, indent);

            var box = CreateImage("Box", rt, QuestHUDIconFactory.CheckBoxEmpty, Color.white);
            FixSize(box, boxSize, boxSize);
            var label = CreateText("Label", rt, _bodyFont, fontSize, FontStyles.Normal, TextAlignmentOptions.Left);
            var counter = CreateText("Counter", rt, _titleFont, fontSize - 1f, FontStyles.Bold, TextAlignmentOptions.Left);

            rt.gameObject.SetActive(false);
            return new ListRow { Go = rt.gameObject, Box = box, Label = label, Counter = counter };
        }

        private void BuildToasts()
        {
            _toastRoot = NewRect("Toasts", _rootRect);
            _toastRoot.anchorMin = _toastRoot.anchorMax = _toastRoot.pivot = new Vector2(0f, 1f);
            _toastRoot.anchoredPosition = _dockTopLeftOffset;
            _toastRoot.sizeDelta = new Vector2(560f, 100f);
            AddVLayout(_toastRoot.gameObject, 6f);
            var fit = _toastRoot.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            for (int i = 0; i < MaxToasts; i++)
            {
                var item = NewRect("Toast" + i, _toastRoot);
                var le = item.gameObject.AddComponent<LayoutElement>();
                le.preferredHeight = 28f;
                le.preferredWidth = 560f;
                var group = item.gameObject.AddComponent<CanvasGroup>();
                group.alpha = 0f;
                group.interactable = false;
                group.blocksRaycasts = false;

                var inner = NewRect("Inner", item);
                StretchFull(inner);
                AddHLayout(inner.gameObject, 9f, TextAnchor.MiddleLeft);

                var icon = CreateImage("Icon", inner, QuestHUDIconFactory.CheckBoxTicked, _emeraldColor);
                FixSize(icon, 16f, 16f);
                var text = CreateText("Text", inner, _bodyFont, 19f, FontStyles.Bold, TextAlignmentOptions.Left);
                text.color = new Color(0.96f, 0.96f, 0.94f, 0.96f);

                item.gameObject.SetActive(false);
                _toasts[i] = new Toast { Go = item.gameObject, Inner = inner, Group = group, Text = text };
            }
        }

        private void BuildHero()
        {
            _heroRect = NewRect("HeroBanner", _rootRect);
            _heroRect.anchorMin = _heroRect.anchorMax = _heroRect.pivot = new Vector2(0.5f, 0.5f);
            _heroRect.anchoredPosition = _heroCenterOffset;
            _heroRect.sizeDelta = new Vector2(1200f, 250f);

            _heroGroup = _heroRect.gameObject.AddComponent<CanvasGroup>();
            _heroGroup.alpha = 0f;
            _heroGroup.interactable = false;
            _heroGroup.blocksRaycasts = false;

            _heroBandImg = CreateImage("Band", _heroRect, QuestHUDIconFactory.BannerBand, new Color(0f, 0f, 0f, BandAlpha));
            _heroBand = _heroBandImg.rectTransform;
            SetCenter(_heroBand, new Vector2(0f, -10f), new Vector2(1320f, 270f));

            _heroGlow = CreateImage("Glow", _heroRect, QuestHUDIconFactory.SoftRing, Color.clear);
            _heroGlowRect = _heroGlow.rectTransform;
            SetTopCenter(_heroGlowRect, new Vector2(0f, -38f), new Vector2(150f, 150f), new Vector2(0.5f, 0.5f));

            _heroEmblem = CreateImage("Emblem", _heroRect, QuestHUDIconFactory.YantraSeal, Color.white);
            _heroEmblemRect = _heroEmblem.rectTransform;
            SetTopCenter(_heroEmblemRect, new Vector2(0f, -38f), new Vector2(58f, 58f), new Vector2(0.5f, 0.5f));

            var tagRow = NewRect("TagRow", _heroRect);
            SetTopCenter(tagRow, new Vector2(0f, -78f), new Vector2(760f, 28f), new Vector2(0.5f, 1f));

            _heroLineLImg = CreateImage("LineLeft", tagRow, QuestHUDIconFactory.LineGradientLeft, Color.white);
            _heroLineL = _heroLineLImg.rectTransform;
            _heroLineL.anchorMin = _heroLineL.anchorMax = new Vector2(0.5f, 0.5f);
            _heroLineL.pivot = new Vector2(1f, 0.5f);
            _heroLineL.sizeDelta = new Vector2(170f, 2f);

            _heroLineRImg = CreateImage("LineRight", tagRow, QuestHUDIconFactory.LineGradientRight, Color.white);
            _heroLineR = _heroLineRImg.rectTransform;
            _heroLineR.anchorMin = _heroLineR.anchorMax = new Vector2(0.5f, 0.5f);
            _heroLineR.pivot = new Vector2(0f, 0.5f);
            _heroLineR.sizeDelta = new Vector2(170f, 2f);

            _heroTagText = CreateText("Tag", tagRow, _titleFont, 19f, FontStyles.Bold | FontStyles.UpperCase, TextAlignmentOptions.Center);
            StretchFull(_heroTagText.rectTransform);

            _heroTitleText = CreateText("Title", _heroRect, _titleFont, 56f, FontStyles.Bold | FontStyles.UpperCase, TextAlignmentOptions.Center, 0.18f);
            SetTopCenter(_heroTitleText.rectTransform, new Vector2(0f, -108f), new Vector2(1160f, 66f), new Vector2(0.5f, 1f));

            _heroSubText = CreateText("Subtitle", _heroRect, _bodyFont, 23f, FontStyles.Normal, TextAlignmentOptions.Center);
            _heroSubText.color = new Color(0.92f, 0.92f, 0.92f, 1f);
            SetTopCenter(_heroSubText.rectTransform, new Vector2(0f, -182f), new Vector2(1100f, 34f), new Vector2(0.5f, 1f));

            _heroRect.gameObject.SetActive(false);
        }

        // =====================================================================
        // Builder helpers
        // =====================================================================

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static Image CreateImage(string name, Transform parent, Sprite sprite, Color color)
        {
            var rt = NewRect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private TextMeshProUGUI CreateText(string name, Transform parent, TMP_FontAsset font, float size,
            FontStyles style, TextAlignmentOptions align, float outline = 0.16f)
        {
            var rt = NewRect(name, parent);
            var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = string.Empty;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.alignment = align;
            tmp.color = Color.white;
            tmp.raycastTarget = false;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
            ApplyReadableMaterial(tmp, outline);
            return tmp;
        }

        private static void ApplyReadableMaterial(TextMeshProUGUI tmp, float outline)
        {
            if (tmp.font == null) return;
            Material mat = tmp.fontMaterial;
            if (mat == null) return;

            tmp.outlineWidth = outline;
            tmp.outlineColor = new Color(0f, 0f, 0f, 0.9f);
            if (mat.HasProperty(ShaderUtilities.ID_FaceDilate))
                mat.SetFloat(ShaderUtilities.ID_FaceDilate, 0.08f);
            mat.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            if (mat.HasProperty(ShaderUtilities.ID_UnderlayColor))
                mat.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0f, 0f, 0f, 0.85f));
            if (mat.HasProperty(ShaderUtilities.ID_UnderlayOffsetX))
                mat.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0f);
            if (mat.HasProperty(ShaderUtilities.ID_UnderlayOffsetY))
                mat.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.35f);
            if (mat.HasProperty(ShaderUtilities.ID_UnderlayDilate))
                mat.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.5f);
            if (mat.HasProperty(ShaderUtilities.ID_UnderlaySoftness))
                mat.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.6f);
            tmp.UpdateMeshPadding();
        }

        private static HorizontalLayoutGroup AddHLayout(GameObject go, float spacing, TextAnchor align, int padLeft = 0)
        {
            var h = go.AddComponent<HorizontalLayoutGroup>();
            h.childAlignment = align;
            h.spacing = spacing;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;
            h.padding = new RectOffset(padLeft, 0, 0, 0);
            return h;
        }

        private static VerticalLayoutGroup AddVLayout(GameObject go, float spacing)
        {
            var v = go.AddComponent<VerticalLayoutGroup>();
            v.childAlignment = TextAnchor.UpperLeft;
            v.spacing = spacing;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            return v;
        }

        private static void FixSize(Graphic g, float w, float h)
        {
            var le = g.gameObject.AddComponent<LayoutElement>();
            le.minWidth = w;
            le.preferredWidth = w;
            le.minHeight = h;
            le.preferredHeight = h;
            le.flexibleWidth = 0f;
            le.flexibleHeight = 0f;
        }

        private static void SetCenter(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private static void SetTopCenter(RectTransform rt, Vector2 pos, Vector2 size, Vector2 pivot)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private void SetDockOffset(float x)
        {
            if (_dockRect != null)
                _dockRect.anchoredPosition = _dockTopLeftOffset + new Vector2(x, 0f);
        }

        // =====================================================================
        // Helpers
        // =====================================================================

        private void ResolveFonts()
        {
            if (_titleFont != null && _bodyFont != null) return;

            TMP_FontAsset foundRegular = null;
            TMP_FontAsset foundBold = null;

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

            if (foundRegular == null || foundBold == null)
            {
                foreach (var f in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
                {
                    if (f == null || f.name.IndexOf("RSU", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                    if (f.name.IndexOf("Bold", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        if (foundBold == null) foundBold = f;
                    }
                    else if (foundRegular == null)
                    {
                        foundRegular = f;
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
            if (_playerCam != null && (_playerCam.IsCutsceneMode || _playerCam.IsLookLocked)) return true;

            // Cutscenes (taxi, ghost encounter) hide HUD children by setting their CanvasGroup alpha to 0
            if (_rootCanvasGroup != null && _rootCanvasGroup.alpha < 0.05f) return true;

            return !gameObject.activeInHierarchy;
        }

        private Sprite ResolveIconSprite(QuestHUDIconType type)
        {
            switch (type)
            {
                case QuestHUDIconType.YantraSeal: return _yantraIconOverride != null ? _yantraIconOverride : QuestHUDIconFactory.YantraSeal;
                case QuestHUDIconType.ClueEye: return _clueIconOverride != null ? _clueIconOverride : QuestHUDIconFactory.ClueEye;
                case QuestHUDIconType.CombatDanger: return _combatIconOverride != null ? _combatIconOverride : QuestHUDIconFactory.CombatDanger;
                default: return QuestHUDIconFactory.CheckDone;
            }
        }

        private Color GetThemeColor(QuestHUDTheme theme)
        {
            switch (theme)
            {
                case QuestHUDTheme.SideSky: return _skyColor;
                case QuestHUDTheme.CombatRed: return _redColor;
                case QuestHUDTheme.SuccessEmerald: return _emeraldColor;
                default: return _goldColor;
            }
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
        private static float EaseOutQuart(float t) => 1f - Mathf.Pow(1f - t, 4f);
        private static float EaseInCubic(float t) => t * t * t;

        private static float EaseInOutCubic(float t) =>
            t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
    }
}

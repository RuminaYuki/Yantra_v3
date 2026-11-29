using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Yantra.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// ข้ามวิดีโอของ FullscreenVideoPlayer ด้วยการกด ESC ค้าง (จอย = ปุ่ม B) แบบเดียวกับวิดีโอก่อนขึ้นรถ Taxi
// ใส่ไว้ object เดียวกับ FullscreenVideoPlayer แล้วปิด Allow Skip ของตัวนั้น (ไม่งั้นกด ESC ทีเดียวก็ข้าม)
// ระหว่างวิดีโอเปิดโหมดคัตซีนของกล้อง — PauseController จะไม่เปิดเมนู Pause ตอนกด ESC
[RequireComponent(typeof(FullscreenVideoPlayer))]
public class VideoHoldToSkip : MonoBehaviour
{
    [Tooltip("ต้องกด ESC (จอย = ปุ่ม B) ค้างกี่วินาทีถึงจะข้าม — ปล่อยก่อน วงจะค่อยๆ ถอยกลับ")]
    [SerializeField, Min(0.1f)] private float _holdToSkip = 1f;

    [Tooltip("รูปวงแหวนที่หมุนเต็มตอนกดค้าง (แนะนำ Assets/Ui/QTE/QTE_Ring) — เว้นว่าง = ไม่มีวง มีแค่ข้อความ")]
    [SerializeField] private Sprite _ringSprite;

    [SerializeField] private Color _ringColor = Color.white;

    [Tooltip("ขนาดวงแหวน (pixel ที่ความละเอียด 1920x1080)")]
    [SerializeField, Min(16f)] private float _ringSize = 56f;

    [Tooltip("ข้อความข้างวงแหวน — เว้นว่าง = ไม่มีข้อความ")]
    [SerializeField] private string _text = "กด ESC ค้างเพื่อข้าม";

    [Tooltip("ฟอนต์ข้อความ (ต้องมีภาษาไทย) — เว้นว่าง = ใช้ฟอนต์ default ของ TextMeshPro")]
    [SerializeField] private TMP_FontAsset _font;

    [SerializeField, Min(8f)] private float _fontSize = 26f;

    [Tooltip("วิดีโอเริ่ม / ผู้เล่นกดปุ่มอะไรก็ได้ ป้ายข้ามจะโผล่กี่วินาที แล้วค่อยจางหาย — กดค้างอยู่จะโชว์ตลอด")]
    [SerializeField, Min(0f)] private float _hintShowTime = 2.5f;

    [Tooltip("ต้องสูงกว่า Sorting Order ของ FullscreenVideoPlayer (32001) ป้ายจะได้อยู่บนวิดีโอ")]
    [SerializeField] private int _sortingOrder = 32002;

    private FullscreenVideoPlayer _video;
    private PlayerCameraController _camera;
    private bool _cutsceneSet;
    private bool _cutsceneWasActive;

    private Canvas _canvas;
    private CanvasGroup _group;
    private Image _ring;

    private bool _wasPlaying;
    private bool _started;     // ภาพวิดีโอขึ้นแล้ว (ก่อนหน้านั้นยังโหลดอยู่ จอยังเป็นเกม)
    private bool _skipped;
    private float _hold;
    private float _hintTimer;

    private void Awake()
    {
        _video = GetComponent<FullscreenVideoPlayer>();
        BuildHint();
    }

    private void OnEnable()
    {
        _video.Started += OnVideoStarted;
    }

    private void OnDisable()
    {
        _video.Started -= OnVideoStarted;
        End();
    }

    private void OnVideoStarted()
    {
        _started = true;
        _hintTimer = _hintShowTime;   // วิดีโอเริ่ม โชว์ป้ายให้รู้ว่าข้ามได้แป๊บนึง
    }

    private void Update()
    {
        bool playing = _video.IsPlaying;

        if (!playing)
        {
            if (_wasPlaying) End();
            _wasPlaying = false;
            return;
        }

        if (!_wasPlaying) Begin();
        _wasPlaying = true;

        SetCutsceneMode();   // ผู้เล่นอาจหาไม่เจอเฟรมแรก ลองทุกเฟรมจนเจอ
        UpdateHold();
    }

    private void Begin()
    {
        _skipped = false;
        _hold = 0f;
        if (_ring != null) _ring.fillAmount = 0f;
        _canvas.enabled = true;
    }

    private void End()
    {
        RestoreCutsceneMode();
        _started = false;
        _hold = 0f;
        _hintTimer = 0f;
        if (_group != null) _group.alpha = 0f;
        if (_canvas != null) _canvas.enabled = false;
    }

    // ---------- กดค้าง ----------

    private void UpdateHold()
    {
        float dt = Time.unscaledDeltaTime;
        bool canHold = _started && !_skipped && !IsMenuOpen();
        bool holding = canHold && SkipHeld();

        if (holding)
            _hold += dt;
        else
            _hold = Mathf.Max(0f, _hold - dt * 2f);   // ปล่อยแล้วถอยเร็วกว่าตอนเติม

        if (holding || AnyInputPressed())
            _hintTimer = _hintShowTime;
        else
            _hintTimer -= dt;

        float progress = Mathf.Clamp01(_hold / _holdToSkip);
        if (_ring != null) _ring.fillAmount = progress;

        // ป้ายโชว์เฉพาะตอนภาพวิดีโอขึ้นแล้ว / ข้ามแล้วหายไปพร้อมวิดีโอ
        float target = canHold && (_hintTimer > 0f || progress > 0f) ? 1f : 0f;
        _group.alpha = Mathf.MoveTowards(_group.alpha, target, dt * 4f);

        if (progress >= 1f && !_skipped)
        {
            _skipped = true;
            _video.Skip();
        }
    }

    private static bool IsMenuOpen()
    {
        UIManager ui = UIManager.Instance;
        return ui != null && ui.HasAnyOpen;
    }

    private static bool SkipHeld()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard keyboard = Keyboard.current;
        Gamepad gamepad = Gamepad.current;
        return (keyboard != null && keyboard.escapeKey.isPressed) ||
               (gamepad != null && gamepad.buttonEast.isPressed);
#else
        return Input.GetKey(KeyCode.Escape);
#endif
    }

    // กดอะไรก็ได้ = ผู้เล่นอยากทำอะไรสักอย่าง โชว์ป้ายบอกวิธีข้าม
    private static bool AnyInputPressed()
    {
#if ENABLE_INPUT_SYSTEM
        Mouse mouse = Mouse.current;
        Keyboard keyboard = Keyboard.current;
        Gamepad gamepad = Gamepad.current;
        return (mouse != null && mouse.leftButton.wasPressedThisFrame) ||
               (keyboard != null && keyboard.anyKey.wasPressedThisFrame) ||
               (gamepad != null && (gamepad.buttonSouth.wasPressedThisFrame || gamepad.startButton.wasPressedThisFrame));
#else
        return Input.anyKeyDown;
#endif
    }

    // ---------- กัน ESC เปิดเมนู Pause ----------

    private void SetCutsceneMode()
    {
        if (_cutsceneSet) return;

        if (_camera == null)
            _camera = FindFirstObjectByType<PlayerCameraController>();
        if (_camera == null) return;

        _cutsceneWasActive = _camera.IsCutsceneMode;
        _camera.IsCutsceneMode = true;
        _cutsceneSet = true;
    }

    private void RestoreCutsceneMode()
    {
        if (!_cutsceneSet) return;

        if (_camera != null)
            _camera.IsCutsceneMode = _cutsceneWasActive;
        _cutsceneSet = false;
    }

    // ---------- ป้าย "กด ESC ค้างเพื่อข้าม" มุมขวาล่าง ----------

    private void BuildHint()
    {
        var canvasGo = new GameObject("VideoSkipHint_Canvas", typeof(RectTransform));
        canvasGo.transform.SetParent(transform, false);

        _canvas = canvasGo.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = _sortingOrder;
        _canvas.enabled = false;

        // ขนาดเท่ากับป้ายของ Taxi ที่ทุกความละเอียด
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var root = new GameObject("SkipHint", typeof(RectTransform), typeof(CanvasGroup));
        root.transform.SetParent(canvasGo.transform, false);
        RectTransform rootRect = (RectTransform)root.transform;
        rootRect.anchorMin = new Vector2(1f, 0f);
        rootRect.anchorMax = new Vector2(1f, 0f);
        rootRect.pivot = new Vector2(1f, 0f);
        rootRect.anchoredPosition = new Vector2(-60f, 50f);
        rootRect.sizeDelta = new Vector2(_ringSize, _ringSize);

        _group = root.GetComponent<CanvasGroup>();
        _group.alpha = 0f;
        _group.interactable = false;
        _group.blocksRaycasts = false;

        if (_ringSprite != null)
        {
            // วงจางๆ ด้านหลัง ให้เห็นว่าต้องเติมให้เต็มวง
            Color backColor = _ringColor;
            backColor.a *= 0.25f;
            CreateRingImage(root.transform, "RingBack", backColor);

            _ring = CreateRingImage(root.transform, "RingFill", _ringColor);
            _ring.type = Image.Type.Filled;
            _ring.fillMethod = Image.FillMethod.Radial360;
            _ring.fillOrigin = (int)Image.Origin360.Top;
            _ring.fillClockwise = true;
            _ring.fillAmount = 0f;
        }

        if (!string.IsNullOrEmpty(_text))
        {
            var label = new GameObject("Label", typeof(RectTransform));
            label.transform.SetParent(root.transform, false);
            RectTransform labelRect = (RectTransform)label.transform;
            labelRect.anchorMin = new Vector2(0f, 0.5f);
            labelRect.anchorMax = new Vector2(0f, 0.5f);
            labelRect.pivot = new Vector2(1f, 0.5f);
            labelRect.anchoredPosition = new Vector2(_ringSprite != null ? -16f : 0f, 0f);
            labelRect.sizeDelta = new Vector2(600f, _ringSize);

            var text = label.AddComponent<TextMeshProUGUI>();
            if (_font != null) text.font = _font;
            text.text = _text;
            text.fontSize = _fontSize;
            text.color = Color.white;
            text.alignment = TextAlignmentOptions.MidlineRight;
            text.raycastTarget = false;
        }
    }

    private Image CreateRingImage(Transform parent, string name, Color color)
    {
        var ring = new GameObject(name, typeof(RectTransform), typeof(Image));
        ring.transform.SetParent(parent, false);
        RectTransform rect = (RectTransform)ring.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        Image image = ring.GetComponent<Image>();
        image.sprite = _ringSprite;
        image.color = color;
        image.preserveAspect = true;
        image.raycastTarget = false;
        return image;
    }
}

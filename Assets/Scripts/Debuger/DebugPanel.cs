using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.UI;
using Yantra.UI;

// หน้า Debug แบบโปรแกรมโกงเกม
//  - พิมพ์รหัสลับระหว่างเล่น = ปลดล็อกจนปิดเกม (ไม่จำ — เข้าเกมใหม่ต้องพิมพ์ใหม่) แล้วเปิดหน้าใหญ่
//  - หน้าใหญ่: หมวดด้านซ้าย ตั้งปุ่มลัดได้ทุกฟังก์ชัน ติ๊ก QUICK = ไปโชว์ในแถบย่อ + หน้า Settings ปรับ layout
//  - ย่อแล้ว: แถบชิดขอบจอ (ค่าเริ่มขวา) โชว์ชื่อ ปุ่มลัด และ ON / OFF — กดปิดได้
//  - Free mouse (F11): ปลดเมาส์ระหว่างเล่น กดแถวในแถบย่อ / ลากหัวแถบย้ายที่ได้ (ใช้ได้หลังพิมพ์รหัสแล้วเท่านั้น)
// UI สร้างจากโค้ดทั้งหมด (DebugMenuView) — รายการฟังก์ชันอยู่ใน DebugMenuEntries
public class DebugPanel : MonoBehaviour
{
    public const string MenuKeyId = "sys.menu";
    public const string QuickKeyId = "sys.quick";
    public const string MouseKeyId = "sys.mouse";

    [Tooltip("พิมพ์ตัวอักษรนี้เรียงกันระหว่างเล่น — ครั้งแรกปลดล็อก + เปิดหน้าใหญ่ (ไม่สนตัวพิมพ์เล็ก/ใหญ่)")]
    [SerializeField] private string _secretCode = "debug";

    [Tooltip("ไม่ติ๊ก = build ไม่มีหน้า Debug (ใน Editor ยังใช้ได้) — เอาติ๊กออกก่อนส่งเกมเวอร์ชันสุดท้าย")]
    [SerializeField] private bool _enabledInBuild = true;

    [Tooltip("ตอนเปิดหน้าใหญ่: ปลดเมาส์ หยุดหมุนกล้อง ล็อกการเดิน — ปิดแล้วคืนค่าเดิม")]
    [SerializeField] private bool _lockPlayer = true;

    [Header("หน้าตา")]
    [Tooltip("ว่าง = หาบนตัวเอง")]
    [SerializeField] private DebugMenuEntries _entries;
    [SerializeField] private TMP_FontAsset _font;
    [SerializeField] private TMP_FontAsset _fontBold;
    [SerializeField] private int _sortingOrder = 1000;

    [Header("ปุ่มลัดเริ่มต้น (เปลี่ยนเองได้ในหน้า Settings)")]
    [SerializeField] private Key _menuKey = Key.F1;
    [SerializeField] private Key _quickKey = Key.F2;
    [SerializeField] private Key _mouseKey = Key.F11;

    [Tooltip("ปิดปุ่มพวกนี้ระหว่าง Free mouse — คลิกแถบย่อแล้วจะได้ไม่ต่อย / ยิงไปด้วย")]
    [SerializeField] private string[] _blockedWhileFreeMouse = { "Attack", "Aim", "Shot", "Spell", "Block", "Effect", "DrawYant" };

    // ไม่จำลงเครื่อง — อยู่จนปิดเกม (เปลี่ยนฉากยังอยู่)
    private static bool s_unlocked;
    private static bool s_quickVisible = true;

    // Domain Reload ปิดอยู่ — ค่า static ค้างข้ามการกด Play ใน Editor ต้องล้างเอง
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        s_unlocked = false;
        s_quickVisible = true;
    }

    private DebugMenuSettings _settings;
    private List<DebugEntry> _list = new List<DebugEntry>();
    private DebugMenuView _view;

    private string _bindingId;
    private int _bindStartFrame;
    private int _escapeUsedFrame = -1;

    private string _typed = "";
    private bool _open;

    private PlayerCameraController _camera;
    private bool _cameraWasPaused;
    private BaseLocomotion _locomotion;

    private PauseController _pause;
    private bool _pauseWasEnabled;
    private int _restorePauseFrame = -1;   // -1 = ไม่ต้องคืน

    private Keyboard _keyboard;

    private bool _freeMouse;
    private PlayerCameraController _mouseCamera;
    private readonly List<InputAction> _blockedActions = new List<InputAction>();
    private readonly List<InputAction> _actionScratch = new List<InputAction>();
    private float _nextActionBlock;

    public bool IsOpen => _open;
    public bool IsUnlocked => s_unlocked && _settings != null;
    public bool FreeMouse => _freeMouse;
    public bool QuickVisible => s_quickVisible;
    public DebugMenuSettings Settings => _settings;
    public IReadOnlyList<DebugEntry> Entries => _list;
    public string BindingId => _bindingId;
    public string SecretCode => _secretCode;
    public Key DefaultMenuKey => _menuKey;
    public Key DefaultQuickKey => _quickKey;
    public Key DefaultMouseKey => _mouseKey;
    public Key MenuKey => KeyOf(MenuKeyId, _menuKey);
    public Key QuickKey => KeyOf(QuickKeyId, _quickKey);
    public Key MouseKey => KeyOf(MouseKeyId, _mouseKey);

    public bool QuickShouldShow => IsUnlocked && s_quickVisible && !_open && !IsGameScreenOpen() && !IsGamePaused();

    private void Awake()
    {
        if (!Application.isEditor && !_enabledInBuild)
        {
            gameObject.SetActive(false);
            return;
        }

        _settings = DebugMenuSettings.Load();

        if (_entries == null)
            _entries = GetComponent<DebugMenuEntries>();
        if (_entries != null)
            _list = _entries.Build();
        else
            Debug.LogWarning("[DebugMenu] ไม่มี DebugMenuEntries — หน้า Debug จะว่าง", this);

        ApplySavedValues();

        _view = new DebugMenuView(this, _font, _fontBold);
        _view.Build(transform, _sortingOrder);
    }

    private void Update()
    {
        // คีย์บอร์ดเปลี่ยนตัวได้ (ถอด/เสียบใหม่) — ผูก event ใหม่ทุกครั้งที่เปลี่ยน
        Keyboard keyboard = Keyboard.current;
        if (keyboard != _keyboard)
        {
            if (_keyboard != null)
                _keyboard.onTextInput -= OnTextInput;
            _keyboard = keyboard;
            if (_keyboard != null)
                _keyboard.onTextInput += OnTextInput;
        }

        if (keyboard != null && IsUnlocked)
        {
            if (_bindingId != null)
                UpdateBinding(keyboard);
            else
                UpdateHotkeys(keyboard);
        }

        if (_open && keyboard != null && keyboard.escapeKey.wasPressedThisFrame && _escapeUsedFrame != Time.frameCount)
            Close();

        // หน้า UI ของเกมเปิดขึ้นมา (Game Over / Tutorial / Loading) — หลีกทางให้
        if (_open && IsGameScreenOpen())
            Close();

        // คืน PauseController หลังปิดไป 1 เฟรม — ESC ของเฟรมที่ปิดจะได้ไม่ไปเปิด Pause ต่อ
        if (_restorePauseFrame >= 0 && Time.frameCount > _restorePauseFrame)
            RestorePause();

        if (_freeMouse)
            KeepMouseFree();

        _view?.Tick();
    }

    private void OnDisable()
    {
        if (_keyboard != null)
            _keyboard.onTextInput -= OnTextInput;
        _keyboard = null;
        SetFreeMouse(false);
        SetOpen(false);
        RestorePause();
    }

    // ================================================================ เปิด / ปิด

    public void Open() => SetOpen(true);
    public void Close() => SetOpen(false);
    public void Toggle() => SetOpen(!_open);

    private void SetOpen(bool open)
    {
        if (open && !IsUnlocked)
            return;
        if (_open == open)
            return;
        _open = open;
        _bindingId = null;

        if (open)
        {
            EnsureEventSystem();
            BlockPause();
        }
        else
        {
            _restorePauseFrame = Time.frameCount;
        }

        if (_lockPlayer)
        {
            if (open)
                LockPlayer();
            else
                UnlockPlayer();
        }
        _view?.RequestRefresh();
    }

    public void Lock()
    {
        SetFreeMouse(false);
        SetOpen(false);
        s_unlocked = false;
        Debug.Log("[DebugMenu] ล็อกหน้า Debug แล้ว — พิมพ์รหัสใหม่เพื่อเปิด", this);
    }

    // จำตัวอักษรล่าสุดเท่าความยาวรหัส ถ้าตรงกัน = ปลดล็อก (ครั้งแรก) / เปิด-ปิดหน้าใหญ่
    private void OnTextInput(char c)
    {
        if (_bindingId != null || char.IsControl(c) || string.IsNullOrEmpty(_secretCode))
        {
            _typed = "";
            return;
        }

        _typed += char.ToLowerInvariant(c);
        if (_typed.Length > _secretCode.Length)
            _typed = _typed.Substring(_typed.Length - _secretCode.Length);

        if (_typed != _secretCode.ToLowerInvariant())
            return;

        _typed = "";
        if (!IsUnlocked)
        {
            s_unlocked = true;
            s_quickVisible = true;
            SetOpen(true);
            ShowToast("Debug unlocked", $"{DebugUIKit.KeyName(MenuKey)} menu   {DebugUIKit.KeyName(QuickKey)} quick panel", true);
        }
        else
        {
            SetOpen(!_open);
        }
    }

    // ================================================================ ปุ่มลัด

    public Key KeyOf(DebugEntry e) => _settings.GetKey(e.Id, e.DefaultKey);
    public Key KeyOf(string id, Key fallback) => _settings != null ? _settings.GetKey(id, fallback) : fallback;

    private void UpdateHotkeys(Keyboard keyboard)
    {
        if (Pressed(keyboard, MenuKey))
        {
            SetOpen(!_open);
            return;
        }

        if (Pressed(keyboard, QuickKey))
        {
            SetQuickVisible(!s_quickVisible);
            ShowToast("Quick panel", s_quickVisible ? "ON" : "OFF", s_quickVisible);
            return;
        }

        if (Pressed(keyboard, MouseKey))
        {
            SetFreeMouse(!_freeMouse);
            ShowToast("Free mouse", _freeMouse ? "ON" : "OFF", _freeMouse);
            return;
        }

        if (IsGameScreenOpen() || IsGamePaused())
            return;

        foreach (DebugEntry e in _list)
        {
            if (e.IsVisible && Pressed(keyboard, KeyOf(e)))
            {
                Trigger(e);
                return;
            }
        }
    }

    private static bool Pressed(Keyboard keyboard, Key key)
    {
        if (key == Key.None || key == Key.IMESelected)
            return false;
        KeyControl control = keyboard[key];
        return control != null && control.wasPressedThisFrame;
    }

    public void BeginBind(string id)
    {
        _bindingId = id;
        _bindStartFrame = Time.frameCount;
        _typed = "";
    }

    // รอปุ่มที่จะใช้ — Esc = ยกเลิก, Backspace / Delete = ล้างปุ่ม
    private void UpdateBinding(Keyboard keyboard)
    {
        if (Time.frameCount == _bindStartFrame)
            return;

        if (keyboard.escapeKey.wasPressedThisFrame)
        {
            _escapeUsedFrame = Time.frameCount;
            _bindingId = null;
            _view?.RequestRefresh();
            return;
        }

        if (keyboard.backspaceKey.wasPressedThisFrame || keyboard.deleteKey.wasPressedThisFrame)
        {
            AssignKey(_bindingId, Key.None);
            return;
        }

        foreach (KeyControl control in keyboard.allKeys)
        {
            if (control == null || !control.wasPressedThisFrame)
                continue;
            Key key = control.keyCode;
            if (key == Key.None || key == Key.IMESelected)
                continue;
            AssignKey(_bindingId, key);
            return;
        }
    }

    // ปุ่มเดียวใช้ได้ฟังก์ชันเดียว — ใครใช้ปุ่มนี้อยู่จะถูกล้างออก
    private void AssignKey(string id, Key key)
    {
        if (key != Key.None)
        {
            if (id != MenuKeyId && MenuKey == key) _settings.SetKey(MenuKeyId, Key.None);
            if (id != QuickKeyId && QuickKey == key) _settings.SetKey(QuickKeyId, Key.None);
            if (id != MouseKeyId && MouseKey == key) _settings.SetKey(MouseKeyId, Key.None);
            foreach (DebugEntry e in _list)
                if (e.Id != id && KeyOf(e) == key)
                    _settings.SetKey(e.Id, Key.None);
        }

        _settings.SetKey(id, key);
        _settings.Save();
        _bindingId = null;
        _view?.MarkQuickDirty();
    }

    public void ResetKeys()
    {
        _settings.keys.Clear();
        _settings.Save();
        _bindingId = null;
        _view?.MarkQuickDirty();
        ShowToast("Hotkeys", "RESET", true);
    }

    // ================================================================ ใช้ฟังก์ชัน / ค่าตั้ง

    public void Trigger(DebugEntry e)
    {
        if (e == null || !e.IsVisible)
            return;

        e.Trigger();
        _view?.Flash(e);

        if (_settings.toasts)
        {
            if (e.IsToggle)
                ShowToast(e.Label, e.IsOn ? "ON" : "OFF", e.IsOn);
            else
                ShowToast(e.Label, null, true);
        }
    }

    public bool IsPinned(DebugEntry e) => _settings.GetPinned(e.Id, e.DefaultPinned);

    public void SetPinned(DebugEntry e, bool pinned)
    {
        _settings.SetPinned(e.Id, pinned);
        _settings.Save();
        _view?.MarkQuickDirty();
    }

    public void SetQuickVisible(bool visible)
    {
        s_quickVisible = visible;
        if (!visible)
            SetFreeMouse(false);
        _view?.RequestRefresh();
    }

    // ================================================================ Free mouse

    public void SetFreeMouse(bool on)
    {
        if (on && !IsUnlocked)
            return;
        if (_freeMouse == on)
            return;
        _freeMouse = on;

        if (on)
        {
            s_quickVisible = true;
            EnsureEventSystem();
            _mouseCamera = FindAnyObjectByType<PlayerCameraController>();
            _nextActionBlock = 0f;
            KeepMouseFree();
        }
        else
        {
            RestoreActions();
            // หน้าใหญ่ / หน้า UI ของเกม / Pause ยังใช้เมาส์อยู่ — ปล่อยให้เขาคืนกล้องเอง
            if (_mouseCamera != null && !_open && !IsGameScreenOpen() && !IsGamePaused())
                _mouseCamera.IsPaused = false;
            _mouseCamera = null;
        }
        _view?.RequestRefresh();
    }

    private void KeepMouseFree()
    {
        if (_mouseCamera == null)
            _mouseCamera = FindAnyObjectByType<PlayerCameraController>();
        if (_mouseCamera != null && !_mouseCamera.IsPaused)
            _mouseCamera.IsPaused = true;

        // ระบบอื่น (เช่น ลงจากมอไซค์) อาจเปิดปุ่มคืน — ปิดซ้ำทุก 0.25 วิ
        if (Time.unscaledTime < _nextActionBlock)
            return;
        _nextActionBlock = Time.unscaledTime + 0.25f;

        _actionScratch.Clear();
        InputSystem.ListEnabledActions(_actionScratch);
        foreach (InputAction action in _actionScratch)
        {
            if (action.actionMap == null || action.actionMap.name != "Player" ||
                System.Array.IndexOf(_blockedWhileFreeMouse, action.name) < 0)
                continue;
            action.Disable();
            if (!_blockedActions.Contains(action))
                _blockedActions.Add(action);
        }
    }

    private void RestoreActions()
    {
        foreach (InputAction action in _blockedActions)
        {
            try { action?.Enable(); }
            catch (System.Exception) { }
        }
        _blockedActions.Clear();
    }

    public void SetSliderValue(DebugSlider slider, float value)
    {
        slider.Set?.Invoke(value);
        if (!string.IsNullOrEmpty(slider.Id))
        {
            _settings.SetValue(slider.Id, value);
            _settings.Save();
        }
    }

    public void SaveSettings()
    {
        _settings.Save();
        _view?.ApplyLayout();
        _view?.RequestRefresh();
    }

    public void ShowToast(string label, string state, bool positive)
    {
        if (_view != null && (_settings == null || _settings.toasts || label == "Debug unlocked"))
            _view.ShowToast(label, state, positive);
    }

    // DebugSecretUnlock เรียกตอนพิมพ์รหัสลับในหน้าใหญ่ถูก
    public void OnSecretUnlocked(string what)
    {
        _view?.SelectCategory(DebugMenuEntries.Secret);
        _view?.ShowToast("Secret unlocked", what, true);
    }

    // ค่าปรับที่เคยตั้งไว้ (เช่น ตัวคูณความเร็ว) — ใส่กลับตอนเริ่ม
    private void ApplySavedValues()
    {
        foreach (DebugEntry e in _list)
        {
            if (e.Sliders == null) continue;
            foreach (DebugSlider s in e.Sliders)
                if (s != null && !string.IsNullOrEmpty(s.Id) && _settings.TryGetValue(s.Id, out float v))
                    s.Set?.Invoke(v);
        }
    }

    // ================================================================ ผู้เล่น / Pause / ระบบ UI

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null)
            return;
        var go = new GameObject("EventSystem (Debug)", typeof(EventSystem), typeof(InputSystemUIInputModule));
        DontDestroyOnLoad(go);
    }

    // ปิด PauseController ไว้ระหว่างหน้าใหญ่เปิด — ESC จะได้ไม่เปิดเมนู Pause
    private void BlockPause()
    {
        _restorePauseFrame = -1;
        if (_pause != null)
            return;

        _pause = PauseController.Instance;
        if (_pause == null)
            return;

        _pauseWasEnabled = _pause.enabled;
        _pause.enabled = false;
    }

    private void RestorePause()
    {
        _restorePauseFrame = -1;
        if (_pause != null)
            _pause.enabled = _pauseWasEnabled;
        _pause = null;
    }

    private static bool IsGameScreenOpen()
    {
        UIManager ui = UIManager.Instance;
        return ui != null && ui.HasAnyOpen;
    }

    private static bool IsGamePaused()
    {
        PauseController pause = PauseController.Instance;
        return pause != null && pause.IsPaused;
    }

    private void LockPlayer()
    {
        _camera = FindFirstObjectByType<PlayerCameraController>();
        if (_camera != null)
        {
            _cameraWasPaused = _camera.IsPaused;
            _camera.IsPaused = true;   // ปลดเมาส์ + หยุดหมุนกล้อง
        }

        _locomotion = PlayerLookup.Find<PlayerLocomotion>();
        if (_locomotion != null)
            _locomotion.LockLocomotion(this);
    }

    private void UnlockPlayer()
    {
        // หน้าอื่น (Game Over / Tutorial) เปิดอยู่ = ปล่อยกล้องไว้ให้หน้านั้นคืนเอง
        if (_camera != null && !IsGameScreenOpen())
            _camera.IsPaused = _cameraWasPaused || _freeMouse;
        if (_locomotion != null)
            _locomotion.UnlockLocomotion(this);

        _camera = null;
        _locomotion = null;
    }
}

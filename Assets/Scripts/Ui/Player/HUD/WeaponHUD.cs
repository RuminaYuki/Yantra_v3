using TMPro;
using UnityEngine;
using UnityEngine.UI;

// HUD ปืนแบบ RE4 — กระสุนในปืน / กระสุนทั้งหมดในกระเป๋า, วงบรรจุหลังยิง
// ปืนใส่ได้ทีละนัด: เลขซ้าย 1 = บรรจุแล้วยิงได้ / 0 = ยิงแล้วยังไม่รีโหลด หรือกระสุนหมด
// สถานะรีโหลดอ่านจาก Flag ของ state machine (เช่น MushReload_Flag) — HUD ไม่ได้นับเอง
// เก็บปืน = สลับเป็นรูปหมัดแป๊บนึงแล้วจางหาย
public class WeaponHUD : MonoBehaviour
{
    [Header("ข้อมูล (เว้นว่าง = หาเอง)")]
    [SerializeField] private GunController _gun;
    [SerializeField] private PlayerInventory _inventory;
    [Tooltip("ItemData ของกระสุน — ตัวเดียวกับ Item Bullet ใน GunController")]
    [SerializeField] private ItemData _bulletItem;
    [Tooltip("Object ปืนที่โดนเปิด/ปิดตอนชัก/เก็บปืน (เช่น R_GUN)\nเว้นว่าง = ดูว่า GunController เปิดอยู่ไหม")]
    [SerializeField] private GameObject _heldObject;
    [Tooltip("ถ้าลากใส่ช่องบนไม่ได้ (อยู่คนละ Prefab) ใส่ชื่อแทน โค้ดจะหาใต้ GunController ให้ตอนเริ่มเกม")]
    [SerializeField] private string _heldObjectName = "R_GUN";
    [Tooltip("กระสุนในกระเป๋าเหลือเท่านี้หรือน้อยกว่า = สีเตือน")]
    [SerializeField, Min(0)] private int _lowAmmo = 3;

    [Header("รีโหลด (Flag จาก State Machine)")]
    [Tooltip("Flag ที่ state machine ใช้เรื่องรีโหลด เช่น MushReload_Flag\nเว้นว่าง = เลขซ้ายเป็น 1 ตลอดที่มีกระสุน")]
    [SerializeField] private FlagSO _reloadFlag;
    [Tooltip("ติ๊ก = Flag เป็น true แปลว่าบรรจุแล้ว ยิงได้\nไม่ติ๊ก = Flag เป็น true แปลว่ายิงไปแล้ว ต้องรีโหลด\nยิงแล้วเลขซ้ายไม่เป็น 0 → สลับช่องนี้")]
    [SerializeField] private bool _flagTrueMeansLoaded = true;
    [Tooltip("StateFlags ที่มี Flag นี้ (ตัวผู้เล่น) — เว้นว่าง = หาให้เอง")]
    [SerializeField] private StateFlagsAccess _stateFlags;

    [Header("UI")]
    [SerializeField] private CanvasGroup _group;
    [Tooltip("Image แบบ Filled / Radial 360 — เต็มวง = มีกระสุนในปืน / ว่าง = ยังไม่ได้บรรจุ")]
    [SerializeField] private Image _ammoRing;
    [Tooltip("Image แบบ Filled / Radial 360 — วงที่วิ่งเติมตอนบรรจุหลังยิง (ใส่หรือไม่ใส่ก็ได้)")]
    [SerializeField] private Image _readyRing;
    [SerializeField] private Image _weaponIcon;
    [Tooltip("เลขซ้าย — กระสุนในปืน (0 หรือ 1)")]
    [SerializeField] private TMP_Text _ammoText;
    [Tooltip("เลขขวา — กระสุนทั้งหมดในกระเป๋า ขึ้นเป็น /12")]
    [SerializeField] private TMP_Text _capacityText;
    [Tooltip("ขึ้นคำว่า SPECIAL ตอนเปลี่ยนโหมดปืน (ใส่หรือไม่ใส่ก็ได้)")]
    [SerializeField] private TMP_Text _modeText;

    [Header("ตอนเก็บปืน")]
    [Tooltip("รูปหมัด — เว้นว่าง = จางหายเฉยๆ ไม่สลับรูป")]
    [SerializeField] private Sprite _fistIcon;
    [Tooltip("โชว์รูปหมัดค้างไว้กี่วินาทีก่อนจางหาย")]
    [SerializeField, Min(0f)] private float _fistShowTime = 1f;

    [Header("สี")]
    [SerializeField] private Color _normalColor = new Color(0.45f, 0.85f, 0.5f);
    [SerializeField] private Color _lowColor = new Color(1f, 0.65f, 0.2f);
    [SerializeField] private Color _emptyColor = new Color(0.9f, 0.25f, 0.2f);
    [SerializeField] private Color _specialColor = new Color(0.75f, 0.5f, 1f);
    [SerializeField] private Color _textColor = Color.white;

    [Header("จังหวะ")]
    [Tooltip("0 = โชว์ตลอดที่ถือปืน / มากกว่า 0 = ไม่ได้ยิงนานเท่านี้วินาทีแล้วค่อยๆ จางไป")]
    [SerializeField, Min(0f)] private float _hideAfterIdle = 0f;
    [SerializeField, Min(0.1f)] private float _fadeSpeed = 4f;
    [SerializeField, Min(1f)] private float _punchScale = 1.3f;
    [SerializeField, Min(0.01f)] private float _punchTime = 0.18f;

    private int _loaded = -1;
    private int _reserve = -1;
    private float _shownFill;
    private float _punchTimer;
    private float _lastActivity = -999f;
    private float _holsterTime = -999f;
    private float _ammoAlpha;
    private bool _wasHolding;
    private Sprite _gunIcon;
    private Color _capacityColor = Color.white;

    // ซ่อนตั้งแต่ Awake — ระบบอื่นที่จำค่า alpha ตอน Start (เช่น Taxi ซ่อน HUD) จะได้ 0 ไม่ใช่ 1 จาก prefab
    private void Awake()
    {
        if (_group != null) _group.alpha = 0f;
    }

    private void Start()
    {
        SetGunComponents();

        if (_heldObject == null)
            Debug.LogWarning($"[WeaponHUD] หา '{_heldObjectName}' ใต้ {(_gun != null ? _gun.name : "ปืน")} ไม่เจอ — HUD จะดูจาก GunController แทน", this);
        if (_reloadFlag != null && _stateFlags == null)
            Debug.LogWarning($"[WeaponHUD] หา StateFlags ที่มี '{_reloadFlag.name}' ไม่เจอ — ลากตัวผู้เล่นใส่ช่อง State Flags เอง", this);
        if (_weaponIcon != null) _gunIcon = _weaponIcon.sprite;
        if (_capacityText != null) _capacityColor = _capacityText.color;
        _wasHolding = IsHolding();
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;   // ยังขยับตอน HitStop
        float now = Time.unscaledTime;

        int reserve = ReadCount();

        if (reserve != _reserve)
        {
            if (_reserve >= 0) _lastActivity = now;
            _reserve = reserve;
            if (_capacityText != null) _capacityText.text = "/" + reserve;
        }

        // ยิงแล้วเป็น 0 ค้างจนกว่า state machine จะตั้ง Flag ว่ารีโหลดแล้ว
        int loaded = reserve > 0 && IsChambered() ? 1 : 0;

        if (loaded != _loaded)
        {
            if (_loaded >= 0)
            {
                _punchTimer = _punchTime;
                _lastActivity = now;
            }
            _loaded = loaded;
            if (_ammoText != null) _ammoText.text = loaded.ToString();
        }

        bool holding = IsHolding();
        if (holding != _wasHolding)
        {
            if (!holding) _holsterTime = now;
            else _lastActivity = now;
            _wasHolding = holding;
        }

        // ตัวกรอบ HUD: ถือปืน = โชว์ / เพิ่งเก็บ = โชว์รูปหมัดแป๊บนึง / นอกนั้นจางหาย
        bool awake = _hideAfterIdle <= 0f || now - _lastActivity < _hideAfterIdle;
        bool showFist = !holding && _fistIcon != null && now - _holsterTime < _fistShowTime;
        float groupTarget = (holding && awake) || showFist ? 1f : 0f;
        if (_group != null) _group.alpha = Mathf.MoveTowards(_group.alpha, groupTarget, _fadeSpeed * dt);

        // วงกับตัวเลขหายก่อนทันทีที่เก็บปืน หมัดไม่มีกระสุนให้นับ
        _ammoAlpha = Mathf.MoveTowards(_ammoAlpha, holding ? 1f : 0f, _fadeSpeed * 2f * dt);

        if (_weaponIcon != null)
        {
            bool fist = !holding && _fistIcon != null;
            _weaponIcon.sprite = fist ? _fistIcon : _gunIcon;
            _weaponIcon.color = !fist && reserve <= 0 ? new Color(1f, 1f, 1f, 0.45f) : Color.white;
        }

        bool special = _gun != null && _gun.GetGunMode() == GunController.GunMode.Special;
        Color ringColor = special ? _specialColor : reserve <= 0 ? _emptyColor : reserve <= _lowAmmo ? _lowColor : _normalColor;

        _shownFill = Mathf.MoveTowards(_shownFill, loaded, 4f * dt);
        if (_ammoRing != null)
        {
            _ammoRing.fillAmount = _shownFill;
            _ammoRing.color = WithAlpha(ringColor, _ammoAlpha);
        }

        if (_readyRing != null)
        {
            _readyRing.fillAmount = _shownFill;
            _readyRing.color = WithAlpha(ringColor, 0.35f * _ammoAlpha);
        }

        if (_ammoText != null)
        {
            Color textColor = loaded > 0 ? _textColor : _emptyColor;
            _ammoText.color = WithAlpha(textColor, _ammoAlpha);
            _punchTimer = Mathf.Max(0f, _punchTimer - dt);
            float t = _punchTimer / _punchTime;
            _ammoText.transform.localScale = Vector3.one * Mathf.Lerp(1f, _punchScale, t * t);
        }

        if (_capacityText != null)
        {
            Color reserveColor = reserve <= 0 ? _emptyColor : reserve <= _lowAmmo ? _lowColor : _capacityColor;
            _capacityText.color = WithAlpha(reserveColor, _capacityColor.a * _ammoAlpha);
        }

        if (_modeText != null)
        {
            _modeText.enabled = special;
            _modeText.color = WithAlpha(_specialColor, _ammoAlpha);
        }
    }

    private void SetGunComponents()
    {
        if (_inventory == null) _inventory = FindAnyObjectByType<PlayerInventory>(FindObjectsInactive.Include);
        if (_gun == null && _inventory != null) _gun = _inventory.transform.root.GetComponentInChildren<GunController>(true);
        if (_gun == null) _gun = FindAnyObjectByType<GunController>(FindObjectsInactive.Include);
        if (_heldObject == null && !string.IsNullOrEmpty(_heldObjectName) && _gun != null)
        {
            // หาเฉพาะใต้ปืนในมือ — ปืนที่วางบนพื้นก็มี Object ชื่อเดียวกัน
            foreach (Transform t in _gun.GetComponentsInChildren<Transform>(true))
                if (t.name == _heldObjectName) { _heldObject = t.gameObject; break; }
        }
        if (_stateFlags == null && _reloadFlag != null) _stateFlags = FindFlagsWith(_reloadFlag);
    }

    // หา StateFlags ที่ลงทะเบียน Flag นี้ไว้ — ดูที่ตัวผู้เล่นก่อน ไม่เจอค่อยหาทั้งฉาก
    private StateFlags FindFlagsWith(FlagSO flag)
    {
        Transform root = _inventory != null ? _inventory.transform.root : _gun != null ? _gun.transform.root : null;
        if (root != null)
            foreach (StateFlags f in root.GetComponentsInChildren<StateFlags>(true))
                if (f.Contains(flag)) return f;

        foreach (StateFlags f in FindObjectsByType<StateFlags>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (f.Contains(flag)) return f;

        return null;
    }

    private bool IsChambered()
    {
        if (_reloadFlag == null || _stateFlags == null) return true;
        bool value = _stateFlags.Get(_reloadFlag);
        return _flagTrueMeansLoaded ? value : !value;
    }

    private bool IsHolding()
    {
        if (_heldObject == null && _gun == null) SetGunComponents();
        if (_heldObject != null) return _heldObject.activeInHierarchy;
        return _gun != null && _gun.isActiveAndEnabled;
    }

    private int ReadCount()
    {
        if (_inventory == null || _inventory.Inventory == null || _bulletItem == null) return 0;
        return _inventory.Inventory.CountOf(_bulletItem);
    }

    private static Color WithAlpha(Color c, float a)
    {
        c.a = a;
        return c;
    }
}
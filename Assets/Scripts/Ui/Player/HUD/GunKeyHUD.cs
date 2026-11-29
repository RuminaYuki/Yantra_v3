using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// ช่องพลังปืน 3 สี (แดง / น้ำเงิน / เขียว) ที่ใช้ยิงเปิดประตู Enchanted — วางบน WeaponHUD
// เก็บแล้ว = เพชรสว่างตามสี / ยังไม่มี = ช่องมืด ให้รู้ว่ายังมีให้ตามหา
// โชว์พร้อม HUD ปืน / เก็บสีใหม่ได้ = เด้งขึ้นมาเองแม้ไม่ได้ถือปืน + แจ้งใน Pick Up Log
// ยิงประตูสีที่ยังไม่มี = ช่องสีนั้นกะพริบ
// อ่านค่าจาก Flag บนตัวผู้เล่น (ตัวเดียวกับที่ประตูเช็ค) — ไอคอนสร้างเองตอนเริ่ม ไม่ต้องจัดใน prefab
public class GunKeyHUD : MonoBehaviour
{
    [Serializable]
    private class KeySlot
    {
        public FlagSO Flag;
        public Color Color = Color.white;
        [Tooltip("ข้อความใน Pick Up Log ตอนเก็บได้")]
        public string UnlockText = "Gun Unlocked";
        public string DetailText = "";

        [NonSerialized] public RectTransform Rect;
        [NonSerialized] public Image Back;
        [NonSerialized] public Image Fill;
        [NonSerialized] public Image Glow;
        [NonSerialized] public Sprite Icon;
        [NonSerialized] public bool Owned;
        [NonSerialized] public float Pop;
        [NonSerialized] public float Blink;
    }

    [SerializeField] private List<KeySlot> _keys = new List<KeySlot>();

    [Header("ตำแหน่ง (เทียบกับกลางวง HUD ปืน)")]
    [SerializeField] private Vector2 _rowPosition = new Vector2(0f, 112f);
    [SerializeField, Min(8f)] private float _slotSize = 30f;
    [SerializeField, Min(8f)] private float _spacing = 40f;

    [Header("จังหวะ")]
    [Tooltip("เก็บสีใหม่ / ยิงประตูผิดสี แล้วโชว์ค้างกี่วินาที (ตอนไม่ได้ถือปืน)")]
    [SerializeField, Min(0f)] private float _showTime = 3f;
    [SerializeField, Min(0.05f)] private float _popTime = 0.45f;
    [SerializeField, Min(0.05f)] private float _blinkTime = 0.8f;

    private CanvasGroup _weaponGroup;
    private readonly List<CanvasGroup> _outerGroups = new List<CanvasGroup>();
    private CanvasGroup _group;
    private StateFlagsAccess _flags;
    private float _quietUntil;
    private float _showAlpha;
    private float _showUntil;
    private float _nextFind;

    private static Sprite s_gem;
    private static Sprite s_slot;
    private static Sprite s_glow;

    private void Awake()
    {
        _weaponGroup = GetComponent<CanvasGroup>();
        for (Transform t = transform.parent; t != null; t = t.parent)
        {
            if (t.TryGetComponent(out CanvasGroup g))
            {
                _outerGroups.Add(g);
                if (g.ignoreParentGroups)
                    break;
            }
        }
        Build();
    }

    private void OnEnable() => DoorHitRelay.Blocked += HandleDoorBlocked;

    private void OnDisable() => DoorHitRelay.Blocked -= HandleDoorBlocked;

    private void Update()
    {
        float now = Time.unscaledTime;
        float dt = Time.unscaledDeltaTime;

        if (FindFlags())
        {
            bool quiet = now < _quietUntil;
            foreach (KeySlot key in _keys)
            {
                bool owned = key.Flag != null && _flags.Get(key.Flag);
                if (owned && !key.Owned && !quiet)
                    Unlock(key);
                key.Owned = owned;
            }
        }

        _showAlpha = Mathf.MoveTowards(_showAlpha, now < _showUntil ? 1f : 0f, dt * 4f);
        float weapon = _weaponGroup != null ? _weaponGroup.alpha : 1f;
        _group.alpha = Mathf.Max(weapon, _showAlpha) * OuterAlpha();

        foreach (KeySlot key in _keys)
            Animate(key, dt);
    }

    // HUD ทั้งก้อนถูกซ่อน (เมนู / คัตซีน) ก็ต้องซ่อนตาม
    private float OuterAlpha()
    {
        float a = 1f;
        foreach (CanvasGroup g in _outerGroups)
        {
            if (g != null && g.enabled)
                a *= g.alpha;
        }
        return a;
    }

    // เจอผู้เล่นใหม่ (เริ่มฉาก / โหลดเซฟ) = ช่วงแรกแค่อ่านค่า ไม่เด้งแจ้งสีที่มีอยู่แล้ว
    private bool FindFlags()
    {
        if (_flags != null)
            return true;

        if (Time.unscaledTime < _nextFind)
            return false;
        _nextFind = Time.unscaledTime + 1f;

        FlagSO probe = _keys.Count > 0 ? _keys[0].Flag : null;
        if (probe == null)
            return false;

        _flags = FindPlayerFlags(probe);
        if (_flags == null)
            return false;

        _quietUntil = Time.unscaledTime + 0.5f;
        return true;
    }

    private static StateFlags FindPlayerFlags(FlagSO probe)
    {
        PlayerInventory inventory = FindAnyObjectByType<PlayerInventory>(FindObjectsInactive.Include);
        if (inventory != null)
        {
            foreach (StateFlags flags in inventory.transform.root.GetComponentsInChildren<StateFlags>(true))
            {
                if (flags.Contains(probe))
                    return flags;
            }
        }

        foreach (StateFlags flags in FindObjectsByType<StateFlags>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (flags.Contains(probe))
                return flags;
        }
        return null;
    }

    private void Unlock(KeySlot key)
    {
        key.Pop = _popTime;
        _showUntil = Time.unscaledTime + _showTime;
        if (PickUpLogUI.Instance != null)
            PickUpLogUI.Instance.ShowMessageLog(key.Icon, key.UnlockText, key.DetailText);
    }

    private void HandleDoorBlocked(FlagSO flag)
    {
        foreach (KeySlot key in _keys)
        {
            if (key.Flag != flag || key.Owned)
                continue;
            key.Blink = _blinkTime;
            _showUntil = Mathf.Max(_showUntil, Time.unscaledTime + _showTime * 0.6f);
        }
    }

    private void Animate(KeySlot key, float dt)
    {
        float scale = 1f;
        Color back = new Color(0f, 0f, 0f, 0.55f);

        if (key.Pop > 0f)
        {
            key.Pop = Mathf.Max(0f, key.Pop - dt);
            float t = key.Pop / _popTime;
            scale += 0.7f * t * t;
        }

        if (key.Blink > 0f)
        {
            key.Blink = Mathf.Max(0f, key.Blink - dt);
            float on = Mathf.Sin(key.Blink / _blinkTime * Mathf.PI * 6f) > 0f ? 1f : 0f;
            back = Color.Lerp(back, new Color(key.Color.r, key.Color.g, key.Color.b, 0.9f), on);
            scale += 0.15f * on;
        }

        key.Rect.localScale = Vector3.one * scale;
        key.Back.color = back;
        key.Fill.enabled = key.Owned;

        Color glow = key.Color;
        glow.a = key.Owned ? 0.35f + 0.65f * (key.Pop / _popTime) : 0f;
        key.Glow.color = glow;
    }

    private void Build()
    {
        EnsureSprites();

        var row = new GameObject("Gun Keys", typeof(RectTransform), typeof(CanvasGroup));
        var rowRect = (RectTransform)row.transform;
        rowRect.SetParent(transform, false);
        rowRect.anchoredPosition = _rowPosition;
        rowRect.sizeDelta = Vector2.zero;

        _group = row.GetComponent<CanvasGroup>();
        _group.ignoreParentGroups = true;
        _group.interactable = false;
        _group.blocksRaycasts = false;
        _group.alpha = 0f;

        float start = -(_keys.Count - 1) * _spacing * 0.5f;
        for (int i = 0; i < _keys.Count; i++)
        {
            KeySlot key = _keys[i];
            var slot = new GameObject(key.Flag != null ? key.Flag.name : "Key", typeof(RectTransform));
            key.Rect = (RectTransform)slot.transform;
            key.Rect.SetParent(rowRect, false);
            key.Rect.anchoredPosition = new Vector2(start + i * _spacing, 0f);
            key.Rect.sizeDelta = Vector2.one * _slotSize;

            key.Glow = AddImage(key.Rect, "Glow", s_glow, _slotSize * 2.2f);
            key.Back = AddImage(key.Rect, "Slot", s_slot, _slotSize);
            key.Fill = AddImage(key.Rect, "Gem", s_gem, _slotSize * 0.8f);
            key.Fill.color = key.Color;
            key.Icon = MakeColoredIcon(key.Color);
        }
    }

    private static Image AddImage(RectTransform parent, string name, Sprite sprite, float size)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.sizeDelta = Vector2.one * size;
        Image image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.raycastTarget = false;
        return image;
    }

    // ---------- ไอคอนวาดเอง (ไม่ต้องมีไฟล์รูป) ----------

    private static void EnsureSprites()
    {
        if (s_gem != null)
            return;
        s_gem = ToSprite(Draw(64, (x, y) => Gem(x, y, Color.white)));
        s_slot = ToSprite(Draw(64, (x, y) =>
        {
            float d = Diamond(x, y);
            float inside = Mathf.Clamp01((1f - d) * 20f);
            float edge = Mathf.Clamp01((d - 0.78f) * 12f) * inside;
            return new Color(1f, 1f, 1f, Mathf.Max(edge, inside * 0.5f));
        }));
        s_glow = ToSprite(Draw(64, (x, y) =>
        {
            float a = Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y));
            return new Color(1f, 1f, 1f, a * a);
        }));
    }

    private static Sprite MakeColoredIcon(Color tint)
    {
        return ToSprite(Draw(64, (x, y) =>
        {
            float d = Diamond(x, y);
            float inside = Mathf.Clamp01((1f - d) * 20f);
            float frame = Mathf.Clamp01((d - 0.84f) * 12f) * inside;
            Color c = Gem(x, y, tint);
            c = Color.Lerp(c, Color.white, frame * 0.7f);
            c.a = Mathf.Max(c.a, frame);
            return c;
        }));
    }

    // เพชรขนมเปียกปูน — ครึ่งซ้ายบนสว่าง ครึ่งขวาล่างเข้ม + แสงกลางเม็ด ให้ดูมีเหลี่ยม
    private static Color Gem(float x, float y, Color tint)
    {
        float d = Diamond(x, y) / 0.8f;
        float shade = (y - x) > 0f ? 1f : 0.7f;
        Color c = tint * shade;
        c = Color.Lerp(c, Color.white, 0.45f * Mathf.Clamp01(1f - d * 1.8f));
        c.a = Mathf.Clamp01((1f - d) * 16f) * tint.a;
        return c;
    }

    private static float Diamond(float x, float y) => Mathf.Abs(x) + Mathf.Abs(y);

    private static Texture2D Draw(int size, Func<float, float, Color> pixel)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.DontSave
        };
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f;
                float v = (y + 0.5f) / size * 2f - 1f;
                pixels[y * size + x] = pixel(u, v);
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        return tex;
    }

    private static Sprite ToSprite(Texture2D tex)
    {
        Sprite sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        sprite.hideFlags = HideFlags.DontSave;
        return sprite;
    }
}

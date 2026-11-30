using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// ชิ้นส่วน UI ของหน้า Debug ที่สร้างจากโค้ด — สี, กล่องมุมมน, ตัวหนังสือ, ปุ่ม, แถบเลื่อน
public static class DebugUIKit
{
    public static readonly Color CWindow = Hex(0x0C0F15, 0.97f);
    public static readonly Color CSidebar = Hex(0x10141B);
    public static readonly Color CPanel = Hex(0x141922);
    public static readonly Color CRow = Hex(0x171C26);
    public static readonly Color CRowHover = Hex(0x1F2633);
    public static readonly Color CBorder = Hex(0x2A3140);
    public static readonly Color CText = Hex(0xE8ECF2);
    public static readonly Color CTextDim = Hex(0x8C95A6);
    public static readonly Color CTextFaint = Hex(0x596172);
    public static readonly Color CAccent = Hex(0xE8B04A);
    public static readonly Color COn = Hex(0x3DDC84);
    public static readonly Color COff = Hex(0x2C3341);
    public static readonly Color CDanger = Hex(0xFF6B5C);

    public static Color Hex(int rgb, float a = 1f)
    {
        return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);
    }

    public static Color WithAlpha(Color c, float a)
    {
        c.a = a;
        return c;
    }

    // ---------- กล่องมุมมน (สร้าง texture เองตอนรัน ไม่ต้องมีไฟล์รูป) ----------

    private const int SpriteSize = 64;
    private const float SpriteRadius = 16f;
    private static Sprite s_round;

    public static Sprite RoundSprite
    {
        get
        {
            if (s_round == null)
                s_round = MakeRoundSprite();
            return s_round;
        }
    }

    private static Sprite MakeRoundSprite()
    {
        var tex = new Texture2D(SpriteSize, SpriteSize, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave
        };

        var pixels = new Color32[SpriteSize * SpriteSize];
        for (int y = 0; y < SpriteSize; y++)
        {
            for (int x = 0; x < SpriteSize; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                float cx = Mathf.Clamp(px, SpriteRadius, SpriteSize - SpriteRadius);
                float cy = Mathf.Clamp(py, SpriteRadius, SpriteSize - SpriteRadius);
                float d = Vector2.Distance(new Vector2(px, py), new Vector2(cx, cy));
                float a = Mathf.Clamp01(SpriteRadius - d + 0.5f);
                pixels[y * SpriteSize + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);

        Sprite sprite = Sprite.Create(tex, new Rect(0, 0, SpriteSize, SpriteSize), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, new Vector4(SpriteRadius, SpriteRadius, SpriteRadius, SpriteRadius));
        sprite.hideFlags = HideFlags.HideAndDontSave;
        return sprite;
    }

    public static void SetRadius(Image image, float radius)
    {
        if (radius <= 0f)
        {
            image.sprite = null;
            image.type = Image.Type.Simple;
            return;
        }
        image.sprite = RoundSprite;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = SpriteRadius / radius;
    }

    // ---------- สร้างของ ----------

    public static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    public static Image Box(string name, Transform parent, Color color, float radius = 0f, bool raycast = false)
    {
        RectTransform rt = NewRect(name, parent);
        Image image = rt.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = raycast;
        SetRadius(image, radius);
        return image;
    }

    public static TextMeshProUGUI Label(string name, Transform parent, string text, float size, Color color, TMP_FontAsset font,
        TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft)
    {
        RectTransform rt = NewRect(name, parent);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null)
            t.font = font;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        // ฟอนต์ RSU บรรทัดสูงมาก (~2 เท่าของขนาด) — ถ้าใช้ Ellipsis กล่องเตี้ยกว่าบรรทัดจะไม่แสดงอะไรเลย
        t.overflowMode = TextOverflowModes.Overflow;
        t.raycastTarget = false;
        return t;
    }

    public static DebugClick Clickable(Image image, Color normal, Color hover, Action onClick)
    {
        image.raycastTarget = true;
        var click = image.gameObject.AddComponent<DebugClick>();
        click.Init(image, normal, hover, onClick);
        return click;
    }

    public static DebugUISlider MakeSlider(Transform parent, float width, Color fillColor, Action<float> onDrag, Action<float> onRelease)
    {
        RectTransform root = NewRect("Slider", parent);
        Size(root, width, 24f);

        Image hit = root.gameObject.AddComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0f);
        hit.raycastTarget = true;

        Image track = Box("Track", root, COff, 3f);
        Place(track.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 6f), Vector2.zero);

        Image fill = Box("Fill", track.rectTransform, fillColor, 3f);
        Place(fill.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
        fill.rectTransform.pivot = new Vector2(0f, 0.5f);

        Image handle = Box("Handle", root, CText, 8f);
        Place(handle.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 16f), Vector2.zero);

        var slider = root.gameObject.AddComponent<DebugUISlider>();
        slider.Init(root, fill.rectTransform, handle.rectTransform, onDrag, onRelease);
        return slider;
    }

    // ---------- จัดตำแหน่ง ----------

    public static void Fill(RectTransform rt, float left = 0f, float right = 0f, float top = 0f, float bottom = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, -top);
    }

    // แถบแนวนอนกว้างเต็ม parent สูง height จุดกึ่งกลางห่างจากกลาง parent centerY
    public static void Line(RectTransform rt, float left, float right, float centerY, float height)
    {
        rt.anchorMin = new Vector2(0f, 0.5f);
        rt.anchorMax = new Vector2(1f, 0.5f);
        rt.offsetMin = new Vector2(left, centerY - height * 0.5f);
        rt.offsetMax = new Vector2(-right, centerY + height * 0.5f);
    }

    public static void Place(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 size, Vector2 position)
    {
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.sizeDelta = size;
        rt.anchoredPosition = position;
    }

    public static LayoutElement Size(Component c, float width = -1f, float height = -1f, float flexWidth = -1f)
    {
        if (!c.TryGetComponent(out LayoutElement le))
            le = c.gameObject.AddComponent<LayoutElement>();
        if (width >= 0f) { le.minWidth = width; le.preferredWidth = width; }
        if (height >= 0f) { le.minHeight = height; le.preferredHeight = height; }
        if (flexWidth >= 0f) le.flexibleWidth = flexWidth;
        return le;
    }

    public static HorizontalLayoutGroup HRow(Component c, float spacing, RectOffset padding = null, TextAnchor align = TextAnchor.MiddleLeft)
    {
        var h = c.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = spacing;
        h.padding = padding ?? new RectOffset();
        h.childAlignment = align;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = false;
        return h;
    }

    public static VerticalLayoutGroup VColumn(Component c, float spacing, RectOffset padding = null)
    {
        var v = c.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = spacing;
        v.padding = padding ?? new RectOffset();
        v.childAlignment = TextAnchor.UpperLeft;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        return v;
    }

    public static RectTransform ScrollList(Transform parent, out ScrollRect scroll)
    {
        RectTransform view = NewRect("Scroll", parent);
        Fill(view);
        view.gameObject.AddComponent<RectMask2D>();
        Image hit = view.gameObject.AddComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0f);
        hit.raycastTarget = true;

        RectTransform content = NewRect("Content", view);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.offsetMin = Vector2.zero;
        content.offsetMax = Vector2.zero;
        VColumn(content, 6f, new RectOffset(0, 12, 0, 16));
        var fit = content.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scroll = view.gameObject.AddComponent<ScrollRect>();
        scroll.content = content;
        scroll.viewport = view;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 45f;
        return content;
    }

    // ---------- ชื่อปุ่ม ----------

    public static string KeyName(Key key)
    {
        if (key == Key.None)
            return "None";
        if (key >= Key.Numpad0 && key <= Key.Numpad9)
            return "Num " + (key - Key.Numpad0);
        if (key >= Key.Digit1 && key <= Key.Digit0)
            return key == Key.Digit0 ? "0" : ((int)(key - Key.Digit1) + 1).ToString();

        switch (key)
        {
            case Key.Backquote: return "`";
            case Key.Minus: return "-";
            case Key.Equals: return "=";
            case Key.LeftBracket: return "[";
            case Key.RightBracket: return "]";
            case Key.Semicolon: return ";";
            case Key.Quote: return "'";
            case Key.Comma: return ",";
            case Key.Period: return ".";
            case Key.Slash: return "/";
            case Key.Backslash: return "\\";
            case Key.LeftShift: return "L Shift";
            case Key.RightShift: return "R Shift";
            case Key.LeftCtrl: return "L Ctrl";
            case Key.RightCtrl: return "R Ctrl";
            case Key.LeftAlt: return "L Alt";
            case Key.RightAlt: return "R Alt";
            case Key.PageUp: return "PgUp";
            case Key.PageDown: return "PgDn";
            case Key.NumpadPlus: return "Num +";
            case Key.NumpadMinus: return "Num -";
            case Key.NumpadMultiply: return "Num *";
            case Key.NumpadDivide: return "Num /";
            case Key.NumpadEnter: return "Num Enter";
            case Key.NumpadPeriod: return "Num .";
            case Key.UpArrow: return "Up";
            case Key.DownArrow: return "Down";
            case Key.LeftArrow: return "Left";
            case Key.RightArrow: return "Right";
            default: return key.ToString();
        }
    }
}

// ปุ่มกดได้ + เปลี่ยนสีตอนเมาส์ชี้ (ไม่ใช้ Button ของ Unity — ไม่ถูก WASD เลื่อนโฟกัส)
public class DebugClick : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    private Image _image;
    private Action _onClick;
    public Color Normal;
    public Color Hover;
    public bool Hovered { get; private set; }

    public void Init(Image image, Color normal, Color hover, Action onClick)
    {
        _image = image;
        Normal = normal;
        Hover = hover;
        _onClick = onClick;
        _image.color = normal;
    }

    public void SetColors(Color normal, Color hover)
    {
        Normal = normal;
        Hover = hover;
        if (_image != null)
            _image.color = Hovered ? hover : normal;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        Hovered = true;
        _image.color = Hover;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        Hovered = false;
        _image.color = Normal;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left)
            _onClick?.Invoke();
    }

    private void OnDisable()
    {
        Hovered = false;
        if (_image != null)
            _image.color = Normal;
    }
}

// จุดจับลาก (เช่น หัวแถบย่อ) — ส่งระยะที่เมาส์ขยับ (พิกเซลจอ) ออกไป
public class DebugDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
{
    public Action<Vector2> Dragged;
    public Action Released;

    public void OnBeginDrag(PointerEventData eventData) { }
    public void OnDrag(PointerEventData eventData) => Dragged?.Invoke(eventData.delta);
    public void OnEndDrag(PointerEventData eventData) => Released?.Invoke();
    public void OnPointerClick(PointerEventData eventData) { }
}

// แถบเลื่อนค่า 0-1 — ลากแล้วโชว์ค่า ปล่อยเมาส์ค่อยใช้ค่าจริง
public class DebugUISlider : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler, IPointerClickHandler
{
    private RectTransform _area;
    private RectTransform _fill;
    private RectTransform _handle;
    private Action<float> _onDrag;
    private Action<float> _onRelease;

    public float Value { get; private set; }
    public bool Dragging { get; private set; }

    public void Init(RectTransform area, RectTransform fill, RectTransform handle, Action<float> onDrag, Action<float> onRelease)
    {
        _area = area;
        _fill = fill;
        _handle = handle;
        _onDrag = onDrag;
        _onRelease = onRelease;
    }

    public void SetValue(float t)
    {
        Value = Mathf.Clamp01(t);
        _fill.anchorMax = new Vector2(Value, 1f);
        _fill.offsetMax = Vector2.zero;
        _handle.anchorMin = _handle.anchorMax = new Vector2(Value, 0.5f);
        _handle.anchoredPosition = Vector2.zero;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        Dragging = true;
        Move(eventData);
    }

    public void OnDrag(PointerEventData eventData) => Move(eventData);

    // กันคลิกทะลุไปโดนแถวข้างหลัง (แถวกดแล้วเปิด/ปิดฟังก์ชัน)
    public void OnPointerClick(PointerEventData eventData) { }

    public void OnPointerUp(PointerEventData eventData)
    {
        Dragging = false;
        _onRelease?.Invoke(Value);
    }

    private void Move(PointerEventData eventData)
    {
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_area, eventData.position, eventData.pressEventCamera, out Vector2 local))
            return;
        Rect r = _area.rect;
        SetValue(Mathf.InverseLerp(r.xMin, r.xMax, local.x));
        _onDrag?.Invoke(Value);
    }
}

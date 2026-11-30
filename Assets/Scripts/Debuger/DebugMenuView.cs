using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static DebugUIKit;

// หน้าตาของหน้า Debug: หน้าใหญ่ (หมวดด้านซ้าย + รายการ) / แถบย่อชิดขอบจอ / แจ้งเตือนกลางบน
// DebugPanel เป็นคนสั่ง — คลาสนี้แค่สร้าง UI และอัปเดตสีตามสถานะจริง
public class DebugMenuView
{
    private const string SettingsPage = "Settings";
    private const float WindowWidth = 1360f;
    private const float WindowHeight = 820f;
    private const float RowHeight = 66f;
    private const float SliderHeight = 40f;
    private const float QuickWidth = 340f;
    private const float FlashTime = 0.6f;

    private static readonly Vector2 LeftMid = new Vector2(0f, 0.5f);
    private static readonly Vector2 RightMid = new Vector2(1f, 0.5f);
    private static readonly Vector2 Center = new Vector2(0.5f, 0.5f);
    private static readonly Vector2 TopCenter = new Vector2(0.5f, 1f);
    private static readonly Color Clear = new Color(0f, 0f, 0f, 0f);
    private static readonly Color FlashColor = Hex(0x3A3120);

    private class Tab
    {
        public string Category;
        public Image Box;
        public DebugClick Click;
        public Image Bar;
        public TextMeshProUGUI Label;
        public TextMeshProUGUI Count;
    }

    private class BindBox
    {
        public string Id;
        public Key Default;
        public DebugClick Click;
        public TextMeshProUGUI KeyText;
    }

    private class SliderRow
    {
        public DebugSlider Def;
        public DebugUISlider Slider;
        public TextMeshProUGUI Value;
    }

    private class Row
    {
        public DebugEntry Entry;
        public Image Bg;
        public DebugClick Click;
        public Image Bar;
        public Image Switch;
        public Image Knob;
        public TextMeshProUGUI Label;
        public Image PinFill;
        public readonly List<SliderRow> Sliders = new List<SliderRow>();
        public float Flash;
    }

    private class QuickRow
    {
        public DebugEntry Entry;
        public Image Bg;
        public DebugClick Click;
        public TextMeshProUGUI KeyText;
        public TextMeshProUGUI Label;
        public TextMeshProUGUI State;
        public float Flash;
    }

    private readonly DebugPanel _panel;
    private readonly TMP_FontAsset _font;
    private readonly TMP_FontAsset _bold;

    private RectTransform _root;
    private Canvas _canvas;

    private CanvasGroup _menuGroup;
    private RectTransform _window;
    private float _menuAlpha;
    private TextMeshProUGUI _collapseText;
    private TextMeshProUGUI _sideStatus;
    private TextMeshProUGUI _pageTitle;
    private TextMeshProUGUI _pageInfo;
    private RectTransform _columns;
    private RectTransform _scrollContent;
    private string _current;
    private readonly List<Tab> _tabs = new List<Tab>();
    private readonly Dictionary<string, RectTransform> _pages = new Dictionary<string, RectTransform>();
    private readonly Dictionary<string, List<Row>> _rows = new Dictionary<string, List<Row>>();
    private readonly List<BindBox> _binds = new List<BindBox>();
    private readonly List<System.Action> _settingRefreshers = new List<System.Action>();

    private RectTransform _quick;
    private CanvasGroup _quickGroup;
    private Image _quickBg;
    private Image _quickEdge;
    private RectTransform _quickList;
    private TextMeshProUGUI _quickHint;
    private TextMeshProUGUI _quickEmpty;
    private TextMeshProUGUI _quickFooter;
    private readonly List<QuickRow> _quickRows = new List<QuickRow>();
    private bool _quickDirty = true;
    private float _quickAlpha;

    private CanvasGroup _toastGroup;
    private TextMeshProUGUI _toastText;
    private float _toastTime;

    private float _nextRefresh;

    private DebugMenuSettings S => _panel.Settings;

    public DebugMenuView(DebugPanel panel, TMP_FontAsset font, TMP_FontAsset bold)
    {
        _panel = panel;
        _font = font;
        _bold = bold != null ? bold : font;
    }

    // ================================================================ สร้าง

    public void Build(Transform parent, int sortingOrder)
    {
        _root = NewRect("DebugMenu Canvas", parent);
        _canvas = _root.gameObject.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = sortingOrder;
        var scaler = _root.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        _root.gameObject.AddComponent<GraphicRaycaster>();

        BuildQuick();
        BuildMenu();
        BuildToast();
        ApplyLayout();
        SelectCategory(FirstCategory());
    }

    private void BuildMenu()
    {
        RectTransform menu = NewRect("Menu", _root);
        Fill(menu);
        _menuGroup = menu.gameObject.AddComponent<CanvasGroup>();
        SetGroup(_menuGroup, 0f, false);

        Image dim = Box("Dim", menu, new Color(0f, 0f, 0f, 0.55f), 0f, true);
        Fill(dim.rectTransform);

        Image frame = Box("Window", menu, CBorder, 14f, true);
        _window = frame.rectTransform;
        Place(_window, Center, Center, new Vector2(WindowWidth, WindowHeight), Vector2.zero);

        Image bg = Box("Background", _window, CWindow, 13f);
        Fill(bg.rectTransform, 1f, 1f, 1f, 1f);
        RectTransform body = bg.rectTransform;

        BuildHeader(body);

        Image line = Box("Line", body, CBorder);
        TopStrip(line.rectTransform, 72f, 1f);

        BuildSidebar(body);

        RectTransform content = NewRect("Content", body);
        Fill(content, 284f, 24f, 94f, 14f);

        _pageTitle = Label("PageTitle", content, "", 30f, CText, _bold);
        TopStrip(_pageTitle.rectTransform, 0f, 40f);
        _pageInfo = Label("PageInfo", content, "", 16f, CTextDim, _font);
        TopStrip(_pageInfo.rectTransform, 42f, 22f);

        _columns = NewRect("Columns", content);
        TopStrip(_columns, 78f, 18f);
        ColumnLabel("FUNCTION", LeftMid, new Vector2(96f + 100f, 0f), TextAlignmentOptions.MidlineLeft);
        ColumnLabel("HOTKEY", RightMid, new Vector2(-12f - 76f - 65f, 0f), TextAlignmentOptions.Midline);
        ColumnLabel("QUICK", RightMid, new Vector2(-12f - 38f, 0f), TextAlignmentOptions.Midline);

        RectTransform listArea = NewRect("ListArea", content);
        Fill(listArea, 0f, 0f, 102f, 0f);
        _scrollContent = ScrollList(listArea, out _);

        foreach (string category in DebugMenuEntries.Categories)
        {
            if (!HasEntries(category)) continue;
            RectTransform page = Page(category);
            BuildEntryPage(category, page);
        }
        BuildSettingsPage(Page(SettingsPage));
    }

    private RectTransform Page(string category)
    {
        RectTransform page = NewRect(category, _scrollContent);
        VColumn(page, 6f);
        page.gameObject.SetActive(false);
        _pages[category] = page;
        return page;
    }

    private void ColumnLabel(string text, Vector2 anchor, Vector2 position, TextAlignmentOptions align)
    {
        TextMeshProUGUI t = Label(text, _columns, text, 13f, CTextFaint, _bold, align);
        t.characterSpacing = 4f;
        Place(t.rectTransform, anchor, anchor, new Vector2(200f, 18f), position);
    }

    private void BuildHeader(RectTransform body)
    {
        RectTransform header = NewRect("Header", body);
        TopStrip(header, 0f, 72f);

        Image logo = Box("Logo", header, CAccent, 3f);
        Place(logo.rectTransform, LeftMid, LeftMid, new Vector2(16f, 16f), new Vector2(38f, 0f));
        logo.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);

        TextMeshProUGUI title = Label("Title", header, "YANTRA   <color=#8C95A6>DEBUG MENU</color>", 26f, CAccent, _bold);
        title.characterSpacing = 3f;
        Fill(title.rectTransform, 64f, 460f, 0f, 0f);

        Image collapse = Box("Collapse", header, COff, 8f);
        Place(collapse.rectTransform, RightMid, RightMid, new Vector2(300f, 40f), new Vector2(-24f - 150f, 0f));
        Clickable(collapse, COff, CBorder, () => _panel.Close());
        _collapseText = Label("Text", collapse.transform, "", 17f, CText, _bold, TextAlignmentOptions.Midline);
        Fill(_collapseText.rectTransform);
    }

    private void BuildSidebar(RectTransform body)
    {
        Image side = Box("Sidebar", body, CSidebar, 10f);
        RectTransform rt = side.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = new Vector2(0f, 1f);
        rt.offsetMin = new Vector2(12f, 12f);
        rt.offsetMax = new Vector2(260f, -86f);

        RectTransform tabs = NewRect("Tabs", rt);
        Fill(tabs, 10f, 10f, 10f, 96f);
        VColumn(tabs, 4f);

        foreach (string category in DebugMenuEntries.Categories)
            if (HasEntries(category))
                AddTab(tabs, category);

        Image divider = Box("Divider", tabs, CBorder);
        Size(divider, -1f, 1f);
        AddTab(tabs, SettingsPage);

        _sideStatus = Label("Status", rt, "", 15f, CTextDim, _font, TextAlignmentOptions.BottomLeft);
        _sideStatus.textWrappingMode = TextWrappingModes.Normal;
        RectTransform s = _sideStatus.rectTransform;
        s.anchorMin = Vector2.zero;
        s.anchorMax = new Vector2(1f, 0f);
        s.offsetMin = new Vector2(20f, 16f);
        s.offsetMax = new Vector2(-14f, 86f);
    }

    private void AddTab(Transform parent, string category)
    {
        var tab = new Tab { Category = category };
        tab.Box = Box(category, parent, Clear, 8f);
        Size(tab.Box, -1f, 46f);
        tab.Click = Clickable(tab.Box, Clear, CRowHover, () => SelectCategory(category));

        tab.Bar = Box("Bar", tab.Box.transform, CAccent, 2f);
        Place(tab.Bar.rectTransform, LeftMid, LeftMid, new Vector2(4f, 24f), new Vector2(4f, 0f));

        tab.Label = Label("Label", tab.Box.transform, category, 20f, CTextDim, _bold);
        Fill(tab.Label.rectTransform, 22f, 70f, 0f, 0f);

        tab.Count = Label("Count", tab.Box.transform, "", 14f, CTextFaint, _bold, TextAlignmentOptions.MidlineRight);
        Fill(tab.Count.rectTransform, 120f, 14f, 0f, 0f);
        _tabs.Add(tab);
    }

    // ---------------------------------------------------------------- หน้ารายการ

    private void BuildEntryPage(string category, RectTransform page)
    {
        var sections = new List<string>();
        foreach (DebugEntry e in _panel.Entries)
        {
            if (e.Category != category) continue;
            string section = e.Section ?? "";
            if (!sections.Contains(section)) sections.Add(section);
        }
        sections.Sort((a, b) => a == "" ? -1 : b == "" ? 1 : 0);

        var rows = new List<Row>();
        foreach (string section in sections)
        {
            if (section != "")
                SectionHeader(page, section);

            foreach (DebugEntry e in _panel.Entries)
                if (e.Category == category && (e.Section ?? "") == section)
                    rows.Add(BuildRow(page, e));
        }
        _rows[category] = rows;
    }

    private void SectionHeader(Transform page, string text)
    {
        TextMeshProUGUI t = Label("Section", page, text.ToUpperInvariant(), 14f, CAccent, _bold);
        t.characterSpacing = 6f;
        t.margin = new Vector4(8f, 12f, 0f, 0f);
        Size(t, -1f, 40f);
    }

    private Row BuildRow(RectTransform page, DebugEntry e)
    {
        var row = new Row { Entry = e };
        int sliders = e.Sliders != null ? e.Sliders.Length : 0;
        float height = RowHeight + (sliders > 0 ? sliders * SliderHeight + 8f : 0f);

        row.Bg = Box(e.Id, page, CRow, 10f);
        Size(row.Bg, -1f, height);
        row.Click = Clickable(row.Bg, CRow, CRowHover, () =>
        {
            _panel.Trigger(e);
            RequestRefresh();
        });

        RectTransform main = NewRect("Main", row.Bg.rectTransform);
        TopStrip(main, 0f, RowHeight);

        row.Bar = Box("Bar", main, COn, 2f);
        Place(row.Bar.rectTransform, LeftMid, LeftMid, new Vector2(4f, 34f), new Vector2(4f, 0f));

        if (e.IsToggle)
        {
            row.Switch = Box("Switch", main, COff, 14f);
            Place(row.Switch.rectTransform, LeftMid, LeftMid, new Vector2(56f, 28f), new Vector2(48f, 0f));
            row.Knob = Box("Knob", row.Switch.transform, CTextDim, 11f);
            Place(row.Knob.rectTransform, LeftMid, LeftMid, new Vector2(22f, 22f), new Vector2(14f, 0f));
        }
        else
        {
            Color c = e.Danger ? CDanger : CAccent;
            Image run = Box("Run", main, WithAlpha(c, 0.14f), 14f);
            Place(run.rectTransform, LeftMid, LeftMid, new Vector2(60f, 28f), new Vector2(48f, 0f));
            string word = e.Category == DebugMenuEntries.Teleport ? "GO" : "RUN";
            TextMeshProUGUI runText = Label("Text", run.transform, word, 14f, c, _bold, TextAlignmentOptions.Midline);
            runText.characterSpacing = 2f;
            Fill(runText.rectTransform);
        }

        row.Label = Label("Label", main, e.Label, 21f, CText, _bold);
        Line(row.Label.rectTransform, 96f, 240f, 11f, 26f);

        TextMeshProUGUI desc = Label("Description", main, e.Description ?? "", 15f, CTextDim, _font);
        Line(desc.rectTransform, 96f, 240f, -13f, 20f);

        MakeBindBox(main, e.Id, e.DefaultKey, 76f);

        Image pin = Box("Quick", main, COff, 8f);
        Place(pin.rectTransform, RightMid, RightMid, new Vector2(36f, 36f), new Vector2(-38f, 0f));
        Clickable(pin, COff, CBorder, () =>
        {
            _panel.SetPinned(e, !_panel.IsPinned(e));
            RequestRefresh();
        });
        row.PinFill = Box("Check", pin.transform, CAccent, 4f);
        Place(row.PinFill.rectTransform, Center, Center, new Vector2(16f, 16f), Vector2.zero);

        for (int i = 0; i < sliders; i++)
            BuildSliderRow(row, e.Sliders[i], RowHeight + i * SliderHeight);

        return row;
    }

    private void BuildSliderRow(Row row, DebugSlider def, float top)
    {
        RectTransform area = NewRect("Setting", row.Bg.rectTransform);
        TopStrip(area, top, SliderHeight);
        Image blocker = area.gameObject.AddComponent<Image>();
        Clickable(blocker, Clear, Clear, null);

        TextMeshProUGUI label = Label("Label", area, def.Label, 16f, CTextDim, _font);
        Place(label.rectTransform, LeftMid, LeftMid, new Vector2(220f, 30f), new Vector2(96f + 110f, 0f));

        var sr = new SliderRow { Def = def };
        sr.Value = Label("Value", area, "", 16f, CAccent, _bold);
        Place(sr.Value.rectTransform, LeftMid, LeftMid, new Vector2(120f, 30f), new Vector2(720f + 60f, 0f));

        sr.Slider = MakeSlider(area, 360f, CAccent,
            t => sr.Value.text = def.ToText(def.FromNormalized(t)),
            t => _panel.SetSliderValue(def, def.FromNormalized(t)));
        Place((RectTransform)sr.Slider.transform, LeftMid, LeftMid, new Vector2(360f, 24f), new Vector2(330f + 180f, 0f));
        row.Sliders.Add(sr);
    }

    private void MakeBindBox(RectTransform parent, string id, Key fallback, float right)
    {
        var b = new BindBox { Id = id, Default = fallback };
        Image box = Box("Hotkey", parent, COff, 8f);
        Place(box.rectTransform, RightMid, RightMid, new Vector2(130f, 36f), new Vector2(-right - 65f, 0f));
        b.Click = Clickable(box, COff, CBorder, () =>
        {
            _panel.BeginBind(id);
            RequestRefresh();
        });
        b.KeyText = Label("Key", box.transform, "", 17f, CText, _bold, TextAlignmentOptions.Midline);
        Fill(b.KeyText.rectTransform, 6f, 6f, 0f, 0f);
        _binds.Add(b);
    }

    // ---------------------------------------------------------------- หน้า Settings

    private void BuildSettingsPage(RectTransform page)
    {
        SectionHeader(page, "Hotkeys");
        MakeBindBox(SettingRow(page, "Open / collapse menu", "Opens this window. Press again to collapse it to the quick panel."),
            DebugPanel.MenuKeyId, _panel.DefaultMenuKey, 20f);
        MakeBindBox(SettingRow(page, "Show / hide quick panel", "The small list stuck to the edge of the screen."),
            DebugPanel.QuickKeyId, _panel.DefaultQuickKey, 20f);
        MakeBindBox(SettingRow(page, "Free mouse", "Frees the mouse while playing: click rows on the quick panel, drag its title to move it."),
            DebugPanel.MouseKeyId, _panel.DefaultMouseKey, 20f);
        SmallButton(SettingRow(page, "Reset hotkeys", "Put every hotkey back to its default."), "RESET", CAccent, () => _panel.ResetKeys());

        SectionHeader(page, "Quick panel");
        SettingSwitch(SettingRow(page, "Show quick panel", "Shows the functions ticked in QUICK, with their hotkeys and ON / OFF."),
            () => _panel.QuickVisible, v => _panel.SetQuickVisible(v));
        Segmented(SettingRow(page, "Side", "Which edge of the screen it sticks to. Dragging it with free mouse also works."), new[] { "Left", "Right" },
            () => S.quickSide, v => { S.quickSide = v; S.quickCustom = false; _panel.SaveSettings(); });
        Segmented(SettingRow(page, "Position", "Where on that edge."), new[] { "Top", "Middle", "Bottom" },
            () => S.quickVertical, v => { S.quickVertical = v; S.quickCustom = false; _panel.SaveSettings(); });
        SettingSlider(SettingRow(page, "Size", "Scale of the quick panel."), 0.6f, 1.6f, v => "x" + v.ToString("0.00"),
            () => S.quickScale, v => { S.quickScale = v; ApplyLayout(); }, () => _panel.SaveSettings());
        SettingSlider(SettingRow(page, "Background opacity", "Lower it to see the game behind the panel."), 0f, 1f, v => Mathf.RoundToInt(v * 100f) + "%",
            () => S.quickOpacity, v => { S.quickOpacity = v; ApplyLayout(); }, () => _panel.SaveSettings());

        SectionHeader(page, "Menu");
        SettingSlider(SettingRow(page, "Menu size", "Scale of this window."), 0.7f, 1.3f, v => "x" + v.ToString("0.00"),
            () => S.menuScale, v => { S.menuScale = v; }, () => _panel.SaveSettings());
        SettingSwitch(SettingRow(page, "Notifications", "Small popup at the top of the screen when a function is used."),
            () => S.toasts, v => { S.toasts = v; _panel.SaveSettings(); });

        SectionHeader(page, "Access");
        SmallButton(SettingRow(page, "Lock debug menu", $"Hide everything until \"{_panel.SecretCode}\" is typed again."),
            "LOCK", CDanger, () => _panel.Lock());
    }

    private RectTransform SettingRow(RectTransform page, string label, string description)
    {
        Image bg = Box(label, page, CRow, 10f);
        Size(bg, -1f, RowHeight);
        RectTransform r = bg.rectTransform;

        TextMeshProUGUI l = Label("Label", r, label, 20f, CText, _bold);
        Line(l.rectTransform, 24f, 480f, 11f, 26f);

        TextMeshProUGUI d = Label("Description", r, description, 15f, CTextDim, _font);
        Line(d.rectTransform, 24f, 480f, -13f, 20f);
        return r;
    }

    private void SmallButton(RectTransform row, string text, Color color, System.Action onClick)
    {
        Image box = Box("Button", row, WithAlpha(color, 0.14f), 8f);
        Place(box.rectTransform, RightMid, RightMid, new Vector2(130f, 36f), new Vector2(-20f - 65f, 0f));
        Clickable(box, WithAlpha(color, 0.14f), WithAlpha(color, 0.28f), () =>
        {
            onClick?.Invoke();
            RequestRefresh();
        });
        TextMeshProUGUI t = Label("Text", box.transform, text, 15f, color, _bold, TextAlignmentOptions.Midline);
        t.characterSpacing = 3f;
        Fill(t.rectTransform);
    }

    private void SettingSwitch(RectTransform row, System.Func<bool> get, System.Action<bool> set)
    {
        Image sw = Box("Switch", row, COff, 14f);
        Place(sw.rectTransform, RightMid, RightMid, new Vector2(56f, 28f), new Vector2(-20f - 28f, 0f));
        DebugClick click = Clickable(sw, COff, COff, () =>
        {
            set(!get());
            RequestRefresh();
        });
        Image knob = Box("Knob", sw.transform, CTextDim, 11f);
        Place(knob.rectTransform, LeftMid, LeftMid, new Vector2(22f, 22f), new Vector2(14f, 0f));

        _settingRefreshers.Add(() =>
        {
            bool on = get();
            click.SetColors(on ? COn : COff, on ? COn : COff);
            knob.color = on ? CWindow : CTextDim;
            knob.rectTransform.anchoredPosition = new Vector2(on ? 42f : 14f, 0f);
        });
    }

    private void Segmented(RectTransform row, string[] options, System.Func<int> get, System.Action<int> set)
    {
        float width = 100f;
        RectTransform group = NewRect("Options", row);
        Place(group, RightMid, RightMid, new Vector2(options.Length * (width + 6f), 36f), new Vector2(-20f, 0f));
        group.pivot = new Vector2(1f, 0.5f);
        HRow(group, 6f, null, TextAnchor.MiddleRight);

        for (int i = 0; i < options.Length; i++)
        {
            int index = i;
            Image box = Box(options[i], group, COff, 8f);
            Size(box, width, 36f);
            DebugClick click = Clickable(box, COff, CBorder, () =>
            {
                set(index);
                RequestRefresh();
            });
            TextMeshProUGUI t = Label("Text", box.transform, options[i], 16f, CText, _bold, TextAlignmentOptions.Midline);
            Fill(t.rectTransform);

            _settingRefreshers.Add(() =>
            {
                bool selected = get() == index;
                click.SetColors(selected ? CAccent : COff, selected ? CAccent : CBorder);
                t.color = selected ? CWindow : CText;
            });
        }
    }

    private void SettingSlider(RectTransform row, float min, float max, System.Func<float, string> format,
        System.Func<float> get, System.Action<float> setLive, System.Action commit)
    {
        TextMeshProUGUI value = Label("Value", row, "", 16f, CAccent, _bold, TextAlignmentOptions.MidlineRight);
        Place(value.rectTransform, RightMid, RightMid, new Vector2(90f, 30f), new Vector2(-20f - 45f, 0f));

        DebugUISlider slider = MakeSlider(row, 300f, CAccent,
            t =>
            {
                float v = Mathf.Lerp(min, max, t);
                setLive(v);
                value.text = format(v);
            },
            t =>
            {
                setLive(Mathf.Lerp(min, max, t));
                commit();
            });
        Place((RectTransform)slider.transform, RightMid, RightMid, new Vector2(300f, 24f), new Vector2(-130f - 150f, 0f));

        _settingRefreshers.Add(() =>
        {
            if (slider.Dragging) return;
            float v = get();
            slider.SetValue(Mathf.InverseLerp(min, max, v));
            value.text = format(v);
        });
    }

    // ---------------------------------------------------------------- แถบย่อ

    private void BuildQuick()
    {
        _quick = NewRect("Quick", _root);
        _quick.sizeDelta = new Vector2(QuickWidth, 0f);
        _quickGroup = _quick.gameObject.AddComponent<CanvasGroup>();
        SetGroup(_quickGroup, 0f, false);
        VColumn(_quick, 6f, new RectOffset(16, 14, 12, 14));
        var fit = _quick.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        _quickBg = Box("Background", _quick, CWindow, 12f);
        _quickBg.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        Fill(_quickBg.rectTransform);

        _quickEdge = Box("Edge", _quickBg.transform, CAccent, 1.5f);

        Image headHit = Box("Header", _quick, Clear, 0f, true);
        RectTransform head = headHit.rectTransform;
        Size(head, -1f, 26f);
        DebugDrag drag = head.gameObject.AddComponent<DebugDrag>();
        drag.Dragged = DragQuick;
        drag.Released = EndQuickDrag;
        Image logo = Box("Logo", head, CAccent, 2f);
        Place(logo.rectTransform, LeftMid, LeftMid, new Vector2(10f, 10f), new Vector2(7f, 0f));
        logo.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        TextMeshProUGUI title = Label("Title", head, "YANTRA DEBUG", 16f, CAccent, _bold);
        title.characterSpacing = 3f;
        Fill(title.rectTransform, 22f, 110f, 0f, 0f);
        _quickHint = Label("Hint", head, "", 14f, CTextDim, _bold, TextAlignmentOptions.MidlineRight);
        Fill(_quickHint.rectTransform, 140f, 34f, 0f, 0f);

        Image close = Box("Close", head, COff, 6f);
        Place(close.rectTransform, RightMid, RightMid, new Vector2(24f, 24f), new Vector2(-12f, 0f));
        Clickable(close, COff, CDanger, () => _panel.SetQuickVisible(false));
        TextMeshProUGUI x = Label("X", close.transform, "X", 13f, CText, _bold, TextAlignmentOptions.Midline);
        Fill(x.rectTransform);

        Image line = Box("Line", _quick, CBorder);
        Size(line, -1f, 1f);

        _quickList = NewRect("List", _quick);
        VColumn(_quickList, 3f);

        _quickEmpty = Label("Empty", _quick, "Nothing here yet.\nOpen the menu and tick QUICK.", 15f, CTextDim, _font);
        _quickEmpty.textWrappingMode = TextWrappingModes.Normal;
        Size(_quickEmpty, -1f, 64f);

        _quickFooter = Label("Footer", _quick, "", 13f, CTextFaint, _font);
        Size(_quickFooter, -1f, 20f);
    }

    private void RebuildQuick()
    {
        _quickDirty = false;
        foreach (QuickRow q in _quickRows)
            if (q.Bg != null)
                Object.Destroy(q.Bg.gameObject);
        _quickRows.Clear();

        foreach (DebugEntry e in _panel.Entries)
        {
            if (!_panel.IsPinned(e)) continue;

            var q = new QuickRow { Entry = e };
            q.Bg = Box(e.Id, _quickList, Clear, 7f);
            Size(q.Bg, -1f, 32f);
            q.Click = Clickable(q.Bg, Clear, Clear, () => _panel.Trigger(e));
            HRow(q.Bg, 10f, new RectOffset(4, 8, 0, 0));

            Image badge = Box("Key", q.Bg.transform, COff, 6f);
            Size(badge, 64f, 24f);
            q.KeyText = Label("Text", badge.transform, "", 14f, CText, _bold, TextAlignmentOptions.Midline);
            Fill(q.KeyText.rectTransform, 2f, 2f, 0f, 0f);

            q.Label = Label("Label", q.Bg.transform, e.Label, 17f, CText, _font);
            Size(q.Label, 0f, -1f, 1f);

            q.State = Label("State", q.Bg.transform, "", 15f, CTextFaint, _bold, TextAlignmentOptions.MidlineRight);
            Size(q.State, 46f);
            _quickRows.Add(q);
        }
        RefreshQuick();
    }

    // ---------------------------------------------------------------- แจ้งเตือน

    private void BuildToast()
    {
        RectTransform toast = NewRect("Toast", _root);
        Place(toast, TopCenter, TopCenter, Vector2.zero, new Vector2(0f, -40f));
        toast.pivot = new Vector2(0.5f, 1f);
        _toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
        SetGroup(_toastGroup, 0f, false);
        HRow(toast, 12f, new RectOffset(26, 24, 12, 12), TextAnchor.MiddleCenter);
        var fit = toast.gameObject.AddComponent<ContentSizeFitter>();
        fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        Image bg = Box("Background", toast, CWindow, 10f);
        bg.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        Fill(bg.rectTransform);
        Image edge = Box("Edge", bg.transform, CAccent, 1.5f);
        edge.rectTransform.anchorMin = Vector2.zero;
        edge.rectTransform.anchorMax = new Vector2(0f, 1f);
        edge.rectTransform.offsetMin = new Vector2(0f, 10f);
        edge.rectTransform.offsetMax = new Vector2(3f, -10f);

        _toastText = Label("Text", toast, "", 20f, CText, _bold, TextAlignmentOptions.Midline);
    }

    // ================================================================ ใช้งาน

    public void Tick()
    {
        float dt = Time.unscaledDeltaTime;

        bool open = _panel.IsOpen;
        _menuAlpha = Mathf.MoveTowards(_menuAlpha, open ? 1f : 0f, dt * 8f);
        SetGroup(_menuGroup, _menuAlpha, open);
        _window.localScale = Vector3.one * (Mathf.Clamp(S.menuScale, 0.5f, 2f) * Mathf.Lerp(0.97f, 1f, _menuAlpha));

        bool quick = _panel.QuickShouldShow;
        _quickAlpha = Mathf.MoveTowards(_quickAlpha, quick ? 1f : 0f, dt * 8f);
        SetGroup(_quickGroup, _quickAlpha, quick && _panel.FreeMouse);
        if (_quickDirty)
            RebuildQuick();

        bool flashing = false;
        foreach (List<Row> rows in _rows.Values)
            foreach (Row r in rows)
                if (r.Flash > 0f) { r.Flash -= dt; flashing = true; }
        foreach (QuickRow q in _quickRows)
            if (q.Flash > 0f) { q.Flash -= dt; flashing = true; }

        if (flashing || Time.unscaledTime >= _nextRefresh)
        {
            _nextRefresh = Time.unscaledTime + 0.1f;
            if (_menuAlpha > 0f) RefreshMenu();
            if (_quickAlpha > 0f) RefreshQuick();
        }

        if (_toastTime > 0f)
        {
            _toastTime -= dt;
            _toastGroup.alpha = Mathf.Clamp01(_toastTime / 0.35f);
        }
        else
        {
            _toastGroup.alpha = 0f;
        }
    }

    public void RequestRefresh() => _nextRefresh = 0f;

    public void MarkQuickDirty()
    {
        _quickDirty = true;
        RequestRefresh();
    }

    public void Flash(DebugEntry e)
    {
        foreach (List<Row> rows in _rows.Values)
            foreach (Row r in rows)
                if (r.Entry == e) r.Flash = FlashTime;
        foreach (QuickRow q in _quickRows)
            if (q.Entry == e) q.Flash = 1f;
        RequestRefresh();
    }

    public void ShowToast(string label, string state, bool positive)
    {
        string color = positive ? "#3DDC84" : "#8C95A6";
        _toastText.text = string.IsNullOrEmpty(state) ? label : $"{label}    <color={color}>{state}</color>";
        _toastTime = 1.8f;
    }

    public void SelectCategory(string category)
    {
        if (category == null || !_pages.ContainsKey(category))
            return;

        _current = category;
        foreach (KeyValuePair<string, RectTransform> p in _pages)
            p.Value.gameObject.SetActive(p.Key == category);

        bool settings = category == SettingsPage;
        _pageTitle.text = category;
        _pageInfo.text = settings
            ? "Hotkeys and layout of the debug menu. Saved on this PC."
            : "Click a row to use it.   Click a key box, then press a key (Esc cancel, Backspace clear).   Tick QUICK to show it on the quick panel.";
        _columns.gameObject.SetActive(!settings);
        _scrollContent.anchoredPosition = Vector2.zero;
        RequestRefresh();
    }

    public void ApplyLayout()
    {
        float x = S.quickSide == 0 ? 0f : 1f;
        float y = S.quickVertical == 0 ? 1f : S.quickVertical == 1 ? 0.5f : 0f;
        if (S.quickCustom)
        {
            Vector2 point = new Vector2(Mathf.Clamp01(S.quickX), Mathf.Clamp01(S.quickY));
            _quick.anchorMin = point;
            _quick.anchorMax = point;
            _quick.pivot = new Vector2(x, 1f);
            _quick.anchoredPosition = Vector2.zero;
        }
        else
        {
            Vector2 corner = new Vector2(x, y);
            _quick.anchorMin = corner;
            _quick.anchorMax = corner;
            _quick.pivot = corner;
            _quick.anchoredPosition = new Vector2(x < 0.5f ? 24f : -24f, y > 0.75f ? -24f : y < 0.25f ? 24f : 0f);
        }
        _quick.localScale = Vector3.one * Mathf.Clamp(S.quickScale, 0.5f, 2f);
        _quickBg.color = WithAlpha(CWindow, Mathf.Clamp01(S.quickOpacity));

        RectTransform edge = _quickEdge.rectTransform;
        edge.anchorMin = new Vector2(x, 0f);
        edge.anchorMax = new Vector2(x, 1f);
        edge.pivot = new Vector2(x, 0.5f);
        edge.sizeDelta = new Vector2(3f, -24f);
        edge.anchoredPosition = Vector2.zero;
    }

    private void DragQuick(Vector2 screenDelta)
    {
        float scale = _canvas != null && _canvas.scaleFactor > 0f ? _canvas.scaleFactor : 1f;
        _quick.anchoredPosition += screenDelta / scale;
    }

    // ปล่อยเมาส์: ชิดฝั่งไหน (ซ้าย / ขวาของจอ) ตามจุดกลางแถบ แล้วจำตำแหน่งมุมบนไว้
    private void EndQuickDrag()
    {
        var corners = new Vector3[4];
        _quick.GetWorldCorners(corners);
        float width = Mathf.Max(1f, Screen.width);
        float height = Mathf.Max(1f, Screen.height);
        float centerX = (corners[1].x + corners[2].x) * 0.5f / width;
        int side = centerX < 0.5f ? 0 : 1;
        Vector3 top = side == 0 ? corners[1] : corners[2];
        float panelW = (corners[2].x - corners[1].x) / width;
        float panelH = (corners[1].y - corners[0].y) / height;

        S.quickSide = side;
        S.quickCustom = true;
        S.quickX = side == 0 ? Mathf.Clamp(top.x / width, 0f, 1f - panelW) : Mathf.Clamp(top.x / width, panelW, 1f);
        S.quickY = Mathf.Clamp(top.y / height, Mathf.Min(panelH, 1f), 1f);
        _panel.SaveSettings();
    }

    // ---------------------------------------------------------------- อัปเดตตามสถานะจริง

    private void RefreshMenu()
    {
        foreach (Tab t in _tabs)
        {
            bool settings = t.Category == SettingsPage;
            bool visible = settings || CategoryVisible(t.Category);
            if (t.Box.gameObject.activeSelf != visible)
                t.Box.gameObject.SetActive(visible);

            bool selected = t.Category == _current;
            t.Click.SetColors(selected ? CRowHover : Clear, CRowHover);
            t.Bar.enabled = selected;
            t.Label.color = selected ? CAccent : CTextDim;

            if (!settings)
            {
                int on = CountOn(t.Category);
                t.Count.text = on > 0 ? $"<color=#3DDC84>{on} ON</color>" : CountVisible(t.Category).ToString();
            }
        }

        if (_current != SettingsPage && !CategoryVisible(_current))
            SelectCategory(FirstCategory());

        if (_rows.TryGetValue(_current, out List<Row> rows))
            foreach (Row r in rows)
                RefreshRow(r);

        foreach (BindBox b in _binds)
            RefreshBind(b);

        if (_current == SettingsPage)
            foreach (System.Action refresh in _settingRefreshers)
                refresh();

        _collapseText.text = $"Collapse to quick panel    <color=#E8B04A>{KeyName(_panel.MenuKey)}</color>";
        string quickState = _panel.QuickVisible ? "<color=#3DDC84>ON</color>" : "<color=#596172>OFF</color>";
        _sideStatus.text = $"Quick panel  {quickState}\n<color=#596172>{KeyName(_panel.QuickKey)} to show / hide</color>";
    }

    private void RefreshRow(Row row)
    {
        DebugEntry e = row.Entry;
        bool visible = e.IsVisible;
        if (row.Bg.gameObject.activeSelf != visible)
            row.Bg.gameObject.SetActive(visible);
        if (!visible)
            return;

        bool on = e.IsOn;
        float flash = Mathf.Clamp01(row.Flash / FlashTime);
        row.Click.SetColors(Color.Lerp(CRow, FlashColor, flash), Color.Lerp(CRowHover, FlashColor, flash));
        row.Bar.color = on ? COn : Clear;

        if (row.Switch != null)
        {
            row.Switch.color = on ? COn : COff;
            row.Knob.color = on ? CWindow : CTextDim;
            row.Knob.rectTransform.anchoredPosition = new Vector2(on ? 42f : 14f, 0f);
        }

        row.PinFill.enabled = _panel.IsPinned(e);

        foreach (SliderRow s in row.Sliders)
        {
            if (s.Slider.Dragging || s.Def.Get == null) continue;
            float v = s.Def.Get();
            s.Slider.SetValue(s.Def.ToNormalized(v));
            s.Value.text = s.Def.ToText(v);
        }
    }

    private void RefreshBind(BindBox b)
    {
        bool binding = _panel.BindingId == b.Id;
        Key key = _panel.KeyOf(b.Id, b.Default);
        b.KeyText.text = binding ? "Press a key..." : KeyName(key);
        b.KeyText.color = binding ? CWindow : key == Key.None ? CTextFaint : CText;
        b.Click.SetColors(binding ? CAccent : COff, binding ? CAccent : CBorder);
    }

    private void RefreshQuick()
    {
        bool any = false;
        foreach (QuickRow q in _quickRows)
        {
            bool visible = q.Entry.IsVisible;
            if (q.Bg.gameObject.activeSelf != visible)
                q.Bg.gameObject.SetActive(visible);
            if (!visible)
                continue;
            any = true;

            Key key = _panel.KeyOf(q.Entry);
            q.KeyText.text = key == Key.None ? "-" : KeyName(key);
            q.KeyText.color = key == Key.None ? CTextFaint : CText;

            float flash = Mathf.Clamp01(q.Flash);
            Color baseColor;
            if (q.Entry.IsToggle)
            {
                bool on = q.Entry.IsOn;
                q.State.text = on ? "ON" : "OFF";
                q.State.color = on ? COn : CTextFaint;
                q.Label.color = on ? CText : CTextDim;
                baseColor = on ? WithAlpha(COn, 0.13f) : Clear;
            }
            else
            {
                q.State.text = flash > 0f ? "DONE" : "";
                q.State.color = COn;
                q.Label.color = CTextDim;
                baseColor = Clear;
            }
            Color normal = Color.Lerp(baseColor, WithAlpha(CAccent, 0.3f), flash);
            q.Click.SetColors(normal, Color.Lerp(normal, WithAlpha(CText, 0.14f), 0.7f));
        }

        _quickEmpty.gameObject.SetActive(!any);
        _quickHint.text = $"<color=#E8B04A>{KeyName(_panel.MenuKey)}</color>  menu";
        _quickFooter.text = _panel.FreeMouse
            ? "<color=#E8B04A>Mouse free</color>   click a row / drag the title"
            : $"{KeyName(_panel.MouseKey)}  free mouse";
    }

    // ---------------------------------------------------------------- ตัวช่วย

    private bool HasEntries(string category)
    {
        foreach (DebugEntry e in _panel.Entries)
            if (e.Category == category)
                return true;
        return false;
    }

    private bool CategoryVisible(string category)
    {
        foreach (DebugEntry e in _panel.Entries)
            if (e.Category == category && e.IsVisible)
                return true;
        return false;
    }

    private int CountOn(string category)
    {
        int n = 0;
        foreach (DebugEntry e in _panel.Entries)
            if (e.Category == category && e.IsToggle && e.IsVisible && e.IsOn)
                n++;
        return n;
    }

    private int CountVisible(string category)
    {
        int n = 0;
        foreach (DebugEntry e in _panel.Entries)
            if (e.Category == category && e.IsVisible)
                n++;
        return n;
    }

    private string FirstCategory()
    {
        foreach (string category in DebugMenuEntries.Categories)
            if (CategoryVisible(category))
                return category;
        return SettingsPage;
    }

    private static void TopStrip(RectTransform rt, float top, float height)
    {
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(0f, -top - height);
        rt.offsetMax = new Vector2(0f, -top);
    }

    private static void SetGroup(CanvasGroup group, float alpha, bool interactive)
    {
        group.alpha = alpha;
        group.interactable = interactive;
        group.blocksRaycasts = interactive;
    }
}

using System;
using UnityEngine.InputSystem;

public enum DebugEntryKind { Toggle, Action }

// หนึ่งฟังก์ชันในหน้า Debug — สร้างจาก DebugMenuEntries
public class DebugEntry
{
    public string Id;
    public string Label;
    public string Description;
    public string Category;
    public string Section;
    public DebugEntryKind Kind;
    public bool Danger;

    public Func<bool> Get;
    public Action<bool> Set;
    public Action Run;
    public Func<bool> Visible;

    public Key DefaultKey = Key.None;
    public bool DefaultPinned;
    public DebugSlider[] Sliders;

    public bool IsToggle => Kind == DebugEntryKind.Toggle;
    public bool IsOn => IsToggle && Get != null && Get();
    public bool IsVisible => Visible == null || Visible();

    public void Trigger()
    {
        if (IsToggle)
            Set?.Invoke(!IsOn);
        else
            Run?.Invoke();
    }
}

// ค่าปรับเฉพาะของฟังก์ชัน (เช่น ตัวคูณความเร็ว) — โชว์เป็นแถบเลื่อนใต้ฟังก์ชันในหน้าใหญ่
public class DebugSlider
{
    public string Id;
    public string Label;
    public float Min;
    public float Max;
    public bool Logarithmic;
    public string Format = "0.0";
    public string Prefix = "x";
    public Func<float> Get;
    public Action<float> Set;

    public float ToNormalized(float value)
    {
        if (Logarithmic)
            return UnityEngine.Mathf.InverseLerp(UnityEngine.Mathf.Log10(Min), UnityEngine.Mathf.Log10(Max), UnityEngine.Mathf.Log10(UnityEngine.Mathf.Max(value, Min)));
        return UnityEngine.Mathf.InverseLerp(Min, Max, value);
    }

    public float FromNormalized(float t)
    {
        if (Logarithmic)
            return UnityEngine.Mathf.Pow(10f, UnityEngine.Mathf.Lerp(UnityEngine.Mathf.Log10(Min), UnityEngine.Mathf.Log10(Max), t));
        return UnityEngine.Mathf.Lerp(Min, Max, t);
    }

    public string ToText(float value)
    {
        if (Logarithmic && value >= 10f)
            return Prefix + UnityEngine.Mathf.Round(value).ToString("0");
        return Prefix + value.ToString(Format);
    }
}

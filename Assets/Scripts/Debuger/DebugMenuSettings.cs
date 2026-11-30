using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// ค่าตั้งของหน้า Debug ที่ผู้เล่นปรับเอง (ปุ่มลัด / layout) — เก็บใน PlayerPrefs (คนละเครื่องก็คนละค่า)
// การปลดล็อกกับการโชว์แถบย่อไม่จำ — เข้าเกมใหม่ต้องพิมพ์รหัสใหม่
[Serializable]
public class DebugMenuSettings
{
    private const string PrefKey = "Yantra.DebugMenu";
    private const int CurrentVersion = 2;

    [Serializable]
    public class KeyValue
    {
        public string id;
        public string value;
    }

    [Serializable]
    public class FloatValue
    {
        public string id;
        public float value;
    }

    public int version;
    public int quickSide = 1;      // 0 = ซ้าย, 1 = ขวา
    public int quickVertical = 1;  // 0 = บน, 1 = กลาง, 2 = ล่าง
    public bool quickCustom;       // ลากเมาส์ย้ายเอง — ใช้ quickX / quickY แทนตำแหน่งข้างบน
    public float quickX = 1f;
    public float quickY = 0.5f;
    public float quickScale = 1f;
    public float quickOpacity = 0.9f;
    public float menuScale = 1f;
    public bool toasts = true;
    public List<KeyValue> keys = new List<KeyValue>();
    public List<KeyValue> pins = new List<KeyValue>();
    public List<FloatValue> values = new List<FloatValue>();

    public static DebugMenuSettings Load()
    {
        string json = PlayerPrefs.GetString(PrefKey, "");
        if (!string.IsNullOrEmpty(json))
        {
            try
            {
                DebugMenuSettings loaded = JsonUtility.FromJson<DebugMenuSettings>(json);
                if (loaded != null)
                {
                    if (loaded.version < 2)
                    {
                        loaded.quickSide = 1;   // ค่าเริ่มใหม่ = ชิดขวา
                        loaded.quickCustom = false;
                    }
                    loaded.version = CurrentVersion;
                    return loaded;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[DebugMenu] อ่านค่าตั้งเก่าไม่ได้ เริ่มใหม่: {e.Message}");
            }
        }
        return new DebugMenuSettings { version = CurrentVersion };
    }

    public void Save()
    {
        PlayerPrefs.SetString(PrefKey, JsonUtility.ToJson(this));
        PlayerPrefs.Save();
    }

    public Key GetKey(string id, Key fallback)
    {
        KeyValue kv = Find(keys, id);
        if (kv == null)
            return fallback;
        return Enum.TryParse(kv.value, out Key key) ? key : fallback;
    }

    public void SetKey(string id, Key key) => Put(keys, id, key.ToString());

    public bool GetPinned(string id, bool fallback)
    {
        KeyValue kv = Find(pins, id);
        return kv == null ? fallback : kv.value == "1";
    }

    public void SetPinned(string id, bool pinned) => Put(pins, id, pinned ? "1" : "0");

    public bool TryGetValue(string id, out float value)
    {
        foreach (FloatValue v in values)
        {
            if (v.id == id)
            {
                value = v.value;
                return true;
            }
        }
        value = 0f;
        return false;
    }

    public void SetValue(string id, float value)
    {
        foreach (FloatValue v in values)
        {
            if (v.id == id)
            {
                v.value = value;
                return;
            }
        }
        values.Add(new FloatValue { id = id, value = value });
    }

    private static KeyValue Find(List<KeyValue> list, string id)
    {
        foreach (KeyValue kv in list)
            if (kv.id == id)
                return kv;
        return null;
    }

    private static void Put(List<KeyValue> list, string id, string value)
    {
        KeyValue kv = Find(list, id);
        if (kv == null)
            list.Add(new KeyValue { id = id, value = value });
        else
            kv.value = value;
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Flag ของผู้เล่นเปลี่ยนเป็นค่าที่ตั้ง → ขึ้น tutorial (ครั้งเดียว TutorialScreen จำให้)
// ตอนนี้ใช้กับปืนสี: เก็บปืนแดง/เขียว/ฟ้า = Flag RedDoor/GreenDoor/BlueDoor เป็นจริง → ขึ้น Tut_ColorGun
// วางไว้ที่ GameObject ที่เปิดอยู่ตลอดในฉากเกม เช่น Tutorial — ใส่ component แล้วรายการเติมให้เอง
public class FlagTutorial : MonoBehaviour
{
    [Serializable]
    public class Entry
    {
        public FlagSO Flag;
        [Tooltip("ขึ้นตอน Flag เปลี่ยนเป็นค่านี้")]
        public bool Value = true;
        public TutorialDataSO Tutorial;
    }

    [Tooltip("ว่าง = หา StateFlags จากผู้เล่น (tag Player) ให้เอง")]
    [SerializeField] private StateFlagsAccess _flags;

    [SerializeField] private List<Entry> _entries = new List<Entry>();

    [Tooltip("Flag เปลี่ยนแล้วรอกี่วินาทีค่อยขึ้น ให้ท่าหยิบเล่นจบก่อน")]
    [SerializeField, Min(0f)] private float _delay = 0.5f;

    private StateFlagsAccess _hooked;
    private float _nextFindTime;

    private void OnEnable() => TryHook();

    private void OnDisable()
    {
        if (_hooked != null)
            _hooked.FlagChanged -= HandleFlagChanged;
        _hooked = null;
    }

    // ผู้เล่นเกิดทีหลัง / ถูกสร้างใหม่ — หาใหม่ทุก 1 วิ จนกว่าจะเจอ
    private void Update()
    {
        if (_hooked == null && Time.unscaledTime >= _nextFindTime)
            TryHook();
    }

    private void TryHook()
    {
        _nextFindTime = Time.unscaledTime + 1f;

        StateFlagsAccess flags = _flags;
        if (flags == null)
        {
            GameObject player = GameObject.FindWithTag("Player");
            if (player != null)
                flags = player.transform.root.GetComponentInChildren<StateFlags>(true);
        }
        if (flags == null || flags == _hooked)
            return;

        if (_hooked != null)
            _hooked.FlagChanged -= HandleFlagChanged;
        _hooked = flags;
        _hooked.FlagChanged += HandleFlagChanged;
    }

    private void HandleFlagChanged(FlagSO flag, bool value)
    {
        if (!isActiveAndEnabled)
            return;

        foreach (Entry entry in _entries)
        {
            if (entry == null || entry.Flag != flag || entry.Value != value || entry.Tutorial == null)
                continue;
            if (TutorialScreen.HasSeen(entry.Tutorial))
                return;
            StartCoroutine(ShowLater(entry.Tutorial));
            return;
        }
    }

    private IEnumerator ShowLater(TutorialDataSO tutorial)
    {
        if (_delay > 0f)
            yield return new WaitForSeconds(_delay);
        TutorialScreen.TryShow(tutorial);
    }

#if UNITY_EDITOR
    // ใส่ component ครั้งแรก = เติมปืนสี 3 สีให้เลย
    private void Reset()
    {
        const string doors = "Assets/ScriptableObject/GamePlay/Door/";
        var tutorial = UnityEditor.AssetDatabase.LoadAssetAtPath<TutorialDataSO>(
            "Assets/Scripts/Subtitle/Tutorial/Data/Firearm/Tut_ColorGun.asset");

        _entries = new List<Entry>();
        foreach (string door in new[] { "RedDoor", "GreenDoor", "BlueDoor" })
        {
            _entries.Add(new Entry
            {
                Flag = UnityEditor.AssetDatabase.LoadAssetAtPath<FlagSO>(doors + door + ".asset"),
                Value = true,
                Tutorial = tutorial
            });
        }
    }
#endif
}

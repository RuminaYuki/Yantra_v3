using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// เก็บยันต์ใหม่ครั้งแรก → ขึ้น tutorial ของยันต์นั้น
// ฟัง SpellUnlocks.Unlocked — ยิงเฉพาะตอนปลดใหม่ (โหลดเซฟไม่ยิง) / ยันต์ละครั้งเดียว (TutorialScreen จำให้)
// วางไว้ที่ GameObject ไหนก็ได้ที่เปิดอยู่ตลอดในฉากเกม เช่น Tutorial — ใส่ component แล้วรายการยันต์เติมให้เอง
public class SpellUnlockTutorial : MonoBehaviour
{
    [Serializable]
    public class Entry
    {
        [Tooltip("spellId ใน Yant.asset — Homing Missile / Push (SelfHeal มี Tut_Yan ขึ้นจากบ้านพรานอยู่แล้ว)")]
        public string SpellId;
        public TutorialDataSO Tutorial;
    }

    [Tooltip("ว่าง = หาจากผู้เล่น (tag Player) ให้เอง")]
    [SerializeField] private SpellUnlocks _unlocks;

    [Tooltip("ขึ้นก่อนตอนเก็บยันต์ชิ้นแรก (สอนเปิดวงล้อ / วาดยันต์ เช่น Tut_Yan)\nว่าง = ไม่ใช้ (ถ้ามีจุดอื่นเปิดให้อยู่แล้ว)")]
    [SerializeField] private TutorialDataSO _firstYantra;

    [SerializeField] private List<Entry> _entries = new List<Entry>();

    [Tooltip("เก็บยันต์แล้วรอกี่วินาทีค่อยขึ้น ให้ท่าหยิบเล่นจบก่อน")]
    [SerializeField, Min(0f)] private float _delay = 0.6f;

    [Tooltip("บอกใน Console ถ้าเก็บยันต์ที่ไม่มีในรายการ (ไว้เช็คว่าพิมพ์ spellId ถูกไหม)")]
    [SerializeField] private bool _warnIfMissing;

    private SpellUnlocks _hooked;
    private float _nextFindTime;

    private void OnEnable() => TryHook();

    private void OnDisable()
    {
        if (_hooked != null)
            _hooked.Unlocked -= HandleUnlocked;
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

        SpellUnlocks unlocks = _unlocks;
        if (unlocks == null)
        {
            GameObject player = GameObject.FindWithTag("Player");
            if (player != null)
                unlocks = player.transform.root.GetComponentInChildren<SpellUnlocks>(true);
        }
        if (unlocks == null || unlocks == _hooked)
            return;

        if (_hooked != null)
            _hooked.Unlocked -= HandleUnlocked;
        _hooked = unlocks;
        _hooked.Unlocked += HandleUnlocked;
    }

    private void HandleUnlocked(string spellId)
    {
        if (isActiveAndEnabled)
            StartCoroutine(ShowLater(spellId));
    }

    private IEnumerator ShowLater(string spellId)
    {
        if (_delay > 0f)
            yield return new WaitForSeconds(_delay);

        // เข้าคิวต่อกันได้ — ขึ้นตัวสอนวงล้อก่อน แล้วค่อยตัวของยันต์นั้น
        if (_firstYantra != null)
            TutorialScreen.TryShow(_firstYantra);

        foreach (Entry entry in _entries)
        {
            if (entry == null || entry.Tutorial == null || entry.SpellId != spellId)
                continue;
            TutorialScreen.TryShow(entry.Tutorial);
            yield break;
        }

        if (_warnIfMissing)
            Debug.LogWarning($"[SpellUnlockTutorial] ยันต์ '{spellId}' ยังไม่มี tutorial ในรายการ", this);
    }

#if UNITY_EDITOR
    // ใส่ component ครั้งแรก = เติมรายการยันต์ที่มีให้เลย
    private void Reset()
    {
        const string folder = "Assets/Scripts/Subtitle/Tutorial/Data/Yantra/";
        _entries = new List<Entry>
        {
            NewEntry("Homing Missile", folder + "Tut_Homing.asset"),
            NewEntry("Push", folder + "Tut_Knockback.asset"),
        };
    }

    private static Entry NewEntry(string spellId, string path) => new Entry
    {
        SpellId = spellId,
        Tutorial = UnityEditor.AssetDatabase.LoadAssetAtPath<TutorialDataSO>(path)
    };
#endif
}

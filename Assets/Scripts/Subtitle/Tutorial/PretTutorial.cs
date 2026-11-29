using System.Collections;
using UnityEngine;

// เปรตเริ่มจ้องผู้เล่นครั้งแรก → ขึ้น Tut_Pret (ครั้งเดียว TutorialScreen จำให้)
// "เริ่มจ้อง" = มาตรตรวจจับของเปรต (PretDetectComponent) เริ่มทำงาน — ตาราง PPret ตั้งตอนเข้า EnterStare
// แค่อ่านค่าของเปรต ไม่แก้ตารางหรือ prefab ของทีม
// วางไว้ที่ GameObject ที่เปิดอยู่ตลอดในฉากเกม เช่น Tutorial — ช่อง Tutorial เติมให้เอง
public class PretTutorial : MonoBehaviour
{
    [SerializeField] private TutorialDataSO _tutorial;

    [Tooltip("เปรตเริ่มจ้องแล้วรอกี่วินาที ให้ผู้เล่นได้เห็นเปรตก่อนหน้าสอนขึ้น")]
    [SerializeField, Min(0f)] private float _delay = 1.5f;

    [Tooltip("เช็คหาเปรตทุกกี่วินาที")]
    [SerializeField, Min(0.1f)] private float _checkInterval = 0.5f;

    private float _nextCheckTime;
    private bool _triggered;

    private void Update()
    {
        if (_triggered || _tutorial == null || Time.unscaledTime < _nextCheckTime)
            return;
        _nextCheckTime = Time.unscaledTime + _checkInterval;

        // เคยเห็นแล้ว (เช่น โหลดเซฟ) ไม่ต้องเช็คอีก
        if (TutorialScreen.HasSeen(_tutorial))
        {
            _triggered = true;
            return;
        }

        foreach (PretDetectComponent pret in FindObjectsByType<PretDetectComponent>(FindObjectsSortMode.None))
        {
            if (!pret.IsDetecting)
                continue;
            _triggered = true;
            StartCoroutine(ShowLater());
            return;
        }
    }

    private IEnumerator ShowLater()
    {
        if (_delay > 0f)
            yield return new WaitForSeconds(_delay);
        TutorialScreen.TryShow(_tutorial);
    }

#if UNITY_EDITOR
    private void Reset()
    {
        _tutorial = UnityEditor.AssetDatabase.LoadAssetAtPath<TutorialDataSO>(
            "Assets/Scripts/Subtitle/Tutorial/Data/Enemy/Tut_Pret.asset");
    }
#endif
}

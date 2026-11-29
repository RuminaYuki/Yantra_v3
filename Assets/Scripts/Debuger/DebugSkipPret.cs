using UnityEngine;

// ปุ่ม Debug: ข้าม Pret ตัวที่ใกล้ผู้เล่นที่สุด
// ตั้ง Skip_Flag บน StateFlags ของ Pret → PPret_TransitionTable พาไป Any State → BackHome → Fade → DisableObject
// = ทางจบเดียวกับในเกม (BackHome ปิด OnTrigger_Flag → barrier ปลดล็อก + Nak หาย, หยุดเพลง Pret)
// BackHome ตั้ง Skip_Flag กลับเป็น false เอง ไม่งั้น Any State จะดึงกลับมา BackHome ไม่หยุด
// ไม่ได้ยิง OnSealed ของ Seal Spell Interact → quest / save ของด่านไม่เดิน
// ผูก OnClick ของปุ่มใน Debug panel → DebugSkipPret.SkipNearest
public class DebugSkipPret : MonoBehaviour
{
    [Tooltip("Skip_Flag ใน PPret_TransitionTable")]
    [SerializeField] private FlagSO _skipFlag;

    public void SkipNearest()
    {
        if (_skipFlag == null)
        {
            Debug.LogWarning("[DebugSkipPret] ยังไม่ได้ใส่ Skip Flag", this);
            return;
        }

        PlayerLocomotion player = PlayerLookup.Find<PlayerLocomotion>();
        if (player == null)
        {
            Debug.LogWarning("[DebugSkipPret] หาผู้เล่นไม่เจอ", this);
            return;
        }

        // Pret ที่ยังไม่โผล่ (EnemyGroup ถูก EnemyZoneActivator ปิดไว้) หรือจบไปแล้ว (DisableObject) ไม่ active — FindObjectsByType ไม่เจอ
        Vector3 playerPos = player.transform.position;
        StateFlags nearest = null;
        float nearestDistance = float.MaxValue;

        foreach (StateFlags pret in FindObjectsByType<StateFlags>())
        {
            if (!pret.Contains(_skipFlag))
                continue;

            float distance = Vector3.Distance(pret.transform.position, playerPos);
            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearest = pret;
            }
        }

        if (nearest == null)
        {
            Debug.LogWarning("[DebugSkipPret] ไม่มี Pret ที่ active อยู่ในฉาก", this);
            return;
        }

        nearest.Set(_skipFlag, true);
        Debug.Log($"[DebugSkipPret] ข้าม {nearest.name} (ห่าง {nearestDistance:0.0} ม.)", nearest);
    }
}

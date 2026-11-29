using System.Collections.Generic;
using UnityEngine;

// บอกระบบอื่นว่ามี shot กำลังยืมกล้องอยู่ (เช่น QuestDissolveRevealShot พากล้องไปดูรากสลาย)
// ExamineCameraFocus จะรอให้ปล่อยก่อน แล้วค่อยพากล้องกลับหาผู้เล่น
public static class CameraShotLock
{
    static readonly HashSet<object> Owners = new HashSet<object>();

    public static bool IsHeld => Owners.Count > 0;

    public static void Acquire(object owner) => Owners.Add(owner);
    public static void Release(object owner) => Owners.Remove(owner);

    // โปรเจกต์ปิด Domain Reload ตอนกด Play ค่า static จะค้างจากรอบก่อน ต้องล้างเอง
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOwners() => Owners.Clear();
}

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// ปิดปุ่มต่อสู้ / หยิบของ ระหว่างที่มี shot ยืมกล้องอยู่ (CameraShotLock)
// เช่น ตอนกล้องตัดไปมุมกว้างดูรากสลายหลังผนึกต้นไม้ (QuestDissolveRevealShot) — กันผู้เล่นต่อยลมระหว่างคัต
// สร้างตัวเองอัตโนมัติ ไม่ต้องวางในฉาก
public sealed class CameraShotCombatBlock : MonoBehaviour
{
    private static readonly string[] BlockedActions =
    {
        "Attack", "Aim", "Shot", "Spell", "Effect", "Block", "EquipGun", "Reload", "DrawYant", "Interact", "Jump"
    };

    private readonly List<InputAction> _disabled = new List<InputAction>();
    private readonly List<InputAction> _scratch = new List<InputAction>();
    private bool _blocking;
    private float _nextSweep;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (FindAnyObjectByType<CameraShotCombatBlock>() != null) return;
        var go = new GameObject("[CameraShotCombatBlock]");
        DontDestroyOnLoad(go);
        go.AddComponent<CameraShotCombatBlock>();
    }

    private void Update()
    {
        if (CameraShotLock.IsHeld)
        {
            // ระบบอื่นอาจเปิดปุ่มคืนระหว่างคัต — ปิดซ้ำเป็นระยะ
            if (!_blocking || Time.unscaledTime >= _nextSweep)
            {
                _blocking = true;
                _nextSweep = Time.unscaledTime + 0.2f;
                DisableCombat();
            }
        }
        else if (_blocking)
        {
            _blocking = false;
            Restore();
        }
    }

    private void OnDisable()
    {
        if (!_blocking) return;
        _blocking = false;
        Restore();
    }

    private void DisableCombat()
    {
        _scratch.Clear();
        InputSystem.ListEnabledActions(_scratch);
        foreach (InputAction action in _scratch)
        {
            if (action.actionMap == null || action.actionMap.name != "Player") continue;
            if (System.Array.IndexOf(BlockedActions, action.name) < 0) continue;
            action.Disable();
            if (!_disabled.Contains(action)) _disabled.Add(action);
        }
    }

    private void Restore()
    {
        foreach (InputAction action in _disabled)
        {
            try { action?.Enable(); }
            catch (System.Exception) { }
        }
        _disabled.Clear();
    }
}

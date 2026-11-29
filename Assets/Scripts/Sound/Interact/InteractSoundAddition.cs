using SDFcl.GamePlay.Interactable;
using UnityEngine;

// เสียงตอนกด E กับของ (หยิบยันต์ / หยิบปืน กระสุน / เปิดอ่านโน้ต)
// ใส่บน GameObject เดียวกับ Interactor (LeverInteractor / ButtonInteractor) แบบเดียวกับ Addition ตัวอื่น
// ฟัง OnInteract / OnEndInteract เอง ไม่แก้ระบบ interact ของเพื่อน
[DisallowMultipleComponent]
public class InteractSoundAddition : MonoBehaviour
{
    [Tooltip("เสียงตอนกด E (หยิบของ / เปิดโน้ต)")]
    [SerializeField] private SoundID _interactSound;

    [Tooltip("เสียงตอนเลิก (ปิดโน้ต) — ว่าง = ไม่มีเสียง\nของที่หยิบแล้วหายไปเลย ปล่อยว่างไว้")]
    [SerializeField] private SoundID _endSound;

    [Tooltip("จุดที่เสียงดัง — ว่าง = ตัวนี้")]
    [SerializeField] private Transform _soundPoint;

    [Tooltip("กันเสียงเบิ้ลตอนกดรัว (วินาที)")]
    [SerializeField, Min(0f)] private float _cooldown = 0.15f;

    private Iinteractor _interactor;
    private bool _isOpen;
    private float _lastPlayTime = -999f;

    private void Awake()
    {
        _interactor = GetComponent<Iinteractor>();
        if (_interactor == null)
            Debug.LogWarning($"[InteractSound] {name} ไม่มี Interactor บนตัวเดียวกัน (LeverInteractor / ButtonInteractor) — จะไม่มีเสียง", this);
    }

    private void OnEnable()
    {
        if (_interactor == null)
            return;
        _interactor.OnInteract += HandleInteract;
        _interactor.OnEndInteract += HandleEndInteract;
    }

    private void OnDisable()
    {
        if (_interactor == null)
            return;
        _interactor.OnInteract -= HandleInteract;
        _interactor.OnEndInteract -= HandleEndInteract;
        _isOpen = false;
    }

    private void HandleInteract(GameObject _)
    {
        _isOpen = true;
        Play(_interactSound);
    }

    // LeverInteractor ส่ง OnEndInteract ตอนโดนปิดด้วย — เล่นเสียงปิดเฉพาะตอนที่เปิดอยู่จริง
    private void HandleEndInteract(GameObject _)
    {
        if (!_isOpen)
            return;
        _isOpen = false;
        Play(_endSound);
    }

    private void Play(SoundID id)
    {
        // ฉากเทสที่ไม่มี SoundManager จะเงียบเฉยๆ ไม่พัง
        if (id == null || SoundManager.Instance == null)
            return;
        if (Time.time - _lastPlayTime < _cooldown)
            return;

        _lastPlayTime = Time.time;
        Transform point = _soundPoint != null ? _soundPoint : transform;
        SoundManager.Instance.PlaySFX(id, point.position);
    }
}

using SDFcl.GamePlay.Interactable;
using UnityEngine;

// เสียงหัวใจเปรต — เต้นตุบ-ตับ ยิ่งเดินเข้าใกล้ยิ่งดังและถี่ (แบบเดียวกับฉากจบ แต่มีแค่เสียงหัวใจ)
// ใช้ระบบเสียงของเกม (SoundID ใน Lib_Pret) / Interact เสร็จ (ท่าจบ) → เปรตร้อง แล้วหัวใจหยุดเต้น
// วางบนตัวแม่ของหัวใจ (Pret Heath) — หา Interactor ในลูกให้เอง
public class PretHeartAudio : MonoBehaviour, IRestoreAfterLeverUsed
{
    [Tooltip("จุดที่เสียงออก — เว้นว่าง = ตัว Interactor")]
    [SerializeField] private Transform _heart;

    [Header("หัวใจเต้น")]
    [Tooltip("เสียง \"ตุบ\"")]
    [SerializeField] private SoundID _lub;

    [Tooltip("เสียง \"ตับ\" — ว่าง = ใช้ตุบซ้ำ")]
    [SerializeField] private SoundID _dub;

    [Tooltip("เริ่มได้ยินเมื่อเข้าใกล้กว่านี้ (เมตร)")]
    [SerializeField, Min(1f)] private float _radius = 15f;
    [SerializeField, Min(0.1f)] private float _slowInterval = 1.2f;
    [SerializeField, Min(0.1f)] private float _fastInterval = 0.5f;
    [SerializeField, Range(0f, 1f)] private float _minVolume = 0.2f;
    [SerializeField, Range(0f, 1f)] private float _maxVolume = 1f;

    [Header("Interact เสร็จ (ท่าจบแล้ว)")]
    [SerializeField] private SoundID _scream;

    [Tooltip("Interact เสร็จแล้วหัวใจหยุดเต้น")]
    [SerializeField] private bool _stopOnInteract = true;

    [Header("โหลดเซฟ")]
    [Tooltip("ท่าหัวใจตายใน Animator — โหลดเซฟที่ดึงคันโยกไปแล้ว จะข้ามไปท่านี้ทันที (ไม่เล่นท่าตาย ไม่ร้อง)")]
    [SerializeField] private string _deadState = "Heart_Dead";

    private Iinteractor _interactor;
    private Transform _player;
    private float _nextFind;
    private float _nextBeat;
    private float _tension;
    private int _beat;
    private bool _interacting;
    private bool _stopped;
    private bool _screamed;
    private bool _pendingDeadPose;

    /// <summary>คันโยกของหัวใจนี้ (หาได้แม้ object ยังไม่เคยเปิด)</summary>
    public Iinteractor Interactor => _interactor ??= GetComponentInChildren<Iinteractor>(true);

    // LevelProgressSaveable: คันโยกของหัวใจนี้ถูกดึงไปแล้วในเซฟ
    public void RestoreAfterLeverUsed(GameObject lever)
    {
        if (Interactor is Component c && c != null && c.gameObject == lever)
            RestoreDead();
    }

    /// <summary>ใช้ตอนโหลดเซฟเท่านั้น: หัวใจที่ดึงคันโยกไปแล้ว — หยุดเต้นทันที ไม่ร้อง ข้ามไปท่าตาย</summary>
    public void RestoreDead()
    {
        _interacting = false;
        _screamed = true;
        if (_stopOnInteract)
            _stopped = true;
        _pendingDeadPose = true;
        TryApplyDeadPose();
    }

    // Animator ต้องเปิดอยู่ถึงจะสั่ง Play ได้ — ยังไม่พร้อมก็ลองใหม่ใน Update
    private void TryApplyDeadPose()
    {
        if (!_pendingDeadPose)
            return;
        if (string.IsNullOrEmpty(_deadState))
        {
            _pendingDeadPose = false;
            return;
        }

        int hash = Animator.StringToHash(_deadState);
        bool allReady = true;
        foreach (Animator animator in GetComponentsInChildren<Animator>(true))
        {
            if (animator == null)
                continue;
            if (!animator.isActiveAndEnabled || animator.runtimeAnimatorController == null)
            {
                allReady = false;
                continue;
            }
            if (!animator.HasState(0, hash))
                continue;

            animator.Play(hash, 0, 1f); // ท้ายท่าตายเลย
            _pendingDeadPose = false;
            return;
        }

        if (allReady)
        {
            _pendingDeadPose = false;
            Debug.LogWarning($"[PretHeartAudio] ไม่พบท่า '{_deadState}' ใน Animator ใต้ {name}", this);
        }
    }

    private void Awake()
    {
        _interactor = GetComponentInChildren<Iinteractor>(true);
        if (_heart == null)
            _heart = _interactor is Component component ? component.transform : transform;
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
    }

    private void Update()
    {
        if (_pendingDeadPose)
            TryApplyDeadPose();

        if (_stopped || _lub == null || SoundManager.Instance == null)
            return;

        FindPlayer();
        float target = 0f;
        if (_player != null)
            target = 1f - Mathf.Clamp01(Vector3.Distance(_player.position, _heart.position) / _radius);
        _tension = Mathf.MoveTowards(_tension, target, Time.deltaTime * 2f);

        if (_tension < 0.02f || Time.time < _nextBeat)
            return;

        // คู่ = ตุบ / คี่ = ตับ — ตุบ→ตับ เว้นสั้น ตับ→ตุบ เว้นยาว
        SoundID id = _beat % 2 == 1 && _dub != null ? _dub : _lub;
        SFXHandle handle = SoundManager.Instance.PlaySFXAttachedTracked(id, _heart, out _);
        handle.SetVolumeMultiplier(Mathf.Lerp(_minVolume, _maxVolume, _tension));

        float interval = Mathf.Lerp(_slowInterval, _fastInterval, _tension);
        float gap = _beat % 2 == 0 ? interval * 0.35f : interval * 0.65f;
        _beat++;
        _nextBeat = Time.time + gap;
    }

    private void HandleInteract(GameObject rootPlayer) => _interacting = true;

    // ท่า Interact เล่นจบ = กดสำเร็จแล้ว
    private void HandleEndInteract(GameObject rootPlayer)
    {
        if (!_interacting)
            return;
        _interacting = false;

        if (!_screamed && _scream != null && SoundManager.Instance != null)
        {
            _screamed = true;
            SoundManager.Instance.PlaySFX(_scream, _heart.position);
        }

        if (_stopOnInteract)
            _stopped = true;
    }

    private void FindPlayer()
    {
        if (_player != null || Time.time < _nextFind)
            return;
        _nextFind = Time.time + 1f;
        PlayerLocomotion locomotion = PlayerLookup.Find<PlayerLocomotion>();
        if (locomotion != null)
            _player = locomotion.transform;
    }
}

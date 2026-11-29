using UnityEngine;

// เสียงตอนโดนมือ (นาค) จับ — วางบน GameObject เดียวกับ GrabQTEInteractAddition (GrabQTE)
// ฟัง event ของ QTE เอง ไม่ต้องลากต่อใน Inspector (แบบเดียวกับ GrabQTEFeedback)
//   จับ   → Grab + เริ่มเสียงวนตอนโดนจับ (สำลัก / ดิ้น)
//   กด E  → Mash (กดรัวได้ แต่ไม่ดังถี่เกิน Mash Cooldown)
//   หลุด  → หยุดเสียงวน + Escape
//   แพ้   → หยุดเสียงวน + Fail
// เสียงรินเล่นซ้อนอีกชั้น (ออกช่อง Voice ตาม Lib_Nak) — รินร้องได้ทีละเสียง ร้อง / ฮึดอยู่ = หรี่เสียงสำลักของรินลง
[RequireComponent(typeof(GrabQTEInteractAddition))]
public class GrabQTESound : MonoBehaviour
{
    [Tooltip("ตอนมือคว้าตัวผู้เล่น")]
    [SerializeField] private SoundID _grab;

    [Tooltip("วนตลอดที่โดนจับ — เช่น เสียงสำลัก")]
    [SerializeField] private SoundID _holdLoop;

    [Tooltip("ทุกครั้งที่กด E ดิ้น")]
    [SerializeField] private SoundID _mash;

    [Tooltip("กด E รัว ๆ ดังได้ถี่สุดทุกกี่วินาที")]
    [SerializeField, Min(0f)] private float _mashCooldown = 0.08f;

    [Tooltip("ดิ้นหลุด")]
    [SerializeField] private SoundID _escape;

    [Tooltip("ดิ้นไม่หลุด")]
    [SerializeField] private SoundID _fail;

    [Tooltip("เสียงวนค่อย ๆ ดังขึ้น / เบาลง (วินาที)")]
    [SerializeField, Min(0f)] private float _loopFade = 0.25f;

    [Header("เสียงริน — ว่างได้")]
    [Tooltip("ตอนโดนคว้า — ร้องตกใจ")]
    [SerializeField] private SoundID _rinGrab;

    [Tooltip("วนตลอดที่โดนจับ — รินสำลัก")]
    [SerializeField] private SoundID _rinHoldLoop;

    [Tooltip("ตอนกด E — เสียงฮึด")]
    [SerializeField] private SoundID _rinEffort;

    [Tooltip("ฮึดได้ถี่สุดทุกกี่วินาที — กด E รัวได้ทุก 0.08 วิ ถ้าฮึดทุกครั้งจะฟังเป็นก้อนเดียว")]
    [SerializeField, Min(0f)] private float _rinEffortCooldown = 0.7f;

    [Tooltip("ตอนโดนตัดเลือด — ร้องเจ็บ (ข้ามถ้ารินกำลังร้องอย่างอื่นอยู่)")]
    [SerializeField] private SoundID _rinHurt;

    [SerializeField, Min(0f)] private float _rinHurtCooldown = 1.5f;

    [Tooltip("ดิ้นหลุด — หอบ + บ่น")]
    [SerializeField] private SoundID _rinEscape;

    [Tooltip("ดิ้นไม่หลุด — ร้องเจ็บ")]
    [SerializeField] private SoundID _rinFail;

    [Tooltip("ตอนรินร้อง / ฮึด หรี่เสียงสำลักเหลือเท่าไหร่ (คนเดียวออกสองเสียงพร้อมกันไม่ได้)")]
    [SerializeField, Range(0f, 1f)] private float _rinLoopDuck = 0.2f;

    private GrabQTEInteractAddition _qte;
    private SFXHandle _loop;
    private float _nextMashTime;

    private SFXHandle _rinLoop;
    private SFXHandle _rinVoice;
    private float _nextEffortTime;
    private float _nextHurtTime;
    private float _rinLoopRestoreTime = -1f;

    private void Awake()
    {
        _qte = GetComponent<GrabQTEInteractAddition>();
    }

    private void OnEnable()
    {
        _qte.OnStarted.AddListener(HandleStarted);
        _qte.OnMash.AddListener(HandleMash);
        _qte.OnDamageTick.AddListener(HandleDamageTick);
        _qte.OnEscaped.AddListener(HandleEscaped);
        _qte.OnFailed.AddListener(HandleFailed);
        GrabQTEInteractAddition.AnyEnded += HandleEnded;
    }

    private void OnDisable()
    {
        _qte.OnStarted.RemoveListener(HandleStarted);
        _qte.OnMash.RemoveListener(HandleMash);
        _qte.OnDamageTick.RemoveListener(HandleDamageTick);
        _qte.OnEscaped.RemoveListener(HandleEscaped);
        _qte.OnFailed.RemoveListener(HandleFailed);
        GrabQTEInteractAddition.AnyEnded -= HandleEnded;

        // เสียงวนไม่คืนลำโพงเอง — ไม่หยุด = เสียโควต้า pool ถาวร
        StopLoop(ref _loop, 0f);
        StopLoop(ref _rinLoop, 0f);
        _rinLoopRestoreTime = -1f;
    }

    // เสียงรินร้องจบแล้ว — ดันเสียงสำลักกลับขึ้นมา
    private void Update()
    {
        if (_rinLoopRestoreTime < 0f || Time.time < _rinLoopRestoreTime)
            return;
        _rinLoopRestoreTime = -1f;
        _rinLoop.FadeToVolumeMultiplier(1f, 0.15f);
    }

    private void HandleStarted()
    {
        Play(_grab);
        StartLoop(_holdLoop, ref _loop);
        StartLoop(_rinHoldLoop, ref _rinLoop);

        _nextEffortTime = 0f;
        _nextHurtTime = Time.time + _rinHurtCooldown;
        PlayRin(_rinGrab);
    }

    private void HandleMash()
    {
        if (Time.time >= _nextMashTime)
        {
            _nextMashTime = Time.time + _mashCooldown;
            Play(_mash);
        }

        if (Time.time >= _nextEffortTime && !_rinVoice.IsPlaying)
        {
            _nextEffortTime = Time.time + _rinEffortCooldown;
            PlayRin(_rinEffort);
        }
    }

    private void HandleDamageTick()
    {
        if (Time.time < _nextHurtTime || _rinVoice.IsPlaying)
            return;
        _nextHurtTime = Time.time + _rinHurtCooldown;
        PlayRin(_rinHurt);
    }

    private void HandleEscaped()
    {
        StopLoop(ref _loop, _loopFade);
        StopLoop(ref _rinLoop, _loopFade);
        Play(_escape);
        PlayRin(_rinEscape);
    }

    private void HandleFailed()
    {
        StopLoop(ref _loop, _loopFade);
        StopLoop(ref _rinLoop, _loopFade);
        Play(_fail);
        PlayRin(_rinFail);
    }

    // กันเสียงวนค้าง ถ้า QTE จบด้วยทางอื่น (โดนสั่งหยุดกลางคัน)
    private void HandleEnded(GrabQTEInteractAddition qte)
    {
        if (qte != _qte)
            return;
        StopLoop(ref _loop, _loopFade);
        StopLoop(ref _rinLoop, _loopFade);
    }

    private void Play(SoundID id)
    {
        if (id == null || SoundManager.Instance == null)
            return;
        SoundManager.Instance.PlaySFXAttached(id, transform);
    }

    // รินร้องได้ทีละเสียง — เสียงใหม่ตัดเสียงเก่า แล้วหรี่เสียงสำลักไว้จนร้องจบ
    private void PlayRin(SoundID id)
    {
        if (id == null || SoundManager.Instance == null)
            return;

        _rinVoice.Stop();
        _rinVoice = SoundManager.Instance.PlaySFXAttachedTracked(id, transform, out float duration);
        if (!_rinLoop.IsValid || duration <= 0f)
            return;

        _rinLoop.FadeToVolumeMultiplier(_rinLoopDuck, 0.05f);
        _rinLoopRestoreTime = Time.time + duration;
    }

    private void StartLoop(SoundID id, ref SFXHandle handle)
    {
        if (id == null || SoundManager.Instance == null)
            return;

        handle.Stop();
        handle = SoundManager.Instance.PlayLoopSFXForeverAttached(id, transform);
        if (handle.IsValid && _loopFade > 0f)
        {
            handle.SetVolumeMultiplier(0f);
            handle.FadeToVolumeMultiplier(1f, _loopFade);
        }
    }

    private static void StopLoop(ref SFXHandle handle, float fade)
    {
        if (!handle.IsValid)
            return;

        if (fade > 0f)
            handle.FadeOutAndStop(fade);
        else
            handle.Stop();
        handle = SFXHandle.None;
    }
}

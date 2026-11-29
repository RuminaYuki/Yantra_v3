using UnityEngine;

// เสียงตอนโดนมือ (นาค) จับ — วางบน GameObject เดียวกับ GrabQTEInteractAddition (GrabQTE)
// ฟัง event ของ QTE เอง ไม่ต้องลากต่อใน Inspector (แบบเดียวกับ GrabQTEFeedback)
//   จับ   → Grab + เริ่มเสียงวนตอนโดนจับ (สำลัก / ดิ้น)
//   กด E  → Mash (กดรัวได้ แต่ไม่ดังถี่เกิน Mash Cooldown)
//   หลุด  → หยุดเสียงวน + Escape
//   แพ้   → หยุดเสียงวน + Fail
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

    private GrabQTEInteractAddition _qte;
    private SFXHandle _loop;
    private float _nextMashTime;

    private void Awake()
    {
        _qte = GetComponent<GrabQTEInteractAddition>();
    }

    private void OnEnable()
    {
        _qte.OnStarted.AddListener(HandleStarted);
        _qte.OnMash.AddListener(HandleMash);
        _qte.OnEscaped.AddListener(HandleEscaped);
        _qte.OnFailed.AddListener(HandleFailed);
        GrabQTEInteractAddition.AnyEnded += HandleEnded;
    }

    private void OnDisable()
    {
        _qte.OnStarted.RemoveListener(HandleStarted);
        _qte.OnMash.RemoveListener(HandleMash);
        _qte.OnEscaped.RemoveListener(HandleEscaped);
        _qte.OnFailed.RemoveListener(HandleFailed);
        GrabQTEInteractAddition.AnyEnded -= HandleEnded;

        // เสียงวนไม่คืนลำโพงเอง — ไม่หยุด = เสียโควต้า pool ถาวร
        StopLoop(0f);
    }

    private void HandleStarted()
    {
        Play(_grab);
        StartLoop();
    }

    private void HandleMash()
    {
        if (Time.time < _nextMashTime)
            return;
        _nextMashTime = Time.time + _mashCooldown;
        Play(_mash);
    }

    private void HandleEscaped()
    {
        StopLoop(_loopFade);
        Play(_escape);
    }

    private void HandleFailed()
    {
        StopLoop(_loopFade);
        Play(_fail);
    }

    // กันเสียงวนค้าง ถ้า QTE จบด้วยทางอื่น (โดนสั่งหยุดกลางคัน)
    private void HandleEnded(GrabQTEInteractAddition qte)
    {
        if (qte == _qte)
            StopLoop(_loopFade);
    }

    private void Play(SoundID id)
    {
        if (id == null || SoundManager.Instance == null)
            return;
        SoundManager.Instance.PlaySFXAttached(id, transform);
    }

    private void StartLoop()
    {
        if (_holdLoop == null || SoundManager.Instance == null)
            return;

        _loop.Stop();
        _loop = SoundManager.Instance.PlayLoopSFXForeverAttached(_holdLoop, transform);
        if (_loop.IsValid && _loopFade > 0f)
        {
            _loop.SetVolumeMultiplier(0f);
            _loop.FadeToVolumeMultiplier(1f, _loopFade);
        }
    }

    private void StopLoop(float fade)
    {
        if (!_loop.IsValid)
            return;

        if (fade > 0f)
            _loop.FadeOutAndStop(fade);
        else
            _loop.Stop();
        _loop = SFXHandle.None;
    }
}

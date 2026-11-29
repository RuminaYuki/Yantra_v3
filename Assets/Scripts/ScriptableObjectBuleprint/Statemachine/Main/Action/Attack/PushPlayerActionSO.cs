using UnityEngine;
using Yuki.Learning.StateMachine;
using Yuki.Learning.StateMachine.ScriptableObjects;

// ผลักผู้เล่นออกจากตัวละคร — ยิ่งใกล้ยิ่งแรง ไกลกว่า Radius ไม่โดน
//   Impulse    = กระแทกทีเดียวตอนเข้า state (ใส่ใน Timed Action ให้ตรงจังหวะท่า)
//   Continuous = ค่อย ๆ ดันออกตลอด state (ผู้เล่นเดินสู้ได้)
// Self Anchor ว่าง = จุดศูนย์กลางคือตัวละครเจ้าของ state machine
[UseSelfAnchor]
[CreateAssetMenu(
    fileName = "PushPlayer_Action",
    menuName = "YUKI Learning State Machine/StateMachineList/Actions/Attack/Push Player")]
public class PushPlayerActionSO : StateActionSO
{
    public enum PushMode
    {
        Impulse,
        Continuous
    }

    [SerializeField] private PushMode _mode = PushMode.Impulse;

    [Tooltip("ผู้เล่นอยู่ไกลกว่านี้ (เมตร) ไม่โดนผลัก")]
    [SerializeField, Min(0.1f)] private float _radius = 6f;

    [Tooltip("ความเร็วผลักตอนชิดตัว (เมตร/วินาที) — Impulse = ความเร็วตอนกระเด็น / Continuous = ความเร็วไหลออก")]
    [SerializeField, Min(0f)] private float _strength = 12f;

    [Tooltip("แรงที่ขอบวง เทียบกับตอนชิดตัว")]
    [SerializeField, Range(0f, 1f)] private float _edgeStrength = 0.4f;

    [Tooltip("Impulse: เบรกเร็วแค่ไหน (เมตร/วินาที²) — มาก = กระเด็นสั้น")]
    [SerializeField, Min(0.1f)] private float _deceleration = 22f;

    [Tooltip("เสียงตอนผู้เล่นโดนผลัก (ครั้งเดียวต่อ state)")]
    [SerializeField] private SoundID _sound;

    [Tooltip("เสียงรินร้องตอนโดนผลัก (ไม่ใส่ก็ได้)")]
    [SerializeField] private SoundID _playerVoice;

    protected override StateAction OnCreateAction(StateMachine stateMachine)
    {
        return new PushPlayerAction(_mode, _radius, _strength, _edgeStrength, _deceleration, _sound, _playerVoice);
    }
}

public class PushPlayerAction : StateAction
{
    private readonly PushPlayerActionSO.PushMode _mode;
    private readonly float _radius;
    private readonly float _strength;
    private readonly float _edgeStrength;
    private readonly float _deceleration;
    private readonly SoundID _sound;
    private readonly SoundID _playerVoice;

    private AnchorReference<Transform> _from;
    private CharacterController _player;
    private bool _feedbackPlayed;

    public PushPlayerAction(PushPlayerActionSO.PushMode mode, float radius, float strength, float edgeStrength,
                            float deceleration, SoundID sound, SoundID playerVoice)
    {
        _mode = mode;
        _radius = radius;
        _strength = strength;
        _edgeStrength = edgeStrength;
        _deceleration = deceleration;
        _sound = sound;
        _playerVoice = playerVoice;
    }

    public override void Awake(StateMachine stateMachine)
    {
        _from = new AnchorReference<Transform>(stateMachine, this);
    }

    public override void OnStateEnter()
    {
        _feedbackPlayed = false;
        if (_mode == PushPlayerActionSO.PushMode.Impulse)
            Push(0f);
    }

    public override void OnUpdate()
    {
        if (_mode == PushPlayerActionSO.PushMode.Continuous)
            Push(Time.DeltaTime);
    }

    private void Push(float deltaTime)
    {
        if (!_from.TryGet(out Transform from) || !TryGetPlayer(out CharacterController player))
            return;

        Vector3 away = player.transform.position - from.position;
        away.y = 0f;
        float distance = away.magnitude;
        if (distance > _radius)
            return;

        Vector3 direction = distance > 0.05f ? away / distance : Flat(from.forward);
        float speed = _strength * Mathf.Lerp(1f, _edgeStrength, distance / _radius);

        PlayerShove shove = PlayerShove.Get(player);
        if (_mode == PushPlayerActionSO.PushMode.Impulse)
            shove.Impulse(direction * speed, _deceleration);
        else
            shove.Nudge(direction * (speed * deltaTime));

        PlayFeedback(player.transform);
    }

    private bool TryGetPlayer(out CharacterController player)
    {
        if (_player == null)
        {
            PlayerLocomotion locomotion = PlayerLookup.Find<PlayerLocomotion>();
            if (locomotion != null)
                _player = locomotion.GetComponent<CharacterController>();
        }

        player = _player;
        return player != null;
    }

    private void PlayFeedback(Transform player)
    {
        if (_feedbackPlayed || SoundManager.Instance == null)
            return;

        _feedbackPlayed = true;
        if (_sound != null)
            SoundManager.Instance.PlaySFX(_sound, player.position);
        if (_playerVoice != null)
            SoundManager.Instance.PlaySFXAttached(_playerVoice, player);
    }

    private static Vector3 Flat(Vector3 direction)
    {
        direction.y = 0f;
        return direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
    }
}

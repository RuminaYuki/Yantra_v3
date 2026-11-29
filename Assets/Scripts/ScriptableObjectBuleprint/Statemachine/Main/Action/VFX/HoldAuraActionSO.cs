using UnityEngine;
using Yuki.Learning.StateMachine;
using Yuki.Learning.StateMachine.ScriptableObjects;

// ออร่ารอบตัว (TaniAuraFX) ติดค้างตลอด state ที่ใส่ — ออกจาก state แล้วค่อย ๆ จางเอง
// ใส่ prefab เดียวกันหลาย state ได้ จะใช้ตัวเดิมต่อกันไม่สร้างซ้ำ
// Self Anchor ว่าง = ติดตัวละครเจ้าของ state machine
[UseSelfAnchor]
[CreateAssetMenu(
    fileName = "HoldAura_Action",
    menuName = "YUKI Learning State Machine/StateMachineList/Actions/VFX/Hold Aura")]
public class HoldAuraActionSO : StateActionSO
{
    [SerializeField] private TaniAuraFX _aura;

    [Tooltip("เลื่อนจากตัวละคร (เมตร ตามแกนตัวละคร)")]
    [SerializeField] private Vector3 _offset;

    protected override StateAction OnCreateAction(StateMachine stateMachine)
    {
        return new HoldAuraAction(_aura, _offset);
    }
}

public class HoldAuraAction : StateAction
{
    private readonly TaniAuraFX _prefab;
    private readonly Vector3 _offset;
    private AnchorReference<Transform> _at;
    private TaniAuraFX _aura;

    public HoldAuraAction(TaniAuraFX prefab, Vector3 offset)
    {
        _prefab = prefab;
        _offset = offset;
    }

    public override void Awake(StateMachine stateMachine)
    {
        _at = new AnchorReference<Transform>(stateMachine, this);
    }

    public override void OnStateEnter() => Hold();

    public override void OnUpdate() => Hold();

    private void Hold()
    {
        if (_aura == null && _prefab != null && _at.TryGet(out Transform at))
        {
            Transform existing = at.Find(_prefab.name);
            if (existing == null || !existing.TryGetComponent(out _aura))
            {
                _aura = Object.Instantiate(_prefab, at);
                _aura.name = _prefab.name;
                _aura.transform.localPosition = _offset;
                _aura.transform.localRotation = Quaternion.identity;
            }
        }

        if (_aura != null)
            _aura.Hold();
    }
}

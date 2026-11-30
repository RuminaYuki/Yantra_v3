using UnityEngine;
using Yuki.Learning.StateMachine;
using Yuki.Learning.StateMachine.ScriptableObjects;

// คูณดาเมจที่ตัวเองโดนระหว่างอยู่ใน state นี้ (เช่น ตานีตอนพัก / เซ โดนหมัด x2) — ออกจาก state แล้วกลับเป็น x1
[UseSelfAnchor]
[RequiresOwnerComponent(typeof(Health))]
[CreateAssetMenu(
    fileName = "SetDamageTakenMultiplier_Action",
    menuName = "YUKI Learning State Machine/StateMachineList/Actions/Health/Set Damage Taken Multiplier")]
public class SetDamageTakenMultiplierActionSO : StateActionSO
{
    [SerializeField, Min(0f)] private float _multiplier = 2f;

    [Tooltip("ออกจาก state แล้วกลับเป็น x1")]
    [SerializeField] private bool _resetOnExit = true;

    [Tooltip("ติ๊ก = คูณเฉพาะดาเมจหมัด (ปืน / เวท / อื่น ๆ ปกติ)\nไม่ติ๊ก = คูณดาเมจทุกอย่าง")]
    [SerializeField] private bool _meleeOnly = true;

    protected override StateAction OnCreateAction(StateMachine stateMachine)
    {
        return new SetDamageTakenMultiplierAction(_multiplier, _resetOnExit, _meleeOnly);
    }
}

public class SetDamageTakenMultiplierAction : StateAction
{
    private readonly float _multiplier;
    private readonly bool _resetOnExit;
    private readonly bool _meleeOnly;
    private AnchorReference<Health> _health;

    public SetDamageTakenMultiplierAction(float multiplier, bool resetOnExit, bool meleeOnly)
    {
        _multiplier = multiplier;
        _resetOnExit = resetOnExit;
        _meleeOnly = meleeOnly;
    }

    public override void Awake(StateMachine stateMachine)
    {
        _health = new AnchorReference<Health>(stateMachine, this);
    }

    public override void OnStateEnter()
    {
        if (_health.TryGet(out Health health))
            Apply(health, _multiplier);
    }

    public override void OnUpdate() { }

    public override void OnStateExit()
    {
        if (_resetOnExit && _health.TryGet(out Health health))
            Apply(health, 1f);
    }

    private void Apply(Health health, float multiplier)
    {
        if (_meleeOnly)
            health.SetMeleeDamageTakenMultiplier(multiplier);
        else
            health.SetDamageTakenMultiplier(multiplier);
    }
}

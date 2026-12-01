using UnityEngine;
using Yuki.Learning.StateMachine;
using Yuki.Learning.StateMachine.ScriptableObjects;

// ใส่ใน State ท่าพุ่งปกติของตานี (DashAttackExecute_State)
// อยู่ใน State = ขอบเรืองแดง + ออร่าแดง / ตอนพุ่งเร็ว = เงาตามตัว + แสงแตกตอนออกตัว (ใช้ของ TaneeWarpBarrage)
[CreateAssetMenu(
    fileName = "TaneeDashTrail_Action",
    menuName = "YUKI Learning State Machine/StateMachineList/Actions/Boss/Tanee/Dash Trail FX")]
public class TaneeDashTrailActionSO : StateActionSO
{
    protected override StateAction OnCreateAction(StateMachine stateMachine) => new TaneeDashTrailAction();
}

public class TaneeDashTrailAction : StateAction
{
    private TaneeWarpBarrage _fx;

    public override void Awake(StateMachine stateMachine)
    {
        _fx = TaneeWarpBarrage.FindFor(stateMachine.Owner);
    }

    public override void OnStateEnter()
    {
        if (_fx != null)
            _fx.BeginTrail();
    }

    public override void OnUpdate() { }

    public override void OnStateExit()
    {
        if (_fx != null)
            _fx.EndTrail();
    }
}

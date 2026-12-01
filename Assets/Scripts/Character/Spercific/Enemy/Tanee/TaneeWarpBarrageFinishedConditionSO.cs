using UnityEngine;
using Yuki.Learning.StateMachine;
using Yuki.Learning.StateMachine.ScriptableObjects;

// ท่าแยกร่าง + วาร์ปของตานีจบแล้ว (รวมช่วงเหนื่อย) — ไม่มีท่านี้บนตัว = ผ่านทันที
[CreateAssetMenu(
    fileName = "TaneeWarpBarrageFinished_Condition",
    menuName = "YUKI Learning State Machine/StateMachineList/Conditions/Boss/Tanee/Warp Barrage Finished")]
public class TaneeWarpBarrageFinishedConditionSO : StateConditionSO
{
    protected override Condition OnCreateCondition() => new TaneeWarpBarrageFinishedCondition();
}

public class TaneeWarpBarrageFinishedCondition : Condition
{
    private TaneeWarpBarrage _barrage;

    public override void Awake(StateMachine stateMachine)
    {
        _barrage = TaneeWarpBarrage.FindFor(stateMachine.Owner);
    }

    protected override bool Statement() => _barrage == null || (_barrage.IsFinished && !_barrage.IsPlaying);
}

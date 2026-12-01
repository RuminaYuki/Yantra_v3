using Yuki.Learning.StateMachine;
using Yuki.Learning.StateMachine.ScriptableObjects;
using UnityEngine;

// คัตซีนตานีเข้าเฟส 2 (รวม QTE ท่าพุ่ง) จบแล้ว — ไม่มีคัตซีนบนตัว = ผ่านทันที
[CreateAssetMenu(
    fileName = "TaneePhase2CutsceneFinished_Condition",
    menuName = "YUKI Learning State Machine/StateMachineList/Conditions/Boss/Tanee/Phase 2 Cutscene Finished")]
public class TaneePhase2CutsceneFinishedConditionSO : StateConditionSO
{
    protected override Condition OnCreateCondition() => new TaneePhase2CutsceneFinishedCondition();
}

public class TaneePhase2CutsceneFinishedCondition : Condition
{
    private TaneePhase2Cutscene _cutscene;

    public override void Awake(StateMachine stateMachine)
    {
        _cutscene = TaneePhase2Cutscene.FindFor(stateMachine.Owner);
    }

    protected override bool Statement() => _cutscene == null || _cutscene.IsFinished;
}

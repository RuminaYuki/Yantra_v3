using UnityEngine;
using Yuki.Learning.StateMachine;
using Yuki.Learning.StateMachine.ScriptableObjects;

// เข้า State แล้วเล่นคัตซีนตานีเข้าเฟส 2 (TaneePhase2Cutscene บนตัวตานี)
// ใช้คู่กับ Condition "Tanee Phase 2 Cutscene Finished" เพื่อไปเฟส 2 ต่อ
[CreateAssetMenu(
    fileName = "PlayTaneePhase2Cutscene_Action",
    menuName = "YUKI Learning State Machine/StateMachineList/Actions/Boss/Tanee/Play Phase 2 Cutscene")]
public class PlayTaneePhase2CutsceneActionSO : StateActionSO
{
    protected override StateAction OnCreateAction(StateMachine stateMachine) =>
        new PlayTaneePhase2CutsceneAction();
}

public class PlayTaneePhase2CutsceneAction : StateAction
{
    private GameObject _owner;
    private TaneePhase2Cutscene _cutscene;

    public override void Awake(StateMachine stateMachine)
    {
        _owner = stateMachine.Owner;
        _cutscene = TaneePhase2Cutscene.FindFor(_owner);
        if (_cutscene == null)
            Debug.LogWarning("[TaneePhase2] ไม่เจอ TaneePhase2Cutscene บนตัวตานี — จะข้ามคัตซีนไปเฟส 2 เลย", _owner);
    }

    public override void OnStateEnter()
    {
        if (_cutscene != null)
            _cutscene.Play(_owner);
    }

    public override void OnUpdate() { }
}

using UnityEngine;
using Yuki.Learning.StateMachine;
using Yuki.Learning.StateMachine.ScriptableObjects;

// เข้า State แล้วเล่นท่าแยกร่าง + วาร์ปรอบตัวของตานี (TaneeWarpBarrage บนตัวตานี)
// ออกจาก State กลางท่า (ตาย / เปลี่ยนเฟส) = หยุดท่าให้เอง
// ใช้คู่กับ Condition "Tanee Warp Barrage Finished"
[CreateAssetMenu(
    fileName = "PlayTaneeWarpBarrage_Action",
    menuName = "YUKI Learning State Machine/StateMachineList/Actions/Boss/Tanee/Play Warp Barrage")]
public class PlayTaneeWarpBarrageActionSO : StateActionSO
{
    [Tooltip("รอบ แยกร่าง → วาร์ป → พุ่งใส่หน้า ก่อนตานีเหนื่อย")]
    [SerializeField, Min(1)] private int _rounds = 2;

    protected override StateAction OnCreateAction(StateMachine stateMachine) =>
        new PlayTaneeWarpBarrageAction(_rounds);
}

public class PlayTaneeWarpBarrageAction : StateAction
{
    private readonly int _rounds;
    private TaneeWarpBarrage _barrage;

    public PlayTaneeWarpBarrageAction(int rounds)
    {
        _rounds = rounds;
    }

    public override void Awake(StateMachine stateMachine)
    {
        _barrage = TaneeWarpBarrage.FindFor(stateMachine.Owner);
        if (_barrage == null)
            Debug.LogWarning("[TaneeWarp] ไม่เจอ TaneeWarpBarrage บนตัวตานี — ท่านี้จะจบทันที", stateMachine.Owner);
    }

    public override void OnStateEnter()
    {
        if (_barrage != null)
            _barrage.Play(_rounds, false);
    }

    public override void OnUpdate() { }

    public override void OnStateExit()
    {
        if (_barrage != null && _barrage.IsPlaying)
            _barrage.Abort();
    }
}

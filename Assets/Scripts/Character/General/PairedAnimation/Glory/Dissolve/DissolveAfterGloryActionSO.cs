using UnityEngine;
using Yuki.Learning.StateMachine;
using Yuki.Learning.StateMachine.ScriptableObjects;

// รอท่า Glory ที่กำลังเล่นจบก่อนแล้วค่อยสลาย (DissolveVFXPlayer)
// ใช้กับ state ที่เข้าตั้งแต่ท่า Glory ยังเล่นอยู่ เช่น Death ของตานี (เข้าทันทีที่ Glory ครบจำนวน)
// Self Anchor ว่าง = ใช้ DissolveVFXPlayer / PairedAnimationActor บน Owner
[UseSelfAnchor]
[RequiresOwnerComponent(typeof(DissolveVFXPlayer))]
[CreateAssetMenu(
    fileName = "DissolveAfterGlory_Action",
    menuName = "YUKI Learning State Machine/StateMachineList/Actions/Paired Animation/Dissolve When Glory Ends")]
public class DissolveAfterGloryActionSO : StateActionSO
{
    [Tooltip("ท่า Glory จบแล้วรออีกกี่วินาทีค่อยเริ่มสลาย")]
    [SerializeField, Min(0f)] private float _delay = 0.1f;

    [Tooltip("กันค้าง: อยู่ใน state เกินกี่วินาทีแล้วยังไม่เห็นท่าจบ ให้สลายเลย")]
    [SerializeField, Min(0.5f)] private float _timeout = 12f;

    protected override StateAction OnCreateAction(StateMachine stateMachine)
    {
        return new DissolveAfterGloryAction(_delay, _timeout);
    }
}

public class DissolveAfterGloryAction : StateAction
{
    private readonly float _delay;
    private readonly float _timeout;
    private AnchorReference<DissolveVFXPlayer> _dissolve;
    private AnchorReference<PairedAnimationActor> _actor;
    private float _enterTime;
    private float _clearSince;
    private bool _seenGlory;
    private bool _done;

    public DissolveAfterGloryAction(float delay, float timeout)
    {
        _delay = delay;
        _timeout = timeout;
    }

    public override void Awake(StateMachine stateMachine)
    {
        _dissolve = new AnchorReference<DissolveVFXPlayer>(stateMachine, this);
        _actor = new AnchorReference<PairedAnimationActor>(stateMachine, this);
    }

    public override void OnStateEnter()
    {
        _enterTime = Time.Now;
        _clearSince = -1f;
        _seenGlory = false;
        _done = false;
    }

    public override void OnUpdate()
    {
        if (_done)
            return;

        float now = Time.Now;
        if (_actor.TryGet(out PairedAnimationActor actor) && IsGloryActive(actor))
        {
            _seenGlory = true;
            _clearSince = -1f;
        }
        else if (_clearSince < 0f)
        {
            _clearSince = now;
        }

        // เข้ามาแล้ว 1 วิ ยังไม่เจอท่า Glory เลย = ท่าจบไปก่อนเข้า state แล้ว
        bool gloryEnded = _seenGlory
            ? _clearSince >= 0f && now - _clearSince >= _delay
            : now - _enterTime >= 1f;
        if (!gloryEnded && now - _enterTime < _timeout)
            return;

        _done = true;
        if (_dissolve.TryGet(out DissolveVFXPlayer dissolve))
            dissolve.PlayDissolve();
    }

    // นับช่วงดูดตัวเข้าที่ด้วย — ยังไม่จบจนกว่าท่าจะเล่นเสร็จ
    private static bool IsGloryActive(PairedAnimationActor actor)
    {
        PairedRequest request = actor.CurrentRequest;
        return request.Animation != null && request.Type == PairedActionType.Glory && !actor.IsFinished;
    }
}

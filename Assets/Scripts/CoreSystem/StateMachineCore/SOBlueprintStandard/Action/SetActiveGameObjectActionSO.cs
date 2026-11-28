using UnityEngine;
using Yuki.Learning.StateMachine;
using Yuki.Learning.StateMachine.ScriptableObjects;

// Turns a GameObject on or off directly (no GameObjectHandeler needed).
// The object comes from the Self Anchor: put an AnchorIDSO there and fill it in the owner's Provider.
// Self Anchor empty = the owner itself (turning the owner off also stops this state machine).
[UseSelfAnchor][MenuGroup("Standard")]
[CreateAssetMenu(
    fileName = "NewSetActiveGameObject_Action",
    menuName = "YUKI Learning State Machine/StateMachineList/Actions/Standard/Set Active GameObject")]
public class SetActiveGameObjectActionSO : StateActionSO
{
    [SerializeField] private bool _active = true;
    [Tooltip("On exit, set the opposite value back")]
    [SerializeField] private bool _revertOnExit = true;

    protected override StateAction OnCreateAction(StateMachine stateMachine)
    {
        return new SetActiveGameObjectAction(_active, _revertOnExit);
    }
}

public class SetActiveGameObjectAction : StateAction
{
    private readonly bool _active;
    private readonly bool _revertOnExit;

    // Transform, not GameObject: AnchorReference looks the type up with TryGetComponent,
    // and every GameObject has a Transform (inactive ones too).
    private AnchorReference<Transform> _target;

    public SetActiveGameObjectAction(bool active, bool revertOnExit)
    {
        _active = active;
        _revertOnExit = revertOnExit;
    }

    public override void Awake(StateMachine stateMachine)
    {
        _target = new AnchorReference<Transform>(stateMachine, this);
    }

    public override void OnStateEnter()
    {
        SetActive(_active);
    }

    public override void OnUpdate() { }

    public override void OnStateExit()
    {
        if (_revertOnExit)
            SetActive(!_active);
    }

    private void SetActive(bool active)
    {
        if (_target.TryGet(out Transform target))
            target.gameObject.SetActive(active);
    }
}

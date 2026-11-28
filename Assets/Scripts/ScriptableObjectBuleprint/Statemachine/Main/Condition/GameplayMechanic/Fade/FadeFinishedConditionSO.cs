using UnityEngine;
using Yuki.Learning.StateMachine;
using Yuki.Learning.StateMachine.ScriptableObjects;

// True when the target's FadeObject is not fading. Put it on the transition out of a state
// that has Play Fade, to leave once the fade ends. It reads the FadeObject itself, so no
// event channel is needed and other objects' fades don't count.
// If no fade was started (or the object got disabled mid-fade), it is true right away.
[UseSelfAnchor]
[RequiresOwnerComponent(typeof(FadeObject))]
[CreateAssetMenu(
    fileName = "NewFadeFinished_Condition",
    menuName = "YUKI Learning State Machine/StateMachineList/Conditions/GamePlayMechanic/Fade/Fade Finished")]
public class FadeFinishedConditionSO : StateConditionSO
{
    protected override Condition OnCreateCondition()
    {
        return new FadeFinishedCondition();
    }
}

public class FadeFinishedCondition : Condition
{
    private AnchorReference<FadeObject> _fadeObject;

    public override void Awake(StateMachine stateMachine)
    {
        _fadeObject = new AnchorReference<FadeObject>(stateMachine, this);
    }

    protected override bool Statement()
    {
        return _fadeObject.TryGet(out FadeObject fadeObject) && !fadeObject.IsFading;
    }
}

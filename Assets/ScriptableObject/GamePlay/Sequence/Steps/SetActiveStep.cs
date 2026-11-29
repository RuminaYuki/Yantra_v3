using System.Collections;
using UnityEngine;
using UnityEngine.Splines.ExtrusionShapes;

public class SetActiveStep : SequenceStep
{
    [SerializeField] GameObject target;
    [SerializeField] bool isActive = true;

    // Save/load only (LevelProgressSaveable): end state of a sequence that already played.
    public GameObject Target => target;
    public bool TargetActive => isActive;

    public override IEnumerator Run()
    {
        switch (isActive)
        {
            case true:
                target.SetActive(true);
                break;
            case false:
                target.SetActive(false);
                break;
        }
        yield break;
    }
}

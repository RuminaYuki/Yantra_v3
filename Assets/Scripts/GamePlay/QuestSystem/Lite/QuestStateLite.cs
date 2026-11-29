using NUnit.Framework.Internal.Execution;
using UnityEngine;
using UnityEngine.Events;

public class QuestState : MonoBehaviour
{
    [Header("Objective")]
    [SerializeField,Min(1)] int objectiveCount = 1;

    private int currentCount = 0;

    [Header("Events")]
    public UnityEvent OnComplate;
    public UnityEvent<int> OnObjectiveUpdate;

    public int CurrentCount => currentCount;
    public int ObjectiveCount => objectiveCount;

    // Save/load only (LevelProgressSaveable): put the count back WITHOUT firing any event,
    // so no camera shot, subtitle or cutscene plays after loading.
    public void RestoreCount(int count) => currentCount = Mathf.Max(0, count);

    [ContextMenu("Repost")]
    public void Repost()
    {
        currentCount++;
        OnObjectiveUpdate?.Invoke(currentCount);

        if (currentCount >= objectiveCount)
        {
            OnComplate?.Invoke();
        }
    }
}

using System.Collections;
using UnityEngine;
using UnityEngine.Events;

public class CameraShotStep : SequenceStep
{
    public enum TimeMode { Unscaled, Scaled }

    [SerializeField] PlayerCameraController cameraController;
    [SerializeField] Transform cameraPoint;
    [SerializeField] Transform lookTarget;
    [SerializeField] float moveDuration = 1.5f;
    [SerializeField] float holdDuration = 2f;
    [SerializeField] AnimationCurve ease = AnimationCurve.EaseInOut(0, 0, 1, 1);
    [SerializeField] bool setCutsceneMode = true;

    [Header("Time")]
    [Tooltip("Unscaled = ignores Time.timeScale (keeps moving during slow-mo/pause). Scaled = follows Time.timeScale.")]
    [SerializeField] TimeMode timeMode = TimeMode.Unscaled;

    [Header("Events")]
    [Tooltip("Called once when the camera reaches the point (before Hold starts). e.g. play a voice line while still looking at the target.")]
    [SerializeField] UnityEvent onArrived;

    PlayerCameraController activeCameraController;
    bool wasCutsceneMode;

    float DeltaTime => timeMode == TimeMode.Unscaled ? Time.unscaledDeltaTime : Time.deltaTime;

    public override IEnumerator Run()
    {
        if (cameraController == null)
            cameraController = FindFirstObjectByType<PlayerCameraController>();

        if (cameraController == null || cameraPoint == null || lookTarget == null)
        {
            Debug.LogWarning($"{nameof(CameraShotStep)} on {name} needs a camera controller, camera point, and look target.");
            yield break;
        }

        Transform cam = cameraController.transform;
        Vector3 startPos = cam.position;
        Quaternion startRot = cam.rotation;

        Vector3 endPos = cameraPoint.position;
        Vector3 lookDirection = lookTarget.position - endPos;
        Quaternion endRot = lookDirection.sqrMagnitude > 0.0001f
            ? Quaternion.LookRotation(lookDirection)
            : cameraPoint.rotation;
        if (setCutsceneMode)
        {
            activeCameraController = cameraController;
            wasCutsceneMode = cameraController.IsCutsceneMode;
            cameraController.IsCutsceneMode = true;
        }

        try
        {
            float duration = Mathf.Max(0f, moveDuration);
            float elapsed = 0f;
            while (elapsed < duration)
            {
                yield return WaitWhileSequencePaused();
                elapsed += DeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float k = ease != null ? ease.Evaluate(t) : t;
                cam.position = Vector3.Lerp(startPos, endPos, k);
                cameraController.SetLookRotation(Quaternion.Slerp(startRot, endRot, k));
                yield return null;
            }
            cam.position = endPos;
            cameraController.SetLookRotation(endRot);
            onArrived?.Invoke();

            if (holdDuration > 0f)
            {
                float holdElapsed = 0f;
                while (holdElapsed < holdDuration)
                {
                    yield return WaitWhileSequencePaused();
                    holdElapsed += DeltaTime;
                    yield return null;
                }
            }
        }
        finally
        {
            RestoreCameraMode();
        }
    }

    public override void OnSequenceEnd()
    {
        RestoreCameraMode();
    }

    void RestoreCameraMode()
    {
        if (activeCameraController == null) return;

        activeCameraController.IsCutsceneMode = wasCutsceneMode;
        activeCameraController = null;
    }
}
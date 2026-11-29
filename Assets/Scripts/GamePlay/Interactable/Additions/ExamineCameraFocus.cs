using System;
using System.Collections;
using UnityEngine;
using SDFcl.GamePlay.Interactable;

// รันหลังสคริปต์อื่น จะได้ยึดกล้องทับทุกอย่างที่เผลอขยับกล้องในเฟรมนั้น
[DefaultExecutionOrder(100)]
public class ExamineCameraFocus : MonoBehaviour
{
    [SerializeField] private Transform cameraPoint;

    [Header("Transition")]
    [SerializeField] private bool smooth = true;
    [SerializeField] private float transitionDuration = 0.6f;

    [Header("Setting")]
    [SerializeField] bool waitForFinish = true;
    [SerializeField, Range(0, 1)] float finishScaleTime = 0.0f;

    private Iinteractor _interactor;
    private PlayerCameraController _cameraController;
    private Transform _cameraTransform;
    private ILocomotionLock _locomotionLock;
    private Vector3 _savedPosition;
    private Quaternion _savedRotation;
    private Coroutine _routine;
    private bool _active;
    private bool _holding;

    private void Awake() => _interactor = GetComponent<Iinteractor>();

    private void OnEnable()
    {
        _interactor.OnInteract += HandleInteract;
        _interactor.OnEndInteract += HandleEndInteract;

        _interactor.AddCanInteractModifier(CanInteract);
    }

    private void OnDisable()
    {
        _interactor.OnInteract -= HandleInteract;
        _interactor.OnEndInteract -= HandleEndInteract;

        _interactor.RemoveCanInteractModifier(CanInteract);

        if (_active)
        {
            StopRoutine();
            Finish();
        }
    }

    // กล้องอยู่ใต้ตัวผู้เล่น ตอนอ่านระบบกล้องหยุดทำงาน (Cutscene) เลยไม่มีใครยึดกล้องไว้
    // ถ้าตัวผู้เล่นขยับนิดเดียวทุกเฟรม กล้องจะโดนลากไปด้วยเรื่อยๆ — ยึดไว้ที่จุดอ่านทุกเฟรม
    private void LateUpdate()
    {
        if (_holding && _cameraTransform != null && cameraPoint != null)
            _cameraTransform.SetPositionAndRotation(cameraPoint.position, cameraPoint.rotation);
    }

    private bool CanInteract(GameObject rootPlayer)
    {
        if (!waitForFinish || !_active) return true;

        Vector3 line = cameraPoint.position - _savedPosition;
        Vector3 currentP = _cameraTransform.position - _savedPosition;

        float t = Vector3.Dot(currentP, line) / line.sqrMagnitude;
        t = Mathf.Clamp01(t);

        if (t < finishScaleTime) return false;
        return true;
    }

    private void HandleInteract(GameObject rootplayer)
    {
        if (_active) return;

        if (cameraPoint == null)
        {
            Debug.LogWarning($"{nameof(ExamineCameraFocus)}: cameraPoint is not assigned on {name}.");
            return;
        }

        if (!ResolveCameraController(rootplayer)) return;

        _savedPosition = _cameraTransform.position;
        _savedRotation = _cameraTransform.rotation;

        _locomotionLock = rootplayer.GetComponentInChildren<ILocomotionLock>();
        _locomotionLock?.LockLocomotion(this);

        _cameraController.IsCutsceneMode = true;
        _active = true;

        MoveTo(cameraPoint.position, cameraPoint.rotation, () => _holding = true);
    }

    private void HandleEndInteract(GameObject rootplayer)
    {
        if (!_active) return;

        _holding = false;

        // มี shot ยืมกล้องอยู่ (เช่น ผนึกเสร็จแล้วกล้องไปดูรากสลาย) รอให้จบก่อน แล้วค่อยพากล้องกลับจากมุมนั้น
        if (CameraShotLock.IsHeld)
        {
            StopRoutine();
            _routine = StartCoroutine(ReturnAfterShot());
            return;
        }

        MoveTo(_savedPosition, _savedRotation, Finish);
    }

    private IEnumerator ReturnAfterShot()
    {
        while (CameraShotLock.IsHeld)
            yield return null;

        _routine = null;
        MoveTo(_savedPosition, _savedRotation, Finish);
    }

    private bool ResolveCameraController(GameObject rootplayer)
    {
        _cameraController = rootplayer.GetComponentInChildren<PlayerCameraController>();

        if (_cameraController == null && Camera.main != null)
            _cameraController = Camera.main.GetComponent<PlayerCameraController>();

        if (_cameraController == null)
        {
            Debug.LogWarning($"{nameof(ExamineCameraFocus)}: PlayerCameraController not found.");
            return false;
        }

        _cameraTransform = _cameraController.transform;
        return true;
    }

    private void MoveTo(Vector3 pos, Quaternion rot, Action onDone)
    {
        StopRoutine();

        if (!smooth)
        {
            _cameraTransform.SetPositionAndRotation(pos, rot);
            onDone?.Invoke();
            return;
        }

        _routine = StartCoroutine(TransitionRoutine(pos, rot, onDone));
    }

    private IEnumerator TransitionRoutine(Vector3 endPos, Quaternion endRot, Action onDone)
    {
        Vector3 startPos = _cameraTransform.position;
        Quaternion startRot = _cameraTransform.rotation;
        float duration = Mathf.Max(0.01f, transitionDuration);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            _cameraTransform.SetPositionAndRotation(
                Vector3.Lerp(startPos, endPos, t),
                Quaternion.Slerp(startRot, endRot, t));
            yield return null;
        }

        _cameraTransform.SetPositionAndRotation(endPos, endRot);
        _routine = null;
        onDone?.Invoke();
    }

    private void Finish()
    {
        _holding = false;

        if (_cameraTransform != null)
            _cameraTransform.SetPositionAndRotation(_savedPosition, _savedRotation);

        if (_cameraController != null)
            _cameraController.IsCutsceneMode = false;

        _locomotionLock?.UnlockLocomotion(this);
        _locomotionLock = null;
        _active = false;
    }

    private void StopRoutine()
    {
        if (_routine == null) return;
        StopCoroutine(_routine);
        _routine = null;
    }
}
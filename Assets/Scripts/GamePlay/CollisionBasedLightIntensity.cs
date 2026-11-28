using UnityEngine;
using UnityEngine.Serialization;

public class CollisionBasedLightIntensity : MonoBehaviour
{
    [SerializeField] private Light _light;
    [SerializeField, Tooltip("Camera used to filter objects in view. Empty uses the MainCamera.")]
    private Camera _viewCamera;
    [FormerlySerializedAs("_detectionRadius"), SerializeField, Min(0.01f)]
    [Tooltip("Distance at which the light reaches its maximum intensity.")]
    private float _maxIntensityDistance = 3f;
    [SerializeField] private LayerMask _targetLayers = ~0;
    [SerializeField, Min(0f)] private float _minimumIntensity;
    [SerializeField] private bool _startOn = true;

    private readonly Collider[] _overlapResults = new Collider[32];
    private readonly Plane[] _cameraFrustumPlanes = new Plane[6];
    private Transform _lightTransform;
    private float _baseIntensity;
    private bool _isOn;
    private bool _missingCameraWarningShown;

    private void Awake()
    {
        if (_light == null)
            _light = GetComponent<Light>();

        if (_light == null)
        {
            Debug.LogWarning($"[{nameof(CollisionBasedLightIntensity)}] {name} has no Light component.", this);
            enabled = false;
            return;
        }

        if (_light.type == LightType.Directional)
        {
            Debug.LogWarning($"[{nameof(CollisionBasedLightIntensity)}] Use a Point or Spot Light; distance-based intensity is not suitable for Directional Lights.", this);
            enabled = false;
            return;
        }

        if (_viewCamera == null)
            _viewCamera = Camera.main;

        _lightTransform = _light.transform;
        _baseIntensity = _light.intensity;

        if (_baseIntensity <= 0f)
        {
            // The light must have its full intensity set in the inspector, otherwise there is nothing to scale.
            Debug.LogWarning($"[{nameof(CollisionBasedLightIntensity)}] {name}: Light intensity is 0 at startup, so it will always stay dark.", this);
        }

        _isOn = _startOn;
        UpdateIntensity();
    }

    private void Update()
    {
        UpdateIntensity();
    }

    public void ToggleLight()
    {
        SetLightEnabled(!_isOn);
    }

    public void SetLightEnabled(bool isOn)
    {
        _isOn = isOn;
        UpdateIntensity();
    }

    private void UpdateIntensity()
    {
        if (_light == null)
            return;

        if (!_isOn)
        {
            _light.intensity = 0f;
            return;
        }

        if (_viewCamera == null || !_viewCamera.isActiveAndEnabled)
            _viewCamera = Camera.main;

        if (_viewCamera == null)
        {
            if (!_missingCameraWarningShown)
            {
                Debug.LogWarning($"[{nameof(CollisionBasedLightIntensity)}] {name} has no camera. Assign one or tag the active camera MainCamera.", this);
                _missingCameraWarningShown = true;
            }

            _light.intensity = _baseIntensity;
            return;
        }

        _missingCameraWarningShown = false;
        float maxIntensityDistance = Mathf.Max(_maxIntensityDistance, 0.01f);
        float nearestDistance = FindNearestColliderDistance(maxIntensityDistance);
        float distanceFactor = Mathf.Clamp01(nearestDistance / maxIntensityDistance);
        float minimumIntensity = Mathf.Min(_minimumIntensity, _baseIntensity);
        _light.intensity = Mathf.Lerp(minimumIntensity, _baseIntensity, distanceFactor);
    }

    private float FindNearestColliderDistance(float detectionRadius)
    {
        Vector3 lightPosition = _lightTransform.position;
        GeometryUtility.CalculateFrustumPlanes(_viewCamera, _cameraFrustumPlanes);
        int count = Physics.OverlapSphereNonAlloc(
            lightPosition,
            detectionRadius,
            _overlapResults,
            _targetLayers,
            QueryTriggerInteraction.Ignore);

        Collider[] colliders = _overlapResults;
        if (count == _overlapResults.Length)
        {
            // Buffer is full, so the nearest collider may have been missed. Fall back to an allocating query.
            colliders = Physics.OverlapSphere(
                lightPosition,
                detectionRadius,
                _targetLayers,
                QueryTriggerInteraction.Ignore);
            count = colliders.Length;
        }

        float nearestDistance = detectionRadius;
        for (int i = 0; i < count; i++)
        {
            Collider target = colliders[i];
            if (target == null)
                continue;

            Transform targetTransform = target.transform;
            if (targetTransform == _lightTransform ||
                targetTransform.IsChildOf(_lightTransform) ||
                _lightTransform.IsChildOf(targetTransform))
                continue;

            int targetLayer = 1 << target.gameObject.layer;
            if ((_viewCamera.cullingMask & targetLayer) == 0 ||
                !GeometryUtility.TestPlanesAABB(_cameraFrustumPlanes, target.bounds))
                continue;

            Vector3 closestPoint = GetSafeClosestPoint(target, lightPosition);
            nearestDistance = Mathf.Min(nearestDistance, Vector3.Distance(lightPosition, closestPoint));
        }

        return nearestDistance;
    }

    private static Vector3 GetSafeClosestPoint(Collider target, Vector3 point)
    {
        // Collider.ClosestPoint only supports Box, Sphere, Capsule and convex Mesh colliders.
        // Non-convex MeshColliders log an error, so use their bounds as an approximation.
        if (target is MeshCollider meshCollider && !meshCollider.convex)
            return target.bounds.ClosestPoint(point);

        return target.ClosestPoint(point);
    }

    private void OnValidate()
    {
        _maxIntensityDistance = Mathf.Max(_maxIntensityDistance, 0.01f);
        _minimumIntensity = Mathf.Max(_minimumIntensity, 0f);
    }

    private void OnDrawGizmosSelected()
    {
        Transform origin = _light != null ? _light.transform : transform;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(origin.position, _maxIntensityDistance);
    }
}
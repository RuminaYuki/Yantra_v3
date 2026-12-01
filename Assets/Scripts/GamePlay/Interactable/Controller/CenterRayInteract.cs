using System.Collections.Generic;
using UnityEngine;

namespace SDFcl.GamePlay.Interactable
{
    public class CenterRayInteract : MonoBehaviour
    {
        [Header("Reference")]
        [SerializeField] private Camera playerCamera;
        [SerializeField] private GameObject playerRoot;

        [Header("Highlight Detection")]
        [SerializeField] private float highlightDistance = 3f;
        [SerializeField] private LayerMask interactableLayer;

        [Header("Focus Detection")]
        [SerializeField] private float focusDistance = 2f;
        [SerializeField, Range(0f, 1f)]
        private float focusScreenRadius = 0.15f;

        [Header("Line Of Sight")]
        [SerializeField] private LayerMask obstacleLayer;
        [Tooltip("Obstacle hits this close to the item are ignored (item resting on / sunk a bit into a table or shelf)")]
        [SerializeField, Min(0f)] private float losTolerance = 0.35f;
        [Tooltip("Editor only: log why an item in front of the player shows the circle but no E")]
        [SerializeField] private bool logBlockedFocus = true;

        public GameObject currentInteractableDebug;
        private IbaseInteractor currentInteractable;

        public IbaseInteractor CurrentInteractable
        {
            get
            {
                if (currentInteractable is MonoBehaviour target && target == null)
                {
                    currentInteractable = null;
                    currentInteractableDebug = null;
                }

                return currentInteractable;
            }
        }

        private readonly Collider[] interactableBuffer = new Collider[32];
        private readonly RaycastHit[] losHits = new RaycastHit[16];
#if UNITY_EDITOR
        private readonly HashSet<string> loggedFocusIssues = new();
#endif

        private readonly HashSet<IbaseInteractor> highlightedInteractors = new();

        private bool isInteractableInSight = false;

        // Things that block interaction for a while (e.g. the spell state).
        // Kept apart from isInteractableInSight so they don't overwrite each other.
        private readonly HashSet<object> blockers = new();

        public bool IsBlocked => blockers.Count > 0;

        void Awake()
        {
            highlightedInteractors.Clear();
        }

        private void Update()
        {
            if(isInteractableInSight || IsBlocked)
            {
                StopHighlightingAll();
                return;
            }

            DetectNearbyInteractables();
            DetectInteractable();

            currentInteractableDebug = (currentInteractable as MonoBehaviour)?.gameObject;
        }

        private void DetectNearbyInteractables()
        {
            int count = Physics.OverlapSphereNonAlloc(
                playerRoot.transform.position,
                highlightDistance,
                interactableBuffer,
                interactableLayer,
                QueryTriggerInteraction.Collide
            );

            HashSet<IbaseInteractor> detectedThisFrame = new();

            for (int i = 0; i < count; i++)
            {
                Collider collider = interactableBuffer[i];

                if (collider == null)
                    continue;

                IbaseInteractor interactable =
                    collider.GetComponentInParent<IbaseInteractor>();

                if (interactable == null) continue;

                if (!IsAlive(interactable))
                    continue;

                detectedThisFrame.Add(interactable);

                if (!highlightedInteractors.Contains(interactable) && interactable.CanInteract(playerRoot))
                {
                    interactable.ShowHighlight();
                    highlightedInteractors.Add(interactable);
                }
                else if (highlightedInteractors.Contains(interactable) && !interactable.CanInteract(playerRoot))
                {
                    interactable.HideHighlight();
                    //highlightedInteractors.Remove(interactable);
                }
            }

            // Remove highlights from interactables that are no longer detected
            foreach (IbaseInteractor interactable in highlightedInteractors)
            {
                if (!detectedThisFrame.Contains(interactable))
                {
                    interactable.HideHighlight();
                }
            }

            highlightedInteractors.RemoveWhere(
                interactable => !detectedThisFrame.Contains(interactable)
            );
        }

        private void DetectInteractable()
        {
            IbaseInteractor bestInteractable = null;

            float bestScore = float.MaxValue;

            foreach (IbaseInteractor interactable in highlightedInteractors)
            {
                if (!IsAlive(interactable))
                    continue;

                MonoBehaviour target = interactable as MonoBehaviour;

                if (target == null)
                    continue;

                Vector3 targetPosition = target.transform.position;

                float distance =
                    Vector3.Distance(
                        playerCamera.transform.position,
                        targetPosition
                    );

                if (distance > focusDistance)
                    continue;

                Vector3 viewportPosition =
                    playerCamera.WorldToViewportPoint(targetPosition);

                if (viewportPosition.z <= 0f)
                    continue;

                Vector2 screenCenter = new Vector2(0.5f, 0.5f);

                Vector2 targetScreenPosition =
                    new Vector2(
                        viewportPosition.x,
                        viewportPosition.y
                    );

                float screenDistance =
                    Vector2.Distance(
                        screenCenter,
                        targetScreenPosition
                    );

                if (screenDistance > focusScreenRadius)
                    continue;

                Collider blocker = FindLineOfSightBlocker(playerCamera.transform.position, targetPosition, target.transform);
                if (blocker != null)
                {
                    LogFocusIssue(target, "blocked by " + GetPath(blocker.transform) + " (layer " + LayerMask.LayerToName(blocker.gameObject.layer) + ")");
                    continue;
                }

                if (target is BaseInteractor baseTarget && !baseTarget.IsInteractEnabled)
                    LogFocusIssue(target, "canInteract is false (something called SetCanInteract(false) on it)");

                if (screenDistance < bestScore)
                {
                    bestScore = screenDistance;
                    bestInteractable = interactable;
                }
            }

            if (bestInteractable == null)
            {
                ClearCurrentInteractable();
                return;
            }

            SetFocus(bestInteractable);
        }

        private void SetFocus(IbaseInteractor interactable)
        {
            if (!IsAlive(interactable) || (interactable == currentInteractable && !interactable.CanInteract(playerRoot)))
                return;

            ClearCurrentInteractable();

            currentInteractable = interactable;
            currentInteractable.OnFocus();
        }

        private void ClearCurrentInteractable()
        {
            if (!IsAlive(currentInteractable))
            {
                currentInteractable = null;
                currentInteractableDebug = null;
                return;
            }

            //Debug.Log($"Lost focus on {currentInteractable as MonoBehaviour}");
            currentInteractable.OnLoseFocus();
            currentInteractable = null;
        }

        // Returns the first obstacle between the camera and the item, ignoring triggers, the item itself,
        // and the surface the item sits on or inside (table, shelf, cabinet)
        private Collider FindLineOfSightBlocker(Vector3 from, Vector3 to, Transform targetRoot)
        {
            Vector3 dir = to - from;
            float dist = dir.magnitude;
            if (dist < 0.001f)
                return null;

            int count = Physics.RaycastNonAlloc(from, dir / dist, losHits, dist, obstacleLayer, QueryTriggerInteraction.Ignore);
            Collider closest = null;
            float closestDist = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = losHits[i];
                Collider col = hit.collider;
                if (col == null)
                    continue;
                if (targetRoot != null && (col.transform == targetRoot || col.transform.IsChildOf(targetRoot)))
                    continue;
                if (dist - hit.distance <= losTolerance)
                    continue;
                if (col.bounds.Contains(to))
                    continue;
                if (hit.distance < closestDist)
                {
                    closestDist = hit.distance;
                    closest = col;
                }
            }
            return closest;
        }

        private void LogFocusIssue(MonoBehaviour target, string reason)
        {
#if UNITY_EDITOR
            if (!logBlockedFocus || target == null)
                return;
            string key = GetPath(target.transform) + "|" + reason;
            if (!loggedFocusIssues.Add(key))
                return;
            Debug.LogWarning("[Interact] No E on " + GetPath(target.transform) + ": " + reason, target);
#endif
        }

        private static string GetPath(Transform t)
        {
            if (t == null)
                return "?";
            string path = t.name;
            while (t.parent != null)
            {
                t = t.parent;
                path = t.name + "/" + path;
            }
            return path;
        }

        private static bool IsAlive(IbaseInteractor interactable)
        {
            return interactable is MonoBehaviour target && target != null;
        }

        public void SetInteractEnabled(bool enabled)
        {
            isInteractableInSight = !enabled;

            if (!enabled)
            {
                ClearCurrentInteractable();
                currentInteractableDebug = null;
            }
        }

        public void AddBlocker(object blocker)
        {
            if (blocker == null || !blockers.Add(blocker)) return;
            StopHighlightingAll();
        }

        public void RemoveBlocker(object blocker)
        {
            if (blocker == null) return;
            blockers.Remove(blocker);
        }

        public void StopHighlightingAll()
        {
            foreach (IbaseInteractor interactable in highlightedInteractors)
            {
                if (IsAlive(interactable))
                    interactable.HideHighlight();
            }

            highlightedInteractors.Clear();
            ClearCurrentInteractable();
            currentInteractableDebug = null;
        }

        private void OnDrawGizmosSelected()
        {
            if (playerCamera == null || playerRoot == null)
                return;

            Gizmos.color = Color.green;

            Gizmos.DrawWireSphere(
                playerRoot.transform.position,
                highlightDistance
            );

            Gizmos.color = Color.red;

            Vector3 origin = playerCamera.transform.position;

            Gizmos.DrawRay(
                origin,
                playerCamera.transform.forward * focusDistance
            );
        }
    }
}

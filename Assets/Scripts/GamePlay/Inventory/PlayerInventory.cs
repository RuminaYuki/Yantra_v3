using UnityEngine;
using UnityEngine.InputSystem;

// Owns the Inventory and connects it to the game world:
// pickup, drop and equip.
public class PlayerInventory : MonoBehaviour
{
    [Header("Reference")]

    [SerializeField] private InventoryUI ui;
    [Tooltip("Where dropped items spawn. Leave empty to spawn in front of this object.")]
    [SerializeField] private Transform dropPoint;

    [Header("Board")]
    [SerializeField, Min(1)] private int width = 8;
    [SerializeField, Min(1)] private int height = 6;
    [Tooltip("Cells that are always storage. Cells outside it only become storage under a bag.\n" +
             "Not using bags: make it cover the whole board (0, 0, width, height).")]
    [SerializeField] private RectInt startArea = new RectInt(0, 0, 8, 6);

    [Header("Setting")]
    [SerializeField] private float dropForwardDistance = 1f;
    [SerializeField] private float dropUpOffset = 0.5f;

    [Header("Ground Snap")]
    [Tooltip("Layers treated as ground when placing dropped items")]
    [SerializeField] private LayerMask groundMask = ~0;
    [Tooltip("Start the ground raycast this far above the drop point")]
    [SerializeField, Min(0f)] private float rayStartHeight = 2f;
    [Tooltip("Max distance the ground raycast travels downward")]
    [SerializeField, Min(0f)] private float rayDistance = 20f;
    [Tooltip("Extra gap between the item's bottom and the ground")]
    [SerializeField] private float groundOffset = 0.02f;

#if UNITY_EDITOR
    [Header("Debug")]
    public bool debugLog = false;
    [SerializeField] private InputActionReference inputAction;
#endif

    public Inventory Inventory { get; private set; }

    // Things that stop the player from opening the inventory (e.g. the spell state).
    private readonly System.Collections.Generic.HashSet<object> openBlockers = new();

    public bool IsOpenBlocked => openBlockers.Count > 0;

    public void AddOpenBlocker(object blocker)
    {
        if (blocker != null) openBlockers.Add(blocker);
    }

    public void RemoveOpenBlocker(object blocker)
    {
        if (blocker != null) openBlockers.Remove(blocker);
    }

    private void Awake()
    {
        Inventory = new Inventory(width, height, startArea);
    }

    private void OnEnable()
    {

#if UNITY_EDITOR
        if (inputAction != null && debugLog)
        {
            inputAction.action.started += HandleOpenInventory;
        }
#endif
    }

    private void OnDisable()
    {
#if UNITY_EDITOR
        if (inputAction != null && debugLog)
        {
            inputAction.action.started -= HandleOpenInventory;
        }
#endif
    }

#if UNITY_EDITOR
    public void HandleOpenInventory(InputAction.CallbackContext context)
    {
        if (ui != null)
        {
            ui.Toggle();
        }
    }
#endif

    public void OpenInventory(bool value)
    {
        if (ui != null)
        {
            ui.SetOpen(value);
        }
    }
    // Picks up as much as fits. The world item keeps whatever did not fit,
    // so its quantity becomes 0 when everything was taken.
    // Returns true if at least one item was picked up.
    public bool TryPickup(WorldItem worldItem)
    {
        ItemStack s = worldItem.Stack;
        if (s.IsEmpty) return false;

        int left = Inventory.TryAdd(s.item, s.quantity);
        int pickedUp = s.quantity - left;
        if (pickedUp > 0)
            PickUpLogUI.Instance.ShowPickUpLog(s.item.icon, s.item.name, pickedUp);
        if (left > 0)
            PickUpLogUI.Instance.ShowInventoryFullLog(s.item.icon, s.item.GetSize(0));

        worldItem.SetQuantity(left);
        return pickedUp > 0;
    }

    // Removes items from a placed stack and spawns them on the ground as one stack.
    public void DropItem(PlacedItem target, int amount)
    {
        if (!Inventory.CanRemove(target) || target.Item.worldPrefab == null) return;

        ItemData item = target.Item;
        int removed = Inventory.TryRemove(target, amount);
        if (removed <= 0) return;

        Vector3 pos;
        Quaternion rot;
        if (dropPoint != null)
        {
            pos = dropPoint.position;
            rot = dropPoint.rotation;
        }
        else
        {
            pos = transform.position + transform.forward * dropForwardDistance + Vector3.up * dropUpOffset;
            rot = Quaternion.LookRotation(transform.forward, Vector3.up);
        }

        WorldItem dropped = Instantiate(item.worldPrefab, pos, rot);
        dropped.Initialize(new ItemStack(item, removed));
        SnapToGround(dropped, pos, item.dropGroundOffset);
    }

    private void SnapToGround(WorldItem dropped, Vector3 origin, float itemOffset)
    {
        if (!TryFindGround(origin, dropped.transform, out float groundY))
        {
            Debug.LogWarning("No ground found below the inventory drop point; item remains at the drop point.", this);
            return;
        }

        float bottomY = GetBottomY(dropped.gameObject);
        dropped.transform.position += Vector3.up * (groundY + groundOffset + itemOffset - bottomY);

        Rigidbody rb = dropped.GetComponent<Rigidbody>();
        if (rb != null) rb.position = dropped.transform.position;
    }

    private bool TryFindGround(Vector3 origin, Transform droppedTransform, out float groundY)
    {
        groundY = origin.y;
        Vector3 start = origin + Vector3.up * rayStartHeight;
        RaycastHit[] hits = Physics.RaycastAll(start, Vector3.down, rayStartHeight + rayDistance,
            groundMask, QueryTriggerInteraction.Ignore);

        bool found = false;
        float closestDistance = float.MaxValue;
        foreach (RaycastHit hit in hits)
        {
            Transform hitTransform = hit.collider.transform;
            if (hitTransform == droppedTransform || hitTransform.IsChildOf(droppedTransform)) continue;
            if (hitTransform == transform.root || hitTransform.IsChildOf(transform.root)) continue;
            if (hit.distance >= closestDistance) continue;

            closestDistance = hit.distance;
            groundY = hit.point.y;
            found = true;
        }

        return found;
    }

    private static float GetBottomY(GameObject drop)
    {
        bool found = false;
        Bounds bounds = default;

        foreach (Renderer renderer in drop.GetComponentsInChildren<Renderer>())
        {
            if (renderer is ParticleSystemRenderer || renderer is TrailRenderer || renderer is LineRenderer) continue;
            if (!found) { bounds = renderer.bounds; found = true; }
            else bounds.Encapsulate(renderer.bounds);
        }

        if (!found)
        {
            foreach (Collider col in drop.GetComponentsInChildren<Collider>())
            {
                if (col.isTrigger) continue;
                if (!found) { bounds = col.bounds; found = true; }
                else bounds.Encapsulate(col.bounds);
            }
        }

        return found ? bounds.min.y : drop.transform.position.y;
    }
}

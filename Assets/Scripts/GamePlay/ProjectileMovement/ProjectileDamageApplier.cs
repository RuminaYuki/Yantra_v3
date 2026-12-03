using UnityEngine;

public class ProjectileDamageApplier : MonoBehaviour
{
    [SerializeField] BaseProjectileMovement projectileMovement;
    [SerializeField] private float damageAmount = 10f;
    [Tooltip("Default damage type of this bullet. The gun can override it per mode.")]
    [SerializeField] private DamageTypeID damageType;
    [SerializeField] protected GameObject owner;

    private void OnEnable()
    {
        if (projectileMovement != null)
            projectileMovement._hitRegistered += ApplyDamage;
    }

    private void OnDisable()
    {
        if (projectileMovement != null)
            projectileMovement._hitRegistered -= ApplyDamage;
    }

    public void SetOwner(Transform newOwner)
    {
        owner = newOwner.gameObject;
    }

    public void ApplyDamage(Collider hitCollider)
    {
        if (projectileMovement == null)
            return;

        if (hitCollider == null || IsOwner(hitCollider.transform))
            return;

        IDamageable damageable = FindDamageable(hitCollider);
        if (damageable == null)
            return;

        damageable.TakeDamage(damageAmount);
        if (damageType != null)
            damageable.DamageType(damageType);
    }

    public void TryApplyDamage(Collider col, AttackParameters parameters, DamageTypeID damageType)
    {
        if (col == null || IsOwner(col.transform))
            return;
        IDamageable damageable = FindDamageable(col);
        if (damageable == null)
            return;
        damageable.TakeDamage(parameters.damageAmount);
        if (damageType != null)
            damageable.DamageType(damageType);
    }

    private bool IsOwner(Transform hitTransform)
    {
        return owner != null &&
               (hitTransform == owner || hitTransform.IsChildOf(owner.transform));
    }

    private IDamageable FindDamageable(Collider hitCollider)
    {
        MonoBehaviour[] behaviours = hitCollider.GetComponentsInParent<MonoBehaviour>();
        foreach (MonoBehaviour behaviour in behaviours)
        {
            IDamageable damageable = behaviour as IDamageable;
            if (damageable != null)
                return damageable;
        }

        return null;
    }

    public void SetDamge(float amount)
    {
        damageAmount = amount;
    }

    public void SetDamageType(DamageTypeID type)
    {
        damageType = type;
    }

    public GameObject GetRootOwner()
    {
        if (owner == null)
            return null;
        return owner;
    }
}

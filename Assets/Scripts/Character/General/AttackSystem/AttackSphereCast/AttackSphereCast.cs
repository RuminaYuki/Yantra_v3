using UnityEngine;
using System;

public class AttackSphereCast : MonoBehaviour
{
    // Default values for the attack parameters
    [Header("Attack Parameters")]
    [SerializeField] private Transform attackOrigin;
    [Tooltip("Extra layers to ignore, on top of this GameObject's own layer.")]
    [SerializeField] private LayerMask ignoreLayers = 1 << 11;


    #region Properties

    public Transform AttackOrigin
    {
        get => attackOrigin;
        set
        {
            if (value == null)
            {
                Debug.LogWarning("Attack origin cannot be null. Keeping the previous value.");
                return;
            }
            attackOrigin = value;
        }
    }

    public event Action OnHit;

    // ตัวคูณดาเมจตอนโดนเป้า (debug / buff) — 1 = ปกติ, ค่าฐานยังมาจาก state machine
    public float DamageMultiplier { get; set; } = 1f;
    #endregion

    private AttackParameters _pendingParameters;
    private DamageTypeID _pendingDamageType;

    /// <summary>
    /// Caches the attack parameters to be used by the next CastAttack() call.
    /// Used to arm the attack ahead of time (e.g. on state enter) so an Animation Event
    /// can trigger the actual sphere cast later, at the right frame.
    /// </summary>
    public void SetDamageParameter(AttackParameters parameters, DamageTypeID damageType = null)
    {
        _pendingParameters = parameters;
        _pendingDamageType = damageType;
    }

    /// <summary>
    /// Parameterless entry point for Animation Events - executes the attack using
    /// whatever parameters were last set via SetDamageParameter. Not named Execute, since an Animation
    /// Event calls every component on the GameObject with a method by its name.
    /// </summary>
    public void CastAttack()
    {
        TryToExecuteAttack(_pendingParameters, _pendingDamageType);
    }

    /// <summary>
    /// Attempts to execute an attack using a sphere cast.
    /// </summary>
    public bool TryToExecuteAttack(AttackParameters parameters, DamageTypeID damageType = null)
    {
        int layerMask = ~(1 << gameObject.layer) & ~ignoreLayers.value;

        Collider[] overlaps = Physics.OverlapSphere(attackOrigin.position, parameters.attackRadius, layerMask);
        foreach (Collider col in overlaps)
        {
            if (TryApplyDamage(col, parameters, damageType))
                return true;
        }

        if (Physics.SphereCast(attackOrigin.position, parameters.attackRadius, attackOrigin.forward, out RaycastHit hit, parameters.attackRange, layerMask))
        {
            return TryApplyDamage(hit.collider, parameters, damageType);
        }

        return false;
    }

    private bool TryApplyDamage(Collider col, AttackParameters parameters, DamageTypeID damageType)
    {
        IDamageable damageable = col.GetComponent<IDamageable>();
        if (damageable == null)
            return false;

        float targetMultiplier = damageable is Health health ? health.MeleeDamageTakenMultiplier : 1f;
        damageable.TakeDamage(parameters.damageAmount * DamageMultiplier * targetMultiplier);
        OnHit?.Invoke();
        if (damageType != null)
            damageable.DamageType(damageType);

        return true;
    }

}
[System.Serializable]
public struct AttackParameters
{
   public float damageAmount;
   public float attackRange;
   public float attackRadius;
}

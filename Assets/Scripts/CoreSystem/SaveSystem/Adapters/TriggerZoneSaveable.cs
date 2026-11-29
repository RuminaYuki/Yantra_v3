using System;
using UnityEngine;
using static TriggerZoneSaveable;

[RequireComponent(typeof(SaveId), typeof(TriggerZone))]
public class TriggerZoneSaveable : SaveableBehaviour<TriggerZoneData>
{
    [Serializable]
    public class TriggerZoneData
    {
        public bool isTriggered;
    }
    
    private TriggerZone triggerZone;
    private SaveId saveId;
    private bool isTriggered;

    protected override string DefaultKey => "triggerZone_" + GetComponent<SaveId>().Id;

    private void Awake()
    {
        triggerZone = GetComponent<TriggerZone>();
    }

    // Listens to its own TriggerZone, so nothing has to be wired in the Inspector.
    protected override void OnEnable()
    {
        base.OnEnable();
        if (triggerZone == null) triggerZone = GetComponent<TriggerZone>();
        if (triggerZone != null) triggerZone.OnZoneEnter += HandleTriggered;
    }

    protected override void OnDisable()
    {
        if (triggerZone != null) triggerZone.OnZoneEnter -= HandleTriggered;
        base.OnDisable();
    }

    public void HandleTriggered(GameObject other)
    {
        if (isTriggered) return;
        isTriggered = true;
        RecordNow(); // keep it even if the zone is switched off before the player saves
    }

    protected override TriggerZoneData Capture() => new TriggerZoneData
    {
        isTriggered = this.isTriggered
    };

    protected override void Restore(TriggerZoneData state, int version)
    {
        if (state.isTriggered)
        {
            isTriggered = true;
            this.gameObject.SetActive(false);
        }
    }
}

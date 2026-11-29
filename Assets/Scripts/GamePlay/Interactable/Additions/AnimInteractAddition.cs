using System;
using SDFcl.GamePlay.Interactable;
using UnityEngine;

public class AnimInteractAddition : MonoBehaviour
{
    public enum EndMode { AnimationEvent, NormalizedTime }

    [Header("Animator")]
    [SerializeField] string AnimationID = string.Empty;

    [Header("End Interact")]
    [SerializeField] EndMode endMode = EndMode.NormalizedTime;
    [Tooltip("1 = end when the animation finishes, 0.6 = end at 60% of it")]
    [SerializeField, Range(0f, 1f)] float endAtNormalizedTime = 1f;

    Iinteractor _interactor;
    GameObject rootPlayer;
    PlayerInteract playerInteract;

    // The anim-end event this object is listening to. Every item listens to the same shared
    // event on the player's arm, so it must always be removed again, otherwise a destroyed
    // item stays subscribed and breaks the next pickup.
    SerializableAction subscribedAction;

    bool IsPlayAnimation = false;
    bool cancelNextFrame = false;

    // NormalizedTime mode: true once the state has actually been seen playing
    bool hasStarted = false;

    // Only the event mode needs a listener on the shared anim-end event
    Action EndCallback => endMode == EndMode.AnimationEvent ? HandleEndInteract : null;

    private void Awake()
    {
        _interactor = GetComponent<Iinteractor>();
    }

    private void OnEnable()
    {
        _interactor.OnInteract += HandleInteract;
        _interactor.AddCanCancelInteractModifier(CanCancel);
        _interactor.AddCanInteractModifier(CanInteract);
    }

    private void OnDisable()
    {
        _interactor.OnInteract -= HandleInteract;
        _interactor.RemoveCanCancelInteractModifier(CanCancel);
        _interactor.RemoveCanInteractModifier(CanInteract);

        Unsubscribe();

        // Disabled/destroyed mid-interaction (e.g. PickUpAddition destroys the item before
        // the anim end event fires). Nothing would cancel it any more, so release the player now.
        bool wasActive = IsPlayAnimation || cancelNextFrame;
        IsPlayAnimation = false;
        cancelNextFrame = false;
        hasStarted = false;
        if (wasActive && rootPlayer != null)
            _interactor.CancelInteraction(rootPlayer, true);
    }

    private void Update()
    {
        if (cancelNextFrame)
        {
            cancelNextFrame = false;
            if (rootPlayer != null) _interactor.CancelInteraction(rootPlayer, true);
            return;
        }

        if (!IsPlayAnimation) return;

        if (endMode == EndMode.AnimationEvent)
        {
            // Keeps asking until the animation is really playing. PlayAnimation returns null
            // while it is already playing or fading in, which is ignored here.
            Subscribe(playerInteract.PlayAnimation(AnimationID, HandleEndInteract));
            return;
        }

        // NormalizedTime mode
        if (playerInteract.TryGetAnimationProgress(AnimationID, out float t))
        {
            hasStarted = true;
            if (t >= endAtNormalizedTime) HandleEndInteract();
        }
        else if (hasStarted)
        {
            // Left the state before reaching the target time (interrupted): release the player
            HandleEndInteract();
        }
        else
        {
            // Not playing yet: keep asking, same as the event mode does
            playerInteract.PlayAnimation(AnimationID);
        }
    }

    private bool CanInteract(GameObject rootPlayer)
    {
        if (IsPlayAnimation) return false;

        // Block while the player is already playing this same animation (e.g. from another item)
        PlayerInteract pi = rootPlayer != null ? rootPlayer.GetComponentInChildren<PlayerInteract>() : null;
        return pi == null || pi.CanPlayAnimation(AnimationID, EndCallback);
    }

    // Cancel only waits for our own animation; the anim-state check is left out on purpose
    // because the end event fires while the state is still playing.
    private bool CanCancel(GameObject rootPlayer)
    {
        return !IsPlayAnimation;
    }

    private void HandleInteract(GameObject rootplayer)
    {
        rootPlayer = rootplayer;
        hasStarted = false;

        playerInteract = rootPlayer.GetComponentInChildren<PlayerInteract>();
        SerializableAction action = playerInteract.PlayAnimation(AnimationID, EndCallback);
        if (action == null)
        {
            // No animation started, so nothing will ever end this interaction.
            // Cancel next frame: we are still inside base.Interact, which sets
            // SetIsInterctable(true) after this and would overwrite a cancel made now.
            cancelNextFrame = true;
            return;
        }

        if (endMode == EndMode.AnimationEvent)
            Subscribe(action);

        IsPlayAnimation = true;
    }

    private void HandleEndInteract()
    {
        if (!IsPlayAnimation) return;

        Unsubscribe(); // stop listening before anything else runs
        IsPlayAnimation = false;
        hasStarted = false;
        _interactor.CancelInteraction(rootPlayer);
    }

    private void Subscribe(SerializableAction action)
    {
        if (action == null || action == subscribedAction) return;

        Unsubscribe();
        subscribedAction = action;
        subscribedAction.AddListener(HandleEndInteract);
    }

    private void Unsubscribe()
    {
        if (subscribedAction == null) return;

        subscribedAction.RemoveListener(HandleEndInteract);
        subscribedAction = null;
    }
}
using System;
using System.Collections.Generic;
using UnityEngine;
using static Unity.Cinemachine.CinemachineFreeLookModifier;

namespace SDFcl.GamePlay.Interactable
{
    public abstract class BaseInteractor : MonoBehaviour, IbaseInteractor , Iinteractor
    {
        [Header("Highlight and Focus Objects")]
        [SerializeField] private GameObject highlightObject;
        [SerializeField] private GameObject focusObject;

        [Header("Interaction Settings")]
        [Tooltip("If true, the player can interact with this object.")]
        [SerializeField] protected bool canInteract = true;
        [Tooltip("If true, Focus and Highlight are hidden.")]
        [SerializeField] protected bool hideInteract = false;
        [Tooltip("If true, ")]
        [SerializeField] private bool holdInteract = false;

        private List<Func<GameObject, bool>> canInteractFuncs = new();
        private List<Func<GameObject, bool>> canCancelInteractFuncs = new();

        private enum InteractionVisualState
        {
            Hidden,
            Highlight,
            Focus
        }

        private InteractionVisualState interactionVisualState;

        // When hideInteract is false, canInteract does not restrict CanInteract.
        public bool CanInteract(GameObject rootplayer)
        {
            foreach (var modifier in canInteractFuncs)
            {
                if (!modifier(rootplayer))
                {
                    return false;
                }
            }
            return hideInteract? canInteract : true; 
        }

        public bool HoldInteract => holdInteract;

        public Action<GameObject> OnInteract { get; set; }
        public Action<GameObject> OnEndInteract { get; set; }

        private void Awake()
        {
            //Disable this script if there is no highlight or focus object assigned
            if (highlightObject == null && focusObject == null)
            {
                this.enabled = false;
                return;
            }

            highlightObject.SetActive(false);
            focusObject.SetActive(false);
        }

        public virtual bool Interact(GameObject rootplayer, bool force = false)
        {
            if (!canInteract)
            {
                Debug.LogWarning($"Interactable {this.gameObject.name} is not interactable.");
                return false;
            }

            OnInteract?.Invoke(rootplayer);

            PlayerInteract playerInteract = rootplayer.GetComponentInChildren<PlayerInteract>();
            playerInteract.SetIsInterctable(true);

            return true;
            //Debug.Log($"Interact input detected{this.gameObject.name}");
        }

        public virtual void OnFocus()
        {
            if (!canInteract) return;
            interactionVisualState = InteractionVisualState.Focus;
            UpdateInteractionVisuals();
        }

        public virtual void OnLoseFocus()
        {
            interactionVisualState = InteractionVisualState.Highlight;
            UpdateInteractionVisuals();
        }

        public virtual void ShowHighlight()
        {
            interactionVisualState = InteractionVisualState.Highlight;
            UpdateInteractionVisuals();
        }

        public virtual void HideHighlight()
        {
            interactionVisualState = InteractionVisualState.Hidden;
            UpdateInteractionVisuals();
        }

        private void UpdateInteractionVisuals()
        {
            if (highlightObject == null || focusObject == null) return;

            highlightObject.SetActive(!hideInteract && interactionVisualState == InteractionVisualState.Highlight);
            focusObject.SetActive(!hideInteract && interactionVisualState == InteractionVisualState.Focus);
        }

        public virtual bool CancelInteraction(GameObject rootplayer, bool force = false)
        {
            if (!force)
            {
                foreach (var modifier in canCancelInteractFuncs)
                {
                    if (!modifier(rootplayer))
                    {
                        return false;
                    }
                }
            }
            OnEndInteract?.Invoke(rootplayer);

            PlayerInteract playerInteract = rootplayer.GetComponentInChildren<PlayerInteract>();
            playerInteract.SetIsInterctable(false);

            return true;
        }

        // Read-only view of the Can Interact flag (LevelProgressSaveable checks one-time levers with it).
        public bool IsInteractEnabled => canInteract;

        //API set CanInteract
        public void SetCanInteract(bool value)
        {
            canInteract = value;
        }

        // For Test Dont Commit Before Get a Permission
        public void SetHideInteract(bool value)
        {
            hideInteract = value;
            UpdateInteractionVisuals();
        }

        public void AddCanInteractModifier(Func<GameObject, bool> modifier)
        {
            canInteractFuncs.Add(modifier);
        }
        public void RemoveCanInteractModifier(Func<GameObject, bool> modifier)
        {
            canInteractFuncs.Remove(modifier);
        }
        public void AddCanCancelInteractModifier(Func<GameObject, bool> modifier)
        {
            canCancelInteractFuncs.Add(modifier);
        }
        public void RemoveCanCancelInteractModifier(Func<GameObject, bool> modifier)
        {
            canCancelInteractFuncs.Remove(modifier);
        }
    }

    public interface IbaseInteractor
    {
        bool CanInteract(GameObject rootplayer);
        bool HoldInteract {  get; }

        //Command the object to perform its interaction logic
        bool Interact(GameObject rootplayer, bool force = false);

        //Command the object to show Focus when in Camera forward
        void OnFocus();
        void OnLoseFocus();

        //Command the object to show Highlight when in Highlight range
        void ShowHighlight();
        void HideHighlight();

        bool CancelInteraction(GameObject rootplayer, bool force = false);
    }

    public interface Iinteractor
    {
        void AddCanInteractModifier(Func<GameObject, bool> modifier);
        void RemoveCanInteractModifier(Func<GameObject, bool> modifier);
        void AddCanCancelInteractModifier(Func<GameObject, bool> modifier);
        void RemoveCanCancelInteractModifier(Func<GameObject, bool> modifier);
        public Action<GameObject> OnInteract { get; set; }
        public Action<GameObject> OnEndInteract { get; set; }

        bool CancelInteraction(GameObject rootplayer, bool force = false);
    }
}
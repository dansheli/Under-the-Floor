using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnderTheFloor.UI;

namespace UnderTheFloor.Interaction
{
    public class InteractionSystem : MonoBehaviour
    {
        [Header("Interaction Settings")]
        [SerializeField] private float interactionRange = 3f;
        [SerializeField] private LayerMask interactableLayer = -1; // Default to all layers
        [SerializeField] private Transform cameraTransform;
        [SerializeField] private bool useLayerMask = false; // Option to use layer filtering

        [Header("UI References")]
        [SerializeField] private GameObject interactionPrompt;

        [Header("Debug")]
        [SerializeField] private bool debugMode = true;

        private IInteractable currentInteractable;
        private bool canInteract = true;

        // Prevent multiple interactions in the same frame
        private bool interactedThisFrame = false;
        private bool uiIsOpen = false;

        public bool CanInteract
        {
            get => canInteract;
            set => canInteract = value;
        }

        /// <summary>
        /// Call this when a machine UI opens to pause interaction detection
        /// </summary>
        public void SetUIOpen(bool open)
        {
            uiIsOpen = open;
            if (debugMode)
            {
                Debug.Log($"[InteractionSystem] UI open state: {uiIsOpen}");
            }
        }

        public static InteractionSystem Instance { get; private set; }

        private void Awake()
        {
            // Check if existing Instance is still valid (not destroyed)
            if (Instance != null && Instance.gameObject == null)
            {
                Instance = null;
            }

            if (Instance == null)
            {
                Instance = this;
                Debug.Log($"[InteractionSystem] Instance created on {gameObject.name}");
            }
            else if (Instance != this)
            {
                // IMPORTANT: Only destroy THIS COMPONENT, not the entire Player GameObject!
                Debug.LogWarning($"[InteractionSystem] Duplicate found, destroying only this component. Existing instance on: {Instance.gameObject.name}");
                Destroy(this);
                return;
            }
        }

        private void Start()
        {
            if (cameraTransform == null)
            {
                cameraTransform = Camera.main?.transform;
            }

            if (debugMode)
            {
                Debug.Log($"[InteractionSystem] Initialized. Range: {interactionRange}, UseLayerMask: {useLayerMask}");
            }
        }

        private void Update()
        {
            // Reset per-frame flag at the start of each frame
            interactedThisFrame = false;

            // Skip all interaction logic if UI is open (local flag)
            if (uiIsOpen)
            {
                ClearCurrentInteractable(); // Hide prompt when UI is open
                return;
            }

            // CRITICAL: Skip if any blocking UI is open (machine UI, inventory, pause menu)
            if (UIState.IsAnyUIOpen)
            {
                ClearCurrentInteractable(); // Hide prompt when any UI is open
                return;
            }

            // Also skip if pointer is over UI element
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                ClearCurrentInteractable();
                return;
            }

            if (!canInteract) return;

            CheckForInteractable();
            HandleInteractionInput();
        }

        private void CheckForInteractable()
        {
            if (cameraTransform == null) return;

            Ray ray = new Ray(cameraTransform.position, cameraTransform.forward);
            RaycastHit hit;
            bool didHit;

            // Raycast with or without layer mask
            if (useLayerMask && interactableLayer.value != 0 && interactableLayer.value != -1)
            {
                didHit = Physics.Raycast(ray, out hit, interactionRange, interactableLayer);
            }
            else
            {
                didHit = Physics.Raycast(ray, out hit, interactionRange);
            }

            if (didHit)
            {
                // Try to get IInteractable from hit object or its parent
                IInteractable interactable = hit.collider.GetComponent<IInteractable>();

                // If not on collider, check parent objects
                if (interactable == null)
                {
                    interactable = hit.collider.GetComponentInParent<IInteractable>();
                }

                if (interactable != null && interactable.CanInteract)
                {
                    if (currentInteractable != interactable)
                    {
                        if (debugMode)
                        {
                            Debug.Log($"[InteractionSystem] Found interactable: {((MonoBehaviour)interactable).gameObject.name}");
                        }

                        currentInteractable?.OnHoverExit();
                        currentInteractable = interactable;
                        currentInteractable.OnHoverEnter();
                        ShowInteractionPrompt(true, currentInteractable.GetInteractionText());
                    }
                }
                else
                {
                    ClearCurrentInteractable();
                }
            }
            else
            {
                ClearCurrentInteractable();
            }
        }

        private void ClearCurrentInteractable()
        {
            if (currentInteractable != null)
            {
                currentInteractable.OnHoverExit();
                currentInteractable = null;
                ShowInteractionPrompt(false, "");
            }
        }

        private void HandleInteractionInput()
        {
            // Only process E key once per frame
            if (interactedThisFrame) return;

            if (Input.GetKeyDown(KeyCode.E))
            {
                if (debugMode)
                {
                    Debug.Log($"[InteractionSystem] E pressed. Current target: {(currentInteractable != null ? ((MonoBehaviour)currentInteractable).gameObject.name : "None")}");
                }

                if (currentInteractable != null && currentInteractable.CanInteract)
                {
                    // Mark as interacted to prevent double-calls
                    interactedThisFrame = true;

                    if (debugMode)
                    {
                        Debug.Log($"[InteractionSystem] Calling Interact() on {((MonoBehaviour)currentInteractable).gameObject.name}");
                    }
                    currentInteractable.Interact(gameObject);
                }
            }
        }

        private void ShowInteractionPrompt(bool show, string text)
        {
            // Try HUDController
            if (UI.HUDController.Instance != null)
            {
                if (show)
                {
                    UI.HUDController.Instance.ShowInteractionPrompt(text);
                }
                else
                {
                    UI.HUDController.Instance.HideInteractionPrompt();
                }
                return;
            }

            // Legacy fallback
            if (interactionPrompt != null)
            {
                interactionPrompt.SetActive(show);
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (cameraTransform != null)
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawRay(cameraTransform.position, cameraTransform.forward * interactionRange);
            }
        }
    }

    public interface IInteractable
    {
        bool CanInteract { get; }
        string GetInteractionText();
        void Interact(GameObject interactor);
        void OnHoverEnter();
        void OnHoverExit();
    }
}

using UnityEngine;
using UnderTheFloor.UI;

namespace UnderTheFloor.Player
{
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonController : MonoBehaviour
    {
        [Header("Movement Settings")]
        [SerializeField] private float walkSpeed = 5f;
        [SerializeField] private float sprintSpeed = 8f;
        [SerializeField] private float crouchSpeed = 2.5f;
        [SerializeField] private float gravity = -9.81f;
        [SerializeField] private float jumpHeight = 1.5f;

        [Header("Mouse Look Settings")]
        [SerializeField] private float mouseSensitivity = 2f;
        [SerializeField] private float maxLookAngle = 85f;
        [SerializeField] private Transform cameraTransform;

        [Header("Ground Check")]
        [SerializeField] private Transform groundCheck;
        [SerializeField] private float groundDistance = 0.4f;
        [SerializeField] private LayerMask groundMask;

        [Header("Crouch Settings")]
        [SerializeField] private float standingHeight = 2f;
        [SerializeField] private float crouchHeight = 1f;
        [SerializeField] private float crouchTransitionSpeed = 10f;

        private CharacterController controller;
        private Vector3 velocity;
        private bool isGrounded;
        private bool isSprinting;
        private bool isCrouching;
        private float xRotation = 0f;
        private float targetHeight;
        private bool isBeingDestroyedAsDuplicate = false;

        public static FirstPersonController Instance { get; private set; }

        public bool CanMove { get; set; } = true;
        public bool IsGrounded => isGrounded;
        public bool IsSprinting => isSprinting;
        public bool IsCrouching => isCrouching;

        private void Awake()
        {
            // Fix singleton pattern for scene transitions:
            // If Instance exists but the GameObject was destroyed (scene change), clear it
            if (Instance != null && Instance.gameObject == null)
            {
                Instance = null;
            }

            if (Instance == null)
            {
                Instance = this;
                Debug.Log($"[FirstPersonController] Player instance created in scene: {UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}");
            }
            else if (Instance != this)
            {
                Debug.LogWarning($"[FirstPersonController] Duplicate player found, destroying this one. Existing: {Instance.gameObject.name}");
                isBeingDestroyedAsDuplicate = true;
                Destroy(gameObject);
                return;
            }

            controller = GetComponent<CharacterController>();
            targetHeight = standingHeight;
        }

        private void OnDestroy()
        {
            // ONLY clear singleton if this was a duplicate being destroyed
            // Do NOT clear if the main player is being destroyed (e.g., during scene unload)
            // This prevents the "no camera" issue during scene transitions
            if (Instance == this && isBeingDestroyedAsDuplicate)
            {
                Debug.Log("[FirstPersonController] Duplicate player destroyed, clearing singleton reference");
                Instance = null;
            }
            else if (Instance == this)
            {
                // Main player destroyed (scene unload) - do NOT clear Instance
                // The new scene's player will take over in its Awake()
                Debug.Log("[FirstPersonController] Main player destroyed (scene unload) - keeping singleton for transition");
            }
        }

        private void Start()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            // Robust camera finding - check multiple sources
            if (cameraTransform == null)
            {
                // First try Camera.main
                cameraTransform = Camera.main?.transform;

                // If still null, look for camera in our children (CameraHolder/Main Camera)
                if (cameraTransform == null)
                {
                    var cameraHolder = transform.Find("CameraHolder");
                    if (cameraHolder != null)
                    {
                        var mainCam = cameraHolder.Find("Main Camera");
                        if (mainCam != null)
                        {
                            cameraTransform = mainCam;
                            Debug.Log("[FirstPersonController] Found camera in CameraHolder child");
                        }
                    }
                }

                // If still null, find any camera tagged MainCamera
                if (cameraTransform == null)
                {
                    var mainCamGO = GameObject.FindGameObjectWithTag("MainCamera");
                    if (mainCamGO != null)
                    {
                        cameraTransform = mainCamGO.transform;
                        Debug.Log("[FirstPersonController] Found camera by MainCamera tag");
                    }
                }

                // Last resort: find any Camera in scene
                if (cameraTransform == null)
                {
                    var anyCamera = Object.FindObjectOfType<Camera>();
                    if (anyCamera != null)
                    {
                        cameraTransform = anyCamera.transform;
                        Debug.LogWarning("[FirstPersonController] Using fallback camera (not MainCamera tagged)");
                    }
                }
            }

            if (cameraTransform == null)
            {
                Debug.LogError("[FirstPersonController] NO CAMERA FOUND! Player will not have mouse look.");
            }
            else
            {
                Debug.Log($"[FirstPersonController] Using camera: {cameraTransform.name}");
            }

            // Log spawn position and state
            Debug.Log($"[FirstPersonController] Started at position: {transform.position}, CanMove: {CanMove}, Controller enabled: {controller.enabled}");
        }

        private void Update()
        {
            HandleGroundCheck();

            // Block movement and look when UI is open
            bool canAct = CanMove && !UIState.ShouldBlockGameplayInput();

            if (canAct)
            {
                HandleMouseLook();
                HandleMovement();
                HandleCrouch();
            }

            ApplyGravity();
        }

        private void HandleGroundCheck()
        {
            if (groundCheck != null)
            {
                isGrounded = Physics.CheckSphere(groundCheck.position, groundDistance, groundMask);
            }
            else
            {
                isGrounded = controller.isGrounded;
            }

            if (isGrounded && velocity.y < 0)
            {
                velocity.y = -2f;
            }
        }

        private void HandleMouseLook()
        {
            float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity;
            float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity;

            xRotation -= mouseY;
            xRotation = Mathf.Clamp(xRotation, -maxLookAngle, maxLookAngle);

            if (cameraTransform != null)
            {
                cameraTransform.localRotation = Quaternion.Euler(xRotation, 0f, 0f);
            }

            transform.Rotate(Vector3.up * mouseX);
        }

        private void HandleMovement()
        {
            float horizontal = Input.GetAxisRaw("Horizontal");
            float vertical = Input.GetAxisRaw("Vertical");

            Vector3 moveDirection = transform.right * horizontal + transform.forward * vertical;
            moveDirection = moveDirection.normalized;

            // Sprint handling
            isSprinting = Input.GetKey(KeyCode.LeftShift) && !isCrouching && vertical > 0;

            // Determine current speed
            float currentSpeed = walkSpeed;
            if (isSprinting)
            {
                currentSpeed = sprintSpeed;
            }
            else if (isCrouching)
            {
                currentSpeed = crouchSpeed;
            }

            controller.Move(moveDirection * currentSpeed * Time.deltaTime);

            // Jump
            if (Input.GetButtonDown("Jump") && isGrounded && !isCrouching)
            {
                velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
            }
        }

        private void HandleCrouch()
        {
            if (Input.GetKeyDown(KeyCode.LeftControl))
            {
                isCrouching = !isCrouching;
                targetHeight = isCrouching ? crouchHeight : standingHeight;
            }

            // Smoothly transition height
            if (Mathf.Abs(controller.height - targetHeight) > 0.01f)
            {
                controller.height = Mathf.Lerp(controller.height, targetHeight, crouchTransitionSpeed * Time.deltaTime);

                // Adjust camera position
                if (cameraTransform != null)
                {
                    Vector3 camPos = cameraTransform.localPosition;
                    camPos.y = controller.height - 0.2f;
                    cameraTransform.localPosition = camPos;
                }
            }
        }

        private void ApplyGravity()
        {
            velocity.y += gravity * Time.deltaTime;
            controller.Move(velocity * Time.deltaTime);
        }

        public void SetCursorLock(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        /// <summary>
        /// Sets the player's walk speed (used by upgrade system)
        /// </summary>
        public void SetMoveSpeed(float speed)
        {
            walkSpeed = speed;
            Debug.Log($"[FirstPersonController] Walk speed set to {speed}");
        }

        /// <summary>
        /// Gets the current walk speed
        /// </summary>
        public float GetMoveSpeed()
        {
            return walkSpeed;
        }

        private void OnDrawGizmosSelected()
        {
            if (groundCheck != null)
            {
                Gizmos.color = Color.yellow;
                Gizmos.DrawWireSphere(groundCheck.position, groundDistance);
            }
        }
    }
}

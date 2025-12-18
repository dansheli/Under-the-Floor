using UnityEngine;

namespace UnderTheFloor.Environment
{
    /// <summary>
    /// Simple rope system for ascending from the dig shaft.
    /// Player presses a key to rise up while maintaining horizontal movement control.
    /// </summary>
    public class ShaftRopeSystem : MonoBehaviour
    {
        [Header("Rope Settings")]
        [Tooltip("Key to hold for ascending")]
        [SerializeField] private KeyCode ascendKey = KeyCode.F;

        [Tooltip("Speed of vertical ascent (m/s)")]
        [SerializeField] private float ascendSpeed = 5f;

        [Tooltip("Horizontal movement speed while on rope (m/s)")]
        [SerializeField] private float horizontalSpeed = 3f;

        [Tooltip("Maximum distance from rope center to grab it")]
        [SerializeField] private float grabRadius = 2f;

        [Header("Rope Visual")]
        [Tooltip("Width of the rope")]
        [SerializeField] private float ropeWidth = 0.1f;

        [Tooltip("Color of the rope")]
        [SerializeField] private Color ropeColor = new Color(0.6f, 0.4f, 0.2f);

        [Header("Position")]
        [Tooltip("Y position of the basement floor (rope top)")]
        [SerializeField] private float basementFloorY = -3f;

        [Tooltip("How deep the rope extends")]
        [SerializeField] private float ropeLength = 220f;

        [Header("References")]
        [SerializeField] private Transform playerTransform;
        [SerializeField] private CharacterController playerController;
        [SerializeField] private MonoBehaviour playerMovementScript;

        // Internal state
        private bool _isOnRope = false;
        private GameObject _ropeVisual;
        private Vector3 _ropeTopPosition;

        // Cached
        private Rigidbody _playerRigidbody;
        private bool _wasGravityEnabled;

        public bool IsOnRope => _isOnRope;

        private void Start()
        {
            Debug.Log("[ShaftRopeSystem] Start() called - initializing rope system...");

            FindReferences();
            SetupRopePosition();
            CreateRopeVisual();

            Debug.Log($"[ShaftRopeSystem] Initialized! Press and HOLD '{ascendKey}' near the rope center to ascend. Rope at X=0, Z=0");
        }

        private void FindReferences()
        {
            // Find player if not assigned
            if (playerTransform == null)
            {
                var player = GameObject.FindGameObjectWithTag("Player");
                if (player == null)
                    player = GameObject.Find("Player");

                if (player != null)
                {
                    playerTransform = player.transform;
                    playerController = player.GetComponent<CharacterController>();
                    _playerRigidbody = player.GetComponent<Rigidbody>();

                    // Try to find movement script to disable during rope climb
                    playerMovementScript = player.GetComponent("FirstPersonController") as MonoBehaviour;
                    if (playerMovementScript == null)
                        playerMovementScript = player.GetComponent("PlayerMovement") as MonoBehaviour;
                }
            }

            if (playerTransform == null)
            {
                Debug.LogWarning("[ShaftRopeSystem] Player not found! Assign manually in Inspector.");
            }
        }

        private void SetupRopePosition()
        {
            // Try to get position from terrain manager
            var terrainManager = DiggingV2.UndergroundTerrainManager.Instance;
            if (terrainManager != null)
            {
                basementFloorY = terrainManager.basementFloorY;
                ropeLength = terrainManager.maxDepthMeters + 10f;
            }

            // Find the dig shaft center
            Vector3 shaftCenter = Vector3.zero;

            // Try to find DigShaftCenter object
            GameObject digShaftCenterObj = GameObject.Find("DigShaftCenter");
            if (digShaftCenterObj != null)
            {
                shaftCenter = digShaftCenterObj.transform.position;
                Debug.Log($"[ShaftRopeSystem] Found DigShaftCenter at {shaftCenter}");
            }
            else
            {
                // Try to find via FloorOpening
                GameObject floorOpening = GameObject.Find("FloorOpening");
                if (floorOpening != null)
                {
                    shaftCenter = floorOpening.transform.position;
                    Debug.Log($"[ShaftRopeSystem] Found FloorOpening at {shaftCenter}");
                }
                else
                {
                    // Try to find via terrain manager transform
                    if (terrainManager != null)
                    {
                        shaftCenter = terrainManager.transform.position;
                        Debug.Log($"[ShaftRopeSystem] Using TerrainManager position at {shaftCenter}");
                    }
                }
            }

            // Rope hangs from the center of the shaft at basement floor level
            _ropeTopPosition = new Vector3(shaftCenter.x, basementFloorY, shaftCenter.z);
            Debug.Log($"[ShaftRopeSystem] Rope top position set to {_ropeTopPosition}");
        }

        private void CreateRopeVisual()
        {
            // Create rope using a cylinder primitive (more visible than LineRenderer)
            _ropeVisual = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            _ropeVisual.name = "ShaftRope";
            _ropeVisual.transform.SetParent(transform);

            // Remove collider so it doesn't interfere with player
            var collider = _ropeVisual.GetComponent<Collider>();
            if (collider != null) Destroy(collider);

            // Position and scale the cylinder
            // Cylinder primitive is 2 units tall by default, centered at origin
            float ropeHalfLength = ropeLength / 2f;
            Vector3 ropeCenter = new Vector3(_ropeTopPosition.x, basementFloorY - ropeHalfLength, _ropeTopPosition.z);
            _ropeVisual.transform.position = ropeCenter;

            // Scale: X and Z control diameter, Y controls height
            // Cylinder default height is 2, so scale Y = ropeLength / 2
            _ropeVisual.transform.localScale = new Vector3(ropeWidth, ropeHalfLength, ropeWidth);

            // Apply material
            var renderer = _ropeVisual.GetComponent<Renderer>();
            if (renderer != null)
            {
                // Create unlit material so it's always visible
                Material ropeMat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                if (ropeMat.shader == null || ropeMat.shader.name == "Hidden/InternalErrorShader")
                {
                    ropeMat = new Material(Shader.Find("Unlit/Color"));
                }
                if (ropeMat.shader == null || ropeMat.shader.name == "Hidden/InternalErrorShader")
                {
                    ropeMat = new Material(Shader.Find("Standard"));
                }
                ropeMat.color = ropeColor;
                renderer.material = ropeMat;
            }

            Debug.Log($"[ShaftRopeSystem] Created rope visual at {ropeCenter}, length={ropeLength}m");
        }

        private void UpdateRopeVisual()
        {
            if (_ropeVisual == null) return;

            float ropeHalfLength = ropeLength / 2f;
            Vector3 ropeCenter = new Vector3(_ropeTopPosition.x, basementFloorY - ropeHalfLength, _ropeTopPosition.z);
            _ropeVisual.transform.position = ropeCenter;
            _ropeVisual.transform.localScale = new Vector3(ropeWidth, ropeHalfLength, ropeWidth);
        }

        private void Update()
        {
            if (playerTransform == null) return;

            // Check if player is near the rope (horizontal distance)
            Vector3 playerPos = playerTransform.position;
            Vector2 playerHorizontal = new Vector2(playerPos.x - _ropeTopPosition.x, playerPos.z - _ropeTopPosition.z);
            float horizontalDistance = playerHorizontal.magnitude;

            // Check if player is below basement floor (in the shaft)
            bool isInShaft = playerPos.y < basementFloorY;

            // Handle rope grab/release
            if (Input.GetKeyDown(ascendKey) && horizontalDistance <= grabRadius && isInShaft)
            {
                GrabRope();
            }
            else if (Input.GetKeyUp(ascendKey) && _isOnRope)
            {
                ReleaseRope();
            }

            // Handle rope climbing
            if (_isOnRope)
            {
                HandleRopeMovement();

                // Auto-release when reaching the top
                if (playerPos.y >= basementFloorY - 0.5f)
                {
                    // Give player a small boost onto the floor
                    if (playerController != null)
                    {
                        Vector3 exitPosition = new Vector3(playerPos.x, basementFloorY + 0.1f, playerPos.z);
                        playerController.enabled = false;
                        playerTransform.position = exitPosition;
                        playerController.enabled = true;
                    }
                    ReleaseRope();
                    Debug.Log("[ShaftRopeSystem] Reached basement floor!");
                }
            }
        }

        private void GrabRope()
        {
            if (_isOnRope) return;

            _isOnRope = true;

            // Disable normal movement
            if (playerMovementScript != null)
            {
                playerMovementScript.enabled = false;
            }

            // Disable gravity on rigidbody if present
            if (_playerRigidbody != null)
            {
                _wasGravityEnabled = _playerRigidbody.useGravity;
                _playerRigidbody.useGravity = false;
                _playerRigidbody.velocity = Vector3.zero;
            }

            Debug.Log("[ShaftRopeSystem] Grabbed rope - ascending!");
        }

        private void ReleaseRope()
        {
            if (!_isOnRope) return;

            _isOnRope = false;

            // Re-enable normal movement
            if (playerMovementScript != null)
            {
                playerMovementScript.enabled = true;
            }

            // Re-enable gravity
            if (_playerRigidbody != null)
            {
                _playerRigidbody.useGravity = _wasGravityEnabled;
            }

            Debug.Log("[ShaftRopeSystem] Released rope.");
        }

        private void HandleRopeMovement()
        {
            if (playerController == null && _playerRigidbody == null)
            {
                // Fallback: direct transform movement
                HandleTransformMovement();
                return;
            }

            // Calculate movement
            float horizontal = Input.GetAxis("Horizontal");
            float vertical = Input.GetAxis("Vertical");

            // Get camera forward for movement direction
            Camera cam = Camera.main;
            Vector3 forward = Vector3.forward;
            Vector3 right = Vector3.right;

            if (cam != null)
            {
                forward = cam.transform.forward;
                right = cam.transform.right;
                forward.y = 0;
                right.y = 0;
                forward.Normalize();
                right.Normalize();
            }

            // Horizontal movement (WASD)
            Vector3 horizontalMove = (forward * vertical + right * horizontal) * horizontalSpeed * Time.deltaTime;

            // Vertical movement (always ascending while holding the key)
            Vector3 verticalMove = Vector3.up * ascendSpeed * Time.deltaTime;

            Vector3 totalMove = horizontalMove + verticalMove;

            // Apply movement
            if (playerController != null && playerController.enabled)
            {
                playerController.Move(totalMove);
            }
            else if (_playerRigidbody != null)
            {
                _playerRigidbody.MovePosition(playerTransform.position + totalMove);
            }
        }

        private void HandleTransformMovement()
        {
            float horizontal = Input.GetAxis("Horizontal");
            float vertical = Input.GetAxis("Vertical");

            Camera cam = Camera.main;
            Vector3 forward = cam != null ? cam.transform.forward : Vector3.forward;
            Vector3 right = cam != null ? cam.transform.right : Vector3.right;
            forward.y = 0;
            right.y = 0;
            forward.Normalize();
            right.Normalize();

            Vector3 horizontalMove = (forward * vertical + right * horizontal) * horizontalSpeed * Time.deltaTime;
            Vector3 verticalMove = Vector3.up * ascendSpeed * Time.deltaTime;

            playerTransform.position += horizontalMove + verticalMove;
        }

        private void OnDestroy()
        {
            // Ensure player movement is restored if we're destroyed while climbing
            if (_isOnRope)
            {
                ReleaseRope();
            }
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            // Draw rope
            Vector3 topPos = Application.isPlaying ? _ropeTopPosition : new Vector3(0, basementFloorY, 0);
            Vector3 bottomPos = new Vector3(topPos.x, basementFloorY - ropeLength, topPos.z);

            Gizmos.color = ropeColor;
            Gizmos.DrawLine(topPos, bottomPos);

            // Draw grab radius at top
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(topPos, grabRadius);

            // Draw grab radius indicator at multiple depths
            for (float depth = 0; depth < ropeLength; depth += 20f)
            {
                Vector3 pos = new Vector3(topPos.x, basementFloorY - depth, topPos.z);
                Gizmos.DrawWireSphere(pos, grabRadius * 0.5f);
            }
        }

        private void OnDrawGizmosSelected()
        {
            // Draw more detailed info when selected
            Vector3 topPos = Application.isPlaying ? _ropeTopPosition : new Vector3(0, basementFloorY, 0);

            UnityEditor.Handles.color = Color.green;
            UnityEditor.Handles.Label(topPos + Vector3.up * 2f, $"Rope Top (Y={basementFloorY})");
            UnityEditor.Handles.Label(topPos + Vector3.down * 5f, $"Press '{ascendKey}' to climb");
        }
#endif
    }
}

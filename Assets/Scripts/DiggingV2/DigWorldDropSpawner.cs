using UnityEngine;
using System.Collections;

namespace UnderTheFloor.DiggingV2
{
    /// <summary>
    /// Spawns visual world-drop objects when digging yields resources.
    /// Listens to DiggingSystemV2.OnDigCompleted and spawns colored spheres (or custom prefabs)
    /// at the dig location for visual feedback.
    ///
    /// Note: This is purely visual feedback. Inventory is handled separately by DigInventoryBridge.
    /// </summary>
    public class DigWorldDropSpawner : MonoBehaviour
    {
        [Header("Configuration")]
        [Tooltip("Resource drop configuration asset defining prefabs, colors, and scales.")]
        [SerializeField] private ResourceDropConfig dropConfig;

        [Header("Spawn Settings")]
        [Tooltip("Height offset above the pit bottom for spawning (so drop rests on surface).")]
        [SerializeField] private float spawnHeightOffset = 0.08f;

        [Tooltip("Maximum raycast distance to find pit bottom.")]
        [SerializeField] private float maxRaycastDistance = 5f;

        [Tooltip("Layer mask for ground raycast. Use Everything or specify terrain layers.")]
        [SerializeField] private LayerMask groundMask = ~0; // All layers by default

        [Tooltip("Upward force applied to drops when spawned (0 = no force).")]
        [SerializeField] private float upwardForce = 8f;

        [Tooltip("Random horizontal force applied to drops. Keep small to prevent drops flying away.")]
        [SerializeField] private float horizontalForce = 4f;

        [Header("Lifetime")]
        [Tooltip("How long drops persist before being destroyed (seconds). 0 = never destroy (persist until picked up).")]
        [SerializeField] private float lifetimeSeconds = 0f; // 0 = infinite, drops persist until picked up

        [Tooltip("Fade out duration before destruction. Only used if lifetimeSeconds > 0.")]
        [SerializeField] private float fadeOutDuration = 1f;

        [Header("Runtime Fallback")]
        [Tooltip("Create a default sphere prefab at runtime if no config/prefab is assigned.")]
        [SerializeField] private bool createDefaultPrefabIfMissing = true;

        [Tooltip("Size of the auto-generated sphere drop.")]
        [SerializeField] private float defaultSphereRadius = 0.12f;

        [Header("Debug")]
        [SerializeField] private bool enableDebugLogs = true; // Enabled for troubleshooting

        // Runtime state
        private DiggingSystemV2 _diggingSystem;
        private GameObject _runtimeDefaultPrefab;

        public static DigWorldDropSpawner Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else
            {
                Debug.LogWarning("[DigWorldDropSpawner] Multiple instances detected, destroying this one.");
                Destroy(gameObject);
                return;
            }
        }

        private void OnEnable()
        {
            Debug.Log("[DigWorldDropSpawner] OnEnable called - attempting to subscribe to DiggingSystemV2");
            // Subscribe to dig completion events
            SubscribeToDigSystem();
        }

        private void Start()
        {
            // Verify subscription status after all initialization
            Debug.Log($"[DigWorldDropSpawner] Start - _diggingSystem is {(_diggingSystem != null ? "SET" : "NULL")}");

            // If still not subscribed, try one more time
            if (_diggingSystem == null)
            {
                Debug.LogWarning("[DigWorldDropSpawner] Start: _diggingSystem still null, attempting final subscription...");
                SubscribeToDigSystem();
            }
        }

        private void OnDisable()
        {
            // Unsubscribe
            UnsubscribeFromDigSystem();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;

            // Clean up runtime prefab
            if (_runtimeDefaultPrefab != null)
            {
                Destroy(_runtimeDefaultPrefab);
                _runtimeDefaultPrefab = null;
            }
        }

        private void SubscribeToDigSystem()
        {
            // Try to find DiggingSystemV2
            _diggingSystem = DiggingSystemV2.Instance ?? FindObjectOfType<DiggingSystemV2>();

            if (_diggingSystem != null)
            {
                _diggingSystem.OnDigCompleted += HandleDigCompleted;
                Debug.Log("[DigWorldDropSpawner] Subscribed to DiggingSystemV2.OnDigCompleted");
            }
            else
            {
                // Start retry coroutine
                Debug.Log("[DigWorldDropSpawner] DiggingSystemV2 not found yet, starting retry coroutine...");
                StartCoroutine(RetrySubscribeCoroutine());
            }
        }

        private System.Collections.IEnumerator RetrySubscribeCoroutine()
        {
            int maxRetries = 10;
            float retryDelay = 0.2f;

            for (int i = 0; i < maxRetries; i++)
            {
                yield return new WaitForSeconds(retryDelay);

                if (_diggingSystem != null)
                    yield break; // Already subscribed

                _diggingSystem = DiggingSystemV2.Instance ?? FindObjectOfType<DiggingSystemV2>();

                if (_diggingSystem != null)
                {
                    _diggingSystem.OnDigCompleted += HandleDigCompleted;
                    Debug.Log($"[DigWorldDropSpawner] Subscribed to DiggingSystemV2.OnDigCompleted (retry {i + 1})");
                    yield break;
                }

                if (enableDebugLogs)
                    Debug.Log($"[DigWorldDropSpawner] Retry {i + 1}/{maxRetries}: DiggingSystemV2 still not found...");
            }

            Debug.LogError("[DigWorldDropSpawner] FAILED to find DiggingSystemV2 after all retries! World drops will NOT spawn!");
        }

        private void UnsubscribeFromDigSystem()
        {
            if (_diggingSystem != null)
            {
                _diggingSystem.OnDigCompleted -= HandleDigCompleted;
            }
        }

        /// <summary>
        /// Handle dig completion - spawn visual drop if loot was obtained.
        /// </summary>
        private void HandleDigCompleted(DigResult result)
        {
            if (enableDebugLogs)
            {
                Debug.Log($"[DigWorldDropSpawner] HandleDigCompleted called: success={result.success}, " +
                          $"type={result.resourceType}, amount={result.resourceAmount}, pos={result.hitPosition}");
            }

            // Only spawn for successful digs that yielded resources
            if (!result.success)
            {
                if (enableDebugLogs) Debug.Log("[DigWorldDropSpawner] Skipping - dig not successful");
                return;
            }

            if (result.resourceType == UndergroundResourceType.None)
            {
                if (enableDebugLogs) Debug.Log("[DigWorldDropSpawner] Skipping - resourceType is None");
                return;
            }

            if (result.resourceAmount <= 0)
            {
                if (enableDebugLogs) Debug.Log("[DigWorldDropSpawner] Skipping - resourceAmount <= 0");
                return; // Empty roll - no visual drop
            }

            // Start coroutine to spawn drop after 1 frame
            // This allows the voxel mesh + collider to regenerate before we raycast for the pit bottom
            if (enableDebugLogs) Debug.Log($"[DigWorldDropSpawner] Starting delayed spawn for {result.resourceType} x{result.resourceAmount}");
            StartCoroutine(SpawnDropAfterFrame(result));
        }

        /// <summary>
        /// Wait one frame for voxel mesh/collider to update, then spawn the drop.
        /// </summary>
        private IEnumerator SpawnDropAfterFrame(DigResult result)
        {
            // Wait one frame so the voxel mesh + collider represents the new pit
            yield return null;

            if (enableDebugLogs)
                Debug.Log($"[DigWorldDropSpawner] Frame delay complete, spawning {result.resourceType} x{result.resourceAmount}");

            SpawnDropInternal(result);
        }

        /// <summary>
        /// Internal method to spawn a visual drop for the dig result.
        /// Called after a 1-frame delay so the voxel mesh has updated.
        /// </summary>
        private void SpawnDropInternal(DigResult result)
        {
            // Determine prefab, color, and scale
            GameObject prefab = GetPrefabForResource(result.resourceType);
            Color color = GetColorForResource(result.resourceType);
            float scale = GetScaleForResource(result.resourceType);

            if (prefab == null)
            {
                Debug.LogError($"[DigWorldDropSpawner] FAILED to spawn drop: No prefab available for {result.resourceType}! " +
                              $"dropConfig={(dropConfig != null ? dropConfig.name : "NULL")}, " +
                              $"createDefaultPrefabIfMissing={createDefaultPrefabIfMissing}");
                return;
            }

            // Start from the dig hit position, probe from above to find the pit bottom
            Vector3 probePos = result.hitPosition + Vector3.up * 1.0f;
            Vector3 spawnPos = result.hitPosition;

            // Raycast DOWN to find the updated voxel surface (the bottom of the pit)
            if (Physics.Raycast(probePos, Vector3.down, out RaycastHit hit, maxRaycastDistance, groundMask))
            {
                spawnPos = hit.point;
                if (enableDebugLogs)
                {
                    Debug.Log($"[DigWorldDropSpawner] Pit bottom raycast hit at {hit.point}, collider={hit.collider.name}");
                }
            }
            else
            {
                if (enableDebugLogs)
                {
                    Debug.Log($"[DigWorldDropSpawner] No raycast hit, using original hitPosition {result.hitPosition}");
                }
            }

            // Apply small height offset so drop rests on surface without clipping
            spawnPos.y += spawnHeightOffset;

            // Instantiate the drop
            if (enableDebugLogs)
            {
                Debug.Log($"[DigWorldDropSpawner] Instantiating drop at {spawnPos} (original hitPos={result.hitPosition}) for {result.resourceType} x{result.resourceAmount}");
            }
            GameObject drop = Instantiate(prefab, spawnPos, Quaternion.identity);
            drop.SetActive(true); // Ensure it's active (prefab might be inactive)
            drop.name = $"Drop_{result.resourceType}";

            // Always set scale to 1,1,1 for all resource drops
            drop.transform.localScale = Vector3.one;

            // Apply color to renderer
            ApplyColorToRenderer(drop, color);

            // Apply physics impulse
            ApplyPhysicsImpulse(drop);

            // Add ResourcePickup component for manual pickup
            var pickup = drop.AddComponent<ResourcePickup>();
            pickup.Initialize(result.resourceType, result.resourceAmount);
            pickup.destroyOnPickup = true;
            pickup.enableHighlight = true;

            // Schedule destruction with optional fade
            if (lifetimeSeconds > 0f)
            {
                if (fadeOutDuration > 0f)
                {
                    var fader = drop.AddComponent<DropFadeAndDestroy>();
                    fader.Initialize(lifetimeSeconds, fadeOutDuration);
                }
                else
                {
                    Destroy(drop, lifetimeSeconds);
                }
            }

            if (enableDebugLogs)
            {
                Debug.Log($"[DigWorldDropSpawner] Spawned {result.resourceType} x{result.resourceAmount} " +
                          $"at {spawnPos}, color={color}, scale={scale}");
            }
        }

        private GameObject GetPrefabForResource(UndergroundResourceType type)
        {
            // Try config first
            if (dropConfig != null)
            {
                var prefab = dropConfig.GetPrefab(type);
                if (prefab != null)
                {
                    if (enableDebugLogs)
                        Debug.Log($"[DigWorldDropSpawner] Using config prefab for {type}");
                    return prefab;
                }
                else if (enableDebugLogs)
                {
                    Debug.Log($"[DigWorldDropSpawner] No config prefab for {type}, checking fallback...");
                }
            }
            else if (enableDebugLogs)
            {
                Debug.Log($"[DigWorldDropSpawner] dropConfig is null, using runtime fallback...");
            }

            // Fallback: create runtime default if enabled
            if (createDefaultPrefabIfMissing)
            {
                var runtimePrefab = GetOrCreateRuntimePrefab();
                if (runtimePrefab != null)
                {
                    if (enableDebugLogs)
                        Debug.Log($"[DigWorldDropSpawner] Using runtime sphere prefab for {type}");
                    return runtimePrefab;
                }
                else
                {
                    Debug.LogError($"[DigWorldDropSpawner] Failed to create runtime prefab for {type}!");
                }
            }
            else
            {
                Debug.LogWarning($"[DigWorldDropSpawner] No prefab for {type} and createDefaultPrefabIfMissing=false");
            }

            return null;
        }

        private Color GetColorForResource(UndergroundResourceType type)
        {
            if (dropConfig != null)
            {
                return dropConfig.GetColor(type);
            }

            // Fallback color based on resource type name
            return GetFallbackColor(type);
        }

        private float GetScaleForResource(UndergroundResourceType type)
        {
            if (dropConfig != null)
            {
                return dropConfig.GetScale(type);
            }
            return 1f;
        }

        /// <summary>
        /// Get or create a simple sphere prefab at runtime.
        /// </summary>
        private GameObject GetOrCreateRuntimePrefab()
        {
            if (_runtimeDefaultPrefab != null)
                return _runtimeDefaultPrefab;

            // Create a simple sphere
            _runtimeDefaultPrefab = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _runtimeDefaultPrefab.name = "RuntimeDropPrefab";
            _runtimeDefaultPrefab.SetActive(false);
            _runtimeDefaultPrefab.transform.localScale = Vector3.one * defaultSphereRadius * 2f;

            // Add Rigidbody for physics
            var rb = _runtimeDefaultPrefab.AddComponent<Rigidbody>();
            rb.mass = 0.1f;
            rb.drag = 1f;
            rb.angularDrag = 0.5f;
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

            // Adjust collider
            var collider = _runtimeDefaultPrefab.GetComponent<SphereCollider>();
            if (collider != null)
            {
                collider.radius = 0.5f; // Unit sphere radius
                // Add physics material for slight bounce
                var physicsMat = new PhysicMaterial("DropPhysicsMat")
                {
                    bounciness = 0.3f,
                    dynamicFriction = 0.5f,
                    staticFriction = 0.5f,
                    frictionCombine = PhysicMaterialCombine.Average,
                    bounceCombine = PhysicMaterialCombine.Average
                };
                collider.material = physicsMat;
            }

            // Create material
            var renderer = _runtimeDefaultPrefab.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                var mat = new Material(shader);
                mat.name = "DropMaterial";
                mat.SetFloat("_Smoothness", 0.3f);
                renderer.sharedMaterial = mat;
            }

            // Don't destroy on load so it persists
            DontDestroyOnLoad(_runtimeDefaultPrefab);

            if (enableDebugLogs)
                Debug.Log("[DigWorldDropSpawner] Created runtime default sphere prefab");

            return _runtimeDefaultPrefab;
        }

        private void ApplyColorToRenderer(GameObject drop, Color color)
        {
            var renderer = drop.GetComponentInChildren<MeshRenderer>();
            if (renderer != null)
            {
                // Create instance material to avoid modifying shared material
                var mat = renderer.material; // This creates an instance
                mat.color = color;

                // Also set emission for slight glow on valuable items
                if (color.maxColorComponent > 0.7f)
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", color * 0.2f);
                }
            }
        }

        private void ApplyPhysicsImpulse(GameObject drop)
        {
            var rb = drop.GetComponent<Rigidbody>();
            if (rb != null)
            {
                // Configure Rigidbody for realistic physics with proper weight
                rb.mass = 5f;             // Heavy enough to fall properly
                rb.drag = 0.5f;           // Some air resistance
                rb.angularDrag = 0.3f;    // Some rotational resistance
                rb.useGravity = true;     // Ensure gravity is ON
                rb.isKinematic = false;   // Ensure physics simulation is ON
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

                // Random upward and outward force
                Vector3 force = Vector3.up * upwardForce;
                force += new Vector3(
                    Random.Range(-1f, 1f) * horizontalForce,
                    0f,
                    Random.Range(-1f, 1f) * horizontalForce
                );

                rb.AddForce(force, ForceMode.Impulse);
                rb.AddTorque(Random.insideUnitSphere * 2f, ForceMode.Impulse);
            }

            // Create physics material
            var physicsMat = new PhysicMaterial("ResourcePhysicsMat")
            {
                dynamicFriction = 0.4f,
                staticFriction = 0.4f,
                bounciness = 0.3f,
                frictionCombine = PhysicMaterialCombine.Average,
                bounceCombine = PhysicMaterialCombine.Average
            };

            // Apply to ALL colliders (including children)
            var allColliders = drop.GetComponentsInChildren<Collider>(true);
            foreach (var col in allColliders)
            {
                col.material = physicsMat;
                col.isTrigger = false; // Ensure none are triggers

                // If it's a SphereCollider, set a small radius that fits the rock mesh
                if (col is SphereCollider sphereCol)
                {
                    sphereCol.radius = 0.15f; // Small radius to prevent floating but still collide
                    sphereCol.center = Vector3.zero;
                }
                // If it's a MeshCollider, make sure it's convex for Rigidbody physics
                else if (col is MeshCollider meshCol)
                {
                    meshCol.convex = true;
                }
            }

            // Ensure drop and all children are on Default layer (0) for physics collision
            drop.layer = 0;
            foreach (Transform child in drop.GetComponentsInChildren<Transform>(true))
            {
                child.gameObject.layer = 0;
            }

            if (enableDebugLogs)
            {
                Debug.Log($"[DigWorldDropSpawner] Physics setup - Layer: {drop.layer}, " +
                          $"Rigidbody: mass={rb?.mass}, gravity={rb?.useGravity}, kinematic={rb?.isKinematic}, " +
                          $"Colliders: {allColliders.Length}");
            }
        }

        /// <summary>
        /// Fallback color based on resource type when no config is set.
        /// </summary>
        private Color GetFallbackColor(UndergroundResourceType type)
        {
            return type switch
            {
                UndergroundResourceType.Dirt => new Color(0.55f, 0.40f, 0.25f),
                UndergroundResourceType.Clay => new Color(0.75f, 0.45f, 0.30f),
                UndergroundResourceType.SoftStone => new Color(0.65f, 0.60f, 0.55f),
                UndergroundResourceType.Stone => new Color(0.55f, 0.55f, 0.55f),
                UndergroundResourceType.Coal => new Color(0.20f, 0.20f, 0.20f),
                UndergroundResourceType.IronNugget or UndergroundResourceType.IronChunk => new Color(0.60f, 0.50f, 0.40f),
                UndergroundResourceType.CopperFragment or UndergroundResourceType.CopperPiece => new Color(0.80f, 0.50f, 0.30f),
                UndergroundResourceType.Quartz => new Color(0.95f, 0.95f, 1.0f),
                UndergroundResourceType.CrystalShard or UndergroundResourceType.CrystalDust => new Color(0.70f, 0.50f, 0.90f),
                UndergroundResourceType.AncientOre => new Color(0.50f, 0.60f, 0.45f),
                _ => new Color(0.6f, 0.5f, 0.4f) // Default brownish
            };
        }

        /// <summary>
        /// Public method to spawn a drop from external sources (like robots).
        /// </summary>
        public void SpawnDrop(DigResult result)
        {
            if (!result.success || result.resourceType == UndergroundResourceType.None || result.resourceAmount <= 0)
                return;

            StartCoroutine(SpawnDropAfterFrame(result));
        }

        /// <summary>
        /// Manually spawn a drop (for testing).
        /// </summary>
        [ContextMenu("Test Spawn Drop")]
        public void TestSpawnDrop()
        {
            var testResult = new DigResult
            {
                success = true,
                hitPosition = transform.position + Vector3.forward * 2f,
                resourceType = UndergroundResourceType.CrystalShard,
                resourceAmount = 1
            };
            SpawnDropInternal(testResult);
        }
    }

    /// <summary>
    /// Component that fades out and destroys a drop after a delay.
    /// </summary>
    public class DropFadeAndDestroy : MonoBehaviour
    {
        private float _lifetime;
        private float _fadeDuration;
        private float _timer;
        private bool _isFading;
        private MeshRenderer _renderer;
        private Color _originalColor;

        public void Initialize(float lifetime, float fadeDuration)
        {
            _lifetime = lifetime;
            _fadeDuration = fadeDuration;
            _timer = 0f;
            _isFading = false;

            _renderer = GetComponentInChildren<MeshRenderer>();
            if (_renderer != null && _renderer.material != null)
            {
                _originalColor = _renderer.material.color;

                // Enable transparency for fade
                var mat = _renderer.material;
                mat.SetFloat("_Surface", 1); // Transparent
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.EnableKeyword("_ALPHABLEND_ON");
                mat.renderQueue = 3000;
            }
        }

        private void Update()
        {
            _timer += Time.deltaTime;

            if (!_isFading && _timer >= _lifetime - _fadeDuration)
            {
                _isFading = true;
            }

            if (_isFading && _renderer != null)
            {
                float fadeProgress = (_timer - (_lifetime - _fadeDuration)) / _fadeDuration;
                fadeProgress = Mathf.Clamp01(fadeProgress);

                Color c = _originalColor;
                c.a = 1f - fadeProgress;
                _renderer.material.color = c;
            }

            if (_timer >= _lifetime)
            {
                Destroy(gameObject);
            }
        }
    }
}

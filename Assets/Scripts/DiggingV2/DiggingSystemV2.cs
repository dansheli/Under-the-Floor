using UnityEngine;
using UnderTheFloor.Managers;
using UnderTheFloor.Tools;
using System.Collections;
using System.Collections.Generic;
using System;

namespace UnderTheFloor.DiggingV2
{
    /// <summary>
    /// Represents the tier of the player's digging tool.
    /// Higher tiers have more dig power and can dig deeper.
    /// </summary>
    public enum ToolTier
    {
        WoodenDigger = 0,
        BasicPickaxe = 1,
        IronPickaxe = 2
    }

    /// <summary>
    /// Main digging system - handles player input, raycasting, and dig execution.
    /// </summary>
    public class DiggingSystemV2 : MonoBehaviour
    {
        // ===== EVENTS FOR DEBUG/EXTERNAL SYSTEMS =====
        /// <summary>
        /// Fired when a dig operation completes (success or fail).
        /// </summary>
        public event Action<DigResult> OnDigCompleted;

        [Header("References")]
        [Tooltip("The main camera for raycasting.")]
        public Camera playerCamera;

        [Tooltip("Reference to the underground terrain manager.")]
        public UndergroundTerrainManager terrainManager;

        [Tooltip("Reference to the held tool controller.")]
        public HeldToolController heldToolController;

        [Tooltip("Reference to the dig inventory bridge for awarding resources.")]
        public DigInventoryBridge inventoryBridge;

        [Tooltip("Reference to the tool visual controller for triggering dig animations.")]
        public Player.PlayerToolVisualController toolVisualController;

        [Header("Raycast Settings")]
        [Tooltip("Maximum dig range in meters.")]
        [Range(1f, 10f)]
        public float maxDigRange = 5f;

        [Tooltip("Layer mask for diggable surfaces.")]
        public LayerMask diggableMask;

        [Tooltip("Name of the diggable layer (used for auto-configuration).")]
        [SerializeField] private string diggableLayerName = "Diggable";

        [Header("Input Settings")]
        [Tooltip("Input button for digging (left mouse).")]
        public KeyCode digButton = KeyCode.Mouse0;

        [Tooltip("Alternative input for digging (disabled - right mouse is for robot commands).")]
        public KeyCode altDigButton = KeyCode.None;

        [Header("Cooldown")]
        [Tooltip("Minimum time between dig actions.")]
        [Range(0.1f, 2f)]
        public float digCooldown = 0.3f;

        [Header("Speed Modifier")]
        [Tooltip("Runtime multiplier for dig speed. Higher = faster digging.")]
        [SerializeField] private float digSpeedMultiplier = 1.0f;

        [Header("Tool Tier System")]
        [Tooltip("Current tool tier - affects dig power and max depth.")]
        [SerializeField] private ToolTier currentToolTier = ToolTier.WoodenDigger;

        private float baseDigPower = 1f;
        private float currentDigPower = 1f;
        private float toolComfortDepth = 15f; // Depth where tool works at full efficiency
        private string currentToolName = "Wooden Digger";

        [Header("Depth-Based Soil Hardness")]
        [Tooltip("Depth thresholds for soil hardness tiers (in meters below surface).")]
        [SerializeField] private float softLayerMaxDepth = 5f;      // Hardness 1.0
        [SerializeField] private float mediumLayerMaxDepth = 15f;   // Hardness 1.5
        [SerializeField] private float hardLayerMaxDepth = 30f;     // Hardness 2.0
        // Beyond hardLayerMaxDepth: Hardness 2.8 (very hard)

        [Header("Dig Duration Scaling")]
        [Tooltip("Base dig duration in seconds (before hardness/power adjustments).")]
        [SerializeField] private float baseDigDuration = 0.5f;

        [Tooltip("Minimum speed factor (0.3 = 3.3x faster max).")]
        [SerializeField] private float minSpeedFactor = 0.3f;

        [Tooltip("Maximum speed factor (3.0 = 3x slower max).")]
        [SerializeField] private float maxSpeedFactor = 3.0f;

        // Current state tracking for UI display
        private float currentDigDepthMeters = 0f;
        private float currentSoilHardness = 1f;
        private float currentCalculatedDuration = 0.5f;
        private float currentSpeedFactor = 1f;

        [Header("Debug")]
        public bool enableDebugLogs = true;
        public bool drawDebugRay = true;

        // Runtime state
        private float lastDigTime;
        private bool isDigging;
        private float digTimer;
        private Vector3 pendingDigPosition;
        private bool hasPendingDig;

        // Current tool
        private DigToolProfile currentToolProfile;

        public static DiggingSystemV2 Instance { get; private set; }

        /// <summary>
        /// Reset static instance when entering play mode.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticInstance()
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
                Destroy(this);
                return;
            }
        }

        private void Start()
        {
            // Auto-find references if not set
            if (playerCamera == null)
                playerCamera = Camera.main;

            if (terrainManager == null)
                terrainManager = FindObjectOfType<UndergroundTerrainManager>();

            if (heldToolController == null)
                heldToolController = FindObjectOfType<HeldToolController>();

            if (inventoryBridge == null)
                inventoryBridge = FindObjectOfType<DigInventoryBridge>();

            if (toolVisualController == null)
                toolVisualController = FindObjectOfType<Player.PlayerToolVisualController>();

            // Set default layer mask if not configured
            if (diggableMask == 0)
            {
                diggableMask = 1 << 7; // Diggable layer (7)
                if (enableDebugLogs)
                    Debug.Log("[DiggingSystemV2] Auto-set diggableMask to layer 7 (Diggable)");
            }

            // Auto-sync with terrain chunk layer (runs after a short delay to allow terrain creation)
            StartCoroutine(AutoSyncLayerMask());

            // Subscribe to tool animation event if available
            if (heldToolController != null)
            {
                // TODO: Subscribe to OnDigAnimationHit event when available
                // heldToolController.OnDigAnimationHit += OnToolAnimationHit;
            }

            // Initialize tool tier defaults
            InitializeToolTier();

            ValidateSetup();
        }

        /// <summary>
        /// Auto-sync diggableMask with the actual terrain chunk layer after terrain is created.
        /// </summary>
        private IEnumerator AutoSyncLayerMask()
        {
            // Wait a few frames for terrain to be created
            for (int i = 0; i < 5; i++)
            {
                yield return null;

                var terrainChunk = FindObjectOfType<UndergroundTerrainChunk>();
                if (terrainChunk != null)
                {
                    int chunkLayer = terrainChunk.gameObject.layer;
                    bool isInMask = (diggableMask.value & (1 << chunkLayer)) != 0;

                    if (!isInMask)
                    {
                        // Add the chunk's layer to our mask
                        diggableMask |= (1 << chunkLayer);
                        if (enableDebugLogs)
                        {
                            string layerName = LayerMask.LayerToName(chunkLayer);
                            Debug.Log($"[DiggingSystemV2] Auto-added terrain chunk layer '{layerName}'({chunkLayer}) to diggableMask. New mask: {diggableMask.value}");
                        }
                    }
                    yield break; // Done
                }
            }

            if (enableDebugLogs)
                Debug.LogWarning("[DiggingSystemV2] AutoSyncLayerMask: Could not find UndergroundTerrainChunk after 5 frames");
        }

        private void ValidateSetup()
        {
            bool valid = true;

            if (playerCamera == null)
            {
                Debug.LogError("[DiggingSystemV2] No camera assigned!");
                valid = false;
            }

            if (terrainManager == null)
            {
                Debug.LogError("[DiggingSystemV2] No terrain manager assigned!");
                valid = false;
            }

            // ALWAYS auto-fix diggableMask to include the terrain chunk's layer
            var terrainChunk = FindObjectOfType<UndergroundTerrainChunk>();
            if (terrainChunk != null)
            {
                int chunkLayer = terrainChunk.gameObject.layer;
                bool chunkInMask = (diggableMask.value & (1 << chunkLayer)) != 0;

                if (!chunkInMask)
                {
                    diggableMask |= (1 << chunkLayer);
                    Debug.Log($"[DiggingSystemV2] Auto-added terrain layer {chunkLayer} to diggableMask. New value: {diggableMask.value}");
                }
            }

            // Fallback: if diggableMask is still 0, set it to layer 7
            if (diggableMask.value == 0)
            {
                diggableMask = 1 << 7;
                Debug.Log("[DiggingSystemV2] diggableMask was 0, set to layer 7 (128)");
            }

            if (valid && enableDebugLogs)
            {
                Debug.Log("[DiggingSystemV2] Setup validated successfully!");
                Debug.Log($"  Camera: {playerCamera.name}");
                Debug.Log($"  Terrain: {terrainManager.name}");
                Debug.Log($"  Max Range: {maxDigRange}m");
                Debug.Log($"  Diggable Mask: {diggableMask.value} -> Layers: {LayerMaskToNames(diggableMask)}");
            }
        }

        private void Update()
        {
            // Update current tool profile
            UpdateCurrentToolProfile();

            // Handle input
            HandleInput();

            // Process pending dig timer
            ProcessDigTimer();

            // Debug visualization
            if (drawDebugRay && playerCamera != null)
            {
                Debug.DrawRay(playerCamera.transform.position, playerCamera.transform.forward * maxDigRange, Color.yellow);
            }
        }

        private void UpdateCurrentToolProfile()
        {
            currentToolProfile = null;

            // First, try to get profile from PlayerToolVisualController (FPS tool-only view)
            // Use the direct accessor method which knows where the tool instance is
            if (toolVisualController != null)
            {
                var profile = toolVisualController.GetCurrentToolProfile();
                if (profile != null)
                {
                    currentToolProfile = profile;
                    return;
                }
                else if (enableDebugLogs && Time.frameCount % 120 == 0)
                {
                    Debug.LogWarning($"[DiggingSystemV2] toolVisualController.GetCurrentToolProfile() returned null");
                }
            }
            else if (enableDebugLogs && Time.frameCount % 120 == 0)
            {
                Debug.LogWarning($"[DiggingSystemV2] toolVisualController is null!");
            }

            // Try HeldToolController as fallback (if it's enabled)
            if (heldToolController != null && heldToolController.enabled)
            {
                Transform currentTool = heldToolController.transform.childCount > 0
                    ? heldToolController.transform.GetChild(0)
                    : null;

                if (currentTool != null)
                {
                    var link = currentTool.GetComponent<ToolDigProfileLink>();
                    if (link != null && link.HasValidProfile)
                    {
                        currentToolProfile = link.profile;
                        return;
                    }
                }
            }

            // Final fallback: try to find any ToolDigProfileLink in scene
            if (currentToolProfile == null)
            {
                var link = FindObjectOfType<ToolDigProfileLink>();
                if (link != null && link.HasValidProfile)
                {
                    currentToolProfile = link.profile;
                }
            }
        }

        private void HandleInput()
        {
            if (currentToolProfile == null)
            {
                // No tool equipped - can't dig
                // Debug: Log once per second to avoid spam
                if (enableDebugLogs && Time.frameCount % 60 == 0)
                {
                    Debug.LogWarning($"[DiggingSystemV2] HandleInput: No tool profile! toolVisualController={toolVisualController != null}");
                }
                return;
            }

            bool digPressed = Input.GetKeyDown(digButton) || Input.GetKeyDown(altDigButton);
            bool digHeld = Input.GetKey(digButton) || Input.GetKey(altDigButton);

            if (currentToolProfile.inputMode == DigInputMode.Click)
            {
                // Click mode: dig once per press
                if (digPressed && CanDig())
                {
                    TryStartDig();
                }
            }
            else // Hold mode
            {
                // Hold mode: continuous digging while held
                if (digHeld && CanDig())
                {
                    TryStartDig();
                }
            }
        }

        private bool CanDig()
        {
            // Check cooldown (uses speed multiplier for faster digging)
            if (Time.time - lastDigTime < EffectiveCooldown)
                return false;

            // Check if already digging
            if (isDigging)
                return false;

            // Check if game is paused
            if (GameManager.Instance != null && GameManager.Instance.IsPaused)
                return false;

            return true;
        }

        private void TryStartDig()
        {
            if (playerCamera == null || terrainManager == null)
                return;

            // Raycast to find dig target
            Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
            RaycastHit hit;

            // Auto-fix diggableMask if it's empty (common issue when terrain is created at runtime)
            if (diggableMask.value == 0)
            {
                var terrainChunk = FindObjectOfType<UndergroundTerrainChunk>();
                if (terrainChunk != null)
                {
                    int chunkLayer = terrainChunk.gameObject.layer;
                    diggableMask |= (1 << chunkLayer);
                    Debug.Log($"[DiggingSystemV2] Fixed empty diggableMask - added layer {chunkLayer}. Mask now: {diggableMask.value}");
                }
            }

            if (Physics.Raycast(ray, out hit, maxDigRange, diggableMask))
            {
                if (enableDebugLogs)
                {
                    Debug.Log($"[DiggingSystemV2] Raycast hit: {hit.collider.name} at {hit.point}");
                }

                // Check if this is our terrain
                if (!terrainManager.IsInsideBounds(hit.point))
                {
                    if (enableDebugLogs)
                        Debug.Log("[DiggingSystemV2] Hit point outside terrain bounds");
                    return;
                }

                // Calculate depth and soil hardness at this position
                float surfaceY = 0f; // Adjust if surface is at different Y
                float depthAtHit = Mathf.Max(0f, surfaceY - hit.point.y);
                currentDigDepthMeters = depthAtHit;

                // Get soil hardness and recalculate dig duration based on tool power
                float soilHardness = GetSoilHardnessForDepth(depthAtHit);
                RecalculateDigDuration(soilHardness);

                // Start dig process using the calculated duration
                isDigging = true;
                digTimer = currentCalculatedDuration;
                pendingDigPosition = hit.point;
                hasPendingDig = true;

                // Trigger tool dig animation
                if (toolVisualController != null)
                {
                    toolVisualController.PlayDigAnimation();
                }

                if (enableDebugLogs)
                {
                    Debug.Log($"[DiggingSystemV2] Started dig at depth {depthAtHit:F1}m: " +
                              $"hardness={soilHardness:F2}, power={currentDigPower:F2}, " +
                              $"duration={currentCalculatedDuration:F2}s");
                }
            }
            else
            {
                if (enableDebugLogs)
                {
                    Debug.Log("[DiggingSystemV2] Raycast missed - no diggable surface in range");
                    Debug.Log($"[DiggingSystemV2] Ray origin: {ray.origin}, direction: {ray.direction}, maxRange: {maxDigRange}");
                    Debug.Log($"[DiggingSystemV2] DiggableMask: {diggableMask.value} -> {LayerMaskToNames(diggableMask)}");

                    // Run diagnostic raycast to find what we ARE hitting
                    DiagnosticRaycastAll(ray, maxDigRange * 2f);
                }
            }
        }

        private void ProcessDigTimer()
        {
            if (!isDigging)
                return;

            digTimer -= Time.deltaTime;

            if (digTimer <= 0f)
            {
                // Timer complete - execute pending dig
                if (hasPendingDig)
                {
                    ExecuteDig(pendingDigPosition);
                    hasPendingDig = false;
                }

                isDigging = false;
            }
        }

        private void ExecuteDig(Vector3 position)
        {
            if (terrainManager == null || currentToolProfile == null)
                return;

            // Calculate depth from surface (assuming Y=0 is surface, negative is underground)
            // Depth is positive value representing how far below surface
            float surfaceY = 0f; // Adjust if your surface is at a different Y
            float depthAtPosition = Mathf.Max(0f, surfaceY - position.y);

            // Update tracking for UI
            currentDigDepthMeters = depthAtPosition;

            // NOTE: No hard depth limit! Digging is always possible but gets progressively slower.
            // The GetSoilHardnessForDepth formula handles depth-based difficulty scaling.
            // Higher tier tools have higher "comfort depth" where they work efficiently.
            // Beyond comfort depth, digging becomes progressively slower but never blocked.

            // Attempt the dig
            DigResult result;
            bool success = terrainManager.TryDig(position, currentToolProfile, out result);

            if (success)
            {
                lastDigTime = Time.time;

                // Update depth in GameManager
                if (GameManager.Instance != null)
                {
                    int depthInt = Mathf.RoundToInt(result.resultingDepth);
                    GameManager.Instance.UpdateDepth(depthInt);
                }

                // NOTE: Auto-award disabled - resources are now picked up manually from world drops
                // The DigWorldDropSpawner creates ResourcePickup objects that the player must interact with
                // if (inventoryBridge != null && result.resourceAmount > 0)
                // {
                //     inventoryBridge.AwardDigResult(result);
                // }

                // Trigger feedback (TODO: integrate with DigFeedbackController)
                OnDigSuccess(result);

                // Fire event for debug/external systems
                if (enableDebugLogs)
                {
                    int subscriberCount = OnDigCompleted?.GetInvocationList()?.Length ?? 0;
                    Debug.Log($"[DiggingSystemV2] OnDigCompleted invoking with {subscriberCount} subscribers. " +
                              $"type={result.resourceType}, amount={result.resourceAmount}, pos={result.hitPosition}");
                }
                OnDigCompleted?.Invoke(result);

                if (enableDebugLogs)
                {
                    Debug.Log($"[DiggingSystemV2] Dig executed: {result}");
                }
            }
            else
            {
                // Fire event even for failed digs
                OnDigCompleted?.Invoke(result);

                if (enableDebugLogs)
                {
                    Debug.Log($"[DiggingSystemV2] Dig failed at {position}");
                }
            }
        }

        /// <summary>
        /// Called when a tool animation hit event fires.
        /// </summary>
        private void OnToolAnimationHit()
        {
            if (hasPendingDig)
            {
                ExecuteDig(pendingDigPosition);
                hasPendingDig = false;
                isDigging = false;
            }
        }

        /// <summary>
        /// Called after a successful dig for feedback effects.
        /// </summary>
        private void OnDigSuccess(DigResult result)
        {
            // Fire screen shake event if configured
            GameEvents.OnScreenShake?.Invoke(0.1f);

            // Fire floating text event
            if (result.resourceAmount > 0)
            {
                string text = $"+{result.resourceAmount} {result.resourceType}";
                GameEvents.OnFloatingText?.Invoke(text, result.hitPosition);
            }

            // TODO: Trigger DigFeedbackController for particles and sounds
        }

        /// <summary>
        /// Get the current tool profile being used.
        /// </summary>
        public DigToolProfile GetCurrentToolProfile()
        {
            return currentToolProfile;
        }

        /// <summary>
        /// Force set a tool profile (useful for testing).
        /// </summary>
        public void SetToolProfile(DigToolProfile profile)
        {
            currentToolProfile = profile;
        }

        /// <summary>
        /// Gets the current dig speed multiplier.
        /// </summary>
        public float DigSpeedMultiplier => digSpeedMultiplier;

        /// <summary>
        /// Sets the dig speed multiplier at runtime (e.g., from UpgradeStation).
        /// Higher values = faster digging (reduced cooldown and dig duration).
        /// </summary>
        /// <param name="multiplier">Speed multiplier (1.0 = normal, 1.5 = 50% faster)</param>
        public void SetDigSpeedMultiplier(float multiplier)
        {
            multiplier = Mathf.Max(0.1f, multiplier); // Minimum 0.1x to avoid division issues
            digSpeedMultiplier = multiplier;

            if (enableDebugLogs)
            {
                float effectiveCooldown = digCooldown / digSpeedMultiplier;
                Debug.Log($"[DiggingSystemV2] Dig speed multiplier set to {digSpeedMultiplier}x (effective cooldown: {effectiveCooldown:F2}s)");
            }
        }

        /// <summary>
        /// Gets the effective cooldown after applying speed multiplier.
        /// </summary>
        private float EffectiveCooldown => digCooldown / digSpeedMultiplier;

        /// <summary>
        /// Gets the effective dig duration after applying speed multiplier.
        /// </summary>
        private float GetEffectiveDigDuration(float baseDuration)
        {
            return baseDuration / digSpeedMultiplier;
        }

        /// <summary>
        /// Gets the effective cooldown for debug display.
        /// </summary>
        public float CurrentEffectiveCooldown => EffectiveCooldown;

        /// <summary>
        /// Gets the effective dig duration for debug display (uses current tool profile).
        /// </summary>
        public float CurrentEffectiveDigDuration
        {
            get
            {
                if (currentToolProfile != null)
                    return GetEffectiveDigDuration(currentToolProfile.digDuration);
                return 0f;
            }
        }

        /// <summary>
        /// Gets the base cooldown value (before speed multiplier).
        /// </summary>
        public float BaseCooldown => digCooldown;

        #region Tool Tier System

        /// <summary>
        /// Gets the current tool tier.
        /// </summary>
        public ToolTier CurrentToolTier => currentToolTier;

        /// <summary>
        /// Gets the current tool's display name.
        /// </summary>
        public string CurrentToolName => currentToolName;

        /// <summary>
        /// Gets the current dig power (based on tool tier).
        /// </summary>
        public float CurrentDigPower => currentDigPower;

        /// <summary>
        /// Gets the tool's comfort depth in meters (based on tool tier).
        /// This is the depth at which the tool works at full efficiency.
        /// Digging beyond this is still possible but progressively slower.
        /// </summary>
        public float CurrentMaxDigDepth => toolComfortDepth;

        /// <summary>
        /// Gets the current depth of the last dig attempt (for UI display).
        /// </summary>
        public float CurrentDigDepthMeters => currentDigDepthMeters;

        /// <summary>
        /// Gets the soil hardness at current depth (for UI display).
        /// </summary>
        public float CurrentSoilHardness => currentSoilHardness;

        /// <summary>
        /// Gets the calculated dig duration based on hardness/power formula (for UI display).
        /// </summary>
        public float CurrentCalculatedDuration => currentCalculatedDuration;

        /// <summary>
        /// Gets the current speed factor (hardness/power, clamped) for UI display.
        /// </summary>
        public float CurrentSpeedFactor => currentSpeedFactor;

        /// <summary>
        /// Gets the base dig duration before hardness/power adjustments.
        /// </summary>
        public float BaseDigDuration => baseDigDuration;

        /// <summary>
        /// Calculates the soil hardness at a given depth.
        /// Uses a progressive system: base hardness by layer + depth penalty beyond comfort zone.
        /// Hardness is used in the formula: digDuration = baseDuration * (hardness / toolPower)
        ///
        /// The system works as follows:
        /// 1. Base hardness increases with depth (soft -> medium -> hard -> very hard layers)
        /// 2. Beyond the tool's "comfort depth", hardness increases progressively
        /// 3. Higher tier tools have higher comfort depths and more power to overcome hardness
        /// </summary>
        /// <param name="depthMeters">Depth below surface in meters (positive value).</param>
        /// <returns>Soil hardness value at this depth.</returns>
        public float GetSoilHardnessForDepth(float depthMeters)
        {
            depthMeters = Mathf.Abs(depthMeters); // Ensure positive

            // Base hardness from soil layers
            float baseHardness;
            if (depthMeters <= softLayerMaxDepth)
            {
                // Soft layer: hardness 1.0
                baseHardness = 1.0f;
            }
            else if (depthMeters <= mediumLayerMaxDepth)
            {
                // Medium layer: hardness 1.5
                baseHardness = 1.5f;
            }
            else if (depthMeters <= hardLayerMaxDepth)
            {
                // Hard layer: hardness 2.0
                baseHardness = 2.0f;
            }
            else
            {
                // Very hard layer: hardness 2.5
                baseHardness = 2.5f;
            }

            // Progressive depth penalty beyond tool's comfort zone
            // This makes lower-tier tools struggle more at deeper levels
            float depthPenalty = 0f;
            if (depthMeters > toolComfortDepth)
            {
                // Calculate how far beyond comfort zone (as a ratio)
                float beyondComfort = depthMeters - toolComfortDepth;
                // Exponential penalty: every 10m beyond comfort adds increasing difficulty
                // Formula: penalty = (beyondComfort / 10)^1.5
                depthPenalty = Mathf.Pow(beyondComfort / 10f, 1.5f);
            }

            float totalHardness = baseHardness + depthPenalty;

            if (enableDebugLogs && depthPenalty > 0)
            {
                Debug.Log($"[DiggingSystemV2] Depth {depthMeters:F1}m: baseHardness={baseHardness:F2}, " +
                          $"comfortDepth={toolComfortDepth:F1}m, depthPenalty={depthPenalty:F2}, " +
                          $"totalHardness={totalHardness:F2}");
            }

            return totalHardness;
        }

        /// <summary>
        /// Recalculates the dig duration based on tool power vs soil hardness.
        /// Formula: digDuration = baseDuration * clamp(hardness / power, min, max) / speedMultiplier
        /// </summary>
        /// <param name="soilHardness">Hardness value of the soil being dug.</param>
        private void RecalculateDigDuration(float soilHardness)
        {
            // Ensure power is never zero
            float safePower = Mathf.Max(0.01f, currentDigPower);

            // Core formula: harder soil = slower, stronger tool = faster
            float rawFactor = soilHardness / safePower;

            // Clamp to reasonable bounds
            currentSpeedFactor = Mathf.Clamp(rawFactor, minSpeedFactor, maxSpeedFactor);

            // Apply speed multiplier from upgrades (higher speed = shorter duration)
            currentCalculatedDuration = (baseDigDuration * currentSpeedFactor) / digSpeedMultiplier;

            // Store hardness for UI
            currentSoilHardness = soilHardness;

            if (enableDebugLogs)
            {
                Debug.Log($"[DiggingSystemV2] Dig duration calculated: " +
                          $"base={baseDigDuration:F2}s, power={currentDigPower:F2}, hardness={soilHardness:F2}, " +
                          $"rawFactor={rawFactor:F2}, clampedFactor={currentSpeedFactor:F2}, " +
                          $"speedMult={digSpeedMultiplier:F2}x, final={currentCalculatedDuration:F2}s");
            }
        }

        /// <summary>
        /// Checks if the current tool can dig at the specified depth.
        /// Always returns true - there is no hard depth limit.
        /// Digging beyond comfort depth is slower but always possible.
        /// </summary>
        /// <param name="depthMeters">Depth to check.</param>
        /// <returns>Always true - digging is always possible.</returns>
        public bool CanDigAtDepth(float depthMeters)
        {
            return true; // No hard depth limit - digging is always possible
        }

        /// <summary>
        /// Sets the tool tier and updates dig power and comfort depth accordingly.
        /// Called by UpgradeStation when the player upgrades their tool.
        ///
        /// Tool Power Values (designed for continuous formula):
        /// - Wooden Digger (Tier 1): power 1.0, comfort 15m - struggles beyond 15m, very slow at 30m+
        /// - Basic Pickaxe (Tier 2): power 2.0, comfort 30m - good to 30m, slower beyond
        /// - Iron Pickaxe (Tier 3):  power 3.5, comfort 50m - excellent to 50m, handles deep well
        ///
        /// Comfort Depth: The depth at which the tool works at full efficiency.
        /// Beyond this, digging gets progressively slower (but never blocked).
        /// </summary>
        /// <param name="tier">The new tool tier to set.</param>
        public void SetToolTier(ToolTier tier)
        {
            currentToolTier = tier;

            switch (tier)
            {
                case ToolTier.WoodenDigger:
                    currentToolName = "Wooden Digger";
                    baseDigPower = 1.0f;
                    toolComfortDepth = 15f;
                    break;
                case ToolTier.BasicPickaxe:
                    currentToolName = "Basic Pickaxe";
                    baseDigPower = 2.0f;
                    toolComfortDepth = 30f;
                    break;
                case ToolTier.IronPickaxe:
                    currentToolName = "Iron Pickaxe";
                    baseDigPower = 3.5f;
                    toolComfortDepth = 50f;
                    break;
                default:
                    currentToolName = "Unknown Tool";
                    baseDigPower = 1.0f;
                    toolComfortDepth = 15f;
                    break;
            }

            // Update current dig power (can be combined with other multipliers later)
            currentDigPower = baseDigPower;

            if (enableDebugLogs)
            {
                Debug.Log($"[DiggingSystemV2] Tool tier set to {currentToolTier} ({currentToolName}), " +
                          $"digPower = {currentDigPower:F2}, comfortDepth = {toolComfortDepth:F1}m");
            }
        }

        /// <summary>
        /// Initializes the tool tier to defaults. Called on Start.
        /// </summary>
        private void InitializeToolTier()
        {
            SetToolTier(currentToolTier);
        }

        #endregion

        private void OnDrawGizmosSelected()
        {
            if (playerCamera != null)
            {
                // Draw raycast line
                Gizmos.color = Color.yellow;
                Gizmos.DrawLine(
                    playerCamera.transform.position,
                    playerCamera.transform.position + playerCamera.transform.forward * maxDigRange
                );

                // Draw dig radius at end of ray
                if (currentToolProfile != null)
                {
                    Gizmos.color = new Color(1f, 0.5f, 0f, 0.5f);
                    Gizmos.DrawWireSphere(
                        playerCamera.transform.position + playerCamera.transform.forward * maxDigRange,
                        currentToolProfile.digRadius
                    );
                }
            }
        }

        #region Diagnostic Helpers

        /// <summary>
        /// Converts a LayerMask to a list of layer names for debugging.
        /// </summary>
        private string LayerMaskToNames(LayerMask mask)
        {
            List<string> layers = new List<string>();
            for (int i = 0; i < 32; i++)
            {
                if ((mask.value & (1 << i)) != 0)
                {
                    string layerName = LayerMask.LayerToName(i);
                    if (!string.IsNullOrEmpty(layerName))
                        layers.Add($"{layerName}({i})");
                    else
                        layers.Add($"Layer{i}");
                }
            }
            return layers.Count > 0 ? string.Join(", ", layers) : "(none)";
        }

        /// <summary>
        /// Diagnostic raycast that checks all hits regardless of layer.
        /// </summary>
        private void DiagnosticRaycastAll(Ray ray, float maxDistance)
        {
            RaycastHit[] hits = Physics.RaycastAll(ray, maxDistance);
            Debug.Log($"[DiggingSystemV2 DIAG] RaycastAll found {hits.Length} hits:");

            foreach (var hit in hits)
            {
                string layerName = LayerMask.LayerToName(hit.collider.gameObject.layer);
                bool isTerrainChunk = hit.collider.GetComponent<UndergroundTerrainChunk>() != null;
                bool hasTerrainManager = hit.collider.GetComponentInParent<UndergroundTerrainManager>() != null;

                Debug.Log($"  - {hit.collider.name} @ {hit.point:F2}, " +
                          $"layer={layerName}({hit.collider.gameObject.layer}), " +
                          $"distance={hit.distance:F2}m, " +
                          $"isTerrainChunk={isTerrainChunk}, " +
                          $"hasTerrainManager={hasTerrainManager}");
            }

            // Check if terrain exists but wasn't hit due to layer mismatch
            if (hits.Length == 0)
            {
                var terrainChunk = FindObjectOfType<UndergroundTerrainChunk>();
                if (terrainChunk != null)
                {
                    int chunkLayer = terrainChunk.gameObject.layer;
                    string chunkLayerName = LayerMask.LayerToName(chunkLayer);
                    bool isInMask = (diggableMask.value & (1 << chunkLayer)) != 0;
                    Debug.LogWarning($"[DiggingSystemV2 DIAG] TerrainChunk exists on layer {chunkLayerName}({chunkLayer}), " +
                                    $"included in diggableMask: {isInMask}");

                    // Check if chunk has collider
                    var collider = terrainChunk.GetComponent<Collider>();
                    if (collider == null)
                        Debug.LogError("[DiggingSystemV2 DIAG] TerrainChunk has NO COLLIDER!");
                    else if (!collider.enabled)
                        Debug.LogError("[DiggingSystemV2 DIAG] TerrainChunk collider is DISABLED!");
                    else
                        Debug.Log($"[DiggingSystemV2 DIAG] TerrainChunk collider: {collider.GetType().Name}, enabled={collider.enabled}");
                }
                else
                {
                    Debug.LogWarning("[DiggingSystemV2 DIAG] No UndergroundTerrainChunk found in scene!");
                }
            }
        }

        #endregion
    }
}

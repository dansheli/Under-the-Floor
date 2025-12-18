using UnityEngine;
using UnderTheFloor.DiggingV2;
using UnderTheFloor.Tools;

namespace UnderTheFloor.Player
{
    /// <summary>
    /// Controls the visual representation of the player's held tool in first-person view.
    /// Handles tool switching, animations, and idle bob/sway effects.
    /// Integrates with DiggingSystemV2 by adding ToolDigProfileLink to spawned tools.
    /// Runs after HeldToolController to ensure we take over tool visuals.
    /// </summary>
    [DefaultExecutionOrder(100)] // Run after HeldToolController
    public class PlayerToolVisualController : MonoBehaviour
    {
        [Header("Tool Holder (uses existing ToolHolder if present)")]
        [SerializeField] private Transform toolAnchor;

        [Header("Tool Prefabs")]
        [SerializeField] private GameObject pickaxeTier1Prefab;
        [SerializeField] private GameObject pickaxeTier2Prefab;
        [SerializeField] private GameObject pickaxeTier3Prefab;

        [Header("Idle Animation")]
        [SerializeField] private float bobSpeed = 2f;
        [SerializeField] private float bobAmount = 0.02f;
        [SerializeField] private float swayAmount = 1f;
        [SerializeField] private float swaySmooth = 5f;

        [Header("Input")]
        [SerializeField] private KeyCode digButton = KeyCode.Mouse0;
        [SerializeField] private KeyCode upgradeTestKey = KeyCode.U;

        [Header("References")]
        [SerializeField] private DiggingSystemV2 diggingSystem;

        // Current tool instance
        private GameObject currentToolInstance;
        private Animator currentAnimator;
        private int currentTier = 1;

        /// <summary>
        /// Public accessor to the tool's Animator for external scripts to trigger animations.
        /// </summary>
        public Animator ToolAnimator => currentAnimator;

        // Idle animation state
        private Vector3 initialLocalPosition;
        private Quaternion initialLocalRotation;
        private float bobTimer;

        // Sway tracking
        private float lastMouseX;
        private float lastMouseY;
        private float currentSwayX;
        private float currentSwayY;

        // Animation hashes
        private static readonly int DigTrigger = Animator.StringToHash("Dig");

        // Input tracking for dig animation
        private bool isDigAnimationPlaying = false;
        private Coroutine digAnimationCoroutine;

        private void Awake()
        {
            // Find main camera
            var mainCam = Camera.main;
            if (mainCam == null)
            {
                Debug.LogError("[PlayerToolVisualController] No Main Camera found!");
                return;
            }

            // Disable HeldToolController to avoid conflicts (we take over tool visuals)
            DisableHeldToolController();

            // Auto-find or create tool holder - prefer existing "ToolHolder" for DiggingSystemV2 compatibility
            if (toolAnchor == null)
            {
                // First, try to find existing ToolHolder (created by HeldToolController or already in scene)
                toolAnchor = mainCam.transform.Find("ToolHolder");

                // If no ToolHolder, try ToolAnchor
                if (toolAnchor == null)
                {
                    toolAnchor = mainCam.transform.Find("ToolAnchor");
                }

                // Create new one if neither exists
                if (toolAnchor == null)
                {
                    var holderObj = new GameObject("ToolHolder");
                    holderObj.transform.SetParent(mainCam.transform);
                    holderObj.transform.localPosition = new Vector3(0.3f, -0.35f, 0.5f);
                    holderObj.transform.localRotation = Quaternion.identity;
                    toolAnchor = holderObj.transform;
                    Debug.Log("[PlayerToolVisualController] Created new ToolHolder under camera");
                }
                else
                {
                    Debug.Log($"[PlayerToolVisualController] Found existing {toolAnchor.name} under camera");
                    // Clear any existing children (old visuals from HeldToolController)
                    ClearToolHolder();
                }
            }

            // Auto-find digging system
            if (diggingSystem == null)
            {
                diggingSystem = FindObjectOfType<DiggingSystemV2>();
            }
        }

        /// <summary>
        /// Disables HeldToolController to prevent conflicts.
        /// We take over tool visual management.
        /// </summary>
        private void DisableHeldToolController()
        {
            var heldToolController = FindObjectOfType<HeldToolController>();
            if (heldToolController != null)
            {
                heldToolController.enabled = false;
                Debug.Log("[PlayerToolVisualController] Disabled HeldToolController (using tool-only view)");
            }
        }

        /// <summary>
        /// Clears any existing tool visuals from the holder.
        /// </summary>
        private void ClearToolHolder()
        {
            if (toolAnchor == null) return;

            for (int i = toolAnchor.childCount - 1; i >= 0; i--)
            {
                var child = toolAnchor.GetChild(i);
                Debug.Log($"[PlayerToolVisualController] Removing old tool visual: {child.name}");
                Destroy(child.gameObject);
            }
        }

        private void Start()
        {
            // Subscribe to digging events
            if (diggingSystem != null)
            {
                diggingSystem.OnDigCompleted += HandleDigCompleted;
            }

            // Clean up any tools HeldToolController might have spawned (runs after it due to execution order)
            ClearToolHolder();

            // Spawn initial tool with ToolDigProfileLink
            SpawnTool(currentTier);
        }

        private void OnDestroy()
        {
            // Unsubscribe from events
            if (diggingSystem != null)
            {
                diggingSystem.OnDigCompleted -= HandleDigCompleted;
            }
        }

        private void Update()
        {
            if (currentToolInstance == null || toolAnchor == null) return;

            // Check for dig input to trigger animation
            if (Input.GetKeyDown(digButton) && !isDigAnimationPlaying)
            {
                TriggerDigAnimation();
            }

            // Test key: Cycle to next tier (U key by default)
            if (Input.GetKeyDown(upgradeTestKey))
            {
                int nextTier = currentTier >= 3 ? 1 : currentTier + 1;
                Debug.Log($"[PlayerToolVisualController] Test upgrade: Tier {currentTier} -> Tier {nextTier}");
                UpgradeTool(nextTier);
            }

            UpdateIdleBob();
            UpdateSway();
        }

        private void UpdateIdleBob()
        {
            bobTimer += Time.deltaTime * bobSpeed;

            float bobOffsetY = Mathf.Sin(bobTimer) * bobAmount;
            float bobOffsetX = Mathf.Cos(bobTimer * 0.5f) * bobAmount * 0.5f;

            Vector3 bobOffset = new Vector3(bobOffsetX, bobOffsetY, 0);
            currentToolInstance.transform.localPosition = initialLocalPosition + bobOffset;
        }

        private void UpdateSway()
        {
            // Get mouse movement
            float mouseX = Input.GetAxis("Mouse X");
            float mouseY = Input.GetAxis("Mouse Y");

            // Calculate target sway
            float targetSwayX = -mouseX * swayAmount;
            float targetSwayY = -mouseY * swayAmount;

            // Smooth sway
            currentSwayX = Mathf.Lerp(currentSwayX, targetSwayX, Time.deltaTime * swaySmooth);
            currentSwayY = Mathf.Lerp(currentSwayY, targetSwayY, Time.deltaTime * swaySmooth);

            // Apply sway rotation
            Quaternion swayRotation = Quaternion.Euler(currentSwayY, currentSwayX, 0);
            currentToolInstance.transform.localRotation = initialLocalRotation * swayRotation;
        }

        /// <summary>
        /// Spawns the appropriate tool based on tier.
        /// Adds ToolDigProfileLink for DiggingSystemV2 integration.
        /// </summary>
        public void SpawnTool(int tier)
        {
            // Destroy current tool if exists
            if (currentToolInstance != null)
            {
                Destroy(currentToolInstance);
            }

            if (toolAnchor == null)
            {
                Debug.LogError("[PlayerToolVisualController] No ToolHolder/ToolAnchor assigned!");
                return;
            }

            // Get the appropriate prefab
            GameObject prefab = GetPrefabForTier(tier);

            if (prefab == null)
            {
                // Create a placeholder if no prefab assigned
                currentToolInstance = CreatePlaceholderPickaxe(tier);
            }
            else
            {
                currentToolInstance = Instantiate(prefab, toolAnchor);
            }

            if (currentToolInstance != null)
            {
                currentToolInstance.transform.localPosition = Vector3.zero;
                currentToolInstance.transform.localRotation = Quaternion.identity;

                // Store initial transform for bob/sway
                initialLocalPosition = currentToolInstance.transform.localPosition;
                initialLocalRotation = currentToolInstance.transform.localRotation;

                // Get animator
                currentAnimator = currentToolInstance.GetComponent<Animator>();
                if (currentAnimator == null)
                {
                    currentAnimator = currentToolInstance.GetComponentInChildren<Animator>();
                }

                // Add ToolDigProfileLink for DiggingSystemV2 integration
                AddToolDigProfileLink(currentToolInstance, tier);

                currentTier = tier;
                Debug.Log($"[PlayerToolVisualController] Spawned Tier {tier} pickaxe with DigToolProfile");
            }
        }

        /// <summary>
        /// Adds ToolDigProfileLink component with a runtime-created DigToolProfile.
        /// This allows DiggingSystemV2 to detect and use the tool.
        /// </summary>
        private void AddToolDigProfileLink(GameObject toolObj, int tier)
        {
            // Add or get ToolDigProfileLink component
            var profileLink = toolObj.GetComponent<ToolDigProfileLink>();
            if (profileLink == null)
            {
                profileLink = toolObj.AddComponent<ToolDigProfileLink>();
            }

            // Create a runtime DigToolProfile
            var profile = CreateDigToolProfile(tier);
            profileLink.profile = profile;

            Debug.Log($"[PlayerToolVisualController] Added ToolDigProfileLink with {profile.displayName}");
        }

        /// <summary>
        /// Creates a DigToolProfile ScriptableObject at runtime based on tier.
        /// Note: maxDigDepth is set to 0 (unlimited) because the DiggingSystemV2
        /// uses a progressive difficulty system instead of hard depth limits.
        /// </summary>
        private DigToolProfile CreateDigToolProfile(int tier)
        {
            var profile = ScriptableObject.CreateInstance<DigToolProfile>();

            switch (tier)
            {
                case 1:
                    profile.toolId = "pickaxe_tier1";
                    profile.displayName = "Wooden Pickaxe";
                    profile.digRadius = 0.5f;
                    profile.digPower = 1.0f;  // Base power - struggles at depth
                    profile.digDuration = 0.5f;
                    profile.energyCostPerDig = 5f;
                    profile.maxDigDepth = 0f; // Unlimited - uses comfort depth system
                    profile.resourceEfficiency = 1f;
                    break;
                case 2:
                    profile.toolId = "pickaxe_tier2";
                    profile.displayName = "Iron Pickaxe";
                    profile.digRadius = 0.6f;
                    profile.digPower = 2.0f;  // 2x power - good at medium depths
                    profile.digDuration = 0.4f;
                    profile.energyCostPerDig = 4f;
                    profile.maxDigDepth = 0f; // Unlimited - uses comfort depth system
                    profile.resourceEfficiency = 1.3f;
                    break;
                case 3:
                    profile.toolId = "pickaxe_tier3";
                    profile.displayName = "Diamond Pickaxe";
                    profile.digRadius = 0.7f;
                    profile.digPower = 3.5f;  // 3.5x power - excellent at all depths
                    profile.digDuration = 0.3f;
                    profile.energyCostPerDig = 3f;
                    profile.maxDigDepth = 0f; // Unlimited - uses comfort depth system
                    profile.resourceEfficiency = 1.6f;
                    break;
                default:
                    profile.toolId = "pickaxe_default";
                    profile.displayName = "Pickaxe";
                    profile.digRadius = 0.5f;
                    profile.digPower = 1.0f;
                    profile.digDuration = 0.5f;
                    profile.energyCostPerDig = 5f;
                    profile.maxDigDepth = 0f; // Unlimited - uses comfort depth system
                    profile.resourceEfficiency = 1f;
                    break;
            }

            profile.inputMode = DigInputMode.Click;

            return profile;
        }

        private GameObject GetPrefabForTier(int tier)
        {
            return tier switch
            {
                1 => pickaxeTier1Prefab,
                2 => pickaxeTier2Prefab,
                3 => pickaxeTier3Prefab,
                _ => pickaxeTier1Prefab
            };
        }

        /// <summary>
        /// Creates a procedural placeholder pickaxe mesh.
        /// </summary>
        private GameObject CreatePlaceholderPickaxe(int tier)
        {
            GameObject pickaxe = new GameObject($"Pickaxe_Tier{tier}");
            pickaxe.transform.SetParent(toolAnchor);

            // Create handle (cylinder-like using scaled cube)
            GameObject handle = GameObject.CreatePrimitive(PrimitiveType.Cube);
            handle.name = "Handle";
            handle.transform.SetParent(pickaxe.transform);
            handle.transform.localPosition = new Vector3(0, 0, 0.15f);
            handle.transform.localRotation = Quaternion.Euler(90, 0, 0);
            handle.transform.localScale = new Vector3(0.03f, 0.3f, 0.03f);

            // Remove collider from handle
            var handleCollider = handle.GetComponent<Collider>();
            if (handleCollider != null) Destroy(handleCollider);

            // Create head (pickaxe head)
            GameObject head = GameObject.CreatePrimitive(PrimitiveType.Cube);
            head.name = "Head";
            head.transform.SetParent(pickaxe.transform);
            head.transform.localPosition = new Vector3(0, 0, 0.35f);
            head.transform.localRotation = Quaternion.Euler(0, 0, 45);
            head.transform.localScale = new Vector3(0.15f, 0.04f, 0.04f);

            // Remove collider from head
            var headCollider = head.GetComponent<Collider>();
            if (headCollider != null) Destroy(headCollider);

            // Create pick point
            GameObject point = GameObject.CreatePrimitive(PrimitiveType.Cube);
            point.name = "Point";
            point.transform.SetParent(pickaxe.transform);
            point.transform.localPosition = new Vector3(0.1f, 0, 0.35f);
            point.transform.localRotation = Quaternion.Euler(0, 0, 45);
            point.transform.localScale = new Vector3(0.08f, 0.03f, 0.03f);

            // Remove collider from point
            var pointCollider = point.GetComponent<Collider>();
            if (pointCollider != null) Destroy(pointCollider);

            // Apply materials based on tier
            ApplyTierMaterials(pickaxe, tier);

            // Disable shadow casting for all renderers
            foreach (var renderer in pickaxe.GetComponentsInChildren<Renderer>())
            {
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // Add animator component
            var animator = pickaxe.AddComponent<Animator>();

            // Try to load the animator controller from Resources
            var controller = Resources.Load<RuntimeAnimatorController>("PickaxeAnimator");
            if (controller != null)
            {
                animator.runtimeAnimatorController = controller;
            }

            return pickaxe;
        }

        private void ApplyTierMaterials(GameObject pickaxe, int tier)
        {
            // Get URP Lit shader
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null)
            {
                urpLit = Shader.Find("Standard");
            }

            // Define colors based on tier
            Color handleColor = new Color(0.4f, 0.25f, 0.1f); // Brown wood
            Color metalColor = tier switch
            {
                1 => new Color(0.5f, 0.5f, 0.5f),    // Gray (iron)
                2 => new Color(0.8f, 0.6f, 0.2f),    // Gold/bronze
                3 => new Color(0.3f, 0.8f, 0.9f),    // Cyan (diamond/crystal)
                _ => new Color(0.5f, 0.5f, 0.5f)
            };

            // Create materials
            Material handleMat = new Material(urpLit);
            handleMat.SetColor("_BaseColor", handleColor);
            handleMat.name = "PickaxeHandle_Mat";

            Material metalMat = new Material(urpLit);
            metalMat.SetColor("_BaseColor", metalColor);
            metalMat.SetFloat("_Metallic", 0.8f);
            metalMat.SetFloat("_Smoothness", 0.6f);
            metalMat.name = $"PickaxeMetal_Tier{tier}_Mat";

            // Apply materials
            foreach (Transform child in pickaxe.transform)
            {
                var renderer = child.GetComponent<Renderer>();
                if (renderer != null)
                {
                    if (child.name == "Handle")
                    {
                        renderer.material = handleMat;
                    }
                    else
                    {
                        renderer.material = metalMat;
                    }
                }
            }
        }

        /// <summary>
        /// Triggers the dig animation when player presses dig button.
        /// </summary>
        private void TriggerDigAnimation()
        {
            // Check if we have a valid Animator with a controller assigned
            if (currentAnimator != null && currentAnimator.runtimeAnimatorController != null)
            {
                currentAnimator.SetTrigger(DigTrigger);
                isDigAnimationPlaying = true;

                // Reset after animation duration
                if (digAnimationCoroutine != null)
                {
                    StopCoroutine(digAnimationCoroutine);
                }
                digAnimationCoroutine = StartCoroutine(ResetDigAnimationState(0.5f));
            }
            else
            {
                // Fallback: simple animation via code
                if (digAnimationCoroutine != null)
                {
                    StopCoroutine(digAnimationCoroutine);
                }
                digAnimationCoroutine = StartCoroutine(PlayDigAnimationFallback());
            }
        }

        private System.Collections.IEnumerator ResetDigAnimationState(float delay)
        {
            yield return new WaitForSeconds(delay);
            isDigAnimationPlaying = false;
        }

        /// <summary>
        /// Called when digging completes (handles DigResult).
        /// </summary>
        private void HandleDigCompleted(DigResult result)
        {
            // Can add effects based on result (success/fail, resources gained, etc.)
            if (result.success)
            {
                // Could add impact effect or sound here
            }
        }

        /// <summary>
        /// Fallback dig animation when no Animator is available.
        /// </summary>
        private System.Collections.IEnumerator PlayDigAnimationFallback()
        {
            if (currentToolInstance == null) yield break;

            isDigAnimationPlaying = true;

            Vector3 startPos = initialLocalPosition;
            Quaternion startRot = initialLocalRotation;

            // Swing back
            float duration = 0.15f;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / duration;

                // Rotate back (wind up)
                currentToolInstance.transform.localRotation = startRot * Quaternion.Euler(-30f * t, 0, 0);
                currentToolInstance.transform.localPosition = startPos + new Vector3(0, 0.05f * t, -0.1f * t);

                yield return null;
            }

            // Swing forward (strike)
            elapsed = 0f;
            duration = 0.1f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / duration;

                // Rotate forward quickly
                currentToolInstance.transform.localRotation = startRot * Quaternion.Euler(-30f + 60f * t, 0, 0);
                currentToolInstance.transform.localPosition = startPos + new Vector3(0, 0.05f - 0.1f * t, -0.1f + 0.2f * t);

                yield return null;
            }

            // Return to idle
            elapsed = 0f;
            duration = 0.2f;
            Vector3 endPos = currentToolInstance.transform.localPosition;
            Quaternion endRot = currentToolInstance.transform.localRotation;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / duration;
                t = 1f - Mathf.Pow(1f - t, 2f); // Ease out

                currentToolInstance.transform.localPosition = Vector3.Lerp(endPos, startPos, t);
                currentToolInstance.transform.localRotation = Quaternion.Slerp(endRot, startRot, t);

                yield return null;
            }

            // Ensure we're back at idle position
            currentToolInstance.transform.localPosition = startPos;
            currentToolInstance.transform.localRotation = startRot;

            isDigAnimationPlaying = false;
        }

        /// <summary>
        /// Upgrades the tool to a new tier.
        /// </summary>
        public void UpgradeTool(int newTier)
        {
            if (newTier != currentTier && newTier >= 1 && newTier <= 3)
            {
                SpawnTool(newTier);
            }
        }

        /// <summary>
        /// Gets the current tool tier.
        /// </summary>
        public int GetCurrentTier() => currentTier;

        /// <summary>
        /// Gets the current tool's DigToolProfile for DiggingSystemV2 integration.
        /// Returns null if no tool is equipped.
        /// </summary>
        public DigToolProfile GetCurrentToolProfile()
        {
            if (currentToolInstance == null)
            {
                Debug.LogWarning("[PlayerToolVisualController] GetCurrentToolProfile: currentToolInstance is null");
                return null;
            }

            var profileLink = currentToolInstance.GetComponent<ToolDigProfileLink>();
            if (profileLink == null)
            {
                Debug.LogWarning($"[PlayerToolVisualController] GetCurrentToolProfile: No ToolDigProfileLink on {currentToolInstance.name}");
                return null;
            }

            if (!profileLink.HasValidProfile)
            {
                Debug.LogWarning($"[PlayerToolVisualController] GetCurrentToolProfile: ToolDigProfileLink has no valid profile on {currentToolInstance.name}");
                return null;
            }

            return profileLink.profile;
        }

        /// <summary>
        /// Public method to trigger the dig animation from external scripts (e.g., DiggingSystemV2).
        /// </summary>
        public void PlayDigAnimation()
        {
            if (!isDigAnimationPlaying)
            {
                TriggerDigAnimation();
            }
        }
    }
}

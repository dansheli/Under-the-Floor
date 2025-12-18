using UnityEngine;
using UnderTheFloor.Environment;
using UnderTheFloor.UI;
using UnderTheFloor.Robots;

namespace UnderTheFloor.DiggingV2
{
    /// <summary>
    /// Automatically sets up the DiggingV2 system at runtime.
    /// Attach to a GameObject in the scene or it will auto-create.
    /// </summary>
    public class DiggingV2RuntimeSetup : MonoBehaviour
    {
        [Header("Auto Setup")]
        [Tooltip("Automatically set up all DiggingV2 components on Start.")]
        public bool autoSetupOnStart = true;

        [Header("Terrain Settings")]
        public float basementFloorY = -3.0f;
        public float horizontalExtent = 12f;
        public int gridSizeX = 48;
        public int gridSizeY = 96;
        public int gridSizeZ = 48;
        public float voxelSize = 0.25f;

        [Header("Tool Settings")]
        public float defaultDigRadius = 0.5f;
        public float defaultDigPower = 0.6f;
        public float defaultDigDuration = 0.5f;

        [Header("Debug")]
        [Tooltip("Enable detailed setup logs in console. Disable for cleaner output in normal gameplay.")]
        public bool enableDebugLogs = false;

        [Header("Bake Detection")]
        [Tooltip("Skip floor opening setup if baked floor ring exists.")]
        public bool skipFloorOpeningIfBaked = true;

        private static bool hasInitialized = false;

        /// <summary>
        /// Reset static flags when entering play mode.
        /// This runs before any scene loads, ensuring clean state on each Play.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticFlags()
        {
            hasInitialized = false;
            // Note: Cannot check enableDebugLogs here (static context), but this is rarely needed
        }

        private void Awake()
        {
            // Ensure only one setup runs
            if (hasInitialized)
            {
                Destroy(gameObject);
                return;
            }
        }

        private void Start()
        {
            if (enableDebugLogs)
                Debug.Log("[DiggingV2RuntimeSetup] Start – initializing digging system V2 in BasementScene");

            if (autoSetupOnStart && !hasInitialized)
            {
                SetupDiggingSystem();
                hasInitialized = true;
            }

            if (enableDebugLogs)
                Debug.Log("[DiggingV2RuntimeSetup] Initialization complete.");
        }

        [ContextMenu("Setup Digging System")]
        public void SetupDiggingSystem()
        {
            if (enableDebugLogs)
                Debug.Log("=== DiggingV2 Runtime Setup Starting ===");

            // 1. Setup Underground Terrain
            SetupUndergroundTerrain();

            // 2. Setup Player Digging
            SetupPlayerDigging();

            // 3. Setup Inventory Bridge
            SetupInventoryBridge();

            // 4. Setup Feedback Controller
            SetupFeedbackController();

            // 5. Setup floor opening (creates hole in basement floor)
            SetupFloorOpening();

            // 6. Setup Depth HUD (new Y-based display)
            SetupDepthHUD();

            // 7. Setup World Drop Spawner (visual loot feedback)
            SetupWorldDropSpawner();

            // 8. Setup Shaft Rope (allows player to climb back up)
            SetupShaftRope();

            // 9. Setup Mining Robots (dormant in first room)
            SetupRobots();

            // 10. Setup Debug Panel (F3 to toggle)
            SetupDebugPanel();

            if (enableDebugLogs)
                Debug.Log("=== DiggingV2 Runtime Setup Complete! ===");
        }

        private void SetupWorldDropSpawner()
        {
            if (enableDebugLogs)
                Debug.Log("[Setup] SetupWorldDropSpawner starting...");

            // Check if DigWorldDropSpawner already exists
            var dropSpawner = FindObjectOfType<DigWorldDropSpawner>();
            if (dropSpawner != null)
            {
                if (enableDebugLogs)
                    Debug.Log($"[Setup] DigWorldDropSpawner already exists in scene on '{dropSpawner.gameObject.name}'");

                // Ensure it has the ResourceDropConfig assigned
                AssignResourceDropConfig(dropSpawner);
                return;
            }

            // Create DigWorldDropSpawner
            GameObject spawnerObj = new GameObject("WorldDropSpawner");
            var spawner = spawnerObj.AddComponent<DigWorldDropSpawner>();

            // Assign the ResourceDropConfig
            AssignResourceDropConfig(spawner);

            if (enableDebugLogs)
                Debug.Log("[Setup] Created NEW DigWorldDropSpawner for visual loot drops");

            // Verify DiggingSystemV2.Instance exists for spawner to subscribe to
            if (DiggingSystemV2.Instance != null)
            {
                if (enableDebugLogs)
                    Debug.Log($"[Setup] DiggingSystemV2.Instance is available: {DiggingSystemV2.Instance.gameObject.name}");
            }
            else
            {
                Debug.LogWarning("[Setup] WARNING: DiggingSystemV2.Instance is NULL when creating WorldDropSpawner!");
            }
        }

        private void AssignResourceDropConfig(DigWorldDropSpawner spawner)
        {
            // Try to load ResourceDropConfig from known asset path
            ResourceDropConfig config = Resources.Load<ResourceDropConfig>("ResourceDropConfig");

            if (config == null)
            {
                // Try loading via reflection to access SerializedField
                #if UNITY_EDITOR
                config = UnityEditor.AssetDatabase.LoadAssetAtPath<ResourceDropConfig>("Assets/ScriptableObjects/ResourceDropConfig.asset");
                #endif
            }

            if (config != null)
            {
                // Use reflection to set the private serialized field
                var field = typeof(DigWorldDropSpawner).GetField("dropConfig",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (field != null)
                {
                    field.SetValue(spawner, config);
                    if (enableDebugLogs)
                        Debug.Log($"[Setup] Assigned ResourceDropConfig to DigWorldDropSpawner ({config.entries?.Count ?? 0} entries)");
                }

                // Also disable the fallback sphere creation
                var fallbackField = typeof(DigWorldDropSpawner).GetField("createDefaultPrefabIfMissing",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (fallbackField != null)
                {
                    fallbackField.SetValue(spawner, false);
                }
            }
            else
            {
                Debug.LogWarning("[Setup] ResourceDropConfig not found! World drops will use fallback spheres. " +
                    "Create config at Assets/ScriptableObjects/ResourceDropConfig.asset or Assets/Resources/ResourceDropConfig.asset");
            }
        }

        private void SetupShaftRope()
        {
            if (enableDebugLogs)
                Debug.Log("[Setup] SetupShaftRope starting...");

            // Check if ShaftRopeSystem already exists
            var existingRope = FindObjectOfType<ShaftRopeSystem>();
            if (existingRope != null)
            {
                if (enableDebugLogs)
                    Debug.Log($"[Setup] ShaftRopeSystem already exists on '{existingRope.gameObject.name}'");
                return;
            }

            // Ensure UndergroundTerrainManager exists first
            if (UndergroundTerrainManager.Instance == null)
            {
                Debug.LogWarning("[Setup] Cannot setup rope: UndergroundTerrainManager not found.");
                return;
            }

            // Create ShaftRopeSystem object
            GameObject ropeObj = new GameObject("ShaftRopeSystem");
            ropeObj.AddComponent<ShaftRopeSystem>();

            if (enableDebugLogs)
                Debug.Log("[Setup] Created ShaftRopeSystem - rope ready for climbing!");
        }

        private void SetupRobots()
        {
            if (enableDebugLogs)
                Debug.Log("[Setup] SetupRobots starting...");

            // Check if RobotSetup already exists
            var existingSetup = FindObjectOfType<RobotSetup>();
            if (existingSetup != null)
            {
                if (enableDebugLogs)
                    Debug.Log($"[Setup] RobotSetup already exists on '{existingSetup.gameObject.name}'");
                return;
            }

            // Check if robot already exists
            var existingRobot = FindObjectOfType<DiggerRobot>();
            if (existingRobot != null)
            {
                if (enableDebugLogs)
                    Debug.Log($"[Setup] Digger robot already exists: {existingRobot.name}");
                return;
            }

            // Create RobotSetup object
            GameObject robotSetupObj = new GameObject("RobotSetup");
            var robotSetup = robotSetupObj.AddComponent<RobotSetup>();

            // Configure based on our debug settings
            var debugField = typeof(RobotSetup).GetField("enableDebugLogs",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (debugField != null)
            {
                debugField.SetValue(robotSetup, enableDebugLogs);
            }

            if (enableDebugLogs)
                Debug.Log("[Setup] Created RobotSetup - dormant beetle will spawn in first room!");
        }

        private void SetupDebugPanel()
        {
            if (enableDebugLogs)
                Debug.Log("[Setup] SetupDebugPanel starting...");

            // Check if already exists
            var existingPanel = FindObjectOfType<DiggingDebugPanel>();
            if (existingPanel != null)
            {
                if (enableDebugLogs)
                    Debug.Log($"[Setup] DiggingDebugPanel already exists on '{existingPanel.gameObject.name}'");
                return;
            }

            // Create debug panel
            GameObject debugPanelObj = new GameObject("DiggingDebugPanel");
            var debugPanel = debugPanelObj.AddComponent<DiggingDebugPanel>();
            debugPanel.enableDebugPanel = true;
            debugPanel.startVisible = false;

            if (enableDebugLogs)
                Debug.Log("[Setup] Created DiggingDebugPanel - Press F3 to toggle!");
        }

        private void SetupDepthHUD()
        {
            // Check if DepthHUDSetup already exists
            var depthHUD = FindObjectOfType<UI.DepthHUDSetup>();
            if (depthHUD != null)
            {
                if (enableDebugLogs)
                    Debug.Log("[Setup] DepthHUDSetup already exists in scene");
                return;
            }

            // Create DepthHUDSetup
            GameObject hudSetupObj = new GameObject("DepthHUDSetup");
            var hudSetup = hudSetupObj.AddComponent<UI.DepthHUDSetup>();

            if (enableDebugLogs)
                Debug.Log("[Setup] Created DepthHUDSetup for Y-based depth display");
        }

        private void SetupFloorOpening()
        {
            // Check if baked floor ring exists
            if (skipFloorOpeningIfBaked && IsBakedFloorRingPresent())
            {
                if (enableDebugLogs)
                    Debug.Log("[Setup] Baked floor ring detected. Skipping floor opening setup.");
                return;
            }

            // Find or add BasementDigOpeningSetup
            var floorOpening = FindObjectOfType<BasementDigOpeningSetup>();
            if (floorOpening == null)
            {
                // Add to this object or GameManager
                GameObject host = GameObject.Find("GameManager");
                if (host == null)
                    host = gameObject;

                floorOpening = host.AddComponent<BasementDigOpeningSetup>();
                floorOpening.holeSize = 6f;
                floorOpening.showDebugLogs = enableDebugLogs;

                if (enableDebugLogs)
                    Debug.Log("[Setup] Added BasementDigOpeningSetup component");
            }

            // The floor opening will run its own setup via Start() coroutine
            if (enableDebugLogs)
                Debug.Log("[Setup] Floor opening will be created by BasementDigOpeningSetup");
        }

        /// <summary>
        /// Checks if baked floor ring already exists in the scene.
        /// </summary>
        private bool IsBakedFloorRingPresent()
        {
            GameObject floorRing = GameObject.Find("BasementFloor_Ring");
            if (floorRing != null && floorRing.transform.childCount > 0)
            {
                return true;
            }

            // Check for individual segments
            string[] segmentNames = { "Floor_North", "Floor_South", "Floor_East", "Floor_West" };
            int foundCount = 0;
            foreach (string name in segmentNames)
            {
                if (GameObject.Find(name) != null)
                    foundCount++;
            }

            return foundCount >= 3;
        }

        private void SetupUndergroundTerrain()
        {
            // Check if already exists via Instance
            if (UndergroundTerrainManager.Instance != null)
            {
                if (enableDebugLogs)
                    Debug.Log("[Setup] UndergroundTerrainManager already exists (Instance)");
                // Still ensure resource table is configured!
                EnsureResourceTableConfigured(UndergroundTerrainManager.Instance);
                return;
            }

            // Also check by finding existing GameObject (Instance might not be set yet)
            GameObject existingTerrain = GameObject.Find("UndergroundTerrain");
            if (existingTerrain != null)
            {
                // Ensure it has the manager component
                UndergroundTerrainManager existingManager = existingTerrain.GetComponent<UndergroundTerrainManager>();
                if (existingManager != null)
                {
                    if (enableDebugLogs)
                        Debug.Log("[Setup] UndergroundTerrainManager already exists (found by name)");
                    // Still ensure resource table is configured!
                    EnsureResourceTableConfigured(existingManager);
                    return;
                }
                else
                {
                    // Add component to existing terrain - DON'T move it!
                    if (enableDebugLogs)
                        Debug.Log("[Setup] Found UndergroundTerrain object, adding manager component (preserving position)");
                    UndergroundTerrainManager manager = existingTerrain.AddComponent<UndergroundTerrainManager>();
                    ConfigureTerrainManager(manager);
                    return;
                }
            }

            // Find Basement
            GameObject basement = GameObject.Find("Basement");
            Transform parent = basement != null ? basement.transform : null;

            // Create terrain object
            GameObject terrainObj = new GameObject("UndergroundTerrain");
            if (parent != null)
                terrainObj.transform.SetParent(parent);
            terrainObj.transform.localPosition = Vector3.zero;

            // Add and configure manager
            UndergroundTerrainManager manager2 = terrainObj.AddComponent<UndergroundTerrainManager>();
            ConfigureTerrainManager(manager2);
        }

        private void ConfigureTerrainManager(UndergroundTerrainManager manager)
        {
            manager.basementFloorY = basementFloorY;
            manager.horizontalExtent = horizontalExtent;
            manager.gridSizeX = gridSizeX;
            manager.gridSizeY = gridSizeY;
            manager.gridSizeZ = gridSizeZ;
            manager.voxelSize = voxelSize;
            manager.enableDebugLogs = enableDebugLogs;

            // Create and assign resource table
            manager.resourceTable = CreateResourceTable();

            // Create terrain material
            manager.terrainMaterial = CreateTerrainMaterial();

            if (enableDebugLogs)
                Debug.Log("[Setup] Created UndergroundTerrainManager");
        }

        /// <summary>
        /// Ensure an existing terrain manager has its resource table configured.
        /// This is called when the terrain already exists in the scene but may not have
        /// the resource table assigned (e.g., terrain placed in Edit mode).
        /// </summary>
        private void EnsureResourceTableConfigured(UndergroundTerrainManager manager)
        {
            if (manager == null) return;

            // Check if resource table is missing
            if (manager.resourceTable == null)
            {
                manager.resourceTable = CreateResourceTable();
                if (enableDebugLogs)
                    Debug.Log("[Setup] Assigned runtime ResourceTable to existing terrain manager");
            }

            // Reinitialize the loot selector since we may have just added the table
            // Use reflection to call the private InitializeLootSelector method
            var method = typeof(UndergroundTerrainManager).GetMethod("InitializeLootSelector",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (method != null)
            {
                method.Invoke(manager, null);
                if (enableDebugLogs)
                    Debug.Log("[Setup] Reinitialized loot selector for existing terrain manager");
            }
        }

        private UndergroundResourceTable CreateResourceTable()
        {
            UndergroundResourceTable table = ScriptableObject.CreateInstance<UndergroundResourceTable>();
            table.name = "RuntimeResourceTable";
            table.InitializeDefaultLayers();
            table.debugLogging = enableDebugLogs;
            return table;
        }

        private Material CreateTerrainMaterial()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                shader = Shader.Find("Standard");

            Material mat = new Material(shader);
            mat.name = "UndergroundTerrainMaterial";
            mat.color = new Color(0.45f, 0.35f, 0.28f); // Brown/dirt

            if (mat.HasProperty("_Smoothness"))
                mat.SetFloat("_Smoothness", 0.1f);

            return mat;
        }

        private void SetupPlayerDigging()
        {
            // Find Player
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player == null)
            {
                Debug.LogWarning("[Setup] Player not found!");
                return;
            }

            // Add DiggingSystemV2
            DiggingSystemV2 digSystem = player.GetComponent<DiggingSystemV2>();
            if (digSystem == null)
            {
                digSystem = player.AddComponent<DiggingSystemV2>();
                if (enableDebugLogs)
                    Debug.Log("[Setup] Added DiggingSystemV2 to Player");
            }

            // Configure
            digSystem.playerCamera = Camera.main;
            digSystem.terrainManager = UndergroundTerrainManager.Instance;
            digSystem.maxDigRange = 5f;
            digSystem.digCooldown = 0.3f;
            digSystem.diggableMask = 1 << 7; // Diggable layer
            digSystem.enableDebugLogs = enableDebugLogs;

            // Find HeldToolController
            var heldTool = player.GetComponentInChildren<Tools.HeldToolController>();
            if (heldTool != null)
            {
                digSystem.heldToolController = heldTool;

                // Add ToolDigProfileLink to any tool children
                SetupToolProfiles(heldTool.transform);
            }
        }

        private void SetupToolProfiles(Transform toolHolder)
        {
            // Create default tool profile
            DigToolProfile defaultProfile = CreateDefaultToolProfile();

            // Add to child objects that are actually tools (have ToolVisual or tool-related names)
            foreach (Transform child in toolHolder)
            {
                // Skip non-tool objects - only process objects that are actual tools
                bool isToolObject = child.GetComponent<Tools.ToolVisual>() != null ||
                                    child.name.Contains("Shovel") ||
                                    child.name.Contains("Template") ||
                                    child.name.Contains("Pickaxe") ||
                                    child.name.Contains("Tool");

                if (!isToolObject)
                {
                    // Remove any mistakenly-added ToolDigProfileLink from non-tool objects
                    ToolDigProfileLink existingLink = child.GetComponent<ToolDigProfileLink>();
                    if (existingLink != null)
                    {
                        if (enableDebugLogs)
                            Debug.Log($"[Setup] Removing misplaced ToolDigProfileLink from non-tool object: {child.name}");
                        Destroy(existingLink);
                    }
                    continue;
                }

                ToolDigProfileLink link = child.GetComponent<ToolDigProfileLink>();
                if (link == null)
                {
                    link = child.gameObject.AddComponent<ToolDigProfileLink>();
                }

                if (link.profile == null)
                {
                    link.profile = defaultProfile;
                    if (enableDebugLogs)
                        Debug.Log($"[Setup] Assigned default tool profile to {child.name}");
                }
            }

            // If no children, add profile link directly to holder (only if it's a ToolHolder)
            if (toolHolder.childCount == 0 && toolHolder.name == "ToolHolder")
            {
                ToolDigProfileLink link = toolHolder.GetComponent<ToolDigProfileLink>();
                if (link == null)
                {
                    link = toolHolder.gameObject.AddComponent<ToolDigProfileLink>();
                }
                if (link.profile == null)
                {
                    link.profile = defaultProfile;
                }
            }
        }

        private DigToolProfile CreateDefaultToolProfile()
        {
            DigToolProfile profile = ScriptableObject.CreateInstance<DigToolProfile>();
            profile.name = "DefaultDigTool";
            profile.toolId = "default_tool";
            profile.displayName = "Digging Tool";
            profile.digRadius = defaultDigRadius;
            profile.digPower = defaultDigPower;
            profile.digDuration = defaultDigDuration;
            profile.inputMode = DigInputMode.Click;
            profile.energyCostPerDig = 5f;
            profile.resourceEfficiency = 1f;
            profile.maxDigDepth = 0f; // Unlimited
            return profile;
        }

        private void SetupInventoryBridge()
        {
            if (DigInventoryBridge.Instance != null)
            {
                if (enableDebugLogs)
                    Debug.Log("[Setup] DigInventoryBridge already exists");
                return;
            }

            // Find a suitable host object
            GameObject host = GameObject.Find("GameManager");
            if (host == null)
                host = GameObject.Find("DiggingManager");
            if (host == null)
            {
                host = new GameObject("DiggingManager");
                if (enableDebugLogs)
                    Debug.Log("[Setup] Created DiggingManager object");
            }

            // Check if host already has DigInventoryBridge (may not have run Awake yet)
            DigInventoryBridge bridge = host.GetComponent<DigInventoryBridge>();
            if (bridge != null)
            {
                if (enableDebugLogs)
                    Debug.Log($"[Setup] DigInventoryBridge already exists on {host.name}");
                return;
            }

            // Add bridge
            bridge = host.AddComponent<DigInventoryBridge>();
            bridge.EnableDebugLogs = enableDebugLogs;

            // Link to dig system
            DiggingSystemV2 digSystem = FindObjectOfType<DiggingSystemV2>();
            if (digSystem != null)
            {
                digSystem.inventoryBridge = bridge;
            }

            if (enableDebugLogs)
                Debug.Log("[Setup] Added DigInventoryBridge");
        }

        private void SetupFeedbackController()
        {
            if (DigFeedbackController.Instance != null)
            {
                if (enableDebugLogs)
                    Debug.Log("[Setup] DigFeedbackController already exists");
                return;
            }

            // Find a suitable host
            GameObject host = GameObject.Find("DiggingManager");
            if (host == null)
                host = GameObject.Find("GameManager");
            if (host == null)
                host = gameObject;

            // Add feedback controller
            DigFeedbackController feedback = host.AddComponent<DigFeedbackController>();
            feedback.enableCameraShake = true;
            feedback.shakeIntensity = 0.05f;
            feedback.shakeDuration = 0.1f;

            if (enableDebugLogs)
                Debug.Log("[Setup] Added DigFeedbackController");
        }

        /// <summary>
        /// Static method to ensure setup runs - call from any script.
        /// </summary>
        public static void EnsureSetup()
        {
            if (hasInitialized)
                return;

            // Look for existing setup component
            DiggingV2RuntimeSetup setup = FindObjectOfType<DiggingV2RuntimeSetup>();
            if (setup != null)
            {
                setup.SetupDiggingSystem();
            }
            else
            {
                // Create temporary setup object
                GameObject setupObj = new GameObject("DiggingV2RuntimeSetup_Temp");
                setup = setupObj.AddComponent<DiggingV2RuntimeSetup>();
                setup.SetupDiggingSystem();
                Destroy(setupObj, 1f); // Clean up after setup
            }

            hasInitialized = true;
        }

        /// <summary>
        /// Auto-bootstrap: ensures DiggingV2 initializes when any scene loads.
        /// This runs automatically before Start() methods.
        /// Note: Uses local debug flag since this is static context.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            // Only run in BasementScene or if Basement object exists
            GameObject basement = GameObject.Find("Basement");
            if (basement == null)
            {
                // Silent skip - no basement means this isn't the right scene
                return;
            }

            // Check if setup already exists
            DiggingV2RuntimeSetup existingSetup = FindObjectOfType<DiggingV2RuntimeSetup>();
            if (existingSetup != null)
            {
                // Setup already exists, nothing to do
                return;
            }

            // Create and attach to GameManager or Basement
            GameObject host = GameObject.Find("GameManager");
            if (host == null)
                host = basement;

            DiggingV2RuntimeSetup setup = host.AddComponent<DiggingV2RuntimeSetup>();
            setup.autoSetupOnStart = true;
            setup.enableDebugLogs = false; // Default to false for clean output
        }
    }
}

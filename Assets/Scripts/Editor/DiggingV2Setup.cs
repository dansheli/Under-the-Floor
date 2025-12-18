using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnderTheFloor.DiggingV2;

namespace UnderTheFloor.Editor
{
    /// <summary>
    /// Editor utility to set up the DiggingV2 system in the scene.
    /// </summary>
    public class DiggingV2Setup : EditorWindow
    {
        [MenuItem("Tools/DiggingV2/Setup Scene (PHASE 7)")]
        public static void SetupScene()
        {
            Debug.Log("=== DiggingV2 Setup: Starting Phase 7 - Scene Wiring ===");

            // 1. Create UndergroundTerrain under Basement
            SetupUndergroundTerrain();

            // 2. Add DiggingSystemV2 to Player
            SetupPlayerDigging();

            // 3. Add DigInventoryBridge to GameManager
            SetupInventoryBridge();

            // 4. Add DigFeedbackController
            SetupFeedbackController();

            // 5. Create ScriptableObject assets
            CreateAssets();

            // Save scene
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();

            Debug.Log("=== DiggingV2 Setup Complete! ===");
            Debug.Log("MANUAL STEPS REQUIRED:");
            Debug.Log("  1. Assign UndergroundResourceTable to UndergroundTerrainManager");
            Debug.Log("  2. Assign DigToolProfile to ToolDigProfileLink on Player's tool");
            Debug.Log("  3. Configure DigInventoryBridge resource mappings");
            Debug.Log("  4. Test in Play Mode!");
        }

        private static void SetupUndergroundTerrain()
        {
            // Find Basement
            GameObject basement = GameObject.Find("Basement");
            if (basement == null)
            {
                Debug.LogError("[Setup] Basement not found!");
                return;
            }

            // Check if already exists
            Transform existingTerrain = basement.transform.Find("UndergroundTerrain");
            if (existingTerrain != null)
            {
                Debug.Log("[Setup] UndergroundTerrain already exists, skipping creation");
                return;
            }

            // Create UndergroundTerrain
            GameObject terrainObj = new GameObject("UndergroundTerrain");
            terrainObj.transform.SetParent(basement.transform);
            terrainObj.transform.localPosition = Vector3.zero;
            terrainObj.transform.localRotation = Quaternion.identity;

            // Add manager
            UndergroundTerrainManager manager = terrainObj.AddComponent<UndergroundTerrainManager>();
            manager.basementFloorY = -3.0f;
            manager.horizontalExtent = 12f;
            manager.gridSizeX = 48;
            manager.gridSizeY = 96; // Covers about 24m depth with 0.25 voxel size
            manager.gridSizeZ = 48;
            manager.voxelSize = 0.25f;
            manager.enableDebugLogs = true;

            Debug.Log("[Setup] Created UndergroundTerrain with manager");
        }

        private static void SetupPlayerDigging()
        {
            // Find Player
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player == null)
            {
                Debug.LogError("[Setup] Player not found!");
                return;
            }

            // Add DiggingSystemV2 if not present
            DiggingSystemV2 digSystem = player.GetComponent<DiggingSystemV2>();
            if (digSystem == null)
            {
                digSystem = player.AddComponent<DiggingSystemV2>();
                digSystem.maxDigRange = 5f;
                digSystem.digCooldown = 0.3f;
                digSystem.enableDebugLogs = true;

                // Set layer mask to Diggable (layer 7)
                digSystem.diggableMask = 1 << 7;

                Debug.Log("[Setup] Added DiggingSystemV2 to Player");
            }
            else
            {
                Debug.Log("[Setup] DiggingSystemV2 already on Player");
            }

            // Find camera
            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                digSystem.playerCamera = mainCam;
            }

            // Look for HeldToolController and add ToolDigProfileLink to any child tool
            var heldToolController = player.GetComponentInChildren<Tools.HeldToolController>();
            if (heldToolController != null)
            {
                digSystem.heldToolController = heldToolController;

                // Check children for tools
                foreach (Transform child in heldToolController.transform)
                {
                    if (child.GetComponent<ToolDigProfileLink>() == null)
                    {
                        ToolDigProfileLink link = child.gameObject.AddComponent<ToolDigProfileLink>();
                        Debug.Log($"[Setup] Added ToolDigProfileLink to {child.name}");
                    }
                }
            }
        }

        private static void SetupInventoryBridge()
        {
            // Find or create on GameManager
            GameObject gameManager = GameObject.Find("GameManager");
            if (gameManager == null)
            {
                // Create new DiggingManager object
                gameManager = new GameObject("DiggingManager");
                Debug.Log("[Setup] Created DiggingManager object");
            }

            // Add DigInventoryBridge
            DigInventoryBridge bridge = gameManager.GetComponent<DigInventoryBridge>();
            if (bridge == null)
            {
                bridge = gameManager.AddComponent<DigInventoryBridge>();
                bridge.EnableDebugLogs = true;
                Debug.Log("[Setup] Added DigInventoryBridge");
            }

            // Link to DiggingSystemV2
            DiggingSystemV2 digSystem = FindObjectOfType<DiggingSystemV2>();
            if (digSystem != null)
            {
                digSystem.inventoryBridge = bridge;
            }
        }

        private static void SetupFeedbackController()
        {
            // Add to GameManager or create new object
            GameObject gameManager = GameObject.Find("GameManager");
            if (gameManager == null)
            {
                gameManager = GameObject.Find("DiggingManager");
            }
            if (gameManager == null)
            {
                gameManager = new GameObject("DiggingManager");
            }

            // Add DigFeedbackController
            DigFeedbackController feedback = gameManager.GetComponent<DigFeedbackController>();
            if (feedback == null)
            {
                feedback = gameManager.AddComponent<DigFeedbackController>();
                feedback.enableCameraShake = true;
                feedback.shakeIntensity = 0.05f;
                feedback.shakeDuration = 0.1f;
                Debug.Log("[Setup] Added DigFeedbackController");
            }
        }

        private static void CreateAssets()
        {
            // Create folder if needed
            if (!AssetDatabase.IsValidFolder("Assets/Data"))
            {
                AssetDatabase.CreateFolder("Assets", "Data");
            }
            if (!AssetDatabase.IsValidFolder("Assets/Data/DiggingV2"))
            {
                AssetDatabase.CreateFolder("Assets/Data", "DiggingV2");
            }

            // Create UndergroundResourceTable
            string tablePath = "Assets/Data/DiggingV2/UndergroundResourceTable.asset";
            if (!AssetDatabase.LoadAssetAtPath<UndergroundResourceTable>(tablePath))
            {
                UndergroundResourceTable table = ScriptableObject.CreateInstance<UndergroundResourceTable>();
                table.InitializeDefaultLayers();
                AssetDatabase.CreateAsset(table, tablePath);
                Debug.Log("[Setup] Created UndergroundResourceTable asset");

                // Try to assign to manager
                UndergroundTerrainManager manager = FindObjectOfType<UndergroundTerrainManager>();
                if (manager != null)
                {
                    manager.resourceTable = table;
                }
            }

            // Create default DigToolProfile
            string toolPath = "Assets/Data/DiggingV2/WoodenShovel.asset";
            if (!AssetDatabase.LoadAssetAtPath<DigToolProfile>(toolPath))
            {
                DigToolProfile tool = ScriptableObject.CreateInstance<DigToolProfile>();
                tool.toolId = "wooden_shovel";
                tool.displayName = "Wooden Shovel";
                tool.digRadius = 0.5f;
                tool.digPower = 0.6f;
                tool.digDuration = 0.5f;
                tool.inputMode = DigInputMode.Click;
                tool.energyCostPerDig = 5f;
                tool.resourceEfficiency = 1f;
                tool.maxDigDepth = 50f; // Can dig up to 50m
                AssetDatabase.CreateAsset(tool, toolPath);
                Debug.Log("[Setup] Created WoodenShovel tool profile");

                // Try to assign to any ToolDigProfileLink
                ToolDigProfileLink[] links = FindObjectsOfType<ToolDigProfileLink>();
                foreach (var link in links)
                {
                    if (link.profile == null)
                    {
                        link.profile = tool;
                        EditorUtility.SetDirty(link);
                    }
                }
            }

            // Create BasicPickaxe profile
            string pickaxePath = "Assets/Data/DiggingV2/BasicPickaxe.asset";
            if (!AssetDatabase.LoadAssetAtPath<DigToolProfile>(pickaxePath))
            {
                DigToolProfile tool = ScriptableObject.CreateInstance<DigToolProfile>();
                tool.toolId = "basic_pickaxe";
                tool.displayName = "Basic Pickaxe";
                tool.digRadius = 0.6f;
                tool.digPower = 0.8f;
                tool.digDuration = 0.4f;
                tool.inputMode = DigInputMode.Click;
                tool.energyCostPerDig = 8f;
                tool.resourceEfficiency = 1.2f;
                tool.maxDigDepth = 100f;
                AssetDatabase.CreateAsset(tool, pickaxePath);
                Debug.Log("[Setup] Created BasicPickaxe tool profile");
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        [MenuItem("Tools/DiggingV2/Verify Setup")]
        public static void VerifySetup()
        {
            Debug.Log("=== DiggingV2 Setup Verification ===");
            bool allGood = true;

            // Check terrain manager
            var terrain = FindObjectOfType<UndergroundTerrainManager>();
            if (terrain == null)
            {
                Debug.LogError("[Verify] UndergroundTerrainManager not found!");
                allGood = false;
            }
            else
            {
                Debug.Log($"[Verify] UndergroundTerrainManager: OK ({terrain.gameObject.name})");
                if (terrain.resourceTable == null)
                {
                    Debug.LogWarning("[Verify] UndergroundTerrainManager.resourceTable is not assigned!");
                    allGood = false;
                }
            }

            // Check digging system
            var digSystem = FindObjectOfType<DiggingSystemV2>();
            if (digSystem == null)
            {
                Debug.LogError("[Verify] DiggingSystemV2 not found!");
                allGood = false;
            }
            else
            {
                Debug.Log($"[Verify] DiggingSystemV2: OK ({digSystem.gameObject.name})");
                if (digSystem.playerCamera == null)
                {
                    Debug.LogWarning("[Verify] DiggingSystemV2.playerCamera is not assigned!");
                }
            }

            // Check inventory bridge
            var bridge = FindObjectOfType<DigInventoryBridge>();
            if (bridge == null)
            {
                Debug.LogError("[Verify] DigInventoryBridge not found!");
                allGood = false;
            }
            else
            {
                Debug.Log($"[Verify] DigInventoryBridge: OK ({bridge.gameObject.name})");
            }

            // Check tool profile links
            var links = FindObjectsOfType<ToolDigProfileLink>();
            Debug.Log($"[Verify] Found {links.Length} ToolDigProfileLink(s)");
            foreach (var link in links)
            {
                if (link.profile == null)
                {
                    Debug.LogWarning($"[Verify] ToolDigProfileLink on {link.gameObject.name} has no profile!");
                    allGood = false;
                }
            }

            // Check layers
            int diggableLayer = LayerMask.NameToLayer("Diggable");
            if (diggableLayer == -1)
            {
                Debug.LogError("[Verify] 'Diggable' layer not found! Add it in Tags & Layers.");
                allGood = false;
            }
            else
            {
                Debug.Log($"[Verify] Diggable layer: {diggableLayer}");
            }

            if (allGood)
            {
                Debug.Log("=== All verifications passed! Ready for testing. ===");
            }
            else
            {
                Debug.LogWarning("=== Some issues found. Please fix before testing. ===");
            }
        }
    }
}

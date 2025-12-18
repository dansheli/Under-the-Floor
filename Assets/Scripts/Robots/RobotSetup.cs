using UnityEngine;
using System.Collections;

namespace UnderTheFloor.Robots
{
    /// <summary>
    /// Sets up robot(s) in the scene at runtime.
    /// Spawns a dormant Digger Beetle in Room_L1_SmallSoilRoom_1_0.
    /// </summary>
    public class RobotSetup : MonoBehaviour
    {
        #region Serialized Fields

        [Header("Robot Prefab")]
        [Tooltip("Path to beetle prefab in Resources folder, or the prefab itself")]
        [SerializeField] private string beetlePrefabPath = "Sci-Fi Insect Miner Beetle Skin1";

        [Header("Spawn Settings")]
        [Tooltip("Name of the room to spawn robot in")]
        [SerializeField] private string targetRoomName = "Room_L1_SmallSoilRoom_1_0";

        [Tooltip("Offset from room center for robot spawn")]
        [SerializeField] private Vector3 roomSpawnOffset = new Vector3(0f, 0.1f, 0f);

        [Tooltip("Fallback spawn position if room not found")]
        [SerializeField] private Vector3 fallbackPosition = new Vector3(-3.28f, -15.11f, -4.86f);

        [Tooltip("Scale of the robot (beetle model is large, needs 0.2)")]
        [SerializeField] private Vector3 robotScale = new Vector3(0.2f, 0.2f, 0.2f);

        [Tooltip("Max time to wait for room to be created (seconds)")]
        [SerializeField] private float roomSearchTimeout = 5f;

        [Header("Debug")]
        [SerializeField] private bool enableDebugLogs = true;

        #endregion

        #region Private Fields

        private static bool hasInitialized = false;
        private static GameObject spawnedRobot;

        #endregion

        #region Unity Lifecycle

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticFlags()
        {
            hasInitialized = false;
            spawnedRobot = null;
        }

        private void Start()
        {
            if (!hasInitialized)
            {
                // Use coroutine to wait for room to be created
                StartCoroutine(SetupRobotsWhenReady());
                hasInitialized = true;
            }
        }

        private IEnumerator SetupRobotsWhenReady()
        {
            if (enableDebugLogs)
                Debug.Log($"[RobotSetup] Waiting for room '{targetRoomName}' to be created...");

            float elapsedTime = 0f;
            GameObject targetRoom = null;

            // Wait for the room to be created
            while (targetRoom == null && elapsedTime < roomSearchTimeout)
            {
                targetRoom = GameObject.Find(targetRoomName);
                if (targetRoom == null)
                {
                    yield return new WaitForSeconds(0.2f);
                    elapsedTime += 0.2f;
                }
            }

            if (targetRoom != null)
            {
                if (enableDebugLogs)
                    Debug.Log($"[RobotSetup] Found room '{targetRoomName}' at {targetRoom.transform.position}");
            }
            else
            {
                Debug.LogWarning($"[RobotSetup] Room '{targetRoomName}' not found after {roomSearchTimeout}s. Using fallback position.");
            }

            SetupRobots();
        }

        #endregion

        #region Setup Methods

        [ContextMenu("Setup Robots")]
        public void SetupRobots()
        {
            if (enableDebugLogs)
                Debug.Log("[RobotSetup] Starting robot setup...");

            // Ensure all room objects have colliders for the robot to walk on
            EnsureRoomColliders();

            // Check if robot command system exists, create if not
            SetupRobotCommandSystem();

            // Spawn the digger beetle
            SpawnDiggerBeetle();

            if (enableDebugLogs)
                Debug.Log("[RobotSetup] Robot setup complete!");
        }

        private void EnsureRoomColliders()
        {
            // Find all mesh renderers in rooms and add colliders if missing
            var allTransforms = FindObjectsOfType<Transform>();
            int addedCount = 0;

            foreach (var t in allTransforms)
            {
                // Check if part of a room structure
                if (!IsRoomStructure(t)) continue;

                MeshRenderer renderer = t.GetComponent<MeshRenderer>();
                MeshFilter meshFilter = t.GetComponent<MeshFilter>();

                if (renderer != null && meshFilter != null && meshFilter.sharedMesh != null)
                {
                    if (t.GetComponent<Collider>() == null)
                    {
                        MeshCollider mc = t.gameObject.AddComponent<MeshCollider>();
                        mc.sharedMesh = meshFilter.sharedMesh;
                        addedCount++;
                    }
                }
            }

            if (enableDebugLogs && addedCount > 0)
                Debug.Log($"[RobotSetup] Added {addedCount} colliders to room structures");
        }

        private bool IsRoomStructure(Transform t)
        {
            // Only add colliders to walkable surfaces - NOT walls!
            string name = t.name.ToLower();

            // Skip walls - robot should not collide with these
            if (name.Contains("wall")) return false;

            // Only target floor-like surfaces the robot walks ON
            if (name.Contains("beam") || name.Contains("floor") ||
                name.Contains("ledge") || name.Contains("step") ||
                name.Contains("platform") || name.Contains("ground"))
            {
                return true;
            }

            return false;
        }

        private void SetupRobotCommandSystem()
        {
            if (RobotCommandSystem.Instance != null)
            {
                if (enableDebugLogs)
                    Debug.Log("[RobotSetup] RobotCommandSystem already exists");
                return;
            }

            // Find or create a host object
            GameObject host = GameObject.Find("GameManager");
            if (host == null)
                host = GameObject.Find("DiggingManager");
            if (host == null)
            {
                host = new GameObject("RobotManager");
            }

            // Add command system
            host.AddComponent<RobotCommandSystem>();

            if (enableDebugLogs)
                Debug.Log("[RobotSetup] Created RobotCommandSystem");
        }

        private void SpawnDiggerBeetle()
        {
            // Check if already spawned
            var existingRobot = FindObjectOfType<DiggerRobot>();
            if (existingRobot != null)
            {
                if (enableDebugLogs)
                    Debug.Log($"[RobotSetup] Digger robot already exists: {existingRobot.name}");
                spawnedRobot = existingRobot.gameObject;
                return;
            }

            // Find spawn position from target room
            Vector3 spawnPos = FindRoomSpawnPosition();

            // Try to load beetle prefab
            GameObject beetlePrefab = LoadBeetlePrefab();

            if (beetlePrefab == null)
            {
                Debug.LogWarning("[RobotSetup] Could not load beetle prefab! Creating placeholder robot.");
                CreatePlaceholderRobot(spawnPos);
                return;
            }

            // Instantiate beetle at the room position
            GameObject robotObj = Instantiate(beetlePrefab, spawnPos, Quaternion.identity);
            robotObj.name = "DiggerBeetle";

            // Set the correct scale (beetle model is large)
            robotObj.transform.localScale = robotScale;

            // Add robot components
            SetupRobotComponents(robotObj);

            spawnedRobot = robotObj;

            if (enableDebugLogs)
                Debug.Log($"[RobotSetup] Spawned Digger Beetle at {spawnPos} with scale {robotScale}");
        }

        private Vector3 FindRoomSpawnPosition()
        {
            // Try to find the target room
            GameObject targetRoom = GameObject.Find(targetRoomName);

            if (targetRoom != null)
            {
                // Get room center position and add offset
                Vector3 roomCenter = targetRoom.transform.position;

                // Try to find the floor/ground level in the room
                // Check for a child named "Floor" or similar
                Transform floor = targetRoom.transform.Find("Floor");
                if (floor != null)
                {
                    roomCenter = floor.position;
                }

                Vector3 spawnPos = roomCenter + roomSpawnOffset;

                if (enableDebugLogs)
                    Debug.Log($"[RobotSetup] Using room '{targetRoomName}' position: {spawnPos}");

                return spawnPos;
            }

            // Fallback position
            if (enableDebugLogs)
                Debug.Log($"[RobotSetup] Room not found, using fallback position: {fallbackPosition}");

            return fallbackPosition;
        }

        private GameObject LoadBeetlePrefab()
        {
            // Try loading from Resources
            GameObject prefab = Resources.Load<GameObject>(beetlePrefabPath);
            if (prefab != null)
                return prefab;

            // Try different variations
            string[] tryPaths = new string[]
            {
                "Sci-Fi Insect Miner Beetle Skin1",
                "Prefab/Sci-Fi Insect Miner Beetle Skin1",
                "Sci-Fi Insect Miner Beetle/Prefab/Sci-Fi Insect Miner Beetle Skin1"
            };

            foreach (string path in tryPaths)
            {
                prefab = Resources.Load<GameObject>(path);
                if (prefab != null)
                {
                    if (enableDebugLogs)
                        Debug.Log($"[RobotSetup] Found beetle prefab at: {path}");
                    return prefab;
                }
            }

#if UNITY_EDITOR
            // In editor, try AssetDatabase
            string[] guids = UnityEditor.AssetDatabase.FindAssets("Sci-Fi Insect Miner Beetle Skin1 t:Prefab");
            if (guids.Length > 0)
            {
                string assetPath = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[0]);
                prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                if (prefab != null)
                {
                    if (enableDebugLogs)
                        Debug.Log($"[RobotSetup] Found beetle prefab via AssetDatabase: {assetPath}");
                    return prefab;
                }
            }
#endif

            return null;
        }

        // Note: FindSpawnPosition removed - now using direct spawnPosition field

        private void SetupRobotComponents(GameObject robotObj)
        {
            // Add Rigidbody if not present
            Rigidbody rb = robotObj.GetComponent<Rigidbody>();
            if (rb == null)
            {
                rb = robotObj.AddComponent<Rigidbody>();
                rb.useGravity = false; // RobotMovement handles surface sticking
                rb.constraints = RigidbodyConstraints.None; // Allow full rotation for surface walking
                rb.mass = 10f;
                rb.drag = 2f;
                rb.angularDrag = 5f;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            }

            // Add collider if not present
            Collider col = robotObj.GetComponent<Collider>();
            if (col == null)
            {
                // Use capsule collider for the beetle (scaled to match 0.2 scale)
                CapsuleCollider capsule = robotObj.AddComponent<CapsuleCollider>();
                capsule.radius = 2f;  // Larger values because model is scaled down
                capsule.height = 5f;
                capsule.center = new Vector3(0, 2.5f, 0);
            }

            // Add RobotMovement
            RobotMovement movement = robotObj.GetComponent<RobotMovement>();
            if (movement == null)
            {
                movement = robotObj.AddComponent<RobotMovement>();
            }

            // Add DiggerRobot
            DiggerRobot digger = robotObj.GetComponent<DiggerRobot>();
            if (digger == null)
            {
                digger = robotObj.AddComponent<DiggerRobot>();
            }

            // Set layer for ground detection
            robotObj.layer = LayerMask.NameToLayer("Default");

            // Look for Animator in children
            Animator animator = robotObj.GetComponentInChildren<Animator>();
            if (animator != null)
            {
                if (enableDebugLogs)
                    Debug.Log($"[RobotSetup] Found Animator: {animator.gameObject.name}");
            }

            // Add SimpleRobotAnimator for clean animation control
            SimpleRobotAnimator simpleAnimator = robotObj.GetComponent<SimpleRobotAnimator>();
            if (simpleAnimator == null)
            {
                simpleAnimator = robotObj.AddComponent<SimpleRobotAnimator>();
            }

            if (enableDebugLogs)
                Debug.Log($"[RobotSetup] Robot components configured: RobotMovement, DiggerRobot, SimpleRobotAnimator, Rigidbody, Collider");
        }

        private void CreatePlaceholderRobot(Vector3 position)
        {
            // Create a simple placeholder if beetle model isn't available
            GameObject robotObj = new GameObject("DiggerBeetle_Placeholder");
            robotObj.transform.position = position;
            robotObj.transform.localScale = robotScale;

            // Add visual placeholder
            GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            visual.name = "BeetleVisual";
            visual.transform.SetParent(robotObj.transform);
            visual.transform.localPosition = new Vector3(0, 2.5f, 0);
            visual.transform.localScale = new Vector3(4f, 2.5f, 6f);  // Scaled up to compensate for parent scale

            // Remove collider from visual
            Destroy(visual.GetComponent<Collider>());

            // Add color
            var renderer = visual.GetComponent<Renderer>();
            if (renderer != null)
            {
                Material mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                if (mat.shader.name == "Hidden/InternalErrorShader")
                    mat = new Material(Shader.Find("Standard"));
                mat.color = new Color(0.3f, 0.5f, 0.3f); // Dark green
                renderer.material = mat;
            }

            // Setup robot components
            SetupRobotComponents(robotObj);

            spawnedRobot = robotObj;

            Debug.LogWarning("[RobotSetup] Created placeholder robot - beetle model not found!");
        }

        #endregion

        #region Static Access

        /// <summary>
        /// Get the spawned robot instance.
        /// </summary>
        public static GameObject SpawnedRobot => spawnedRobot;

        /// <summary>
        /// Ensure robots are set up in the scene.
        /// </summary>
        public static void EnsureSetup()
        {
            if (hasInitialized) return;

            RobotSetup setup = FindObjectOfType<RobotSetup>();
            if (setup != null)
            {
                setup.SetupRobots();
            }
            else
            {
                // Create temporary setup
                GameObject setupObj = new GameObject("RobotSetup_Temp");
                setup = setupObj.AddComponent<RobotSetup>();
                setup.SetupRobots();
                Destroy(setupObj, 1f);
            }

            hasInitialized = true;
        }

        #endregion
    }
}

using UnityEngine;

namespace UnderTheFloor.DiggingV2
{
    /// <summary>
    /// Manages the underground voxel terrain system.
    /// Implements IDiggableTerrain for the digging system.
    /// </summary>
    public class UndergroundTerrainManager : MonoBehaviour, IDiggableTerrain
    {
        [Header("Depth Configuration")]
        [Tooltip("Maximum depth in meters that the player can dig down to (GDD target: 220m).")]
        [Range(20f, 300f)]
        public float maxDepthMeters = 220f;

        [Tooltip("Size of each voxel in world units (meters). Smaller = more detail but more memory.")]
        [Range(0.1f, 1f)]
        public float voxelSize = 0.25f;

        [Header("Grid Configuration")]
        [Tooltip("Grid size in voxels for X (width). Computed from horizontalExtent / voxelSize.")]
        public int gridSizeX = 48;

        [Tooltip("Grid size in voxels for Z (length). Computed from horizontalExtent / voxelSize.")]
        public int gridSizeZ = 48;

        // gridSizeY is computed at runtime from maxDepthMeters
        [HideInInspector]
        public int gridSizeY;

        [Header("Bedrock & Boundaries")]
        [Tooltip("Number of voxel layers at bottom that are indestructible bedrock.")]
        [Range(2, 20)]
        public int bedrockLayerThickness = 8;  // 8 * 0.25 = 2m of bedrock

        [Tooltip("Number of voxel layers at horizontal edges that are indestructible boundary walls.")]
        [Range(2, 20)]
        public int boundaryWallThickness = 4;  // 4 * 0.25 = 1m walls

        [Tooltip("Enable safety colliders at bottom and edges as fallback.")]
        public bool enableSafetyColliders = true;

        [Tooltip("Enable visible shaft walls from basement floor down through the dig area.")]
        public bool enableVisibleShaftWalls = true;

        [Header("Positioning")]
        [Tooltip("Y position of the basement floor surface (top of floor).")]
        public float basementFloorY = -3.0f;

        [Tooltip("How much the terrain extends horizontally (centered under basement).")]
        public float horizontalExtent = 12f;

        [Tooltip("Number of voxel layers for top surface gradient (more = smoother).")]
        [Range(1, 4)]
        public int topSurfaceGradientLayers = 2;

        [Header("Soil Offset")]
        [Tooltip("Distance in meters below basement floor where the soil surface begins. " +
                 "This creates a shaft gap between the basement and the diggable soil.")]
        [Range(0f, 20f)]
        public float soilStartOffsetMeters = 5f;

        /// <summary>
        /// The world Y position of the soil surface (basementFloorY - soilStartOffsetMeters).
        /// </summary>
        public float SoilSurfaceY => basementFloorY - soilStartOffsetMeters;

        [Header("Resources")]
        [Tooltip("Resource table for depth-based resource spawning.")]
        public UndergroundResourceTable resourceTable;

        [Header("Terrain Material")]
        [Tooltip("Material for the underground terrain mesh.")]
        public Material terrainMaterial;

        [Header("Debug")]
        [Tooltip("Enable detailed terrain logs in console. Disable for cleaner output in normal gameplay.")]
        public bool enableDebugLogs = false;

        [Tooltip("Enable detailed logging of loot rolls per dig (useful for balancing).")]
        public bool debugLootRolls = false;

        // Runtime data
        private VoxelGrid3D voxelGrid;
        private LayerLootSelector _lootSelector;
        [SerializeField] private UndergroundTerrainChunk chunk;
        private bool isInitialized = false;

        public static UndergroundTerrainManager Instance { get; private set; }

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
                Debug.LogWarning("[TerrainManager] Multiple instances detected, destroying this one.");
                Destroy(gameObject);
                return;
            }
        }

        private void Start()
        {
            Debug.Log("[TerrainManager] Start() called");

            // Always rebuild terrain at runtime to ensure mesh and voxel grid are consistent
            // The Edit mode mesh has different grid origin, so we must regenerate
            if (chunk != null)
            {
                Debug.Log("[TerrainManager] Found existing chunk - destroying for runtime rebuild");
                DestroyImmediate(chunk.gameObject);
                chunk = null;
            }

            isInitialized = false; // Force rebuild
            BuildTerrain();
        }

        /// <summary>
        /// Rebuild only the voxel grid (not the mesh) for runtime use when chunk exists.
        /// </summary>
        private void RebuildVoxelGridForExistingChunk()
        {
            // Compute grid parameters
            gridSizeY = Mathf.CeilToInt(maxDepthMeters / voxelSize);
            gridSizeX = Mathf.CeilToInt(horizontalExtent / voxelSize);
            gridSizeZ = Mathf.CeilToInt(horizontalExtent / voxelSize);

            float halfHorizontal = horizontalExtent * 0.5f;
            float soilSurfaceY = basementFloorY - soilStartOffsetMeters;
            float surfaceOffset = (gridSizeY - 1.5f) * voxelSize;

            Vector3 gridOrigin = new Vector3(
                transform.position.x - halfHorizontal,
                soilSurfaceY - surfaceOffset,
                transform.position.z - halfHorizontal
            );

            // Initialize voxel grid
            voxelGrid = new VoxelGrid3D();
            voxelGrid.debugLogging = enableDebugLogs;
            voxelGrid.Initialize(gridSizeX, gridSizeY, gridSizeZ, voxelSize, gridOrigin);

            // Configure bedrock/boundaries
            var modularWallMgr = FindObjectOfType<UnderTheFloor.WorldRooms.ModularShaftWallManager>();
            int actualBoundaryThickness = (modularWallMgr != null && modularWallMgr.enabled) ? 0 : boundaryWallThickness;
            voxelGrid.SetBedrockConfig(bedrockLayerThickness, actualBoundaryThickness);

            // Create the top surface gradient (critical - without this, mesh will be wrong)
            voxelGrid.CreateTopSurface(topSurfaceGradientLayers);

            // Initialize the existing chunk with the new voxel grid (needed for mesh regeneration)
            if (chunk != null)
            {
                chunk.SetVoxelGridReference(voxelGrid);
                Debug.Log($"[TerrainManager] Linked existing chunk to voxel grid");
            }

            Debug.Log($"[TerrainManager] Voxel grid rebuilt for existing chunk at {transform.position}");
        }

        /// <summary>
        /// Initialize the voxel grid and terrain chunk.
        /// </summary>
        [ContextMenu("Build Underground Terrain")]
        public void InitializeTerrain()
        {
            if (isInitialized)
            {
                Debug.LogWarning("[TerrainManager] Already initialized!");
                return;
            }
            BuildTerrain();
        }

        /// <summary>
        /// Force rebuild terrain (for Editor use).
        /// </summary>
        [ContextMenu("Rebuild Underground Terrain")]
        public void RebuildTerrain()
        {
            // Destroy existing chunk
            if (chunk != null)
            {
                if (Application.isPlaying)
                    Destroy(chunk.gameObject);
                else
                    DestroyImmediate(chunk.gameObject);
            }
            isInitialized = false;
            BuildTerrain();
        }

        private void BuildTerrain()
        {

            // CRITICAL: Compute gridSizeY from maxDepthMeters
            // This ensures the terrain always matches the configured depth
            gridSizeY = Mathf.CeilToInt(maxDepthMeters / voxelSize);

            // Also compute horizontal grid sizes from horizontalExtent
            gridSizeX = Mathf.CeilToInt(horizontalExtent / voxelSize);
            gridSizeZ = Mathf.CeilToInt(horizontalExtent / voxelSize);

            if (enableDebugLogs)
            {
                Debug.Log($"[TerrainManager] Computing grid from maxDepthMeters={maxDepthMeters}m:");
                Debug.Log($"[TerrainManager]   gridSizeY = {maxDepthMeters} / {voxelSize} = {gridSizeY} voxels");
                Debug.Log($"[TerrainManager]   gridSizeX = gridSizeZ = {gridSizeX} voxels (from horizontalExtent={horizontalExtent}m)");
            }

            // Sync soilStartOffsetMeters with DepthManager if available
            if (DepthManager.Instance != null)
            {
                soilStartOffsetMeters = DepthManager.Instance.SoilStartOffset;
                if (enableDebugLogs)
                    Debug.Log($"[SoilOffset] Synced soilStartOffsetMeters from DepthManager: {soilStartOffsetMeters}m");
            }

            // Calculate grid origin
            // The grid should be centered horizontally under the basement
            // Position so that the TOP SURFACE (after gradient) aligns with SoilSurfaceY
            // (which is basementFloorY - soilStartOffsetMeters)
            float halfHorizontal = horizontalExtent * 0.5f;
            float gridDepth = gridSizeY * voxelSize;

            // The surface forms at approximately (sizeY - 1.5) voxels up from origin
            // (due to the gradient where density crosses 0.5)
            // We want: SoilSurfaceY = originY + (sizeY - 1.5) * voxelSize
            // So: originY = SoilSurfaceY - (sizeY - 1.5) * voxelSize
            float soilSurfaceY = basementFloorY - soilStartOffsetMeters;
            float surfaceOffset = (gridSizeY - 1.5f) * voxelSize;

            // Grid origin should be relative to this GameObject's position
            Vector3 gridOrigin = new Vector3(
                transform.position.x - halfHorizontal,  // Centered on X relative to transform
                soilSurfaceY - surfaceOffset,           // Position so surface is at soilSurfaceY (5m below basement)
                transform.position.z - halfHorizontal   // Centered on Z relative to transform
            );

            if (enableDebugLogs)
            {
                Debug.Log($"[SoilOffset] Basement floor Y = {basementFloorY}");
                Debug.Log($"[SoilOffset] Soil start offset = {soilStartOffsetMeters}m");
                Debug.Log($"[SoilOffset] Soil surface Y = {soilSurfaceY} (basementFloorY - offset)");
                Debug.Log($"[SoilOffset] Grid origin Y = {gridOrigin.y}");
            }

            // Initialize voxel grid
            voxelGrid = new VoxelGrid3D();
            voxelGrid.debugLogging = enableDebugLogs;
            voxelGrid.Initialize(gridSizeX, gridSizeY, gridSizeZ, voxelSize, gridOrigin);

            // Configure bedrock and boundaries
            // If ModularShaftWallManager exists, disable terrain boundary walls (modular walls handle containment)
            int actualBoundaryThickness = boundaryWallThickness;
            var modularWallMgr = FindObjectOfType<UnderTheFloor.WorldRooms.ModularShaftWallManager>();
            if (modularWallMgr != null && modularWallMgr.enabled)
            {
                actualBoundaryThickness = 0;
                Debug.Log("[UndergroundTerrainManager] ModularShaftWallManager detected - disabling terrain boundary walls.");
            }
            voxelGrid.SetBedrockConfig(bedrockLayerThickness, actualBoundaryThickness);

            // Create visible top surface with gradient
            voxelGrid.CreateTopSurface(topSurfaceGradientLayers);

            if (enableDebugLogs)
            {
                Debug.Log($"[TerrainManager] Grid initialized:");
                Debug.Log($"  Size: {gridSizeX}x{gridSizeY}x{gridSizeZ} voxels");
                Debug.Log($"  Voxel size: {voxelSize}m");
                Debug.Log($"  Origin: {gridOrigin}");
                Debug.Log($"  World bounds: {voxelGrid.GetWorldBounds()}");
                Debug.Log($"  Basement floor Y: {basementFloorY}");
                Debug.Log($"  Soil surface Y: ~{soilSurfaceY} ({soilStartOffsetMeters}m below basement)");
            }

            // Create or get chunk
            chunk = GetComponentInChildren<UndergroundTerrainChunk>();
            if (chunk == null)
            {
                GameObject chunkObj = new GameObject("TerrainChunk");
                chunkObj.transform.SetParent(transform);
                // CRITICAL: Set WORLD position to (0,0,0), not local position!
                // Mesh vertices are generated in world space, so the chunk must be at world origin
                // to avoid double-offset when Unity applies the transform
                chunkObj.transform.position = Vector3.zero;
                chunkObj.transform.rotation = Quaternion.identity;

                // Add required components
                chunkObj.AddComponent<MeshFilter>();
                MeshRenderer renderer = chunkObj.AddComponent<MeshRenderer>();
                MeshCollider collider = chunkObj.AddComponent<MeshCollider>();

                // Set layer to Diggable (7)
                chunkObj.layer = 7; // Diggable layer

                chunk = chunkObj.AddComponent<UndergroundTerrainChunk>();
                chunk.enableDebugLogs = enableDebugLogs;

                if (enableDebugLogs)
                    Debug.Log("[TerrainManager] Created new TerrainChunk");
            }
            else
            {
                // Ensure existing chunk is on correct layer
                chunk.gameObject.layer = 7;
            }

            // Set material - use Unity's implicit bool check which handles destroyed objects
            if (!terrainMaterial)
            {
                // Try to load from Assets in Editor
                #if UNITY_EDITOR
                terrainMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Diggable_Dirt.mat");
                if (terrainMaterial)
                    Debug.Log("[TerrainManager] Auto-loaded Diggable_Dirt material");
                else
                    Debug.LogWarning("[TerrainManager] Could not load Diggable_Dirt.mat from Assets/Materials/");
                #endif

                // Fallback to creating default material
                if (!terrainMaterial)
                    terrainMaterial = CreateDefaultMaterial();
            }
            chunk.SetMaterial(terrainMaterial);
            Debug.Log($"[TerrainManager] Applied material: {(terrainMaterial ? terrainMaterial.name : "NULL")}");

            // Initialize chunk with grid
            chunk.Initialize(voxelGrid);

            isInitialized = true;

            // Create safety colliders as fallback (skip if ModularShaftWallManager handles walls)
            if (enableSafetyColliders)
            {
                var modularWallManager = FindObjectOfType<UnderTheFloor.WorldRooms.ModularShaftWallManager>();
                if (modularWallManager != null && modularWallManager.enabled)
                {
                    Debug.Log("[UndergroundTerrainManager] ModularShaftWallManager detected - skipping legacy SafetyColliders.");
                }
                else
                {
                    CreateSafetyColliders();
                }
            }

            // Create visible shaft walls from basement floor down
            if (enableVisibleShaftWalls)
            {
                CreateVisibleShaftWalls();
            }

            // Log mesh collider bounds for verification
            LogTerrainBounds();

            // Initialize loot selector with resource table layers
            InitializeLootSelector();

            if (enableDebugLogs)
            {
                Debug.Log("[TerrainManager] Underground terrain initialized successfully!");
                Debug.Log($"[TerrainManager] ╔═══════════════════════════════════════════════════════╗");
                Debug.Log($"[TerrainManager] ║            TERRAIN DEPTH CONFIGURATION                ║");
                Debug.Log($"[TerrainManager] ╠═══════════════════════════════════════════════════════╣");
                Debug.Log($"[TerrainManager] ║  Basement floor Y:          {basementFloorY,6:F1}m                    ║");
                Debug.Log($"[TerrainManager] ║  Soil start offset:         {soilStartOffsetMeters,6:F1}m                    ║");
                Debug.Log($"[TerrainManager] ║  Soil surface Y:            {SoilSurfaceY,6:F1}m                    ║");
                Debug.Log($"[TerrainManager] ║  maxDepthMeters (config):   {maxDepthMeters,6:F1}m                    ║");
                Debug.Log($"[TerrainManager] ║  voxelSize:                 {voxelSize,6:F2}m                    ║");
                Debug.Log($"[TerrainManager] ║  gridSizeY (computed):      {gridSizeY,6} voxels               ║");
                Debug.Log($"[TerrainManager] ║  Actual max depth:          {GetMaxDepth(),6:F1}m                    ║");
                Debug.Log($"[TerrainManager] ║  Bedrock thickness:         {bedrockLayerThickness * voxelSize,6:F1}m ({bedrockLayerThickness} voxels)     ║");
                Debug.Log($"[TerrainManager] ║  Max DIGGABLE depth:        {GetMaxDiggableDepth(),6:F1}m                    ║");
                Debug.Log($"[TerrainManager] ║  Boundary wall thickness:   {boundaryWallThickness * voxelSize,6:F1}m ({boundaryWallThickness} voxels)     ║");
                Debug.Log($"[TerrainManager] ║  Loot selector:             {(_lootSelector != null ? "READY" : "NOT CONFIGURED"),-28}║");
                Debug.Log($"[TerrainManager] ╚═══════════════════════════════════════════════════════╝");
            }
        }

        /// <summary>
        /// Initialize the loot selector with the resource table's layers.
        /// </summary>
        private void InitializeLootSelector()
        {
            if (resourceTable != null && resourceTable.layers != null && resourceTable.layers.Count > 0)
            {
                _lootSelector = new LayerLootSelector(resourceTable.layers, debugLootRolls);

                if (enableDebugLogs)
                    Debug.Log($"[TerrainManager] Loot selector initialized with {resourceTable.layers.Count} depth layers.");
            }
            else
            {
                _lootSelector = null;
                Debug.LogWarning("[TerrainManager] No resource table or layers configured - loot system disabled!");
            }
        }

        /// <summary>
        /// Create invisible safety colliders at bottom and edges as fallback protection.
        /// These create a shaft from basement floor down through the soil offset gap
        /// and continue to the terrain bottom.
        /// CRITICAL: Walls must start at basementFloorY and extend ONLY DOWNWARD.
        /// No wall geometry above the basement floor!
        /// </summary>
        private void CreateSafetyColliders()
        {
            // Calculate bounds
            Bounds bounds = voxelGrid.GetWorldBounds();
            float bottomY = bounds.min.y;
            float thickness = 0.5f; // 0.5m thick safety colliders

            // CRITICAL: Walls must start at basementFloorY and go DOWN only
            // This creates a continuous shaft from basement floor through the soil offset gap
            // Wall top = basementFloorY (no geometry above basement floor!)
            // Wall bottom = bottomY (terrain bottom)
            float wallTopY = basementFloorY;
            float wallBottomY = bottomY;
            float wallHeight = wallTopY - wallBottomY;
            float wallCenterY = (wallTopY + wallBottomY) / 2f;

            if (enableDebugLogs)
            {
                Debug.Log($"[SoilOffset] ╔═══════════════════════════════════════════════════════╗");
                Debug.Log($"[SoilOffset] ║              SHAFT WALL CONFIGURATION                 ║");
                Debug.Log($"[SoilOffset] ╠═══════════════════════════════════════════════════════╣");
                Debug.Log($"[SoilOffset] ║  Wall top (basement floor) = {wallTopY,8:F2}               ║");
                Debug.Log($"[SoilOffset] ║  Soil surface Y            = {SoilSurfaceY,8:F2}               ║");
                Debug.Log($"[SoilOffset] ║  Shaft gap (floor to soil) = {soilStartOffsetMeters,8:F2}m              ║");
                Debug.Log($"[SoilOffset] ║  Wall bottom (terrain)     = {wallBottomY,8:F2}               ║");
                Debug.Log($"[SoilOffset] ║  Total wall height         = {wallHeight,8:F2}m              ║");
                Debug.Log($"[SoilOffset] ╚═══════════════════════════════════════════════════════╝");
            }

            // Create container for safety colliders
            Transform safetyParent = transform.Find("SafetyColliders");
            if (safetyParent == null)
            {
                GameObject safetyObj = new GameObject("SafetyColliders");
                safetyObj.transform.SetParent(transform);
                safetyObj.transform.localPosition = Vector3.zero;
                safetyParent = safetyObj.transform;
            }

            // Bottom safety floor (catches falling player at bedrock level)
            CreateSafetyBox(
                safetyParent,
                "SafetyFloor_Bottom",
                new Vector3(bounds.center.x, bottomY - thickness * 0.5f, bounds.center.z),
                new Vector3(bounds.size.x + 4f, thickness, bounds.size.z + 4f)
            );

            // Boundary walls (4 sides) - start at basementFloorY, extend DOWN only
            // North wall (+Z)
            CreateSafetyBox(
                safetyParent,
                "SafetyWall_North",
                new Vector3(bounds.center.x, wallCenterY, bounds.max.z + thickness * 0.5f),
                new Vector3(bounds.size.x + 4f, wallHeight, thickness)
            );

            // South wall (-Z)
            CreateSafetyBox(
                safetyParent,
                "SafetyWall_South",
                new Vector3(bounds.center.x, wallCenterY, bounds.min.z - thickness * 0.5f),
                new Vector3(bounds.size.x + 4f, wallHeight, thickness)
            );

            // East wall (+X)
            CreateSafetyBox(
                safetyParent,
                "SafetyWall_East",
                new Vector3(bounds.max.x + thickness * 0.5f, wallCenterY, bounds.center.z),
                new Vector3(thickness, wallHeight, bounds.size.z + 4f)
            );

            // West wall (-X)
            CreateSafetyBox(
                safetyParent,
                "SafetyWall_West",
                new Vector3(bounds.min.x - thickness * 0.5f, wallCenterY, bounds.center.z),
                new Vector3(thickness, wallHeight, bounds.size.z + 4f)
            );

            if (enableDebugLogs)
            {
                Debug.Log($"[SoilOffset] Shaft generated from Y={basementFloorY:F2} (basement) down to Y={bottomY:F2} (terrain bottom)");
                Debug.Log($"[SoilOffset] Shaft covers: {soilStartOffsetMeters:F1}m empty shaft + {wallHeight - soilStartOffsetMeters:F1}m through soil = {wallHeight:F1}m total");
            }
        }

        private void CreateSafetyBox(Transform parent, string name, Vector3 center, Vector3 size)
        {
            // Check if it already exists
            Transform existing = parent.Find(name);
            if (existing != null)
            {
                // Update position and size
                existing.position = center;
                BoxCollider box = existing.GetComponent<BoxCollider>();
                if (box != null) box.size = size;
                return;
            }

            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent);
            obj.transform.position = center;
            obj.layer = LayerMask.NameToLayer("Default"); // Not diggable

            BoxCollider collider = obj.AddComponent<BoxCollider>();
            collider.size = size;
            collider.isTrigger = false;

            // Add invisible marker component for debugging
            obj.tag = "Untagged";
        }

        /// <summary>
        /// Create visible rectangular shaft walls from basement floor down through the dig area.
        /// Uses the RectShaftGenerator component (replaces cylindrical DigShaftWallGenerator).
        /// </summary>
        private void CreateVisibleShaftWalls()
        {
            // Disable any existing cylindrical shaft generator
            DigShaftWallGenerator oldShaftGenerator = GetComponentInChildren<DigShaftWallGenerator>();
            if (oldShaftGenerator == null)
            {
                oldShaftGenerator = FindObjectOfType<DigShaftWallGenerator>();
            }
            if (oldShaftGenerator != null)
            {
                if (enableDebugLogs)
                    Debug.Log("[TerrainManager] Disabling old cylindrical DigShaftWallGenerator");
                oldShaftGenerator.DestroyShaftWalls();
                oldShaftGenerator.enabled = false;
            }

            // Check if RectShaftGenerator already exists
            RectShaftGenerator shaftGenerator = GetComponentInChildren<RectShaftGenerator>();
            if (shaftGenerator == null)
            {
                shaftGenerator = FindObjectOfType<RectShaftGenerator>();
            }

            if (shaftGenerator == null)
            {
                // Create the generator as a child of the terrain manager
                GameObject shaftGenObj = new GameObject("RectShaftGenerator");
                shaftGenObj.transform.SetParent(transform);
                shaftGenObj.transform.localPosition = Vector3.zero;
                shaftGenerator = shaftGenObj.AddComponent<RectShaftGenerator>();

                if (enableDebugLogs)
                    Debug.Log("[TerrainManager] Created RectShaftGenerator component");
            }

            // The generator will auto-initialize in its Start() method
            // But we can also trigger it manually if it's already started
            if (shaftGenerator != null && !shaftGenerator.IsGenerated)
            {
                // Generator will handle its own initialization via Start()
                if (enableDebugLogs)
                    Debug.Log("[TerrainManager] RectShaftGenerator will generate walls on Start()");
            }
        }

        /// <summary>
        /// Log terrain bounds for debugging and verification.
        /// </summary>
        private void LogTerrainBounds()
        {
            if (!enableDebugLogs) return;
            if (chunk == null) return;

            MeshCollider meshCollider = chunk.GetComponent<MeshCollider>();
            if (meshCollider != null && meshCollider.sharedMesh != null)
            {
                Bounds b = meshCollider.bounds;
                float topY = b.center.y + b.extents.y;
                Debug.Log($"[UndergroundTerrainManager] Mesh bounds: center={b.center}, extents={b.extents}");
                Debug.Log($"[UndergroundTerrainManager] Top surface approx at Y={topY:F2}, floorY={basementFloorY}");
                Debug.Log($"[UndergroundTerrainManager] XZ coverage: X=[{b.min.x:F1} to {b.max.x:F1}], Z=[{b.min.z:F1} to {b.max.z:F1}]");
            }
            else
            {
                Debug.LogWarning("[UndergroundTerrainManager] No MeshCollider or mesh available for bounds check");
            }
        }

        private Material CreateDefaultMaterial()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                shader = Shader.Find("Standard");

            Material mat = new Material(shader);
            mat.name = "UndergroundTerrainMaterial";
            mat.color = new Color(0.45f, 0.35f, 0.28f); // Brown/dirt color
            mat.SetFloat("_Smoothness", 0.1f);
            return mat;
        }

        #region IDiggableTerrain Implementation

        public bool TryDig(Vector3 worldPosition, DigToolProfile toolProfile, out DigResult result)
        {
            result = DigResult.Failed;

            if (!isInitialized || voxelGrid == null)
            {
                if (enableDebugLogs)
                    Debug.LogWarning("[TerrainManager] TryDig called but terrain not initialized!");
                return false;
            }

            if (toolProfile == null)
            {
                Debug.LogError("[TerrainManager] TryDig called with null tool profile!");
                return false;
            }

            // Check if position is within bounds
            if (!IsInsideBounds(worldPosition))
            {
                if (enableDebugLogs)
                    Debug.Log($"[TerrainManager] TryDig: position {worldPosition} is outside bounds");
                return false;
            }

            // Calculate depth early for all checks
            float depth = CalculateDepth(worldPosition);

            // Check if hitting bedrock or boundary (protected zone)
            if (voxelGrid.IsInProtectedZoneWorld(worldPosition))
            {
                Debug.Log($"[DiggingV2] ⛏️ BEDROCK HIT at depth {depth:F1}m - cannot dig deeper here!");
                GameEvents.OnDigBlocked?.Invoke(worldPosition);
                return false;
            }

            // Check density at position
            float currentDensity = GetDensityAt(worldPosition);
            if (currentDensity < 0.1f)
            {
                if (enableDebugLogs)
                    Debug.Log($"[TerrainManager] TryDig: position {worldPosition} already empty (density={currentDensity:F2})");
                return false;
            }

            // Check tool depth limit
            if (!toolProfile.CanDigAtDepth(depth))
            {
                if (enableDebugLogs)
                    Debug.Log($"[TerrainManager] TryDig: tool cannot dig at depth {depth:F1}m (max: {toolProfile.maxDigDepth})");

                // Fire blocked event
                GameEvents.OnDigBlocked?.Invoke(worldPosition);
                return false;
            }

            // Perform dig
            if (enableDebugLogs)
            {
                Debug.Log($"[TerrainManager] Digging at {worldPosition}, radius={toolProfile.digRadius}, power={toolProfile.digPower}");
            }

            float volumeRemoved = voxelGrid.DigSphere(worldPosition, toolProfile.digRadius, toolProfile.digPower);

            // Regenerate mesh
            chunk.RegenerateMesh();

            // Roll for loot using probabilistic system
            // Use ADJUSTED depth for loot selection (rawDepth - soilStartOffset)
            UndergroundResourceType resourceType = UndergroundResourceType.None;
            int resourceAmount = 0;
            int layerIndex = 0;

            // Get adjusted depth from DepthManager (or compute locally if not available)
            float adjustedDepth = 0f;
            if (DepthManager.Instance != null)
            {
                adjustedDepth = DepthManager.Instance.GetAdjustedDepth(depth);
            }
            else
            {
                // Fallback: assume 5m offset if DepthManager not available
                adjustedDepth = Mathf.Max(0f, depth - 5f);
            }

            if (_lootSelector != null)
            {
                // Get layer index for the result (using adjusted depth)
                layerIndex = resourceTable?.GetLayerIndex(adjustedDepth) ?? 0;

                // Roll for loot using ADJUSTED depth - handles pre-soil zone check internally
                if (_lootSelector.TryRollLoot(adjustedDepth, out var lootType, out var lootAmount))
                {
                    resourceType = lootType;
                    // Apply tool efficiency to the rolled amount
                    resourceAmount = Mathf.Max(1, Mathf.RoundToInt(lootAmount * toolProfile.resourceEfficiency));
                }
                // If TryRollLoot returns false, resourceType stays None and resourceAmount stays 0
            }
            else if (resourceTable != null)
            {
                // Fallback: use old deterministic method if loot selector not available
                // Also use adjusted depth here for consistency
                resourceType = resourceTable.GetResourceForDepth(adjustedDepth);
                layerIndex = resourceTable.GetLayerIndex(adjustedDepth);

                if (resourceType != UndergroundResourceType.None)
                {
                    resourceAmount = Mathf.Max(1, Mathf.RoundToInt(volumeRemoved * 10f * toolProfile.resourceEfficiency));
                }
            }

            // Build result
            // resultingDepth uses adjustedDepth (DepthBelowSoil) for loot/stats consistency
            result = new DigResult
            {
                success = true,
                volumeRemoved = volumeRemoved,
                hitPosition = worldPosition,
                resourceType = resourceType,
                resourceAmount = resourceAmount,
                resultingDepth = adjustedDepth,  // Use DepthBelowSoil for loot system consistency
                layerIndex = layerIndex
            };

            if (enableDebugLogs)
                Debug.Log($"[TerrainManager] Dig successful: {result}");

            // Fire events
            GameEvents.OnTileDug?.Invoke(worldPosition, layerIndex);
            GameEvents.OnDigProgress?.Invoke(worldPosition, Mathf.RoundToInt(depth));

            return true;
        }

        public float GetDensityAt(Vector3 worldPosition)
        {
            if (!isInitialized || voxelGrid == null)
                return 0f;

            return voxelGrid.GetDensityInterpolated(worldPosition);
        }

        public bool IsInsideBounds(Vector3 worldPosition)
        {
            if (!isInitialized || voxelGrid == null)
                return false;

            return voxelGrid.IsInBoundsWorld(worldPosition);
        }

        #endregion

        /// <summary>
        /// Calculate depth in meters below basement floor.
        /// </summary>
        public float CalculateDepth(Vector3 worldPosition)
        {
            return Mathf.Max(0f, basementFloorY - worldPosition.y);
        }

        /// <summary>
        /// Get the maximum possible depth of the terrain.
        /// </summary>
        public float GetMaxDepth()
        {
            return gridSizeY * voxelSize;
        }

        /// <summary>
        /// Get the maximum diggable depth (above bedrock).
        /// </summary>
        public float GetMaxDiggableDepth()
        {
            return voxelGrid?.GetBedrockDepth() ?? GetMaxDepth();
        }

        /// <summary>
        /// Check if a world position is in a protected zone (bedrock or boundary).
        /// </summary>
        public bool IsInProtectedZone(Vector3 worldPosition)
        {
            return voxelGrid?.IsInProtectedZoneWorld(worldPosition) ?? false;
        }

        /// <summary>
        /// Get the diggable bounds (area where digging is allowed).
        /// </summary>
        public Bounds GetDiggableBounds()
        {
            return voxelGrid?.GetDiggableBounds() ?? new Bounds();
        }

        /// <summary>
        /// Get current terrain statistics.
        /// </summary>
        public string GetStats()
        {
            if (!isInitialized)
                return "Not initialized";

            return $"Voxels: {gridSizeX}x{gridSizeY}x{gridSizeZ}, " +
                   $"Vertices: {chunk?.GetVertexCount() ?? 0}, " +
                   $"Triangles: {chunk?.GetTriangleCount() ?? 0}";
        }

        /// <summary>
        /// Force mesh regeneration (useful after bulk edits).
        /// </summary>
        public void ForceRegenerateMesh()
        {
            if (isInitialized && chunk != null)
            {
                chunk.RegenerateMesh();
            }
        }

        #region Save/Load Support

        /// <summary>
        /// Capture current terrain state for saving.
        /// </summary>
        public UndergroundTerrainSaveData CaptureSaveData()
        {
            if (!isInitialized || voxelGrid == null)
            {
                Debug.LogError("[TerrainManager] Cannot capture save data - not initialized!");
                return null;
            }

            var saveData = new UndergroundTerrainSaveData
            {
                sizeX = voxelGrid.sizeX,
                sizeY = voxelGrid.sizeY,
                sizeZ = voxelGrid.sizeZ,
                voxelSize = voxelGrid.voxelSize,
                densities = voxelGrid.ExportAsByteArray()
            };

            if (enableDebugLogs)
                Debug.Log($"[TerrainManager] Captured save data: {saveData.densities.Length} bytes");

            return saveData;
        }

        /// <summary>
        /// Apply saved terrain data.
        /// </summary>
        public void ApplySaveData(UndergroundTerrainSaveData data)
        {
            if (data == null)
            {
                Debug.LogError("[TerrainManager] Cannot apply null save data!");
                return;
            }

            if (!isInitialized)
            {
                InitializeTerrain();
            }

            // Verify dimensions match
            if (data.sizeX != voxelGrid.sizeX || data.sizeY != voxelGrid.sizeY || data.sizeZ != voxelGrid.sizeZ)
            {
                Debug.LogWarning($"[TerrainManager] Save data dimensions ({data.sizeX}x{data.sizeY}x{data.sizeZ}) " +
                                $"don't match current grid ({voxelGrid.sizeX}x{voxelGrid.sizeY}x{voxelGrid.sizeZ})!");
                // Continue anyway - ImportFromByteArray will log error if lengths don't match
            }

            voxelGrid.ImportFromByteArray(data.densities);
            chunk.RegenerateMesh();

            if (enableDebugLogs)
                Debug.Log("[TerrainManager] Applied save data and regenerated mesh");
        }

        #endregion

        private void OnDrawGizmosSelected()
        {
            // Draw grid bounds
            if (voxelGrid != null)
            {
                Bounds bounds = voxelGrid.GetWorldBounds();
                Gizmos.color = Color.cyan;
                Gizmos.DrawWireCube(bounds.center, bounds.size);
            }
            else
            {
                // Preview bounds in editor (accounting for soil offset)
                float halfHorizontal = horizontalExtent * 0.5f;
                float gridDepth = gridSizeY * voxelSize;
                float soilY = basementFloorY - soilStartOffsetMeters;
                Vector3 center = new Vector3(0, soilY - gridDepth * 0.5f, 0);
                Vector3 size = new Vector3(horizontalExtent, gridDepth, horizontalExtent);
                Gizmos.color = Color.yellow;
                Gizmos.DrawWireCube(center, size);
            }

            // Draw basement floor level (green)
            Gizmos.color = Color.green;
            Gizmos.DrawLine(
                new Vector3(-horizontalExtent, basementFloorY, 0),
                new Vector3(horizontalExtent, basementFloorY, 0)
            );
            Gizmos.DrawLine(
                new Vector3(0, basementFloorY, -horizontalExtent),
                new Vector3(0, basementFloorY, horizontalExtent)
            );

            // Draw soil surface level (brown/orange)
            float soilSurfaceY = basementFloorY - soilStartOffsetMeters;
            Gizmos.color = new Color(0.8f, 0.5f, 0.2f); // Brown
            Gizmos.DrawLine(
                new Vector3(-horizontalExtent, soilSurfaceY, 0),
                new Vector3(horizontalExtent, soilSurfaceY, 0)
            );
            Gizmos.DrawLine(
                new Vector3(0, soilSurfaceY, -horizontalExtent),
                new Vector3(0, soilSurfaceY, horizontalExtent)
            );

            // Draw shaft gap indicator (vertical lines at corners)
            Gizmos.color = Color.magenta;
            float hw = horizontalExtent * 0.5f;
            Gizmos.DrawLine(new Vector3(-hw, basementFloorY, -hw), new Vector3(-hw, soilSurfaceY, -hw));
            Gizmos.DrawLine(new Vector3(hw, basementFloorY, -hw), new Vector3(hw, soilSurfaceY, -hw));
            Gizmos.DrawLine(new Vector3(-hw, basementFloorY, hw), new Vector3(-hw, soilSurfaceY, hw));
            Gizmos.DrawLine(new Vector3(hw, basementFloorY, hw), new Vector3(hw, soilSurfaceY, hw));
        }
    }
}

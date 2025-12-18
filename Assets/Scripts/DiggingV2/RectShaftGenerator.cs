using UnityEngine;

namespace UnderTheFloor.DiggingV2
{
    /// <summary>
    /// Generates rectangular shaft walls that exactly match the dig area.
    /// Creates four walls (north, south, east, west) from basement floor down to max depth.
    /// Walls are positioned to OVERLAP INTO the dig area to prevent any gaps.
    /// </summary>
    public class RectShaftGenerator : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("Reference to the basement floor transform. If null, uses basementFloorY value.")]
        [SerializeField] private Transform basementFloorRef;

        [Tooltip("Reference to dig area object for getting bounds. If null, uses UndergroundTerrainManager.")]
        [SerializeField] private Transform digAreaRef;

        [Header("Rectangular Shaft")]
        [Tooltip("Depth of the shaft in meters below basement floor.")]
        [SerializeField] private float shaftDepthMeters = 225f;

        [Tooltip("Wall thickness in meters.")]
        [SerializeField] private float wallThickness = 0.4f;

        [Tooltip("CRITICAL: How much walls overlap INTO the dig area. Prevents player falling through gaps.")]
        [SerializeField] private float innerOverlap = 0.5f;

        [Header("Appearance")]
        [Tooltip("Material for the shaft walls. If null, creates a default material.")]
        [SerializeField] private Material shaftWallMaterial;

        [Tooltip("Base color for the shaft walls if no material assigned.")]
        [SerializeField] private Color wallColor = new Color(0.35f, 0.28f, 0.22f);

        [Header("Debug")]
        [SerializeField] private bool enableDebugLogs = true;

        // Runtime state
        private GameObject _shaftRoot;
        private float _shaftTopY;
        private float _shaftBottomY;
        private Bounds _digBounds;
        private bool _isGenerated = false;

        public static RectShaftGenerator Instance { get; private set; }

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
                Debug.LogWarning("[RectShaftGenerator] Multiple instances detected, destroying this one.");
                Destroy(gameObject);
                return;
            }
        }

        private void Start()
        {
            // Delay generation to ensure other managers are initialized
            Invoke(nameof(GenerateShaftWalls), 0.2f);
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>
        /// Generate the rectangular shaft walls.
        /// </summary>
        [ContextMenu("Generate Shaft Walls")]
        public void GenerateShaftWalls()
        {
            if (_isGenerated)
            {
                Debug.Log("[RectShaftGenerator] Walls already generated. Use RegenerateShaftWalls() to rebuild.");
                return;
            }

            // Check if ModularShaftWallManager exists - if so, skip legacy wall generation
            var modularManager = FindObjectOfType<UnderTheFloor.WorldRooms.ModularShaftWallManager>();
            if (modularManager != null && modularManager.enabled)
            {
                Debug.Log("[RectShaftGenerator] ModularShaftWallManager detected - skipping legacy wall generation.");
                _isGenerated = true;
                enabled = false;
                return;
            }

            CalculateShaftDimensions();
            CreateRectangularShaft();
            _isGenerated = true;

            Debug.Log($"[RectShaftGenerator] ╔════════════════════════════════════════════════════════════╗");
            Debug.Log($"[RectShaftGenerator] ║        RECTANGULAR SHAFT GENERATION COMPLETE               ║");
            Debug.Log($"[RectShaftGenerator] ╠════════════════════════════════════════════════════════════╣");
            Debug.Log($"[RectShaftGenerator] ║  Dig Bounds Center:         ({_digBounds.center.x:F1}, {_digBounds.center.z:F1})                     ║");
            Debug.Log($"[RectShaftGenerator] ║  Dig Bounds HalfW/HalfL:    {_digBounds.extents.x:F1} x {_digBounds.extents.z:F1}                      ║");
            Debug.Log($"[RectShaftGenerator] ║  Shaft Top Y (basement):    {_shaftTopY,8:F2}                         ║");
            Debug.Log($"[RectShaftGenerator] ║  Shaft Bottom Y:            {_shaftBottomY,8:F2}                         ║");
            Debug.Log($"[RectShaftGenerator] ║  Total Height:              {(_shaftTopY - _shaftBottomY),8:F2}m                        ║");
            Debug.Log($"[RectShaftGenerator] ║  Wall Thickness:            {wallThickness,8:F2}m                        ║");
            Debug.Log($"[RectShaftGenerator] ║  Inner Overlap:             {innerOverlap,8:F2}m                        ║");
            Debug.Log($"[RectShaftGenerator] ╚════════════════════════════════════════════════════════════╝");
        }

        /// <summary>
        /// Destroy existing walls and regenerate them.
        /// </summary>
        [ContextMenu("Regenerate Shaft Walls")]
        public void RegenerateShaftWalls()
        {
            DestroyShaftWalls();
            _isGenerated = false;
            GenerateShaftWalls();
        }

        /// <summary>
        /// Destroy all generated shaft wall objects.
        /// </summary>
        [ContextMenu("Destroy Shaft Walls")]
        public void DestroyShaftWalls()
        {
            if (_shaftRoot != null)
            {
                if (Application.isPlaying)
                    Destroy(_shaftRoot);
                else
                    DestroyImmediate(_shaftRoot);
                _shaftRoot = null;
            }

            // Also find and destroy any orphaned shaft root
            GameObject existingRoot = GameObject.Find("RectShaftWalls");
            if (existingRoot != null)
            {
                if (Application.isPlaying)
                    Destroy(existingRoot);
                else
                    DestroyImmediate(existingRoot);
            }

            _isGenerated = false;

            if (enableDebugLogs)
                Debug.Log("[RectShaftGenerator] Shaft walls destroyed.");
        }

        /// <summary>
        /// Calculate shaft dimensions from dig area bounds.
        /// </summary>
        private void CalculateShaftDimensions()
        {
            // === Step 1: Get basement floor Y ===
            float basementY = -3.0f;

            if (basementFloorRef != null)
            {
                basementY = basementFloorRef.position.y + (basementFloorRef.localScale.y / 2f);
            }
            else if (DepthManager.Instance != null)
            {
                basementY = DepthManager.Instance.BasementFloorY;
            }
            else
            {
                var terrainManager = UndergroundTerrainManager.Instance ?? FindObjectOfType<UndergroundTerrainManager>();
                if (terrainManager != null)
                {
                    basementY = terrainManager.basementFloorY;
                }
            }

            _shaftTopY = basementY;

            // === Step 2: Get dig area bounds ===
            if (digAreaRef != null)
            {
                // Try BoxCollider first
                var box = digAreaRef.GetComponent<BoxCollider>();
                if (box != null)
                {
                    _digBounds = box.bounds;
                    if (enableDebugLogs)
                        Debug.Log($"[RectShaftGenerator] Got bounds from BoxCollider: center={_digBounds.center}, extents={_digBounds.extents}");
                }
                else
                {
                    // Try MeshRenderer
                    var renderer = digAreaRef.GetComponentInChildren<MeshRenderer>();
                    if (renderer != null)
                    {
                        _digBounds = renderer.bounds;
                        if (enableDebugLogs)
                            Debug.Log($"[RectShaftGenerator] Got bounds from MeshRenderer: center={_digBounds.center}, extents={_digBounds.extents}");
                    }
                    else
                    {
                        // Fallback to transform position with default size
                        _digBounds = new Bounds(digAreaRef.position, new Vector3(12f, 1f, 12f));
                        if (enableDebugLogs)
                            Debug.Log($"[RectShaftGenerator] Using digAreaRef position with default 12x12 size");
                    }
                }
            }
            else
            {
                // === Fallback: Get from UndergroundTerrainManager ===
                var utm = UndergroundTerrainManager.Instance ?? FindObjectOfType<UndergroundTerrainManager>();
                float horizontalExtent = 12f;

                if (utm != null)
                {
                    horizontalExtent = utm.horizontalExtent;
                    shaftDepthMeters = utm.maxDepthMeters + 5f; // Extra margin
                }

                // Dig area is centered at origin, with full size = horizontalExtent
                _digBounds = new Bounds(
                    Vector3.zero,
                    new Vector3(horizontalExtent, 1f, horizontalExtent)
                );

                if (enableDebugLogs)
                    Debug.Log($"[RectShaftGenerator] Using TerrainManager horizontalExtent={horizontalExtent}");
            }

            _shaftBottomY = _shaftTopY - shaftDepthMeters;

            if (enableDebugLogs)
            {
                Debug.Log($"[RectShaftGenerator] ────────────────────────────────────────");
                Debug.Log($"[RectShaftGenerator] Dig bounds: center=({_digBounds.center.x:F2}, {_digBounds.center.z:F2}), halfW={_digBounds.extents.x:F2}, halfL={_digBounds.extents.z:F2}");
                Debug.Log($"[RectShaftGenerator] Shaft: topY={_shaftTopY:F2}, bottomY={_shaftBottomY:F2}");
                Debug.Log($"[RectShaftGenerator] ────────────────────────────────────────");
            }
        }

        /// <summary>
        /// Create the four rectangular wall segments with proper overlap.
        /// CRITICAL: Inner faces of walls must be INSIDE the dig area bounds.
        /// </summary>
        private void CreateRectangularShaft()
        {
            // Create root object at dig center
            _shaftRoot = new GameObject("RectShaftWalls");
            _shaftRoot.transform.position = new Vector3(_digBounds.center.x, _shaftTopY, _digBounds.center.z);
            _shaftRoot.transform.SetParent(transform);

            // Create or get material
            Material mat = shaftWallMaterial ?? CreateDefaultMaterial();

            float shaftHeight = _shaftTopY - _shaftBottomY;
            float halfW = _digBounds.extents.x;
            float halfL = _digBounds.extents.z;
            Vector3 c = _digBounds.center;

            if (enableDebugLogs)
            {
                Debug.Log($"[RectShaftGenerator] Creating walls with:");
                Debug.Log($"[RectShaftGenerator]   Dig bounds: min=({_digBounds.min.x:F2}, {_digBounds.min.z:F2}), max=({_digBounds.max.x:F2}, {_digBounds.max.z:F2})");
                Debug.Log($"[RectShaftGenerator]   innerOverlap={innerOverlap:F2}, wallThickness={wallThickness:F2}");
            }

            // ═══════════════════════════════════════════════════════════════════
            // NORTH WALL (+Z side)
            // Inner face should be at: digBounds.max.z - innerOverlap
            // Wall center Z = innerFace + wallThickness/2
            // ═══════════════════════════════════════════════════════════════════
            float northInnerZ = _digBounds.max.z - innerOverlap;
            float northCenterZ = northInnerZ + wallThickness * 0.5f;
            Vector3 northPos = new Vector3(c.x, _shaftTopY - shaftHeight * 0.5f, northCenterZ);
            // Width extends beyond dig area on both sides to cover corners
            float northSouthLength = 2f * halfW + wallThickness * 2f + innerOverlap * 2f;

            CreateWall("ShaftWall_North", northPos,
                new Vector3(northSouthLength, shaftHeight, wallThickness), mat);

            // ═══════════════════════════════════════════════════════════════════
            // SOUTH WALL (-Z side)
            // Inner face should be at: digBounds.min.z + innerOverlap
            // Wall center Z = innerFace - wallThickness/2
            // ═══════════════════════════════════════════════════════════════════
            float southInnerZ = _digBounds.min.z + innerOverlap;
            float southCenterZ = southInnerZ - wallThickness * 0.5f;
            Vector3 southPos = new Vector3(c.x, _shaftTopY - shaftHeight * 0.5f, southCenterZ);

            CreateWall("ShaftWall_South", southPos,
                new Vector3(northSouthLength, shaftHeight, wallThickness), mat);

            // ═══════════════════════════════════════════════════════════════════
            // EAST WALL (+X side)
            // Inner face should be at: digBounds.max.x - innerOverlap
            // Wall center X = innerFace + wallThickness/2
            // ═══════════════════════════════════════════════════════════════════
            float eastInnerX = _digBounds.max.x - innerOverlap;
            float eastCenterX = eastInnerX + wallThickness * 0.5f;
            Vector3 eastPos = new Vector3(eastCenterX, _shaftTopY - shaftHeight * 0.5f, c.z);
            // Length extends beyond dig area to cover corners
            float eastWestLength = 2f * halfL + wallThickness * 2f + innerOverlap * 2f;

            CreateWall("ShaftWall_East", eastPos,
                new Vector3(wallThickness, shaftHeight, eastWestLength), mat);

            // ═══════════════════════════════════════════════════════════════════
            // WEST WALL (-X side)
            // Inner face should be at: digBounds.min.x + innerOverlap
            // Wall center X = innerFace - wallThickness/2
            // ═══════════════════════════════════════════════════════════════════
            float westInnerX = _digBounds.min.x + innerOverlap;
            float westCenterX = westInnerX - wallThickness * 0.5f;
            Vector3 westPos = new Vector3(westCenterX, _shaftTopY - shaftHeight * 0.5f, c.z);

            CreateWall("ShaftWall_West", westPos,
                new Vector3(wallThickness, shaftHeight, eastWestLength), mat);

            // ═══════════════════════════════════════════════════════════════════
            // FLOOR at bottom (bedrock)
            // ═══════════════════════════════════════════════════════════════════
            CreateFloor(mat, shaftHeight);

            if (enableDebugLogs)
            {
                Debug.Log($"[RectShaftGenerator] Created 4 walls + floor");
                Debug.Log($"[RectShaftGenerator]   North wall inner face at Z={northInnerZ:F2} (dig max.z={_digBounds.max.z:F2})");
                Debug.Log($"[RectShaftGenerator]   South wall inner face at Z={southInnerZ:F2} (dig min.z={_digBounds.min.z:F2})");
                Debug.Log($"[RectShaftGenerator]   East wall inner face at X={eastInnerX:F2} (dig max.x={_digBounds.max.x:F2})");
                Debug.Log($"[RectShaftGenerator]   West wall inner face at X={westInnerX:F2} (dig min.x={_digBounds.min.x:F2})");
            }
        }

        /// <summary>
        /// Create a single wall segment.
        /// </summary>
        private void CreateWall(string name, Vector3 worldPos, Vector3 scale, Material mat)
        {
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = name;
            wall.transform.SetParent(_shaftRoot.transform, true);
            wall.transform.position = worldPos;
            wall.transform.localScale = scale;
            wall.layer = LayerMask.NameToLayer("Default"); // Not diggable

            // Apply material
            Renderer renderer = wall.GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.material = mat;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided;
            }

            // Ensure collider is solid
            BoxCollider collider = wall.GetComponent<BoxCollider>();
            if (collider != null)
            {
                collider.isTrigger = false;
            }

            if (enableDebugLogs)
                Debug.Log($"[RectShaftGenerator] Created {name} at {worldPos}, scale {scale}");
        }

        /// <summary>
        /// Create the floor at the bottom of the shaft (bedrock).
        /// </summary>
        private void CreateFloor(Material mat, float shaftHeight)
        {
            // Floor slightly larger than dig area to ensure no gaps
            float floorW = _digBounds.size.x + innerOverlap * 2f;
            float floorL = _digBounds.size.z + innerOverlap * 2f;

            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "ShaftFloor_Bedrock";
            floor.transform.SetParent(_shaftRoot.transform, true);
            floor.transform.position = new Vector3(_digBounds.center.x, _shaftBottomY - 0.25f, _digBounds.center.z);
            floor.transform.localScale = new Vector3(floorW, 0.5f, floorL);
            floor.layer = LayerMask.NameToLayer("Default");

            // Apply darker material for bedrock
            Renderer renderer = floor.GetComponent<Renderer>();
            if (renderer != null)
            {
                Material bedrockMat = new Material(mat);
                bedrockMat.color = new Color(0.15f, 0.12f, 0.10f);
                renderer.material = bedrockMat;
            }
        }

        /// <summary>
        /// Create a default material for the shaft walls.
        /// </summary>
        private Material CreateDefaultMaterial()
        {
            var utm = UndergroundTerrainManager.Instance ?? FindObjectOfType<UndergroundTerrainManager>();
            if (utm != null && utm.terrainMaterial != null)
            {
                // Match terrain material but slightly darker
                Material mat = new Material(utm.terrainMaterial);
                mat.name = "RectShaftWallMaterial";
                mat.color = new Color(
                    mat.color.r * 0.8f,
                    mat.color.g * 0.8f,
                    mat.color.b * 0.8f
                );
                return mat;
            }

            // Create default material
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            Material defaultMat = new Material(shader);
            defaultMat.name = "RectShaftWallMaterial";
            defaultMat.color = wallColor;
            defaultMat.SetFloat("_Smoothness", 0.1f);

            return defaultMat;
        }

        // Public properties
        public bool IsGenerated => _isGenerated;
        public float ShaftTopY => _shaftTopY;
        public float ShaftBottomY => _shaftBottomY;
        public Bounds DigBounds => _digBounds;

        private void OnDrawGizmosSelected()
        {
            // Draw shaft preview in editor
            float topY = -3.0f;
            if (basementFloorRef != null)
                topY = basementFloorRef.position.y + (basementFloorRef.localScale.y / 2f);
            else if (DepthManager.Instance != null)
                topY = DepthManager.Instance.BasementFloorY;

            float bottomY = topY - shaftDepthMeters;

            // Get dig bounds
            Bounds bounds;
            if (digAreaRef != null)
            {
                var box = digAreaRef.GetComponent<BoxCollider>();
                if (box != null)
                    bounds = box.bounds;
                else
                {
                    var rend = digAreaRef.GetComponentInChildren<MeshRenderer>();
                    bounds = rend != null ? rend.bounds : new Bounds(digAreaRef.position, new Vector3(12f, 1f, 12f));
                }
            }
            else
            {
                var utm = FindObjectOfType<UndergroundTerrainManager>();
                float ext = utm != null ? utm.horizontalExtent : 12f;
                bounds = new Bounds(Vector3.zero, new Vector3(ext, 1f, ext));
            }

            // Draw dig area rectangle - GREEN (outer boundary)
            Gizmos.color = Color.green;
            DrawGizmoRect(new Vector3(bounds.center.x, topY, bounds.center.z), bounds.size.x, bounds.size.z);

            // Draw wall inner face rectangle - YELLOW (where walls touch dig area)
            Gizmos.color = Color.yellow;
            float innerW = bounds.size.x - innerOverlap * 2f;
            float innerL = bounds.size.z - innerOverlap * 2f;
            DrawGizmoRect(new Vector3(bounds.center.x, topY, bounds.center.z), innerW, innerL);

            // Draw bottom - RED
            Gizmos.color = Color.red;
            DrawGizmoRect(new Vector3(bounds.center.x, bottomY, bounds.center.z), innerW, innerL);

            // Draw vertical lines at corners
            Gizmos.color = new Color(1f, 0.5f, 0f, 0.7f);
            float hw = innerW / 2f;
            float hl = innerL / 2f;
            Gizmos.DrawLine(new Vector3(bounds.center.x - hw, topY, bounds.center.z - hl),
                           new Vector3(bounds.center.x - hw, bottomY, bounds.center.z - hl));
            Gizmos.DrawLine(new Vector3(bounds.center.x + hw, topY, bounds.center.z - hl),
                           new Vector3(bounds.center.x + hw, bottomY, bounds.center.z - hl));
            Gizmos.DrawLine(new Vector3(bounds.center.x - hw, topY, bounds.center.z + hl),
                           new Vector3(bounds.center.x - hw, bottomY, bounds.center.z + hl));
            Gizmos.DrawLine(new Vector3(bounds.center.x + hw, topY, bounds.center.z + hl),
                           new Vector3(bounds.center.x + hw, bottomY, bounds.center.z + hl));
        }

        private void DrawGizmoRect(Vector3 center, float width, float length)
        {
            float hw = width / 2f;
            float hl = length / 2f;

            Vector3 p1 = new Vector3(center.x - hw, center.y, center.z - hl);
            Vector3 p2 = new Vector3(center.x + hw, center.y, center.z - hl);
            Vector3 p3 = new Vector3(center.x + hw, center.y, center.z + hl);
            Vector3 p4 = new Vector3(center.x - hw, center.y, center.z + hl);

            Gizmos.DrawLine(p1, p2);
            Gizmos.DrawLine(p2, p3);
            Gizmos.DrawLine(p3, p4);
            Gizmos.DrawLine(p4, p1);
        }
    }
}

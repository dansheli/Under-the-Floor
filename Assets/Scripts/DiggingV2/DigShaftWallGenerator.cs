using UnityEngine;

namespace UnderTheFloor.DiggingV2
{
    /// <summary>
    /// Generates visible cylindrical shaft walls from the basement floor down through the full dig depth.
    /// The walls slightly overlap the dig area to prevent any gaps where the player could fall through.
    /// </summary>
    public class DigShaftWallGenerator : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("Reference to the basement floor object. If null, will use DepthManager.BasementFloorY.")]
        [SerializeField] private Transform basementFloorRef;

        [Tooltip("Reference to the center of the dig area. If null, assumes (0,0,0).")]
        [SerializeField] private Transform digAreaCenterRef;

        [Header("Shaft Dimensions")]
        [Tooltip("Inner radius of the shaft walls (where player collision starts). Set to slightly LESS than dig area to overlap.")]
        [SerializeField] private float shaftInnerRadius = 5.9f;

        [Tooltip("Outer radius of the shaft walls (visual thickness).")]
        [SerializeField] private float shaftOuterRadius = 6.5f;

        [Tooltip("Maximum depth of the shaft in meters below basement floor.")]
        [SerializeField] private float shaftBottomDepthMeters = 225f;

        [Tooltip("How much the shaft inner radius overlaps into the dig area (negative = inside dig area).")]
        [SerializeField] private float overlapIntoDigArea = 0.2f;

        [Header("Wall Segments")]
        [Tooltip("Number of wall segments around the cylinder (more = smoother).")]
        [Range(12, 48)]
        [SerializeField] private int wallSegments = 24;

        [Tooltip("Wall thickness (outer - inner).")]
        [SerializeField] private float wallThickness = 0.6f;

        [Header("Appearance")]
        [Tooltip("Material for the shaft walls. If null, creates a default brown material.")]
        [SerializeField] private Material shaftMaterial;

        [Tooltip("Base color for the shaft walls if no material assigned.")]
        [SerializeField] private Color wallColor = new Color(0.35f, 0.25f, 0.18f);

        [Header("Debug")]
        [Tooltip("Enable detailed shaft generation logs in console. Disable for cleaner output.")]
        [SerializeField] private bool enableDebugLogs = false;

        // Runtime state
        private GameObject _shaftRoot;
        private float _shaftTopY;
        private float _shaftBottomY;
        private Vector3 _shaftCenter;
        private float _actualInnerRadius;
        private float _actualOuterRadius;
        private bool _isGenerated = false;

        public static DigShaftWallGenerator Instance { get; private set; }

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
                Debug.LogWarning("[DigShaftWallGenerator] Multiple instances detected, destroying this one.");
                Destroy(gameObject);
                return;
            }
        }

        private void Start()
        {
            // Delay generation slightly to ensure other managers are initialized
            Invoke(nameof(GenerateShaftWalls), 0.15f);
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>
        /// Generate the visible shaft walls from basement floor down to terrain bottom.
        /// </summary>
        [ContextMenu("Generate Shaft Walls")]
        public void GenerateShaftWalls()
        {
            if (_isGenerated)
            {
                if (enableDebugLogs)
                    Debug.Log("[DigShaftWallGenerator] Walls already generated. Use RegenerateShaftWalls() to rebuild.");
                return;
            }

            // Check if ModularShaftWallManager exists - if so, skip cylindrical wall generation
            var modularManager = FindObjectOfType<UnderTheFloor.WorldRooms.ModularShaftWallManager>();
            if (modularManager != null && modularManager.enabled)
            {
                Debug.Log("[DigShaftWallGenerator] ModularShaftWallManager detected - skipping cylindrical wall generation.");
                _isGenerated = true;
                enabled = false;
                return;
            }

            CalculateShaftDimensions();
            CreateShaftGeometry();
            _isGenerated = true;

            if (enableDebugLogs)
            {
                Debug.Log($"[DigShaftWallGenerator] ╔═══════════════════════════════════════════════════════════╗");
                Debug.Log($"[DigShaftWallGenerator] ║           SHAFT WALL GENERATION COMPLETE                  ║");
                Debug.Log($"[DigShaftWallGenerator] ╠═══════════════════════════════════════════════════════════╣");
                Debug.Log($"[DigShaftWallGenerator] ║  Shaft Center:                ({_shaftCenter.x:F1}, {_shaftCenter.z:F1})                  ║");
                Debug.Log($"[DigShaftWallGenerator] ║  Shaft Top Y (basement):      {_shaftTopY,8:F2}                      ║");
                Debug.Log($"[DigShaftWallGenerator] ║  Shaft Bottom Y:              {_shaftBottomY,8:F2}                      ║");
                Debug.Log($"[DigShaftWallGenerator] ║  Total Height:                {(_shaftTopY - _shaftBottomY),8:F2}m                     ║");
                Debug.Log($"[DigShaftWallGenerator] ║  Inner Radius (collision):    {_actualInnerRadius,8:F2}m                     ║");
                Debug.Log($"[DigShaftWallGenerator] ║  Outer Radius (visual):       {_actualOuterRadius,8:F2}m                     ║");
                Debug.Log($"[DigShaftWallGenerator] ║  Wall Segments:               {wallSegments,8}                       ║");
                Debug.Log($"[DigShaftWallGenerator] ║  Overlap into dig area:       {overlapIntoDigArea,8:F2}m                     ║");
                Debug.Log($"[DigShaftWallGenerator] ╚═══════════════════════════════════════════════════════════╝");
            }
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
            GameObject existingRoot = GameObject.Find("DigShaftWalls");
            if (existingRoot != null)
            {
                if (Application.isPlaying)
                    Destroy(existingRoot);
                else
                    DestroyImmediate(existingRoot);
            }

            _isGenerated = false;

            if (enableDebugLogs)
                Debug.Log("[DigShaftWallGenerator] Shaft walls destroyed.");
        }

        /// <summary>
        /// Calculate shaft dimensions from terrain manager and depth settings.
        /// </summary>
        private void CalculateShaftDimensions()
        {
            // Get basement floor Y
            float basementY = -3.0f; // Default

            if (basementFloorRef != null)
            {
                basementY = basementFloorRef.position.y + (basementFloorRef.localScale.y / 2f);
                if (enableDebugLogs)
                    Debug.Log($"[DigShaftWallGenerator] Using basementFloorRef top Y: {basementY:F2}");
            }
            else if (DepthManager.Instance != null)
            {
                basementY = DepthManager.Instance.BasementFloorY;
                if (enableDebugLogs)
                    Debug.Log($"[DigShaftWallGenerator] Using DepthManager.BasementFloorY: {basementY:F2}");
            }
            else
            {
                var terrainManager = UndergroundTerrainManager.Instance ?? FindObjectOfType<UndergroundTerrainManager>();
                if (terrainManager != null)
                {
                    basementY = terrainManager.basementFloorY;
                    if (enableDebugLogs)
                        Debug.Log($"[DigShaftWallGenerator] Using TerrainManager.basementFloorY: {basementY:F2}");
                }
            }

            // Get shaft center
            if (digAreaCenterRef != null)
            {
                _shaftCenter = new Vector3(digAreaCenterRef.position.x, 0, digAreaCenterRef.position.z);
            }
            else
            {
                _shaftCenter = Vector3.zero;
            }

            // Get dig area radius and calculate shaft radii
            float digAreaRadius = 6f; // Default
            float maxDepth = shaftBottomDepthMeters;

            var utm = UndergroundTerrainManager.Instance ?? FindObjectOfType<UndergroundTerrainManager>();
            if (utm != null)
            {
                digAreaRadius = utm.horizontalExtent / 2f;
                maxDepth = utm.maxDepthMeters + 5f; // Extra margin at bottom

                if (enableDebugLogs)
                {
                    Debug.Log($"[DigShaftWallGenerator] TerrainManager dig area radius: {digAreaRadius:F2}");
                    Debug.Log($"[DigShaftWallGenerator] TerrainManager max depth: {utm.maxDepthMeters:F2}");
                }
            }

            // CRITICAL: Inner radius must be INSIDE the dig area to prevent gaps
            // Player collision happens at inner radius, so it must be < dig area radius
            _actualInnerRadius = digAreaRadius - overlapIntoDigArea;
            _actualOuterRadius = _actualInnerRadius + wallThickness;

            // Update serialized values for inspector visibility
            shaftInnerRadius = _actualInnerRadius;
            shaftOuterRadius = _actualOuterRadius;

            // Calculate vertical positions
            _shaftTopY = basementY;
            _shaftBottomY = basementY - maxDepth;

        }

        /// <summary>
        /// Create the actual shaft wall geometry.
        /// Uses thick wall segments positioned so inner face overlaps dig area.
        /// </summary>
        private void CreateShaftGeometry()
        {
            // Create root object
            _shaftRoot = new GameObject("DigShaftWalls");
            _shaftRoot.transform.position = new Vector3(_shaftCenter.x, _shaftTopY, _shaftCenter.z);
            _shaftRoot.transform.SetParent(transform);

            // Create or get material
            Material mat = shaftMaterial ?? CreateDefaultMaterial();

            float shaftHeight = _shaftTopY - _shaftBottomY;
            float angleStep = 360f / wallSegments;

            // Use the midpoint radius for positioning wall segments
            float midRadius = (_actualInnerRadius + _actualOuterRadius) / 2f;
            float thickness = _actualOuterRadius - _actualInnerRadius;

            if (enableDebugLogs)
                Debug.Log($"[DigShaftWallGenerator] Creating {wallSegments} wall segments, height={shaftHeight:F2}m, midRadius={midRadius:F2}");

            // Generate wall segments in a circle
            for (int i = 0; i < wallSegments; i++)
            {
                float angle1 = i * angleStep * Mathf.Deg2Rad;
                float angle2 = (i + 1) * angleStep * Mathf.Deg2Rad;
                float midAngle = (angle1 + angle2) / 2f;

                // Position at midpoint of arc, at mid-radius
                Vector3 midpoint = new Vector3(
                    Mathf.Cos(midAngle) * midRadius,
                    0,
                    Mathf.Sin(midAngle) * midRadius
                );

                // Calculate segment width (chord length at mid-radius)
                // Add overlap factor to ensure no gaps between segments
                float segmentWidth = 2f * midRadius * Mathf.Sin(angleStep * Mathf.Deg2Rad / 2f);
                float overlapWidth = segmentWidth * 1.1f; // 10% overlap between segments

                // Create wall segment
                GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.name = $"ShaftWallSegment_{i}";
                wall.transform.SetParent(_shaftRoot.transform);
                wall.layer = LayerMask.NameToLayer("Default"); // Not diggable

                // Position: center at midpoint, vertically centered
                wall.transform.localPosition = new Vector3(
                    midpoint.x,
                    -shaftHeight / 2f,
                    midpoint.z
                );

                // Scale: width (tangent), height, thickness (radial)
                wall.transform.localScale = new Vector3(
                    overlapWidth,
                    shaftHeight,
                    thickness
                );

                // Rotate to face center (perpendicular to radius)
                float facingAngle = Mathf.Atan2(midpoint.z, midpoint.x) * Mathf.Rad2Deg;
                wall.transform.localRotation = Quaternion.Euler(0, -facingAngle + 90f, 0);

                // Apply material
                Renderer renderer = wall.GetComponent<Renderer>();
                if (renderer != null)
                {
                    renderer.material = mat;
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided;
                }

                // Ensure collider - BoxCollider is auto-created by CreatePrimitive
                BoxCollider collider = wall.GetComponent<BoxCollider>();
                if (collider != null)
                {
                    collider.isTrigger = false;
                }
            }

            // Create shaft floor at bottom (bedrock visual)
            CreateShaftFloor(mat, shaftHeight);

            if (enableDebugLogs)
                Debug.Log($"[DigShaftWallGenerator] Created {wallSegments} wall segments + floor");
        }

        /// <summary>
        /// Create a floor at the bottom of the shaft (bedrock).
        /// </summary>
        private void CreateShaftFloor(Material mat, float shaftHeight)
        {
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            floor.name = "ShaftFloor_Bedrock";
            floor.transform.SetParent(_shaftRoot.transform);
            floor.layer = LayerMask.NameToLayer("Default");

            // Position at bottom of shaft
            floor.transform.localPosition = new Vector3(0, -shaftHeight - 0.25f, 0);
            floor.transform.localScale = new Vector3(_actualInnerRadius * 2f, 0.5f, _actualInnerRadius * 2f);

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
                mat.name = "ShaftWallMaterial";
                mat.color = new Color(
                    mat.color.r * 0.85f,
                    mat.color.g * 0.85f,
                    mat.color.b * 0.85f
                );
                return mat;
            }

            // Create default material
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            Material defaultMat = new Material(shader);
            defaultMat.name = "ShaftWallMaterial";
            defaultMat.color = wallColor;
            defaultMat.SetFloat("_Smoothness", 0.1f);

            return defaultMat;
        }

        /// <summary>
        /// Update the shaft radius dynamically.
        /// </summary>
        public void SetShaftRadius(float innerRadius, float outerRadius)
        {
            shaftInnerRadius = innerRadius;
            shaftOuterRadius = outerRadius;
            if (_isGenerated)
            {
                RegenerateShaftWalls();
            }
        }

        // Public properties
        public bool IsGenerated => _isGenerated;
        public float ShaftTopY => _shaftTopY;
        public float ShaftBottomY => _shaftBottomY;
        public float InnerRadius => _actualInnerRadius;
        public float OuterRadius => _actualOuterRadius;

        private void OnDrawGizmosSelected()
        {
            // Draw shaft preview in editor
            float topY = -3.0f;
            if (basementFloorRef != null)
                topY = basementFloorRef.position.y + (basementFloorRef.localScale.y / 2f);
            else if (DepthManager.Instance != null)
                topY = DepthManager.Instance.BasementFloorY;

            float bottomY = topY - shaftBottomDepthMeters;
            Vector3 center = digAreaCenterRef != null
                ? new Vector3(digAreaCenterRef.position.x, 0, digAreaCenterRef.position.z)
                : Vector3.zero;

            // Draw inner radius (collision boundary) - RED
            Gizmos.color = Color.red;
            DrawGizmoCircle(new Vector3(center.x, topY, center.z), shaftInnerRadius, 32);
            DrawGizmoCircle(new Vector3(center.x, bottomY, center.z), shaftInnerRadius, 32);

            // Draw outer radius (visual boundary) - YELLOW
            Gizmos.color = Color.yellow;
            DrawGizmoCircle(new Vector3(center.x, topY, center.z), shaftOuterRadius, 32);
            DrawGizmoCircle(new Vector3(center.x, bottomY, center.z), shaftOuterRadius, 32);

            // Draw vertical lines at inner radius
            Gizmos.color = new Color(1f, 0.5f, 0f, 0.7f);
            int vertLines = 8;
            for (int i = 0; i < vertLines; i++)
            {
                float angle = i * (360f / vertLines) * Mathf.Deg2Rad;
                Vector3 offset = new Vector3(Mathf.Cos(angle) * shaftInnerRadius, 0, Mathf.Sin(angle) * shaftInnerRadius);
                Gizmos.DrawLine(
                    new Vector3(center.x, topY, center.z) + offset,
                    new Vector3(center.x, bottomY, center.z) + offset
                );
            }

            // Draw labels
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(new Vector3(center.x, topY, center.z), 0.3f);
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(new Vector3(center.x, bottomY, center.z), 0.3f);
        }

        private void DrawGizmoCircle(Vector3 center, float radius, int segments)
        {
            float angleStep = 360f / segments;
            for (int i = 0; i < segments; i++)
            {
                float angle1 = i * angleStep * Mathf.Deg2Rad;
                float angle2 = (i + 1) * angleStep * Mathf.Deg2Rad;

                Vector3 p1 = center + new Vector3(Mathf.Cos(angle1) * radius, 0, Mathf.Sin(angle1) * radius);
                Vector3 p2 = center + new Vector3(Mathf.Cos(angle2) * radius, 0, Mathf.Sin(angle2) * radius);

                Gizmos.DrawLine(p1, p2);
            }
        }
    }
}

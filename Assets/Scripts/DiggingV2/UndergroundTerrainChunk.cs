using UnityEngine;

namespace UnderTheFloor.DiggingV2
{
    /// <summary>
    /// Manages a single chunk of underground terrain mesh.
    /// Uses async mesh generation to prevent game freezing.
    /// </summary>
    [RequireComponent(typeof(MeshFilter))]
    [RequireComponent(typeof(MeshRenderer))]
    [RequireComponent(typeof(MeshCollider))]
    public class UndergroundTerrainChunk : MonoBehaviour
    {
        [Header("Mesh Generation")]
        [Tooltip("Iso level for marching cubes surface.")]
        [Range(0.1f, 0.9f)]
        public float isoLevel = 0.5f;

        [Tooltip("Use smooth normals for better lighting.")]
        public bool useSmoothNormals = true;

        [Header("Performance")]
        [Tooltip("Delay before regenerating mesh after dig (debounce). Lower = more responsive but more CPU usage.")]
        [Range(0.01f, 1f)]
        public float meshRegenerationDelay = 0.05f;

        [Tooltip("Use async mesh generation to prevent freezing. Disable for instant visual updates with micro-stutters.")]
        public bool useAsyncGeneration = false;

        [Header("Debug")]
        public bool enableDebugLogs = false;

        private MeshFilter meshFilter;
        private MeshRenderer meshRenderer;
        private MeshCollider meshCollider;
        private VoxelGrid3D voxelGrid;
        private bool isInitialized = false;

        // Debounce system for mesh regeneration
        private bool meshDirty = false;
        private float lastDirtyTime = 0f;

        // Async generation tracking
        private bool isGeneratingMesh = false;

        private void Awake()
        {
            EnsureComponents();
        }

        private void Update()
        {
            // Debounced mesh regeneration - only regenerate after delay with no new digs
            // Skip if already generating (async in progress)
            if (meshDirty && !isGeneratingMesh && Time.time - lastDirtyTime >= meshRegenerationDelay)
            {
                meshDirty = false;

                if (useAsyncGeneration && Application.isPlaying)
                {
                    RegenerateMeshAsync();
                }
                else
                {
                    RegenerateMeshImmediate();
                }
            }
        }

        /// <summary>
        /// Mark mesh as dirty - will regenerate after delay (debounced).
        /// </summary>
        public void MarkDirty()
        {
            meshDirty = true;
            lastDirtyTime = Time.time;
        }

        private void EnsureComponents()
        {
            if (meshFilter == null)
                meshFilter = GetComponent<MeshFilter>();
            if (meshRenderer == null)
                meshRenderer = GetComponent<MeshRenderer>();
            if (meshCollider == null)
                meshCollider = GetComponent<MeshCollider>();
        }

        /// <summary>
        /// Initialize this chunk with a voxel grid reference.
        /// </summary>
        public void Initialize(VoxelGrid3D grid)
        {
            EnsureComponents();
            voxelGrid = grid;
            isInitialized = true;

            if (enableDebugLogs)
                Debug.Log($"[TerrainChunk] Initialized with grid {grid.sizeX}x{grid.sizeY}x{grid.sizeZ}");

            // Generate initial mesh immediately (not debounced)
            RegenerateMeshImmediate();
        }

        /// <summary>
        /// Set the voxel grid reference without regenerating mesh.
        /// Used when reusing a chunk built in Edit mode at runtime.
        /// </summary>
        public void SetVoxelGridReference(VoxelGrid3D grid)
        {
            EnsureComponents();
            voxelGrid = grid;
            isInitialized = true;

            Debug.Log($"[TerrainChunk] Voxel grid reference set (mesh preserved from Edit mode)");
        }

        /// <summary>
        /// Get the hash code of the voxel grid (for debugging reference checks).
        /// </summary>
        public int GetVoxelGridHashCode()
        {
            return voxelGrid != null ? voxelGrid.GetHashCode() : 0;
        }

        /// <summary>
        /// Mark mesh for regeneration (debounced - will regenerate after delay).
        /// Use this for dig operations to avoid performance issues.
        /// </summary>
        public void RegenerateMesh()
        {
            MarkDirty();
        }

        /// <summary>
        /// Immediately regenerate the mesh from current voxel data (BLOCKING).
        /// Use sparingly - this blocks the main thread! Prefer RegenerateMesh() for debounced async updates.
        /// </summary>
        public void RegenerateMeshImmediate()
        {
            if (enableDebugLogs)
                Debug.Log($"[TerrainChunk] RegenerateMeshImmediate called. isInitialized={isInitialized}, voxelGrid={(voxelGrid != null ? "valid" : "NULL")}");

            if (!isInitialized || voxelGrid == null)
            {
                Debug.LogWarning("[TerrainChunk] Cannot regenerate mesh - not initialized!");
                return;
            }

            // Generate new mesh (synchronous - will block!)
            Mesh newMesh = MarchingCubesGenerator.GenerateMesh(voxelGrid, isoLevel, useSmoothNormals);
            newMesh.name = "UndergroundTerrainMesh";

            ApplyMesh(newMesh);

            if (enableDebugLogs)
                Debug.Log($"[TerrainChunk] Regenerated mesh (sync): {newMesh.vertexCount} vertices, {newMesh.triangles.Length / 3} triangles");
        }

        /// <summary>
        /// Regenerate mesh asynchronously over multiple frames (NON-BLOCKING).
        /// Prevents game freezing during digging.
        /// </summary>
        public void RegenerateMeshAsync()
        {
            if (!isInitialized || voxelGrid == null)
            {
                Debug.LogWarning("[TerrainChunk] Cannot regenerate mesh - not initialized!");
                return;
            }

            if (isGeneratingMesh)
            {
                // Already generating - mark dirty so it regenerates again when done
                meshDirty = true;
                return;
            }

            isGeneratingMesh = true;

            if (enableDebugLogs)
                Debug.Log($"[TerrainChunk] Starting async mesh generation...");

            // Use async generator
            AsyncMarchingCubesGenerator.Instance.GenerateMeshAsync(
                voxelGrid,
                isoLevel,
                useSmoothNormals,
                OnAsyncMeshComplete
            );
        }

        private void OnAsyncMeshComplete(Mesh newMesh)
        {
            isGeneratingMesh = false;

            if (newMesh == null)
            {
                Debug.LogWarning("[TerrainChunk] Async mesh generation returned null!");
                return;
            }

            newMesh.name = "UndergroundTerrainMesh";
            ApplyMesh(newMesh);

            if (enableDebugLogs)
                Debug.Log($"[TerrainChunk] Regenerated mesh (async): {newMesh.vertexCount} vertices, {newMesh.triangles.Length / 3} triangles");

            // If marked dirty while generating, regenerate again
            if (meshDirty)
            {
                meshDirty = false;
                RegenerateMeshAsync();
            }
        }

        private void ApplyMesh(Mesh newMesh)
        {
            // Destroy old mesh to prevent memory leak
            if (meshFilter.sharedMesh != null)
            {
                if (Application.isPlaying)
                    Destroy(meshFilter.sharedMesh);
                else
                    DestroyImmediate(meshFilter.sharedMesh);
            }

            // Assign to filter
            meshFilter.sharedMesh = newMesh;

            // Update collider
            meshCollider.sharedMesh = null; // Clear first to force refresh
            meshCollider.sharedMesh = newMesh;
        }

        /// <summary>
        /// Set the material for this chunk.
        /// </summary>
        public void SetMaterial(Material material)
        {
            EnsureComponents();
            if (meshRenderer != null)
            {
                meshRenderer.sharedMaterial = material;
                Debug.Log($"[TerrainChunk] Set material: {(material ? material.name : "NULL")} on renderer");
            }
            else
            {
                Debug.LogWarning("[TerrainChunk] SetMaterial failed - MeshRenderer is null!");
            }
        }

        /// <summary>
        /// Get the current mesh vertex count.
        /// </summary>
        public int GetVertexCount()
        {
            return meshFilter != null && meshFilter.sharedMesh != null
                ? meshFilter.sharedMesh.vertexCount
                : 0;
        }

        /// <summary>
        /// Get the current mesh triangle count.
        /// </summary>
        public int GetTriangleCount()
        {
            return meshFilter != null && meshFilter.sharedMesh != null
                ? meshFilter.sharedMesh.triangles.Length / 3
                : 0;
        }

        private void OnDestroy()
        {
            // Clean up mesh
            if (meshFilter != null && meshFilter.sharedMesh != null)
            {
                if (Application.isPlaying)
                    Destroy(meshFilter.sharedMesh);
                else
                    DestroyImmediate(meshFilter.sharedMesh);
            }
        }
    }
}

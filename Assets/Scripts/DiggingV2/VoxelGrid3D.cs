using UnityEngine;

namespace UnderTheFloor.DiggingV2
{
    /// <summary>
    /// 3D voxel grid storing density values for underground terrain.
    /// Density: 0 = empty/air, 1 = solid
    /// </summary>
    [System.Serializable]
    public class VoxelGrid3D
    {
        /// <summary>Grid dimensions.</summary>
        public int sizeX, sizeY, sizeZ;

        /// <summary>Size of each voxel in world units (meters).</summary>
        public float voxelSize;

        /// <summary>World position of the grid origin (bottom-south-west corner).</summary>
        public Vector3 originWorld;

        /// <summary>Density data [x, y, z]. Range 0-1.</summary>
        private float[,,] densities;

        /// <summary>Enable debug logging.</summary>
        public bool debugLogging = false;

        /// <summary>Number of voxel layers at bottom that are indestructible bedrock.</summary>
        private int bedrockLayerThickness = 8;

        /// <summary>Number of voxel layers at horizontal edges that are boundary walls.</summary>
        private int boundaryWallThickness = 4;

        /// <summary>
        /// Initialize the grid with the given dimensions.
        /// </summary>
        public void Initialize(int sizeX, int sizeY, int sizeZ, float voxelSize, Vector3 originWorld)
        {
            this.sizeX = sizeX;
            this.sizeY = sizeY;
            this.sizeZ = sizeZ;
            this.voxelSize = voxelSize;
            this.originWorld = originWorld;

            densities = new float[sizeX, sizeY, sizeZ];

            // Initialize all voxels as solid (1.0)
            for (int x = 0; x < sizeX; x++)
            {
                for (int y = 0; y < sizeY; y++)
                {
                    for (int z = 0; z < sizeZ; z++)
                    {
                        densities[x, y, z] = 1f;
                    }
                }
            }

            if (debugLogging)
                Debug.Log($"[VoxelGrid3D] Initialized {sizeX}x{sizeY}x{sizeZ} grid, voxelSize={voxelSize}, origin={originWorld}");
        }

        /// <summary>
        /// Configure bedrock and boundary wall thickness.
        /// Must be called after Initialize() and before CreateTopSurface().
        /// </summary>
        public void SetBedrockConfig(int bedrockLayers, int boundaryLayers)
        {
            bedrockLayerThickness = Mathf.Max(2, bedrockLayers);
            boundaryWallThickness = Mathf.Max(0, boundaryLayers); // Allow 0 for modular wall system

            if (debugLogging)
                Debug.Log($"[VoxelGrid3D] Bedrock config: bottom={bedrockLayerThickness} layers, walls={boundaryWallThickness} layers");
        }

        /// <summary>
        /// Check if a voxel coordinate is in a protected zone (bedrock or boundary wall).
        /// Protected zones cannot be dug.
        /// </summary>
        public bool IsInProtectedZone(int x, int y, int z)
        {
            // Bedrock at bottom
            if (y < bedrockLayerThickness)
                return true;

            // Boundary walls at horizontal edges
            if (x < boundaryWallThickness || x >= sizeX - boundaryWallThickness)
                return true;
            if (z < boundaryWallThickness || z >= sizeZ - boundaryWallThickness)
                return true;

            return false;
        }

        /// <summary>
        /// Check if a world position is in a protected zone.
        /// </summary>
        public bool IsInProtectedZoneWorld(Vector3 worldPos)
        {
            Vector3Int grid = WorldToGrid(worldPos);
            return IsInProtectedZone(grid.x, grid.y, grid.z);
        }

        /// <summary>
        /// Get the world-space bounds of this grid.
        /// </summary>
        public Bounds GetWorldBounds()
        {
            Vector3 size = new Vector3(sizeX * voxelSize, sizeY * voxelSize, sizeZ * voxelSize);
            Vector3 center = originWorld + size * 0.5f;
            return new Bounds(center, size);
        }

        /// <summary>
        /// Convert world position to grid coordinates.
        /// </summary>
        public Vector3Int WorldToGrid(Vector3 worldPos)
        {
            Vector3 local = worldPos - originWorld;
            return new Vector3Int(
                Mathf.FloorToInt(local.x / voxelSize),
                Mathf.FloorToInt(local.y / voxelSize),
                Mathf.FloorToInt(local.z / voxelSize)
            );
        }

        /// <summary>
        /// Convert grid coordinates to world position (center of voxel).
        /// </summary>
        public Vector3 GridToWorld(int x, int y, int z)
        {
            return originWorld + new Vector3(
                (x + 0.5f) * voxelSize,
                (y + 0.5f) * voxelSize,
                (z + 0.5f) * voxelSize
            );
        }

        /// <summary>
        /// Check if grid coordinates are within bounds.
        /// </summary>
        public bool IsInBounds(int x, int y, int z)
        {
            return x >= 0 && x < sizeX &&
                   y >= 0 && y < sizeY &&
                   z >= 0 && z < sizeZ;
        }

        /// <summary>
        /// Check if world position is within grid bounds.
        /// </summary>
        public bool IsInBoundsWorld(Vector3 worldPos)
        {
            Vector3Int grid = WorldToGrid(worldPos);
            return IsInBounds(grid.x, grid.y, grid.z);
        }

        /// <summary>
        /// Get density at grid coordinates.
        /// Protected zones (bedrock/boundaries) always return 1.0 (solid).
        /// </summary>
        public float GetDensity(int x, int y, int z)
        {
            if (!IsInBounds(x, y, z))
                return 0f; // Outside bounds = empty

            // Protected zones always appear solid (undiggable)
            if (IsInProtectedZone(x, y, z))
                return 1f;

            return densities[x, y, z];
        }

        /// <summary>
        /// Get density at world position.
        /// </summary>
        public float GetDensityWorld(Vector3 worldPos)
        {
            Vector3Int grid = WorldToGrid(worldPos);
            return GetDensity(grid.x, grid.y, grid.z);
        }

        /// <summary>
        /// Set density at grid coordinates.
        /// Protected zones (bedrock/boundaries) cannot be modified.
        /// </summary>
        public void SetDensity(int x, int y, int z, float value)
        {
            if (!IsInBounds(x, y, z))
                return;

            // Cannot modify protected zones
            if (IsInProtectedZone(x, y, z))
                return;

            densities[x, y, z] = Mathf.Clamp01(value);
        }

        /// <summary>
        /// Get interpolated density at world position using trilinear interpolation.
        /// This provides smooth density values for marching cubes.
        /// </summary>
        public float GetDensityInterpolated(Vector3 worldPos)
        {
            Vector3 local = worldPos - originWorld;
            Vector3 gridPosF = new Vector3(
                local.x / voxelSize,
                local.y / voxelSize,
                local.z / voxelSize
            );

            int x0 = Mathf.FloorToInt(gridPosF.x);
            int y0 = Mathf.FloorToInt(gridPosF.y);
            int z0 = Mathf.FloorToInt(gridPosF.z);

            float fx = gridPosF.x - x0;
            float fy = gridPosF.y - y0;
            float fz = gridPosF.z - z0;

            // Trilinear interpolation
            float c000 = GetDensity(x0, y0, z0);
            float c100 = GetDensity(x0 + 1, y0, z0);
            float c010 = GetDensity(x0, y0 + 1, z0);
            float c110 = GetDensity(x0 + 1, y0 + 1, z0);
            float c001 = GetDensity(x0, y0, z0 + 1);
            float c101 = GetDensity(x0 + 1, y0, z0 + 1);
            float c011 = GetDensity(x0, y0 + 1, z0 + 1);
            float c111 = GetDensity(x0 + 1, y0 + 1, z0 + 1);

            float c00 = Mathf.Lerp(c000, c100, fx);
            float c10 = Mathf.Lerp(c010, c110, fx);
            float c01 = Mathf.Lerp(c001, c101, fx);
            float c11 = Mathf.Lerp(c011, c111, fx);

            float c0 = Mathf.Lerp(c00, c10, fy);
            float c1 = Mathf.Lerp(c01, c11, fy);

            return Mathf.Lerp(c0, c1, fz);
        }

        /// <summary>
        /// Dig a sphere at the given world position.
        /// Returns approximate volume removed.
        /// Protected zones (bedrock/boundaries) are skipped.
        /// </summary>
        public float DigSphere(Vector3 worldCenter, float radius, float power)
        {
            float volumeRemoved = 0f;
            float voxelVolume = voxelSize * voxelSize * voxelSize;
            int protectedVoxelsHit = 0;

            // Calculate affected voxel range
            int radiusVoxels = Mathf.CeilToInt(radius / voxelSize) + 1;
            Vector3Int centerGrid = WorldToGrid(worldCenter);

            int minX = Mathf.Max(0, centerGrid.x - radiusVoxels);
            int maxX = Mathf.Min(sizeX - 1, centerGrid.x + radiusVoxels);
            int minY = Mathf.Max(0, centerGrid.y - radiusVoxels);
            int maxY = Mathf.Min(sizeY - 1, centerGrid.y + radiusVoxels);
            int minZ = Mathf.Max(0, centerGrid.z - radiusVoxels);
            int maxZ = Mathf.Min(sizeZ - 1, centerGrid.z + radiusVoxels);

            for (int x = minX; x <= maxX; x++)
            {
                for (int y = minY; y <= maxY; y++)
                {
                    for (int z = minZ; z <= maxZ; z++)
                    {
                        // Skip protected zones (bedrock/boundaries)
                        if (IsInProtectedZone(x, y, z))
                        {
                            protectedVoxelsHit++;
                            continue;
                        }

                        Vector3 voxelCenter = GridToWorld(x, y, z);
                        float distance = Vector3.Distance(voxelCenter, worldCenter);

                        if (distance < radius)
                        {
                            // Smooth falloff: 1 at center, 0 at edge, squared for smoother result
                            float t = 1f - (distance / radius);
                            float falloff = t * t;
                            float reduction = falloff * power;

                            float oldDensity = densities[x, y, z];
                            float newDensity = Mathf.Max(0f, oldDensity - reduction);
                            densities[x, y, z] = newDensity;

                            // Track volume removed
                            volumeRemoved += (oldDensity - newDensity) * voxelVolume;
                        }
                    }
                }
            }

            if (debugLogging)
            {
                Debug.Log($"[VoxelGrid3D] DigSphere at {worldCenter}, radius={radius}, power={power}, volumeRemoved={volumeRemoved:F3}");
                if (protectedVoxelsHit > 0)
                    Debug.Log($"[VoxelGrid3D] Hit {protectedVoxelsHit} protected voxels (bedrock/boundary) - cannot dig!");
            }

            return volumeRemoved;
        }

        /// <summary>
        /// Get the raw density array for save/load.
        /// </summary>
        public float[,,] GetDensities()
        {
            return densities;
        }

        /// <summary>
        /// Set the density array from save data.
        /// </summary>
        public void SetDensities(float[,,] data)
        {
            if (data.GetLength(0) != sizeX || data.GetLength(1) != sizeY || data.GetLength(2) != sizeZ)
            {
                Debug.LogError("[VoxelGrid3D] SetDensities: data dimensions don't match grid size!");
                return;
            }
            densities = data;
        }

        /// <summary>
        /// Export densities as byte array (0-255) for compact storage.
        /// </summary>
        public byte[] ExportAsByteArray()
        {
            byte[] data = new byte[sizeX * sizeY * sizeZ];
            int index = 0;
            for (int x = 0; x < sizeX; x++)
            {
                for (int y = 0; y < sizeY; y++)
                {
                    for (int z = 0; z < sizeZ; z++)
                    {
                        data[index++] = (byte)(densities[x, y, z] * 255f);
                    }
                }
            }
            return data;
        }

        /// <summary>
        /// Import densities from byte array (0-255).
        /// </summary>
        public void ImportFromByteArray(byte[] data)
        {
            if (data.Length != sizeX * sizeY * sizeZ)
            {
                Debug.LogError($"[VoxelGrid3D] ImportFromByteArray: data length {data.Length} doesn't match grid size {sizeX * sizeY * sizeZ}!");
                return;
            }

            int index = 0;
            for (int x = 0; x < sizeX; x++)
            {
                for (int y = 0; y < sizeY; y++)
                {
                    for (int z = 0; z < sizeZ; z++)
                    {
                        densities[x, y, z] = data[index++] / 255f;
                    }
                }
            }
        }

        /// <summary>
        /// Create a visible top surface by setting the topmost layer(s) to empty.
        /// This allows marching cubes to generate a walkable surface at the top.
        /// </summary>
        /// <param name="gradientLayers">Number of voxel layers for the gradient (1 = sharp, 2+ = smoother)</param>
        public void CreateTopSurface(int gradientLayers = 2)
        {
            if (gradientLayers < 1) gradientLayers = 1;

            // Set topmost voxels to 0 (empty) and create gradient below
            for (int x = 0; x < sizeX; x++)
            {
                for (int z = 0; z < sizeZ; z++)
                {
                    for (int layer = 0; layer < gradientLayers; layer++)
                    {
                        int y = sizeY - 1 - layer;
                        if (y < 0) continue;

                        // Gradient: 0.0 at top, increasing toward bottom of gradient
                        float t = (float)layer / gradientLayers;
                        densities[x, y, z] = t;
                    }
                }
            }

            if (debugLogging)
                Debug.Log($"[VoxelGrid3D] Created top surface with {gradientLayers} gradient layer(s)");
        }

        /// <summary>
        /// Get the world Y position of the top of the grid.
        /// </summary>
        public float GetTopWorldY()
        {
            return originWorld.y + (sizeY * voxelSize);
        }

        /// <summary>
        /// Get the approximate world Y where the surface is (where density crosses 0.5).
        /// </summary>
        public float GetSurfaceWorldY()
        {
            // Surface is approximately at the top layer boundary after CreateTopSurface
            // With gradient, surface forms around y = sizeY - 1.5 voxels from top
            return originWorld.y + ((sizeY - 1) * voxelSize);
        }

        /// <summary>
        /// Get the world Y position of the bedrock layer top (lowest diggable point).
        /// </summary>
        public float GetBedrockTopWorldY()
        {
            return originWorld.y + (bedrockLayerThickness * voxelSize);
        }

        /// <summary>
        /// Get the depth in meters at which bedrock starts (non-diggable).
        /// </summary>
        public float GetBedrockDepth()
        {
            float totalDepth = sizeY * voxelSize;
            float bedrockTop = bedrockLayerThickness * voxelSize;
            return totalDepth - bedrockTop;
        }

        /// <summary>
        /// Get the horizontal boundary thickness in meters.
        /// </summary>
        public float GetBoundaryThicknessMeters()
        {
            return boundaryWallThickness * voxelSize;
        }

        /// <summary>
        /// Get the diggable bounds (excluding protected zones).
        /// </summary>
        public Bounds GetDiggableBounds()
        {
            float bw = boundaryWallThickness * voxelSize;
            float bt = bedrockLayerThickness * voxelSize;

            Vector3 min = originWorld + new Vector3(bw, bt, bw);
            Vector3 max = originWorld + new Vector3(
                sizeX * voxelSize - bw,
                sizeY * voxelSize,
                sizeZ * voxelSize - bw
            );

            Vector3 center = (min + max) * 0.5f;
            Vector3 size = max - min;
            return new Bounds(center, size);
        }
    }
}

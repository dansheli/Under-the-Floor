using System;

namespace UnderTheFloor.DiggingV2
{
    /// <summary>
    /// Serializable save data for underground terrain.
    /// </summary>
    [Serializable]
    public class UndergroundTerrainSaveData
    {
        public int sizeX;
        public int sizeY;
        public int sizeZ;
        public float voxelSize;

        /// <summary>
        /// Flattened density array as bytes (0-255).
        /// Order: x, y, z (innermost to outermost).
        /// </summary>
        public byte[] densities;

        /// <summary>
        /// Version for future compatibility.
        /// </summary>
        public int version = 1;

        /// <summary>
        /// Timestamp when saved.
        /// </summary>
        public string savedAt;

        public UndergroundTerrainSaveData()
        {
            savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        }

        /// <summary>
        /// Get total voxel count.
        /// </summary>
        public int GetVoxelCount()
        {
            return sizeX * sizeY * sizeZ;
        }

        /// <summary>
        /// Validate the data integrity.
        /// </summary>
        public bool IsValid()
        {
            if (sizeX <= 0 || sizeY <= 0 || sizeZ <= 0)
                return false;

            if (voxelSize <= 0)
                return false;

            if (densities == null || densities.Length != GetVoxelCount())
                return false;

            return true;
        }
    }
}

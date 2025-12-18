using UnityEngine;

namespace UnderTheFloor.DiggingV2
{
    /// <summary>
    /// Interface for terrain that can be dug.
    /// Implemented by UndergroundTerrainManager.
    /// </summary>
    public interface IDiggableTerrain
    {
        /// <summary>
        /// Attempt to dig at a world position with the given tool profile.
        /// </summary>
        /// <param name="worldPosition">Where to dig in world space.</param>
        /// <param name="toolProfile">The tool being used.</param>
        /// <param name="result">Output result data.</param>
        /// <returns>True if dig was successful.</returns>
        bool TryDig(Vector3 worldPosition, DigToolProfile toolProfile, out DigResult result);

        /// <summary>
        /// Get the terrain density at a world position.
        /// </summary>
        /// <param name="worldPosition">World position to sample.</param>
        /// <returns>Density value (0 = empty, 1 = solid).</returns>
        float GetDensityAt(Vector3 worldPosition);

        /// <summary>
        /// Check if a world position is within the terrain bounds.
        /// </summary>
        /// <param name="worldPosition">Position to check.</param>
        /// <returns>True if inside bounds.</returns>
        bool IsInsideBounds(Vector3 worldPosition);
    }
}

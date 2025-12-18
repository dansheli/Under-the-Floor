using UnityEngine;

namespace UnderTheFloor.DiggingV2
{
    /// <summary>
    /// Result data from a dig operation.
    /// </summary>
    [System.Serializable]
    public struct DigResult
    {
        /// <summary>
        /// Whether the dig operation was successful.
        /// </summary>
        public bool success;

        /// <summary>
        /// Approximate volume of terrain removed in cubic meters.
        /// </summary>
        public float volumeRemoved;

        /// <summary>
        /// World position where the dig hit.
        /// </summary>
        public Vector3 hitPosition;

        /// <summary>
        /// Type of resource found at this dig location.
        /// </summary>
        public UndergroundResourceType resourceType;

        /// <summary>
        /// Amount of resource units to award.
        /// </summary>
        public int resourceAmount;

        /// <summary>
        /// Current depth in meters below the basement floor surface.
        /// </summary>
        public float resultingDepth;

        /// <summary>
        /// The underground layer index (1-6) for this depth.
        /// </summary>
        public int layerIndex;

        public static DigResult Failed => new DigResult { success = false };

        public override string ToString()
        {
            return success
                ? $"DigResult: {resourceAmount}x {resourceType} at depth {resultingDepth:F1}m (Layer {layerIndex}), volume={volumeRemoved:F3}"
                : "DigResult: Failed";
        }
    }
}

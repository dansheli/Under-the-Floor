using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnderTheFloor.WorldRooms
{
    /// <summary>
    /// Configures which room types can appear in a specific depth layer.
    /// Create assets via: Assets > Create > Under The Floor > Rooms > Layer Room Config
    /// </summary>
    [CreateAssetMenu(fileName = "LayerRoomConfig", menuName = "Under The Floor/Rooms/Layer Room Config")]
    public class LayerRoomConfig : ScriptableObject
    {
        [Header("Layer Identification")]
        [Tooltip("Must match the existing depth layer index (1-6)")]
        [Range(1, 6)]
        public int layerIndex = 1;

        [Header("Depth Range")]
        [Tooltip("Minimum depth (meters below soil) for this layer")]
        [Min(0f)]
        public float minDepth = 0f;

        [Tooltip("Maximum depth (meters below soil) for this layer")]
        [Min(0f)]
        public float maxDepth = 15f;

        [Header("Spawn Density")]
        [Tooltip("Number of rooms per 10 meters of depth. For V1, use small values like 0.2-0.5")]
        [Range(0f, 2f)]
        public float roomsPer10Meters = 0.3f;

        [Header("Available Rooms")]
        [Tooltip("List of room types that can spawn in this layer")]
        public List<RoomSpawnEntry> possibleRooms = new List<RoomSpawnEntry>();

        /// <summary>
        /// Gets the depth at the center of this layer.
        /// </summary>
        public float CenterDepth => (minDepth + maxDepth) / 2f;

        /// <summary>
        /// Gets the total depth span of this layer.
        /// </summary>
        public float DepthSpan => maxDepth - minDepth;

        /// <summary>
        /// Checks if the given depth falls within this layer's range.
        /// </summary>
        public bool ContainsDepth(float depth)
        {
            return depth >= minDepth && depth < maxDepth;
        }

        /// <summary>
        /// Selects a random room definition based on weights.
        /// Returns null if no rooms are configured.
        /// </summary>
        public RoomDefinition SelectRandomRoom()
        {
            if (possibleRooms == null || possibleRooms.Count == 0)
                return null;

            // Calculate total weight
            float totalWeight = 0f;
            foreach (var entry in possibleRooms)
            {
                if (entry.roomDefinition != null)
                {
                    totalWeight += entry.GetEffectiveWeight();
                }
            }

            if (totalWeight <= 0f)
                return null;

            // Roll for selection
            float roll = UnityEngine.Random.Range(0f, totalWeight);
            float cumulative = 0f;

            foreach (var entry in possibleRooms)
            {
                if (entry.roomDefinition != null)
                {
                    cumulative += entry.GetEffectiveWeight();
                    if (roll < cumulative)
                    {
                        return entry.roomDefinition;
                    }
                }
            }

            // Fallback to first valid room
            foreach (var entry in possibleRooms)
            {
                if (entry.roomDefinition != null)
                    return entry.roomDefinition;
            }

            return null;
        }

        /// <summary>
        /// Calculates the expected number of rooms to spawn in this layer
        /// based on the roomsPer10Meters density setting.
        /// </summary>
        public int CalculateExpectedRoomCount()
        {
            float depthSpan = maxDepth - minDepth;
            float expectedCount = (depthSpan / 10f) * roomsPer10Meters;
            return Mathf.Max(1, Mathf.RoundToInt(expectedCount));
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            // Ensure min <= max depth
            if (minDepth > maxDepth)
            {
                Debug.LogWarning($"[LayerRoomConfig] '{name}': minDepth ({minDepth}) > maxDepth ({maxDepth}). Swapping values.");
                float temp = minDepth;
                minDepth = maxDepth;
                maxDepth = temp;
            }

            // Check for null room definitions
            if (possibleRooms != null)
            {
                for (int i = 0; i < possibleRooms.Count; i++)
                {
                    if (possibleRooms[i].roomDefinition == null)
                    {
                        Debug.LogWarning($"[LayerRoomConfig] '{name}': Entry {i} has null roomDefinition.");
                    }
                }
            }
        }
#endif
    }

    /// <summary>
    /// Entry defining a room type that can spawn in a layer with optional weight override.
    /// </summary>
    [Serializable]
    public class RoomSpawnEntry
    {
        [Tooltip("Reference to the room definition")]
        public RoomDefinition roomDefinition;

        [Tooltip("If > 0, use this weight instead of roomDefinition.spawnWeight")]
        [Min(0f)]
        public float weightOverride = 0f;

        /// <summary>
        /// Gets the effective spawn weight for this entry.
        /// Uses weightOverride if positive, otherwise uses roomDefinition.spawnWeight.
        /// </summary>
        public float GetEffectiveWeight()
        {
            if (roomDefinition == null)
                return 0f;

            return weightOverride > 0f ? weightOverride : roomDefinition.spawnWeight;
        }
    }
}

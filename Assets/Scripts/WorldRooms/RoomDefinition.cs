using UnityEngine;

namespace UnderTheFloor.WorldRooms
{
    /// <summary>
    /// Defines a single room type that can be spawned underground.
    /// Create assets via: Assets > Create > Under The Floor > Rooms > Room Definition
    /// </summary>
    [CreateAssetMenu(fileName = "NewRoomDefinition", menuName = "Under The Floor/Rooms/Room Definition")]
    public class RoomDefinition : ScriptableObject
    {
        [Header("Identification")]
        [Tooltip("Unique ID for this room type, e.g. 'L1_SmallSoilRoom'")]
        public string roomId = "NewRoom";

        [Tooltip("Display name shown to the player")]
        public string displayName = "Unknown Room";

        [Header("Prefab")]
        [Tooltip("The prefab to instantiate when spawning this room")]
        public GameObject roomPrefab;

        [Header("Layer Restrictions")]
        [Tooltip("Minimum layer index where this room can spawn (inclusive, 1-6)")]
        [Range(1, 6)]
        public int minLayerIndex = 1;

        [Tooltip("Maximum layer index where this room can spawn (inclusive, 1-6)")]
        [Range(1, 6)]
        public int maxLayerIndex = 1;

        [Header("Spawn Settings")]
        [Tooltip("Relative spawn weight within the layer (higher = more likely)")]
        [Min(0.01f)]
        public float spawnWeight = 1.0f;

        [Tooltip("Approximate size of the room in world units (for debug/gizmos)")]
        public Vector3 sizeApproximation = new Vector3(6f, 4f, 6f);

        [Header("Positioning")]
        [Tooltip("Minimum distance from the dig shaft center (in world units)")]
        [Min(0f)]
        public float preferredMinRadiusFromShaft = 5f;

        [Tooltip("Maximum distance from the dig shaft center (in world units)")]
        [Min(0f)]
        public float preferredMaxRadiusFromShaft = 10f;

        [Header("Instance Settings")]
        [Tooltip("If true, multiple instances of this room can spawn in the same layer")]
        public bool allowMultipleInstancesPerLayer = false;

        /// <summary>
        /// Checks if this room can spawn in the given layer index.
        /// </summary>
        public bool CanSpawnInLayer(int layerIndex)
        {
            return layerIndex >= minLayerIndex && layerIndex <= maxLayerIndex;
        }

        /// <summary>
        /// Gets a random radius within the preferred range.
        /// </summary>
        public float GetRandomRadius()
        {
            return Random.Range(preferredMinRadiusFromShaft, preferredMaxRadiusFromShaft);
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            // Ensure min <= max for layer indices
            if (minLayerIndex > maxLayerIndex)
            {
                Debug.LogWarning($"[RoomDefinition] '{name}': minLayerIndex ({minLayerIndex}) > maxLayerIndex ({maxLayerIndex}). Swapping values.");
                int temp = minLayerIndex;
                minLayerIndex = maxLayerIndex;
                maxLayerIndex = temp;
            }

            // Ensure spawn weight is positive
            if (spawnWeight <= 0f)
            {
                Debug.LogWarning($"[RoomDefinition] '{name}': spawnWeight must be > 0. Setting to 0.01.");
                spawnWeight = 0.01f;
            }

            // Ensure radius range is valid
            if (preferredMinRadiusFromShaft > preferredMaxRadiusFromShaft)
            {
                Debug.LogWarning($"[RoomDefinition] '{name}': preferredMinRadiusFromShaft > preferredMaxRadiusFromShaft. Swapping values.");
                float temp = preferredMinRadiusFromShaft;
                preferredMinRadiusFromShaft = preferredMaxRadiusFromShaft;
                preferredMaxRadiusFromShaft = temp;
            }

            // Auto-generate roomId from asset name if empty
            if (string.IsNullOrEmpty(roomId))
            {
                roomId = name;
            }
        }
#endif
    }
}

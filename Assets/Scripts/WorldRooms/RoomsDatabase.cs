using System.Collections.Generic;
using UnityEngine;

namespace UnderTheFloor.WorldRooms
{
    /// <summary>
    /// Central database holding all LayerRoomConfig references for quick lookup.
    /// Create assets via: Assets > Create > Under The Floor > Rooms > Rooms Database
    /// </summary>
    [CreateAssetMenu(fileName = "RoomsDatabase", menuName = "Under The Floor/Rooms/Rooms Database")]
    public class RoomsDatabase : ScriptableObject
    {
        [Header("Layer Configurations")]
        [Tooltip("List of all layer room configurations. One per layer.")]
        public List<LayerRoomConfig> layerConfigs = new List<LayerRoomConfig>();

        // Cache for fast lookup by layer index
        private Dictionary<int, LayerRoomConfig> _configByLayer;
        private bool _cacheBuilt = false;

        /// <summary>
        /// Builds the internal cache for fast layer lookups.
        /// </summary>
        private void BuildCache()
        {
            _configByLayer = new Dictionary<int, LayerRoomConfig>();

            if (layerConfigs != null)
            {
                foreach (var config in layerConfigs)
                {
                    if (config != null)
                    {
                        if (_configByLayer.ContainsKey(config.layerIndex))
                        {
                            Debug.LogWarning($"[RoomsDatabase] Duplicate layerIndex {config.layerIndex} found. Using first occurrence.");
                        }
                        else
                        {
                            _configByLayer[config.layerIndex] = config;
                        }
                    }
                }
            }

            _cacheBuilt = true;
        }

        /// <summary>
        /// Gets the room configuration for a specific layer index.
        /// Returns null if no config exists for that layer.
        /// </summary>
        public LayerRoomConfig GetConfigForLayer(int layerIndex)
        {
            if (!_cacheBuilt)
            {
                BuildCache();
            }

            _configByLayer.TryGetValue(layerIndex, out var config);
            return config;
        }

        /// <summary>
        /// Gets the room configuration for a specific depth (in meters below soil).
        /// Returns null if no config covers that depth.
        /// </summary>
        public LayerRoomConfig GetConfigForDepth(float depth)
        {
            if (!_cacheBuilt)
            {
                BuildCache();
            }

            foreach (var config in layerConfigs)
            {
                if (config != null && config.ContainsDepth(depth))
                {
                    return config;
                }
            }

            return null;
        }

        /// <summary>
        /// Gets all configured layer indices.
        /// </summary>
        public IEnumerable<int> GetAllLayerIndices()
        {
            if (!_cacheBuilt)
            {
                BuildCache();
            }

            return _configByLayer.Keys;
        }

        /// <summary>
        /// Checks if a specific layer has room configuration.
        /// </summary>
        public bool HasConfigForLayer(int layerIndex)
        {
            if (!_cacheBuilt)
            {
                BuildCache();
            }

            return _configByLayer.ContainsKey(layerIndex);
        }

        /// <summary>
        /// Gets the total number of configured layers.
        /// </summary>
        public int ConfiguredLayerCount => layerConfigs?.Count ?? 0;

        /// <summary>
        /// Forces a rebuild of the internal cache.
        /// Call this if you modify layerConfigs at runtime.
        /// </summary>
        public void InvalidateCache()
        {
            _cacheBuilt = false;
        }

        private void OnEnable()
        {
            // Rebuild cache when the asset is loaded
            _cacheBuilt = false;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            // Invalidate cache when modified in editor
            _cacheBuilt = false;

            // Check for duplicate layer indices
            if (layerConfigs != null)
            {
                var seenIndices = new HashSet<int>();
                foreach (var config in layerConfigs)
                {
                    if (config != null)
                    {
                        if (seenIndices.Contains(config.layerIndex))
                        {
                            Debug.LogWarning($"[RoomsDatabase] '{name}': Duplicate layerIndex {config.layerIndex} detected!");
                        }
                        else
                        {
                            seenIndices.Add(config.layerIndex);
                        }
                    }
                }
            }
        }
#endif
    }
}

using UnityEngine;
using System.Collections.Generic;

namespace UnderTheFloor.DiggingV2
{
    /// <summary>
    /// Helper class that handles probabilistic loot selection based on depth layers.
    /// Uses weighted random selection with support for "empty" (no loot) outcomes.
    /// </summary>
    public class LayerLootSelector
    {
        private readonly List<DepthLayerConfig> _layers;
        private bool _enableDebugLogs;

        public LayerLootSelector(List<DepthLayerConfig> layers, bool enableDebugLogs = false)
        {
            _layers = layers;
            _enableDebugLogs = enableDebugLogs;
        }

        /// <summary>
        /// Set whether debug logs are enabled.
        /// </summary>
        public void SetDebugLogging(bool enabled)
        {
            _enableDebugLogs = enabled;
        }

        /// <summary>
        /// Attempt to roll loot for a dig at the specified depth.
        /// </summary>
        /// <param name="adjustedDepthMeters">Adjusted depth in meters (rawDepth - soilStartOffset).
        /// Pass 0 or negative if player hasn't reached soil zone yet.</param>
        /// <param name="resourceType">Output: The resource type if loot was found.</param>
        /// <param name="amount">Output: The amount of resource if loot was found.</param>
        /// <returns>True if loot was rolled, false if no loot (empty roll, pre-soil zone, or invalid layer).</returns>
        public bool TryRollLoot(float adjustedDepthMeters, out UndergroundResourceType resourceType, out int amount)
        {
            resourceType = UndergroundResourceType.None;
            amount = 0;

            // Check pre-soil zone: if adjusted depth is 0 or less, player hasn't reached soil yet
            if (adjustedDepthMeters <= 0f)
            {
                if (_enableDebugLogs)
                    Debug.Log($"[LayerLootSelector] Adjusted depth {adjustedDepthMeters:F1}m <= 0 (pre-soil zone), no loot.");
                return false;
            }

            // Find the layer for this adjusted depth
            var layer = FindLayerForDepth(adjustedDepthMeters);
            if (layer == null)
            {
                if (_enableDebugLogs)
                    Debug.LogWarning($"[LayerLootSelector] No layer found for adjusted depth {adjustedDepthMeters:F1}m");
                return false;
            }

            // Build total weight including empty
            float totalWeight = layer.GetTotalWeight();

            if (totalWeight <= 0f)
            {
                if (_enableDebugLogs)
                    Debug.LogWarning($"[LayerLootSelector] Layer '{layer.layerName}' has no loot configured (totalWeight=0)");
                return false;
            }

            // Roll a random value
            float roll = Random.value * totalWeight;
            float originalRoll = roll;

            // 1) Check "empty" first
            if (roll < layer.emptyWeight)
            {
                // No loot this time
                if (_enableDebugLogs)
                {
                    float emptyChance = (layer.emptyWeight / totalWeight) * 100f;
                    Debug.Log($"[LayerLootSelector] Adjusted depth {adjustedDepthMeters:F1}m, Layer '{layer.layerName}': " +
                              $"EMPTY roll ({emptyChance:F1}% chance), roll={originalRoll:F2}/{totalWeight:F2}");
                }
                return false;
            }

            roll -= layer.emptyWeight;

            // 2) Check resources in order
            foreach (var entry in layer.resources)
            {
                if (entry.weight <= 0f)
                    continue;

                if (roll < entry.weight)
                {
                    resourceType = entry.resourceType;
                    amount = entry.RollAmount();

                    if (_enableDebugLogs)
                    {
                        float chance = (entry.weight / totalWeight) * 100f;
                        Debug.Log($"[LayerLootSelector] Adjusted depth {adjustedDepthMeters:F1}m, Layer '{layer.layerName}': " +
                                  $"LOOT {resourceType} x{amount} ({chance:F1}% chance), roll={originalRoll:F2}/{totalWeight:F2}");
                    }

                    return amount > 0;
                }

                roll -= entry.weight;
            }

            // Fallback: treat as empty if nothing matched (shouldn't happen if logic is correct)
            if (_enableDebugLogs)
                Debug.LogWarning($"[LayerLootSelector] Fallback to empty - roll logic may have an issue");
            return false;
        }

        /// <summary>
        /// Find the depth layer configuration for the specified depth.
        /// </summary>
        /// <param name="depthMeters">Depth in meters below basement floor.</param>
        /// <returns>The matching DepthLayerConfig, or null if not found.</returns>
        public DepthLayerConfig FindLayerForDepth(float depthMeters)
        {
            if (_layers == null || _layers.Count == 0)
                return null;

            foreach (var layer in _layers)
            {
                if (layer.ContainsDepth(depthMeters))
                    return layer;
            }

            // If depth is beyond all layers, try to return the deepest layer
            DepthLayerConfig deepestLayer = null;
            float maxEndDepth = float.MinValue;

            foreach (var layer in _layers)
            {
                if (layer.endDepth > maxEndDepth)
                {
                    maxEndDepth = layer.endDepth;
                    deepestLayer = layer;
                }
            }

            // Only return deepest layer if we're beyond it (not before the first layer)
            if (depthMeters >= maxEndDepth && deepestLayer != null)
            {
                return deepestLayer;
            }

            return null;
        }

        /// <summary>
        /// Get a summary of loot chances for a given depth (useful for UI/tooltips).
        /// </summary>
        public string GetLootChanceSummary(float depthMeters)
        {
            var layer = FindLayerForDepth(depthMeters);
            if (layer == null)
                return "No layer data";

            float totalWeight = layer.GetTotalWeight();
            if (totalWeight <= 0f)
                return "No loot configured";

            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"Layer: {layer.layerName} ({layer.startDepth}m - {layer.endDepth}m)");

            if (layer.emptyWeight > 0f)
            {
                float emptyChance = (layer.emptyWeight / totalWeight) * 100f;
                sb.AppendLine($"  Empty: {emptyChance:F1}%");
            }

            foreach (var entry in layer.resources)
            {
                if (entry.weight > 0f)
                {
                    float chance = (entry.weight / totalWeight) * 100f;
                    sb.AppendLine($"  {entry.resourceType}: {chance:F1}% (x{entry.amountRange.x}-{entry.amountRange.y})");
                }
            }

            return sb.ToString();
        }
    }
}

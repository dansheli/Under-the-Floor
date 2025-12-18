using UnityEngine;
using TMPro;

namespace UnderTheFloor.DiggingV2
{
    /// <summary>
    /// HUD to display current height relative to basement floor.
    /// Shows:
    /// - 0.0m when standing on basement floor
    /// - Positive values when above basement (jumping)
    /// - Negative values when below basement (digging down)
    /// Updates continuously as player moves.
    /// </summary>
    public class DepthDebugUI : MonoBehaviour
    {
        [Header("UI Reference")]
        [Tooltip("TMP text component for depth display. Will be auto-created if null.")]
        [SerializeField] private TMP_Text depthLabel;

        [Header("Display Settings")]
        [Tooltip("Format string for height display. {0} is replaced with height value.")]
        [SerializeField] private string displayFormat = "{0:F1}m";

        [Tooltip("Position on screen (normalized 0-1).")]
        [SerializeField] private Vector2 screenPosition = new Vector2(0.02f, 0.95f);

        [Tooltip("Font size for the label.")]
        [SerializeField] private int fontSize = 24;

        [Tooltip("Text color.")]
        [SerializeField] private Color textColor = Color.white;

        [Header("Layer Indicator")]
        [Tooltip("Show current layer name (only when below soil surface).")]
        [SerializeField] private bool showLayerName = true;

        [Header("Debug")]
        [SerializeField] private bool enableDebugLogs = false;

        private Canvas canvas;
        private DepthManager _depthManager;

        private void Start()
        {
            // ═══════════════════════════════════════════════════════════════════
            // DEPRECATED: This HUD is disabled in favor of DepthHUD_YBased
            // which reads player Y directly every frame (more reliable).
            // ═══════════════════════════════════════════════════════════════════
            Debug.LogWarning("[DepthDebugUI] DEPRECATED - This HUD is disabled. Use DepthHUD_YBased instead.");

            // Destroy any UI we might have created
            if (depthLabel != null)
            {
                depthLabel.gameObject.SetActive(false);
            }

            // Disable this component
            enabled = false;
            return;

            /* ORIGINAL CODE (disabled):
            if (enableDebugLogs)
                Debug.Log("[DepthDebugUI] Start() called");

            // Create UI if not assigned
            if (depthLabel == null)
            {
                CreateDepthLabel();
            }

            // Find DepthManager and subscribe
            _depthManager = DepthManager.Instance ?? FindObjectOfType<DepthManager>();

            if (_depthManager != null)
            {
                if (enableDebugLogs)
                    Debug.Log($"[DepthDebugUI] Found DepthManager, subscribing to OnHeightRelativeToBasementChanged");

                _depthManager.OnHeightRelativeToBasementChanged += HandleHeightChanged;

                // Set initial value
                HandleHeightChanged(_depthManager.HeightRelativeToBasement);
            }
            else
            {
                Debug.LogError("[DepthDebugUI] DepthManager NOT FOUND - HUD won't update!");
                if (depthLabel != null)
                    depthLabel.text = "-- m";
            }
            */
        }

        private void OnEnable()
        {
            // Re-subscribe when enabled (in case DepthManager was found later)
            if (_depthManager == null)
            {
                _depthManager = DepthManager.Instance ?? FindObjectOfType<DepthManager>();
            }

            if (_depthManager != null)
            {
                _depthManager.OnHeightRelativeToBasementChanged -= HandleHeightChanged; // Prevent double subscription
                _depthManager.OnHeightRelativeToBasementChanged += HandleHeightChanged;
                HandleHeightChanged(_depthManager.HeightRelativeToBasement);
            }
        }

        private void OnDisable()
        {
            if (_depthManager != null)
            {
                _depthManager.OnHeightRelativeToBasementChanged -= HandleHeightChanged;
            }
        }

        private void OnDestroy()
        {
            if (_depthManager != null)
            {
                _depthManager.OnHeightRelativeToBasementChanged -= HandleHeightChanged;
            }
        }

        private void CreateDepthLabel()
        {
            // Find or create canvas
            canvas = FindObjectOfType<Canvas>();
            if (canvas == null)
            {
                // Create a new canvas
                GameObject canvasObj = new GameObject("DepthDebugCanvas");
                canvas = canvasObj.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 100; // On top

                canvasObj.AddComponent<UnityEngine.UI.CanvasScaler>();
                canvasObj.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            }

            // Create label object
            GameObject labelObj = new GameObject("DepthLabel");
            labelObj.transform.SetParent(canvas.transform, false);

            // Add TMP component
            depthLabel = labelObj.AddComponent<TextMeshProUGUI>();
            depthLabel.text = "0.0m";
            depthLabel.fontSize = fontSize;
            depthLabel.color = textColor;
            depthLabel.alignment = TextAlignmentOptions.TopLeft;
            depthLabel.fontStyle = FontStyles.Bold;

            // Add outline for visibility
            depthLabel.outlineWidth = 0.2f;
            depthLabel.outlineColor = Color.black;

            // Position the label
            RectTransform rect = depthLabel.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0, 1);
            rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(
                screenPosition.x * Screen.width,
                -((1f - screenPosition.y) * Screen.height)
            );
            rect.sizeDelta = new Vector2(300, 100);

            if (enableDebugLogs)
                Debug.Log("[DepthDebugUI] Created depth label UI");
        }

        /// <summary>
        /// Handle height change event from DepthManager.
        /// heightRel is the height relative to basement:
        /// - 0 = on basement floor
        /// - positive = above basement
        /// - negative = below basement
        /// </summary>
        private void HandleHeightChanged(float heightRel)
        {
            if (depthLabel == null) return;

            // Display the raw height value
            // Clamp very small values to 0 to avoid "-0.0m" display
            float displayValue = heightRel;
            if (Mathf.Abs(displayValue) < 0.05f)
                displayValue = 0f;

            string text = string.Format(displayFormat, displayValue);

            // Optionally add layer name (only when below soil surface)
            if (showLayerName && _depthManager != null)
            {
                float depthBelowSoil = _depthManager.DepthBelowSoil;
                if (depthBelowSoil > 0f)
                {
                    string layerName = GetLayerNameForDepth(depthBelowSoil);
                    if (!string.IsNullOrEmpty(layerName))
                    {
                        text += $"\n<size=70%><color=#AAAAAA>{layerName}</color></size>";
                    }
                }
                else if (heightRel < 0f)
                {
                    // Below basement but not yet in soil zone
                    text += $"\n<size=70%><color=#888888>Shaft</color></size>";
                }
            }

            depthLabel.text = text;

            if (enableDebugLogs)
                Debug.Log($"[DepthDebugUI] Height = {heightRel:F2}m, Display = {displayValue:F1}m");
        }

        private string GetLayerNameForDepth(float depthBelowSoil)
        {
            // Check UndergroundTerrainManager for resource table
            var terrainManager = UndergroundTerrainManager.Instance ?? FindObjectOfType<UndergroundTerrainManager>();

            if (terrainManager != null && terrainManager.resourceTable != null)
            {
                var layer = terrainManager.resourceTable.GetLayerForDepth(depthBelowSoil);
                if (layer != null)
                    return layer.layerName;
            }

            // Fallback to hardcoded layer names using depth below soil
            if (depthBelowSoil <= 0f) return "Surface";
            if (depthBelowSoil < 15f) return "Layer 1: Soft Depth";
            if (depthBelowSoil < 35f) return "Layer 2: Hard Soil";
            if (depthBelowSoil < 65f) return "Layer 3: Heat & Pressure";
            if (depthBelowSoil < 105f) return "Layer 4: Crystal Roots";
            if (depthBelowSoil < 155f) return "Layer 5: Crystal Chamber";
            if (depthBelowSoil < 215f) return "Layer 6: Final Depth";
            return "Bedrock";
        }

        /// <summary>
        /// Manually set the display value (for testing).
        /// </summary>
        public void SetDepth(float depth)
        {
            HandleHeightChanged(depth);
        }
    }
}

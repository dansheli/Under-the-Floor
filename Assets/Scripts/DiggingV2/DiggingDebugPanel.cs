using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnderTheFloor.Managers;

namespace UnderTheFloor.DiggingV2
{
    /// <summary>
    /// Runtime debug panel for tweaking DiggingV2 parameters.
    /// Toggle with F3 key. Auto-creates UI if not assigned.
    /// DEV/DEBUG USE ONLY.
    /// </summary>
    public class DiggingDebugPanel : MonoBehaviour
    {
        [Header("Enable/Disable")]
        [Tooltip("Master toggle - if false, panel is completely disabled.")]
        public bool enableDebugPanel = true;

        [Tooltip("Start with panel visible.")]
        public bool startVisible = false;

        [Tooltip("Key to toggle panel visibility.")]
        public KeyCode toggleKey = KeyCode.F3;

        [Header("References (Auto-found if null)")]
        [SerializeField] private DiggingSystemV2 diggingSystem;
        [SerializeField] private ToolDigProfileLink toolProfileLink;

        [Header("UI Root (Auto-created if null)")]
        [SerializeField] private Canvas debugCanvas;
        [SerializeField] private GameObject panelRoot;

        // UI Elements (auto-created)
        private Slider radiusSlider;
        private Slider powerSlider;
        private Slider cooldownSlider;
        private Slider durationSlider;
        private Slider digDeepSlider;

        private TMP_Text radiusValueText;
        private TMP_Text powerValueText;
        private TMP_Text cooldownValueText;
        private TMP_Text durationValueText;
        private TMP_Text digDeepValueText;

        private TMP_Text currentDepthText;
        private TMP_Text currentLayerText;
        private TMP_Text lastDigResultText;
        private TMP_Text toolNameText;

        // Dig deep settings
        private float digDeepDepth = 10f;

        // State
        private DigToolProfile activeProfile;
        private DigResult lastDigResult;
        private bool panelVisible;

        // Original values (for reset)
        private float originalRadius;
        private float originalPower;
        private float originalCooldown;
        private float originalDuration;

        private void Awake()
        {
            if (!enableDebugPanel)
            {
                enabled = false;
                return;
            }
        }

        private void Start()
        {
            Debug.Log($"[DiggingDebugPanel] Start() called. enableDebugPanel={enableDebugPanel}, startVisible={startVisible}");

            if (!enableDebugPanel)
            {
                Debug.Log("[DiggingDebugPanel] Debug panel is DISABLED. Skipping initialization.");
                return;
            }

            // Auto-find references
            FindReferences();

            // Create UI if needed
            if (debugCanvas == null || panelRoot == null)
            {
                Debug.Log("[DiggingDebugPanel] Creating debug UI...");
                CreateDebugUI();
            }

            // Subscribe to dig events
            if (diggingSystem != null)
            {
                diggingSystem.OnDigCompleted += OnDigCompleted;
                Debug.Log("[DiggingDebugPanel] Subscribed to OnDigCompleted event.");
            }

            // Initialize panel state - FORCE visible if startVisible is true
            panelVisible = startVisible;
            if (panelRoot != null)
            {
                panelRoot.SetActive(panelVisible);
                Debug.Log($"[DiggingDebugPanel] Panel visibility set to: {panelVisible}");
            }
            else
            {
                Debug.LogError("[DiggingDebugPanel] panelRoot is NULL after CreateDebugUI!");
            }

            // Initialize sliders with current values
            RefreshSliderValues();

            Debug.Log($"[DiggingDebugPanel] Initialized. Press {toggleKey} to toggle. Panel visible: {panelVisible}");
        }

        private void OnDestroy()
        {
            // Unsubscribe from events
            if (diggingSystem != null)
            {
                diggingSystem.OnDigCompleted -= OnDigCompleted;
            }
        }

        private void FindReferences()
        {
            // Find DiggingSystemV2
            if (diggingSystem == null)
            {
                diggingSystem = DiggingSystemV2.Instance;
                if (diggingSystem == null)
                    diggingSystem = FindObjectOfType<DiggingSystemV2>();
            }

            // Find ToolDigProfileLink
            if (toolProfileLink == null)
            {
                toolProfileLink = FindObjectOfType<ToolDigProfileLink>();
            }

            // Only warn if we're in a scene that should have DiggingSystemV2
            // (skip warning in menu scenes, etc.)
            if (diggingSystem == null)
            {
                // Check if we're in a gameplay scene by looking for terrain
                var terrain = FindObjectOfType<UndergroundTerrainManager>();
                if (terrain != null)
                {
                    Debug.LogWarning("[DiggingDebugPanel] DiggingSystemV2 not found in gameplay scene!");
                }
            }
        }

        private void Update()
        {
            if (!enableDebugPanel)
                return;

            // Toggle visibility
            if (Input.GetKeyDown(toggleKey))
            {
                panelVisible = !panelVisible;
                if (panelRoot != null)
                    panelRoot.SetActive(panelVisible);

                if (panelVisible)
                    RefreshSliderValues();

                Debug.Log($"[DiggingDebugPanel] Panel {(panelVisible ? "SHOWN" : "HIDDEN")}");
            }

            // Update live info
            if (panelVisible)
            {
                UpdateLiveInfo();
            }
        }

        private void UpdateLiveInfo()
        {
            // Update current depth/layer from GameManager
            if (GameManager.Instance != null && currentDepthText != null)
            {
                currentDepthText.text = $"Depth: {GameManager.Instance.CurrentDepth}m";
            }

            if (currentLayerText != null)
            {
                int layer = lastDigResult.success ? lastDigResult.layerIndex : 0;
                currentLayerText.text = $"Layer: {layer}";
            }

            // Update tool name
            if (toolNameText != null)
            {
                var profile = GetActiveProfile();
                toolNameText.text = profile != null ? $"Tool: {profile.displayName}" : "Tool: None";
            }
        }

        private DigToolProfile GetActiveProfile()
        {
            // First try from digging system (most reliable)
            if (diggingSystem == null)
            {
                diggingSystem = DiggingSystemV2.Instance;
                if (diggingSystem == null)
                    diggingSystem = FindObjectOfType<DiggingSystemV2>();
            }

            if (diggingSystem != null)
            {
                var profile = diggingSystem.GetCurrentToolProfile();
                if (profile != null)
                    return profile;
            }

            // Fallback to tool profile link
            if (toolProfileLink == null)
            {
                toolProfileLink = FindObjectOfType<ToolDigProfileLink>();
            }

            if (toolProfileLink != null && toolProfileLink.HasValidProfile)
            {
                return toolProfileLink.profile;
            }

            // Last resort: find any ToolDigProfileLink with a valid profile
            var allLinks = FindObjectsOfType<ToolDigProfileLink>();
            foreach (var link in allLinks)
            {
                if (link.HasValidProfile)
                    return link.profile;
            }

            return null;
        }

        private void RefreshSliderValues()
        {
            activeProfile = GetActiveProfile();

            if (activeProfile != null)
            {
                // Store original values
                originalRadius = activeProfile.digRadius;
                originalPower = activeProfile.digPower;
                originalDuration = activeProfile.digDuration;

                // Update sliders
                if (radiusSlider != null)
                {
                    radiusSlider.value = activeProfile.digRadius;
                    UpdateRadiusText(activeProfile.digRadius);
                }

                if (powerSlider != null)
                {
                    powerSlider.value = activeProfile.digPower;
                    UpdatePowerText(activeProfile.digPower);
                }

                if (durationSlider != null)
                {
                    durationSlider.value = activeProfile.digDuration;
                    UpdateDurationText(activeProfile.digDuration);
                }
            }

            // Cooldown is on DiggingSystemV2
            if (diggingSystem != null)
            {
                originalCooldown = diggingSystem.digCooldown;

                if (cooldownSlider != null)
                {
                    cooldownSlider.value = diggingSystem.digCooldown;
                    UpdateCooldownText(diggingSystem.digCooldown);
                }
            }
        }

        private void OnDigCompleted(DigResult result)
        {
            lastDigResult = result;

            if (lastDigResultText != null)
            {
                if (result.success)
                {
                    lastDigResultText.text = $"Last Dig: {result.resourceAmount}x {result.resourceType}\n" +
                                            $"Depth: {result.resultingDepth:F1}m, Layer: {result.layerIndex}";
                }
                else
                {
                    lastDigResultText.text = "Last Dig: Failed";
                }
            }
        }

        #region Slider Callbacks

        private void OnRadiusChanged(float value)
        {
            // Re-fetch profile each time to ensure we have the current one
            var profile = GetActiveProfile();
            if (profile != null)
            {
                profile.digRadius = value;
                UpdateRadiusText(value);
                Debug.Log($"[DiggingDebugPanel] Radius set to {value:F2} on profile '{profile.name}'");
            }
            else
            {
                Debug.LogWarning("[DiggingDebugPanel] Cannot change radius - no active profile found!");
                UpdateRadiusText(value);
            }
        }

        private void OnPowerChanged(float value)
        {
            var profile = GetActiveProfile();
            if (profile != null)
            {
                profile.digPower = value;
                UpdatePowerText(value);
                Debug.Log($"[DiggingDebugPanel] Power set to {value:F2} on profile '{profile.name}'");
            }
            else
            {
                Debug.LogWarning("[DiggingDebugPanel] Cannot change power - no active profile found!");
                UpdatePowerText(value);
            }
        }

        private void OnCooldownChanged(float value)
        {
            if (diggingSystem != null)
            {
                diggingSystem.digCooldown = value;
                UpdateCooldownText(value);
                Debug.Log($"[DiggingDebugPanel] Cooldown set to {value:F2}s on DiggingSystemV2");
            }
            else
            {
                Debug.LogWarning("[DiggingDebugPanel] Cannot change cooldown - DiggingSystemV2 not found!");
                UpdateCooldownText(value);
            }
        }

        private void OnDurationChanged(float value)
        {
            var profile = GetActiveProfile();
            if (profile != null)
            {
                profile.digDuration = value;
                UpdateDurationText(value);
                Debug.Log($"[DiggingDebugPanel] Duration set to {value:F2}s on profile '{profile.name}'");
            }
            else
            {
                Debug.LogWarning("[DiggingDebugPanel] Cannot change duration - no active profile found!");
                UpdateDurationText(value);
            }
        }

        private void UpdateRadiusText(float value)
        {
            if (radiusValueText != null)
                radiusValueText.text = $"{value:F2}m";
        }

        private void UpdatePowerText(float value)
        {
            if (powerValueText != null)
                powerValueText.text = $"{value:F2}";
        }

        private void UpdateCooldownText(float value)
        {
            if (cooldownValueText != null)
                cooldownValueText.text = $"{value:F2}s";
        }

        private void UpdateDurationText(float value)
        {
            if (durationValueText != null)
                durationValueText.text = $"{value:F2}s";
        }

        #endregion

        #region UI Creation

        private void CreateDebugUI()
        {
            Debug.Log("[DiggingDebugPanel] Auto-creating debug UI...");

            // Create Canvas
            GameObject canvasObj = new GameObject("DiggingDebugCanvas");
            canvasObj.transform.SetParent(transform);
            debugCanvas = canvasObj.AddComponent<Canvas>();
            debugCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            debugCanvas.sortingOrder = 1000; // On top

            canvasObj.AddComponent<CanvasScaler>();
            canvasObj.AddComponent<GraphicRaycaster>();

            // Create Panel
            panelRoot = CreatePanel(canvasObj.transform);

            // Create title
            CreateLabel(panelRoot.transform, "DIGGING DEBUG (F3)", 18, FontStyles.Bold, new Vector2(0, -10));

            // Create tool name label
            toolNameText = CreateLabel(panelRoot.transform, "Tool: None", 12, FontStyles.Normal, new Vector2(0, -35));

            // Create sliders
            float yOffset = -65;
            float spacing = 55;

            // Radius slider
            CreateSliderRow(panelRoot.transform, "Radius:", 0.1f, 5f, 0.5f, yOffset, out radiusSlider, out radiusValueText, OnRadiusChanged);
            yOffset -= spacing;

            // Power slider
            CreateSliderRow(panelRoot.transform, "Power:", 0.1f, 5f, 0.8f, yOffset, out powerSlider, out powerValueText, OnPowerChanged);
            yOffset -= spacing;

            // Duration slider
            CreateSliderRow(panelRoot.transform, "Duration:", 0.0f, 2f, 0.5f, yOffset, out durationSlider, out durationValueText, OnDurationChanged);
            yOffset -= spacing;

            // Cooldown slider
            CreateSliderRow(panelRoot.transform, "Cooldown:", 0.0f, 2f, 0.3f, yOffset, out cooldownSlider, out cooldownValueText, OnCooldownChanged);
            yOffset -= spacing;

            // Separator
            yOffset -= 10;

            // Live info section
            CreateLabel(panelRoot.transform, "-- Live Info --", 12, FontStyles.Bold, new Vector2(0, yOffset));
            yOffset -= 25;

            currentDepthText = CreateLabel(panelRoot.transform, "Depth: 0m", 12, FontStyles.Normal, new Vector2(0, yOffset));
            yOffset -= 20;

            currentLayerText = CreateLabel(panelRoot.transform, "Layer: 0", 12, FontStyles.Normal, new Vector2(0, yOffset));
            yOffset -= 25;

            lastDigResultText = CreateLabel(panelRoot.transform, "Last Dig: --", 11, FontStyles.Normal, new Vector2(0, yOffset));
            lastDigResultText.alignment = TextAlignmentOptions.TopLeft;

            // Reset button
            yOffset -= 45;
            CreateButton(panelRoot.transform, "Reset to Original", yOffset, OnResetClicked);

            // Separator
            yOffset -= 40;
            CreateLabel(panelRoot.transform, "-- Quick Dig (Testing) --", 12, FontStyles.Bold, new Vector2(0, yOffset));
            yOffset -= 30;

            // Dig deep slider
            CreateSliderRow(panelRoot.transform, "Depth:", 1f, 50f, 10f, yOffset, out digDeepSlider, out digDeepValueText, OnDigDeepDepthChanged);
            yOffset -= 55;

            // Dig Deep button
            CreateButton(panelRoot.transform, "DIG DEEP NOW", yOffset, OnDigDeepClicked);
            yOffset -= 35;

            // Instant Clear button (no digging, just removes terrain)
            CreateButton(panelRoot.transform, "INSTANT CLEAR", yOffset, OnInstantClearClicked);

            Debug.Log("[DiggingDebugPanel] UI created successfully.");
        }

        private GameObject CreatePanel(Transform parent)
        {
            GameObject panel = new GameObject("DebugPanel");
            panel.transform.SetParent(parent, false);

            RectTransform rect = panel.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0, 1); // Top-left
            rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(10, -10);
            rect.sizeDelta = new Vector2(280, 600);

            Image bg = panel.AddComponent<Image>();
            bg.color = new Color(0.1f, 0.1f, 0.1f, 0.9f);

            // No layout - using manual positioning
            return panel;
        }

        private TMP_Text CreateLabel(Transform parent, string text, int fontSize, FontStyles style, Vector2 position)
        {
            GameObject labelObj = new GameObject("Label");
            labelObj.transform.SetParent(parent, false);

            RectTransform rect = labelObj.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0, 1);
            rect.anchorMax = new Vector2(1, 1);
            rect.pivot = new Vector2(0.5f, 1);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(-20, 25);

            TMP_Text label = labelObj.AddComponent<TextMeshProUGUI>();
            label.text = text;
            label.fontSize = fontSize;
            label.fontStyle = style;
            label.color = Color.white;
            label.alignment = TextAlignmentOptions.Center;

            return label;
        }

        private void CreateSliderRow(Transform parent, string labelText, float min, float max, float defaultValue,
            float yPos, out Slider slider, out TMP_Text valueText, UnityEngine.Events.UnityAction<float> callback)
        {
            // Container
            GameObject row = new GameObject("SliderRow");
            row.transform.SetParent(parent, false);

            RectTransform rowRect = row.AddComponent<RectTransform>();
            rowRect.anchorMin = new Vector2(0, 1);
            rowRect.anchorMax = new Vector2(1, 1);
            rowRect.pivot = new Vector2(0.5f, 1);
            rowRect.anchoredPosition = new Vector2(0, yPos);
            rowRect.sizeDelta = new Vector2(-20, 45);

            // Label
            GameObject labelObj = new GameObject("Label");
            labelObj.transform.SetParent(row.transform, false);

            RectTransform labelRect = labelObj.AddComponent<RectTransform>();
            labelRect.anchorMin = new Vector2(0, 0.5f);
            labelRect.anchorMax = new Vector2(0, 0.5f);
            labelRect.pivot = new Vector2(0, 0.5f);
            labelRect.anchoredPosition = new Vector2(5, 10);
            labelRect.sizeDelta = new Vector2(80, 20);

            TMP_Text label = labelObj.AddComponent<TextMeshProUGUI>();
            label.text = labelText;
            label.fontSize = 12;
            label.color = Color.white;
            label.alignment = TextAlignmentOptions.Left;

            // Value text
            GameObject valueObj = new GameObject("Value");
            valueObj.transform.SetParent(row.transform, false);

            RectTransform valueRect = valueObj.AddComponent<RectTransform>();
            valueRect.anchorMin = new Vector2(1, 0.5f);
            valueRect.anchorMax = new Vector2(1, 0.5f);
            valueRect.pivot = new Vector2(1, 0.5f);
            valueRect.anchoredPosition = new Vector2(-5, 10);
            valueRect.sizeDelta = new Vector2(60, 20);

            valueText = valueObj.AddComponent<TextMeshProUGUI>();
            valueText.text = $"{defaultValue:F2}";
            valueText.fontSize = 12;
            valueText.color = Color.cyan;
            valueText.alignment = TextAlignmentOptions.Right;

            // Slider
            slider = CreateSlider(row.transform, min, max, defaultValue);
            slider.onValueChanged.AddListener(callback);
        }

        private Slider CreateSlider(Transform parent, float min, float max, float defaultValue)
        {
            // Slider container
            GameObject sliderObj = new GameObject("Slider");
            sliderObj.transform.SetParent(parent, false);

            RectTransform sliderRect = sliderObj.AddComponent<RectTransform>();
            sliderRect.anchorMin = new Vector2(0, 0);
            sliderRect.anchorMax = new Vector2(1, 0);
            sliderRect.pivot = new Vector2(0.5f, 0);
            sliderRect.anchoredPosition = new Vector2(0, 0);
            sliderRect.sizeDelta = new Vector2(-20, 20);

            Slider slider = sliderObj.AddComponent<Slider>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.value = defaultValue;

            // Background
            GameObject bgObj = new GameObject("Background");
            bgObj.transform.SetParent(sliderObj.transform, false);

            RectTransform bgRect = bgObj.AddComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.sizeDelta = Vector2.zero;

            Image bgImage = bgObj.AddComponent<Image>();
            bgImage.color = new Color(0.3f, 0.3f, 0.3f, 1f);

            // Fill area
            GameObject fillArea = new GameObject("Fill Area");
            fillArea.transform.SetParent(sliderObj.transform, false);

            RectTransform fillAreaRect = fillArea.AddComponent<RectTransform>();
            fillAreaRect.anchorMin = new Vector2(0, 0.25f);
            fillAreaRect.anchorMax = new Vector2(1, 0.75f);
            fillAreaRect.offsetMin = new Vector2(5, 0);
            fillAreaRect.offsetMax = new Vector2(-5, 0);

            // Fill
            GameObject fillObj = new GameObject("Fill");
            fillObj.transform.SetParent(fillArea.transform, false);

            RectTransform fillRect = fillObj.AddComponent<RectTransform>();
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.sizeDelta = Vector2.zero;

            Image fillImage = fillObj.AddComponent<Image>();
            fillImage.color = new Color(0.2f, 0.6f, 1f, 1f);

            slider.fillRect = fillRect;

            // Handle area
            GameObject handleArea = new GameObject("Handle Slide Area");
            handleArea.transform.SetParent(sliderObj.transform, false);

            RectTransform handleAreaRect = handleArea.AddComponent<RectTransform>();
            handleAreaRect.anchorMin = Vector2.zero;
            handleAreaRect.anchorMax = Vector2.one;
            handleAreaRect.offsetMin = new Vector2(10, 0);
            handleAreaRect.offsetMax = new Vector2(-10, 0);

            // Handle
            GameObject handleObj = new GameObject("Handle");
            handleObj.transform.SetParent(handleArea.transform, false);

            RectTransform handleRect = handleObj.AddComponent<RectTransform>();
            handleRect.sizeDelta = new Vector2(20, 20);

            Image handleImage = handleObj.AddComponent<Image>();
            handleImage.color = Color.white;

            slider.handleRect = handleRect;
            slider.targetGraphic = handleImage;

            return slider;
        }

        private void CreateButton(Transform parent, string text, float yPos, UnityEngine.Events.UnityAction callback)
        {
            GameObject btnObj = new GameObject("ResetButton");
            btnObj.transform.SetParent(parent, false);

            RectTransform btnRect = btnObj.AddComponent<RectTransform>();
            btnRect.anchorMin = new Vector2(0.5f, 1);
            btnRect.anchorMax = new Vector2(0.5f, 1);
            btnRect.pivot = new Vector2(0.5f, 1);
            btnRect.anchoredPosition = new Vector2(0, yPos);
            btnRect.sizeDelta = new Vector2(150, 30);

            Image btnImage = btnObj.AddComponent<Image>();
            btnImage.color = new Color(0.3f, 0.3f, 0.5f, 1f);

            Button btn = btnObj.AddComponent<Button>();
            btn.targetGraphic = btnImage;
            btn.onClick.AddListener(callback);

            // Button text
            GameObject textObj = new GameObject("Text");
            textObj.transform.SetParent(btnObj.transform, false);

            RectTransform textRect = textObj.AddComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.sizeDelta = Vector2.zero;

            TMP_Text btnText = textObj.AddComponent<TextMeshProUGUI>();
            btnText.text = text;
            btnText.fontSize = 12;
            btnText.color = Color.white;
            btnText.alignment = TextAlignmentOptions.Center;
        }

        private void OnResetClicked()
        {
            Debug.Log("[DiggingDebugPanel] Resetting to original values...");

            if (activeProfile != null)
            {
                activeProfile.digRadius = originalRadius;
                activeProfile.digPower = originalPower;
                activeProfile.digDuration = originalDuration;
            }

            if (diggingSystem != null)
            {
                diggingSystem.digCooldown = originalCooldown;
            }

            RefreshSliderValues();
            Debug.Log("[DiggingDebugPanel] Values reset.");
        }

        private void OnDigDeepDepthChanged(float value)
        {
            digDeepDepth = value;
            if (digDeepValueText != null)
                digDeepValueText.text = $"{value:F1}m";
        }

        private void OnDigDeepClicked()
        {
            Debug.Log($"[DiggingDebugPanel] DIG DEEP clicked! Digging {digDeepDepth}m deep...");

            var terrainManager = UndergroundTerrainManager.Instance;
            if (terrainManager == null)
            {
                Debug.LogError("[DiggingDebugPanel] Cannot dig deep - UndergroundTerrainManager not found!");
                return;
            }

            // Get player position
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player == null)
            {
                player = GameObject.Find("Player");
            }

            if (player == null)
            {
                Debug.LogError("[DiggingDebugPanel] Cannot dig deep - Player not found!");
                return;
            }

            Vector3 startPos = player.transform.position;
            float digRadius = 1.5f; // Fixed radius for testing

            // Get the active tool profile for digging
            var profile = GetActiveProfile();
            if (profile == null)
            {
                // Create a temporary profile
                profile = ScriptableObject.CreateInstance<DigToolProfile>();
                profile.digRadius = digRadius;
                profile.digPower = 1f;
            }

            // Dig multiple times going down
            int digCount = 0;
            float currentDepth = startPos.y;
            float targetDepth = startPos.y - digDeepDepth;
            float stepSize = 0.5f; // Dig every 0.5m

            Debug.Log($"[DiggingDebugPanel] Starting from Y={currentDepth}, target Y={targetDepth}");

            while (currentDepth > targetDepth)
            {
                Vector3 digPoint = new Vector3(startPos.x, currentDepth, startPos.z);

                // Check bounds
                if (!terrainManager.IsInsideBounds(digPoint))
                {
                    Debug.Log($"[DiggingDebugPanel] Reached terrain bounds at Y={currentDepth}");
                    break;
                }

                // Perform dig
                DigResult result;
                terrainManager.TryDig(digPoint, profile, out result);

                if (result.success)
                {
                    digCount++;
                }

                currentDepth -= stepSize;
            }

            Debug.Log($"[DiggingDebugPanel] DIG DEEP complete! Performed {digCount} digs, reached depth Y={currentDepth}");

            // Update last dig result text
            if (lastDigResultText != null)
            {
                lastDigResultText.text = $"Quick Dig: {digCount} digs\nReached Y={currentDepth:F1}";
            }
        }

        private void OnInstantClearClicked()
        {
            Debug.Log($"[DiggingDebugPanel] INSTANT CLEAR clicked! Clearing {digDeepDepth}m of terrain...");

            var terrainManager = UndergroundTerrainManager.Instance;
            if (terrainManager == null)
            {
                Debug.LogError("[DiggingDebugPanel] Cannot clear terrain - UndergroundTerrainManager not found!");
                return;
            }

            // Get player position
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player == null)
            {
                player = GameObject.Find("Player");
            }

            if (player == null)
            {
                Debug.LogError("[DiggingDebugPanel] Cannot clear terrain - Player not found!");
                return;
            }

            Vector3 startPos = player.transform.position;
            float clearRadius = 3f; // Wide radius for clearing

            // Create a temporary profile with large radius for clearing
            var clearProfile = ScriptableObject.CreateInstance<DigToolProfile>();
            clearProfile.digRadius = clearRadius;
            clearProfile.digPower = 10f; // High power for instant clear

            // Clear in larger steps for instant effect
            float currentDepth = startPos.y;
            float targetDepth = startPos.y - digDeepDepth;
            float stepSize = clearRadius * 0.8f; // Larger steps for speed

            int clearCount = 0;

            while (currentDepth > targetDepth)
            {
                Vector3 clearPoint = new Vector3(startPos.x, currentDepth, startPos.z);

                // Check bounds
                if (!terrainManager.IsInsideBounds(clearPoint))
                {
                    break;
                }

                // Direct terrain removal (no dig result needed)
                DigResult result;
                terrainManager.TryDig(clearPoint, clearProfile, out result);
                clearCount++;

                currentDepth -= stepSize;
            }

            // Force terrain mesh regeneration
            Debug.Log($"[DiggingDebugPanel] INSTANT CLEAR complete! Cleared {clearCount} areas down to Y={currentDepth:F1}");

            // Update UI
            if (lastDigResultText != null)
            {
                lastDigResultText.text = $"Instant Clear: {digDeepDepth:F1}m\nCleared to Y={currentDepth:F1}";
            }

            // Cleanup temporary profile
            Destroy(clearProfile);
        }

        #endregion
    }
}

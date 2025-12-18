using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace UnderTheFloor.DiggingV2
{
    /// <summary>
    /// Automatically sets up the pickup interaction system at runtime.
    /// - Adds ResourcePickupInteractor to the player
    /// - Creates pickup prompt UI
    /// </summary>
    public class PickupSystemSetup : MonoBehaviour
    {
        [Header("Settings")]
        [Tooltip("Automatically setup on Start.")]
        public bool autoSetupOnStart = true;

        [Tooltip("Interaction range for pickups.")]
        public float interactionRange = 3f;

        [Tooltip("Key to press for pickup.")]
        public KeyCode pickupKey = KeyCode.E;

        [Header("UI Settings")]
        [Tooltip("Create pickup prompt UI automatically.")]
        public bool createPromptUI = true;

        [Tooltip("Font size for the prompt text.")]
        public int promptFontSize = 24;

        [Tooltip("Prompt position offset from center of screen.")]
        public Vector2 promptOffset = new Vector2(0, -100);

        [Header("Debug")]
        public bool enableDebugLogs = true;

        private static bool _hasInitialized = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _hasInitialized = false;
        }

        private void Awake()
        {
            if (_hasInitialized)
            {
                Destroy(gameObject);
                return;
            }
        }

        private void Start()
        {
            if (autoSetupOnStart && !_hasInitialized)
            {
                SetupPickupSystem();
                _hasInitialized = true;
            }
        }

        [ContextMenu("Setup Pickup System")]
        public void SetupPickupSystem()
        {
            if (enableDebugLogs)
                Debug.Log("[PickupSystemSetup] Setting up pickup interaction system...");

            // 1. Setup interactor on player
            SetupInteractor();

            // 2. Setup UI prompt
            if (createPromptUI)
            {
                SetupPromptUI();
            }

            // 3. Setup pickup merger (merges nearby same-type drops into stacks)
            SetupPickupMerger();

            if (enableDebugLogs)
                Debug.Log("[PickupSystemSetup] Pickup system setup complete!");
        }

        private void SetupPickupMerger()
        {
            // Check if already exists
            if (ResourcePickupMerger.Instance != null)
            {
                if (enableDebugLogs)
                    Debug.Log("[PickupSystemSetup] ResourcePickupMerger already exists.");
                return;
            }

            // Create merger object
            GameObject mergerObj = new GameObject("PickupMerger");
            var merger = mergerObj.AddComponent<ResourcePickupMerger>();

            if (enableDebugLogs)
                Debug.Log("[PickupSystemSetup] Created ResourcePickupMerger for stacking nearby drops.");
        }

        private void SetupInteractor()
        {
            // Find player
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player == null)
            {
                Debug.LogWarning("[PickupSystemSetup] Player not found! Interactor not added.");
                return;
            }

            // Check if already has interactor
            var interactor = player.GetComponent<ResourcePickupInteractor>();
            if (interactor != null)
            {
                if (enableDebugLogs)
                    Debug.Log("[PickupSystemSetup] ResourcePickupInteractor already exists on player.");
                return;
            }

            // Add interactor
            interactor = player.AddComponent<ResourcePickupInteractor>();
            interactor.playerCamera = Camera.main;
            interactor.interactionRange = interactionRange;
            interactor.pickupKey = pickupKey;
            interactor.enableDebugLogs = enableDebugLogs;

            if (enableDebugLogs)
                Debug.Log("[PickupSystemSetup] Added ResourcePickupInteractor to player.");
        }

        private void SetupPromptUI()
        {
            // Check if prompt UI already exists
            if (PickupPromptUI.Instance != null)
            {
                if (enableDebugLogs)
                    Debug.Log("[PickupSystemSetup] PickupPromptUI already exists.");
                return;
            }

            // Find or create UI canvas
            Canvas canvas = FindOrCreateCanvas();
            if (canvas == null)
            {
                Debug.LogWarning("[PickupSystemSetup] Could not find or create UI canvas!");
                return;
            }

            // Create prompt container
            GameObject promptObj = new GameObject("PickupPromptUI");
            promptObj.transform.SetParent(canvas.transform, false);

            // Add RectTransform and position
            RectTransform promptRect = promptObj.AddComponent<RectTransform>();
            promptRect.anchorMin = new Vector2(0.5f, 0.5f);
            promptRect.anchorMax = new Vector2(0.5f, 0.5f);
            promptRect.anchoredPosition = promptOffset;
            promptRect.sizeDelta = new Vector2(400, 50);

            // Add CanvasGroup for fading
            var canvasGroup = promptObj.AddComponent<CanvasGroup>();

            // Create background panel
            GameObject bgObj = new GameObject("Background");
            bgObj.transform.SetParent(promptObj.transform, false);
            RectTransform bgRect = bgObj.AddComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = new Vector2(-10, -5);
            bgRect.offsetMax = new Vector2(10, 5);

            Image bgImage = bgObj.AddComponent<Image>();
            bgImage.color = new Color(0, 0, 0, 0.7f);

            // Create text
            GameObject textObj = new GameObject("PromptText");
            textObj.transform.SetParent(promptObj.transform, false);
            RectTransform textRect = textObj.AddComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;

            // Try to use TextMeshPro, fall back to legacy Text
            TextMeshProUGUI tmpText = null;
            Text legacyText = null;

            // Check if TMP is available
            try
            {
                tmpText = textObj.AddComponent<TextMeshProUGUI>();
                tmpText.text = "[E] Pick up";
                tmpText.fontSize = promptFontSize;
                tmpText.alignment = TextAlignmentOptions.Center;
                tmpText.color = Color.white;

                if (enableDebugLogs)
                    Debug.Log("[PickupSystemSetup] Created prompt with TextMeshPro.");
            }
            catch
            {
                // TMP not available, use legacy Text
                legacyText = textObj.AddComponent<Text>();
                legacyText.text = "[E] Pick up";
                legacyText.fontSize = promptFontSize;
                legacyText.alignment = TextAnchor.MiddleCenter;
                legacyText.color = Color.white;

                // Try to find a default font
                Font defaultFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (defaultFont == null)
                    defaultFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
                if (defaultFont != null)
                    legacyText.font = defaultFont;

                if (enableDebugLogs)
                    Debug.Log("[PickupSystemSetup] Created prompt with legacy Text.");
            }

            // Add PickupPromptUI component
            var promptUI = promptObj.AddComponent<PickupPromptUI>();
            promptUI.promptContainer = promptObj;
            promptUI.promptText = tmpText;
            promptUI.legacyPromptText = legacyText;
            promptUI.animatePrompt = true;
            promptUI.fadeSpeed = 8f;

            // Initially hide
            promptObj.SetActive(false);

            if (enableDebugLogs)
                Debug.Log("[PickupSystemSetup] Created PickupPromptUI.");
        }

        private Canvas FindOrCreateCanvas()
        {
            // Try to find existing canvas
            Canvas canvas = FindObjectOfType<Canvas>();
            if (canvas != null)
                return canvas;

            // Try to find GameCanvas
            GameObject gameCanvas = GameObject.Find("GameCanvas");
            if (gameCanvas != null)
            {
                canvas = gameCanvas.GetComponent<Canvas>();
                if (canvas != null)
                    return canvas;
            }

            // Create new canvas
            GameObject canvasObj = new GameObject("PickupCanvas");
            canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100; // Above other UI

            canvasObj.AddComponent<CanvasScaler>();
            canvasObj.AddComponent<GraphicRaycaster>();

            if (enableDebugLogs)
                Debug.Log("[PickupSystemSetup] Created new Canvas for pickup UI.");

            return canvas;
        }

        /// <summary>
        /// Ensure pickup system is set up. Call from any script.
        /// </summary>
        public static void EnsureSetup()
        {
            if (_hasInitialized)
                return;

            // Look for existing setup
            PickupSystemSetup setup = FindObjectOfType<PickupSystemSetup>();
            if (setup != null)
            {
                setup.SetupPickupSystem();
            }
            else
            {
                // Create temporary setup
                GameObject setupObj = new GameObject("PickupSystemSetup_Temp");
                setup = setupObj.AddComponent<PickupSystemSetup>();
                setup.SetupPickupSystem();
                Destroy(setupObj, 1f);
            }

            _hasInitialized = true;
        }

        /// <summary>
        /// Auto-bootstrap: setup pickup system when Basement scene loads.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            // Only run if Basement exists (same check as DiggingV2RuntimeSetup)
            GameObject basement = GameObject.Find("Basement");
            if (basement == null)
            {
                return;
            }

            // Check if already setup
            if (_hasInitialized)
                return;

            // Check if setup component exists
            PickupSystemSetup existingSetup = FindObjectOfType<PickupSystemSetup>();
            if (existingSetup != null)
                return;

            // Create and attach to GameManager or Basement
            GameObject host = GameObject.Find("GameManager");
            if (host == null)
                host = basement;

            PickupSystemSetup setup = host.AddComponent<PickupSystemSetup>();
            setup.autoSetupOnStart = true;
            setup.enableDebugLogs = true;

            Debug.Log($"[PickupSystemSetup] AutoBootstrap: Added PickupSystemSetup to {host.name}");
        }
    }
}

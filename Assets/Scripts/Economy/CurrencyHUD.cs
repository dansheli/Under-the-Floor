using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace UnderTheFloor.Economy
{
    /// <summary>
    /// Displays the player's currency on the HUD.
    /// Auto-creates UI if needed, subscribes to CurrencyManager events.
    /// </summary>
    public class CurrencyHUD : MonoBehaviour
    {
        [Header("UI References")]
        [SerializeField] private GameObject currencyPanel;
        [SerializeField] private TextMeshProUGUI currencyText;
        [SerializeField] private Image currencyIcon;

        [Header("Settings")]
        [SerializeField] private bool autoCreateUI = true;
        [SerializeField] private Sprite customIcon;
        [SerializeField] private Color textColor = Color.yellow;
        [SerializeField] private Color panelColor = new Color(0, 0, 0, 0.6f);

        [Header("Position")]
        [SerializeField] private Vector2 anchoredPosition = new Vector2(-20, -80);

        [Header("Debug")]
        [SerializeField] private bool debugMode = true;

        public static CurrencyHUD Instance { get; private set; }

        private Canvas parentCanvas;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else
            {
                Destroy(gameObject);
                return;
            }
        }

        private void Start()
        {
            Debug.Log($"[CurrencyHUD] Start() called on '{gameObject.name}'");

            // Find parent canvas
            parentCanvas = GetComponentInParent<Canvas>();
            if (parentCanvas == null)
            {
                parentCanvas = FindObjectOfType<Canvas>();
                Debug.Log($"[CurrencyHUD] No parent canvas, found scene canvas: {(parentCanvas != null ? parentCanvas.name : "NULL")}");
            }
            else
            {
                Debug.Log($"[CurrencyHUD] Found parent canvas: {parentCanvas.name}");
            }

            if (autoCreateUI && currencyPanel == null)
            {
                Debug.Log("[CurrencyHUD] autoCreateUI=true, creating currency UI panel...");
                CreateCurrencyUI();
            }

            // Subscribe to currency changes
            if (CurrencyManager.Instance != null)
            {
                CurrencyManager.Instance.OnCurrencyChanged += OnCurrencyChanged;
                // Initialize with current value
                UpdateDisplay(CurrencyManager.Instance.CurrentAmount);
                Debug.Log($"[CurrencyHUD] Connected to CurrencyManager, current amount: {CurrencyManager.Instance.CurrentAmount}");
            }
            else
            {
                Debug.LogWarning("[CurrencyHUD] CurrencyManager.Instance is null, waiting...");
                StartCoroutine(WaitForCurrencyManager());
            }

            if (debugMode)
            {
                Debug.Log("[CurrencyHUD] Initialization complete");
            }
        }

        private System.Collections.IEnumerator WaitForCurrencyManager()
        {
            float timeout = 5f;
            float elapsed = 0f;

            while (CurrencyManager.Instance == null && elapsed < timeout)
            {
                yield return new WaitForSeconds(0.1f);
                elapsed += 0.1f;
            }

            if (CurrencyManager.Instance != null)
            {
                CurrencyManager.Instance.OnCurrencyChanged += OnCurrencyChanged;
                UpdateDisplay(CurrencyManager.Instance.CurrentAmount);

                if (debugMode)
                {
                    Debug.Log("[CurrencyHUD] Connected to CurrencyManager");
                }
            }
            else
            {
                Debug.LogWarning("[CurrencyHUD] CurrencyManager not found after timeout");
            }
        }

        private void OnDestroy()
        {
            if (CurrencyManager.Instance != null)
            {
                CurrencyManager.Instance.OnCurrencyChanged -= OnCurrencyChanged;
            }
        }

        private void CreateCurrencyUI()
        {
            if (parentCanvas == null)
            {
                Debug.LogError("[CurrencyHUD] No Canvas found!");
                return;
            }

            // Create panel
            currencyPanel = new GameObject("CurrencyPanel");
            currencyPanel.transform.SetParent(parentCanvas.transform, false);

            RectTransform panelRect = currencyPanel.AddComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(1, 1); // Top-right
            panelRect.anchorMax = new Vector2(1, 1);
            panelRect.pivot = new Vector2(1, 1);
            panelRect.anchoredPosition = anchoredPosition;
            panelRect.sizeDelta = new Vector2(160, 40);

            Image panelBg = currencyPanel.AddComponent<Image>();
            panelBg.color = panelColor;

            // Add horizontal layout
            HorizontalLayoutGroup layout = currencyPanel.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(10, 10, 5, 5);
            layout.spacing = 8;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = false;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            // Create icon
            GameObject iconObj = new GameObject("CurrencyIcon");
            iconObj.transform.SetParent(currencyPanel.transform, false);

            RectTransform iconRect = iconObj.AddComponent<RectTransform>();
            iconRect.sizeDelta = new Vector2(24, 24);

            currencyIcon = iconObj.AddComponent<Image>();
            if (customIcon != null)
            {
                currencyIcon.sprite = customIcon;
            }
            else
            {
                // Create a simple circle as placeholder
                currencyIcon.color = new Color(1f, 0.85f, 0.2f); // Gold color
            }

            LayoutElement iconLayout = iconObj.AddComponent<LayoutElement>();
            iconLayout.minWidth = 24;
            iconLayout.minHeight = 24;
            iconLayout.preferredWidth = 24;

            // Create text
            GameObject textObj = new GameObject("CurrencyText");
            textObj.transform.SetParent(currencyPanel.transform, false);

            currencyText = textObj.AddComponent<TextMeshProUGUI>();
            currencyText.text = "0";
            currencyText.fontSize = 20;
            currencyText.color = textColor;
            currencyText.alignment = TextAlignmentOptions.MidlineLeft;
            currencyText.fontStyle = FontStyles.Bold;

            LayoutElement textLayout = textObj.AddComponent<LayoutElement>();
            textLayout.minWidth = 80;
            textLayout.flexibleWidth = 1;

            if (debugMode)
            {
                Debug.Log("[CurrencyHUD] Created currency UI panel");
            }
        }

        private void OnCurrencyChanged(int newAmount)
        {
            UpdateDisplay(newAmount);
        }

        private void UpdateDisplay(int amount)
        {
            if (currencyText != null)
            {
                currencyText.text = $"{amount:N0}";
            }

            if (debugMode)
            {
                Debug.Log($"[CurrencyHUD] Updated display: {amount:N0}");
            }
        }

        /// <summary>
        /// Force refresh the display from CurrencyManager.
        /// </summary>
        public void Refresh()
        {
            if (CurrencyManager.Instance != null)
            {
                UpdateDisplay(CurrencyManager.Instance.CurrentAmount);
            }
        }

        /// <summary>
        /// Show or hide the currency panel.
        /// </summary>
        public void SetVisible(bool visible)
        {
            if (currencyPanel != null)
            {
                currencyPanel.SetActive(visible);
            }
        }
    }
}

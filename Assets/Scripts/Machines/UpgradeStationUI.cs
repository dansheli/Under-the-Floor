using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;
using UnderTheFloor.Crafting;
using UnderTheFloor.UI;
using UnderTheFloor.Economy;

namespace UnderTheFloor.Machines
{
    /// <summary>
    /// UpgradeStationUI manages the upgrade station interface.
    /// IMPORTANT: This UI should exist as a STATIC panel in the scene (under MachineUICanvas).
    /// The script only SHOWS/HIDES the existing panel and POPULATES upgrade buttons - it does NOT create the UI structure.
    /// Use "UnderTheFloor/Setup/Create Static Machine UI" in the Editor to create the panel structure.
    /// </summary>
    public class UpgradeStationUI : MonoBehaviour
    {
        [Header("Static UI References")]
        [Tooltip("Reference to the background overlay (should exist in scene)")]
        [SerializeField] private GameObject stationOverlay;
        [Tooltip("Reference to the main UpgradeStationPanel (should exist in scene)")]
        [SerializeField] private GameObject stationPanel;
        [Tooltip("Content transform for category tabs")]
        [SerializeField] private Transform categoryTabsContent;
        [Tooltip("Content transform for upgrade buttons (inside ScrollView)")]
        [SerializeField] private Transform upgradeListContent;
        [Tooltip("Prefab for category tabs")]
        [SerializeField] private GameObject categoryTabPrefab;
        [Tooltip("Prefab for upgrade buttons - assign from Assets/Prefabs/UI/RecipeButton or similar")]
        [SerializeField] private GameObject upgradeButtonPrefab;

        [Header("Credits Display")]
        [SerializeField] private TextMeshProUGUI creditsText;

        [Header("Upgrade Details")]
        [SerializeField] private GameObject detailsPanel;
        [SerializeField] private Image upgradeIcon;
        [SerializeField] private TextMeshProUGUI upgradeNameText;
        [SerializeField] private TextMeshProUGUI upgradeDescriptionText;
        [SerializeField] private TextMeshProUGUI currentLevelText;
        [SerializeField] private TextMeshProUGUI effectText;
        [SerializeField] private TextMeshProUGUI costText;
        [SerializeField] private Button purchaseButton;
        [SerializeField] private TextMeshProUGUI purchaseButtonText;

        [Header("Progress Bar")]
        [SerializeField] private Slider levelProgressBar;
        [SerializeField] private TextMeshProUGUI levelProgressText;

        [Header("Header")]
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private Button closeButton;

        public static UpgradeStationUI Instance { get; private set; }

        private UpgradeStation currentStation;
        private UpgradeCategory currentCategory = UpgradeCategory.Player;
        private UpgradeNode selectedUpgrade;
        private RuntimeUpgrade selectedRuntimeUpgrade;
        private List<GameObject> categoryTabs = new List<GameObject>();
        private List<GameObject> upgradeButtons = new List<GameObject>();

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else
            {
                Destroy(gameObject);
            }
        }

        private void Start()
        {
            Debug.Log("[UpgradeStationUI] Start() - Using static panel approach");

            // Validate static references
            ValidateReferences();

            // Setup button listeners
            if (closeButton != null)
            {
                closeButton.onClick.RemoveAllListeners();
                closeButton.onClick.AddListener(OnCloseClicked);
            }

            if (purchaseButton != null)
            {
                purchaseButton.onClick.RemoveAllListeners();
                purchaseButton.onClick.AddListener(OnPurchaseClicked);
            }

            // Hide panel at start
            HideUI();

            Debug.Log("[UpgradeStationUI] Initialization complete");
        }

        /// <summary>
        /// Validates that all required references are assigned.
        /// If references are missing, attempts to find them by name.
        /// </summary>
        private void ValidateReferences()
        {
            // Try to find stationPanel if not assigned
            if (stationPanel == null)
            {
                var canvas = GetComponentInParent<Canvas>();
                if (canvas != null)
                {
                    var panel = canvas.transform.Find("UpgradeStationPanel");
                    if (panel != null)
                    {
                        stationPanel = panel.gameObject;
                        Debug.Log("[UpgradeStationUI] Found UpgradeStationPanel via search");
                    }
                }
            }

            if (stationPanel == null)
            {
                Debug.LogError("[UpgradeStationUI] stationPanel is NOT assigned! Use 'UnderTheFloor/Setup/Create Static Machine UI' to create it.");
                return;
            }

            // Try to find categoryTabsContent if not assigned
            if (categoryTabsContent == null)
            {
                categoryTabsContent = FindChildRecursive(stationPanel.transform, "CategoryTabsContent");
                if (categoryTabsContent != null)
                {
                    Debug.Log("[UpgradeStationUI] Found CategoryTabsContent via search");
                }
            }

            // Try to find upgradeListContent if not assigned
            if (upgradeListContent == null)
            {
                upgradeListContent = FindChildRecursive(stationPanel.transform, "UpgradeListContent");
                if (upgradeListContent != null)
                {
                    Debug.Log("[UpgradeStationUI] Found UpgradeListContent via search");
                }
                else
                {
                    Debug.LogError("[UpgradeStationUI] upgradeListContent is NOT assigned!");
                }
            }

            // Try to find detailsPanel if not assigned
            if (detailsPanel == null)
            {
                var details = FindChildRecursive(stationPanel.transform, "DetailsPanel");
                if (details != null)
                {
                    detailsPanel = details.gameObject;
                    Debug.Log("[UpgradeStationUI] Found DetailsPanel via search");
                }
            }

            // Try to find other references
            if (upgradeNameText == null)
                upgradeNameText = FindChildComponent<TextMeshProUGUI>(stationPanel.transform, "UpgradeName");

            if (upgradeDescriptionText == null)
                upgradeDescriptionText = FindChildComponent<TextMeshProUGUI>(stationPanel.transform, "Description");

            if (currentLevelText == null)
                currentLevelText = FindChildComponent<TextMeshProUGUI>(stationPanel.transform, "CurrentLevel");

            if (effectText == null)
                effectText = FindChildComponent<TextMeshProUGUI>(stationPanel.transform, "EffectText");

            if (costText == null)
                costText = FindChildComponent<TextMeshProUGUI>(stationPanel.transform, "CostText");

            if (purchaseButton == null)
                purchaseButton = FindChildComponent<Button>(stationPanel.transform, "PurchaseButton");

            if (purchaseButtonText == null && purchaseButton != null)
                purchaseButtonText = purchaseButton.GetComponentInChildren<TextMeshProUGUI>();

            if (levelProgressBar == null)
                levelProgressBar = FindChildComponent<Slider>(stationPanel.transform, "LevelProgressBar");

            if (levelProgressText == null)
                levelProgressText = FindChildComponent<TextMeshProUGUI>(stationPanel.transform, "LevelProgressText");

            if (titleText == null)
                titleText = FindChildComponent<TextMeshProUGUI>(stationPanel.transform, "TitleText");

            if (closeButton == null)
                closeButton = FindChildComponent<Button>(stationPanel.transform, "CloseButton");

            Debug.Log($"[UpgradeStationUI] References validated - Panel: {stationPanel != null}, Content: {upgradeListContent != null}, Details: {detailsPanel != null}");
        }

        private Transform FindChildRecursive(Transform parent, string name)
        {
            var found = parent.Find(name);
            if (found != null) return found;

            foreach (Transform child in parent)
            {
                var result = FindChildRecursive(child, name);
                if (result != null) return result;
            }
            return null;
        }

        private T FindChildComponent<T>(Transform parent, string name) where T : Component
        {
            var found = FindChildRecursive(parent, name);
            return found?.GetComponent<T>();
        }

        public void ShowUI(UpgradeStation station)
        {
            Debug.Log($"[UpgradeStationUI] ========== ShowUI CALLED ==========");
            Debug.Log($"[UpgradeStationUI] Station name = {station?.StationName ?? "null"}");
            Debug.Log($"[UpgradeStationUI] Station has {station?.RuntimeUpgrades?.Count ?? 0} runtime upgrades");

            currentStation = station;

            // Validate references before showing
            if (stationPanel == null)
            {
                ValidateReferences();
            }

            if (stationPanel == null)
            {
                Debug.LogError("[UpgradeStationUI] Cannot show UI - stationPanel is NULL!");
                return;
            }

            // Show the overlay and panel
            if (stationOverlay != null)
            {
                stationOverlay.SetActive(true);
            }
            stationPanel.SetActive(true);

            // Update credits display immediately
            UpdateCreditsDisplay();

            // Update title
            if (titleText != null)
            {
                titleText.text = station.StationName;
            }

            // Subscribe to events
            station.OnUpgradeApplied += OnUpgradeApplied;

            // Subscribe to currency changes so UI updates when player earns/spends money
            if (CurrencyManager.Instance != null)
            {
                CurrencyManager.Instance.OnCurrencyChanged += OnCurrencyChanged;
            }

            // Create category tabs and show first category
            CreateCategoryTabs();
            SelectCategory(UpgradeCategory.Player);

            // Set global UI state to block gameplay input
            UIState.IsMachineUIOpen = true;

            Debug.Log("[UpgradeStationUI] ========== ShowUI COMPLETE ==========");
        }

        public void HideUI()
        {
            // Hide overlay and panel
            if (stationOverlay != null)
            {
                stationOverlay.SetActive(false);
            }
            if (stationPanel != null)
            {
                stationPanel.SetActive(false);
            }

            if (currentStation != null)
            {
                currentStation.OnUpgradeApplied -= OnUpgradeApplied;
            }

            // Unsubscribe from currency changes
            if (CurrencyManager.Instance != null)
            {
                CurrencyManager.Instance.OnCurrencyChanged -= OnCurrencyChanged;
            }

            currentStation = null;
            selectedUpgrade = null;
            selectedRuntimeUpgrade = null;

            // Clear global UI state to allow gameplay input
            UIState.IsMachineUIOpen = false;

            Debug.Log("[UpgradeStationUI] HideUI called");
        }

        /// <summary>
        /// Called when player's currency changes. Refreshes UI to update button states and cost display.
        /// </summary>
        private void OnCurrencyChanged(int newAmount)
        {
            // Update credits display in top bar
            UpdateCreditsDisplay();

            // Refresh the upgrade list to update button colors based on affordability
            RefreshUpgradeList();

            // If an upgrade is selected, refresh its details too
            if (selectedRuntimeUpgrade != null)
            {
                ShowRuntimeUpgradeDetails(selectedRuntimeUpgrade);
            }
            else if (selectedUpgrade != null)
            {
                ShowDetails(selectedUpgrade);
            }
        }

        /// <summary>
        /// Updates the credits display text in the top bar.
        /// </summary>
        private void UpdateCreditsDisplay()
        {
            if (creditsText != null && CurrencyManager.Instance != null)
            {
                int credits = CurrencyManager.Instance.CurrentAmount;
                creditsText.text = $"{credits:N0} Credits";
            }
        }

        private void CreateCategoryTabs()
        {
            // Clear existing tabs
            foreach (var tab in categoryTabs)
            {
                if (tab != null) Destroy(tab);
            }
            categoryTabs.Clear();

            if (categoryTabsContent == null) return;

            // Create tabs for each category
            foreach (UpgradeCategory category in System.Enum.GetValues(typeof(UpgradeCategory)))
            {
                CreateCategoryTab(category);
            }
        }

        private void CreateCategoryTab(UpgradeCategory category)
        {
            GameObject tabObj;

            if (categoryTabPrefab != null)
            {
                tabObj = Instantiate(categoryTabPrefab, categoryTabsContent);
                tabObj.name = $"Tab_{category}";
            }
            else
            {
                // Fallback: create modern vertical tab manually
                tabObj = new GameObject($"Tab_{category}");
                tabObj.transform.SetParent(categoryTabsContent, false);

                var rectTransform = tabObj.AddComponent<RectTransform>();
                rectTransform.sizeDelta = new Vector2(120, 42);

                // Add layout element for vertical layout group
                var layoutElement = tabObj.AddComponent<LayoutElement>();
                layoutElement.minHeight = 42;
                layoutElement.preferredHeight = 42;
                layoutElement.flexibleWidth = 1;

                var image = tabObj.AddComponent<Image>();
                image.color = new Color(0.12f, 0.14f, 0.18f, 0.9f);

                var button = tabObj.AddComponent<Button>();
                button.targetGraphic = image;

                // Selection indicator (left bar)
                var indicator = new GameObject("SelectionIndicator");
                indicator.transform.SetParent(tabObj.transform, false);
                var indicatorRect = indicator.AddComponent<RectTransform>();
                indicatorRect.anchorMin = new Vector2(0, 0);
                indicatorRect.anchorMax = new Vector2(0, 1);
                indicatorRect.pivot = new Vector2(0, 0.5f);
                indicatorRect.sizeDelta = new Vector2(4, 0);
                indicatorRect.anchoredPosition = Vector2.zero;
                var indicatorImage = indicator.AddComponent<Image>();
                indicatorImage.color = new Color(0.3f, 0.7f, 0.9f, 1f);
                indicator.SetActive(false); // Hidden by default

                // Tab text
                var textObj = new GameObject("Text");
                textObj.transform.SetParent(tabObj.transform, false);
                var text = textObj.AddComponent<TextMeshProUGUI>();

                if (text.font == null)
                {
                    text.font = TMP_Settings.defaultFontAsset;
                }

                text.fontSize = 13;
                text.fontStyle = FontStyles.Normal;
                text.alignment = TextAlignmentOptions.Left;
                text.color = new Color(0.7f, 0.75f, 0.85f, 1f);
                text.raycastTarget = false;

                var textRect = textObj.GetComponent<RectTransform>();
                textRect.anchorMin = Vector2.zero;
                textRect.anchorMax = Vector2.one;
                textRect.offsetMin = new Vector2(12, 0);
                textRect.offsetMax = new Vector2(-5, 0);
            }

            // Reset transform
            tabObj.transform.localPosition = Vector3.zero;
            tabObj.transform.localRotation = Quaternion.identity;
            tabObj.transform.localScale = Vector3.one;

            // Set tab text with friendly name
            var tabText = tabObj.GetComponentInChildren<TextMeshProUGUI>();
            if (tabText != null)
            {
                tabText.text = GetCategoryDisplayName(category);
            }

            // Setup click handler
            var btn = tabObj.GetComponent<Button>();
            if (btn != null)
            {
                UpgradeCategory capturedCategory = category;
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(() => SelectCategory(capturedCategory));
            }

            categoryTabs.Add(tabObj);
        }

        private string GetCategoryDisplayName(UpgradeCategory category)
        {
            switch (category)
            {
                case UpgradeCategory.Player: return "Player";
                case UpgradeCategory.Tools: return "Tools";
                case UpgradeCategory.Machines: return "Machines";
                case UpgradeCategory.Energy: return "Energy";
                case UpgradeCategory.Exploration: return "Exploration";
                default: return category.ToString();
            }
        }

        private void SelectCategory(UpgradeCategory category)
        {
            currentCategory = category;

            // Update tab visuals with modern selection indicator
            for (int i = 0; i < categoryTabs.Count; i++)
            {
                var tab = categoryTabs[i];
                bool isSelected = i == (int)category;

                // Update background color
                var image = tab.GetComponent<Image>();
                if (image != null)
                {
                    image.color = isSelected ?
                        new Color(0.18f, 0.22f, 0.28f, 1f) :
                        new Color(0.12f, 0.14f, 0.18f, 0.9f);
                }

                // Show/hide selection indicator
                var indicator = tab.transform.Find("SelectionIndicator");
                if (indicator != null)
                {
                    indicator.gameObject.SetActive(isSelected);
                }

                // Update text color
                var text = tab.GetComponentInChildren<TextMeshProUGUI>();
                if (text != null)
                {
                    text.color = isSelected ?
                        new Color(0.95f, 0.95f, 1f, 1f) :
                        new Color(0.6f, 0.65f, 0.75f, 1f);
                    text.fontStyle = isSelected ? FontStyles.Bold : FontStyles.Normal;
                }
            }

            RefreshUpgradeList();
            ClearDetails();
        }

        private void RefreshUpgradeList()
        {
            Debug.Log($"[UpgradeStationUI] === RefreshUpgradeList START (category: {currentCategory}) ===");

            // Clear existing buttons
            foreach (var btn in upgradeButtons)
            {
                if (btn != null) Destroy(btn);
            }
            upgradeButtons.Clear();

            if (currentStation == null)
            {
                Debug.LogError("[UpgradeStationUI] RefreshUpgradeList: currentStation is null!");
                return;
            }
            if (upgradeListContent == null)
            {
                Debug.LogError("[UpgradeStationUI] RefreshUpgradeList: upgradeListContent is null!");
                return;
            }

            // First add runtime upgrades for this category
            var runtimeUpgrades = currentStation.RuntimeUpgrades;
            int runtimeCount = 0;
            foreach (var upgrade in runtimeUpgrades)
            {
                if (upgrade.category == currentCategory)
                {
                    CreateRuntimeUpgradeButton(upgrade);
                    Debug.Log($"[UpgradeStationUI] Created button for runtime upgrade: {upgrade.upgradeName}");
                    runtimeCount++;
                }
            }

            // Then add ScriptableObject upgrades
            var soUpgrades = currentStation.GetUpgradesForCategory(currentCategory);
            foreach (var upgrade in soUpgrades)
            {
                CreateUpgradeButton(upgrade);
                Debug.Log($"[UpgradeStationUI] Created button for SO upgrade: {upgrade.upgradeName}");
            }

            // Force layout rebuild
            var contentRect = upgradeListContent.GetComponent<RectTransform>();
            if (contentRect != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);
                Canvas.ForceUpdateCanvases();
            }

            Debug.Log($"[UpgradeStationUI] === RefreshUpgradeList COMPLETE: {upgradeButtons.Count} buttons ({runtimeCount} runtime, {soUpgrades.Count} SO) ===");
        }

        private void CreateRuntimeUpgradeButton(RuntimeUpgrade upgrade)
        {
            GameObject buttonObj;

            if (upgradeButtonPrefab != null)
            {
                buttonObj = Instantiate(upgradeButtonPrefab, upgradeListContent);
                buttonObj.name = $"Upgrade_{upgrade.upgradeName}";
            }
            else
            {
                // Fallback: create modern upgrade card manually
                buttonObj = new GameObject($"Upgrade_{upgrade.upgradeName}");
                buttonObj.transform.SetParent(upgradeListContent, false);

                var rectTransform = buttonObj.AddComponent<RectTransform>();
                rectTransform.sizeDelta = new Vector2(250, 72);

                // Add LayoutElement so VerticalLayoutGroup respects the height
                var layoutElement = buttonObj.AddComponent<LayoutElement>();
                layoutElement.minHeight = 72;
                layoutElement.preferredHeight = 72;
                layoutElement.flexibleWidth = 1;

                var image = buttonObj.AddComponent<Image>();
                var button = buttonObj.AddComponent<Button>();
                button.targetGraphic = image;

                // Name text (top)
                var nameObj = new GameObject("NameText");
                nameObj.transform.SetParent(buttonObj.transform, false);
                var nameText = nameObj.AddComponent<TextMeshProUGUI>();
                if (nameText.font == null) nameText.font = TMP_Settings.defaultFontAsset;
                nameText.fontSize = 14;
                nameText.fontStyle = FontStyles.Bold;
                nameText.alignment = TextAlignmentOptions.Left;
                nameText.color = new Color(0.95f, 0.95f, 1f, 1f);
                nameText.raycastTarget = false;
                var nameRect = nameObj.GetComponent<RectTransform>();
                nameRect.anchorMin = new Vector2(0, 0.55f);
                nameRect.anchorMax = new Vector2(0.75f, 1);
                nameRect.offsetMin = new Vector2(12, 0);
                nameRect.offsetMax = new Vector2(-5, -8);

                // Level text (top right)
                var levelObj = new GameObject("LevelText");
                levelObj.transform.SetParent(buttonObj.transform, false);
                var levelText = levelObj.AddComponent<TextMeshProUGUI>();
                if (levelText.font == null) levelText.font = TMP_Settings.defaultFontAsset;
                levelText.fontSize = 11;
                levelText.alignment = TextAlignmentOptions.Right;
                levelText.color = new Color(0.5f, 0.75f, 0.9f, 1f);
                levelText.raycastTarget = false;
                var levelRect = levelObj.GetComponent<RectTransform>();
                levelRect.anchorMin = new Vector2(0.75f, 0.55f);
                levelRect.anchorMax = new Vector2(1, 1);
                levelRect.offsetMin = new Vector2(0, 0);
                levelRect.offsetMax = new Vector2(-10, -8);

                // Cost text (bottom)
                var costObj = new GameObject("CostText");
                costObj.transform.SetParent(buttonObj.transform, false);
                var costText = costObj.AddComponent<TextMeshProUGUI>();
                if (costText.font == null) costText.font = TMP_Settings.defaultFontAsset;
                costText.fontSize = 11;
                costText.alignment = TextAlignmentOptions.Left;
                costText.color = new Color(1f, 0.85f, 0.3f, 1f);
                costText.raycastTarget = false;
                var costRect = costObj.GetComponent<RectTransform>();
                costRect.anchorMin = new Vector2(0, 0);
                costRect.anchorMax = new Vector2(1, 0.45f);
                costRect.offsetMin = new Vector2(12, 6);
                costRect.offsetMax = new Vector2(-10, 0);

                // Selection indicator (left bar)
                var indicator = new GameObject("SelectionIndicator");
                indicator.transform.SetParent(buttonObj.transform, false);
                var indicatorRect = indicator.AddComponent<RectTransform>();
                indicatorRect.anchorMin = new Vector2(0, 0);
                indicatorRect.anchorMax = new Vector2(0, 1);
                indicatorRect.pivot = new Vector2(0, 0.5f);
                indicatorRect.sizeDelta = new Vector2(3, 0);
                indicatorRect.anchoredPosition = Vector2.zero;
                var indicatorImage = indicator.AddComponent<Image>();
                indicatorImage.color = new Color(0.3f, 0.8f, 0.5f, 1f);
                indicator.SetActive(false);
            }

            // Reset transform
            buttonObj.transform.localPosition = Vector3.zero;
            buttonObj.transform.localRotation = Quaternion.identity;
            buttonObj.transform.localScale = Vector3.one;

            // Set card color based on state
            var img = buttonObj.GetComponent<Image>();
            if (img != null)
            {
                if (upgrade.IsMaxLevel)
                {
                    img.color = new Color(0.12f, 0.20f, 0.14f, 0.95f); // Green tint - maxed
                }
                else if (currentStation.CanPurchaseRuntimeUpgrade(upgrade))
                {
                    img.color = new Color(0.14f, 0.16f, 0.20f, 0.95f); // Blue-gray - available
                }
                else
                {
                    img.color = new Color(0.18f, 0.14f, 0.14f, 0.95f); // Red tint - locked
                }
            }

            // Set card text elements
            var nameTextComp = buttonObj.transform.Find("NameText")?.GetComponent<TextMeshProUGUI>();
            var levelTextComp = buttonObj.transform.Find("LevelText")?.GetComponent<TextMeshProUGUI>();
            var costTextComp = buttonObj.transform.Find("CostText")?.GetComponent<TextMeshProUGUI>();

            if (nameTextComp != null)
            {
                nameTextComp.text = upgrade.upgradeName;
            }

            if (levelTextComp != null)
            {
                levelTextComp.text = upgrade.IsMaxLevel ? "MAX" : $"Lv {upgrade.currentLevel}/{upgrade.maxLevel}";
                levelTextComp.color = upgrade.IsMaxLevel ?
                    new Color(0.3f, 0.9f, 0.5f, 1f) :
                    new Color(0.5f, 0.75f, 0.9f, 1f);
            }

            if (costTextComp != null)
            {
                if (upgrade.IsMaxLevel)
                {
                    costTextComp.text = "Fully Upgraded";
                    costTextComp.color = new Color(0.3f, 0.9f, 0.5f, 1f);
                }
                else
                {
                    int cost = upgrade.GetNextLevelCreditCost();
                    bool canAfford = CurrencyManager.Instance != null && CurrencyManager.Instance.CanAfford(cost);
                    costTextComp.text = $"{cost} Credits";
                    costTextComp.color = canAfford ?
                        new Color(1f, 0.85f, 0.3f, 1f) :
                        new Color(0.9f, 0.4f, 0.3f, 1f);
                }
            }

            // Legacy: If no child elements, fall back to single text
            if (nameTextComp == null)
            {
                var buttonText = buttonObj.GetComponentInChildren<TextMeshProUGUI>();
                if (buttonText != null)
                {
                    string status = upgrade.IsMaxLevel ? "MAX" : $"Lv {upgrade.currentLevel}/{upgrade.maxLevel}";
                    buttonText.text = $"{upgrade.upgradeName}\n<size=10>{status}</size>";
                }
            }

            // Setup click handler
            var btn = buttonObj.GetComponent<Button>();
            if (btn != null)
            {
                RuntimeUpgrade capturedUpgrade = upgrade;
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(() => SelectRuntimeUpgrade(capturedUpgrade));
            }

            upgradeButtons.Add(buttonObj);
        }

        private void SelectRuntimeUpgrade(RuntimeUpgrade upgrade)
        {
            Debug.Log($"[UpgradeStationUI] Selected runtime upgrade: {upgrade.upgradeName}");
            selectedRuntimeUpgrade = upgrade;
            selectedUpgrade = null;

            // Update selection visuals on all upgrade cards
            UpdateUpgradeCardSelection(upgrade.upgradeName);

            ShowRuntimeUpgradeDetails(upgrade);
        }

        private void UpdateUpgradeCardSelection(string selectedName)
        {
            foreach (var cardObj in upgradeButtons)
            {
                if (cardObj == null) continue;

                bool isSelected = cardObj.name == $"Upgrade_{selectedName}";

                // Show/hide selection indicator
                var indicator = cardObj.transform.Find("SelectionIndicator");
                if (indicator != null)
                {
                    indicator.gameObject.SetActive(isSelected);
                }

                // Slightly highlight selected card background
                var img = cardObj.GetComponent<Image>();
                if (img != null && isSelected)
                {
                    // Make the selected card slightly brighter
                    Color current = img.color;
                    img.color = new Color(
                        Mathf.Min(1f, current.r + 0.05f),
                        Mathf.Min(1f, current.g + 0.05f),
                        Mathf.Min(1f, current.b + 0.08f),
                        current.a
                    );
                }
            }
        }

        private void ShowRuntimeUpgradeDetails(RuntimeUpgrade upgrade)
        {
            if (detailsPanel != null)
            {
                detailsPanel.SetActive(true);
            }

            if (upgradeNameText != null)
            {
                upgradeNameText.text = upgrade.upgradeName;
            }

            if (upgradeDescriptionText != null)
            {
                upgradeDescriptionText.text = upgrade.description;
            }

            if (currentLevelText != null)
            {
                string status = upgrade.IsMaxLevel ? "MAX LEVEL" : $"Level {upgrade.currentLevel} / {upgrade.maxLevel}";
                currentLevelText.text = status;
            }

            if (effectText != null)
            {
                effectText.text = GetUpgradeEffectDescription(upgrade);
            }

            if (costText != null)
            {
                if (upgrade.IsMaxLevel)
                {
                    costText.text = "<color=green>Upgrade Complete!</color>";
                }
                else
                {
                    int cost = upgrade.GetNextLevelCreditCost();
                    bool canAfford = CurrencyManager.Instance != null && CurrencyManager.Instance.CanAfford(cost);
                    string costColor = canAfford ? "yellow" : "red";
                    costText.text = $"<color={costColor}>Cost: {cost} Credits</color>";
                }
            }

            if (levelProgressBar != null)
            {
                levelProgressBar.value = (float)upgrade.currentLevel / upgrade.maxLevel;
            }

            if (levelProgressText != null)
            {
                levelProgressText.text = $"{upgrade.currentLevel}/{upgrade.maxLevel}";
            }

            UpdateRuntimePurchaseButton(upgrade);
        }

        /// <summary>
        /// Gets a formatted effect description for the upgrade, showing current and next values
        /// with type-specific formatting.
        /// </summary>
        private string GetUpgradeEffectDescription(RuntimeUpgrade upgrade)
        {
            float current = upgrade.GetCurrentValue();
            float next = upgrade.GetNextValue();

            if (upgrade.IsMaxLevel)
            {
                // Show max level effect
                switch (upgrade.upgradeType)
                {
                    case UpgradeType.DigSpeed:
                        return $"<color=#80FF80>Current: x{current:F2} speed (MAX)</color>";
                    case UpgradeType.InventorySize:
                        return $"<color=#80FF80>Current: {current:F0} slots (MAX)</color>";
                    case UpgradeType.LightRadius:
                        return $"<color=#80FF80>Current: {current:F1}m radius (MAX)</color>";
                    case UpgradeType.MoveSpeed:
                        return $"<color=#80FF80>Current: {current:F1} speed (MAX)</color>";
                    case UpgradeType.EnergyCapacity:
                        return $"<color=#80FF80>Current: {current:F0} energy (MAX)</color>";
                    case UpgradeType.ToolTier:
                        string maxToolName = UpgradeStation.GetToolNameForLevel(upgrade.currentLevel);
                        return $"<color=#80FF80>Current: {maxToolName} (Power {current:F1}) (MAX)</color>";
                    default:
                        return $"<color=#80FF80>Current: {current:F1} (MAX)</color>";
                }
            }

            // Show current -> next effect
            switch (upgrade.upgradeType)
            {
                case UpgradeType.DigSpeed:
                    return $"Current: x{current:F2} speed\n<color=#80FFFF>Next: x{next:F2} speed</color>";
                case UpgradeType.InventorySize:
                    return $"Current: {current:F0} slots\n<color=#80FFFF>Next: {next:F0} slots</color>";
                case UpgradeType.LightRadius:
                    return $"Current: {current:F1}m radius\n<color=#80FFFF>Next: {next:F1}m radius</color>";
                case UpgradeType.MoveSpeed:
                    return $"Current: {current:F1} speed\n<color=#80FFFF>Next: {next:F1} speed</color>";
                case UpgradeType.EnergyCapacity:
                    return $"Current: {current:F0} energy\n<color=#80FFFF>Next: {next:F0} energy</color>";
                case UpgradeType.ToolTier:
                    string currentToolName = UpgradeStation.GetToolNameForLevel(upgrade.currentLevel);
                    string nextToolName = UpgradeStation.GetToolNameForLevel(upgrade.currentLevel + 1);
                    float currentPower = UpgradeStation.GetToolPowerForLevel(upgrade.currentLevel);
                    float nextPower = UpgradeStation.GetToolPowerForLevel(upgrade.currentLevel + 1);
                    return $"Current: {currentToolName} (Power {currentPower:F1})\n<color=#80FFFF>Next: {nextToolName} (Power {nextPower:F1})</color>";
                default:
                    return $"Current: {current:F1}\n<color=#80FFFF>Next: {next:F1}</color>";
            }
        }

        private void UpdateRuntimePurchaseButton(RuntimeUpgrade upgrade)
        {
            if (purchaseButton == null) return;

            bool canPurchase = !upgrade.IsMaxLevel &&
                              currentStation != null &&
                              currentStation.CanPurchaseRuntimeUpgrade(upgrade);

            purchaseButton.interactable = canPurchase;

            if (purchaseButtonText != null)
            {
                if (upgrade.IsMaxLevel)
                {
                    purchaseButtonText.text = "Maxed";
                }
                else
                {
                    purchaseButtonText.text = canPurchase ? "Upgrade" : "Insufficient Credits";
                }
            }
        }

        private void CreateUpgradeButton(UpgradeNode upgrade)
        {
            GameObject buttonObj;

            if (upgradeButtonPrefab != null)
            {
                buttonObj = Instantiate(upgradeButtonPrefab, upgradeListContent);
                buttonObj.name = $"Upgrade_{upgrade.upgradeName}";
            }
            else
            {
                // Fallback: create button manually
                buttonObj = new GameObject($"Upgrade_{upgrade.upgradeName}");
                buttonObj.transform.SetParent(upgradeListContent, false);

                var rectTransform = buttonObj.AddComponent<RectTransform>();
                rectTransform.sizeDelta = new Vector2(180, 60);

                // Add LayoutElement
                var layoutElement = buttonObj.AddComponent<LayoutElement>();
                layoutElement.minHeight = 60;
                layoutElement.preferredHeight = 60;
                layoutElement.flexibleWidth = 1;

                var image = buttonObj.AddComponent<Image>();
                var button = buttonObj.AddComponent<Button>();
                button.targetGraphic = image;

                var textObj = new GameObject("Text");
                textObj.transform.SetParent(buttonObj.transform, false);
                var text = textObj.AddComponent<TextMeshProUGUI>();

                if (text.font == null)
                {
                    text.font = TMP_Settings.defaultFontAsset;
                }

                text.fontSize = 11;
                text.alignment = TextAlignmentOptions.Center;
                text.color = Color.white;
                text.raycastTarget = false;

                var textRect = textObj.GetComponent<RectTransform>();
                textRect.anchorMin = Vector2.zero;
                textRect.anchorMax = Vector2.one;
                textRect.offsetMin = new Vector2(5, 5);
                textRect.offsetMax = new Vector2(-5, -5);
            }

            // Reset transform
            buttonObj.transform.localPosition = Vector3.zero;
            buttonObj.transform.localRotation = Quaternion.identity;
            buttonObj.transform.localScale = Vector3.one;

            // Set button color based on state
            var img = buttonObj.GetComponent<Image>();
            if (img != null)
            {
                if (upgrade.IsMaxLevel)
                {
                    img.color = new Color(0.2f, 0.4f, 0.2f, 0.9f); // Green - maxed
                }
                else if (currentStation.CanPurchaseUpgrade(upgrade))
                {
                    img.color = new Color(0.3f, 0.35f, 0.2f, 0.9f); // Yellow-ish - available
                }
                else
                {
                    img.color = new Color(0.3f, 0.25f, 0.25f, 0.9f); // Red-ish - locked
                }
            }

            // Set button text
            var buttonText = buttonObj.GetComponentInChildren<TextMeshProUGUI>();
            if (buttonText != null)
            {
                string levelStr = upgrade.IsMaxLevel ? "MAX" : $"{upgrade.currentLevel}/{upgrade.maxLevel}";
                buttonText.text = $"{upgrade.upgradeName}\n<size=10>[{levelStr}]</size>";
            }

            // Setup click handler
            var btn = buttonObj.GetComponent<Button>();
            if (btn != null)
            {
                UpgradeNode capturedUpgrade = upgrade;
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(() => SelectUpgrade(capturedUpgrade));
            }

            upgradeButtons.Add(buttonObj);
        }

        private void SelectUpgrade(UpgradeNode upgrade)
        {
            selectedUpgrade = upgrade;
            selectedRuntimeUpgrade = null;
            ShowDetails(upgrade);
        }

        private void ShowDetails(UpgradeNode upgrade)
        {
            if (detailsPanel != null)
            {
                detailsPanel.SetActive(true);
            }

            if (upgradeIcon != null)
            {
                upgradeIcon.sprite = upgrade.icon;
                upgradeIcon.gameObject.SetActive(upgrade.icon != null);
            }

            if (upgradeNameText != null)
            {
                upgradeNameText.text = upgrade.upgradeName;
            }

            if (upgradeDescriptionText != null)
            {
                upgradeDescriptionText.text = upgrade.description;
            }

            if (currentLevelText != null)
            {
                if (upgrade.IsMaxLevel)
                {
                    currentLevelText.text = $"Level: {upgrade.currentLevel} (MAX)";
                }
                else
                {
                    currentLevelText.text = $"Level: {upgrade.currentLevel} / {upgrade.maxLevel}";
                }
            }

            if (effectText != null)
            {
                float currentValue = upgrade.GetCurrentValue();
                float nextValue = upgrade.GetNextValue();

                if (upgrade.IsMaxLevel)
                {
                    effectText.text = $"Effect: {currentValue:F2}";
                }
                else
                {
                    effectText.text = $"Current: {currentValue:F2}\nNext Level: {nextValue:F2}";
                }
            }

            if (costText != null)
            {
                if (upgrade.IsMaxLevel)
                {
                    costText.text = "Fully Upgraded";
                }
                else
                {
                    costText.text = GetFormattedCost(upgrade);
                }
            }

            // Level progress
            if (levelProgressBar != null)
            {
                levelProgressBar.maxValue = upgrade.maxLevel;
                levelProgressBar.value = upgrade.currentLevel;
            }

            if (levelProgressText != null)
            {
                levelProgressText.text = $"{upgrade.currentLevel} / {upgrade.maxLevel}";
            }

            UpdatePurchaseButton(upgrade);
        }

        private string GetFormattedCost(UpgradeNode upgrade)
        {
            var inventory = Inventory.InventorySystem.Instance;
            var costs = upgrade.GetCostForNextLevel();

            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.AppendLine("<b>Cost for Next Level:</b>");

            foreach (var cost in costs)
            {
                int have = inventory != null ? inventory.GetResourceCount(cost.resourceType) : 0;
                string color = have >= cost.amount ? "green" : "red";
                sb.AppendLine($"<color={color}>{cost.resourceType}: {have}/{cost.amount}</color>");
            }

            // Check prerequisites
            if (upgrade.requiredUpgradeIds.Count > 0)
            {
                sb.AppendLine("\n<b>Prerequisites:</b>");
                foreach (var prereqId in upgrade.requiredUpgradeIds)
                {
                    bool unlocked = currentStation.IsUpgradeUnlocked(prereqId);
                    string color = unlocked ? "green" : "red";
                    string status = unlocked ? "Unlocked" : "Required";
                    sb.AppendLine($"<color={color}>{prereqId}: {status}</color>");
                }
            }

            return sb.ToString();
        }

        private void UpdatePurchaseButton(UpgradeNode upgrade)
        {
            if (purchaseButton == null) return;

            if (upgrade.IsMaxLevel)
            {
                purchaseButton.interactable = false;
                if (purchaseButtonText != null)
                {
                    purchaseButtonText.text = "Maxed Out";
                }
            }
            else
            {
                bool canPurchase = currentStation != null &&
                                  currentStation.CanPurchaseUpgrade(upgrade);

                purchaseButton.interactable = canPurchase;

                if (purchaseButtonText != null)
                {
                    purchaseButtonText.text = canPurchase ? "Purchase Upgrade" : "Cannot Afford";
                }
            }
        }

        private void ClearDetails()
        {
            selectedUpgrade = null;
            selectedRuntimeUpgrade = null;

            if (detailsPanel != null)
            {
                detailsPanel.SetActive(false);
            }
        }

        private void OnPurchaseClicked()
        {
            Debug.Log("[UpgradeStationUI] Purchase button clicked");

            // Handle runtime upgrade
            if (selectedRuntimeUpgrade != null && currentStation != null)
            {
                Debug.Log($"[UpgradeStationUI] Purchasing runtime upgrade: {selectedRuntimeUpgrade.upgradeName}");

                if (currentStation.PurchaseRuntimeUpgrade(selectedRuntimeUpgrade))
                {
                    Debug.Log("[UpgradeStationUI] Upgrade SUCCESS!");
                    RefreshUpgradeList();
                    ShowRuntimeUpgradeDetails(selectedRuntimeUpgrade);
                }
                else
                {
                    Debug.Log("[UpgradeStationUI] Upgrade FAILED - insufficient resources");
                }
                return;
            }

            // Handle SO upgrade
            if (selectedUpgrade == null || currentStation == null) return;

            currentStation.PurchaseUpgrade(selectedUpgrade);
        }

        private void OnUpgradeApplied(UpgradeNode upgrade)
        {
            RefreshUpgradeList();

            if (selectedUpgrade != null)
            {
                ShowDetails(selectedUpgrade);
            }
        }

        private void OnCloseClicked()
        {
            if (currentStation != null)
            {
                currentStation.CloseStation();
            }
            else
            {
                HideUI();
            }
        }
    }
}

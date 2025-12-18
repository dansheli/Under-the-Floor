using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using System.Collections.Generic;
using UnderTheFloor.UI;
using UnderTheFloor.Inventory;
using UnderTheFloor.Crafting;
using UnderTheFloor.World;

namespace UnderTheFloor.Economy
{
    /// <summary>
    /// Data class for sellable items displayed in the terminal.
    /// </summary>
    public class SellableItem
    {
        public ItemSO item;
        public int totalAmount;
        public int sellPrice;

        public SellableItem(ItemSO item, int amount)
        {
            this.item = item;
            this.totalAmount = amount;
            this.sellPrice = item.sellPrice;
        }
    }

    /// <summary>
    /// UI for the Trade Terminal - allows players to sell items for currency.
    /// Binds to existing UI hierarchy in the scene - does NOT auto-create UI.
    /// </summary>
    public class TradeTerminalUI : MonoBehaviour
    {
        [Header("Main Panel")]
        [SerializeField] private GameObject terminalPanel;
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private Button closeButton;

        [Header("Item List (Left Side)")]
        [SerializeField] private Transform itemListContent;
        [SerializeField] private GameObject itemButtonPrefab;
        [SerializeField] private ScrollRect itemListScrollRect;

        [Header("Details Panel (Right Side)")]
        [SerializeField] private GameObject detailsPanel;
        [SerializeField] private Image detailIcon;
        [SerializeField] private TextMeshProUGUI detailName;
        [SerializeField] private TextMeshProUGUI detailOwned;
        [SerializeField] private TextMeshProUGUI detailPrice;

        [Header("Sell Controls")]
        [SerializeField] private Button minusButton;
        [SerializeField] private Button plusButton;
        [SerializeField] private TextMeshProUGUI amountText;
        [SerializeField] private Button sellButton;
        [SerializeField] private TextMeshProUGUI sellButtonText;
        [SerializeField] private TextMeshProUGUI totalValueText;

        [Header("Additional Actions")]
        [SerializeField] private Button dropButton;
        [SerializeField] private Button destroyButton;
        [SerializeField] private Button sellAllButton;
        [SerializeField] private GameObject actionsPanel;

        [Header("Currency Display")]
        [SerializeField] private TextMeshProUGUI currentCurrencyText;

        public static TradeTerminalUI Instance { get; private set; }

        private TradeTerminal currentTerminal;
        private List<SellableItem> sellableItems = new List<SellableItem>();
        private List<GameObject> itemButtons = new List<GameObject>();
        private SellableItem selectedItem;
        private int sellAmount = 1;
        private bool isInitialized = false;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
                Debug.Log($"[TradeTerminalUI] Awake - Set as singleton instance on '{gameObject.name}'");
            }
            else
            {
                Debug.LogWarning($"[TradeTerminalUI] Duplicate found! Destroying '{gameObject.name}'");
                Destroy(gameObject);
                return;
            }
        }

        private void Start()
        {
            Debug.Log($"[TradeTerminalUI] Start() on '{gameObject.name}'");

            // Try to bind UI references
            BindUIReferences();

            // Setup button listeners if we have buttons
            SetupButtonListeners();

            // Start hidden
            HideUI();

            Debug.Log($"[TradeTerminalUI] Start complete. terminalPanel={(terminalPanel != null ? terminalPanel.name : "NULL")}, itemListContent={(itemListContent != null ? itemListContent.name : "NULL")}");
        }

        /// <summary>
        /// Binds UI references by finding them in the hierarchy.
        /// Call this once during initialization.
        /// </summary>
        private void BindUIReferences()
        {
            // If terminalPanel is not assigned, try to find it as a child
            if (terminalPanel == null)
            {
                // Look for TradeTerminalPanel as direct child or in hierarchy
                Transform found = transform.Find("TradeTerminalPanel");
                if (found != null)
                {
                    terminalPanel = found.gameObject;
                    Debug.Log($"[TradeTerminalUI] Found terminalPanel via Find: {terminalPanel.name}");
                }
                else
                {
                    // Maybe this GameObject IS the panel
                    if (gameObject.name.Contains("TradeTerminal"))
                    {
                        terminalPanel = gameObject;
                        Debug.Log($"[TradeTerminalUI] Using self as terminalPanel: {terminalPanel.name}");
                    }
                }
            }

            if (terminalPanel == null)
            {
                Debug.LogError("[TradeTerminalUI] terminalPanel is not assigned and could not be found!");
                return;
            }

            // If itemListContent is not assigned, try to find it in the hierarchy
            if (itemListContent == null)
            {
                itemListContent = FindItemListContent();
            }

            if (itemListContent != null)
            {
                Debug.Log($"[TradeTerminalUI] Bound itemListContent to: {itemListContent.name}");
                isInitialized = true;
            }
            else
            {
                Debug.LogWarning("[TradeTerminalUI] Could not find itemListContent, creating default UI hierarchy...");
                CreateDefaultUIHierarchy();

                // Try to find again after creation
                itemListContent = FindItemListContent();
                if (itemListContent != null)
                {
                    Debug.Log($"[TradeTerminalUI] Successfully created and bound itemListContent: {itemListContent.name}");
                    isInitialized = true;
                }
                else
                {
                    Debug.LogError("[TradeTerminalUI] Failed to create itemListContent hierarchy!");
                }
            }

            // Try to find other UI elements if not assigned
            FindOptionalUIElements();
        }

        /// <summary>
        /// Searches for the item list content transform in the panel hierarchy.
        /// </summary>
        private Transform FindItemListContent()
        {
            if (terminalPanel == null) return null;

            // Also check if TradeTerminalPanel is a child (EconomySetup creates it this way)
            Transform searchRoot = terminalPanel.transform;
            Transform panelChild = terminalPanel.transform.Find("TradeTerminalPanel");
            if (panelChild != null)
            {
                searchRoot = panelChild;
                Debug.Log("[TradeTerminalUI] Found TradeTerminalPanel child, searching within it");
            }

            // Try common paths first (order matters - more specific first)
            string[] possiblePaths = new string[]
            {
                "Content/LeftPanel/ScrollView/Viewport/Content",  // EconomySetup structure
                "Content/ItemListPanel/ScrollView/Viewport/Content",
                "LeftPanel/ScrollView/Viewport/Content",
                "LeftPanel/ScrollView/Viewport/ItemListContent",
                "ItemListPanel/ScrollView/Viewport/Content",
                "ScrollView/Viewport/Content",
                "Viewport/Content"
            };

            foreach (string path in possiblePaths)
            {
                Transform found = searchRoot.Find(path);
                if (found != null)
                {
                    Debug.Log($"[TradeTerminalUI] Found itemListContent at path: {path}");
                    return found;
                }
            }

            // Fallback: Find any child with VerticalLayoutGroup (common for scroll content)
            VerticalLayoutGroup[] vlgs = terminalPanel.GetComponentsInChildren<VerticalLayoutGroup>(true);
            foreach (var vlg in vlgs)
            {
                // Check if this is inside a ScrollRect viewport
                Transform parent = vlg.transform.parent;
                if (parent != null && (parent.name.Contains("Viewport") || parent.GetComponent<Mask>() != null))
                {
                    Debug.Log($"[TradeTerminalUI] Found itemListContent via VerticalLayoutGroup: {vlg.name}");
                    return vlg.transform;
                }
            }

            // Last resort: Find first ContentSizeFitter child
            ContentSizeFitter[] csfs = terminalPanel.GetComponentsInChildren<ContentSizeFitter>(true);
            foreach (var csf in csfs)
            {
                if (csf.transform.parent != null && csf.transform.parent.name.Contains("Viewport"))
                {
                    Debug.Log($"[TradeTerminalUI] Found itemListContent via ContentSizeFitter: {csf.name}");
                    return csf.transform;
                }
            }

            return null;
        }

        /// <summary>
        /// Finds optional UI elements like buttons and text fields.
        /// </summary>
        private void FindOptionalUIElements()
        {
            if (terminalPanel == null) return;

            // Find close button
            if (closeButton == null)
            {
                Transform closeTransform = terminalPanel.transform.Find("Header/CloseButton");
                if (closeTransform != null)
                {
                    closeButton = closeTransform.GetComponent<Button>();
                    Debug.Log($"[TradeTerminalUI] Found closeButton: {closeButton.name}");
                }
            }

            // Find title text
            if (titleText == null)
            {
                Transform titleTransform = terminalPanel.transform.Find("Header/Title");
                if (titleTransform != null)
                {
                    titleText = titleTransform.GetComponent<TextMeshProUGUI>();
                    Debug.Log("[TradeTerminalUI] Found titleText");
                }
            }

            // Find currency text
            if (currentCurrencyText == null)
            {
                Transform footerTransform = terminalPanel.transform.Find("Footer/CurrencyText");
                if (footerTransform != null)
                {
                    currentCurrencyText = footerTransform.GetComponent<TextMeshProUGUI>();
                    Debug.Log("[TradeTerminalUI] Found currentCurrencyText");
                }
            }

            // Find ScrollRect
            if (itemListScrollRect == null && itemListContent != null)
            {
                itemListScrollRect = itemListContent.GetComponentInParent<ScrollRect>();
            }

            // Find RightPanel (Details Panel) elements
            Transform rightPanel = terminalPanel.transform.Find("Content/RightPanel");
            if (rightPanel == null)
            {
                Debug.LogWarning("[TradeTerminalUI] RightPanel not found in hierarchy!");
                return;
            }

            // Detail Icon
            if (detailIcon == null)
            {
                Transform iconTransform = rightPanel.Find("DetailIcon");
                if (iconTransform != null)
                {
                    detailIcon = iconTransform.GetComponent<Image>();
                }
            }

            // Detail Name
            if (detailName == null)
            {
                Transform nameTransform = rightPanel.Find("DetailName");
                if (nameTransform != null)
                {
                    detailName = nameTransform.GetComponent<TextMeshProUGUI>();
                }
            }

            // Detail Owned
            if (detailOwned == null)
            {
                Transform ownedTransform = rightPanel.Find("DetailOwned");
                if (ownedTransform != null)
                {
                    detailOwned = ownedTransform.GetComponent<TextMeshProUGUI>();
                }
            }

            // Detail Price
            if (detailPrice == null)
            {
                Transform priceTransform = rightPanel.Find("DetailPrice");
                if (priceTransform != null)
                {
                    detailPrice = priceTransform.GetComponent<TextMeshProUGUI>();
                }
            }

            // Total Value Text
            if (totalValueText == null)
            {
                Transform totalTransform = rightPanel.Find("TotalValueText");
                if (totalTransform != null)
                {
                    totalValueText = totalTransform.GetComponent<TextMeshProUGUI>();
                }
            }

            // Actions Panel - find or create (contains all action buttons)
            if (actionsPanel == null)
            {
                Transform actionsTransform = rightPanel.Find("ActionsPanel");
                if (actionsTransform != null)
                {
                    actionsPanel = actionsTransform.gameObject;
                    Debug.Log("[TradeTerminalUI] Found existing ActionsPanel");
                }
                else
                {
                    // Create actions panel with all buttons
                    actionsPanel = CreateActionsPanel(rightPanel);
                    Debug.Log("[TradeTerminalUI] Created new ActionsPanel");
                }
            }

            // Find action buttons within actions panel (they are created by CreateActionsPanel)
            if (actionsPanel != null)
            {
                // Minus Button
                if (minusButton == null)
                {
                    Transform minusTransform = actionsPanel.transform.Find("MinusButton");
                    if (minusTransform != null)
                    {
                        minusButton = minusTransform.GetComponent<Button>();
                    }
                }

                // Amount Text
                if (amountText == null)
                {
                    Transform amountTextTransform = actionsPanel.transform.Find("AmountText");
                    if (amountTextTransform != null)
                    {
                        amountText = amountTextTransform.GetComponent<TextMeshProUGUI>();
                    }
                }

                // Plus Button
                if (plusButton == null)
                {
                    Transform plusTransform = actionsPanel.transform.Find("PlusButton");
                    if (plusTransform != null)
                    {
                        plusButton = plusTransform.GetComponent<Button>();
                    }
                }

                // Sell Button
                if (sellButton == null)
                {
                    Transform sellTransform = actionsPanel.transform.Find("SellButton");
                    if (sellTransform != null)
                    {
                        sellButton = sellTransform.GetComponent<Button>();
                        Transform sellTextTransform = sellTransform.Find("Text");
                        if (sellTextTransform != null)
                        {
                            sellButtonText = sellTextTransform.GetComponent<TextMeshProUGUI>();
                        }
                    }
                }

                // Drop Button
                if (dropButton == null)
                {
                    Transform dropTransform = actionsPanel.transform.Find("DropButton");
                    if (dropTransform != null)
                    {
                        dropButton = dropTransform.GetComponent<Button>();
                    }
                }

                // Destroy Button
                if (destroyButton == null)
                {
                    Transform destroyTransform = actionsPanel.transform.Find("DestroyButton");
                    if (destroyTransform != null)
                    {
                        destroyButton = destroyTransform.GetComponent<Button>();
                    }
                }
            }

            // Log binding success
            int boundCount = 0;
            if (detailName != null) boundCount++;
            if (detailOwned != null) boundCount++;
            if (detailPrice != null) boundCount++;
            if (amountText != null) boundCount++;
            if (totalValueText != null) boundCount++;
            if (minusButton != null) boundCount++;
            if (plusButton != null) boundCount++;
            if (sellButton != null) boundCount++;
            if (dropButton != null) boundCount++;
            if (destroyButton != null) boundCount++;

            Debug.Log($"[TradeTerminalUI] Bound {boundCount}/10 details panel UI elements");
        }

        /// <summary>
        /// Creates the full UI hierarchy if it's missing.
        /// This allows TradeTerminalUI to work even without EconomySetup.
        /// </summary>
        private void CreateDefaultUIHierarchy()
        {
            Debug.Log("[TradeTerminalUI] Creating default UI hierarchy...");

            // Create main panel
            GameObject panel = new GameObject("TradeTerminalPanel");
            panel.transform.SetParent(transform, false);

            RectTransform panelRect = panel.AddComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.5f, 0.5f);
            panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.pivot = new Vector2(0.5f, 0.5f);
            panelRect.anchoredPosition = Vector2.zero;
            panelRect.sizeDelta = new Vector2(700, 500);

            Image panelBg = panel.AddComponent<Image>();
            panelBg.color = new Color(0.12f, 0.14f, 0.12f, 0.95f);
            panelBg.raycastTarget = true;

            terminalPanel = panel;

            // Create Header
            CreateDefaultHeader(panel.transform);

            // Create Content area with HorizontalLayoutGroup
            GameObject content = new GameObject("Content");
            content.transform.SetParent(panel.transform, false);

            RectTransform contentRect = content.AddComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0, 0);
            contentRect.anchorMax = new Vector2(1, 1);
            contentRect.offsetMin = new Vector2(10, 50);
            contentRect.offsetMax = new Vector2(-10, -50);

            HorizontalLayoutGroup hlg = content.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(5, 5, 5, 5);
            hlg.spacing = 10;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = true;

            // Create Left Panel (Item List)
            CreateDefaultItemListPanel(content.transform);

            // Create Right Panel (Details)
            CreateDefaultDetailsPanel(content.transform);

            // Create Footer
            CreateDefaultFooter(panel.transform);

            panel.SetActive(false); // Start hidden
            Debug.Log("[TradeTerminalUI] Default UI hierarchy created successfully");
        }

        private void CreateDefaultHeader(Transform parent)
        {
            GameObject header = new GameObject("Header");
            header.transform.SetParent(parent, false);

            RectTransform rect = header.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0, 1);
            rect.anchorMax = new Vector2(1, 1);
            rect.pivot = new Vector2(0.5f, 1);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(0, 50);

            Image bg = header.AddComponent<Image>();
            bg.color = new Color(0.15f, 0.2f, 0.15f, 1f);

            // Title
            GameObject titleObj = new GameObject("Title");
            titleObj.transform.SetParent(header.transform, false);

            titleText = titleObj.AddComponent<TextMeshProUGUI>();
            titleText.text = "Trade Terminal";
            titleText.fontSize = 24;
            titleText.color = new Color(0.6f, 1f, 0.6f);
            titleText.alignment = TextAlignmentOptions.Center;
            titleText.fontStyle = FontStyles.Bold;

            RectTransform titleRect = titleObj.GetComponent<RectTransform>();
            titleRect.anchorMin = Vector2.zero;
            titleRect.anchorMax = Vector2.one;
            titleRect.offsetMin = new Vector2(60, 5);
            titleRect.offsetMax = new Vector2(-60, -5);

            // Close Button
            GameObject closeObj = new GameObject("CloseButton");
            closeObj.transform.SetParent(header.transform, false);

            RectTransform closeRect = closeObj.AddComponent<RectTransform>();
            closeRect.anchorMin = new Vector2(1, 0.5f);
            closeRect.anchorMax = new Vector2(1, 0.5f);
            closeRect.pivot = new Vector2(1, 0.5f);
            closeRect.anchoredPosition = new Vector2(-10, 0);
            closeRect.sizeDelta = new Vector2(40, 40);

            Image closeBg = closeObj.AddComponent<Image>();
            closeBg.color = new Color(0.6f, 0.2f, 0.2f, 1f);
            closeBg.raycastTarget = true;

            closeButton = closeObj.AddComponent<Button>();
            closeButton.targetGraphic = closeBg;

            GameObject closeTextObj = new GameObject("Text");
            closeTextObj.transform.SetParent(closeObj.transform, false);
            var closeText = closeTextObj.AddComponent<TextMeshProUGUI>();
            closeText.text = "X";
            closeText.fontSize = 24;
            closeText.color = Color.white;
            closeText.alignment = TextAlignmentOptions.Center;
            closeText.raycastTarget = false;

            RectTransform closeTextRect = closeTextObj.GetComponent<RectTransform>();
            closeTextRect.anchorMin = Vector2.zero;
            closeTextRect.anchorMax = Vector2.one;
            closeTextRect.offsetMin = Vector2.zero;
            closeTextRect.offsetMax = Vector2.zero;
        }

        private void CreateDefaultItemListPanel(Transform parent)
        {
            GameObject listPanel = new GameObject("LeftPanel");
            listPanel.transform.SetParent(parent, false);

            LayoutElement layout = listPanel.AddComponent<LayoutElement>();
            layout.flexibleWidth = 1;
            layout.preferredWidth = 300;

            Image bg = listPanel.AddComponent<Image>();
            bg.color = new Color(0.1f, 0.12f, 0.1f, 0.9f);

            // ScrollView
            GameObject scrollView = new GameObject("ScrollView");
            scrollView.transform.SetParent(listPanel.transform, false);

            RectTransform scrollRect = scrollView.AddComponent<RectTransform>();
            scrollRect.anchorMin = Vector2.zero;
            scrollRect.anchorMax = Vector2.one;
            scrollRect.offsetMin = new Vector2(5, 5);
            scrollRect.offsetMax = new Vector2(-5, -5);

            ScrollRect scroll = scrollView.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;

            // Viewport
            GameObject viewport = new GameObject("Viewport");
            viewport.transform.SetParent(scrollView.transform, false);

            RectTransform viewportRect = viewport.AddComponent<RectTransform>();
            viewportRect.anchorMin = Vector2.zero;
            viewportRect.anchorMax = Vector2.one;
            viewportRect.sizeDelta = Vector2.zero;
            viewportRect.offsetMin = Vector2.zero;
            viewportRect.offsetMax = Vector2.zero;

            Image viewportMask = viewport.AddComponent<Image>();
            viewportMask.color = Color.white;
            viewportMask.raycastTarget = false;
            Mask mask = viewport.AddComponent<Mask>();
            mask.showMaskGraphic = false;

            // Content (THIS IS itemListContent)
            GameObject content = new GameObject("Content");
            content.transform.SetParent(viewport.transform, false);

            RectTransform contentRect = content.AddComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0, 1);
            contentRect.anchorMax = new Vector2(1, 1);
            contentRect.pivot = new Vector2(0.5f, 1);
            contentRect.anchoredPosition = Vector2.zero;
            contentRect.sizeDelta = new Vector2(0, 0);

            VerticalLayoutGroup vlg = content.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(5, 5, 5, 5);
            vlg.spacing = 4;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter csf = content.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = viewportRect;
            scroll.content = contentRect;

            itemListScrollRect = scroll;
        }

        private void CreateDefaultDetailsPanel(Transform parent)
        {
            GameObject detailsPanelObj = new GameObject("RightPanel");
            detailsPanelObj.transform.SetParent(parent, false);

            LayoutElement layout = detailsPanelObj.AddComponent<LayoutElement>();
            layout.flexibleWidth = 1;
            layout.preferredWidth = 350;

            Image bg = detailsPanelObj.AddComponent<Image>();
            bg.color = new Color(0.1f, 0.12f, 0.1f, 0.9f);

            VerticalLayoutGroup vlg = detailsPanelObj.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(10, 10, 10, 10);
            vlg.spacing = 5;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = false;
            vlg.childForceExpandHeight = false;

            detailsPanel = detailsPanelObj;

            // Item Icon
            GameObject iconObj = new GameObject("DetailIcon");
            iconObj.transform.SetParent(detailsPanelObj.transform, false);
            RectTransform iconRect = iconObj.AddComponent<RectTransform>();
            iconRect.sizeDelta = new Vector2(40, 40);
            detailIcon = iconObj.AddComponent<Image>();
            detailIcon.color = new Color(0.4f, 0.4f, 0.4f);
            detailIcon.preserveAspect = true;
            LayoutElement iconLayout = iconObj.AddComponent<LayoutElement>();
            iconLayout.preferredWidth = 40;
            iconLayout.preferredHeight = 40;
            iconLayout.flexibleWidth = 0;

            // Item Name
            GameObject nameObj = new GameObject("DetailName");
            nameObj.transform.SetParent(detailsPanelObj.transform, false);
            detailName = nameObj.AddComponent<TextMeshProUGUI>();
            detailName.text = "Select an item";
            detailName.fontSize = 18;
            detailName.color = Color.white;
            detailName.alignment = TextAlignmentOptions.Left;
            detailName.fontStyle = FontStyles.Bold;
            LayoutElement nameLayout = nameObj.AddComponent<LayoutElement>();
            nameLayout.preferredHeight = 24;

            // Owned Amount
            GameObject ownedObj = new GameObject("DetailOwned");
            ownedObj.transform.SetParent(detailsPanelObj.transform, false);
            detailOwned = ownedObj.AddComponent<TextMeshProUGUI>();
            detailOwned.text = "";
            detailOwned.fontSize = 18;
            detailOwned.color = new Color(0.8f, 0.8f, 0.8f);
            LayoutElement ownedLayout = ownedObj.AddComponent<LayoutElement>();
            ownedLayout.preferredHeight = 22;

            // Price Per Unit
            GameObject priceObj = new GameObject("DetailPrice");
            priceObj.transform.SetParent(detailsPanelObj.transform, false);
            detailPrice = priceObj.AddComponent<TextMeshProUGUI>();
            detailPrice.text = "";
            detailPrice.fontSize = 18;
            detailPrice.color = new Color(0.9f, 0.9f, 0.5f);
            LayoutElement priceLayout = priceObj.AddComponent<LayoutElement>();
            priceLayout.preferredHeight = 22;

            // Total Value Text
            GameObject totalObj = new GameObject("TotalValueText");
            totalObj.transform.SetParent(detailsPanelObj.transform, false);
            totalValueText = totalObj.AddComponent<TextMeshProUGUI>();
            totalValueText.text = "Total: 0";
            totalValueText.fontSize = 18;
            totalValueText.color = new Color(1f, 0.9f, 0.4f);
            totalValueText.fontStyle = FontStyles.Bold;
            LayoutElement totalLayout = totalObj.AddComponent<LayoutElement>();
            totalLayout.preferredHeight = 24;
        }

        private void CreateDefaultFooter(Transform parent)
        {
            GameObject footer = new GameObject("Footer");
            footer.transform.SetParent(parent, false);

            RectTransform rect = footer.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0, 0);
            rect.anchorMax = new Vector2(1, 0);
            rect.pivot = new Vector2(0.5f, 0);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(0, 40);

            Image bg = footer.AddComponent<Image>();
            bg.color = new Color(0.1f, 0.15f, 0.1f, 1f);

            GameObject currencyObj = new GameObject("CurrencyText");
            currencyObj.transform.SetParent(footer.transform, false);

            currentCurrencyText = currencyObj.AddComponent<TextMeshProUGUI>();
            currentCurrencyText.text = "Balance: 0";
            currentCurrencyText.fontSize = 18;
            currentCurrencyText.color = new Color(1f, 0.9f, 0.4f);
            currentCurrencyText.alignment = TextAlignmentOptions.Center;
            currentCurrencyText.fontStyle = FontStyles.Bold;

            RectTransform currencyRect = currencyObj.GetComponent<RectTransform>();
            currencyRect.anchorMin = Vector2.zero;
            currencyRect.anchorMax = Vector2.one;
            currencyRect.offsetMin = new Vector2(10, 5);
            currencyRect.offsetMax = new Vector2(-10, -5);
        }

        /// <summary>
        /// Creates the actions panel with all action buttons if missing.
        /// Anchored to bottom of parent with fixed height, uses HorizontalLayoutGroup.
        /// </summary>
        private GameObject CreateActionsPanel(Transform parent)
        {
            Debug.Log("[TradeTerminalUI] Creating ActionsPanel with constrained button layout...");

            // Create main actions panel
            GameObject panel = new GameObject("ActionsPanel");
            panel.transform.SetParent(parent, false);

            RectTransform panelRect = panel.AddComponent<RectTransform>();
            // Bottom-stretch anchoring inside the details panel
            panelRect.anchorMin = new Vector2(0, 0);
            panelRect.anchorMax = new Vector2(1, 0);
            panelRect.pivot = new Vector2(0.5f, 0);
            // Fixed height of 140, stretches horizontally with parent
            panelRect.sizeDelta = new Vector2(0, 140);
            // Small bottom margin
            panelRect.anchoredPosition = new Vector2(0, 20);
            // Reset local position/scale
            panelRect.localPosition = new Vector3(panelRect.localPosition.x, panelRect.localPosition.y, 0);
            panelRect.localScale = Vector3.one;

            // Use HorizontalLayoutGroup with all buttons in a single row
            HorizontalLayoutGroup hlg = panel.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(15, 15, 10, 10);
            hlg.spacing = 10;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            // Optional: Add background for visibility
            Image panelBg = panel.AddComponent<Image>();
            panelBg.color = new Color(0.15f, 0.15f, 0.15f, 0.5f);
            panelBg.raycastTarget = false;

            // Create all 5 buttons in a single row with uniform size
            const float buttonWidth = 55f;
            const float buttonHeight = 40f;
            const int buttonFontSize = 18;

            // Minus button
            minusButton = CreateActionButton(panel.transform, "MinusButton", "-", new Color(0.5f, 0.3f, 0.3f), buttonWidth, buttonHeight, buttonFontSize);

            // Amount text (not a button)
            GameObject amountObj = new GameObject("AmountText");
            amountObj.transform.SetParent(panel.transform, false);
            RectTransform amountRect = amountObj.AddComponent<RectTransform>();
            amountRect.sizeDelta = new Vector2(70, buttonHeight);
            amountRect.localScale = Vector3.one;
            amountRect.localPosition = Vector3.zero;
            amountText = amountObj.AddComponent<TextMeshProUGUI>();
            amountText.text = "1";
            amountText.fontSize = buttonFontSize;
            amountText.color = Color.white;
            amountText.alignment = TextAlignmentOptions.Center;
            amountText.enableAutoSizing = false;
            LayoutElement amountLayout = amountObj.AddComponent<LayoutElement>();
            amountLayout.preferredWidth = 70;
            amountLayout.preferredHeight = buttonHeight;
            amountLayout.flexibleWidth = 0;
            amountLayout.flexibleHeight = 0;

            // Plus button
            plusButton = CreateActionButton(panel.transform, "PlusButton", "+", new Color(0.3f, 0.5f, 0.3f), buttonWidth, buttonHeight, buttonFontSize);

            // Sell button (green)
            sellButton = CreateActionButton(panel.transform, "SellButton", "Sell", new Color(0.2f, 0.6f, 0.2f), buttonWidth, buttonHeight, buttonFontSize);

            // Drop button (blue)
            dropButton = CreateActionButton(panel.transform, "DropButton", "Drop", new Color(0.2f, 0.4f, 0.6f), buttonWidth, buttonHeight, buttonFontSize);

            // Destroy button (red)
            destroyButton = CreateActionButton(panel.transform, "DestroyButton", "Destroy", new Color(0.6f, 0.2f, 0.2f), buttonWidth, buttonHeight, buttonFontSize);

            // Sell All button (gold/yellow)
            sellAllButton = CreateActionButton(panel.transform, "SellAllButton", "Sell All", new Color(0.8f, 0.6f, 0.1f), buttonWidth + 15, buttonHeight, buttonFontSize);

            // Log layout info
            LogActionsPanelLayout(panel);

            Debug.Log("[TradeTerminalUI] Created ActionsPanel with 6 constrained buttons in single row");
            return panel;
        }

        /// <summary>
        /// Logs the ActionsPanel and button layout info for debugging.
        /// </summary>
        private void LogActionsPanelLayout(GameObject panel)
        {
            if (panel == null) return;

            RectTransform panelRect = panel.GetComponent<RectTransform>();
            if (panelRect != null)
            {
                Debug.Log($"[TradeTerminalUI] ActionsPanel rect: pos={panelRect.anchoredPosition}, size={panelRect.sizeDelta}, anchors=({panelRect.anchorMin}, {panelRect.anchorMax})");
            }

            // Log each button
            Button[] buttons = panel.GetComponentsInChildren<Button>(true);
            foreach (var btn in buttons)
            {
                RectTransform btnRect = btn.GetComponent<RectTransform>();
                if (btnRect != null)
                {
                    Debug.Log($"[TradeTerminalUI] Button '{btn.name}' final size={btnRect.sizeDelta.x}x{btnRect.sizeDelta.y}");
                }
            }
        }

        /// <summary>
        /// Creates a single action button with proper styling and constrained size.
        /// Uses LayoutElement to prevent stretching/overflow.
        /// </summary>
        private Button CreateActionButton(Transform parent, string name, string label, Color bgColor, float width, float height, int fontSize = 18)
        {
            GameObject btnObj = new GameObject(name);
            btnObj.transform.SetParent(parent, false);

            RectTransform rect = btnObj.AddComponent<RectTransform>();
            rect.sizeDelta = new Vector2(width, height);
            // Ensure local scale and position are reset
            rect.localScale = Vector3.one;
            rect.localPosition = Vector3.zero;

            Image bg = btnObj.AddComponent<Image>();
            bg.color = bgColor;
            bg.raycastTarget = true;

            Button btn = btnObj.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.interactable = true;

            ColorBlock colors = btn.colors;
            colors.normalColor = bgColor;
            colors.highlightedColor = new Color(Mathf.Min(1f, bgColor.r + 0.15f), Mathf.Min(1f, bgColor.g + 0.15f), Mathf.Min(1f, bgColor.b + 0.15f));
            colors.pressedColor = new Color(bgColor.r * 0.8f, bgColor.g * 0.8f, bgColor.b * 0.8f);
            colors.disabledColor = new Color(0.3f, 0.3f, 0.3f, 0.5f);
            btn.colors = colors;

            // LayoutElement with fixed preferred size, no flexibility
            LayoutElement layout = btnObj.AddComponent<LayoutElement>();
            layout.preferredWidth = width;
            layout.preferredHeight = height;
            layout.flexibleWidth = 0;
            layout.flexibleHeight = 0;

            // Create text child
            GameObject textObj = new GameObject("Text");
            textObj.transform.SetParent(btnObj.transform, false);

            TextMeshProUGUI text = textObj.AddComponent<TextMeshProUGUI>();
            text.text = label;
            text.fontSize = fontSize;
            text.color = Color.white;
            text.alignment = TextAlignmentOptions.Center;
            text.fontStyle = FontStyles.Bold;
            text.enableAutoSizing = false; // Fixed font size - no auto sizing
            text.raycastTarget = false; // Don't block button clicks

            RectTransform textRect = textObj.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;
            textRect.localScale = Vector3.one;
            textRect.localPosition = Vector3.zero;

            return btn;
        }

        private void SetupButtonListeners()
        {
            if (closeButton != null)
            {
                closeButton.onClick.RemoveAllListeners();
                closeButton.onClick.AddListener(() => {
                    Debug.Log("[TradeTerminalUI] Close button clicked");
                    OnCloseClicked();
                });
                Debug.Log("[TradeTerminalUI] Wired closeButton listener");
            }

            if (minusButton != null)
            {
                minusButton.onClick.RemoveAllListeners();
                minusButton.onClick.AddListener(() => {
                    Debug.Log("[TradeTerminalUI] Minus button clicked");
                    OnMinusClicked();
                });
                Debug.Log("[TradeTerminalUI] Wired minusButton listener");
            }

            if (plusButton != null)
            {
                plusButton.onClick.RemoveAllListeners();
                plusButton.onClick.AddListener(() => {
                    Debug.Log("[TradeTerminalUI] Plus button clicked");
                    OnPlusClicked();
                });
                Debug.Log("[TradeTerminalUI] Wired plusButton listener");
            }

            if (sellButton != null)
            {
                sellButton.onClick.RemoveAllListeners();
                sellButton.onClick.AddListener(() => {
                    Debug.Log("[TradeTerminalUI] Sell button clicked");
                    OnSellClicked();
                });
                Debug.Log("[TradeTerminalUI] Wired sellButton listener");
            }

            if (dropButton != null)
            {
                dropButton.onClick.RemoveAllListeners();
                dropButton.onClick.AddListener(() => {
                    Debug.Log("[TradeTerminalUI] Drop button clicked");
                    OnDropClicked();
                });
                Debug.Log("[TradeTerminalUI] Wired dropButton listener");
            }

            if (destroyButton != null)
            {
                destroyButton.onClick.RemoveAllListeners();
                destroyButton.onClick.AddListener(() => {
                    Debug.Log("[TradeTerminalUI] Destroy button clicked");
                    OnDestroyClicked();
                });
                Debug.Log("[TradeTerminalUI] Wired destroyButton listener");
            }

            if (sellAllButton != null)
            {
                sellAllButton.onClick.RemoveAllListeners();
                sellAllButton.onClick.AddListener(() => {
                    Debug.Log("[TradeTerminalUI] Sell All button clicked");
                    OnSellAllClicked();
                });
                Debug.Log("[TradeTerminalUI] Wired sellAllButton listener");
            }
        }

        public void ShowUI(TradeTerminal terminal)
        {
            currentTerminal = terminal;

            // Ensure we're initialized
            if (!isInitialized)
            {
                BindUIReferences();
            }

            // Check required references
            if (terminalPanel == null)
            {
                Debug.LogError("[TradeTerminalUI] ERROR: terminalPanel is NULL. Cannot show UI.");
                return;
            }

            if (itemListContent == null)
            {
                // One more attempt to find it
                itemListContent = FindItemListContent();
                if (itemListContent == null)
                {
                    Debug.LogError("[TradeTerminalUI] ERROR: itemListContent is missing. Check TradeTerminalPanel hierarchy.");
                    return;
                }
                Debug.Log($"[TradeTerminalUI] Late-bound itemListContent to: {itemListContent.name}");
            }

            // Show the panel
            terminalPanel.SetActive(true);

            // Ensure CanvasGroup allows interaction
            var canvasGroup = terminalPanel.GetComponent<CanvasGroup>();
            if (canvasGroup == null)
            {
                canvasGroup = terminalPanel.AddComponent<CanvasGroup>();
            }
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;
            canvasGroup.alpha = 1f;

            // Unlock cursor for UI interaction (same as other machine UIs)
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            // Update title
            if (titleText != null)
            {
                titleText.text = terminal.TerminalName;
            }

            // Set UI state to block gameplay
            UIState.IsMachineUIOpen = true;

            Debug.Log($"[TradeTerminalUI] ShowUI: Panel active, CanvasGroup interactable=true, cursor unlocked");

            // Populate item list
            RefreshItemList();
            UpdateCurrencyDisplay();

            // Auto-select first item if available
            if (sellableItems.Count > 0)
            {
                SelectItem(sellableItems[0]);
                Debug.Log($"[TradeTerminalUI] Auto-selected first item: {sellableItems[0].item.itemName}");
            }
            else
            {
                ClearDetails();
            }

            Debug.Log($"[TradeTerminalUI] Opened with {sellableItems.Count} sellable items");
        }

        public void HideUI()
        {
            if (terminalPanel != null)
            {
                terminalPanel.SetActive(false);
            }

            currentTerminal = null;
            selectedItem = null;
            sellAmount = 1;

            // Clear UI state
            UIState.IsMachineUIOpen = false;

            // Re-lock cursor for gameplay (same as other machine UIs)
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            Debug.Log("[TradeTerminalUI] Closed, cursor locked");
        }

        private void RefreshItemList()
        {
            Debug.Log($"[TradeTerminalUI] RefreshItemList started. Using itemListContent: {(itemListContent != null ? itemListContent.name : "NULL")}");

            if (itemListContent == null)
            {
                Debug.LogError("[TradeTerminalUI] Cannot refresh - itemListContent is NULL!");
                return;
            }

            // Clear existing buttons
            foreach (var btn in itemButtons)
            {
                if (btn != null) Destroy(btn);
            }
            itemButtons.Clear();
            sellableItems.Clear();

            if (InventorySystem.Instance == null)
            {
                Debug.LogError("[TradeTerminalUI] InventorySystem.Instance is NULL! Cannot scan inventory.");
                return;
            }

            // Scan inventory for sellable items
            Dictionary<ItemSO, int> itemCounts = new Dictionary<ItemSO, int>();
            int slotCount = InventorySystem.Instance.MaxSlots;

            for (int i = 0; i < slotCount; i++)
            {
                ItemStack stack = InventorySystem.Instance.GetStackAt(i);

                if (!stack.IsEmpty && stack.item != null && stack.item.sellPrice > 0)
                {
                    if (itemCounts.ContainsKey(stack.item))
                    {
                        itemCounts[stack.item] += stack.amount;
                    }
                    else
                    {
                        itemCounts[stack.item] = stack.amount;
                    }
                }
            }

            // Convert to sellable items and sort by name
            foreach (var kvp in itemCounts)
            {
                sellableItems.Add(new SellableItem(kvp.Key, kvp.Value));
            }
            sellableItems.Sort((a, b) => string.Compare(a.item.itemName, b.item.itemName));

            // Create buttons for each sellable item
            foreach (var sellable in sellableItems)
            {
                CreateItemButton(sellable);
                Debug.Log($"[TradeTerminalUI] Added sell entry: {sellable.item.itemName} x{sellable.totalAmount} price={sellable.sellPrice}");
            }

            Debug.Log($"[TradeTerminalUI] RefreshItemList complete: {sellableItems.Count} sellable items");
        }

        private void CreateItemButton(SellableItem sellable)
        {
            if (itemListContent == null) return;

            GameObject buttonObj;

            if (itemButtonPrefab != null)
            {
                buttonObj = Instantiate(itemButtonPrefab, itemListContent);
            }
            else
            {
                // Create button dynamically
                buttonObj = new GameObject($"Item_{sellable.item.itemName}");
                buttonObj.transform.SetParent(itemListContent, false);

                RectTransform rect = buttonObj.AddComponent<RectTransform>();
                rect.sizeDelta = new Vector2(280, 50);

                LayoutElement layoutElement = buttonObj.AddComponent<LayoutElement>();
                layoutElement.minHeight = 50;
                layoutElement.preferredHeight = 50;
                layoutElement.flexibleWidth = 1;

                Image bg = buttonObj.AddComponent<Image>();
                bg.color = new Color(0.25f, 0.3f, 0.25f, 1f);
                bg.raycastTarget = true; // Ensure button receives clicks

                Button btn = buttonObj.AddComponent<Button>();
                btn.targetGraphic = bg;
                btn.interactable = true;

                // Setup button colors for visual feedback
                ColorBlock colors = btn.colors;
                colors.normalColor = new Color(0.25f, 0.3f, 0.25f, 1f);
                colors.highlightedColor = new Color(0.35f, 0.45f, 0.35f, 1f);
                colors.pressedColor = new Color(0.2f, 0.5f, 0.3f, 1f);
                colors.selectedColor = new Color(0.3f, 0.4f, 0.3f, 1f);
                btn.colors = colors;

                // Add horizontal layout for icon + text
                HorizontalLayoutGroup hlg = buttonObj.AddComponent<HorizontalLayoutGroup>();
                hlg.padding = new RectOffset(8, 8, 4, 4);
                hlg.spacing = 8;
                hlg.childAlignment = TextAnchor.MiddleLeft;
                hlg.childControlWidth = false;
                hlg.childControlHeight = true;
                hlg.childForceExpandWidth = false;

                // Icon placeholder
                GameObject iconObj = new GameObject("Icon");
                iconObj.transform.SetParent(buttonObj.transform, false);
                Image iconImg = iconObj.AddComponent<Image>();
                iconImg.raycastTarget = false; // Don't block button clicks
                if (sellable.item.icon != null)
                {
                    iconImg.sprite = sellable.item.icon;
                    iconImg.color = Color.white;
                }
                else
                {
                    iconImg.color = new Color(0.5f, 0.5f, 0.5f);
                }
                LayoutElement iconLayout = iconObj.AddComponent<LayoutElement>();
                iconLayout.minWidth = 36;
                iconLayout.minHeight = 36;
                iconLayout.preferredWidth = 36;

                // Text container
                GameObject textContainer = new GameObject("TextContainer");
                textContainer.transform.SetParent(buttonObj.transform, false);
                VerticalLayoutGroup vlg = textContainer.AddComponent<VerticalLayoutGroup>();
                vlg.childControlWidth = true;
                vlg.childControlHeight = true;
                vlg.childForceExpandWidth = true;
                vlg.childForceExpandHeight = false;
                LayoutElement textLayout = textContainer.AddComponent<LayoutElement>();
                textLayout.flexibleWidth = 1;

                // Item name
                GameObject nameObj = new GameObject("Name");
                nameObj.transform.SetParent(textContainer.transform, false);
                TextMeshProUGUI nameText = nameObj.AddComponent<TextMeshProUGUI>();
                nameText.text = sellable.item.itemName;
                nameText.fontSize = 14;
                nameText.color = Color.white;
                nameText.fontStyle = FontStyles.Bold;
                nameText.raycastTarget = false; // Don't block button clicks

                // Amount and price info
                GameObject infoObj = new GameObject("Info");
                infoObj.transform.SetParent(textContainer.transform, false);
                TextMeshProUGUI infoText = infoObj.AddComponent<TextMeshProUGUI>();
                infoText.text = $"x{sellable.totalAmount} | {sellable.sellPrice} each";
                infoText.fontSize = 11;
                infoText.color = new Color(0.7f, 0.9f, 0.7f);
                infoText.raycastTarget = false; // Don't block button clicks
            }

            buttonObj.name = $"Item_{sellable.item.itemName}";

            // Setup click handler via Button component
            Button button = buttonObj.GetComponent<Button>();
            if (button != null)
            {
                SellableItem capturedItem = sellable;
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => {
                    Debug.Log($"[TradeTerminalUI] Button.onClick fired for: {capturedItem.item.itemName}");
                    SelectItem(capturedItem);
                });
                Debug.Log($"[TradeTerminalUI] Wired click handler for: {sellable.item.itemName}");
            }
            else
            {
                Debug.LogError($"[TradeTerminalUI] Button component is NULL for: {sellable.item.itemName}!");
            }

            // Also add EventTrigger as backup click detection
            EventTrigger trigger = buttonObj.GetComponent<EventTrigger>();
            if (trigger == null)
            {
                trigger = buttonObj.AddComponent<EventTrigger>();
            }
            EventTrigger.Entry pointerClick = new EventTrigger.Entry();
            pointerClick.eventID = EventTriggerType.PointerClick;
            SellableItem capturedForTrigger = sellable;
            pointerClick.callback.AddListener((data) => {
                Debug.Log($"[TradeTerminalUI] EventTrigger.PointerClick fired for: {capturedForTrigger.item.itemName}");
                SelectItem(capturedForTrigger);
            });
            trigger.triggers.Add(pointerClick);

            itemButtons.Add(buttonObj);
        }

        private void SelectItem(SellableItem sellable)
        {
            Debug.Log($"[TradeTerminalUI] SelectItem() called for: {sellable.item.itemName}");

            selectedItem = sellable;
            sellAmount = 1;
            ShowDetails();
            UpdateSellControls();

            Debug.Log($"[TradeTerminalUI] Selected: {sellable.item.itemName} (owned={sellable.totalAmount}, price={sellable.sellPrice})");
        }

        private void ShowDetails()
        {
            Debug.Log($"[TradeTerminalUI] ShowDetails() called. selectedItem={(selectedItem != null ? selectedItem.item.itemName : "NULL")}");

            if (detailsPanel != null)
            {
                detailsPanel.SetActive(true);
            }

            if (selectedItem == null) return;

            if (detailIcon != null)
            {
                if (selectedItem.item.icon != null)
                {
                    detailIcon.sprite = selectedItem.item.icon;
                    detailIcon.color = Color.white;
                }
                else
                {
                    detailIcon.sprite = null;
                    detailIcon.color = new Color(0.5f, 0.5f, 0.5f);
                }
            }

            if (detailName != null)
            {
                detailName.text = selectedItem.item.itemName;
            }

            if (detailOwned != null)
            {
                detailOwned.text = $"You have: {selectedItem.totalAmount}";
            }

            if (detailPrice != null)
            {
                detailPrice.text = $"Price: {selectedItem.sellPrice} each";
            }

            Debug.Log($"[TradeTerminalUI] ShowDetails updated: name={detailName != null}, owned={detailOwned != null}, price={detailPrice != null}");
        }

        private void ClearDetails()
        {
            selectedItem = null;
            sellAmount = 1;

            if (detailsPanel != null)
            {
                detailsPanel.SetActive(false);
            }

            UpdateSellControls();
        }

        private void UpdateSellControls()
        {
            bool hasSelection = selectedItem != null && selectedItem.totalAmount > 0;

            if (minusButton != null)
            {
                minusButton.interactable = hasSelection && sellAmount > 1;
            }

            if (plusButton != null)
            {
                plusButton.interactable = hasSelection && sellAmount < selectedItem?.totalAmount;
            }

            if (amountText != null)
            {
                amountText.text = hasSelection ? $"{sellAmount}" : "0";
            }

            if (totalValueText != null)
            {
                int totalValue = hasSelection ? sellAmount * selectedItem.sellPrice : 0;
                totalValueText.text = $"Total: {totalValue}";
            }

            if (sellButton != null)
            {
                sellButton.interactable = hasSelection && sellAmount > 0;
            }

            if (sellButtonText != null)
            {
                if (hasSelection)
                {
                    int totalValue = sellAmount * selectedItem.sellPrice;
                    sellButtonText.text = $"Sell for {totalValue}";
                }
                else
                {
                    sellButtonText.text = "Select Item";
                }
            }
        }

        private void UpdateCurrencyDisplay()
        {
            if (currentCurrencyText != null && CurrencyManager.Instance != null)
            {
                currentCurrencyText.text = $"Balance: {CurrencyManager.Instance.CurrentAmount:N0}";
            }
        }

        #region Button Handlers

        private void OnMinusClicked()
        {
            if (selectedItem == null) return;

            sellAmount = Mathf.Max(1, sellAmount - 1);
            UpdateSellControls();
        }

        private void OnPlusClicked()
        {
            if (selectedItem == null) return;

            sellAmount = Mathf.Min(selectedItem.totalAmount, sellAmount + 1);
            UpdateSellControls();
        }

        private void OnSellClicked()
        {
            if (selectedItem == null || sellAmount <= 0) return;

            // Verify the player still has the items
            int currentOwned = InventorySystem.Instance.GetTotalItemCount(selectedItem.item);
            if (currentOwned < sellAmount)
            {
                Debug.LogWarning($"[TradeTerminalUI] Not enough items! Had {currentOwned}, tried to sell {sellAmount}");
                RefreshItemList();
                ClearDetails();
                return;
            }

            // Calculate value
            int totalValue = sellAmount * selectedItem.sellPrice;

            // Remove items from inventory
            bool removed = InventorySystem.Instance.TryRemoveItemFromGrid(selectedItem.item, sellAmount);
            if (!removed)
            {
                Debug.LogError("[TradeTerminalUI] Failed to remove items from inventory!");
                return;
            }

            // Add currency
            CurrencyManager.Instance.Add(totalValue);

            // Play sound
            if (currentTerminal != null)
            {
                currentTerminal.PlaySellSound();
            }

            Debug.Log($"[TradeTerminalUI] Sold {sellAmount}x {selectedItem.item.itemName} for {totalValue} credits");

            // Refresh UI
            RefreshItemList();
            UpdateCurrencyDisplay();

            // Try to reselect the same item if it still exists
            ItemSO soldItem = selectedItem.item;
            selectedItem = null;
            sellAmount = 1;

            foreach (var sellable in sellableItems)
            {
                if (sellable.item == soldItem)
                {
                    SelectItem(sellable);
                    break;
                }
            }

            if (selectedItem == null)
            {
                ClearDetails();
            }

            // Refresh inventory UI if open
            if (InventoryUI.InventoryUIManager.Instance != null)
            {
                InventoryUI.InventoryUIManager.Instance.RefreshAllSlots();
            }
        }

        private void OnDropClicked()
        {
            if (selectedItem == null || sellAmount <= 0) return;

            Debug.Log($"[TradeTerminalUI] Pressed Drop for {selectedItem.item.itemName} amount={sellAmount}");

            // Verify the player still has the items
            int currentOwned = InventorySystem.Instance.GetTotalItemCount(selectedItem.item);
            if (currentOwned < sellAmount)
            {
                Debug.LogWarning($"[TradeTerminalUI] Not enough items to drop! Had {currentOwned}, tried to drop {sellAmount}");
                RefreshItemList();
                ClearDetails();
                return;
            }

            // Remove items from inventory
            bool removed = InventorySystem.Instance.TryRemoveItemFromGrid(selectedItem.item, sellAmount);
            if (!removed)
            {
                Debug.LogError("[TradeTerminalUI] Failed to remove items from inventory for drop!");
                return;
            }

            // Drop into world using WorldDropManager
            if (WorldDropManager.Instance != null)
            {
                WorldDropManager.Instance.DropItem(selectedItem.item, sellAmount);
                Debug.Log($"[TradeTerminalUI] Dropped {sellAmount}x {selectedItem.item.itemName} into world");
            }
            else
            {
                Debug.LogWarning("[TradeTerminalUI] WorldDropManager not found! Items removed but not spawned.");
            }

            // Refresh UI
            RefreshItemList();

            // Try to reselect the same item if it still exists
            ItemSO droppedItem = selectedItem.item;
            selectedItem = null;
            sellAmount = 1;

            foreach (var sellable in sellableItems)
            {
                if (sellable.item == droppedItem)
                {
                    SelectItem(sellable);
                    break;
                }
            }

            if (selectedItem == null)
            {
                ClearDetails();
            }

            // Refresh inventory UI
            if (InventoryUI.InventoryUIManager.Instance != null)
            {
                InventoryUI.InventoryUIManager.Instance.RefreshAllSlots();
            }
        }

        private void OnDestroyClicked()
        {
            if (selectedItem == null || sellAmount <= 0) return;

            Debug.Log($"[TradeTerminalUI] Pressed Destroy for {selectedItem.item.itemName} amount={sellAmount}");

            // Verify the player still has the items
            int currentOwned = InventorySystem.Instance.GetTotalItemCount(selectedItem.item);
            if (currentOwned < sellAmount)
            {
                Debug.LogWarning($"[TradeTerminalUI] Not enough items to destroy! Had {currentOwned}, tried to destroy {sellAmount}");
                RefreshItemList();
                ClearDetails();
                return;
            }

            // Remove items from inventory permanently
            bool removed = InventorySystem.Instance.TryRemoveItemFromGrid(selectedItem.item, sellAmount);
            if (!removed)
            {
                Debug.LogError("[TradeTerminalUI] Failed to remove items from inventory for destroy!");
                return;
            }

            Debug.Log($"[TradeTerminalUI] Destroyed {sellAmount}x {selectedItem.item.itemName} permanently");

            // Refresh UI
            RefreshItemList();

            // Try to reselect the same item if it still exists
            ItemSO destroyedItem = selectedItem.item;
            selectedItem = null;
            sellAmount = 1;

            foreach (var sellable in sellableItems)
            {
                if (sellable.item == destroyedItem)
                {
                    SelectItem(sellable);
                    break;
                }
            }

            if (selectedItem == null)
            {
                ClearDetails();
            }

            // Refresh inventory UI
            if (InventoryUI.InventoryUIManager.Instance != null)
            {
                InventoryUI.InventoryUIManager.Instance.RefreshAllSlots();
            }
        }

        private void OnSellAllClicked()
        {
            if (currentTerminal == null)
            {
                Debug.LogWarning("[TradeTerminalUI] OnSellAllClicked: currentTerminal is null.");
                return;
            }

            // Use the centralized sell service via the terminal
            int gained = currentTerminal.SellAllForPlayer();

            if (gained > 0)
            {
                Debug.Log($"[TradeTerminalUI] Sold all items for {gained} credits");

                // Refresh UI to reflect new inventory and currency
                RefreshItemList();
                UpdateCurrencyDisplay();

                // Clear selection since items may be gone
                ClearDetails();

                // Refresh inventory UI
                if (InventoryUI.InventoryUIManager.Instance != null)
                {
                    InventoryUI.InventoryUIManager.Instance.RefreshAllSlots();
                }
            }
            else
            {
                Debug.Log("[TradeTerminalUI] No sellable items to sell.");
            }
        }

        private void OnCloseClicked()
        {
            if (currentTerminal != null)
            {
                currentTerminal.CloseTerminal();
            }
            else
            {
                HideUI();
            }
        }

        #endregion
    }
}

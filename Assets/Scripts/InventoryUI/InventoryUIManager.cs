using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;
using UnderTheFloor.Inventory;
using UnderTheFloor.UI;
using UnderTheFloor.Crafting;
using UnderTheFloor.World;

namespace UnderTheFloor.InventoryUI
{
    /// <summary>
    /// Manages the inventory UI grid, slot creation, and overall inventory panel state.
    /// </summary>
    public class InventoryUIManager : MonoBehaviour
    {
        [Header("UI References")]
        [SerializeField] private GameObject inventoryPanel;
        [SerializeField] private Transform slotContainer;
        [SerializeField] private Button closeButton;
        [SerializeField] private Button sortButton;
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private GameObject backgroundOverlay;

        [Header("Prefabs")]
        [SerializeField] private GameObject slotPrefab;

        [Header("Settings")]
        [SerializeField] private int slotsPerRow = 5;  // 5 columns for compact left panel
        [SerializeField] private Vector2 slotSize = new Vector2(56, 56);
        [SerializeField] private float slotSpacing = 4f;
        [SerializeField] private KeyCode toggleKey = KeyCode.I;

        [Header("Detail Panel")]
        [SerializeField] private GameObject detailPanel;
        [SerializeField] private Image detailItemIcon;
        [SerializeField] private TextMeshProUGUI detailItemName;
        [SerializeField] private TextMeshProUGUI detailItemAmount;
        [SerializeField] private TextMeshProUGUI detailItemDescription;
        [SerializeField] private Button detailDropButton;
        [SerializeField] private Button detailDestroyButton;

        [Header("Quantity Popup")]
        [SerializeField] private GameObject quantityPopup;
        [SerializeField] private TextMeshProUGUI quantityTitle;
        [SerializeField] private TextMeshProUGUI quantityValue;
        [SerializeField] private Button quantityMinusButton;
        [SerializeField] private Button quantityPlusButton;
        [SerializeField] private Button quantityConfirmButton;
        [SerializeField] private Button quantityCancelButton;

        // Selection state
        private int selectedSlotIndex = -1;
        private bool isDropAction = false; // true = drop, false = destroy
        private int currentQuantity = 1;

        [Header("Debug")]
        [SerializeField] private bool debugMode = true;
        [SerializeField] private bool autoCreateUI = true;

        private List<InventorySlotUI> slots = new List<InventorySlotUI>();
        private bool isInitialized = false;

        public static InventoryUIManager Instance { get; private set; }

        public bool IsOpen => inventoryPanel != null && inventoryPanel.activeSelf;

        /// <summary>
        /// Returns the slot count from InventorySystem (single source of truth).
        /// </summary>
        public int SlotCount => InventorySystem.Instance != null ? InventorySystem.Instance.MaxSlots : 20;

        // References for other UI components
        public InventoryDragController DragController { get; private set; }
        public InventoryTooltip Tooltip { get; private set; }
        public InventoryTrashSlot TrashSlot { get; private set; }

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
            if (autoCreateUI)
            {
                CreateInventoryUI();
            }

            Initialize();
        }

        private void Update()
        {
            // Toggle inventory with key
            if (Input.GetKeyDown(toggleKey))
            {
                // Don't toggle if pause menu is open
                if (!UIState.IsPauseMenuOpen)
                {
                    ToggleInventory();
                }
            }

            // Close with Escape if open
            if (IsOpen && Input.GetKeyDown(KeyCode.Escape))
            {
                CloseInventory();
            }
        }

        private void Initialize()
        {
            if (isInitialized) return;

            // Get or create drag controller
            DragController = GetComponent<InventoryDragController>();
            if (DragController == null)
            {
                DragController = gameObject.AddComponent<InventoryDragController>();
            }

            // Find tooltip
            Tooltip = GetComponentInChildren<InventoryTooltip>(true);

            // Find trash slot
            TrashSlot = GetComponentInChildren<InventoryTrashSlot>(true);

            // Subscribe to inventory changes
            if (InventorySystem.Instance != null)
            {
                InventorySystem.Instance.OnInventoryChanged += RefreshAllSlots;
                InventorySystem.Instance.OnInventoryCapacityChanged += HandleCapacityChanged;
            }

            // Subscribe to inventory full event for player feedback
            GameEvents.OnInventoryFull += HandleInventoryFull;

            // Setup buttons
            if (closeButton != null)
            {
                closeButton.onClick.RemoveAllListeners();
                closeButton.onClick.AddListener(CloseInventory);
            }

            if (sortButton != null)
            {
                sortButton.onClick.RemoveAllListeners();
                sortButton.onClick.AddListener(OnSortClicked);
            }

            // Setup detail panel buttons
            if (detailDropButton != null)
            {
                detailDropButton.onClick.RemoveAllListeners();
                detailDropButton.onClick.AddListener(OnDropClicked);
            }

            if (detailDestroyButton != null)
            {
                detailDestroyButton.onClick.RemoveAllListeners();
                detailDestroyButton.onClick.AddListener(OnDestroyClicked);
            }

            // Setup quantity popup buttons
            if (quantityMinusButton != null)
            {
                quantityMinusButton.onClick.RemoveAllListeners();
                quantityMinusButton.onClick.AddListener(OnQuantityMinus);
            }

            if (quantityPlusButton != null)
            {
                quantityPlusButton.onClick.RemoveAllListeners();
                quantityPlusButton.onClick.AddListener(OnQuantityPlus);
            }

            if (quantityConfirmButton != null)
            {
                quantityConfirmButton.onClick.RemoveAllListeners();
                quantityConfirmButton.onClick.AddListener(OnQuantityConfirm);
            }

            if (quantityCancelButton != null)
            {
                quantityCancelButton.onClick.RemoveAllListeners();
                quantityCancelButton.onClick.AddListener(OnQuantityCancel);
            }

            // Create slots
            CreateSlots();

            // Hide panel initially
            if (inventoryPanel != null)
            {
                inventoryPanel.SetActive(false);
            }

            isInitialized = true;

            if (debugMode)
            {
                Debug.Log($"[InventoryUIManager] Initialized with {slots.Count} slots");
            }
        }

        private void CreateSlots()
        {
            // Clear existing slots from our list
            foreach (var slot in slots)
            {
                if (slot != null)
                {
                    Destroy(slot.gameObject);
                }
            }
            slots.Clear();

            if (slotContainer == null)
            {
                Debug.LogError("[InventoryUIManager] slotContainer is null!");
                return;
            }

            // Also clear any existing children in the container (pre-made slots)
            for (int i = slotContainer.childCount - 1; i >= 0; i--)
            {
                Destroy(slotContainer.GetChild(i).gameObject);
            }

            // Create slot prefab if not assigned
            if (slotPrefab == null)
            {
                slotPrefab = CreateSlotPrefab();
            }

            // Get slot count from InventorySystem (single source of truth)
            int numSlots = SlotCount;
            Debug.Log($"[InventoryUIManager] Creating {numSlots} slots (from InventorySystem.MaxSlots)");

            // Create slots
            for (int i = 0; i < numSlots; i++)
            {
                GameObject slotObj = Instantiate(slotPrefab, slotContainer);
                slotObj.name = $"Slot_{i}";

                InventorySlotUI slotUI = slotObj.GetComponent<InventorySlotUI>();
                if (slotUI == null)
                {
                    slotUI = slotObj.AddComponent<InventorySlotUI>();
                }

                slotUI.Initialize(i, this);
                slots.Add(slotUI);
            }

            if (debugMode)
            {
                Debug.Log($"[InventoryUIManager] Created {slots.Count} inventory slots (InventorySystem.MaxSlots = {numSlots})");
            }
        }

        private GameObject CreateSlotPrefab()
        {
            // Create slot prefab dynamically
            GameObject slot = new GameObject("SlotPrefab");

            // Add RectTransform
            RectTransform rect = slot.AddComponent<RectTransform>();
            rect.sizeDelta = slotSize;

            // Add background image
            Image bg = slot.AddComponent<Image>();
            bg.color = new Color(0.2f, 0.2f, 0.2f, 0.8f);

            // Add InventorySlotUI component
            slot.AddComponent<InventorySlotUI>();

            // Create icon child
            GameObject iconObj = new GameObject("ItemIcon");
            iconObj.transform.SetParent(slot.transform, false);
            RectTransform iconRect = iconObj.AddComponent<RectTransform>();
            iconRect.anchorMin = Vector2.zero;
            iconRect.anchorMax = Vector2.one;
            iconRect.offsetMin = new Vector2(4, 4);
            iconRect.offsetMax = new Vector2(-4, -4);
            Image icon = iconObj.AddComponent<Image>();
            icon.color = Color.white;
            icon.raycastTarget = false;
            icon.enabled = false; // Hidden by default

            // Create count text child
            GameObject countObj = new GameObject("CountText");
            countObj.transform.SetParent(slot.transform, false);
            RectTransform countRect = countObj.AddComponent<RectTransform>();
            countRect.anchorMin = new Vector2(1, 0);
            countRect.anchorMax = new Vector2(1, 0);
            countRect.pivot = new Vector2(1, 0);
            countRect.anchoredPosition = new Vector2(-4, 4);
            countRect.sizeDelta = new Vector2(40, 20);
            TextMeshProUGUI countText = countObj.AddComponent<TextMeshProUGUI>();
            countText.fontSize = 14;
            countText.alignment = TextAlignmentOptions.BottomRight;
            countText.color = Color.white;
            countText.raycastTarget = false;
            countText.text = "";

            return slot;
        }

        public void OpenInventory()
        {
            if (inventoryPanel == null) return;

            // Don't open if another blocking UI is open
            if (UIState.IsPauseMenuOpen) return;

            // Ensure subscription to inventory events (in case InventorySystem wasn't ready at Start)
            EnsureInventorySubscription();

            // Show background overlay
            if (backgroundOverlay != null)
            {
                backgroundOverlay.SetActive(true);
            }

            inventoryPanel.SetActive(true);
            UIState.IsInventoryUIOpen = true;

            RefreshAllSlots();

            if (debugMode)
            {
                int filledSlots = 0;
                for (int i = 0; i < slots.Count; i++)
                {
                    var stack = InventorySystem.Instance?.GetStackAt(i);
                    if (stack.HasValue && !stack.Value.IsEmpty)
                    {
                        filledSlots++;
                        Debug.Log($"[InventoryUIManager] Slot {i}: {stack.Value.amount}x {stack.Value.item?.itemName}");
                    }
                }
                Debug.Log($"[InventoryUIManager] Inventory opened. {filledSlots} filled slots.");
            }
        }

        private void EnsureInventorySubscription()
        {
            if (InventorySystem.Instance != null)
            {
                // Remove existing subscriptions to avoid duplicates
                InventorySystem.Instance.OnInventoryChanged -= RefreshAllSlots;
                InventorySystem.Instance.OnInventoryChanged += RefreshAllSlots;
                InventorySystem.Instance.OnInventoryCapacityChanged -= HandleCapacityChanged;
                InventorySystem.Instance.OnInventoryCapacityChanged += HandleCapacityChanged;
            }
        }

        public void CloseInventory()
        {
            if (inventoryPanel == null) return;

            // Return any held item to inventory
            if (DragController != null && DragController.HasHeldStack)
            {
                DragController.ReturnHeldStackToInventory();
            }

            // Hide background overlay
            if (backgroundOverlay != null)
            {
                backgroundOverlay.SetActive(false);
            }

            inventoryPanel.SetActive(false);
            UIState.IsInventoryUIOpen = false;

            // Hide tooltip
            if (Tooltip != null)
            {
                Tooltip.Hide();
            }

            if (debugMode)
            {
                Debug.Log("[InventoryUIManager] Inventory closed");
            }
        }

        public void ToggleInventory()
        {
            if (IsOpen)
            {
                CloseInventory();
            }
            else
            {
                OpenInventory();
            }
        }

        public void RefreshAllSlots()
        {
            if (InventorySystem.Instance == null) return;

            for (int i = 0; i < slots.Count; i++)
            {
                ItemStack stack = InventorySystem.Instance.GetStackAt(i);
                slots[i].UpdateDisplay(stack);
            }
        }

        public void RefreshSlot(int index)
        {
            if (index < 0 || index >= slots.Count) return;
            if (InventorySystem.Instance == null) return;

            ItemStack stack = InventorySystem.Instance.GetStackAt(index);
            slots[index].UpdateDisplay(stack);
        }

        private void OnSortClicked()
        {
            if (InventorySystem.Instance != null)
            {
                InventorySystem.Instance.SortItems(InventorySortMode.ByType);
                RefreshAllSlots();

                if (debugMode)
                {
                    Debug.Log("[InventoryUIManager] Inventory sorted");
                }
            }
        }

        public InventorySlotUI GetSlotAt(int index)
        {
            if (index < 0 || index >= slots.Count) return null;
            return slots[index];
        }

        #region Selection and Detail Panel

        /// <summary>
        /// Called when a slot is selected (clicked without dragging).
        /// </summary>
        public void SelectSlot(int slotIndex)
        {
            // Deselect previous
            if (selectedSlotIndex >= 0 && selectedSlotIndex < slots.Count)
            {
                slots[selectedSlotIndex].SetSelected(false);
            }

            selectedSlotIndex = slotIndex;

            if (slotIndex >= 0 && slotIndex < slots.Count)
            {
                slots[slotIndex].SetSelected(true);
                UpdateDetailPanel();
                Debug.Log($"[InventoryUIManager] Selected slot {slotIndex}");
            }
            else
            {
                ClearDetailPanel();
            }
        }

        /// <summary>
        /// Clear selection.
        /// </summary>
        public void ClearSelection()
        {
            if (selectedSlotIndex >= 0 && selectedSlotIndex < slots.Count)
            {
                slots[selectedSlotIndex].SetSelected(false);
            }
            selectedSlotIndex = -1;
            ClearDetailPanel();
        }

        /// <summary>
        /// Update the detail panel with the currently selected item.
        /// </summary>
        private void UpdateDetailPanel()
        {
            if (detailPanel == null) return;
            if (InventorySystem.Instance == null) return;
            if (selectedSlotIndex < 0) return;

            ItemStack stack = InventorySystem.Instance.GetStackAt(selectedSlotIndex);

            if (stack.IsEmpty)
            {
                ClearDetailPanel();
                return;
            }

            detailPanel.SetActive(true);

            if (detailItemIcon != null)
            {
                detailItemIcon.sprite = stack.item.icon;
                detailItemIcon.enabled = stack.item.icon != null;
            }

            if (detailItemName != null)
            {
                detailItemName.text = stack.item.itemName;
            }

            if (detailItemAmount != null)
            {
                detailItemAmount.text = $"Amount: {stack.amount}";
            }

            if (detailItemDescription != null)
            {
                detailItemDescription.text = !string.IsNullOrEmpty(stack.item.description)
                    ? stack.item.description
                    : "No description available.";
            }

            // Enable buttons
            if (detailDropButton != null) detailDropButton.interactable = true;
            if (detailDestroyButton != null) detailDestroyButton.interactable = true;
        }

        /// <summary>
        /// Clear the detail panel.
        /// </summary>
        private void ClearDetailPanel()
        {
            if (detailPanel == null) return;

            if (detailItemIcon != null)
            {
                detailItemIcon.sprite = null;
                detailItemIcon.enabled = false;
            }

            if (detailItemName != null)
            {
                detailItemName.text = "No Item Selected";
            }

            if (detailItemAmount != null)
            {
                detailItemAmount.text = "";
            }

            if (detailItemDescription != null)
            {
                detailItemDescription.text = "Click on an item in your inventory to see its details.";
            }

            // Disable buttons
            if (detailDropButton != null) detailDropButton.interactable = false;
            if (detailDestroyButton != null) detailDestroyButton.interactable = false;
        }

        /// <summary>
        /// Called when Drop button is clicked.
        /// </summary>
        private void OnDropClicked()
        {
            if (selectedSlotIndex < 0 || InventorySystem.Instance == null) return;

            ItemStack stack = InventorySystem.Instance.GetStackAt(selectedSlotIndex);
            if (stack.IsEmpty) return;

            isDropAction = true;

            if (stack.amount == 1)
            {
                // Drop immediately
                PerformDrop(1);
            }
            else
            {
                // Show quantity popup
                ShowQuantityPopup(stack.item.itemName, stack.amount);
            }
        }

        /// <summary>
        /// Called when Destroy button is clicked.
        /// </summary>
        private void OnDestroyClicked()
        {
            if (selectedSlotIndex < 0 || InventorySystem.Instance == null) return;

            ItemStack stack = InventorySystem.Instance.GetStackAt(selectedSlotIndex);
            if (stack.IsEmpty) return;

            isDropAction = false;

            if (stack.amount == 1)
            {
                // Destroy immediately
                PerformDestroy(1);
            }
            else
            {
                // Show quantity popup
                ShowQuantityPopup(stack.item.itemName, stack.amount);
            }
        }

        /// <summary>
        /// Perform the drop action.
        /// </summary>
        private void PerformDrop(int amount)
        {
            if (selectedSlotIndex < 0 || InventorySystem.Instance == null) return;

            ItemStack stack = InventorySystem.Instance.GetStackAt(selectedSlotIndex);
            if (stack.IsEmpty) return;

            int actualRemoved = InventorySystem.Instance.RemoveFromSlot(selectedSlotIndex, amount);

            if (actualRemoved > 0 && WorldDropManager.Instance != null)
            {
                WorldDropManager.Instance.DropItem(stack.item, actualRemoved);
                Debug.Log($"[Inventory] Dropped {actualRemoved}x {stack.item.itemName} from slot {selectedSlotIndex}");
            }

            RefreshAllSlots();
            UpdateDetailPanel();
        }

        /// <summary>
        /// Perform the destroy action.
        /// </summary>
        private void PerformDestroy(int amount)
        {
            if (selectedSlotIndex < 0 || InventorySystem.Instance == null) return;

            ItemStack stack = InventorySystem.Instance.GetStackAt(selectedSlotIndex);
            if (stack.IsEmpty) return;

            int actualRemoved = InventorySystem.Instance.RemoveFromSlot(selectedSlotIndex, amount);

            if (actualRemoved > 0)
            {
                Debug.Log($"[Inventory] Destroyed {actualRemoved}x {stack.item.itemName} from slot {selectedSlotIndex}");
            }

            RefreshAllSlots();
            UpdateDetailPanel();
        }

        #endregion

        #region Quantity Popup

        private void ShowQuantityPopup(string itemName, int maxAmount)
        {
            if (quantityPopup == null) return;

            currentQuantity = 1;

            if (quantityTitle != null)
            {
                string action = isDropAction ? "Drop" : "Destroy";
                quantityTitle.text = $"{action} {itemName}";
            }

            UpdateQuantityDisplay(maxAmount);
            quantityPopup.SetActive(true);
        }

        private void HideQuantityPopup()
        {
            if (quantityPopup != null)
            {
                quantityPopup.SetActive(false);
            }
        }

        private void UpdateQuantityDisplay(int maxAmount)
        {
            if (quantityValue != null)
            {
                quantityValue.text = $"{currentQuantity} / {maxAmount}";
            }
        }

        private void OnQuantityMinus()
        {
            if (currentQuantity > 1)
            {
                currentQuantity--;
                if (selectedSlotIndex >= 0 && InventorySystem.Instance != null)
                {
                    ItemStack stack = InventorySystem.Instance.GetStackAt(selectedSlotIndex);
                    UpdateQuantityDisplay(stack.amount);
                }
            }
        }

        private void OnQuantityPlus()
        {
            if (selectedSlotIndex >= 0 && InventorySystem.Instance != null)
            {
                ItemStack stack = InventorySystem.Instance.GetStackAt(selectedSlotIndex);
                if (currentQuantity < stack.amount)
                {
                    currentQuantity++;
                    UpdateQuantityDisplay(stack.amount);
                }
            }
        }

        private void OnQuantityConfirm()
        {
            HideQuantityPopup();

            if (isDropAction)
            {
                PerformDrop(currentQuantity);
            }
            else
            {
                PerformDestroy(currentQuantity);
            }
        }

        private void OnQuantityCancel()
        {
            HideQuantityPopup();
        }

        #endregion

        private void OnDestroy()
        {
            if (InventorySystem.Instance != null)
            {
                InventorySystem.Instance.OnInventoryChanged -= RefreshAllSlots;
                InventorySystem.Instance.OnInventoryCapacityChanged -= HandleCapacityChanged;
            }

            // Unsubscribe from inventory full event
            GameEvents.OnInventoryFull -= HandleInventoryFull;
        }

        /// <summary>
        /// Called when inventory capacity changes (e.g., from an upgrade).
        /// Rebuilds the slot UI to match the new capacity.
        /// </summary>
        private void HandleCapacityChanged(int oldCapacity, int newCapacity)
        {
            Debug.Log($"[InventoryUIManager] Inventory capacity changed: {oldCapacity} -> {newCapacity} slots. Rebuilding UI...");

            // Rebuild slots to match new capacity
            CreateSlots();

            // Refresh all slots with current inventory data
            RefreshAllSlots();

            // Show notification
            if (PickupNotificationSystem.Instance != null)
            {
                int delta = newCapacity - oldCapacity;
                if (delta > 0)
                {
                    PickupNotificationSystem.Instance.ShowNotification($"Inventory expanded! +{delta} slots");
                }
            }
        }

        /// <summary>
        /// Called when inventory is full and an item could not be added.
        /// Shows feedback to the player.
        /// </summary>
        private void HandleInventoryFull()
        {
            Debug.Log("[InventoryUIManager] Inventory is full.");

            // Show notification via PickupNotificationSystem
            if (PickupNotificationSystem.Instance != null)
            {
                PickupNotificationSystem.Instance.ShowNotification("Inventory is full!");
            }
        }

        #region Auto UI Creation

        private void CreateInventoryUI()
        {
            // Find or create canvas
            Canvas canvas = FindMainCanvas();
            if (canvas == null)
            {
                Debug.LogError("[InventoryUIManager] No UI Canvas found!");
                return;
            }

            // Check if inventory panel already exists
            if (inventoryPanel != null) return;

            Transform existing = canvas.transform.Find("InventoryPanel");
            if (existing != null)
            {
                inventoryPanel = existing.gameObject;
                FindUIReferences();
                return;
            }

            // Create the inventory panel
            CreateInventoryPanelUI(canvas.transform);

            if (debugMode)
            {
                Debug.Log("[InventoryUIManager] Created inventory UI structure");
            }
        }

        private Canvas FindMainCanvas()
        {
            // First check if we're already under a Canvas via parent transform
            Transform current = transform.parent;
            while (current != null)
            {
                Canvas canvas = current.GetComponent<Canvas>();
                if (canvas != null)
                {
                    if (debugMode) Debug.Log($"[InventoryUIManager] Found parent canvas: {canvas.name}");
                    return canvas;
                }
                current = current.parent;
            }

            // Try to find HUDCanvas by name
            var hudCanvas = GameObject.Find("HUDCanvas");
            if (hudCanvas != null)
            {
                Canvas canvas = hudCanvas.GetComponent<Canvas>();
                if (canvas != null)
                {
                    if (debugMode) Debug.Log($"[InventoryUIManager] Found HUDCanvas by name with Canvas component");
                    return canvas;
                }
                else
                {
                    if (debugMode) Debug.Log($"[InventoryUIManager] Found HUDCanvas but it has no Canvas component!");
                }
            }

            // Try any canvas with "HUD" in name
            foreach (var canvas in FindObjectsOfType<Canvas>())
            {
                if (canvas.name.Contains("HUD") || canvas.name.Contains("UI"))
                {
                    if (debugMode) Debug.Log($"[InventoryUIManager] Found canvas by search: {canvas.name}");
                    return canvas;
                }
            }

            // Return first canvas found
            Canvas firstCanvas = FindObjectOfType<Canvas>();
            if (firstCanvas != null && debugMode)
            {
                Debug.Log($"[InventoryUIManager] Using first available canvas: {firstCanvas.name}");
            }
            return firstCanvas;
        }

        private void CreateInventoryPanelUI(Transform canvasTransform)
        {
            // Create background overlay first (so it appears behind the panel)
            CreateBackgroundOverlay(canvasTransform);

            // Get slot count from InventorySystem (single source of truth)
            int numSlots = SlotCount;

            // Calculate sizes for 2-panel layout
            int rows = Mathf.CeilToInt((float)numSlots / slotsPerRow);
            float gridWidth = slotsPerRow * (slotSize.x + slotSpacing) + slotSpacing + 20;
            float gridHeight = rows * (slotSize.y + slotSpacing) + slotSpacing;
            float detailPanelWidth = 220f; // Right panel width
            float totalWidth = gridWidth + detailPanelWidth + 20; // Left + right + padding
            float totalHeight = Mathf.Max(gridHeight + 70, 350); // Ensure minimum height

            Debug.Log($"[InventoryUIManager] Creating inventory panel for {numSlots} slots ({slotsPerRow} per row, {rows} rows)");

            // Main panel (container for both left and right)
            inventoryPanel = new GameObject("InventoryPanel");
            inventoryPanel.transform.SetParent(canvasTransform, false);
            RectTransform panelRect = inventoryPanel.AddComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.5f, 0.5f);
            panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.pivot = new Vector2(0.5f, 0.5f);
            panelRect.sizeDelta = new Vector2(totalWidth, totalHeight);

            // Background
            Image panelBg = inventoryPanel.AddComponent<Image>();
            panelBg.color = new Color(0.1f, 0.1f, 0.1f, 0.95f);

            // Header
            GameObject header = new GameObject("Header");
            header.transform.SetParent(inventoryPanel.transform, false);
            RectTransform headerRect = header.AddComponent<RectTransform>();
            headerRect.anchorMin = new Vector2(0, 1);
            headerRect.anchorMax = new Vector2(1, 1);
            headerRect.pivot = new Vector2(0.5f, 1);
            headerRect.anchoredPosition = Vector2.zero;
            headerRect.sizeDelta = new Vector2(0, 50);

            // Title
            GameObject titleObj = new GameObject("TitleText");
            titleObj.transform.SetParent(header.transform, false);
            RectTransform titleRect = titleObj.AddComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0, 0);
            titleRect.anchorMax = new Vector2(1, 1);
            titleRect.offsetMin = new Vector2(20, 5);
            titleRect.offsetMax = new Vector2(-60, -5);
            titleText = titleObj.AddComponent<TextMeshProUGUI>();
            titleText.text = "Inventory";
            titleText.fontSize = 24;
            titleText.alignment = TextAlignmentOptions.MidlineLeft;
            titleText.color = Color.white;

            // Close button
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
            closeButton = closeObj.AddComponent<Button>();
            closeButton.targetGraphic = closeBg;

            GameObject closeTextObj = new GameObject("Text");
            closeTextObj.transform.SetParent(closeObj.transform, false);
            RectTransform closeTextRect = closeTextObj.AddComponent<RectTransform>();
            closeTextRect.anchorMin = Vector2.zero;
            closeTextRect.anchorMax = Vector2.one;
            closeTextRect.sizeDelta = Vector2.zero;
            TextMeshProUGUI closeText = closeTextObj.AddComponent<TextMeshProUGUI>();
            closeText.text = "X";
            closeText.fontSize = 20;
            closeText.alignment = TextAlignmentOptions.Center;
            closeText.color = Color.white;
            closeText.raycastTarget = false;

            // LEFT PANEL - Slot container with GridLayoutGroup
            float leftPanelWidth = slotsPerRow * (slotSize.x + slotSpacing) + slotSpacing + 20;

            GameObject leftPanel = new GameObject("LeftPanel");
            leftPanel.transform.SetParent(inventoryPanel.transform, false);
            RectTransform leftRect = leftPanel.AddComponent<RectTransform>();
            leftRect.anchorMin = new Vector2(0, 0);
            leftRect.anchorMax = new Vector2(0, 1);
            leftRect.pivot = new Vector2(0, 0.5f);
            leftRect.anchoredPosition = Vector2.zero;
            leftRect.sizeDelta = new Vector2(leftPanelWidth, 0);

            GameObject containerObj = new GameObject("SlotContainer");
            containerObj.transform.SetParent(leftPanel.transform, false);
            RectTransform containerRect = containerObj.AddComponent<RectTransform>();
            containerRect.anchorMin = new Vector2(0, 0);
            containerRect.anchorMax = new Vector2(1, 1);
            containerRect.offsetMin = new Vector2(10, 60);
            containerRect.offsetMax = new Vector2(-10, -55);
            slotContainer = containerObj.transform;

            GridLayoutGroup grid = containerObj.AddComponent<GridLayoutGroup>();
            grid.cellSize = slotSize;
            grid.spacing = new Vector2(slotSpacing, slotSpacing);
            grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
            grid.startAxis = GridLayoutGroup.Axis.Horizontal;
            grid.childAlignment = TextAnchor.UpperLeft;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = slotsPerRow;

            // Footer for left panel (sort + trash)
            GameObject footer = new GameObject("Footer");
            footer.transform.SetParent(leftPanel.transform, false);
            RectTransform footerRect = footer.AddComponent<RectTransform>();
            footerRect.anchorMin = new Vector2(0, 0);
            footerRect.anchorMax = new Vector2(1, 0);
            footerRect.pivot = new Vector2(0.5f, 0);
            footerRect.anchoredPosition = Vector2.zero;
            footerRect.sizeDelta = new Vector2(0, 55);

            // Sort button
            GameObject sortObj = new GameObject("SortButton");
            sortObj.transform.SetParent(footer.transform, false);
            RectTransform sortRect = sortObj.AddComponent<RectTransform>();
            sortRect.anchorMin = new Vector2(0, 0.5f);
            sortRect.anchorMax = new Vector2(0, 0.5f);
            sortRect.pivot = new Vector2(0, 0.5f);
            sortRect.anchoredPosition = new Vector2(10, 0);
            sortRect.sizeDelta = new Vector2(70, 32);
            Image sortBg = sortObj.AddComponent<Image>();
            sortBg.color = new Color(0.3f, 0.3f, 0.5f, 1f);
            sortButton = sortObj.AddComponent<Button>();
            sortButton.targetGraphic = sortBg;

            GameObject sortTextObj = new GameObject("Text");
            sortTextObj.transform.SetParent(sortObj.transform, false);
            RectTransform sortTextRect = sortTextObj.AddComponent<RectTransform>();
            sortTextRect.anchorMin = Vector2.zero;
            sortTextRect.anchorMax = Vector2.one;
            sortTextRect.sizeDelta = Vector2.zero;
            TextMeshProUGUI sortText = sortTextObj.AddComponent<TextMeshProUGUI>();
            sortText.text = "Sort";
            sortText.fontSize = 14;
            sortText.alignment = TextAlignmentOptions.Center;
            sortText.color = Color.white;
            sortText.raycastTarget = false;

            // Trash slot
            GameObject trashObj = new GameObject("TrashSlot");
            trashObj.transform.SetParent(footer.transform, false);
            RectTransform trashRect = trashObj.AddComponent<RectTransform>();
            trashRect.anchorMin = new Vector2(1, 0.5f);
            trashRect.anchorMax = new Vector2(1, 0.5f);
            trashRect.pivot = new Vector2(1, 0.5f);
            trashRect.anchoredPosition = new Vector2(-10, 0);
            trashRect.sizeDelta = new Vector2(45, 45);
            Image trashBg = trashObj.AddComponent<Image>();
            trashBg.color = new Color(0.5f, 0.2f, 0.2f, 1f);
            InventoryTrashSlot trash = trashObj.AddComponent<InventoryTrashSlot>();

            GameObject trashTextObj = new GameObject("Text");
            trashTextObj.transform.SetParent(trashObj.transform, false);
            RectTransform trashTextRect = trashTextObj.AddComponent<RectTransform>();
            trashTextRect.anchorMin = Vector2.zero;
            trashTextRect.anchorMax = Vector2.one;
            trashTextRect.sizeDelta = Vector2.zero;
            TextMeshProUGUI trashText = trashTextObj.AddComponent<TextMeshProUGUI>();
            trashText.text = "Trash";
            trashText.fontSize = 9;
            trashText.alignment = TextAlignmentOptions.Center;
            trashText.color = Color.white;
            trashText.raycastTarget = false;

            // RIGHT PANEL - Item Detail Panel
            CreateDetailPanel(inventoryPanel.transform, leftPanelWidth);

            // Create tooltip
            CreateTooltip(inventoryPanel.transform);

            // Create confirmation popup
            CreateConfirmationPopup(inventoryPanel.transform);

            // Create drag icon
            CreateDragIcon(canvasTransform);
        }

        private void CreateTooltip(Transform parent)
        {
            GameObject tooltipObj = new GameObject("Tooltip");
            tooltipObj.transform.SetParent(parent, false);
            RectTransform tooltipRect = tooltipObj.AddComponent<RectTransform>();
            tooltipRect.sizeDelta = new Vector2(200, 120);
            tooltipRect.anchorMin = new Vector2(0, 1);
            tooltipRect.anchorMax = new Vector2(0, 1);
            tooltipRect.pivot = new Vector2(0, 1);

            Image tooltipBg = tooltipObj.AddComponent<Image>();
            tooltipBg.color = new Color(0.1f, 0.1f, 0.1f, 0.95f);
            tooltipBg.raycastTarget = false;

            InventoryTooltip tooltip = tooltipObj.AddComponent<InventoryTooltip>();

            // Item name
            GameObject nameObj = new GameObject("ItemName");
            nameObj.transform.SetParent(tooltipObj.transform, false);
            RectTransform nameRect = nameObj.AddComponent<RectTransform>();
            nameRect.anchorMin = new Vector2(0, 1);
            nameRect.anchorMax = new Vector2(1, 1);
            nameRect.pivot = new Vector2(0.5f, 1);
            nameRect.anchoredPosition = new Vector2(0, -5);
            nameRect.sizeDelta = new Vector2(-20, 25);
            TextMeshProUGUI nameText = nameObj.AddComponent<TextMeshProUGUI>();
            nameText.fontSize = 16;
            nameText.fontStyle = FontStyles.Bold;
            nameText.alignment = TextAlignmentOptions.TopLeft;
            nameText.color = Color.white;
            nameText.raycastTarget = false;

            // Description
            GameObject descObj = new GameObject("Description");
            descObj.transform.SetParent(tooltipObj.transform, false);
            RectTransform descRect = descObj.AddComponent<RectTransform>();
            descRect.anchorMin = new Vector2(0, 0);
            descRect.anchorMax = new Vector2(1, 1);
            descRect.offsetMin = new Vector2(10, 30);
            descRect.offsetMax = new Vector2(-10, -35);
            TextMeshProUGUI descText = descObj.AddComponent<TextMeshProUGUI>();
            descText.fontSize = 12;
            descText.alignment = TextAlignmentOptions.TopLeft;
            descText.color = new Color(0.8f, 0.8f, 0.8f, 1f);
            descText.raycastTarget = false;

            // Stack info
            GameObject stackObj = new GameObject("StackInfo");
            stackObj.transform.SetParent(tooltipObj.transform, false);
            RectTransform stackRect = stackObj.AddComponent<RectTransform>();
            stackRect.anchorMin = new Vector2(0, 0);
            stackRect.anchorMax = new Vector2(1, 0);
            stackRect.pivot = new Vector2(0.5f, 0);
            stackRect.anchoredPosition = new Vector2(0, 5);
            stackRect.sizeDelta = new Vector2(-20, 20);
            TextMeshProUGUI stackText = stackObj.AddComponent<TextMeshProUGUI>();
            stackText.fontSize = 11;
            stackText.alignment = TextAlignmentOptions.BottomLeft;
            stackText.color = new Color(0.6f, 0.6f, 0.6f, 1f);
            stackText.raycastTarget = false;

            tooltip.Initialize(nameText, descText, stackText);
            tooltipObj.SetActive(false);
        }

        private void CreateDetailPanel(Transform parent, float leftPanelWidth)
        {
            // Detail panel container (right side)
            detailPanel = new GameObject("DetailPanel");
            detailPanel.transform.SetParent(parent, false);
            RectTransform detailRect = detailPanel.AddComponent<RectTransform>();
            detailRect.anchorMin = new Vector2(0, 0);
            detailRect.anchorMax = new Vector2(1, 1);
            detailRect.offsetMin = new Vector2(leftPanelWidth + 5, 55);
            detailRect.offsetMax = new Vector2(-10, -55);

            Image detailBg = detailPanel.AddComponent<Image>();
            detailBg.color = new Color(0.15f, 0.15f, 0.18f, 0.95f);

            // Large item icon
            GameObject iconObj = new GameObject("ItemIcon");
            iconObj.transform.SetParent(detailPanel.transform, false);
            RectTransform iconRect = iconObj.AddComponent<RectTransform>();
            iconRect.anchorMin = new Vector2(0.5f, 1);
            iconRect.anchorMax = new Vector2(0.5f, 1);
            iconRect.pivot = new Vector2(0.5f, 1);
            iconRect.anchoredPosition = new Vector2(0, -15);
            iconRect.sizeDelta = new Vector2(80, 80);
            detailItemIcon = iconObj.AddComponent<Image>();
            detailItemIcon.color = Color.white;
            detailItemIcon.enabled = false;
            detailItemIcon.raycastTarget = false;

            // Icon background
            GameObject iconBgObj = new GameObject("IconBg");
            iconBgObj.transform.SetParent(iconObj.transform, false);
            iconBgObj.transform.SetAsFirstSibling();
            RectTransform iconBgRect = iconBgObj.AddComponent<RectTransform>();
            iconBgRect.anchorMin = Vector2.zero;
            iconBgRect.anchorMax = Vector2.one;
            iconBgRect.sizeDelta = Vector2.zero;
            Image iconBgImg = iconBgObj.AddComponent<Image>();
            iconBgImg.color = new Color(0.1f, 0.1f, 0.1f, 0.8f);
            iconBgImg.raycastTarget = false;

            // Item name
            GameObject nameObj = new GameObject("ItemName");
            nameObj.transform.SetParent(detailPanel.transform, false);
            RectTransform nameRect = nameObj.AddComponent<RectTransform>();
            nameRect.anchorMin = new Vector2(0, 1);
            nameRect.anchorMax = new Vector2(1, 1);
            nameRect.pivot = new Vector2(0.5f, 1);
            nameRect.anchoredPosition = new Vector2(0, -105);
            nameRect.sizeDelta = new Vector2(-20, 28);
            detailItemName = nameObj.AddComponent<TextMeshProUGUI>();
            detailItemName.text = "No Item Selected";
            detailItemName.fontSize = 18;
            detailItemName.fontStyle = FontStyles.Bold;
            detailItemName.alignment = TextAlignmentOptions.Center;
            detailItemName.color = Color.white;
            detailItemName.raycastTarget = false;

            // Item amount
            GameObject amountObj = new GameObject("ItemAmount");
            amountObj.transform.SetParent(detailPanel.transform, false);
            RectTransform amountRect = amountObj.AddComponent<RectTransform>();
            amountRect.anchorMin = new Vector2(0, 1);
            amountRect.anchorMax = new Vector2(1, 1);
            amountRect.pivot = new Vector2(0.5f, 1);
            amountRect.anchoredPosition = new Vector2(0, -130);
            amountRect.sizeDelta = new Vector2(-20, 22);
            detailItemAmount = amountObj.AddComponent<TextMeshProUGUI>();
            detailItemAmount.text = "";
            detailItemAmount.fontSize = 14;
            detailItemAmount.alignment = TextAlignmentOptions.Center;
            detailItemAmount.color = new Color(0.7f, 0.9f, 0.7f, 1f);
            detailItemAmount.raycastTarget = false;

            // Item description
            GameObject descObj = new GameObject("ItemDescription");
            descObj.transform.SetParent(detailPanel.transform, false);
            RectTransform descRect = descObj.AddComponent<RectTransform>();
            descRect.anchorMin = new Vector2(0, 1);
            descRect.anchorMax = new Vector2(1, 1);
            descRect.pivot = new Vector2(0.5f, 1);
            descRect.anchoredPosition = new Vector2(0, -155);
            descRect.sizeDelta = new Vector2(-20, 60);
            detailItemDescription = descObj.AddComponent<TextMeshProUGUI>();
            detailItemDescription.text = "Click on an item to see details.";
            detailItemDescription.fontSize = 12;
            detailItemDescription.alignment = TextAlignmentOptions.TopLeft;
            detailItemDescription.color = new Color(0.75f, 0.75f, 0.75f, 1f);
            detailItemDescription.raycastTarget = false;
            detailItemDescription.enableWordWrapping = true;

            // Drop button
            GameObject dropObj = new GameObject("DropButton");
            dropObj.transform.SetParent(detailPanel.transform, false);
            RectTransform dropRect = dropObj.AddComponent<RectTransform>();
            dropRect.anchorMin = new Vector2(0, 0);
            dropRect.anchorMax = new Vector2(0.5f, 0);
            dropRect.pivot = new Vector2(0.5f, 0);
            dropRect.anchoredPosition = new Vector2(0, 10);
            dropRect.sizeDelta = new Vector2(-15, 35);
            Image dropBg = dropObj.AddComponent<Image>();
            dropBg.color = new Color(0.3f, 0.4f, 0.5f, 1f);
            detailDropButton = dropObj.AddComponent<Button>();
            detailDropButton.targetGraphic = dropBg;
            detailDropButton.interactable = false;

            GameObject dropTextObj = new GameObject("Text");
            dropTextObj.transform.SetParent(dropObj.transform, false);
            RectTransform dropTextRect = dropTextObj.AddComponent<RectTransform>();
            dropTextRect.anchorMin = Vector2.zero;
            dropTextRect.anchorMax = Vector2.one;
            dropTextRect.sizeDelta = Vector2.zero;
            TextMeshProUGUI dropText = dropTextObj.AddComponent<TextMeshProUGUI>();
            dropText.text = "Drop";
            dropText.fontSize = 14;
            dropText.alignment = TextAlignmentOptions.Center;
            dropText.color = Color.white;
            dropText.raycastTarget = false;

            // Destroy button
            GameObject destroyObj = new GameObject("DestroyButton");
            destroyObj.transform.SetParent(detailPanel.transform, false);
            RectTransform destroyRect = destroyObj.AddComponent<RectTransform>();
            destroyRect.anchorMin = new Vector2(0.5f, 0);
            destroyRect.anchorMax = new Vector2(1, 0);
            destroyRect.pivot = new Vector2(0.5f, 0);
            destroyRect.anchoredPosition = new Vector2(0, 10);
            destroyRect.sizeDelta = new Vector2(-15, 35);
            Image destroyBg = destroyObj.AddComponent<Image>();
            destroyBg.color = new Color(0.6f, 0.25f, 0.25f, 1f);
            detailDestroyButton = destroyObj.AddComponent<Button>();
            detailDestroyButton.targetGraphic = destroyBg;
            detailDestroyButton.interactable = false;

            GameObject destroyTextObj = new GameObject("Text");
            destroyTextObj.transform.SetParent(destroyObj.transform, false);
            RectTransform destroyTextRect = destroyTextObj.AddComponent<RectTransform>();
            destroyTextRect.anchorMin = Vector2.zero;
            destroyTextRect.anchorMax = Vector2.one;
            destroyTextRect.sizeDelta = Vector2.zero;
            TextMeshProUGUI destroyText = destroyTextObj.AddComponent<TextMeshProUGUI>();
            destroyText.text = "Destroy";
            destroyText.fontSize = 14;
            destroyText.alignment = TextAlignmentOptions.Center;
            destroyText.color = Color.white;
            destroyText.raycastTarget = false;

            // Create quantity popup
            CreateQuantityPopup(detailPanel.transform);
        }

        private void CreateQuantityPopup(Transform parent)
        {
            quantityPopup = new GameObject("QuantityPopup");
            quantityPopup.transform.SetParent(parent, false);
            RectTransform popupRect = quantityPopup.AddComponent<RectTransform>();
            popupRect.anchorMin = new Vector2(0.5f, 0.5f);
            popupRect.anchorMax = new Vector2(0.5f, 0.5f);
            popupRect.pivot = new Vector2(0.5f, 0.5f);
            popupRect.sizeDelta = new Vector2(180, 140);

            Image popupBg = quantityPopup.AddComponent<Image>();
            popupBg.color = new Color(0.12f, 0.12f, 0.15f, 0.98f);

            // Title
            GameObject titleObj = new GameObject("Title");
            titleObj.transform.SetParent(quantityPopup.transform, false);
            RectTransform titleRect = titleObj.AddComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0, 1);
            titleRect.anchorMax = new Vector2(1, 1);
            titleRect.pivot = new Vector2(0.5f, 1);
            titleRect.anchoredPosition = new Vector2(0, -10);
            titleRect.sizeDelta = new Vector2(-20, 25);
            quantityTitle = titleObj.AddComponent<TextMeshProUGUI>();
            quantityTitle.text = "Drop Item";
            quantityTitle.fontSize = 14;
            quantityTitle.fontStyle = FontStyles.Bold;
            quantityTitle.alignment = TextAlignmentOptions.Center;
            quantityTitle.color = Color.white;
            quantityTitle.raycastTarget = false;

            // Quantity controls row
            GameObject controlsRow = new GameObject("ControlsRow");
            controlsRow.transform.SetParent(quantityPopup.transform, false);
            RectTransform controlsRect = controlsRow.AddComponent<RectTransform>();
            controlsRect.anchorMin = new Vector2(0.5f, 0.5f);
            controlsRect.anchorMax = new Vector2(0.5f, 0.5f);
            controlsRect.pivot = new Vector2(0.5f, 0.5f);
            controlsRect.anchoredPosition = new Vector2(0, 10);
            controlsRect.sizeDelta = new Vector2(150, 35);

            // Minus button
            GameObject minusObj = new GameObject("MinusButton");
            minusObj.transform.SetParent(controlsRow.transform, false);
            RectTransform minusRect = minusObj.AddComponent<RectTransform>();
            minusRect.anchorMin = new Vector2(0, 0.5f);
            minusRect.anchorMax = new Vector2(0, 0.5f);
            minusRect.pivot = new Vector2(0, 0.5f);
            minusRect.anchoredPosition = new Vector2(0, 0);
            minusRect.sizeDelta = new Vector2(35, 35);
            Image minusBg = minusObj.AddComponent<Image>();
            minusBg.color = new Color(0.4f, 0.4f, 0.4f, 1f);
            quantityMinusButton = minusObj.AddComponent<Button>();
            quantityMinusButton.targetGraphic = minusBg;

            GameObject minusTextObj = new GameObject("Text");
            minusTextObj.transform.SetParent(minusObj.transform, false);
            RectTransform minusTextRect = minusTextObj.AddComponent<RectTransform>();
            minusTextRect.anchorMin = Vector2.zero;
            minusTextRect.anchorMax = Vector2.one;
            minusTextRect.sizeDelta = Vector2.zero;
            TextMeshProUGUI minusText = minusTextObj.AddComponent<TextMeshProUGUI>();
            minusText.text = "-";
            minusText.fontSize = 20;
            minusText.alignment = TextAlignmentOptions.Center;
            minusText.color = Color.white;
            minusText.raycastTarget = false;

            // Quantity value
            GameObject valueObj = new GameObject("Value");
            valueObj.transform.SetParent(controlsRow.transform, false);
            RectTransform valueRect = valueObj.AddComponent<RectTransform>();
            valueRect.anchorMin = new Vector2(0.5f, 0.5f);
            valueRect.anchorMax = new Vector2(0.5f, 0.5f);
            valueRect.pivot = new Vector2(0.5f, 0.5f);
            valueRect.anchoredPosition = Vector2.zero;
            valueRect.sizeDelta = new Vector2(70, 35);
            quantityValue = valueObj.AddComponent<TextMeshProUGUI>();
            quantityValue.text = "1 / 1";
            quantityValue.fontSize = 16;
            quantityValue.alignment = TextAlignmentOptions.Center;
            quantityValue.color = Color.white;
            quantityValue.raycastTarget = false;

            // Plus button
            GameObject plusObj = new GameObject("PlusButton");
            plusObj.transform.SetParent(controlsRow.transform, false);
            RectTransform plusRect = plusObj.AddComponent<RectTransform>();
            plusRect.anchorMin = new Vector2(1, 0.5f);
            plusRect.anchorMax = new Vector2(1, 0.5f);
            plusRect.pivot = new Vector2(1, 0.5f);
            plusRect.anchoredPosition = new Vector2(0, 0);
            plusRect.sizeDelta = new Vector2(35, 35);
            Image plusBg = plusObj.AddComponent<Image>();
            plusBg.color = new Color(0.4f, 0.4f, 0.4f, 1f);
            quantityPlusButton = plusObj.AddComponent<Button>();
            quantityPlusButton.targetGraphic = plusBg;

            GameObject plusTextObj = new GameObject("Text");
            plusTextObj.transform.SetParent(plusObj.transform, false);
            RectTransform plusTextRect = plusTextObj.AddComponent<RectTransform>();
            plusTextRect.anchorMin = Vector2.zero;
            plusTextRect.anchorMax = Vector2.one;
            plusTextRect.sizeDelta = Vector2.zero;
            TextMeshProUGUI plusText = plusTextObj.AddComponent<TextMeshProUGUI>();
            plusText.text = "+";
            plusText.fontSize = 20;
            plusText.alignment = TextAlignmentOptions.Center;
            plusText.color = Color.white;
            plusText.raycastTarget = false;

            // Confirm button
            GameObject confirmObj = new GameObject("ConfirmButton");
            confirmObj.transform.SetParent(quantityPopup.transform, false);
            RectTransform confirmRect = confirmObj.AddComponent<RectTransform>();
            confirmRect.anchorMin = new Vector2(0, 0);
            confirmRect.anchorMax = new Vector2(0.5f, 0);
            confirmRect.pivot = new Vector2(0.5f, 0);
            confirmRect.anchoredPosition = new Vector2(0, 10);
            confirmRect.sizeDelta = new Vector2(-15, 30);
            Image confirmBg = confirmObj.AddComponent<Image>();
            confirmBg.color = new Color(0.2f, 0.5f, 0.3f, 1f);
            quantityConfirmButton = confirmObj.AddComponent<Button>();
            quantityConfirmButton.targetGraphic = confirmBg;

            GameObject confirmTextObj = new GameObject("Text");
            confirmTextObj.transform.SetParent(confirmObj.transform, false);
            RectTransform confirmTextRect = confirmTextObj.AddComponent<RectTransform>();
            confirmTextRect.anchorMin = Vector2.zero;
            confirmTextRect.anchorMax = Vector2.one;
            confirmTextRect.sizeDelta = Vector2.zero;
            TextMeshProUGUI confirmText = confirmTextObj.AddComponent<TextMeshProUGUI>();
            confirmText.text = "Confirm";
            confirmText.fontSize = 12;
            confirmText.alignment = TextAlignmentOptions.Center;
            confirmText.color = Color.white;
            confirmText.raycastTarget = false;

            // Cancel button
            GameObject cancelObj = new GameObject("CancelButton");
            cancelObj.transform.SetParent(quantityPopup.transform, false);
            RectTransform cancelRect = cancelObj.AddComponent<RectTransform>();
            cancelRect.anchorMin = new Vector2(0.5f, 0);
            cancelRect.anchorMax = new Vector2(1, 0);
            cancelRect.pivot = new Vector2(0.5f, 0);
            cancelRect.anchoredPosition = new Vector2(0, 10);
            cancelRect.sizeDelta = new Vector2(-15, 30);
            Image cancelBg = cancelObj.AddComponent<Image>();
            cancelBg.color = new Color(0.5f, 0.3f, 0.3f, 1f);
            quantityCancelButton = cancelObj.AddComponent<Button>();
            quantityCancelButton.targetGraphic = cancelBg;

            GameObject cancelTextObj = new GameObject("Text");
            cancelTextObj.transform.SetParent(cancelObj.transform, false);
            RectTransform cancelTextRect = cancelTextObj.AddComponent<RectTransform>();
            cancelTextRect.anchorMin = Vector2.zero;
            cancelTextRect.anchorMax = Vector2.one;
            cancelTextRect.sizeDelta = Vector2.zero;
            TextMeshProUGUI cancelText = cancelTextObj.AddComponent<TextMeshProUGUI>();
            cancelText.text = "Cancel";
            cancelText.fontSize = 12;
            cancelText.alignment = TextAlignmentOptions.Center;
            cancelText.color = Color.white;
            cancelText.raycastTarget = false;

            quantityPopup.SetActive(false);
        }

        private void CreateConfirmationPopup(Transform parent)
        {
            GameObject popupObj = new GameObject("ConfirmationPopup");
            popupObj.transform.SetParent(parent, false);
            RectTransform popupRect = popupObj.AddComponent<RectTransform>();
            popupRect.anchorMin = new Vector2(0.5f, 0.5f);
            popupRect.anchorMax = new Vector2(0.5f, 0.5f);
            popupRect.pivot = new Vector2(0.5f, 0.5f);
            popupRect.sizeDelta = new Vector2(250, 120);

            Image popupBg = popupObj.AddComponent<Image>();
            popupBg.color = new Color(0.15f, 0.15f, 0.15f, 0.98f);

            // Message text
            GameObject msgObj = new GameObject("MessageText");
            msgObj.transform.SetParent(popupObj.transform, false);
            RectTransform msgRect = msgObj.AddComponent<RectTransform>();
            msgRect.anchorMin = new Vector2(0, 0.5f);
            msgRect.anchorMax = new Vector2(1, 1);
            msgRect.offsetMin = new Vector2(15, 10);
            msgRect.offsetMax = new Vector2(-15, -10);
            TextMeshProUGUI msgText = msgObj.AddComponent<TextMeshProUGUI>();
            msgText.fontSize = 14;
            msgText.alignment = TextAlignmentOptions.Center;
            msgText.color = Color.white;
            msgText.text = "Destroy item?";
            msgText.raycastTarget = false;

            // Yes button
            GameObject yesObj = new GameObject("YesButton");
            yesObj.transform.SetParent(popupObj.transform, false);
            RectTransform yesRect = yesObj.AddComponent<RectTransform>();
            yesRect.anchorMin = new Vector2(0.25f, 0);
            yesRect.anchorMax = new Vector2(0.25f, 0);
            yesRect.pivot = new Vector2(0.5f, 0);
            yesRect.anchoredPosition = new Vector2(0, 15);
            yesRect.sizeDelta = new Vector2(80, 35);
            Image yesBg = yesObj.AddComponent<Image>();
            yesBg.color = new Color(0.2f, 0.5f, 0.2f, 1f);
            Button yesBtn = yesObj.AddComponent<Button>();
            yesBtn.targetGraphic = yesBg;

            GameObject yesTextObj = new GameObject("Text");
            yesTextObj.transform.SetParent(yesObj.transform, false);
            RectTransform yesTextRect = yesTextObj.AddComponent<RectTransform>();
            yesTextRect.anchorMin = Vector2.zero;
            yesTextRect.anchorMax = Vector2.one;
            yesTextRect.sizeDelta = Vector2.zero;
            TextMeshProUGUI yesText = yesTextObj.AddComponent<TextMeshProUGUI>();
            yesText.text = "Yes";
            yesText.fontSize = 14;
            yesText.alignment = TextAlignmentOptions.Center;
            yesText.color = Color.white;
            yesText.raycastTarget = false;

            // No button
            GameObject noObj = new GameObject("NoButton");
            noObj.transform.SetParent(popupObj.transform, false);
            RectTransform noRect = noObj.AddComponent<RectTransform>();
            noRect.anchorMin = new Vector2(0.75f, 0);
            noRect.anchorMax = new Vector2(0.75f, 0);
            noRect.pivot = new Vector2(0.5f, 0);
            noRect.anchoredPosition = new Vector2(0, 15);
            noRect.sizeDelta = new Vector2(80, 35);
            Image noBg = noObj.AddComponent<Image>();
            noBg.color = new Color(0.5f, 0.2f, 0.2f, 1f);
            Button noBtn = noObj.AddComponent<Button>();
            noBtn.targetGraphic = noBg;

            GameObject noTextObj = new GameObject("Text");
            noTextObj.transform.SetParent(noObj.transform, false);
            RectTransform noTextRect = noTextObj.AddComponent<RectTransform>();
            noTextRect.anchorMin = Vector2.zero;
            noTextRect.anchorMax = Vector2.one;
            noTextRect.sizeDelta = Vector2.zero;
            TextMeshProUGUI noText = noTextObj.AddComponent<TextMeshProUGUI>();
            noText.text = "No";
            noText.fontSize = 14;
            noText.alignment = TextAlignmentOptions.Center;
            noText.color = Color.white;
            noText.raycastTarget = false;

            // Get trash slot and wire up buttons
            InventoryTrashSlot trashSlot = parent.GetComponentInChildren<InventoryTrashSlot>();
            if (trashSlot != null)
            {
                trashSlot.SetupConfirmationPopup(popupObj, msgText, yesBtn, noBtn);
            }

            popupObj.SetActive(false);
        }

        private void CreateDragIcon(Transform canvasTransform)
        {
            GameObject dragObj = new GameObject("DragIcon");
            dragObj.transform.SetParent(canvasTransform, false);
            RectTransform dragRect = dragObj.AddComponent<RectTransform>();
            dragRect.sizeDelta = slotSize * 0.8f;
            dragRect.anchorMin = new Vector2(0, 1);
            dragRect.anchorMax = new Vector2(0, 1);
            dragRect.pivot = new Vector2(0.5f, 0.5f);

            Image dragIcon = dragObj.AddComponent<Image>();
            dragIcon.raycastTarget = false;

            // Count text
            GameObject countObj = new GameObject("CountText");
            countObj.transform.SetParent(dragObj.transform, false);
            RectTransform countRect = countObj.AddComponent<RectTransform>();
            countRect.anchorMin = new Vector2(1, 0);
            countRect.anchorMax = new Vector2(1, 0);
            countRect.pivot = new Vector2(1, 0);
            countRect.anchoredPosition = new Vector2(-2, 2);
            countRect.sizeDelta = new Vector2(30, 18);
            TextMeshProUGUI countText = countObj.AddComponent<TextMeshProUGUI>();
            countText.fontSize = 12;
            countText.alignment = TextAlignmentOptions.BottomRight;
            countText.color = Color.white;
            countText.raycastTarget = false;

            // Setup drag controller
            if (DragController == null)
            {
                DragController = gameObject.AddComponent<InventoryDragController>();
            }
            DragController.SetupDragIcon(dragObj, dragIcon, countText);

            dragObj.SetActive(false);
        }

        private void CreateBackgroundOverlay(Transform canvasTransform)
        {
            // Create a fullscreen semi-transparent overlay to dim the background
            backgroundOverlay = new GameObject("BackgroundOverlay");
            backgroundOverlay.transform.SetParent(canvasTransform, false);

            // Move the overlay to be a sibling of the inventory panel, behind it in render order
            // The panel will be created after this, so it will render on top

            RectTransform overlayRect = backgroundOverlay.AddComponent<RectTransform>();
            overlayRect.anchorMin = Vector2.zero;
            overlayRect.anchorMax = Vector2.one;
            overlayRect.offsetMin = Vector2.zero;
            overlayRect.offsetMax = Vector2.zero;

            Image overlayImage = backgroundOverlay.AddComponent<Image>();
            overlayImage.color = new Color(0f, 0f, 0f, 0.5f); // Semi-transparent black
            overlayImage.raycastTarget = true; // Block clicks on the game world

            // Add a button component so clicking the overlay closes the inventory
            Button overlayButton = backgroundOverlay.AddComponent<Button>();
            overlayButton.transition = Selectable.Transition.None;
            overlayButton.onClick.AddListener(CloseInventory);

            backgroundOverlay.SetActive(false);

            if (debugMode)
            {
                Debug.Log("[InventoryUIManager] Created background overlay");
            }
        }

        private void FindUIReferences()
        {
            if (inventoryPanel == null) return;

            slotContainer = inventoryPanel.transform.Find("SlotContainer");
            closeButton = inventoryPanel.transform.Find("Header/CloseButton")?.GetComponent<Button>();
            sortButton = inventoryPanel.transform.Find("Footer/SortButton")?.GetComponent<Button>();
            titleText = inventoryPanel.transform.Find("Header/TitleText")?.GetComponent<TextMeshProUGUI>();

            // Find background overlay (sibling of inventory panel)
            if (backgroundOverlay == null && inventoryPanel.transform.parent != null)
            {
                Transform overlay = inventoryPanel.transform.parent.Find("BackgroundOverlay");
                if (overlay != null)
                {
                    backgroundOverlay = overlay.gameObject;
                }
            }
        }

        #endregion

        /// <summary>
        /// Print implementation report to console.
        /// </summary>
        public void PrintImplementationReport()
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.AppendLine("=== INVENTORY UI IMPLEMENTATION REPORT ===");
            sb.AppendLine($"Slots Created: {slots.Count}");
            sb.AppendLine($"InventoryUIManager: {(Instance != null ? "OK" : "MISSING")}");
            sb.AppendLine($"InventoryDragController: {(DragController != null ? "OK" : "MISSING")}");
            sb.AppendLine($"InventoryTooltip: {(Tooltip != null ? "OK" : "MISSING")}");
            sb.AppendLine($"InventoryTrashSlot: {(TrashSlot != null ? "OK" : "MISSING")}");
            sb.AppendLine($"WorldDropManager: {(WorldDropManager.Instance != null ? "OK" : "MISSING")}");
            sb.AppendLine($"Inventory Panel Active: {IsOpen}");
            sb.AppendLine($"UI State - IsInventoryUIOpen: {UIState.IsInventoryUIOpen}");
            sb.AppendLine("==========================================");
            Debug.Log(sb.ToString());
        }
    }
}

using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using UnderTheFloor.Inventory;

namespace UnderTheFloor.InventoryUI
{
    /// <summary>
    /// UI component for a single inventory slot.
    /// SHORT CLICK (< 0.25s) = Select slot, show details panel
    /// LONG PRESS (>= 0.25s) = Begin drag operation
    /// </summary>
    public class InventorySlotUI : MonoBehaviour,
        IPointerDownHandler,
        IPointerUpHandler,
        IPointerClickHandler,
        IPointerEnterHandler,
        IPointerExitHandler,
        IDragHandler,
        IDropHandler
    {
        [Header("UI References")]
        [SerializeField] private Image itemIcon;
        [SerializeField] private TextMeshProUGUI stackCountText;
        [SerializeField] private Image backgroundImage;
        [SerializeField] private Image highlightImage;

        [Header("Colors")]
        [SerializeField] private Color normalColor = new Color(0.2f, 0.2f, 0.2f, 0.8f);
        [SerializeField] private Color hoverColor = new Color(0.3f, 0.3f, 0.3f, 0.9f);
        [SerializeField] private Color emptySlotColor = new Color(0.15f, 0.15f, 0.15f, 0.6f);
        [SerializeField] private Color selectedColor = new Color(0.3f, 0.5f, 0.7f, 0.9f);

        [Header("Input Settings")]
        [SerializeField] private float longPressThreshold = 0.25f;

        private int slotIndex;
        private InventoryUIManager manager;
        private ItemStack currentStack;
        private bool isHovered = false;
        private bool isSelected = false;

        // Long press / drag state
        private bool isPointerDown = false;
        private float pointerDownTime = 0f;
        private bool dragStarted = false;

        public int SlotIndex => slotIndex;
        public bool HasItem => !currentStack.IsEmpty;
        public ItemStack CurrentStack => currentStack;

        public void Initialize(int index, InventoryUIManager uiManager)
        {
            slotIndex = index;
            manager = uiManager;

            // Find references if not assigned
            if (itemIcon == null)
            {
                Transform iconTransform = transform.Find("ItemIcon");
                if (iconTransform != null)
                {
                    itemIcon = iconTransform.GetComponent<Image>();
                }
            }

            if (stackCountText == null)
            {
                Transform countTransform = transform.Find("CountText");
                if (countTransform != null)
                {
                    stackCountText = countTransform.GetComponent<TextMeshProUGUI>();
                }
            }

            if (backgroundImage == null)
            {
                backgroundImage = GetComponent<Image>();
            }

            // Create highlight if needed
            if (highlightImage == null)
            {
                CreateHighlight();
            }

            UpdateDisplay(ItemStack.Empty);
        }

        private void CreateHighlight()
        {
            GameObject highlightObj = new GameObject("Highlight");
            highlightObj.transform.SetParent(transform, false);
            highlightObj.transform.SetAsFirstSibling();

            RectTransform rect = highlightObj.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
            rect.offsetMin = new Vector2(-2, -2);
            rect.offsetMax = new Vector2(2, 2);

            highlightImage = highlightObj.AddComponent<Image>();
            highlightImage.color = new Color(1f, 1f, 1f, 0.3f);
            highlightImage.raycastTarget = false;
            highlightImage.enabled = false;
        }

        private void Update()
        {
            // Check for long press to start drag
            if (isPointerDown && !dragStarted && HasItem)
            {
                float holdTime = Time.unscaledTime - pointerDownTime;
                if (holdTime >= longPressThreshold)
                {
                    StartDragOperation();
                }
            }
        }

        public void UpdateDisplay(ItemStack stack)
        {
            currentStack = stack;

            if (stack.IsEmpty)
            {
                if (itemIcon != null)
                {
                    itemIcon.sprite = null;
                    itemIcon.enabled = false;
                }
                if (stackCountText != null)
                {
                    stackCountText.text = "";
                }
                if (backgroundImage != null)
                {
                    backgroundImage.color = GetBackgroundColor(false);
                }
            }
            else
            {
                if (itemIcon != null)
                {
                    itemIcon.sprite = stack.item.icon;
                    itemIcon.enabled = stack.item.icon != null;
                    itemIcon.color = Color.white;
                }
                if (stackCountText != null)
                {
                    stackCountText.text = stack.amount > 1 ? stack.amount.ToString() : "";
                }
                if (backgroundImage != null)
                {
                    backgroundImage.color = GetBackgroundColor(true);
                }
            }
        }

        private Color GetBackgroundColor(bool hasItem)
        {
            if (isSelected) return selectedColor;
            if (isHovered) return hoverColor;
            return hasItem ? normalColor : emptySlotColor;
        }

        public void SetSelected(bool selected)
        {
            isSelected = selected;

            if (backgroundImage != null)
            {
                backgroundImage.color = GetBackgroundColor(HasItem);
            }

            if (highlightImage != null)
            {
                highlightImage.enabled = selected;
                if (selected)
                {
                    highlightImage.color = new Color(0.5f, 0.7f, 1f, 0.5f);
                }
            }
        }

        #region Pointer Events - Timer-Based Input

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;

            isPointerDown = true;
            pointerDownTime = Time.unscaledTime;
            dragStarted = false;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;

            float holdTime = Time.unscaledTime - pointerDownTime;
            isPointerDown = false;

            // If we were dragging, end the drag
            if (dragStarted)
            {
                EndDragOperation(eventData);
                return;
            }

            // SHORT CLICK (< 0.25s) = Selection only
            if (holdTime < longPressThreshold)
            {
                HandleShortClick();
            }
            // Long press that didn't start a drag (empty slot or no item)
            // Just select it
            else if (!HasItem)
            {
                HandleShortClick();
            }
        }

        /// <summary>
        /// SHORT CLICK: Select slot and show details panel.
        /// Does NOT pick up item. Does NOT modify inventory.
        /// </summary>
        private void HandleShortClick()
        {
            if (manager == null) return;

            // Check if drag controller is holding something - if so, place it
            var dragController = manager.DragController;
            if (dragController != null && dragController.HasHeldStack)
            {
                PlaceHeldStack(dragController);
                return;
            }

            // Otherwise, just select this slot
            manager.SelectSlot(slotIndex);
            Debug.Log($"[InventorySlotUI] Selected slot {slotIndex}" + (HasItem ? $" ({currentStack.amount}x {currentStack.item.itemName})" : " (empty)"));
        }

        /// <summary>
        /// Place held stack into this slot (merge/swap/place).
        /// </summary>
        private void PlaceHeldStack(InventoryDragController dragController)
        {
            ItemStack heldStack = dragController.HeldStack;
            ItemStack existingStack = InventorySystem.Instance.GetStackAt(slotIndex);

            string operationType = existingStack.IsEmpty ? "place" :
                (existingStack.item == heldStack.item && heldStack.item.isStackable) ? "merge" : "swap";

            ItemStack returned = InventorySystem.Instance.PlaceStackAt(slotIndex, heldStack);

            if (returned.IsEmpty)
            {
                dragController.ClearHeldStack();
                Debug.Log($"[InventorySlotUI] {operationType}: {heldStack.amount}x {heldStack.item.itemName} into slot {slotIndex}");
            }
            else
            {
                dragController.SetHeldStack(returned, -1);
                Debug.Log($"[InventorySlotUI] {operationType} with overflow: now holding {returned.amount}x {returned.item.itemName}");
            }

            manager.RefreshSlot(slotIndex);
            manager.SelectSlot(slotIndex);
        }

        /// <summary>
        /// LONG PRESS: Start drag operation (item follows cursor).
        /// </summary>
        private void StartDragOperation()
        {
            if (!HasItem || manager == null || manager.DragController == null) return;

            dragStarted = true;

            // Pick up item for dragging
            ItemStack stack = InventorySystem.Instance.ClearSlot(slotIndex);
            if (!stack.IsEmpty)
            {
                manager.DragController.SetHeldStack(stack, slotIndex);
                manager.DragController.StartDrag();
                Debug.Log($"[InventorySlotUI] Long press - Started dragging {stack.amount}x {stack.item.itemName} from slot {slotIndex}");
            }

            manager.RefreshSlot(slotIndex);
        }

        /// <summary>
        /// End drag operation - drop on slot or world.
        /// </summary>
        private void EndDragOperation(PointerEventData eventData)
        {
            if (manager == null || manager.DragController == null) return;

            dragStarted = false;

            manager.DragController.EndDrag(eventData);
        }

        #endregion

        #region Hover Events

        public void OnPointerEnter(PointerEventData eventData)
        {
            isHovered = true;

            if (backgroundImage != null)
            {
                backgroundImage.color = GetBackgroundColor(HasItem);
            }

            if (highlightImage != null && !isSelected)
            {
                highlightImage.enabled = true;
                highlightImage.color = new Color(1f, 1f, 1f, 0.2f);
            }

            // Show tooltip
            if (HasItem && manager != null && manager.Tooltip != null)
            {
                manager.Tooltip.Show(currentStack.item, currentStack.amount);
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            isHovered = false;

            if (backgroundImage != null)
            {
                backgroundImage.color = GetBackgroundColor(HasItem);
            }

            if (highlightImage != null && !isSelected)
            {
                highlightImage.enabled = false;
            }

            // Hide tooltip
            if (manager != null && manager.Tooltip != null)
            {
                manager.Tooltip.Hide();
            }
        }

        #endregion

        #region Drag Events

        public void OnDrag(PointerEventData eventData)
        {
            // Drag visuals handled by InventoryDragController
        }

        public void OnDrop(PointerEventData eventData)
        {
            if (manager == null || manager.DragController == null) return;

            var dragController = manager.DragController;
            if (!dragController.HasHeldStack) return;

            PlaceHeldStack(dragController);
        }

        #endregion

        #region Right Click - Split Stack

        public void OnPointerClick(PointerEventData eventData)
        {
            // Only handle right click for stack splitting
            if (eventData.button != PointerEventData.InputButton.Right) return;

            HandleRightClick();
        }

        private void HandleRightClick()
        {
            if (manager == null || manager.DragController == null) return;

            var dragController = manager.DragController;

            // If holding something and slot is empty or same item - place one
            if (dragController.HasHeldStack)
            {
                ItemStack heldStack = dragController.HeldStack;
                ItemStack existing = InventorySystem.Instance.GetStackAt(slotIndex);

                if (existing.IsEmpty || (existing.item == heldStack.item && heldStack.item.isStackable))
                {
                    // Place one item
                    ItemStack oneItem = new ItemStack(heldStack.item, 1);
                    ItemStack returned = InventorySystem.Instance.PlaceStackAt(slotIndex, oneItem);

                    if (returned.IsEmpty)
                    {
                        if (heldStack.amount > 1)
                        {
                            dragController.SetHeldStack(new ItemStack(heldStack.item, heldStack.amount - 1), dragController.SourceSlotIndex);
                        }
                        else
                        {
                            dragController.ClearHeldStack();
                        }
                        Debug.Log($"[InventorySlotUI] Right-click placed 1x {heldStack.item.itemName} at slot {slotIndex}");
                    }
                }
            }
            // If not holding anything and slot has stackable item > 1 - split
            else if (HasItem && currentStack.amount > 1)
            {
                int halfAmount = Mathf.CeilToInt(currentStack.amount / 2f);

                if (InventorySystem.Instance.TrySplitStack(slotIndex, halfAmount, out ItemStack splitStack))
                {
                    dragController.SetHeldStack(splitStack, slotIndex);
                    dragController.StartDrag();
                    Debug.Log($"[InventorySlotUI] Right-click split: took {splitStack.amount}, left {InventorySystem.Instance.GetStackAt(slotIndex).amount}");
                }
            }

            manager.RefreshSlot(slotIndex);
        }

        #endregion
    }
}

using UnityEngine;

namespace UnderTheFloor.UI
{
    /// <summary>
    /// Central UI state manager to track when UIs are open.
    /// Used by gameplay systems (DiggingSystem, InteractionSystem) to block input.
    /// </summary>
    public static class UIState
    {
        private static bool _isMachineUIOpen = false;
        private static bool _isInventoryUIOpen = false;
        private static bool _isPauseMenuOpen = false;

        /// <summary>
        /// True when any machine UI (Workbench, Refinery, UpgradeStation) is open.
        /// </summary>
        public static bool IsMachineUIOpen
        {
            get => _isMachineUIOpen;
            set
            {
                if (_isMachineUIOpen != value)
                {
                    _isMachineUIOpen = value;
                    Debug.Log($"[UIState] Machine UI {(value ? "OPENED" : "CLOSED")}");
                    UpdateCursorState();
                }
            }
        }

        /// <summary>
        /// True when the inventory UI is open.
        /// </summary>
        public static bool IsInventoryUIOpen
        {
            get => _isInventoryUIOpen;
            set
            {
                if (_isInventoryUIOpen != value)
                {
                    _isInventoryUIOpen = value;
                    Debug.Log($"[UIState] Inventory UI {(value ? "OPENED" : "CLOSED")}");
                    UpdateCursorState();
                }
            }
        }

        /// <summary>
        /// True when the pause menu is open.
        /// </summary>
        public static bool IsPauseMenuOpen
        {
            get => _isPauseMenuOpen;
            set
            {
                if (_isPauseMenuOpen != value)
                {
                    _isPauseMenuOpen = value;
                    Debug.Log($"[UIState] Pause Menu {(value ? "OPENED" : "CLOSED")}");
                    UpdateCursorState();
                }
            }
        }

        /// <summary>
        /// True if any UI that blocks gameplay is open.
        /// </summary>
        public static bool IsAnyUIOpen => _isMachineUIOpen || _isInventoryUIOpen || _isPauseMenuOpen;

        /// <summary>
        /// Helper method to check if gameplay input should be blocked.
        /// </summary>
        public static bool ShouldBlockGameplayInput()
        {
            return IsAnyUIOpen;
        }

        /// <summary>
        /// Update cursor visibility and lock state based on current UI state.
        /// </summary>
        private static void UpdateCursorState()
        {
            if (IsAnyUIOpen)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }
    }
}

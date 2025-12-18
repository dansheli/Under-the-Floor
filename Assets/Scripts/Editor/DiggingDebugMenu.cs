using UnityEngine;
using UnityEditor;
using UnderTheFloor.DiggingV2;

namespace UnderTheFloor.Editor
{
    /// <summary>
    /// Editor menu for spawning DiggingDebugPanel into the scene.
    /// </summary>
    public static class DiggingDebugMenu
    {
        [MenuItem("Tools/Under The Floor/Digging/Spawn Debug Panel")]
        public static void SpawnDebugPanel()
        {
            // Check if one already exists
            DiggingDebugPanel existing = Object.FindObjectOfType<DiggingDebugPanel>();
            if (existing != null)
            {
                Selection.activeGameObject = existing.gameObject;
                EditorGUIUtility.PingObject(existing);
                Debug.Log("[DiggingDebugMenu] DiggingDebugPanel already exists in scene.");
                return;
            }

            // Create new debug panel object
            GameObject debugObj = new GameObject("DiggingDebugPanel");
            DiggingDebugPanel panel = debugObj.AddComponent<DiggingDebugPanel>();

            // Try to auto-link references
            DiggingSystemV2 diggingSystem = Object.FindObjectOfType<DiggingSystemV2>();
            ToolDigProfileLink toolLink = Object.FindObjectOfType<ToolDigProfileLink>();

            // Set via serialized fields using SerializedObject
            SerializedObject serializedPanel = new SerializedObject(panel);

            if (diggingSystem != null)
            {
                serializedPanel.FindProperty("diggingSystem").objectReferenceValue = diggingSystem;
            }

            if (toolLink != null)
            {
                serializedPanel.FindProperty("toolProfileLink").objectReferenceValue = toolLink;
            }

            serializedPanel.ApplyModifiedProperties();

            // Select the new object
            Selection.activeGameObject = debugObj;
            Undo.RegisterCreatedObjectUndo(debugObj, "Create Digging Debug Panel");

            Debug.Log("[DiggingDebugMenu] Created DiggingDebugPanel. Press F3 in Play Mode to toggle.");

            if (diggingSystem == null)
            {
                Debug.LogWarning("[DiggingDebugMenu] DiggingSystemV2 not found - will auto-find at runtime.");
            }
        }

        [MenuItem("Tools/Under The Floor/Digging/Toggle Debug Panel (Play Mode)")]
        public static void ToggleDebugPanel()
        {
            if (!Application.isPlaying)
            {
                EditorUtility.DisplayDialog(
                    "Not in Play Mode",
                    "This command only works in Play Mode.\n\n" +
                    "Use 'Spawn Debug Panel' to add the panel to the scene first,\n" +
                    "then press F3 during gameplay to toggle it.",
                    "OK"
                );
                return;
            }

            DiggingDebugPanel panel = Object.FindObjectOfType<DiggingDebugPanel>();
            if (panel == null)
            {
                Debug.LogWarning("[DiggingDebugMenu] No DiggingDebugPanel found. Spawn one first.");
                return;
            }

            // Toggle the panel
            if (panel.enableDebugPanel)
            {
                // Find and toggle the panel root
                Transform panelRoot = panel.transform.Find("DiggingDebugCanvas/DebugPanel");
                if (panelRoot != null)
                {
                    panelRoot.gameObject.SetActive(!panelRoot.gameObject.activeSelf);
                }
            }
        }

        [MenuItem("Tools/Under The Floor/Digging/Remove Debug Panel")]
        public static void RemoveDebugPanel()
        {
            DiggingDebugPanel existing = Object.FindObjectOfType<DiggingDebugPanel>();
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing.gameObject);
                Debug.Log("[DiggingDebugMenu] DiggingDebugPanel removed from scene.");
            }
            else
            {
                Debug.Log("[DiggingDebugMenu] No DiggingDebugPanel found in scene.");
            }
        }
    }
}

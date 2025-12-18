using UnityEngine;
using System.IO;

namespace UnderTheFloor.DiggingV2
{
    /// <summary>
    /// Handles saving and loading of underground terrain data.
    /// </summary>
    public static class DiggingSaveManager
    {
        private static UndergroundTerrainSaveData currentSaveData;

        /// <summary>
        /// Get or set the current save data in memory.
        /// </summary>
        public static UndergroundTerrainSaveData CurrentSave
        {
            get => currentSaveData;
            set => currentSaveData = value;
        }

        /// <summary>
        /// Default save file name.
        /// </summary>
        public const string DefaultFileName = "underground_terrain.json";

        /// <summary>
        /// Get the default save path.
        /// </summary>
        public static string GetDefaultSavePath()
        {
            return Path.Combine(Application.persistentDataPath, DefaultFileName);
        }

        /// <summary>
        /// Capture current terrain state into CurrentSave.
        /// </summary>
        public static bool CaptureCurrentTerrain()
        {
            if (UndergroundTerrainManager.Instance == null)
            {
                Debug.LogError("[DiggingSaveManager] No terrain manager instance found!");
                return false;
            }

            currentSaveData = UndergroundTerrainManager.Instance.CaptureSaveData();
            Debug.Log("[DiggingSaveManager] Captured current terrain state");
            return currentSaveData != null;
        }

        /// <summary>
        /// Apply CurrentSave to the terrain.
        /// </summary>
        public static bool ApplyToTerrain()
        {
            if (currentSaveData == null)
            {
                Debug.LogError("[DiggingSaveManager] No save data to apply!");
                return false;
            }

            if (UndergroundTerrainManager.Instance == null)
            {
                Debug.LogError("[DiggingSaveManager] No terrain manager instance found!");
                return false;
            }

            UndergroundTerrainManager.Instance.ApplySaveData(currentSaveData);
            Debug.Log("[DiggingSaveManager] Applied save data to terrain");
            return true;
        }

        /// <summary>
        /// Save terrain data to a JSON file.
        /// </summary>
        public static bool SaveToJsonFile(string path = null)
        {
            if (string.IsNullOrEmpty(path))
                path = GetDefaultSavePath();

            // Capture current state if not already captured
            if (currentSaveData == null)
            {
                if (!CaptureCurrentTerrain())
                    return false;
            }

            try
            {
                // Convert to JSON
                string json = JsonUtility.ToJson(currentSaveData, true);

                // Ensure directory exists
                string directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                // Write file
                File.WriteAllText(path, json);

                Debug.Log($"[DiggingSaveManager] Saved terrain to: {path}");
                Debug.Log($"  File size: {new FileInfo(path).Length / 1024f:F1} KB");

                return true;
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[DiggingSaveManager] Failed to save: {e.Message}");
                return false;
            }
        }

        /// <summary>
        /// Load terrain data from a JSON file.
        /// </summary>
        public static bool LoadFromJsonFile(string path = null)
        {
            if (string.IsNullOrEmpty(path))
                path = GetDefaultSavePath();

            if (!File.Exists(path))
            {
                Debug.LogWarning($"[DiggingSaveManager] Save file not found: {path}");
                return false;
            }

            try
            {
                // Read file
                string json = File.ReadAllText(path);

                // Parse JSON
                currentSaveData = JsonUtility.FromJson<UndergroundTerrainSaveData>(json);

                if (currentSaveData == null || !currentSaveData.IsValid())
                {
                    Debug.LogError("[DiggingSaveManager] Loaded data is invalid!");
                    currentSaveData = null;
                    return false;
                }

                Debug.Log($"[DiggingSaveManager] Loaded terrain from: {path}");
                Debug.Log($"  Grid: {currentSaveData.sizeX}x{currentSaveData.sizeY}x{currentSaveData.sizeZ}");
                Debug.Log($"  Saved at: {currentSaveData.savedAt}");

                return true;
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[DiggingSaveManager] Failed to load: {e.Message}");
                return false;
            }
        }

        /// <summary>
        /// Check if a save file exists.
        /// </summary>
        public static bool SaveFileExists(string path = null)
        {
            if (string.IsNullOrEmpty(path))
                path = GetDefaultSavePath();

            return File.Exists(path);
        }

        /// <summary>
        /// Delete the save file.
        /// </summary>
        public static bool DeleteSaveFile(string path = null)
        {
            if (string.IsNullOrEmpty(path))
                path = GetDefaultSavePath();

            if (File.Exists(path))
            {
                try
                {
                    File.Delete(path);
                    Debug.Log($"[DiggingSaveManager] Deleted save file: {path}");
                    return true;
                }
                catch (System.Exception e)
                {
                    Debug.LogError($"[DiggingSaveManager] Failed to delete: {e.Message}");
                    return false;
                }
            }

            return false;
        }

        /// <summary>
        /// Clear the current in-memory save data.
        /// </summary>
        public static void ClearCurrentSave()
        {
            currentSaveData = null;
            Debug.Log("[DiggingSaveManager] Cleared current save data");
        }

        // TODO: Integration points for global save system
        // These methods should be called from GameManager.SaveGame() and GameManager.LoadGame()

        /// <summary>
        /// Integration point: Call this from your main save system.
        /// </summary>
        public static void OnGameSave()
        {
            CaptureCurrentTerrain();
            SaveToJsonFile();
        }

        /// <summary>
        /// Integration point: Call this from your main load system.
        /// </summary>
        public static void OnGameLoad()
        {
            if (LoadFromJsonFile())
            {
                ApplyToTerrain();
            }
        }
    }

    #if UNITY_EDITOR
    /// <summary>
    /// Editor utilities for save/load testing.
    /// </summary>
    public static class DiggingSaveManagerEditor
    {
        [UnityEditor.MenuItem("Tools/DiggingV2/Save Terrain Now")]
        public static void SaveTerrainNow()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[DiggingSaveManager] Must be in play mode to save terrain!");
                return;
            }

            DiggingSaveManager.OnGameSave();
        }

        [UnityEditor.MenuItem("Tools/DiggingV2/Load Terrain Now")]
        public static void LoadTerrainNow()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[DiggingSaveManager] Must be in play mode to load terrain!");
                return;
            }

            DiggingSaveManager.OnGameLoad();
        }

        [UnityEditor.MenuItem("Tools/DiggingV2/Delete Save File")]
        public static void DeleteSaveFile()
        {
            DiggingSaveManager.DeleteSaveFile();
        }

        [UnityEditor.MenuItem("Tools/DiggingV2/Open Save Folder")]
        public static void OpenSaveFolder()
        {
            string path = Application.persistentDataPath;
            Debug.Log($"[DiggingSaveManager] Save folder: {path}");

            #if UNITY_EDITOR_WIN
            System.Diagnostics.Process.Start("explorer.exe", path.Replace("/", "\\"));
            #elif UNITY_EDITOR_OSX
            System.Diagnostics.Process.Start("open", path);
            #endif
        }
    }
    #endif
}

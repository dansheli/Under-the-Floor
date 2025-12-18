using UnityEngine;

namespace UnderTheFloor.DebugTools
{
    /// <summary>
    /// Automatically spawns the PlayerUpgradeDebugHUD at game start.
    /// Uses RuntimeInitializeOnLoadMethod to ensure it runs without any scene setup.
    /// </summary>
    public static class DebugHUDSpawner
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void SpawnDebugHUD()
        {
            // Don't spawn if already exists
            if (PlayerUpgradeDebugHUD.Instance != null)
            {
                Debug.Log("[DebugHUDSpawner] Debug HUD already exists, skipping spawn.");
                return;
            }

            // Create the debug HUD GameObject
            GameObject hudObject = new GameObject("PlayerUpgradeDebugHUD");
            hudObject.AddComponent<PlayerUpgradeDebugHUD>();

            Debug.Log("[DebugHUDSpawner] Debug HUD spawned automatically!");
        }
    }
}

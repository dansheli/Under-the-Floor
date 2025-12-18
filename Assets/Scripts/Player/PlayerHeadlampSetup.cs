using UnityEngine;

namespace UnderTheFloor.Player
{
    /// <summary>
    /// Ensures the player has a PlayerHeadlamp component.
    /// Attach this to a scene object (like GameManager) or it will auto-run.
    /// </summary>
    public class PlayerHeadlampSetup : MonoBehaviour
    {
        [Header("Settings")]
        [SerializeField] private bool autoSetup = true;
        [SerializeField] private float setupDelay = 0.2f;

        private static bool hasSetup = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            hasSetup = false;
        }

        private void Start()
        {
            if (autoSetup && !hasSetup)
            {
                Invoke(nameof(SetupPlayerHeadlamp), setupDelay);
            }
        }

        /// <summary>
        /// Ensures the player has a PlayerHeadlamp component.
        /// </summary>
        [ContextMenu("Setup Player Headlamp")]
        public void SetupPlayerHeadlamp()
        {
            if (hasSetup) return;

            // Find the player
            var player = FirstPersonController.Instance;
            if (player == null)
            {
                player = FindObjectOfType<FirstPersonController>();
            }

            if (player == null)
            {
                Debug.LogWarning("[PlayerHeadlampSetup] Player not found, cannot setup headlamp.");
                return;
            }

            // Check if PlayerHeadlamp already exists
            var existingHeadlamp = player.GetComponent<PlayerHeadlamp>();
            if (existingHeadlamp != null)
            {
                Debug.Log("[PlayerHeadlampSetup] PlayerHeadlamp already exists on player.");
                hasSetup = true;
                return;
            }

            // Add PlayerHeadlamp component
            var headlamp = player.gameObject.AddComponent<PlayerHeadlamp>();
            hasSetup = true;

            Debug.Log($"[PlayerHeadlampSetup] Added PlayerHeadlamp to player: {player.name}");
        }

        /// <summary>
        /// Static bootstrap to ensure headlamp is set up when scene loads.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            // Check if Basement scene or player exists
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player == null)
            {
                var fpc = FindObjectOfType<FirstPersonController>();
                if (fpc != null) player = fpc.gameObject;
            }

            if (player == null)
            {
                // No player in this scene
                return;
            }

            // Check if PlayerHeadlamp already exists
            if (player.GetComponent<PlayerHeadlamp>() != null)
            {
                hasSetup = true;
                return;
            }

            // Add PlayerHeadlamp
            player.AddComponent<PlayerHeadlamp>();
            hasSetup = true;

            Debug.Log($"[PlayerHeadlampSetup] AutoBootstrap: Added PlayerHeadlamp to {player.name}");
        }
    }
}

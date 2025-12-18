using UnityEngine;
using UnderTheFloor.Crafting;

namespace UnderTheFloor.World
{
    /// <summary>
    /// Manages spawning dropped items in the world.
    /// </summary>
    public class WorldDropManager : MonoBehaviour
    {
        [Header("Settings")]
        [SerializeField] private float dropDistance = 2f;
        [SerializeField] private float dropHeight = 1.5f;
        [SerializeField] private float dropForce = 3f;
        [SerializeField] private float upwardForce = 2f;

        [Header("Prefab")]
        [SerializeField] private GameObject worldItemPrefab;

        [Header("Debug")]
        [SerializeField] private bool debugMode = true;

        public static WorldDropManager Instance { get; private set; }

        private Transform playerTransform;
        private Camera playerCamera;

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
            // Find player
            FindPlayer();

            // Create default prefab if not assigned
            if (worldItemPrefab == null)
            {
                CreateDefaultPrefab();
            }
        }

        private void FindPlayer()
        {
            // Try to find player by tag
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                playerTransform = player.transform;
            }

            // Find main camera
            playerCamera = Camera.main;
        }

        private void CreateDefaultPrefab()
        {
            // Create a simple world item prefab
            worldItemPrefab = new GameObject("WorldItemPrefab");

            // Add mesh
            GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visual.transform.SetParent(worldItemPrefab.transform);
            visual.transform.localScale = new Vector3(0.3f, 0.3f, 0.3f);
            visual.transform.localPosition = Vector3.zero;

            // Remove the default collider from visual
            var visualCollider = visual.GetComponent<Collider>();
            if (visualCollider != null)
            {
                Destroy(visualCollider);
            }

            // Setup rigidbody
            Rigidbody rb = worldItemPrefab.AddComponent<Rigidbody>();
            rb.mass = 0.5f;
            rb.drag = 1f;
            rb.angularDrag = 0.5f;

            // Add collider
            SphereCollider collider = worldItemPrefab.AddComponent<SphereCollider>();
            collider.radius = 0.25f;

            // Add WorldItem component
            WorldItem worldItem = worldItemPrefab.AddComponent<WorldItem>();

            // Set the mesh renderer reference
            var meshRenderer = visual.GetComponent<MeshRenderer>();
            // Use reflection or serialized object to set private field
            // For now, the WorldItem will find it

            // Deactivate the prefab
            worldItemPrefab.SetActive(false);

            if (debugMode)
            {
                Debug.Log("[WorldDropManager] Created default WorldItem prefab");
            }
        }

        /// <summary>
        /// Drop an item into the world in front of the player.
        /// </summary>
        public void DropItem(ItemSO item, int amount)
        {
            if (item == null || amount <= 0)
            {
                Debug.LogWarning("[WorldDropManager] Cannot drop null or zero-amount item");
                return;
            }

            if (worldItemPrefab == null)
            {
                CreateDefaultPrefab();
            }

            // Make sure we have player reference
            if (playerTransform == null || playerCamera == null)
            {
                FindPlayer();
            }

            // Calculate drop position
            Vector3 dropPosition = CalculateDropPosition();

            // Spawn world item
            GameObject droppedObj = Instantiate(worldItemPrefab, dropPosition, Quaternion.identity);
            droppedObj.SetActive(true);
            droppedObj.name = $"DroppedItem_{item.itemName}";

            // Initialize the world item
            WorldItem worldItem = droppedObj.GetComponent<WorldItem>();
            if (worldItem != null)
            {
                worldItem.Initialize(item, amount);
            }

            // Apply force to throw it forward
            Rigidbody rb = droppedObj.GetComponent<Rigidbody>();
            if (rb != null)
            {
                Vector3 throwDirection = GetThrowDirection();
                rb.AddForce(throwDirection * dropForce + Vector3.up * upwardForce, ForceMode.Impulse);

                // Add some random rotation
                rb.AddTorque(Random.insideUnitSphere * 2f, ForceMode.Impulse);
            }

            if (debugMode)
            {
                Debug.Log($"[WorldDropManager] Dropped {amount}x {item.itemName} at {dropPosition}");
            }
        }

        private Vector3 CalculateDropPosition()
        {
            Vector3 dropPos;

            if (playerCamera != null)
            {
                // Drop in front of camera
                dropPos = playerCamera.transform.position + playerCamera.transform.forward * dropDistance;
            }
            else if (playerTransform != null)
            {
                // Drop in front of player
                dropPos = playerTransform.position + playerTransform.forward * dropDistance + Vector3.up * dropHeight;
            }
            else
            {
                // Fallback - drop at origin with some height
                dropPos = Vector3.up * 2f;
            }

            return dropPos;
        }

        private Vector3 GetThrowDirection()
        {
            if (playerCamera != null)
            {
                return playerCamera.transform.forward;
            }
            else if (playerTransform != null)
            {
                return playerTransform.forward;
            }
            return Vector3.forward;
        }

        /// <summary>
        /// Spawn a world item at a specific position.
        /// </summary>
        public void SpawnItemAt(ItemSO item, int amount, Vector3 position)
        {
            if (item == null || amount <= 0) return;

            if (worldItemPrefab == null)
            {
                CreateDefaultPrefab();
            }

            GameObject droppedObj = Instantiate(worldItemPrefab, position, Quaternion.identity);
            droppedObj.SetActive(true);

            WorldItem worldItem = droppedObj.GetComponent<WorldItem>();
            if (worldItem != null)
            {
                worldItem.Initialize(item, amount);
            }

            if (debugMode)
            {
                Debug.Log($"[WorldDropManager] Spawned {amount}x {item.itemName} at {position}");
            }
        }
    }
}

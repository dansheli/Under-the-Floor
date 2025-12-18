using UnityEngine;
using UnderTheFloor.Crafting;
using UnderTheFloor.Inventory;
using UnderTheFloor.Interaction;

namespace UnderTheFloor.World
{
    /// <summary>
    /// A world object representing a dropped item that can be picked up by the player.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    [RequireComponent(typeof(Rigidbody))]
    public class WorldItem : MonoBehaviour, IInteractable
    {
        [Header("Item Data")]
        [SerializeField] private ItemSO item;
        [SerializeField] private int amount = 1;

        [Header("Visuals")]
        [SerializeField] private MeshRenderer meshRenderer;
        [SerializeField] private float bobSpeed = 2f;
        [SerializeField] private float bobHeight = 0.1f;
        [SerializeField] private float rotateSpeed = 30f;
        [SerializeField] private bool enableBobbing = true;
        [SerializeField] private bool enableRotation = true;

        [Header("Pickup Settings")]
        [SerializeField] private bool pickupOnTouch = false;
        [SerializeField] private float pickupCooldown = 0.5f;

        private Vector3 startPosition;
        private float spawnTime;
        private bool canPickup = false;
        private Rigidbody rb;

        public ItemSO Item => item;
        public int Amount => amount;

        // IInteractable implementation
        public bool CanInteract => canPickup && item != null;

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
        }

        private void Start()
        {
            startPosition = transform.position;
            spawnTime = Time.time;

            // Setup rigidbody
            if (rb != null)
            {
                rb.useGravity = true;
                rb.isKinematic = false;
                rb.drag = 1f;
            }

            // Setup collider
            var collider = GetComponent<Collider>();
            if (collider != null && pickupOnTouch)
            {
                collider.isTrigger = true;
            }

            // Apply pickup cooldown
            Invoke(nameof(EnablePickup), pickupCooldown);

            // Setup visuals based on item
            SetupVisuals();
        }

        private void Update()
        {
            if (!enableBobbing && !enableRotation) return;

            // Only bob and rotate after landing
            if (rb != null && rb.velocity.magnitude < 0.1f)
            {
                // Bobbing
                if (enableBobbing)
                {
                    float bob = Mathf.Sin((Time.time - spawnTime) * bobSpeed) * bobHeight;
                    transform.position = new Vector3(
                        transform.position.x,
                        startPosition.y + bob,
                        transform.position.z
                    );
                }

                // Rotation
                if (enableRotation)
                {
                    transform.Rotate(Vector3.up, rotateSpeed * Time.deltaTime);
                }
            }
            else if (rb != null)
            {
                // Update start position while falling
                startPosition = transform.position;
            }
        }

        private void EnablePickup()
        {
            canPickup = true;
        }

        public void Initialize(ItemSO itemData, int itemAmount)
        {
            item = itemData;
            amount = itemAmount;
            SetupVisuals();

            Debug.Log($"[WorldItem] Initialized: {amount}x {item.itemName}");
        }

        private void SetupVisuals()
        {
            if (item == null) return;

            // Try to find mesh renderer if not assigned
            if (meshRenderer == null)
            {
                meshRenderer = GetComponentInChildren<MeshRenderer>();
            }

            // Try to use item's world prefab
            if (item.worldPrefab != null)
            {
                // Could instantiate the world prefab as a child
                // For now, just use the existing mesh
            }

            // Set material color based on item category
            if (meshRenderer != null)
            {
                Color itemColor = GetCategoryColor(item.category);
                meshRenderer.material.color = itemColor;
            }

            // Set name
            gameObject.name = $"WorldItem_{item.itemName}_{amount}";
        }

        private Color GetCategoryColor(ItemCategory category)
        {
            switch (category)
            {
                case ItemCategory.Tool:
                    return new Color(0.4f, 0.7f, 1f); // Blue
                case ItemCategory.Material:
                    return new Color(0.8f, 0.6f, 0.4f); // Brown
                case ItemCategory.Consumable:
                    return new Color(0.4f, 1f, 0.4f); // Green
                case ItemCategory.Equipment:
                    return new Color(1f, 0.8f, 0.4f); // Orange
                default:
                    return new Color(0.7f, 0.7f, 0.7f); // Gray
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!pickupOnTouch || !canPickup) return;

            // Check if player
            if (other.CompareTag("Player"))
            {
                TryPickup();
            }
        }

        public void TryPickup()
        {
            if (!canPickup || item == null) return;

            // Try to add to inventory
            if (InventorySystem.Instance != null)
            {
                if (InventorySystem.Instance.TryAddItemToGrid(item, amount))
                {
                    Debug.Log($"[WorldItem] Picked up {amount}x {item.itemName}");

                    // Play pickup sound if available
                    // AudioManager.Instance?.PlaySFX("ItemPickup");

                    // Destroy this world item
                    Destroy(gameObject);
                }
                else
                {
                    Debug.Log($"[WorldItem] Inventory full, cannot pick up {item.itemName}");
                    GameEvents.OnInventoryFull?.Invoke();
                }
            }
        }

        #region IInteractable Implementation

        public string GetInteractionText()
        {
            if (item == null) return "Pick up";
            return $"Pick up {item.itemName}" + (amount > 1 ? $" x{amount}" : "");
        }

        public void Interact(GameObject interactor)
        {
            TryPickup();
        }

        public void OnHoverEnter()
        {
            // Could add highlight effect
        }

        public void OnHoverExit()
        {
            // Remove highlight effect
        }

        #endregion
    }
}

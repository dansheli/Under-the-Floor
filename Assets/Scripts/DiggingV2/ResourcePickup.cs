using UnityEngine;
using System.Collections.Generic;

namespace UnderTheFloor.DiggingV2
{
    /// <summary>
    /// Component attached to world resource drops that allows the player to pick them up.
    /// When the player interacts (presses E while looking at it), the resource is added to inventory.
    /// Supports merging with nearby pickups of the same type via ResourcePickupMerger.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class ResourcePickup : MonoBehaviour
    {
        // ===== STATIC REGISTRY FOR MERGING =====
        /// <summary>
        /// All active ResourcePickup instances in the scene.
        /// Used by ResourcePickupMerger to find and merge nearby pickups.
        /// </summary>
        public static readonly List<ResourcePickup> ActivePickups = new List<ResourcePickup>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ActivePickups.Clear();
        }

        [Header("Resource Data")]
        [Tooltip("The type of underground resource this pickup represents.")]
        public UndergroundResourceType resourceType;

        [Tooltip("The amount of resource to award when picked up.")]
        public int amount = 1;

        [Header("Behavior")]
        [Tooltip("Destroy the pickup object after successful pickup.")]
        public bool destroyOnPickup = true;

        [Tooltip("Play a sound effect on pickup (if AudioSource exists).")]
        public bool playPickupSound = true;

        [Header("Visual Feedback")]
        [Tooltip("Optional highlight effect when player is looking at this pickup.")]
        public bool enableHighlight = true;

        [Tooltip("Highlight color multiplier when player is looking at this pickup.")]
        public Color highlightColor = new Color(1.2f, 1.2f, 1.2f, 1f);

        [Header("Optional References")]
        [Tooltip("Optional AudioSource for pickup sound.")]
        public AudioSource audioSource;

        [Tooltip("Optional AudioClip to play on pickup.")]
        public AudioClip pickupClip;

        // Runtime state
        private MeshRenderer _renderer;
        private Color _originalColor;
        private bool _isHighlighted;
        private bool _hasBeenPickedUp;

        /// <summary>
        /// Initialize this pickup with resource data.
        /// Called by DigWorldDropSpawner after spawning.
        /// </summary>
        public void Initialize(UndergroundResourceType type, int resourceAmount)
        {
            resourceType = type;
            amount = resourceAmount;
        }

        private void Awake()
        {
            _renderer = GetComponentInChildren<MeshRenderer>();
            if (_renderer != null && _renderer.material != null)
            {
                _originalColor = _renderer.material.color;
            }

            // Ensure we have a collider for raycasting
            var collider = GetComponent<Collider>();
            if (collider == null)
            {
                // Add a sphere collider as fallback
                var sphereCol = gameObject.AddComponent<SphereCollider>();
                sphereCol.radius = 0.5f;
            }

            // Set layer to something raycastable (default or a custom Pickup layer)
            // Layer 0 is Default, which should be raycastable
            if (gameObject.layer == 0)
            {
                // Optionally set to a specific layer for pickups
                // gameObject.layer = LayerMask.NameToLayer("Pickup");
            }
        }

        private void OnEnable()
        {
            // Register with static list for merging system
            if (!ActivePickups.Contains(this))
            {
                ActivePickups.Add(this);
            }
        }

        private void OnDisable()
        {
            // Unregister from static list
            ActivePickups.Remove(this);
        }

        /// <summary>
        /// Add extra amount to this pickup (used by ResourcePickupMerger when merging stacks).
        /// </summary>
        public void AddAmount(int extra)
        {
            amount += extra;
            if (amount < 0) amount = 0;
        }

        /// <summary>
        /// Attempt to pick up this resource.
        /// Returns true if pickup was successful, false if inventory was full.
        /// </summary>
        public bool TryPickup()
        {
            if (_hasBeenPickedUp)
                return false;

            var bridge = DigInventoryBridge.Instance;
            if (bridge == null)
            {
                Debug.LogWarning($"[ResourcePickup] Cannot pick up {resourceType} - DigInventoryBridge.Instance is null!");
                return false;
            }

            bool success = bridge.AwardResource(resourceType, amount);

            if (success)
            {
                _hasBeenPickedUp = true;

                // Play pickup sound
                if (playPickupSound && pickupClip != null)
                {
                    if (audioSource != null)
                    {
                        audioSource.PlayOneShot(pickupClip);
                    }
                    else
                    {
                        AudioSource.PlayClipAtPoint(pickupClip, transform.position);
                    }
                }

                // Visual feedback - could add particle effect here
                SpawnPickupEffect();

                if (destroyOnPickup)
                {
                    // Small delay if we have audio to play
                    float delay = (playPickupSound && pickupClip != null) ? pickupClip.length : 0f;
                    Destroy(gameObject, delay);
                }

                Debug.Log($"[ResourcePickup] Picked up {amount}x {resourceType}");
            }
            else
            {
                Debug.Log($"[ResourcePickup] Failed to pick up {resourceType} - inventory may be full");
            }

            return success;
        }

        /// <summary>
        /// Called by ResourcePickupInteractor when player looks at this pickup.
        /// </summary>
        public void SetHighlighted(bool highlighted)
        {
            if (!enableHighlight || _renderer == null)
                return;

            if (highlighted && !_isHighlighted)
            {
                // Apply highlight
                _isHighlighted = true;
                var mat = _renderer.material;
                Color newColor = _originalColor * highlightColor;
                newColor.a = _originalColor.a;
                mat.color = newColor;

                // Enable emission for glow effect
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", _originalColor * 0.5f);
            }
            else if (!highlighted && _isHighlighted)
            {
                // Remove highlight
                _isHighlighted = false;
                var mat = _renderer.material;
                mat.color = _originalColor;
                mat.SetColor("_EmissionColor", Color.black);
            }
        }

        /// <summary>
        /// Get a display name for this resource type.
        /// </summary>
        public string GetDisplayName()
        {
            // Convert enum name to readable format
            string name = resourceType.ToString();

            // Insert spaces before capitals (e.g., "IronNugget" -> "Iron Nugget")
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            for (int i = 0; i < name.Length; i++)
            {
                if (i > 0 && char.IsUpper(name[i]))
                    sb.Append(' ');
                sb.Append(name[i]);
            }

            return sb.ToString();
        }

        /// <summary>
        /// Spawn a visual effect when picked up.
        /// Override this in a subclass for custom effects.
        /// </summary>
        protected virtual void SpawnPickupEffect()
        {
            // Default: simple scale-down animation would go here
            // For now, we just destroy immediately
        }

        private void OnDestroy()
        {
            // Clean up highlight state
            if (_isHighlighted && _renderer != null)
            {
                // Material might already be destroyed, so wrap in try-catch
                try
                {
                    var mat = _renderer.material;
                    mat.color = _originalColor;
                }
                catch { }
            }
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            // Draw pickup radius in editor
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, 0.5f);
        }
#endif
    }
}

using UnityEngine;

namespace UnderTheFloor.DiggingV2
{
    /// <summary>
    /// Periodically scans all active ResourcePickup objects and merges nearby pickups
    /// of the same resource type into a single stack.
    /// This improves usability (fewer objects to pick up) and performance (fewer objects in scene).
    /// </summary>
    public class ResourcePickupMerger : MonoBehaviour
    {
        [Header("Merging Settings")]
        [Tooltip("Maximum distance between pickups to merge them.")]
        [SerializeField] private float mergeRadius = 0.75f;

        [Tooltip("How often to check for mergeable pickups (seconds).")]
        [SerializeField] private float checkInterval = 0.5f;

        [Tooltip("Enable debug logging for merge operations.")]
        [SerializeField] private bool debugLogs = false;

        [Header("Visual Scaling")]
        [Tooltip("Scale pickups based on their amount (larger stacks = bigger visuals).")]
        [SerializeField] private bool scaleByAmount = false; // Disabled - keep scale at 1,1,1

        [Tooltip("Base scale for pickups with amount = 1.")]
        [SerializeField] private float baseScale = 1.0f; // Full size

        [Tooltip("Additional scale per unit of resource.")]
        [SerializeField] private float scalePerUnit = 0.02f;

        [Tooltip("Maximum scale multiplier (prevents giant pickups).")]
        [SerializeField] private float maxScaleMultiplier = 2.5f;

        private float _timer;

        public static ResourcePickupMerger Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else
            {
                Debug.LogWarning("[ResourcePickupMerger] Multiple instances detected, destroying this one.");
                Destroy(gameObject);
                return;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void Update()
        {
            _timer -= Time.deltaTime;
            if (_timer <= 0f)
            {
                _timer = checkInterval;
                MergeNearbyPickups();
            }
        }

        /// <summary>
        /// Scan all active pickups and merge nearby ones of the same type.
        /// </summary>
        private void MergeNearbyPickups()
        {
            var pickups = ResourcePickup.ActivePickups;
            int count = pickups.Count;

            if (count <= 1)
                return;

            float mergeRadiusSqr = mergeRadius * mergeRadius;

            // Simple O(n^2) merge - acceptable for moderate drop counts
            // We iterate carefully since the list can change during iteration
            for (int i = 0; i < pickups.Count; i++)
            {
                if (i >= pickups.Count)
                    break;

                var a = pickups[i];
                if (a == null || a.amount <= 0)
                    continue;

                bool mergedAny = false;

                for (int j = i + 1; j < pickups.Count; j++)
                {
                    if (j >= pickups.Count)
                        break;

                    var b = pickups[j];
                    if (b == null || b.amount <= 0)
                        continue;

                    // Must be same resource type
                    if (a.resourceType != b.resourceType)
                        continue;

                    // Check distance
                    float distSqr = (a.transform.position - b.transform.position).sqrMagnitude;
                    if (distSqr > mergeRadiusSqr)
                        continue;

                    // Merge B into A
                    int bAmount = b.amount;
                    a.AddAmount(bAmount);

                    if (debugLogs)
                    {
                        Debug.Log($"[ResourcePickupMerger] Merged {b.resourceType} x{bAmount} into existing stack (now x{a.amount})");
                    }

                    // Destroy B (OnDisable will remove it from ActivePickups)
                    Destroy(b.gameObject);

                    mergedAny = true;

                    // After list changes, restart inner loop from i+1 to be safe
                    j = i;
                }

                // Update visual scale if we merged anything (or always if scaleByAmount is on)
                if (scaleByAmount && (mergedAny || a.amount > 1))
                {
                    ApplyScale(a);
                }
            }
        }

        /// <summary>
        /// Apply visual scale to a pickup based on its amount.
        /// </summary>
        private void ApplyScale(ResourcePickup pickup)
        {
            if (pickup == null)
                return;

            // Scale grows with amount but caps at maxScaleMultiplier
            float multiplier = 1f + (pickup.amount - 1) * scalePerUnit;
            multiplier = Mathf.Min(multiplier, maxScaleMultiplier);

            pickup.transform.localScale = Vector3.one * (baseScale * multiplier);
        }

        /// <summary>
        /// Force an immediate merge check (useful for testing).
        /// </summary>
        [ContextMenu("Force Merge Check")]
        public void ForceMergeCheck()
        {
            MergeNearbyPickups();
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            // Draw merge radius around this object
            Gizmos.color = new Color(0f, 1f, 0.5f, 0.3f);
            Gizmos.DrawWireSphere(transform.position, mergeRadius);
        }
#endif
    }
}

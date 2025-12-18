using UnityEngine;

namespace UnderTheFloor.WorldRooms
{
    /// <summary>
    /// Ensures all mesh renderers in rooms have colliders for the robot to walk on.
    /// Attach to the WorldRoomsManager or run once to fix missing colliders.
    /// </summary>
    public class RoomColliderSetup : MonoBehaviour
    {
        [Header("Settings")]
        [Tooltip("Automatically add colliders on Start")]
        [SerializeField] private bool addCollidersOnStart = true;

        [Tooltip("Only add to objects with these tags (empty = all objects)")]
        [SerializeField] private string[] targetTags = new string[0];

        [Header("Debug")]
        [SerializeField] private bool logAddedColliders = true;

        private void Start()
        {
            if (addCollidersOnStart)
            {
                AddCollidersToAllRooms();
            }
        }

        [ContextMenu("Add Colliders To All Rooms")]
        public void AddCollidersToAllRooms()
        {
            // Find all room objects
            var rooms = FindObjectsOfType<Transform>();
            int addedCount = 0;

            foreach (var t in rooms)
            {
                // Check if this is part of a room (has "Room" in hierarchy)
                if (!IsPartOfRoom(t)) continue;

                // Check if has renderer but no collider
                MeshRenderer renderer = t.GetComponent<MeshRenderer>();
                MeshFilter meshFilter = t.GetComponent<MeshFilter>();

                if (renderer != null && meshFilter != null && meshFilter.sharedMesh != null)
                {
                    Collider existingCollider = t.GetComponent<Collider>();
                    if (existingCollider == null)
                    {
                        // Add mesh collider
                        MeshCollider mc = t.gameObject.AddComponent<MeshCollider>();
                        mc.sharedMesh = meshFilter.sharedMesh;
                        addedCount++;

                        if (logAddedColliders)
                        {
                            Debug.Log($"[RoomColliderSetup] Added MeshCollider to: {GetFullPath(t)}");
                        }
                    }
                }
            }

            Debug.Log($"[RoomColliderSetup] Added {addedCount} colliders to room objects");
        }

        private bool IsPartOfRoom(Transform t)
        {
            // Only add colliders to walkable surfaces - NOT walls!
            string name = t.name.ToLower();

            // Skip walls - robot should pass through these
            if (name.Contains("wall")) return false;

            // Only target floor-like surfaces
            if (name.Contains("beam") || name.Contains("floor") ||
                name.Contains("ledge") || name.Contains("step") ||
                name.Contains("platform") || name.Contains("ground"))
            {
                return true;
            }

            return false;
        }

        private string GetFullPath(Transform t)
        {
            string path = t.name;
            Transform parent = t.parent;
            while (parent != null)
            {
                path = parent.name + "/" + path;
                parent = parent.parent;
            }
            return path;
        }

        /// <summary>
        /// Static method to add colliders - can be called from anywhere.
        /// </summary>
        public static void EnsureRoomColliders()
        {
            var setup = FindObjectOfType<RoomColliderSetup>();
            if (setup != null)
            {
                setup.AddCollidersToAllRooms();
            }
            else
            {
                // Create temporary and run
                GameObject temp = new GameObject("TempColliderSetup");
                setup = temp.AddComponent<RoomColliderSetup>();
                setup.AddCollidersToAllRooms();
                Destroy(temp);
            }
        }
    }
}

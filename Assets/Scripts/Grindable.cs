using UnityEngine;

namespace BossSkate
{
    /// <summary>
    /// Attach this to any object with a "Grindable" tag to enable 50-50 grinding.
    /// Now with Smart Auto-Length Detection!
    /// </summary>
    public class Grindable : MonoBehaviour
    {
        [Header("Grind Properties")]
        public float grindSpeedBoost = 0f;
        public bool autoJumpOff = true;
        
        // --- HELPERS ---
        public bool IsPositionOnRail(Vector3 worldPosition)
        {
            float length = GetRailLength();
            
            // Check if we are still within the horizontal bounds of the rail
            Vector3 relativePos = worldPosition - transform.position;
            float projection = Vector3.Dot(relativePos, transform.forward);
            
            // Add a small buffer (0.5m) so you don't fall off too abruptly
            return Mathf.Abs(projection) <= (length / 2f) + 0.5f;
        }

        public Vector3 GetGrindDirection(Vector3 playerForward)
        {
            // Use the object's transform.forward (or its negative)
            float dot = Vector3.Dot(transform.forward, playerForward);
            return dot > 0 ? transform.forward : -transform.forward;
        }

        public Vector3 GetClosestPointOnRail(Vector3 worldPosition)
        {
            Vector3 relativePos = worldPosition - transform.position;
            float projection = Vector3.Dot(relativePos, transform.forward);
            Vector3 centerLinePoint = transform.position + (transform.forward * projection);
            
            // --- SURFACE DETECTION ---
            // Snap the Y to the world-space top of the collider
            Collider col = GetComponent<Collider>();
            if (col != null)
            {
                centerLinePoint.y = col.bounds.max.y;
            }

            return centerLinePoint;
        }

        public float GetRailLength()
        {
            // Smart Detection: Check Collider size or Transform scale
            Collider col = GetComponent<Collider>();
            if (col is BoxCollider box) return box.size.z * transform.lossyScale.z;
            if (col is CapsuleCollider cap) return cap.height * transform.lossyScale.y;
            
            // Fallback to local scale Y (used by cylinders in our tool)
            return transform.lossyScale.y;
        }
    }
}

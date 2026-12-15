using UnityEngine;

public sealed class SettlementZone : MonoBehaviour
{
    [SerializeField] private Vector2 size = new Vector2(0.4f, 0.3f);
    [SerializeField] private Collider[] buildingGround = System.Array.Empty<Collider>();

    public Vector2 Size => size;
    public bool HasBuildingGround => buildingGround.Length > 0;

    public bool TryGetBuildingGround(Vector3 point, out Vector3 ground)
    {
        Vector3 up = transform.up;
        if (TryRaycastBuildingGround(new Ray(point + up * 0.3f, -up), 0.6f, out RaycastHit hit))
        {
            ground = hit.point;
            return true;
        }

        ground = point;
        return false;
    }

    public bool TryRaycastBuildingGround(Ray ray, float distance, out RaycastHit ground)
    {
        Vector3 up = transform.up;
        float nearest = distance;
        ground = default;
        bool found = false;
        foreach (Collider surface in buildingGround)
        {
            if (surface && surface.enabled && surface.gameObject.activeInHierarchy &&
                surface.Raycast(ray, out RaycastHit hit, nearest))
            {
                nearest = hit.distance;
                ground = hit;
                found = true;
            }
        }
        return found && Vector3.Dot(ground.normal, up) >= 0.995f;
    }

    public bool ContainsPoint(Vector3 worldPoint)
    {
        Vector3 localPoint = transform.InverseTransformPoint(worldPoint);
        return Mathf.Abs(localPoint.x) <= size.x * 0.5f &&
               Mathf.Abs(localPoint.z) <= size.y * 0.5f;
    }

    public bool ContainsFootprint(Vector3 center, Quaternion rotation, Vector2 footprintSize)
    {
        Vector3 halfWidth = rotation * Vector3.right * (footprintSize.x * 0.5f);
        Vector3 halfDepth = rotation * Vector3.forward * (footprintSize.y * 0.5f);
        return ContainsPoint(center + halfWidth + halfDepth) &&
               ContainsPoint(center + halfWidth - halfDepth) &&
               ContainsPoint(center - halfWidth + halfDepth) &&
               ContainsPoint(center - halfWidth - halfDepth);
    }

    private void OnValidate()
    {
        size = Vector2.Max(size, Vector2.zero);
    }

    private void OnDrawGizmosSelected()
    {
        Matrix4x4 previousMatrix = Gizmos.matrix;
        Color previousColor = Gizmos.color;
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireCube(Vector3.zero, new Vector3(size.x, 0f, size.y));
        Gizmos.matrix = previousMatrix;
        Gizmos.color = previousColor;
    }
}

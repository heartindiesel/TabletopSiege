using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

public static class PlacementClearance
{
    private static readonly int BlockerLayer = LayerMask.NameToLayer("Placement Blocker");

    public static bool IsFreeForUnit(Vector3 point, Quaternion rotation, NavMeshAgent agent, Collider[] overlaps,
        UnitBody ignoredBody = null)
    {
        float radius = agent ? Mathf.Max(agent.radius, 0.012f) : 0.012f;
        float halfHeight = agent ? Mathf.Max(agent.height * 0.5f, radius) : 0.024f;
        return IsFree(point + rotation * Vector3.up * halfHeight, new Vector3(radius, halfHeight, radius),
            rotation, overlaps, ignoredBody);
    }

    public static bool IsFree(Vector3 center, Vector3 halfSize, Quaternion rotation, Collider[] overlaps,
        UnitBody ignoredBody = null)
    {
        int count = Physics.OverlapBoxNonAlloc(center, halfSize, overlaps, rotation, ~0, QueryTriggerInteraction.Collide);
        if (count == overlaps.Length)
        {
            return false;
        }
        for (int i = 0; i < count; i++)
        {
            Collider collider = overlaps[i];
            if (ignoredBody && collider.transform.IsChildOf(ignoredBody.transform))
            {
                continue;
            }
            if (collider.gameObject.layer == BlockerLayer || collider.GetComponentInParent<Structure>() ||
                collider.GetComponentInParent<UnitBody>() ||
                (!collider.isTrigger && collider.TryGetComponent(out NavMeshModifier modifier) &&
                 modifier.isActiveAndEnabled && modifier.overrideArea && modifier.area == 1))
            {
                return false;
            }
        }

        Quaternion inverse = Quaternion.Inverse(rotation);
        foreach (Unit unit in Unit.ActiveUnits)
        {
            if (!unit.CanFight || (ignoredBody && unit.Body == ignoredBody))
            {
                continue;
            }

            Vector3 offset = inverse * (unit.WorldRoot.position - center);
            if (Mathf.Abs(offset.x) <= halfSize.x + 0.013f &&
                Mathf.Abs(offset.z) <= halfSize.z + 0.013f &&
                Mathf.Abs(offset.y) <= halfSize.y + 0.025f)
            {
                return false;
            }
        }
        return true;
    }
}

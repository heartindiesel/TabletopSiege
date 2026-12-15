using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;

[RequireComponent(typeof(BoardPlacement))]
public sealed class BoardHoverOutline : MonoBehaviour
{
    [SerializeField] private NearFarInteractor[] pointers = System.Array.Empty<NearFarInteractor>();
    [SerializeField] private MeshFilter[] unitOutlines = System.Array.Empty<MeshFilter>();
    [SerializeField] private MeshFilter[] structureOutlines = System.Array.Empty<MeshFilter>();
    [SerializeField, Min(0f)] private float padding = 0.004f;
    [SerializeField, Min(0f)] private float lift = 0.006f;

    private const float MinimumUnitSize = 0.026f;
    private const float OutlineHeight = 0.003f;

    private BoardPlacement board;
    private BoardUpgrades upgrades;
    private IDamageable[] upgradeTargets;
    private readonly HashSet<IDamageable> visibleTargets = new HashSet<IDamageable>();

    private void Awake()
    {
        board = GetComponent<BoardPlacement>();
        upgrades = GetComponent<BoardUpgrades>();
        if (upgrades) upgradeTargets = new IDamageable[pointers.Length];
    }

    private void LateUpdate()
    {
        visibleTargets.Clear();
        for (int i = 0; i < pointers.Length; i++)
        {
            IDamageable target = board.IsReady ? FindTarget(pointers[i]) : null;
            if (upgrades)
            {
                ICurveInteractionDataProvider curve = pointers[i];
                if (target && curve.isActive && curve.TryGetCurveEndPoint(out _) != EndPointType.UI)
                    upgradeTargets[i] = target;
                else
                    upgradeTargets[i] = null;
            }
            bool visible = target && visibleTargets.Add(target);
            bool isUnit = target is Unit;
            if (i < unitOutlines.Length) UpdateOutline(unitOutlines[i], visible && isUnit ? target : null);
            if (i < structureOutlines.Length)
                UpdateOutline(structureOutlines[i], visible && !isUnit ? target : null);
        }
        if (upgrades && upgrades.isActiveAndEnabled) upgrades.UpdateAim(pointers, upgradeTargets);
    }

    private void OnDisable()
    {
        if (upgrades) upgrades.ClearAim();
        if (unitOutlines == null) return;
        foreach (MeshFilter outline in unitOutlines) UpdateOutline(outline, null);
        foreach (MeshFilter outline in structureOutlines) UpdateOutline(outline, null);
    }

    private IDamageable FindTarget(NearFarInteractor pointer)
    {
        if (!pointer || !pointer.isActiveAndEnabled || pointer.hasSelection) return null;

        foreach (var hovered in pointer.interactablesHovered)
        {
            IDamageable target = TargetFrom(hovered.transform);
            if (target) return target;
        }

        ICurveInteractionDataProvider curve = pointer;
        if (!curve.isActive || curve.TryGetCurveEndPoint(out _) == EndPointType.UI) return null;

        var points = curve.samplePoints;
        if (!points.IsCreated) return null;
        for (int i = 1; i < points.Length; i++)
        {
            Vector3 delta = points[i] - points[i - 1];
            if (delta.sqrMagnitude > 0f &&
                TryResolveSegment(new Ray(points[i - 1], delta), delta.magnitude, out IDamageable target))
            {
                return target;
            }
        }
        return null;
    }

    private bool TryResolveSegment(Ray ray, float length, out IDamageable target)
    {
        bool blocked = Physics.Raycast(ray, out RaycastHit hit, length, Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore);
        if (blocked) length = hit.distance;
        target = blocked ? TargetFrom(hit.collider.transform) : null;

        // У отдельного врага может быть NavMeshAgent без коллайдера.
        Quaternion localRotation = Quaternion.Inverse(transform.rotation);
        foreach (Unit unit in Unit.ActiveUnits)
        {
            if (unit.Body || !unit.CanFight || !unit.transform.IsChildOf(transform)) continue;

            Vector3 size = GetUnitSize(unit);
            var bounds = new Bounds(Vector3.up * (size.y * 0.5f), size);
            var localRay = new Ray(localRotation * (ray.origin - unit.WorldRoot.position), localRotation * ray.direction);
            if (bounds.IntersectRay(localRay, out float distance) && distance <= length)
            {
                target = unit;
                length = distance;
                blocked = true;
            }
        }
        return blocked;
    }

    private IDamageable TargetFrom(Transform hit)
    {
        UnitBody body = hit.GetComponentInParent<UnitBody>();
        IDamageable target = body ? body.CurrentUnit : hit.GetComponentInParent<IDamageable>();
        if (!target || !target.isActiveAndEnabled || target.IsDead || !target.transform.IsChildOf(transform))
        {
            return null;
        }
        if (target is Unit unit && !unit.CanFight) return null;

        return target;
    }

    private void UpdateOutline(MeshFilter outline, IDamageable target)
    {
        if (!outline) return;
        if (!target || !outline.sharedMesh)
        {
            outline.gameObject.SetActive(false);
            return;
        }

        Vector3 center = target.transform.position;
        Vector2 footprint = Vector2.one * MinimumUnitSize;
        Transform orientation = target.transform;
        if (target is Unit unit)
        {
            orientation = unit.WorldRoot;
            center = orientation.position;
            footprint = Vector2.one * GetUnitSize(unit).x;
        }
        else if (target.TryGetComponent(out BoxCollider box))
        {
            orientation = box.transform;
            center = orientation.TransformPoint(box.center - Vector3.up * (box.size.y * 0.5f));
            Vector3 scale = orientation.lossyScale;
            footprint = new Vector2(box.size.x * Mathf.Abs(scale.x), box.size.z * Mathf.Abs(scale.z));
        }

        Vector3 up = transform.up;
        Vector3 forward = Vector3.ProjectOnPlane(orientation.forward, up);
        Quaternion rotation = Quaternion.LookRotation(forward.sqrMagnitude > 0.000001f ? forward : transform.forward, up);

        // Подгоняем размер рамки под основание и ставим её нижней гранью на землю.
        footprint += Vector2.one * (padding * 2f);
        Bounds bounds = outline.sharedMesh.bounds;
        var meshScale = new Vector3(footprint.x / bounds.size.x, OutlineHeight / bounds.size.y, footprint.y / bounds.size.z);
        var meshBottom = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        outline.transform.localScale = meshScale;
        outline.transform.SetPositionAndRotation(center + up * lift - rotation * Vector3.Scale(meshBottom, meshScale), rotation);
        outline.gameObject.SetActive(true);
    }

    private static Vector3 GetUnitSize(Unit unit)
    {
        if (unit.WorldRoot.TryGetComponent(out NavMeshAgent agent))
        {
            float width = Mathf.Max(MinimumUnitSize, agent.radius * 2f);
            return new Vector3(width, Mathf.Max(width, agent.height), width);
        }
        return new Vector3(MinimumUnitSize, 0.045f, MinimumUnitSize);
    }
}

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

public sealed class BuildingGroundRaycaster : TrackedDeviceGraphicRaycaster
{
    [SerializeField] private SettlementZone zone;
    [SerializeField] private Image surface;

    public override void Raycast(PointerEventData eventData, List<RaycastResult> results)
    {
        Camera camera = eventCamera;
        if (!camera || !zone || !surface || !surface.isActiveAndEnabled || !surface.raycastTarget)
        {
            return;
        }

        if (eventData is TrackedDeviceEventData tracked)
        {
            var points = tracked.rayPoints;
            if (points == null || (tracked.layerMask.value & (1 << surface.gameObject.layer)) == 0)
            {
                return;
            }

            float distanceAlongRay = 0f;
            for (int i = 1; i < points.Count; i++)
            {
                Vector3 segment = points[i] - points[i - 1];
                float length = segment.magnitude;
                if (length == 0f) continue;

                if (zone.TryRaycastBuildingGround(new Ray(points[i - 1], segment), length, out RaycastHit hit))
                {
                    if (zone.ContainsPoint(hit.point))
                    {
                        tracked.rayHitIndex = i;
                        AddResult(camera, hit, distanceAlongRay + hit.distance, results);
                    }
                    return;
                }

                // Боковая стенка террасы останавливает луч. Строить на ней нельзя.
                if (hit.collider) return;
                distanceAlongRay += length;
            }
        }
        else if (camera.pixelRect.Contains(eventData.position) &&
                 zone.TryRaycastBuildingGround(camera.ScreenPointToRay(eventData.position),
                     camera.farClipPlane, out RaycastHit hit) &&
                 zone.ContainsPoint(hit.point))
        {
            AddResult(camera, hit, hit.distance, results);
        }
    }

    private void AddResult(Camera camera, RaycastHit hit, float distance, List<RaycastResult> results)
    {
        Canvas canvas = surface.canvas;
        results.Add(new RaycastResult
        {
            gameObject = surface.gameObject,
            module = this,
            index = results.Count,
            distance = distance,
            worldPosition = hit.point,
            worldNormal = hit.normal,
            screenPosition = camera.WorldToScreenPoint(hit.point),
            displayIndex = camera.targetDisplay,
            sortingLayer = canvas.sortingLayerID,
            sortingOrder = canvas.sortingOrder,
            depth = surface.depth
        });
    }
}

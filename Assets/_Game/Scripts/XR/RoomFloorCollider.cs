using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

[RequireComponent(typeof(ARPlane), typeof(MeshCollider))]
public sealed class RoomFloorCollider : MonoBehaviour
{
    private const float Clearance = 0.002f;
    private static readonly List<RoomFloorCollider> roomSurfaces = new();

    private ARPlane plane;
    private MeshCollider surface;

    private void Awake()
    {
        plane = GetComponent<ARPlane>();
        surface = GetComponent<MeshCollider>();
    }

    private void OnEnable() => roomSurfaces.Add(this);

    private void LateUpdate() => surface.enabled = IsTrackedFloor;

    private bool IsTrackedFloor => plane.isActiveAndEnabled &&
                                   plane.classifications == PlaneClassifications.Floor &&
                                   plane.alignment == PlaneAlignment.HorizontalUp &&
                                   plane.trackingState == TrackingState.Tracking &&
                                   !plane.subsumedBy && surface.sharedMesh != null;

    public static float GetFloorLift(Vector3 point, float currentLift)
    {
        foreach (RoomFloorCollider floor in roomSurfaces)
        {
            if (!floor.surface.enabled || !floor.IsTrackedFloor)
                continue;

            Bounds bounds = floor.surface.bounds;
            if (point.y + currentLift >= bounds.max.y + Clearance ||
                point.x < bounds.min.x || point.x > bounds.max.x ||
                point.z < bounds.min.z || point.z > bounds.max.z)
                continue;

            Vector3 origin = new Vector3(point.x, bounds.max.y + 0.01f, point.z);
            if (floor.surface.Raycast(new Ray(origin, Vector3.down), out RaycastHit hit, bounds.size.y + 0.02f))
                currentLift = Mathf.Max(currentLift, hit.point.y + Clearance - point.y);
        }

        return currentLift;
    }

    private void OnDisable()
    {
        roomSurfaces.Remove(this);
        surface.enabled = false;
    }
}

using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed class BuildingPlacement : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler,
    IPointerMoveHandler, IPointerExitHandler
{
    public const string InsufficientResourcesMessage = "Not enough resources";
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly Color ValidColor = new Color(0.14f, 0.9f, 0.24f);
    private static readonly Color InvalidColor = new Color(0.96f, 0.10f, 0.10f);

    [SerializeField] private BoardPlacement board;
    [SerializeField] private SettlementZone zone;
    [SerializeField] private NavMeshAgent agentTemplate;
    [SerializeField, HideInInspector] private Building[] buildings;
    [SerializeField] private Image placementSurface;
    [SerializeField] private TMP_Text status;
    [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("coinBank")] private ResourceBank resourceBank;
    [SerializeField, HideInInspector] private int[] buildingCosts = { 30, 45, 60 };
    [SerializeField, HideInInspector] private ResourceCost[] resourceCosts;
    [SerializeField, Min(0f)] private float rotationSpeed = 120f;
    [SerializeField, Range(0f, 0.95f)] private float stickDeadzone = 0.25f;
    [SerializeField] private AudioClip[] placementDeniedSounds;

    private readonly Collider[] overlaps = new Collider[32];
    private readonly List<(int id, Vector3 localPoint)> pointers = new(4);
    private Building selected;
    private ResourceCost selectedCost;
    private GameObject preview;
    private MeshRenderer[] previewRenderers;
    private MaterialPropertyBlock previewColor;
    private bool? lastPreviewValidity;
    private InputAction rotationStick;
    private float placementYaw;

    public bool HasSelectedBuilding => selected != null;

    private Quaternion PlacementRotation => zone.transform.rotation * Quaternion.Euler(0f, placementYaw, 0f);

    private void Awake()
    {
        rotationStick = new InputAction("Rotate building", InputActionType.Value, "<XRController>{RightHand}/primary2DAxis");
    }

    private void OnEnable() => rotationStick.Enable();

    private void OnDestroy() => rotationStick.Dispose();

    public void SelectBuilding(int index)
    {
        if (buildings == null || index < 0 || index >= buildings.Length)
        {
            return;
        }

        SelectBuilding(buildings[index], GetLegacyPrice(index));
    }

    public void SelectBuilding(Building prefab, ResourceCost cost)
    {
        if (!HasResources(cost))
        {
            Cancel(InsufficientResourcesMessage);
            return;
        }

        selected = prefab;
        selectedCost = cost;
        placementYaw = 0f;
        ClearPreview();
        if (selected && selected.PreviewPrefab)
        {
            CreatePreview();
        }
        placementSurface.enabled = selected != null;
        placementSurface.raycastTarget = selected != null;
        SetStatus("Choose a spot · Stick to rotate");
    }

    private ResourceCost GetLegacyPrice(int index)
    {
        if (resourceCosts != null && index >= 0 && index < resourceCosts.Length)
        {
            return resourceCosts[index];
        }

        return new ResourceCost(gold: index >= 0 && index < buildingCosts.Length ? buildingCosts[index] : 0);
    }

    public void Cancel() => Cancel("Choose a building");

    private void Cancel(string message)
    {
        selected = null;
        ClearPreview();
        placementSurface.enabled = false;
        placementSurface.raycastTarget = false;
        SetStatus(message);
    }

    private bool HasResources(ResourceCost cost) => !resourceBank || resourceBank.CanAfford(cost);

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left &&
            eventData.pointerCurrentRaycast.gameObject == gameObject)
        {
            TryPlace(eventData.pointerCurrentRaycast.worldPosition);
        }
    }

    public void OnPointerEnter(PointerEventData eventData) => TrackPointer(eventData);
    public void OnPointerMove(PointerEventData eventData) => TrackPointer(eventData);

    public void OnPointerExit(PointerEventData eventData)
    {
        RemovePointer(eventData.pointerId);
    }

    private void TrackPointer(PointerEventData eventData)
    {
        if (selected && eventData.pointerCurrentRaycast.gameObject == gameObject)
        {
            RemovePointer(eventData.pointerId);
            Vector3 localPoint = board.transform.InverseTransformPoint(eventData.pointerCurrentRaycast.worldPosition);
            pointers.Add((eventData.pointerId, localPoint));
        }
    }

    private void RemovePointer(int id)
    {
        for (int i = pointers.Count - 1; i >= 0; i--)
        {
            if (pointers[i].id != id) continue;

            pointers.RemoveAt(i);
            return;
        }
    }

    private void Update()
    {
        if (!selected) return;
        if (!HasResources(selectedCost))
        {
            Cancel(InsufficientResourcesMessage);
            return;
        }
        if (!board.IsReady) return;

        float horizontal = rotationStick.ReadValue<Vector2>().x;
        if (Mathf.Abs(horizontal) > stickDeadzone)
        {
            placementYaw = Mathf.Repeat(placementYaw + horizontal * rotationSpeed * Time.deltaTime, 360f);
        }
    }

    private void LateUpdate()
    {
        if (!preview)
        {
            return;
        }
        bool showPreview = pointers.Count > 0 && board.IsReady;
        preview.SetActive(showPreview);
        if (!showPreview)
        {
            return;
        }

        Vector3 aim = board.transform.TransformPoint(pointers[pointers.Count - 1].localPoint);
        bool valid = EvaluatePlacement(aim, out Vector3 position);
        preview.transform.SetPositionAndRotation(position, PlacementRotation);
        if (lastPreviewValidity != valid)
        {
            previewColor.SetColor(BaseColor, valid ? ValidColor : InvalidColor);
            foreach (MeshRenderer renderer in previewRenderers)
            {
                renderer.SetPropertyBlock(previewColor);
            }
            lastPreviewValidity = valid;
        }
    }

    private bool TryPlace(Vector3 position)
    {
        if (!selected || !board.IsReady)
        {
            return false;
        }

        if (!HasResources(selectedCost))
        {
            SoundManager.PlaySfx(placementDeniedSounds);
            Cancel(InsufficientResourcesMessage);
            return false;
        }

        if (!EvaluatePlacement(position, out Vector3 placementPoint))
        {
            SoundManager.PlaySfx(placementDeniedSounds);
            SetStatus("Blocked or outside build area");
            return false;
        }

        if (resourceBank && !resourceBank.TrySpend(selectedCost))
        {
            SoundManager.PlaySfx(placementDeniedSounds);
            Cancel(InsufficientResourcesMessage);
            return false;
        }

        Building placed = Instantiate(selected, placementPoint, PlacementRotation, zone.transform);
        placed.PlayPlacementSound();
        if (HasResources(selectedCost)) SetStatus("Built. Choose another spot");
        else Cancel(InsufficientResourcesMessage);
        return true;
    }

    private void SetStatus(string message)
    {
        if (status) status.text = message;
    }

    private bool EvaluatePlacement(Vector3 position, out Vector3 placementPoint)
    {
        placementPoint = position;
        if (!board.IsReady || !zone.ContainsPoint(position))
        {
            return false;
        }

        if (zone.HasBuildingGround)
        {
            if (!zone.TryGetBuildingGround(placementPoint, out placementPoint))
            {
                return false;
            }
        }
        else
        {
            Vector3 local = zone.transform.InverseTransformPoint(position);
            local.y = 0f;
            if (!TryGetLegacyGround(zone.transform.TransformPoint(local), out placementPoint))
            {
                return false;
            }
        }

        BoxCollider box = selected.Footprint;
        Vector2 footprint = new Vector2(box.size.x, box.size.z);
        Quaternion rotation = PlacementRotation;
        Vector3 footprintCenter = placementPoint + rotation * new Vector3(box.center.x, 0f, box.center.z);
        Vector3 padding = new Vector3(0.006f, 0f, 0.006f);
        return zone.ContainsFootprint(footprintCenter, rotation, footprint) &&
               (!zone.HasBuildingGround || HasGroundUnderFootprint(footprintCenter, rotation, footprint)) &&
               PlacementClearance.IsFree(placementPoint + rotation * box.center, box.size * 0.5f + padding,
                   rotation, overlaps) &&
               (selected is not House house || house.HasSpawnExit(placementPoint, rotation, zone));
    }

    private bool TryGetLegacyGround(Vector3 point, out Vector3 ground)
    {
        ground = point;
        var filter = new NavMeshQueryFilter { agentTypeID = agentTemplate.agentTypeID, areaMask = agentTemplate.areaMask };
        if (!NavMesh.SamplePosition(point, out NavMeshHit hit, 0.025f, filter) ||
            (hit.position - point).sqrMagnitude > 0.012f * 0.012f)
        {
            return false;
        }

        ground = hit.position;
        return true;
    }

    private bool HasGroundUnderFootprint(Vector3 center, Quaternion rotation, Vector2 size)
    {
        Vector3 up = zone.transform.up;
        Vector3 right = rotation * Vector3.right * (size.x * 0.5f);
        Vector3 forward = rotation * Vector3.forward * (size.y * 0.5f);
        for (int corner = 0; corner < 4; corner++)
        {
            Vector3 point = center + ((corner & 1) == 0 ? right : -right) +
                            ((corner & 2) == 0 ? forward : -forward);
            if (!zone.TryGetBuildingGround(point, out Vector3 ground) ||
                Mathf.Abs(Vector3.Dot(ground - point, up)) > 0.005f)
            {
                return false;
            }
        }
        return true;
    }

    private void CreatePreview()
    {
        preview = Instantiate(selected.PreviewPrefab, board.transform, false);
        previewColor = new MaterialPropertyBlock();
        previewRenderers = preview.GetComponentsInChildren<MeshRenderer>();
        if (selected is SiegeWeapon weapon)
        {
            LineRenderer circle = preview.GetComponentInChildren<LineRenderer>();
            if (circle)
            {
                float radius = weapon.FiringRadius;
                circle.gameObject.SetActive(radius > 0f);
                circle.transform.localScale = Vector3.Scale(circle.transform.localScale, new Vector3(radius, 1f, radius));
            }
        }
        preview.SetActive(false);
    }

    private void ClearPreview()
    {
        if (preview)
        {
            preview.SetActive(false);
            Destroy(preview);
        }
        preview = null;
        pointers.Clear();
        lastPreviewValidity = null;
    }

    private void OnDisable()
    {
        rotationStick.Disable();
        ClearPreview();
    }

}

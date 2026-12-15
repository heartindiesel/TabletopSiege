using UnityEngine;
using UnityEngine.AI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Attachment;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

[RequireComponent(typeof(UnitBody), typeof(XRGrabInteractable))]
public sealed class UnitGrab : MonoBehaviour
{
    private enum DropState
    {
        None,
        Falling,
        Returning
    }

    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

    [SerializeField] private Color hoverColor = new Color(1f, 0.8f, 0.2f);
    [SerializeField, Min(0f)] private float placementTolerance = 0.035f;
    [SerializeField] private Vector3 heldRotationEuler = new Vector3(0f, -90f, 0f);
    [SerializeField, Min(0.05f)] private float fallBelowBoard = 0.25f;
    [SerializeField, Min(0f)] private float returnDelay = 0.25f;
    [SerializeField, Range(0f, 90f)] private float fallTilt = 25f;

    private UnitBody body;
    private BoardPlacement board;
    private XRGrabInteractable grab;
    private NavMeshAgent agent;
    private Renderer[] renderers;
    private MaterialPropertyBlock[] originalProperties;
    private MaterialPropertyBlock highlightProperties;
    private bool useLegacyHighlight;
    private Transform restingParent;
    private Vector3 pickupPosition;
    private Quaternion pickupRotation;
    private Vector3 releasePosition;
    private int releaseFrame = -1;
    private bool agentSuspended;
    private int boardResumeFrame;
    private bool highlighted;
    private TowerStation pickupTower;
    private bool pickedUpFromTower;
    private Vector3 groundPosition;
    private DropState dropState;
    private bool grabSuspended;
    private float fallSpeed;
    private float fallTime;
    private float returnTime;
    private Quaternion releaseRotation;
    private Renderer[] hiddenRenderers;
    private readonly Collider[] placementOverlaps = new Collider[32];

    private void Awake()
    {
        body = GetComponent<UnitBody>();
        board = GetComponentInParent<BoardPlacement>();
        restingParent = transform.parent;
        grab = GetComponent<XRGrabInteractable>();
        grab.useDynamicAttach = false;
        grab.farAttachMode = InteractableFarAttachMode.Near;
        if (grab.attachTransform)
        {
            grab.attachTransform.localRotation = Quaternion.Inverse(Quaternion.Euler(heldRotationEuler));
        }
        grab.trackRotation = true;
        grab.throwOnDetach = false;
        agent = GetComponent<NavMeshAgent>();
        useLegacyHighlight = !board || !board.TryGetComponent<BoardHoverOutline>(out _);
        if (useLegacyHighlight)
        {
            highlightProperties = new MaterialPropertyBlock();
            CacheRenderers();
        }
    }

    private void CacheRenderers()
    {
        SetHighlighted(false);
        Unit unit = body.CurrentUnit;
        renderers = unit ? unit.GetComponentsInChildren<Renderer>() : System.Array.Empty<Renderer>();
        originalProperties = new MaterialPropertyBlock[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
        {
            originalProperties[i] = new MaterialPropertyBlock();
        }
    }

    private void OnEnable()
    {
        RestoreGrab();
        grab.selectEntered.AddListener(PickUp);
        grab.selectExited.AddListener(Release);
        if (useLegacyHighlight) body.UnitChanged += CacheRenderers;
        if (board)
        {
            board.MovementChanged += HandleBoardMovement;
            HandleBoardMovement();
        }
    }

    private void OnDisable()
    {
        grab.selectEntered.RemoveListener(PickUp);
        grab.selectExited.RemoveListener(Release);
        if (useLegacyHighlight) body.UnitChanged -= CacheRenderers;
        if (board)
        {
            board.MovementChanged -= HandleBoardMovement;
        }
        SetHighlighted(false);
        if (body.IsHeld)
        {
            RestorePickup();
            FinishDrop();
        }
    }

    private void LateUpdate()
    {
        if (releaseFrame >= 0 && Time.frameCount > releaseFrame)
        {
            BeginDrop();
        }

        if (dropState == DropState.Falling && board.IsReady) UpdateFall();
        if (dropState == DropState.Returning && board.IsReady)
        {
            returnTime -= Time.deltaTime;
            if (returnTime <= 0f) ReturnToBoard();
        }

        if (!body.IsHeld)
        {
            restingParent = transform.parent;
            if (agentSuspended && !body.Tower && (!board || board.IsReady) && Time.frameCount >= boardResumeFrame)
            {
                agent.enabled = true;
                agentSuspended = false;
            }
        }

        if (useLegacyHighlight) SetHighlighted(grab.isHovered && !grab.isSelected);
    }

    private void PickUp(SelectEnterEventArgs args)
    {
        releaseFrame = -1;
        if (body.IsHeld)
        {
            return;
        }

        pickupPosition = restingParent ? restingParent.InverseTransformPoint(transform.position) : transform.position;
        pickupRotation = restingParent ? Quaternion.Inverse(restingParent.rotation) * transform.rotation : transform.rotation;
        pickupTower = body.Tower;
        pickedUpFromTower = pickupTower;
        if (pickupTower)
        {
            pickupTower.Release(body);
        }
        else
        {
            groundPosition = pickupPosition;
        }
        body.IsHeld = true;
        if (body.CurrentUnit is ResourceWorker worker) worker.LeaveWorkplace();
        SuspendAgent();
    }

    private void Release(SelectExitEventArgs args)
    {
        releasePosition = transform.position;
        releaseFrame = Time.frameCount;
    }

    private void BeginDrop()
    {
        releaseFrame = -1;
        releaseRotation = transform.rotation;
        transform.SetParent(restingParent, true);
        if (!board || !board.HasUnitLandingSurfaces)
        {
            transform.localRotation = pickupRotation;
            if ((board && !board.IsReady) ||
                (!TowerStation.TryPlace(body, releasePosition, board) && !TryStandAt(releasePosition)))
            {
                RestorePickup();
            }
            FinishDrop();
            return;
        }

        transform.position = releasePosition;
        dropState = DropState.Falling;
        fallSpeed = 0f;
        fallTime = 0f;
        grabSuspended = grab.enabled;
        grab.enabled = false;
    }

    private void UpdateFall()
    {
        float deltaTime = Mathf.Min(Time.deltaTime, 0.05f);
        if (deltaTime <= 0f) return;

        Vector3 up = board.transform.up;
        Vector3 position = transform.position;
        float gravity = Physics.gravity.magnitude;
        float distance = (fallSpeed + 0.5f * gravity * deltaTime) * deltaTime;
        fallSpeed += gravity * deltaTime;
        fallTime += deltaTime;
        var ray = new Ray(position + up * 0.003f, -up);
        bool hitGround = board.TryGetUnitLanding(ray, distance + 0.003f, out Vector3 ground);
        float landingDistance = hitGround ? Vector3.Dot(ray.origin - ground, up) : distance + 0.003f;
        if (TowerStation.TryPlaceDuringFall(body, ray, landingDistance, board))
        {
            transform.localRotation = pickupRotation;
            board.PlayUnitDropParticles(transform.position, false);
            FinishDrop();
            return;
        }

        if (hitGround)
        {
            transform.localRotation = pickupRotation;
            if (TryStandAt(ground) || TryStandNear(ground))
            {
                board.PlayUnitDropParticles(ground, false);
                FinishDrop();
                return;
            }
            transform.position = ground;
            StartReturn();
            return;
        }

        float heightAboveLimit = Vector3.Dot(position - board.transform.position, up) + fallBelowBoard;
        transform.position = position - up * Mathf.Clamp(distance, 0f, Mathf.Max(0f, heightAboveLimit));
        Quaternion upright = restingParent ? restingParent.rotation * pickupRotation : pickupRotation;
        float tilt = fallTilt * Mathf.Clamp01(fallTime / 0.15f);
        transform.rotation = Quaternion.Slerp(releaseRotation, upright * Quaternion.Euler(tilt, 0f, 0f),
            Mathf.Clamp01(fallTime / 0.18f));
        if (distance >= heightAboveLimit)
        {
            StartReturn();
        }
    }

    private bool TryStandAt(Vector3 position)
    {
        Unit unit = body.CurrentUnit;
        if (!agent || !unit ||
            !NavMesh.SamplePosition(position, out NavMeshHit hit, placementTolerance,
                new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask }) ||
            !unit.CanStandAt(hit.position) ||
            !PlacementClearance.IsFreeForUnit(hit.position, transform.rotation, agent, placementOverlaps, body))
        {
            return false;
        }

        transform.position = hit.position;
        return true;
    }

    private bool TryStandNear(Vector3 position)
    {
        for (int ring = 1; ring <= 2; ring++)
        {
            for (int direction = 0; direction < 8; direction++)
            {
                Vector3 offset = Quaternion.AngleAxis(direction * 45f, board.transform.up) *
                    board.transform.forward * (ring * placementTolerance);
                if (TryStandAt(position + offset)) return true;
            }
        }
        return false;
    }

    private void StartReturn()
    {
        dropState = DropState.Returning;
        returnTime = returnDelay;
        board.PlayUnitDropParticles(transform.position, true);
        hiddenRenderers = body.CurrentUnit.GetComponentsInChildren<Renderer>();
        foreach (Renderer renderer in hiddenRenderers) renderer.forceRenderingOff = true;
    }

    private void ReturnToBoard()
    {
        transform.localRotation = pickupRotation;
        if (!TryReturnHome()) RestorePickup();
        FinishDrop();
    }

    private bool TryReturnHome()
    {
        House home = body.Home;
        if (home && !home.IsDead && TryHouseFront(home)) return true;

        House closest = null;
        float nearestDistance = float.PositiveInfinity;
        Vector3 pickup = restingParent ? restingParent.TransformPoint(pickupPosition) : pickupPosition;
        foreach (Building building in Building.Active)
        {
            if (building is not House house || house == home || house.IsDead ||
                !house.transform.IsChildOf(board.transform)) continue;

            float distance = (house.transform.position - pickup).sqrMagnitude;
            if (distance >= nearestDistance || !TryHouseFront(house)) continue;
            closest = house;
            nearestDistance = distance;
        }
        if (closest) return true;

        MainBase mainBase = board.UnitReturnBase;
        return mainBase && !mainBase.IsDead &&
            (TryStandAt(mainBase.ApproachPoint(3, 0.045f)) ||
             TryStandNear(mainBase.ApproachPoint(3, 0.075f)));
    }

    private bool TryHouseFront(House house)
    {
        for (float clearance = 0.03f; clearance <= 0.121f; clearance += 0.03f)
        {
            if (TryStandAt(house.ReturnPoint(clearance, 0f)) ||
                TryStandAt(house.ReturnPoint(clearance, -0.03f)) ||
                TryStandAt(house.ReturnPoint(clearance, 0.03f))) return true;
        }
        return false;
    }

    private void RestorePickup()
    {
        transform.SetParent(restingParent, true);
        transform.localRotation = pickupRotation;
        if (pickupTower && pickupTower.Mount(body)) return;
        transform.localPosition = pickedUpFromTower ? groundPosition : pickupPosition;
    }

    private void FinishDrop()
    {
        releaseFrame = -1;
        dropState = DropState.None;
        if (hiddenRenderers != null)
        {
            foreach (Renderer renderer in hiddenRenderers)
                if (renderer) renderer.forceRenderingOff = false;
            hiddenRenderers = null;
        }
        body.IsHeld = false;
        pickupTower = null;
        if (gameObject.activeInHierarchy) RestoreGrab();
    }

    private void RestoreGrab()
    {
        if (!grabSuspended) return;
        grabSuspended = false;
        grab.enabled = true;
    }

    public void EjectFromTower(Building tower)
    {
        if (!agent) return;
        SuspendAgent();
        var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
        for (int side = 0; side < 4; side++)
        {
            if (NavMesh.SamplePosition(tower.ApproachPoint(side, 0.035f), out NavMeshHit hit, 0.025f, filter))
            {
                transform.position = hit.position;
                return;
            }
        }
        transform.localPosition = groundPosition;
    }

    private void HandleBoardMovement()
    {
        if (board.IsReady)
        {
            // Даём NavMesh один кадр на обновление после перемещения поля.
            boardResumeFrame = Time.frameCount + 1;
        }
        else
        {
            SuspendAgent();
        }
    }

    private void SuspendAgent()
    {
        if (!agent || !agent.enabled)
        {
            return;
        }

        if (agent.isOnNavMesh)
        {
            agent.ResetPath();
        }
        agent.enabled = false;
        agentSuspended = true;
    }

    private void SetHighlighted(bool value)
    {
        if (highlighted == value)
        {
            return;
        }

        highlighted = value;
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer target = renderers[i];
            if (!target)
            {
                continue;
            }
            if (value)
            {
                target.GetPropertyBlock(originalProperties[i]);
                target.GetPropertyBlock(highlightProperties);
                highlightProperties.SetColor(BaseColor, hoverColor);
                target.SetPropertyBlock(highlightProperties);
            }
            else
            {
                target.SetPropertyBlock(originalProperties[i]);
            }
        }
    }
}

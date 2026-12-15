using System;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Transformers;

[RequireComponent(typeof(XRGrabInteractable))]
public sealed class BoardPlacement : XRBaseGrabTransformer
{
    [SerializeField] private CombatParticles combatParticlesPrefab;
    public CombatParticles CombatParticlesPrefab => combatParticlesPrefab;

    [Header("Unit Drop")]
    [SerializeField] private Collider[] unitLandingSurfaces = Array.Empty<Collider>();
    [SerializeField] private ParticleSystem unitLandingParticles;
    [SerializeField, Min(0.001f)] private float unitLandingParticlesScale = 0.035f;
    [SerializeField] private ParticleSystem unitReturnParticles;
    [SerializeField, Min(0.001f)] private float unitReturnParticlesScale = 2f;
    [SerializeField] private MainBase unitReturnBase;

    public bool HasUnitLandingSurfaces => unitLandingSurfaces.Length > 0;
    public MainBase UnitReturnBase => unitReturnBase;

    public bool TryGetUnitLanding(Ray ray, float distance, out Vector3 point)
    {
        point = default;
        bool found = false;
        foreach (Collider surface in unitLandingSurfaces)
        {
            if (surface && surface.enabled && surface.gameObject.activeInHierarchy &&
                surface.Raycast(ray, out RaycastHit hit, distance))
            {
                point = hit.point;
                distance = hit.distance;
                found = true;
            }
        }
        return found;
    }

    public void PlayUnitDropParticles(Vector3 position, bool returning)
    {
        if (returning)
        {
            CombatParticles.Spawn(unitReturnParticles, position, transform.rotation, this, unitReturnParticlesScale);
        }
        else
        {
            CombatParticles.Spawn(unitLandingParticles, position, transform.rotation, this, unitLandingParticlesScale);
        }
    }

    [SerializeField] private float facingOffsetDegrees = 180f;
    [SerializeField, Min(0f)] private float stickRotationSpeed = 90f;
    [SerializeField, Range(0f, 1f)] private float stickDeadzone = 0.2f;
    [SerializeField] private bool placeInFrontOnStart;
    [SerializeField, Min(0.1f)] private float startDistance = 1.2f;
    [SerializeField, Min(0f)] private float startBelowHead = 0.6f;

    private XRGrabInteractable grab;
    private InputAction leftStick;
    private InputAction rightStick;
    private InputAction resetPosition;
    private InputAction activeStick;
    private Vector3 localGrabPoint;
    private Quaternion heldRotation;
    private bool needsInitialPlacement;
    private bool repositioning;
    private bool paused;

    public event Action MovementChanged;

    public bool IsMoving => repositioning || (grab && grab.isSelected);
    public bool IsReady => isActiveAndEnabled && !paused && !IsMoving;

    public void SetPaused(bool value)
    {
        if (paused == value) return;

        paused = value;
        MovementChanged?.Invoke();
    }

    private void Awake()
    {
        grab = GetComponent<XRGrabInteractable>();
        grab.trackRotation = true;
        grab.smoothRotation = false;
        grab.smoothPosition = false;
        needsInitialPlacement = placeInFrontOnStart;
        leftStick = new InputAction("Rotate board left", InputActionType.Value, "<XRController>{LeftHand}/primary2DAxis");
        rightStick = new InputAction("Rotate board right", InputActionType.Value, "<XRController>{RightHand}/primary2DAxis");
        resetPosition = new InputAction("Reset board position", InputActionType.Button,
            "<XRController>{RightHand}/primaryButton");
    }

    private void OnEnable()
    {
        grab.AddSingleGrabTransformer(this);
        grab.selectEntered.AddListener(HandleGrab);
        grab.selectExited.AddListener(HandleRelease);
        leftStick.Enable();
        rightStick.Enable();
        resetPosition.performed += HandleResetPosition;
        resetPosition.Enable();
    }

    private void OnDisable()
    {
        grab.RemoveSingleGrabTransformer(this);
        grab.selectEntered.RemoveListener(HandleGrab);
        grab.selectExited.RemoveListener(HandleRelease);
        leftStick.Disable();
        rightStick.Disable();
        resetPosition.performed -= HandleResetPosition;
        resetPosition.Disable();
        MovementChanged?.Invoke();
    }

    private void HandleGrab(SelectEnterEventArgs args)
    {
        needsInitialPlacement = false;
        localGrabPoint = transform.InverseTransformPoint(grab.GetAttachTransform(args.interactorObject).position);
        heldRotation = transform.rotation;
        Transform interactor = args.interactorObject.transform;
        activeStick = rightStick;
        while (interactor)
        {
            if (interactor.name.IndexOf("Left", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                activeStick = leftStick;
                break;
            }
            interactor = interactor.parent;
        }

        MovementChanged?.Invoke();
    }

    private void HandleRelease(SelectExitEventArgs args)
    {
        activeStick = null;
        MovementChanged?.Invoke();
    }

    public override void Process(XRGrabInteractable interactable, XRInteractionUpdateOrder.UpdatePhase phase,
        ref Pose targetPose, ref Vector3 localScale)
    {
        if (!interactable.isSelected || activeStick == null) return;

        if (!paused && phase == XRInteractionUpdateOrder.UpdatePhase.Dynamic)
        {
            float horizontal = activeStick.ReadValue<Vector2>().x;
            if (Mathf.Abs(horizontal) > stickDeadzone)
            {
                float angle = horizontal * stickRotationSpeed * Time.deltaTime;
                heldRotation = Quaternion.AngleAxis(angle, Vector3.up) * heldRotation;
            }
        }

        var interactor = interactable.interactorsSelecting[0];
        Vector3 controllerPoint = interactor.GetAttachTransform(interactable).position;
        Vector3 offset = Quaternion.Inverse(transform.rotation) * transform.TransformVector(localGrabPoint);
        targetPose = KeepAboveRoomFloor(new Pose(controllerPoint - heldRotation * offset, heldRotation));
    }

    private Pose KeepAboveRoomFloor(Pose pose)
    {
        float lift = 0f;
        Quaternion rotationDelta = pose.rotation * Quaternion.Inverse(transform.rotation);
        foreach (Collider surface in grab.colliders)
        {
            if (surface is not BoxCollider box || !box.enabled || !box.gameObject.activeInHierarchy)
                continue;

            Vector3 halfSize = box.size * 0.5f;
            Vector3 bottom = box.center - Vector3.up * halfSize.y;
            Vector3 center = pose.position + rotationDelta * (box.transform.TransformPoint(bottom) - transform.position);
            Vector3 side = rotationDelta * box.transform.TransformVector(Vector3.right * halfSize.x);
            Vector3 end = rotationDelta * box.transform.TransformVector(Vector3.forward * halfSize.z);
            lift = RoomFloorCollider.GetFloorLift(center, lift);
            lift = RoomFloorCollider.GetFloorLift(center + side + end, lift);
            lift = RoomFloorCollider.GetFloorLift(center + side - end, lift);
            lift = RoomFloorCollider.GetFloorLift(center - side + end, lift);
            lift = RoomFloorCollider.GetFloorLift(center - side - end, lift);
        }

        pose.position.y += lift;
        return pose;
    }

    private void HandleResetPosition(InputAction.CallbackContext context)
    {
        if (IsReady && Camera.main is Camera view)
            PlaceInFrontOf(view.transform);
    }

    private void LateUpdate()
    {
        if (paused || IsMoving || !needsInitialPlacement)
        {
            return;
        }

        Camera camera = Camera.main;
        if (!camera)
        {
            return;
        }

        var head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
        if (!head.TryGetFeatureValue(UnityEngine.XR.CommonUsages.isTracked, out bool isTracked) || !isTracked)
        {
            return;
        }

        PlaceInFrontOf(camera.transform);
    }

    private void PlaceInFrontOf(Transform view)
    {
        Vector3 forward = Vector3.ProjectOnPlane(view.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.01f)
        {
            forward = Vector3.Cross(view.right, Vector3.up);
        }

        needsInitialPlacement = false;
        forward.Normalize();
        Vector3 position = view.position + forward * startDistance - Vector3.up * startBelowHead;
        Quaternion rotation = Quaternion.LookRotation(-forward, Vector3.up) *
                              Quaternion.Euler(0f, facingOffsetDegrees, 0f);
        Pose pose = KeepAboveRoomFloor(new Pose(position, rotation));

        repositioning = true;
        MovementChanged?.Invoke();
        NavMeshSurface navigation = GetComponent<NavMeshSurface>();
        var enabledAgents = new List<NavMeshAgent>();
        foreach (NavMeshAgent agent in GetComponentsInChildren<NavMeshAgent>())
        {
            if (agent.enabled) enabledAgents.Add(agent);
        }
        foreach (NavMeshAgent agent in enabledAgents)
        {
            agent.enabled = false;
        }
        if (navigation && navigation.isActiveAndEnabled)
        {
            navigation.RemoveData();
        }
        transform.SetPositionAndRotation(pose.position, pose.rotation);
        if (navigation && navigation.isActiveAndEnabled)
        {
            navigation.AddData();
        }
        foreach (NavMeshAgent agent in enabledAgents)
        {
            agent.enabled = true;
        }
        repositioning = false;
        MovementChanged?.Invoke();
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        leftStick.Dispose();
        rightStick.Dispose();
        resetPosition.Dispose();
    }
}

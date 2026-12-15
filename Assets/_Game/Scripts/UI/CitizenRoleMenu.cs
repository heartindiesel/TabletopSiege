using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

[RequireComponent(typeof(XRGrabInteractable))]
public sealed class CitizenRoleMenu : MonoBehaviour
{
    [SerializeField] private GameObject menu;

    private XRGrabInteractable grab;
    private Transform playerCamera;

    private void Awake()
    {
        grab = GetComponent<XRGrabInteractable>();
        if (menu)
        {
            menu.SetActive(false);
        }
    }

    private void OnEnable()
    {
        grab.selectEntered.AddListener(ShowMenu);
        grab.selectExited.AddListener(HideMenu);
    }

    private void OnDisable()
    {
        grab.selectEntered.RemoveListener(ShowMenu);
        grab.selectExited.RemoveListener(HideMenu);
        if (menu)
        {
            menu.SetActive(false);
        }
    }

    private void LateUpdate()
    {
        if (!menu || !menu.activeSelf)
        {
            return;
        }

        if (!playerCamera && Camera.main)
        {
            playerCamera = Camera.main.transform;
        }

        if (playerCamera)
        {
            Vector3 direction = menu.transform.position - playerCamera.position;
            if (direction.sqrMagnitude > 0.000001f)
            {
                menu.transform.rotation = Quaternion.LookRotation(direction);
            }
        }
    }

    private void ShowMenu(SelectEnterEventArgs args)
    {
        if (menu)
        {
            if (menu.TryGetComponent(out Canvas canvas) && !canvas.worldCamera)
            {
                canvas.worldCamera = Camera.main;
            }
            menu.SetActive(true);
        }
    }

    private void HideMenu(SelectExitEventArgs args)
    {
        if (menu)
        {
            menu.SetActive(false);
        }
    }
}

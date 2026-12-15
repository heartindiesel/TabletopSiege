using UnityEngine;

public sealed class SpawnWarning : MonoBehaviour
{
    private Camera playerCamera;

    private void LateUpdate()
    {
        if (!playerCamera) playerCamera = Camera.main;
        if (playerCamera) transform.rotation = playerCamera.transform.rotation;
    }
}

using UnityEngine;

public sealed class HeadFollowMenu : MonoBehaviour
{
    [SerializeField] private Transform head;
    [SerializeField, Min(0.1f)] private float distance = 1.15f;
    [SerializeField, Min(0.1f)] private float followSpeed = 8f;

    private void OnEnable()
    {
        if (head) transform.SetPositionAndRotation(head.position + head.forward * distance, head.rotation);
    }

    private void LateUpdate()
    {
        if (!head) return;

        Vector3 targetPosition = head.position + head.forward * distance;
        float step = 1f - Mathf.Exp(-followSpeed * Time.unscaledDeltaTime);
        transform.position = Vector3.Lerp(transform.position, targetPosition, step);
        transform.rotation = Quaternion.Slerp(transform.rotation, head.rotation, step);
    }
}

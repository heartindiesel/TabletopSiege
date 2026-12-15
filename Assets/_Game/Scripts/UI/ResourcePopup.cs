using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class ResourcePopup : MonoBehaviour
{
    [SerializeField] private TMP_Text amountText;
    [SerializeField] private Image icon;
    [SerializeField] private Sprite[] resourceIcons;
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField, Min(0.1f)] private float duration = 1.15f;
    [SerializeField, Min(0f)] private float rise = 0.055f;
    [SerializeField, Min(0f)] private float miningOffset = 0.031f;

    private Transform viewer;
    private Vector3 origin;
    private float sideOffset;
    private float elapsed;

    public void Show(ResourceType type, int amount)
    {
        amountText.text = $"+{amount}";
        icon.sprite = resourceIcons[(int)type];
        Camera camera = Camera.main;
        viewer = camera ? camera.transform : null;
        origin = transform.localPosition;
        sideOffset = type switch
        {
            ResourceType.Gold => -miningOffset,
            ResourceType.Stone => miningOffset,
            _ => 0f
        };
    }

    private void LateUpdate()
    {
        elapsed += Time.unscaledDeltaTime;
        if (elapsed >= duration)
        {
            Destroy(gameObject);
            return;
        }

        float progress = elapsed / duration;
        transform.localPosition = origin + Vector3.up * (progress * rise);
        if (viewer)
        {
            transform.position += viewer.right * sideOffset;
            Vector3 direction = transform.position - viewer.position;
            if (direction.sqrMagnitude > 0.00001f)
                transform.rotation = Quaternion.LookRotation(direction, viewer.up);
        }

        canvasGroup.alpha = Mathf.Clamp01((1f - progress) * 3f);
    }
}

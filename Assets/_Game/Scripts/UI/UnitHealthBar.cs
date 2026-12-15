using TMPro;
using UnityEngine;

public sealed class UnitHealthBar : MonoBehaviour
{
    [SerializeField] private RectTransform fill;
    [SerializeField] private TMP_Text healthText;
    [SerializeField] private RectTransform workProgress;
    [SerializeField] private RectTransform workProgressFill;

    private IDamageable target;
    private Camera playerCamera;

    private void OnEnable()
    {
        target = GetComponentInParent<IDamageable>();
        playerCamera = Camera.main;
        if (target && fill)
        {
            target.HealthChanged += UpdateFill;
            UpdateFill(target);
        }
    }

    private void OnDisable()
    {
        if (target)
        {
            target.HealthChanged -= UpdateFill;
        }
    }

    private void Start()
    {
        // При загрузке полоска может включиться раньше, чем цель получит начальное здоровье.
        if (target && fill)
        {
            UpdateFill(target);
        }
    }

    private void LateUpdate()
    {
        if (!playerCamera)
        {
            playerCamera = Camera.main;
        }
        if (!playerCamera)
        {
            return;
        }

        Vector3 direction = transform.position - playerCamera.transform.position;
        if (direction.sqrMagnitude > 0.000001f)
        {
            transform.rotation = Quaternion.LookRotation(direction);
        }
    }

    public void SetWorkProgress(bool visible, float progress)
    {
        if (!workProgress || !workProgressFill)
        {
            return;
        }

        if (workProgress.gameObject.activeSelf != visible)
        {
            workProgress.gameObject.SetActive(visible);
        }
        if (visible)
        {
            workProgressFill.anchorMax = new Vector2(Mathf.Clamp01(progress), 1f);
        }
    }

    private void UpdateFill(IDamageable health)
    {
        float fraction = health.MaxHealth > 0f ? health.CurrentHealth / health.MaxHealth : 0f;
        fill.anchorMax = new Vector2(Mathf.Clamp01(fraction), 1f);
        if (healthText) healthText.text = $"{health.CurrentHealth:0.#} / {health.MaxHealth:0.#}";
    }
}

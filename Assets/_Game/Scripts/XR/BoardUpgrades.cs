using System;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

[RequireComponent(typeof(BoardPlacement), typeof(ResourceBank))]
public sealed class BoardUpgrades : MonoBehaviour
{
    [SerializeField] private BuildingPlacement buildingPlacement;
    [SerializeField] private NearFarInteractor[] purchasePointers = Array.Empty<NearFarInteractor>();
    [SerializeField] private UpgradeCard card;
    [SerializeField] private UpgradeCard enemyCard;
    [SerializeField, Min(0.1f)] private float holdDuration = 1f;
    [SerializeField, Min(0f)] private float gap = 0.024f;
    [SerializeField] private ParticleSystem upgradeParticles;

    private BoardPlacement board;
    private ResourceBank bank;
    private WaveManager waves;
    private Camera playerCamera;
    private IDamageable shownTarget;
    private NearFarInteractor shownPointer;
    private NearFarInteractor holdingPointer;
    private double holdStartedAt;
    private bool needsRefresh;

    private void Awake()
    {
        board = GetComponent<BoardPlacement>();
        bank = GetComponent<ResourceBank>();
        waves = GetComponentInChildren<WaveManager>();
        if (card) card.gameObject.SetActive(false);
        if (enemyCard) enemyCard.gameObject.SetActive(false);
    }

    private void OnEnable() => bank.ResourcesChanged += MarkCardDirty;

    private void OnDisable()
    {
        bank.ResourcesChanged -= MarkCardDirty;
        ClearAim();
    }

    private void MarkCardDirty() => needsRefresh = true;

    private void OnEnemyHealthChanged(IDamageable _) => MarkCardDirty();

    public void UpdateAim(NearFarInteractor[] pointers, IDamageable[] targets)
    {
        if (!playerCamera) playerCamera = Camera.main;
        if (!playerCamera || !board.IsReady ||
            (buildingPlacement && buildingPlacement.HasSelectedBuilding) ||
            (waves && waves.Phase == WaveManager.WavePhase.BaseDestroyed))
        {
            ClearAim();
            return;
        }

        int index = FindAim(pointers, targets);
        if (index < 0)
        {
            ClearAim();
            return;
        }

        IDamageable target = targets[index];
        NearFarInteractor pointer = pointers[index];
        bool controller = IsPurchasePointer(pointer);
        bool sameTarget = target == shownTarget;
        bool enemy = target is Unit { IsEnemy: true };
        UpgradeCard visibleCard = enemy ? enemyCard : card;
        if (!sameTarget)
        {
            ResetHold();
            TrackTarget(target);
        }

        UpdateHold(pointers, targets, target, !enemy && sameTarget && controller);
        if (!CanShow(target))
        {
            ClearAim();
            return;
        }
        if (!sameTarget || pointer != shownPointer || needsRefresh)
        {
            if (enemy) visibleCard.ShowEnemyStats((Unit)target);
            else visibleCard.ShowUpgrade(target, bank, controller);
            needsRefresh = false;
        }

        shownPointer = pointer;
        PositionCard(visibleCard, target, playerCamera.transform);
        if (card && card.gameObject.activeSelf == enemy) card.gameObject.SetActive(!enemy);
        if (enemyCard && enemyCard.gameObject.activeSelf != enemy) enemyCard.gameObject.SetActive(enemy);
    }

    private int FindAim(NearFarInteractor[] pointers, IDamageable[] targets)
    {
        int best = -1;
        for (int i = 0; i < targets.Length; i++)
        {
            if (!CanShow(targets[i])) continue;

            bool controller = IsPurchasePointer(pointers[i]);
            if (controller && pointers[i] == shownPointer && targets[i] == shownTarget) return i;
            if (best < 0 || (controller && !IsPurchasePointer(pointers[best]))) best = i;
        }
        return best;
    }

    private bool CanShow(IDamageable target)
    {
        if (!target || target is Unit { CanFight: false }) return false;
        return target is Unit { IsEnemy: true } ? enemyCard != null : card && target.CanShowUpgrade;
    }

    private bool IsPurchasePointer(NearFarInteractor pointer) =>
        pointer && purchasePointers != null && Array.IndexOf(purchasePointers, pointer) >= 0;

    private void UpdateHold(NearFarInteractor[] pointers, IDamageable[] targets, IDamageable target, bool canStart)
    {
        if (!canStart || !target.CanPurchaseUpgrade || !bank.CanAfford(target.Upgrade.GetCost(target.UpgradeLevel)))
        {
            ResetHold();
            return;
        }

        if (!holdingPointer)
        {
            for (int i = 0; i < targets.Length; i++)
            {
                NearFarInteractor pointer = pointers[i];
                if (targets[i] != target || !IsPurchasePointer(pointer) ||
                    !pointer.uiPressInput.ReadWasPerformedThisFrame() || !pointer.uiPressInput.ReadIsPerformed())
                    continue;

                holdingPointer = pointer;
                holdStartedAt = Time.unscaledTimeAsDouble;
                break;
            }
            return;
        }

        int index = Array.IndexOf(pointers, holdingPointer);
        if (index < 0 || targets[index] != target || !holdingPointer.uiPressInput.ReadIsPerformed() ||
            holdingPointer.uiPressInput.ReadWasCompletedThisFrame())
        {
            ResetHold();
            return;
        }

        float progress = (float)((Time.unscaledTimeAsDouble - holdStartedAt) / Mathf.Max(0.1f, holdDuration));
        card.SetHoldProgress(Mathf.Clamp01(progress));
        if (progress < 1f) return;

        ResetHold();
        TryPurchase(target);
    }

    private void TryPurchase(IDamageable target)
    {
        if (!CanShow(target) || !target.CanPurchaseUpgrade) return;

        int level = target.UpgradeLevel;
        ResourceCost cost = target.Upgrade.GetCost(level);
        if (!bank.TrySpend(cost)) return;
        if (!CanShow(target) || target.UpgradeLevel != level || !target.TryApplyUpgrade())
        {
            bank.Refund(cost);
            return;
        }

        if (upgradeParticles) CombatParticles.Spawn(upgradeParticles, FindAnchor(target), transform.rotation, board);
    }

    public void ClearAim()
    {
        TrackTarget(null);
        shownPointer = null;
        ResetHold();
        if (card && card.gameObject.activeSelf) card.gameObject.SetActive(false);
        if (enemyCard && enemyCard.gameObject.activeSelf) enemyCard.gameObject.SetActive(false);
    }

    private void TrackTarget(IDamageable target)
    {
        if (shownTarget is Unit { IsEnemy: true })
            shownTarget.HealthChanged -= OnEnemyHealthChanged;
        shownTarget = target;
        if (shownTarget is Unit { IsEnemy: true })
            shownTarget.HealthChanged += OnEnemyHealthChanged;
    }

    private void ResetHold()
    {
        if (holdingPointer is null) return;

        holdingPointer = null;
        if (card) card.SetHoldProgress(0f);
    }

    private void PositionCard(UpgradeCard visibleCard, IDamageable target, Transform viewer)
    {
        Vector3 anchor = FindAnchor(target) + transform.up * gap;
        Vector3 direction = anchor - viewer.position;
        Quaternion rotation = direction.sqrMagnitude > 0.00001f ?
            Quaternion.LookRotation(direction, viewer.up) : viewer.rotation;
        var rect = (RectTransform)visibleCard.transform;
        float bottomOffset = rect.rect.height * rect.pivot.y * rect.lossyScale.y;
        rect.SetPositionAndRotation(anchor + rotation * Vector3.up * bottomOffset, rotation);
    }

    private Vector3 FindAnchor(IDamageable target)
    {
        Vector3 up = transform.up;
        if (target is MainBase mainBase) return mainBase.UpgradeCardAnchor;

        if (target is Unit unit)
        {
            float height = unit.WorldRoot.TryGetComponent(out NavMeshAgent agent) ?
                Mathf.Max(0.045f, agent.height) : 0.045f;
            return unit.WorldRoot.position + up * height;
        }

        if (target.TryGetComponent(out BoxCollider box))
        {
            Vector3 top = box.center + Vector3.up * (box.size.y * 0.5f);
            return box.transform.TransformPoint(top);
        }
        return target.transform.position + up * 0.06f;
    }
}

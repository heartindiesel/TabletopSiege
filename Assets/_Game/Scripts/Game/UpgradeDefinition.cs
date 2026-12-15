using System;
using UnityEngine;

[Serializable]
public sealed class UpgradeDefinition
{
    private enum Stat
    {
        None,
        ExtraHealth,
        ExtraDamage,
        AttackIntervalMultiplier,
        ProductionMultiplier,
        ProductionIntervalMultiplier,
        ExtraResidents
    }

    [Serializable]
    private struct Effect
    {
        public Stat stat;
        [Min(0f)] public float amount;
    }

    [SerializeField] private string title;
    [SerializeField] private Sprite icon;
    [SerializeField] private ResourceCost cost;
    [SerializeField] private Effect firstEffect;
    [SerializeField] private Effect secondEffect;

    public string Title => title;
    public Sprite Icon => icon;

    public ResourceCost GetCost(int currentLevel)
    {
        if (currentLevel == 1) return cost;

        return new ResourceCost(
            RaisePrice(cost.GetAmount(ResourceType.Gold)),
            RaisePrice(cost.GetAmount(ResourceType.Stone)),
            RaisePrice(cost.GetAmount(ResourceType.Wood)),
            RaisePrice(cost.GetAmount(ResourceType.Meat)));
    }

    private static int RaisePrice(int amount) => (int)Math.Min(int.MaxValue, (3L * amount + 1) / 2);

    public bool IsConfiguredFor(IDamageable target)
    {
        if (string.IsNullOrWhiteSpace(title)) return false;

        return TryDescribe(target, firstEffect, false, out _) ||
               TryDescribe(target, secondEffect, false, out _);
    }

    public bool TryDescribe(IDamageable target, int index, bool currentOnly, out UpgradeStatView view)
    {
        view = default;
        if (index == 0) return TryDescribe(target, firstEffect, currentOnly, out view);

        if (index == 1 && secondEffect.stat == firstEffect.stat &&
            TryDescribe(target, firstEffect, currentOnly, out _))
            return false;

        return TryDescribe(target, secondEffect, currentOnly, out view);
    }

    private static bool TryDescribe(IDamageable target, Effect effect, bool currentOnly, out UpgradeStatView view)
    {
        view = default;
        float amount = effect.amount;
        if (!float.IsFinite(amount) || amount <= 0f) return false;

        switch (effect.stat)
        {
            case Stat.ExtraHealth:
                view = new("Max HP", target.MaxHealth, target.MaxHealth + amount);
                break;
            case Stat.ExtraDamage when target is SiegeWeapon weapon:
                view = new("Damage", weapon.AttackDamage, weapon.AttackDamage + amount);
                break;
            case Stat.ExtraDamage when target is Unit unit && unit.GetComponent<UnitAttack>():
                view = new("Damage", unit.Damage, unit.Damage + amount);
                break;
            case Stat.AttackIntervalMultiplier when target is SiegeWeapon weapon && amount < 1f:
                view = new("Reload Time", weapon.AttackInterval, Mathf.Max(0.05f, weapon.AttackInterval * amount), " s");
                break;
            case Stat.AttackIntervalMultiplier when amount < 1f && target.TryGetComponent(out UnitAttack attack):
                view = new("Attack Interval", attack.AttackInterval, attack.GetScaledInterval(amount), " s");
                break;
            case Stat.ProductionMultiplier when target is ResourceProductionBuilding production && amount >= 2f:
                view = new("Output per Cycle", production.OutputMultiplier,
                    (int)Math.Min(int.MaxValue, production.OutputMultiplier * Math.Floor(amount)), "×");
                break;
            case Stat.ProductionIntervalMultiplier when target is ResourceProductionBuilding production && amount < 1f:
                view = new("Production Time", production.ProductionInterval,
                    Mathf.Max(0.1f, production.ProductionInterval * amount), " s");
                break;
            case Stat.ExtraResidents when target is House house && amount >= 1f:
                view = new("Resident Limit", house.ResidentLimit, house.ResidentLimit + Mathf.FloorToInt(amount));
                break;
            default:
                return false;
        }

        if (currentOnly) view = new(view.Label, view.Before, view.Before, view.Suffix);
        return float.IsFinite(view.After) && (currentOnly || view.After != view.Before);
    }

    public void Apply(IDamageable target)
    {
        bool appliedFirst = TryApply(target, firstEffect);
        if (!appliedFirst || secondEffect.stat != firstEffect.stat) TryApply(target, secondEffect);
    }

    private static bool TryApply(IDamageable target, Effect effect)
    {
        if (!TryDescribe(target, effect, false, out UpgradeStatView view)) return false;

        switch (effect.stat)
        {
            case Stat.ExtraHealth:
                target.IncreaseMaxHealth(effect.amount);
                break;
            case Stat.ExtraDamage when target is SiegeWeapon weapon:
                weapon.SetAttackDamage(view.After);
                break;
            case Stat.ExtraDamage when target is Unit unit:
                unit.SetDamage(view.After);
                break;
            case Stat.AttackIntervalMultiplier when target is SiegeWeapon weapon:
                weapon.SetAttackInterval(view.After);
                break;
            case Stat.AttackIntervalMultiplier when target.TryGetComponent(out UnitAttack attack):
                attack.SetAttackInterval(view.After);
                break;
            case Stat.ProductionMultiplier when target is ResourceProductionBuilding production:
                production.SetOutputMultiplier(view.After);
                break;
            case Stat.ProductionIntervalMultiplier when target is ResourceProductionBuilding production:
                production.SetProductionInterval(view.After);
                break;
            case Stat.ExtraResidents when target is House house:
                house.IncreaseResidentLimit(Mathf.FloorToInt(effect.amount));
                break;
        }
        return true;
    }
}

public readonly struct UpgradeStatView
{
    public readonly string Label;
    public readonly float Before;
    public readonly float After;
    public readonly string Suffix;

    public UpgradeStatView(string label, float before, float after, string suffix = "")
    {
        Label = label;
        Before = before;
        After = after;
        Suffix = suffix;
    }
}

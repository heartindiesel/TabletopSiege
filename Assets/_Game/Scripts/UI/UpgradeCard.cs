using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class UpgradeCard : MonoBehaviour
{
    [Serializable]
    private struct StatRow
    {
        public TMP_Text label;
        public TMP_Text value;
    }

    [Serializable]
    private struct PriceSlot
    {
        public ResourceType resource;
        public GameObject container;
        public TMP_Text amount;
    }

    [SerializeField] private Image portrait;
    [SerializeField] private TMP_Text title;
    [SerializeField] private TMP_Text levelPreview;
    [SerializeField] private TMP_Text levelUpgraded;
    [SerializeField] private StatRow[] stats;
    [SerializeField] private PriceSlot[] prices;
    [SerializeField] private Color improvedValueColor;
    [SerializeField] private Color priceColor;
    [SerializeField] private Color insufficientPriceColor;
    [SerializeField] private GameObject holdPrompt;
    [SerializeField] private GameObject upgradedPrompt;
    [SerializeField] private GameObject insufficientPrompt;
    [SerializeField] private GameObject controllerPrompt;
    [SerializeField] private Slider holdProgress;

    public void ShowEnemyStats(Unit enemy)
    {
        title.text = enemy is Zombie zombie ? zombie.DisplayName : "Enemy";
        SetCurrentStat(0, "Health", $"{Number(enemy.CurrentHealth)} / {Number(enemy.MaxHealth)}");
        SetCurrentStat(1, "Damage", Number(enemy.Damage));
        SetCurrentStat(2, "Armor", Number(enemy.Armor) + "%");
        SetCurrentStat(3, "Speed", Number(enemy.WalkingSpeed * 100f));
    }

    public void ShowUpgrade(IDamageable target, ResourceBank bank, bool controller)
    {
        UpgradeDefinition upgrade = target.Upgrade;
        bool canPurchase = target.CanPurchaseUpgrade;
        int level = target.UpgradeLevel;
        SetHeader(upgrade.Title, upgrade.Icon, level, canPurchase);
        for (int i = 0; i < stats.Length; i++)
        {
            if (i < 2 && upgrade.TryDescribe(target, i, !canPurchase, out UpgradeStatView stat))
                SetStat(i, stat.Label, stat.Before, stat.After, stat.Suffix, !canPurchase);
            else
                HideStat(i);
        }
        SetPrice(bank, upgrade.GetCost(level), !canPurchase, controller);
    }

    private void SetHeader(string targetName, Sprite icon, int level, bool canPurchase)
    {
        title.text = targetName;
        portrait.sprite = icon;
        portrait.enabled = icon != null;
        levelPreview.gameObject.SetActive(canPurchase);
        levelUpgraded.gameObject.SetActive(!canPurchase);
        if (canPurchase)
            levelPreview.text = $"Upgrade · {RomanLevel(level)} → {RomanLevel(level + 1)}";
        else
            levelUpgraded.text = $"Level {RomanLevel(level)}";
    }

    private static string RomanLevel(int level) => level switch
    {
        1 => "I",
        2 => "II",
        _ => "III"
    };

    private void SetStat(int index, string label, float current, float next, string unit, bool upgraded)
    {
        StatRow row = stats[index];
        row.label.text = label;
        string color = ColorUtility.ToHtmlStringRGBA(improvedValueColor);
        string value = current.ToString("0.##", CultureInfo.InvariantCulture) + unit;
        row.value.text = upgraded ? $"<color=#{color}>{value}</color>" :
            $"{value} → <color=#{color}>{next.ToString("0.##", CultureInfo.InvariantCulture)}{unit}</color>";
    }

    private void SetCurrentStat(int index, string label, string value)
    {
        stats[index].label.text = label;
        stats[index].value.text = value;
    }

    private static string Number(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    private void HideStat(int index)
    {
        stats[index].label.text = "";
        stats[index].value.text = "";
    }

    private void SetPrice(ResourceBank bank, ResourceCost cost, bool upgraded, bool controller)
    {
        foreach (PriceSlot slot in prices)
        {
            int amount = cost.GetAmount(slot.resource);
            bool visible = amount > 0 && !upgraded;
            slot.container.SetActive(visible);
            if (!visible) continue;

            slot.amount.text = amount.ToString(CultureInfo.InvariantCulture);
            slot.amount.color = bank.GetAmount(slot.resource) < amount ? insufficientPriceColor : priceColor;
        }

        bool affordable = bank.CanAfford(cost);
        holdPrompt.SetActive(!upgraded && affordable && controller);
        upgradedPrompt.SetActive(upgraded);
        insufficientPrompt.SetActive(!upgraded && !affordable);
        controllerPrompt.SetActive(!upgraded && affordable && !controller);
    }

    public void SetHoldProgress(float progress) => holdProgress.normalizedValue = progress;
}

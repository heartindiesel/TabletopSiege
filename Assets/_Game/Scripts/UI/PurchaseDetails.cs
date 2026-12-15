using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class PurchaseDetails : MonoBehaviour
{
    [SerializeField] private Image portrait;
    [SerializeField] private TMP_Text title;
    [SerializeField] private TMP_Text description;
    [SerializeField] private TMP_Text stats;
    [SerializeField] private TMP_Text actionLabel;
    [SerializeField] private Button confirmButton;
    [SerializeField] private HandMenu.Card price;

    public Button ConfirmButton => confirmButton;
    public HandMenu.Card Price => price;

    public void Show(string offerTitle, string offerDescription, Sprite icon, IDamageable offer)
    {
        portrait.sprite = icon;
        portrait.enabled = icon != null;
        title.text = offerTitle;
        description.text = offerDescription;
        actionLabel.text = offer is Unit ? "Train" : "Build";

        string health = $"Health {Number(offer.MaxHealth)}";
        if (offer is Unit unit)
        {
            string speed = Number(unit.WalkingSpeed * 100f);
            if (unit.Damage > 0f)
                stats.text = $"{health}\nDamage {Number(unit.Damage)}\nSpeed {speed}";
            else
                stats.text = $"{health}\nSpeed {speed}";
        }
        else if (offer is SiegeWeapon weapon)
        {
            stats.text = $"{health}\nDamage {Number(weapon.AttackDamage)}\nReload {Number(weapon.AttackInterval)} s";
        }
        else if (offer is ResourceProductionBuilding producer)
        {
            stats.text = $"{health}\nCycle {Number(producer.ProductionInterval)} s";
        }
        else
        {
            stats.text = health;
        }
    }

    private static string Number(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);
}

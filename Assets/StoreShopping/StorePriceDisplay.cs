using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

public sealed class StorePriceDisplay : MonoBehaviour
{
    [SerializeField] private StoreCashierController cashier;
    [SerializeField] private Text label;
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("ru-RU");
    private void OnEnable() { cashier.DisplayChanged += Refresh; Refresh(); }
    private void OnDisable() { if (cashier != null) cashier.DisplayChanged -= Refresh; }
    private void Refresh()
    {
        if (label == null) return;
        if (cashier.Status == StoreCheckoutStatus.Waiting) label.text = "КАССА\n\nПоставьте корзину\nна площадку";
        else
        {
            int cents = cashier.Status == StoreCheckoutStatus.Paid ? cashier.LastTotalCents : cashier.CurrentTotalCents;
            label.text = (cashier.Status == StoreCheckoutStatus.Paid ? "ОПЛАЧЕНО" : "К ОПЛАТЕ") + "\n\n" + (cents / 100m).ToString("0.00", Culture) + " BYN" + "\n\n" + (cashier.Status == StoreCheckoutStatus.Paid ? "Спасибо за покупку!" : "Обработка покупки...");
        }
    }
}

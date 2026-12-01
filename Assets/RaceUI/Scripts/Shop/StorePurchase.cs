using System;
using UnityEngine;

namespace RaceUI
{
    /// <summary>
    /// Real-money purchases: every tap calls the store's purchase API (GameStore → Unity IAP), which opens the system
    /// purchase sheet (Google Play; the fake store dialog in the Editor). No pre-checks: what the store answers decides.
    /// done(true) only when the store confirms the payment.
    /// </summary>
    public static class StorePurchase
    {
        public static void Buy(UIDialog dialog, string productId, string title, string price, Action<bool> done)
        {
            GameStore.Buy(productId, (ok, reason) =>
            {
                if (ok) { GameAnalytics.Purchase(productId, GameStore.Price(productId, price), Application.isEditor); done(true); return; }
                GameAnalytics.PurchaseFailed(productId, reason ?? "");
                // the player closed the purchase sheet: no message
                if (reason != "UserCancelled")
                    dialog.ShowInfo("PURCHASE FAILED", "The purchase did not go through. You were not charged.");
                done(false);
            });
        }
    }
}

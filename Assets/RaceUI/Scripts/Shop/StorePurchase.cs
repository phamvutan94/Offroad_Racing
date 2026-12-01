using System;
using UnityEngine;

namespace RaceUI
{
    /// <summary>
    /// Real-money purchases through the store (GameStore → Unity IAP). In the Editor Unity IAP's fake store shows its
    /// own buy dialog, so purchases can be tried without a store account. done(true) only when the store confirms it.
    /// </summary>
    public static class StorePurchase
    {
        public static void Buy(UIDialog dialog, string productId, string title, string price, Action<bool> done)
        {
            if (!GameStore.Ready)
            {
                dialog.ShowInfo("STORE UNAVAILABLE", "Can't reach the store right now. Check your connection and try again.");
                done(false);
                return;
            }
            GameStore.Buy(productId, (ok, reason) =>
            {
                if (ok) GameAnalytics.Purchase(productId, GameStore.Price(productId, price), Application.isEditor);
                else
                {
                    GameAnalytics.PurchaseFailed(productId, reason ?? "");
                    // the player closed the store dialog: no message
                    if (reason != "UserCancelled")
                        dialog.ShowInfo("PURCHASE FAILED", "The purchase did not go through. You were not charged.");
                }
                done(ok);
            });
        }
    }
}

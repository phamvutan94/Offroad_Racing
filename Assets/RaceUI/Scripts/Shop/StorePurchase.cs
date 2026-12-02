using System;
using UnityEngine;

namespace RaceUI
{
    /// <summary>
    /// Real-money purchases: every tap goes to GameStore → IAPManager (Ant Colony's flow). done(true) only when the
    /// store confirms the payment. No popup on failure.
    /// </summary>
    public static class StorePurchase
    {
        public static void Buy(UIDialog dialog, string productId, string title, string price, Action<bool> done)
        {
            GameStore.Buy(productId, ok =>
            {
                if (ok) GameAnalytics.Purchase(productId, GameStore.Price(productId, price), Application.isEditor);
                else GameAnalytics.PurchaseFailed(productId, "");
                done(ok);
            });
        }
    }
}
